using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using Hearthstone_Deck_Tracker.Utility.Logging;


namespace HDT_Reconnector.LogHandler
{
    internal class ConnectionLogHandler
    {
        private readonly Regex GotoGameServer = new Regex(
            @"Network\.GotoGameServe(?:r)?\(\).*address=\s*" +
            @"(?<endpoint>[^\s,]+)",
            RegexOptions.Compiled);

        internal bool TryExtractEndpoint(string line, out string host, out ushort port)
        {
            host = null;
            port = 0;

            if (String.IsNullOrEmpty(line))
                return false;

            var match = GotoGameServer.Match(line);
            if (!match.Success)
                return false;

            SplitEndpoint(match.Groups["endpoint"].Value.Trim(), out host, out port);
            return !String.IsNullOrEmpty(host);
        }

        internal bool TryParseEndpoint(string line, out string host, out ushort port)
        {
            return TryExtractEndpoint(line, out host, out port) && port != 0;
        }

        private static void SplitEndpoint(string endpoint, out string host, out ushort port)
        {
            port = 0;
            if (String.IsNullOrEmpty(endpoint))
            {
                host = null;
                return;
            }

            if (endpoint.StartsWith("[", StringComparison.Ordinal))
            {
                var closeBracket = endpoint.IndexOf(']');
                if (closeBracket <= 1)
                {
                    host = endpoint.Trim('[', ']');
                    return;
                }

                host = endpoint.Substring(1, closeBracket - 1);
                if (closeBracket + 1 < endpoint.Length && endpoint[closeBracket + 1] == ':')
                    UInt16.TryParse(endpoint.Substring(closeBracket + 2), out port);
                return;
            }

            var lastColon = endpoint.LastIndexOf(':');
            if (lastColon <= 0 || lastColon == endpoint.Length - 1)
            {
                host = endpoint;
                return;
            }

            host = endpoint.Substring(0, lastColon);
            UInt16.TryParse(endpoint.Substring(lastColon + 1), out port);
        }

        public void Handle(string line, ReconnectPanel reconnectPanel)
        {
            if (TryExtractEndpoint(line, out var host, out var port))
                reconnectPanel.SetRemoteEndpoint(host, port, "log");
        }
    }
}
