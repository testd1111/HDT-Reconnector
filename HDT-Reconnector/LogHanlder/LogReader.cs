using System;
using System.IO;
using System.Text;
using System.Threading;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace HDT_Reconnector.LogHandler
{
    internal sealed class LogReader : IDisposable
    {
        private const int ReadBufferSize = 64 * 1024;
        private const int MaxReadBlocksPerCycle = 16;
        private const int MaxPendingLineChars = 64 * 1024;
        private const string EndpointMarker = "Network.GotoGameServe";

        private readonly string filePath;
        private readonly long initialOffset;
        private readonly Decoder decoder = Encoding.UTF8.GetDecoder();
        private readonly StringBuilder pendingText = new StringBuilder();
        private readonly ManualResetEvent stopEvent = new ManualResetEvent(false);
        private long offset;
        private volatile bool stop;
        private int stopRequested;
        private int started;
        private int disposed;
        private bool discardUntilLineFeed;
        private int oversizedLineCount;
        private Thread threadRead;
        private long lastSuccessfulReadTimestamp = Stopwatch.GetTimestamp();

        public bool IsHealthy => !stop &&
            (Stopwatch.GetTimestamp() - Interlocked.Read(ref lastSuccessfulReadTimestamp))
                / (double)Stopwatch.Frequency < 10;

        public event Action<string> OnNewLine;

        public LogReader(string filePath, long initialOffset = 0)
        {
            this.filePath = filePath;
            this.initialOffset = Math.Max(0, initialOffset);
        }

        public void Start()
        {
            if (Interlocked.CompareExchange(ref started, 1, 0) != 0)
                throw new InvalidOperationException("LogReader can only be started once.");
            if (Volatile.Read(ref disposed) != 0)
                throw new ObjectDisposedException(nameof(LogReader));

            offset = initialOffset;
            threadRead = new Thread(ReadLogFile) { IsBackground = true };
            threadRead.Start();
        }

        public void RequestStop()
        {
            if (Interlocked.Exchange(ref stopRequested, 1) != 0)
                return;

            stop = true;
            stopEvent.Set();
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref disposed, 1) != 0)
                return;

            RequestStop();
            WaitForThread(threadRead);
            stopEvent.Dispose();
        }

        private static void WaitForThread(Thread thread)
        {
            if (thread == null || (thread.ThreadState & ThreadState.Unstarted) != 0)
                return;

            thread.Join();
        }

        private void ReadLogFile()
        {
            var failureCount = 0;

            while (!stop)
            {
                var delay = LogWatcher.UpdateDelay;
                try
                {
                    for (var i = 0; i < MaxReadBlocksPerCycle && !stop; i++)
                    {
                        if (!ReadAvailableLines())
                            break;
                    }
                    Interlocked.Exchange(ref lastSuccessfulReadTimestamp, Stopwatch.GetTimestamp());
                    failureCount = 0;
                }
                catch (Exception ex)
                {
                    failureCount++;
                    LogRepeatedFailure(ex, failureCount);
                    delay = GetFailureDelay(failureCount);
                }

                if (WaitForStop(delay))
                    return;
            }
        }

        private bool WaitForStop(int milliseconds)
        {
            return stopEvent.WaitOne(milliseconds);
        }

        private static int GetFailureDelay(int failureCount)
        {
            return Math.Min(30000, 500 * Math.Min(failureCount, 60));
        }

        private static void LogRepeatedFailure(Exception ex, int failureCount)
        {
            if (failureCount == 1 || failureCount == 5 || failureCount % 20 == 0)
                PluginLog.Error(ex);
        }

        private void ResetReaderState()
        {
            offset = 0;
            decoder.Reset();
            pendingText.Clear();
            discardUntilLineFeed = false;
        }

        private bool ReadAvailableLines()
        {
            var fileInfo = new FileInfo(filePath);
            if (!fileInfo.Exists)
                throw new FileNotFoundException("Watched Hearthstone log is unavailable.", filePath);

            if (fileInfo.Length < offset)
                ResetReaderState();

            if (fileInfo.Length == offset)
                return false;

            using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                var fileLength = fs.Length;
                if (fileLength < offset)
                    ResetReaderState();

                var available = fileLength - offset;
                if (available <= 0)
                    return false;

                fs.Seek(offset, SeekOrigin.Begin);
                var bytesToRead = (int)Math.Min(available, ReadBufferSize);
                var buffer = new byte[bytesToRead];
                var read = fs.Read(buffer, 0, buffer.Length);
                if (read <= 0)
                    return false;

                offset += read;

                var chars = new char[Encoding.UTF8.GetMaxCharCount(read)];
                var charCount = decoder.GetChars(buffer, 0, read, chars, 0, false);
                ProcessDecodedChars(chars, charCount);
                return offset < fs.Length;
            }
        }

        private void ProcessDecodedChars(char[] chars, int charCount)
        {
            for (var i = 0; i < charCount; i++)
            {
                var current = chars[i];

                if (discardUntilLineFeed)
                {
                    if (current == '\n')
                        discardUntilLineFeed = false;
                    continue;
                }

                if (current == '\n')
                {
                    ProcessPendingLine();
                    continue;
                }

                if (pendingText.Length >= MaxPendingLineChars)
                {
                    pendingText.Clear();
                    discardUntilLineFeed = true;
                    ReportOversizedLine();
                    continue;
                }

                pendingText.Append(current);
            }
        }

        private void ProcessPendingLine()
        {
            var length = pendingText.Length;
            if (length > 0 && pendingText[length - 1] == '\r')
                length--;

            if (length > 0 && ContainsEndpointMarker(pendingText, length))
                OnNewLine?.Invoke(pendingText.ToString(0, length));

            pendingText.Clear();
        }

        private static bool ContainsEndpointMarker(StringBuilder text, int length)
        {
            if (length < EndpointMarker.Length)
                return false;

            for (var start = 0; start <= length - EndpointMarker.Length; start++)
            {
                var matches = true;
                for (var i = 0; i < EndpointMarker.Length; i++)
                {
                    if (text[start + i] == EndpointMarker[i])
                        continue;
                    matches = false;
                    break;
                }

                if (matches)
                    return true;
            }

            return false;
        }

        private void ReportOversizedLine()
        {
            oversizedLineCount++;
            if (oversizedLineCount == 1 || oversizedLineCount % 100 == 0)
                PluginLog.Error("Oversized Hearthstone log line was discarded");
        }
    }
}
