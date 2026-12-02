using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace HDT_Reconnector.LogHandler
{
    internal sealed class LogWatcher : IDisposable
    {
        internal const int UpdateDelay = 200;
        private const long MaxTailSearchBytes = 1L * 1024 * 1024;
        private const long MaxInitialEndpointScanBytes = 16L * 1024 * 1024;
        private readonly ConnectionLogHandler connectionLogHandler = new ConnectionLogHandler();
        private readonly string logName;
        private ReconnectPanel reconnectPanel;
        private readonly List<LogReader> logReaders = new List<LogReader>();
        private readonly object callbackLock = new object();
        private readonly object lifecycleLock = new object();
        private int stopped;

        public bool IsHealthy
        {
            get
            {
                lock (lifecycleLock)
                    return Volatile.Read(ref stopped) == 0 && logReaders.Count > 0
                        && logReaders.TrueForAll(reader => reader.IsHealthy);
            }
        }

        public LogWatcher(ReconnectPanel reconnectPanel, string logName)
        {
            this.reconnectPanel = reconnectPanel;
            this.logName = logName;
        }

        public void Stop()
        {
            if (Interlocked.Exchange(ref stopped, 1) != 0)
                return;

            lock (callbackLock)
            {
                reconnectPanel = null;
            }

            List<LogReader> readers;
            lock (lifecycleLock)
            {
                readers = new List<LogReader>(logReaders);
                logReaders.Clear();
                foreach (var logReader in readers)
                {
                    logReader.OnNewLine -= ConnectionLogReader_OnNewLine;
                    logReader.RequestStop();
                }
            }

            if (readers.Count > 0)
                Task.Run(() => DisposeReaders(readers));
        }

        public void Dispose()
        {
            Stop();
        }

        private void ConnectionLogReader_OnNewLine(string line)
        {
            lock (callbackLock)
            {
                if (Volatile.Read(ref stopped) != 0)
                    return;

                var panel = reconnectPanel;
                if (panel != null)
                    connectionLogHandler.Handle(line, panel);
            }
        }

        public async Task<bool> StartAsync()
        {
            if (Volatile.Read(ref stopped) != 0)
                return false;

            try
            {
                PluginLog.Info(String.Format("Adding LogReader for file: {0}", logName));
                var scanResult = await Task.Run(() => InitializeFromExistingLog(logName));

                if (scanResult.HasEndpoint)
                {
                    lock (callbackLock)
                    {
                        if (Volatile.Read(ref stopped) != 0)
                            return false;

                        reconnectPanel?.SetRemoteEndpoint(
                            scanResult.Host,
                            scanResult.Port,
                            "initial log scan");
                    }
                }

                lock (lifecycleLock)
                {
                    if (Volatile.Read(ref stopped) != 0)
                        return false;

                    var connectionLogReader = new LogReader(logName, scanResult.InitialOffset);
                    connectionLogReader.OnNewLine += ConnectionLogReader_OnNewLine;
                    logReaders.Add(connectionLogReader);
                    connectionLogReader.Start();
                }

                return Volatile.Read(ref stopped) == 0;
            }
            catch (Exception ex)
            {
                PluginLog.Error("Could not start Hearthstone log watcher:\n" + ex);
                Stop();
                return false;
            }
        }

        private InitialScanResult InitializeFromExistingLog(string logName)
        {
            using (var stream = new FileStream(logName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                var snapshotLength = stream.Length;
                var initialOffset = FindTailOffset(stream, snapshotLength);

                var hasEndpoint = TryFindLatestEndpoint(
                    stream,
                    snapshotLength,
                    connectionLogHandler,
                    out var host,
                    out var port);
                return new InitialScanResult(initialOffset, hasEndpoint, host, port);
            }
        }

        private static void DisposeReaders(IEnumerable<LogReader> readers)
        {
            foreach (var reader in readers)
            {
                try
                {
                    reader.Dispose();
                }
                catch (Exception ex)
                {
                    PluginLog.Error("Could not dispose Hearthstone log reader:\n" + ex);
                }
            }
        }

        private struct InitialScanResult
        {
            public readonly long InitialOffset;
            public readonly bool HasEndpoint;
            public readonly string Host;
            public readonly ushort Port;

            public InitialScanResult(long initialOffset, bool hasEndpoint, string host, ushort port)
            {
                InitialOffset = initialOffset;
                HasEndpoint = hasEndpoint;
                Host = host;
                Port = port;
            }
        }

        private static long FindTailOffset(Stream stream, long length)
        {
            if (length <= 0)
                return 0;

            const int bufferSize = 64 * 1024;
            var buffer = new byte[bufferSize];
            var position = length;
            var lowerBound = Math.Max(0, length - MaxTailSearchBytes);

            while (position > lowerBound)
            {
                var count = (int)Math.Min(buffer.Length, position - lowerBound);
                position -= count;
                var read = ReadBlock(stream, position, buffer, count);

                for (var i = read - 1; i >= 0; i--)
                {
                    if (buffer[i] != (byte)'\n')
                        continue;

                    var lineEnd = position + i + 1;
                    return lineEnd == length ? length : lineEnd;
                }
            }

            // No line boundary was found inside the bounded tail window.
            // A small first line must be read from its beginning when it is completed.
            // Only an oversized tail is skipped instead of scanning the whole file.
            return lowerBound == 0 ? 0 : length;
        }

        private static bool TryFindLatestEndpoint(
            Stream stream,
            long length,
            ConnectionLogHandler handler,
            out string host,
            out ushort port)
        {
            const int bufferSize = 64 * 1024;
            const int maxLineBytes = 1024 * 1024;
            var buffer = new byte[bufferSize];
            var reversedLine = new List<byte>(256);
            // Ignore the tail until its terminating LF is observed. A snapshot can
            // end halfway through an address/port while Hearthstone is writing it.
            var skipCurrentLine = true;
            var position = length;
            var lowerBound = Math.Max(0, length - MaxInitialEndpointScanBytes);

            while (position > lowerBound)
            {
                var count = (int)Math.Min(buffer.Length, position - lowerBound);
                position -= count;
                var read = ReadBlock(stream, position, buffer, count);

                for (var i = read - 1; i >= 0; i--)
                {
                    if (buffer[i] == (byte)'\n')
                    {
                        if (!skipCurrentLine && TryParseReversedLine(reversedLine, handler, out host, out port))
                            return true;

                        reversedLine.Clear();
                        skipCurrentLine = false;
                        continue;
                    }

                    if (skipCurrentLine)
                        continue;

                    reversedLine.Add(buffer[i]);
                    if (reversedLine.Count > maxLineBytes)
                    {
                        reversedLine.Clear();
                        skipCurrentLine = true;
                    }
                }
            }

            if (lowerBound == 0
                && !skipCurrentLine
                && TryParseReversedLine(reversedLine, handler, out host, out port))
                return true;

            host = null;
            port = 0;
            return false;
        }

        private static bool TryParseReversedLine(
            List<byte> reversedLine,
            ConnectionLogHandler handler,
            out string host,
            out ushort port)
        {
            if (reversedLine.Count == 0)
            {
                host = null;
                port = 0;
                return false;
            }

            var bytes = reversedLine.ToArray();
            Array.Reverse(bytes);
            var line = Encoding.UTF8.GetString(bytes).TrimEnd('\r');
            return handler.TryExtractEndpoint(line, out host, out port);
        }

        private static int ReadBlock(Stream stream, long position, byte[] buffer, int count)
        {
            stream.Seek(position, SeekOrigin.Begin);
            var totalRead = 0;
            while (totalRead < count)
            {
                var read = stream.Read(buffer, totalRead, count - totalRead);
                if (read <= 0)
                    break;
                totalRead += read;
            }
            return totalRead;
        }
    }
}
