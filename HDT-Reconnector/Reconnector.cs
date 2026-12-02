using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Net;
using System.Net.Sockets;

using HDT_Reconnector.Native;
using Hearthstone_Deck_Tracker.Utility.Logging;

namespace HDT_Reconnector
{
    public class Reconnector
    {
        private const string hsName = "Hearthstone";
        private bool tcpInspectionErrorReported;

        public CONNECTION_STATUS Status { get; set; } = CONNECTION_STATUS.CONNECTED;

        public enum CONNECTION_STATUS
        {
            DISCONNECTED,
            CONNECTED
        }

        public void ResumeConnect()
        {
            Status = CONNECTION_STATUS.CONNECTED;
            PluginLog.Info("Reconnecting...");
        }

        public int Disconnect(string addr, ushort port)
        {
            IntPtr hsTcpRowPtr = IntPtr.Zero;

            try
            {
                if (!TryGetReconnectTcp(addr, port, out var hsTcpRow))
                {
                    PluginLog.Error("No established Hearthstone TCP connection found");
                    return 1;
                }

                hsTcpRow.state = (uint)Iphlpapi.MIB_TCP_STATE.MIB_TCP_STATE_DELETE_TCB;

                hsTcpRowPtr = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(Iphlpapi.MIB_TCPROW)));
                Marshal.StructureToPtr(hsTcpRow, hsTcpRowPtr, false);

                Iphlpapi.SetTcpErrorCode ret = (Iphlpapi.SetTcpErrorCode)Iphlpapi.SetTcpEntry(hsTcpRowPtr);

                switch (ret)
                {
                    case Iphlpapi.SetTcpErrorCode.NO_ERROR:
                        PluginLog.Info("Disconnect successfully");
                        Status = CONNECTION_STATUS.DISCONNECTED;
                        return 0;
                    case Iphlpapi.SetTcpErrorCode.ERROR_ACCESS_DENIED:
                        PluginLog.Error("Access denied");
                        break;
                    case Iphlpapi.SetTcpErrorCode.ERROR_INVALID_PARAMETER:
                        PluginLog.Error("Invalid parameter");
                        break;
                    case Iphlpapi.SetTcpErrorCode.ERROR_NOT_ELEVATED:
                        PluginLog.Error("Not elevated");
                        break;
                    case Iphlpapi.SetTcpErrorCode.ERROR_NOT_SUPPORTED:
                        PluginLog.Error("Not supported");
                        break;
                    default:
                        PluginLog.Error("SetTcpEntry failed: " + ret);
                        break;
                }
                return 1;
            }
            catch (Exception ex)
            {
                PluginLog.Error("TCP disconnect failed:\n" + ex);
                return 1;
            }
            finally
            {
                if (hsTcpRowPtr != IntPtr.Zero)
                    Marshal.FreeHGlobal(hsTcpRowPtr);
            }
        }

        private Process[] GetProcess(string name = null)
        {
            if (name != null)
            {
                return Process.GetProcessesByName(name);
            }

            return Process.GetProcesses();
        }

        private (Iphlpapi.MIB_TCPROW, int) GetHsTcpConnection(
            List<Iphlpapi.MIB_TCPROW_OWNER_PID> tcprows,
            Process[] processes,
            IPAddress expectedAddress,
            ushort port,
            bool logResult,
            bool requireSingleMatch)
        {
            Dictionary<uint, string> pidToName = new Dictionary<uint, string>();
            Iphlpapi.MIB_TCPROW tcpRow = new Iphlpapi.MIB_TCPROW();
            int currentSessionId;

            using (var currentProcess = Process.GetCurrentProcess())
            {
                currentSessionId = currentProcess.SessionId;
            }

            foreach (Process process in processes)
            {
                try
                {
                    if (process.SessionId == currentSessionId)
                        pidToName[(uint)process.Id] = process.ProcessName;
                }
                catch (InvalidOperationException)
                {
                    // The process exited while the TCP table was being inspected.
                }
                catch (System.ComponentModel.Win32Exception)
                {
                    // Ignore processes whose session information cannot be queried.
                }
            }

            var candidates = new List<Iphlpapi.MIB_TCPROW_OWNER_PID>();
            foreach (var tcpRowCandidate in tcprows)
            {
                if (pidToName.ContainsKey(tcpRowCandidate.ProcessId)
                    && tcpRowCandidate.State == Iphlpapi.MIB_TCP_STATE.MIB_TCP_STATE_ESTAB
                    && tcpRowCandidate.RemotePort == port
                    && tcpRowCandidate.RemoteAddress.Equals(expectedAddress))
                {
                    candidates.Add(tcpRowCandidate);
                }
            }

            if (requireSingleMatch ? candidates.Count != 1 : candidates.Count == 0)
            {
                if (logResult)
                {
                    PluginLog.Error(String.Format(
                        "Expected exactly one Hearthstone TCP connection for {0}:{1} in Windows session {2}, found {3}. Disconnect cancelled.",
                        expectedAddress,
                        port,
                        currentSessionId,
                        candidates.Count));
                }
                return (tcpRow, 1);
            }

            var selected = candidates[0];
            if (logResult)
            {
                PluginLog.Info(String.Format(
                    "Found TCP connection in {0}: {1}:{2}",
                    pidToName[selected.ProcessId],
                    selected.RemoteAddress,
                    selected.RemotePort));
            }

            tcpRow.localAddr = selected.localAddr;
            tcpRow.localPort = selected.localPort;
            tcpRow.remoteAddr = selected.remoteAddr;
            tcpRow.remotePort = selected.remotePort;

            return (tcpRow, 0);
        }

        public bool HasEstablishedConnection(string addr, ushort port)
        {
            if (string.IsNullOrWhiteSpace(addr)
                || port == 0
                || !IPAddress.TryParse(addr, out var expectedAddress)
                || expectedAddress.AddressFamily != AddressFamily.InterNetwork)
                return false;

            Process[] hsProcesses = Array.Empty<Process>();
            try
            {
                hsProcesses = GetProcess(hsName);
                var exact = GetHsTcpConnection(
                    Iphlpapi.GetAllTCPConnections(),
                    hsProcesses,
                    expectedAddress,
                    port,
                    false,
                    false);
                tcpInspectionErrorReported = false;
                return exact.Item2 == 0;
            }
            catch (Exception ex)
            {
                if (!tcpInspectionErrorReported)
                {
                    tcpInspectionErrorReported = true;
                    PluginLog.Error("Could not inspect reconnect TCP state; polling will continue:\n" + ex);
                }
                return false;
            }
            finally
            {
                foreach (var process in hsProcesses)
                    process.Dispose();
            }
        }

        private bool TryGetReconnectTcp(string addr, ushort port, out Iphlpapi.MIB_TCPROW hsTcpRow)
        {
            hsTcpRow = new Iphlpapi.MIB_TCPROW();

            if (string.IsNullOrWhiteSpace(addr) || port == 0)
            {
                PluginLog.Error("Game server endpoint is not available. Disconnect was cancelled.");
                return false;
            }

            if (!IPAddress.TryParse(addr, out var expectedAddress)
                || expectedAddress.AddressFamily != AddressFamily.InterNetwork)
            {
                PluginLog.Error(String.Format(
                    "Unsupported non-IPv4 game server endpoint '{0}:{1}'. DNS lookup is disabled; disconnect was cancelled.",
                    addr,
                    port));
                return false;
            }

            List<Iphlpapi.MIB_TCPROW_OWNER_PID> tcprows = Iphlpapi.GetAllTCPConnections();
            Process[] hsProcesses = GetProcess(hsName);

            try
            {
                var exact = GetHsTcpConnection(tcprows, hsProcesses, expectedAddress, port, true, true);
                hsTcpRow = exact.Item1;
                if (exact.Item2 == 0)
                    return true;

                PluginLog.Error(String.Format("No exact Hearthstone TCP connection found for {0}:{1}", expectedAddress, port));
                return false;
            }
            finally
            {
                foreach (var process in hsProcesses)
                    process.Dispose();
            }
        }
    }
}
