using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;

using Core = Hearthstone_Deck_Tracker.API.Core;
using Hearthstone_Deck_Tracker;
using Hearthstone_Deck_Tracker.Enums;
using Hearthstone_Deck_Tracker.Enums.Hearthstone;
using Hearthstone_Deck_Tracker.Utility.Logging;
using HDT_Reconnector.LogHandler;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using WPFLocalizeExtension.Engine;

namespace HDT_Reconnector
{
    /// <summary>
    /// Interaction logic for ReconnectPanel.xaml
    /// </summary>
    public partial class ReconnectPanel : UserControl, IDisposable
    {
        private Reconnector reconnect = new Reconnector();
        private DateTime lastGameStartTime;
        private const string logSearchPattern = "Hearthstone.log";
        private bool hasRunningInit = false;
        private bool logWatcherStartInProgress;
        private bool gameRunObserved;
        private DateTime nextLogSearchUtc = DateTime.MinValue;
        private int logSearchRetryDelaySeconds = 2;
        private bool logSearchBackoffReported;
        private bool logAccessErrorReported;
        private DateTime endpointClearedForGameStartTime = DateTime.MinValue;
        private bool pendingStateRestore;
        private DateTime pendingGameStartTime = DateTime.MinValue;
        private string pendingGameHandle;
        private DateTime pendingRestoreDeadlineUtc = DateTime.MinValue;
        private DateTime nextStateRestoreAttemptUtc = DateTime.MinValue;
        private bool boardSnapshotSaved;
        private bool bobsBuddyInputSaved;
        private Brush oriBrush;
        private LogWatcher connectionLogWatcher = null;
        private RoutedEventHandler updatePositionHandler;
        private Resize resize;
        private BattlegroundsBoardStat bgBoardStat = new BattlegroundsBoardStat();
        private readonly DispatcherTimer disconnectTimer;
        private readonly DispatcherTimer connectionRestoreTimer;
        private readonly int disconnectTimeout = 20; // second
        private string reconnectRemoteAddr;
        private ushort reconnectRemotePort;
        private int connectionCheckInProgress;
        private long reconnectAttemptId;
        private bool cooldownPendingAfterReconnect;
        private DateTime cooldownEndsAtUtc = DateTime.MinValue;
        private readonly DispatcherTimer cooldownVisualTimer;
        private readonly Brush cooldownBrush = FreezeBrush(Color.FromRgb(0x12, 0x14, 0x16));
        private readonly Brush hoverBrush = FreezeBrush(Color.FromRgb(0x2E, 0x34, 0x38));
        private readonly object endpointLock = new object();
        private bool endpointFromLog;
        private bool endpointUnsupported;
        private readonly PropertyChangedEventHandler localizationChangedHandler;
        private bool cooldownVisualActive;
        private bool overlaySizeHandlerRegistered;
        private bool disposed;

        public string RemoteAddr { get; private set; } = null;
        public ushort RemotePort { get; private set; } = 0;

        public ReconnectPanel()
        {
            InitializeComponent();
            localizationChangedHandler = LocalizeDictionary_PropertyChanged;
            cooldownVisualTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(200)
            };
            cooldownVisualTimer.Tick += CooldownVisualTimer_Tick;
            disconnectTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(disconnectTimeout)
            };
            disconnectTimer.Tick += DisconnectedTimeout;
            connectionRestoreTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(1)
            };
            connectionRestoreTimer.Tick += ConnectionRestoreTimer_Tick;

            try
            {
                LocalizeDictionary.Instance.PropertyChanged += localizationChangedHandler;
                Settings.Instance.Normalize();
                resize = new Resize(this, ReconnectButton, ReconnectText, Settings.Instance.reconnect);
                Visibility = Visibility.Collapsed;
                oriBrush = ReconnectButton.Background;

                ApplySettings();

                updatePositionHandler = new RoutedEventHandler((sender, e) =>
                {
                    resize.UpdatePosition();
                });

                if (!resize.RegisterWithOverlay())
                    PluginLog.Info("Reconnect overlay drag/resize is unavailable");
                Core.OverlayCanvas.AddHandler(SizeChangedEvent, updatePositionHandler);
                overlaySizeHandlerRegistered = true;
            }
            catch
            {
                LocalizeDictionary.Instance.PropertyChanged -= localizationChangedHandler;
                RemoveOverlayRegistration();
                cooldownVisualTimer.Stop();
                cooldownVisualTimer.Tick -= CooldownVisualTimer_Tick;
                disconnectTimer.Stop();
                disconnectTimer.Tick -= DisconnectedTimeout;
                connectionRestoreTimer.Stop();
                connectionRestoreTimer.Tick -= ConnectionRestoreTimer_Tick;
                throw;
            }
        }

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;
            Interlocked.Increment(ref reconnectAttemptId);
            LocalizeDictionary.Instance.PropertyChanged -= localizationChangedHandler;
            cooldownVisualTimer.Stop();
            cooldownVisualTimer.Tick -= CooldownVisualTimer_Tick;
            disconnectTimer.Stop();
            disconnectTimer.Tick -= DisconnectedTimeout;
            connectionRestoreTimer.Stop();
            connectionRestoreTimer.Tick -= ConnectionRestoreTimer_Tick;

            connectionLogWatcher?.Stop();
            connectionLogWatcher = null;
            ClearSavedReconnectState();
            ClearPendingRestore();
            RemoveOverlayRegistration();

            if (resize != null)
            {
                Settings.Instance.reconnect = resize.settings;
                Settings.Save();
            }
        }

        private void RemoveOverlayRegistration()
        {
            if (overlaySizeHandlerRegistered && updatePositionHandler != null)
            {
                try
                {
                    Core.OverlayCanvas.RemoveHandler(SizeChangedEvent, updatePositionHandler);
                }
                catch (Exception ex)
                {
                    PluginLog.Error("Could not remove overlay size handler:\n" + ex);
                }
                finally
                {
                    overlaySizeHandlerRegistered = false;
                }
            }

            try
            {
                resize?.UnregisterFromOverlay();
            }
            catch (Exception ex)
            {
                PluginLog.Error("Could not unregister reconnect overlay elements:\n" + ex);
            }
        }

        public void OnUpdate()
        {
            UpdateButtonVisibility();
            ClearEndpointForFinishedGameIfNeeded();
            UpdatePendingRestore();

            if (reconnect.Status == Reconnector.CONNECTION_STATUS.DISCONNECTED)
            {
                if (IsGameEnd())
                {
                    ClearSavedReconnectState();
                    ClearPendingRestore();
                    SetButtonText(Utils.GetLoc("Text_Reconnect"));
                    ResumeConnectionState();
                }
                else if (IsReconnectStateReady())
                {
                    SetButtonText(Utils.GetLoc("Text_Reconnect"));
                    ResumeConnectionState();
                }
            }

            // When game starts, Hearthstone generates a new log file hearthstone_yy_mm_dd_hh_mm_ss.log
            // So clear the Watcher on game exiting, and create the Watcher on game starting
            // We may miss the network disconnected log If the game exits during disconnecting,
            // but it won't be a matter since we always restore the connection on game end.
            if (Core.Game.IsRunning && !gameRunObserved)
            {
                gameRunObserved = true;
                if (reconnect.Status == Reconnector.CONNECTION_STATUS.DISCONNECTED && !disconnectTimer.IsEnabled)
                    ResumeConnectionState();
                ClearRemoteEndpoint("Hearthstone started");
                ResetLogSearchBackoff();
                nextLogSearchUtc = DateTime.UtcNow.AddSeconds(1);
            }

            if (hasRunningInit && connectionLogWatcher != null && !connectionLogWatcher.IsHealthy)
            {
                PluginLog.Info("Hearthstone log became unavailable; restarting log discovery");
                connectionLogWatcher.Stop();
                connectionLogWatcher = null;
                hasRunningInit = false;
                ClearRemoteEndpoint("log watcher became unavailable");
                ScheduleNextLogSearch();
            }

            if (Core.Game.IsRunning
                && !hasRunningInit
                && !logWatcherStartInProgress
                && DateTime.UtcNow >= nextLogSearchUtc)
            {
                var logFileName = TryGetLog();
                if (logFileName == null)
                {
                    ScheduleNextLogSearch();
                    return;
                }

                var watcher = new LogWatcher(this, logFileName);
                connectionLogWatcher = watcher;
                logWatcherStartInProgress = true;
                _ = StartLogWatcherAsync(watcher);
            }

            // Game closing
            if (!Core.Game.IsRunning && gameRunObserved)
            {
                connectionLogWatcher?.Stop();
                connectionLogWatcher = null;
                disconnectTimer.Stop();
                connectionRestoreTimer.Stop();
                cooldownPendingAfterReconnect = false;
                ClearRemoteEndpoint("Hearthstone stopped");

                if (IsAbleToReconnect())
                {
                    // A simulation of disconnecting when game is closed on any gamemode
                    var stateSaved = SaveBeforeReconnectSafely();
                    BeginPendingRestore(stateSaved);
                    lastGameStartTime = Core.Game.CurrentGameStats.StartTime;
                    reconnect.Status = Reconnector.CONNECTION_STATUS.DISCONNECTED;
                    SetButtonText(Utils.GetLoc("Text_Disconnected"));
                }

                hasRunningInit = false;
                gameRunObserved = false;
                nextLogSearchUtc = DateTime.MinValue;
                ResetLogSearchBackoff();
            }
        }

        private async Task StartLogWatcherAsync(LogWatcher watcher)
        {
            var started = false;
            try
            {
                started = await watcher.StartAsync();
            }
            catch (Exception ex)
            {
                PluginLog.Error("Unexpected Hearthstone log watcher startup failure:\n" + ex);
                watcher.Stop();
            }
            finally
            {
                if (!disposed && ReferenceEquals(connectionLogWatcher, watcher))
                {
                    if (started)
                    {
                        hasRunningInit = true;
                        ResetLogSearchBackoff();
                    }
                    else
                    {
                        connectionLogWatcher = null;
                        hasRunningInit = false;
                        ScheduleNextLogSearch();
                    }
                }
                else
                {
                    watcher.Stop();
                }

                logWatcherStartInProgress = false;
            }
        }

        private void ReconnectButton_Click(object sender, RoutedEventArgs e)
        {
            ExecuteReconnect();
        }

        public void ExecuteReconnect()
        {
            if (IsReconnectOnCooldown())
            {
                PluginLog.Info("Reconnect ignored because cooldown is active");
                return;
            }

            if (!IsAbleToReconnect())
            {
                GetRemoteEndpoint(out var ignoredAddr, out var ignoredPort);
                PluginLog.Info(String.Format(
                    "Reconnect click ignored. Remote={0}:{1}, Status={2}, GameMode={3}, GameEnded={4}",
                    ignoredAddr ?? "<null>",
                    ignoredPort,
                    reconnect.Status,
                    Core.Game.CurrentGameMode,
                    IsGameEnd()));
                return;
            }

            if (TryUpdateEndpointFromHdtMetadata() == EndpointMetadataResult.Unsupported)
            {
                PluginLog.Info("Reconnect cancelled because the current endpoint is unsupported");
                return;
            }
            GetRemoteEndpoint(out var remoteAddr, out var remotePort);
            if (String.IsNullOrWhiteSpace(remoteAddr) || remotePort == 0)
            {
                PluginLog.Info("Reconnect ignored because the game server endpoint is not known yet");
                return;
            }
            PluginLog.Info(String.Format("Reconnect clicked. Remote={0}:{1}", remoteAddr ?? "<none>", remotePort));

            var disconnectSucceeded = false;
            cooldownPendingAfterReconnect = false;
            try
            {
                var stateSaved = SaveBeforeReconnectSafely();
                BeginPendingRestore(stateSaved);
                lastGameStartTime = Core.Game.CurrentGameStats.StartTime;

                if (reconnect.Disconnect(remoteAddr, remotePort) != 0)
                {
                    ClearSavedReconnectState();
                    ClearPendingRestore();
                    return;
                }

                disconnectSucceeded = true;
                cooldownPendingAfterReconnect = true;
                reconnectRemoteAddr = remoteAddr;
                reconnectRemotePort = remotePort;
                Interlocked.Increment(ref reconnectAttemptId);

                disconnectTimer.Stop();
                disconnectTimer.Start();
                connectionRestoreTimer.Stop();
                connectionRestoreTimer.Start();

                SetButtonText(Utils.GetLoc("Text_Disconnected"));
            }
            catch (Exception ex)
            {
                PluginLog.Error("Reconnect failed:\n" + ex);
                ClearSavedReconnectState();
                ClearPendingRestore();
                cooldownEndsAtUtc = DateTime.MinValue;

                disconnectTimer.Stop();
                connectionRestoreTimer.Stop();

                StopCooldownVisual();

                if (disconnectSucceeded)
                    ResumeConnectionState();
            }
        }

        public void ApplySettings()
        {
            Settings.Instance.Normalize();
            resize.UserScale = Settings.Instance.OverlayScalePercent / 100.0;
            Opacity = Settings.Instance.OverlayOpacityPercent / 100.0;
            resize.resizeGrip.CoerceValue(VisibilityProperty);
            resize.UpdatePosition(true);
            UpdateButtonVisibility();
            if (cooldownVisualActive)
                UpdateCooldownVisual();
        }

        private void UpdateButtonVisibility()
        {
            if (!Settings.Instance.ShowReconnectButton)
            {
                Visibility = Visibility.Collapsed;
                return;
            }

            // Show reconnect button:
            // 1. When we want to resize to move it in menu
            // 2. When we're in the match
            Visibility = Core.Game.IsInMenu ? resize.resizeGrip.Visibility : Visibility.Visible;
        }

        private static Brush FreezeBrush(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }

        private void ReconnectButton_MouseEnter(object sender, MouseEventArgs e)
        {
            if (cooldownVisualActive)
                return;

            if (IsAbleToReconnect())
            {
                ReconnectButton.Background = hoverBrush;
            }
        }

        private void ReconnectButton_MouseLeave(object sender, MouseEventArgs e)
        {
            if (cooldownVisualActive)
                return;

            ReconnectButton.Background = oriBrush;
        }

        private bool IsAbleToReconnect()
        {
            return !pendingStateRestore &&
                reconnect.Status == Reconnector.CONNECTION_STATUS.CONNECTED &&
                Core.Game.CurrentGameMode != GameMode.None &&
                Core.Game.CurrentGameStats != null &&
                !IsGameEnd();
        }

        private bool IsReconnectOnCooldown()
        {
            if (Settings.Instance.ReconnectCooldownSeconds <= 0)
                return false;

            return DateTime.UtcNow < cooldownEndsAtUtc;
        }

        private void StartCooldownVisual()
        {
            cooldownVisualActive = true;
            ReconnectButton.Background = cooldownBrush;
            ReconnectButton.Cursor = Cursors.Arrow;
            UpdateCooldownVisual();
            cooldownVisualTimer.Start();
        }

        private void CooldownVisualTimer_Tick(object sender, EventArgs e)
        {
            if (!IsReconnectOnCooldown())
            {
                StopCooldownVisual();
                return;
            }

            UpdateCooldownVisual();
        }

        private void UpdateCooldownVisual()
        {
            var remaining = Math.Max(1, (int)Math.Ceiling((cooldownEndsAtUtc - DateTime.UtcNow).TotalSeconds));
            ReconnectText.Text = String.Format(Utils.GetLoc("Text_Wait"), remaining);
        }

        private void LocalizeDictionary_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (!String.IsNullOrEmpty(e.PropertyName)
                && e.PropertyName != nameof(LocalizeDictionary.Culture))
                return;

            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(RefreshLocalizedButtonText));
                return;
            }

            RefreshLocalizedButtonText();
        }

        private void RefreshLocalizedButtonText()
        {
            if (disposed)
                return;

            if (cooldownVisualActive && IsReconnectOnCooldown())
                UpdateCooldownVisual();
            else
                RestoreButtonVisual();
        }

        private void StopCooldownVisual()
        {
            cooldownVisualTimer.Stop();
            cooldownVisualActive = false;
            RestoreButtonVisual();
        }

        private void RestoreButtonVisual()
        {
            ReconnectButton.Background = oriBrush;
            ReconnectButton.Cursor = Cursors.Hand;

            if (reconnect.Status == Reconnector.CONNECTION_STATUS.DISCONNECTED)
                ReconnectText.Text = Utils.GetLoc("Text_Disconnected");
            else if (pendingStateRestore)
                ReconnectText.Text = Utils.GetLoc("Text_Restoring");
            else
                ReconnectText.Text = Utils.GetLoc("Text_Reconnect");
        }

        private void SetButtonText(string text)
        {
            if (cooldownVisualActive)
                return;

            if (reconnect.Status == Reconnector.CONNECTION_STATUS.DISCONNECTED)
                text = Utils.GetLoc("Text_Disconnected");
            else if (pendingStateRestore)
                text = Utils.GetLoc("Text_Restoring");
            ReconnectText.Text = text;
        }

        private enum EndpointMetadataResult { Missing, Available, Unsupported }

        private EndpointMetadataResult TryUpdateEndpointFromHdtMetadata()
        {
            try
            {
                lock (endpointLock)
                {
                    if (endpointUnsupported)
                        return EndpointMetadataResult.Unsupported;
                }
                var metaData = Core.Game.MetaData;
                if (metaData == null)
                    return EndpointMetadataResult.Missing;

                var serverInfo = GetMemberValue(metaData, "ServerInfo");
                if (serverInfo == null)
                    return EndpointMetadataResult.Missing;

                var address = GetMemberValue(serverInfo, "Address") as string;
                var portValue = GetMemberValue(serverInfo, "Port");
                if (String.IsNullOrWhiteSpace(address) && portValue == null)
                    return EndpointMetadataResult.Missing;

                if (!UInt16.TryParse(Convert.ToString(portValue), out var port) || port == 0
                    || !IPAddress.TryParse(address, out var parsedAddress)
                    || parsedAddress.AddressFamily != AddressFamily.InterNetwork)
                {
                    lock (endpointLock)
                    {
                        if (!endpointFromLog)
                        {
                            RemoteAddr = null;
                            RemotePort = 0;
                        }
                    }
                    return EndpointMetadataResult.Unsupported;
                }

                // ServerInfo is cached by HDT. Reading it is not a fresh endpoint event.
                // A complete log event has priority until the match/run cache is cleared.
                lock (endpointLock)
                {
                    if (endpointUnsupported)
                        return EndpointMetadataResult.Unsupported;
                    if (!endpointFromLog)
                        SetRemoteEndpoint(address, port, "HDT metadata");
                }
                return EndpointMetadataResult.Available;
            }
            catch (Exception ex)
            {
                PluginLog.Error("Error reading HDT game server endpoint:\n" + ex);
                return EndpointMetadataResult.Unsupported;
            }
        }

        private static object GetMemberValue(object instance, string name)
        {
            var bindingFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            var type = instance.GetType();
            var property = type.GetProperty(name, bindingFlags);
            if (property != null)
                return property.GetValue(instance, null);

            var field = type.GetField(name, bindingFlags);
            return field?.GetValue(instance);
        }

        public bool SetRemoteEndpoint(string address, ushort port, string source)
        {
            if (!IPAddress.TryParse(address, out var parsedAddress)
                || parsedAddress.AddressFamily != AddressFamily.InterNetwork || port == 0)
            {
                lock (endpointLock)
                {
                    RemoteAddr = null;
                    RemotePort = 0;
                    endpointUnsupported = true;
                    endpointFromLog = source != "HDT metadata";
                }
                PluginLog.Error(String.Format(
                    "Ignored unsupported non-IPv4 game server endpoint from {0}: {1}:{2}. DNS lookup is disabled.",
                    source,
                    address ?? "<null>",
                    port));
                return false;
            }

            address = parsedAddress.ToString();
            lock (endpointLock)
            {
                endpointFromLog = source != "HDT metadata";
                endpointUnsupported = false;
                if (RemoteAddr == address && RemotePort == port)
                    return true;

                RemoteAddr = address;
                RemotePort = port;
            }

            PluginLog.Info(String.Format("Using {0} game server endpoint: {1}:{2}", source, address, port));
            return true;
        }

        private void ClearRemoteEndpoint(string reason)
        {
            bool hadEndpoint;
            lock (endpointLock)
            {
                hadEndpoint = !String.IsNullOrEmpty(RemoteAddr) || RemotePort != 0;
                RemoteAddr = null;
                RemotePort = 0;
                endpointFromLog = false;
                endpointUnsupported = false;
            }

            if (hadEndpoint)
                PluginLog.Info("Cleared game server endpoint: " + reason);
        }

        private void GetRemoteEndpoint(out string address, out ushort port)
        {
            lock (endpointLock)
            {
                address = RemoteAddr;
                port = RemotePort;
            }
        }

        private void ClearEndpointForFinishedGameIfNeeded()
        {
            var gameStats = Core.Game.CurrentGameStats;
            if (gameStats == null
                || gameStats.StartTime == DateTime.MinValue
                || gameStats.EndTime <= gameStats.StartTime)
                return;

            if (gameStats.StartTime == endpointClearedForGameStartTime)
                return;

            endpointClearedForGameStartTime = gameStats.StartTime;
            ClearRemoteEndpoint("game ended");
        }

        private bool IsGameReStart()
        {
            return Core.Game.CurrentGameMode != GameMode.None &&
                Core.Game.CurrentGameStats != null &&
                Core.Game.CurrentGameStats.StartTime > lastGameStartTime;
        }

        private bool IsReconnectStateReady()
        {
            return IsGameReStart()
                && Core.Game.CurrentMode == Mode.GAMEPLAY
                && Core.Game.GameEntity != null
                && Core.Game.GetTurnNumber() > 0;
        }

        private bool IsGameEnd()
        {
            return Core.Game.CurrentGameStats != null &&
                Core.Game.CurrentGameStats.EndTime > Core.Game.CurrentGameStats.StartTime;
        }

        private void BeginPendingRestore(bool stateSaved)
        {
            var gameStats = Core.Game.CurrentGameStats;
            if (!stateSaved
                || !Core.Game.IsBattlegroundsMatch
                || gameStats == null
                || !TryGetCurrentGameHandle(out var gameHandle))
            {
                ClearSavedReconnectState();
                ClearPendingRestore();
                return;
            }

            pendingStateRestore = true;
            pendingGameStartTime = gameStats.StartTime;
            pendingGameHandle = gameHandle;
            pendingRestoreDeadlineUtc = DateTime.UtcNow.AddMinutes(2);
        }

        private void UpdatePendingRestore()
        {
            if (!pendingStateRestore)
                return;

            // Expiry/end veto restoration even if HDT became ready in the same update.
            if (IsGameEnd() || DateTime.UtcNow >= pendingRestoreDeadlineUtc)
            {
                PluginLog.Info("Saved Battlegrounds reconnect state expired before the match was ready");
                ClearSavedReconnectState();
                ClearPendingRestore();
                return;
            }

            if (IsReconnectStateReady()
                && Core.Game.CurrentGameStats.StartTime > pendingGameStartTime)
            {
                var gameStats = Core.Game.CurrentGameStats;
                if (!TryGetCurrentGameHandle(out var currentGameHandle))
                    return;
                if (!String.Equals(currentGameHandle, pendingGameHandle, StringComparison.Ordinal))
                {
                    ClearSavedReconnectState();
                    ClearPendingRestore();
                    return;
                }
                if (DateTime.UtcNow < nextStateRestoreAttemptUtc)
                    return;
                nextStateRestoreAttemptUtc = DateTime.UtcNow.AddSeconds(1);
                RestoreAfterReconnect(gameStats.GameId);
                if (!boardSnapshotSaved && !bobsBuddyInputSaved)
                {
                    ClearSavedReconnectState();
                    ClearPendingRestore();
                }
            }
        }

        private void ClearPendingRestore()
        {
            pendingStateRestore = false;
            pendingGameStartTime = DateTime.MinValue;
            pendingGameHandle = null;
            pendingRestoreDeadlineUtc = DateTime.MinValue;
            nextStateRestoreAttemptUtc = DateTime.MinValue;
            if (!disposed)
                SetButtonText(Utils.GetLoc("Text_Reconnect"));
        }

        private static bool TryGetCurrentGameHandle(out string gameHandle)
        {
            gameHandle = null;
            try
            {
                var serverInfo = GetMemberValue(Core.Game.MetaData, "ServerInfo");
                var value = serverInfo == null ? null : GetMemberValue(serverInfo, "GameHandle");
                var text = value == null ? null : Convert.ToString(value);
                if (String.IsNullOrWhiteSpace(text) || text == "0")
                    return false;

                gameHandle = text;
                return true;
            }
            catch (Exception ex)
            {
                PluginLog.Error("Could not read the current server game handle:\n" + ex);
                return false;
            }
        }

        private bool SaveBeforeReconnectSafely()
        {
            ClearSavedReconnectState();

            if (!Core.Game.IsBattlegroundsMatch)
                return false;

            try
            {
                boardSnapshotSaved = bgBoardStat.TrySaveBoardStat();
            }
            catch (Exception ex)
            {
                boardSnapshotSaved = false;
                bgBoardStat.Clear();
                PluginLog.Error("Could not save Battlegrounds board state:\n" + ex);
            }

            try
            {
                bobsBuddyInputSaved = BobsBuddyHelper.Instance.SaveInput();
            }
            catch (Exception ex)
            {
                bobsBuddyInputSaved = false;
                BobsBuddyHelper.Instance.ClearSavedInput();
                PluginLog.Error("Could not save BobsBuddy input:\n" + ex);
            }

            return boardSnapshotSaved || bobsBuddyInputSaved;
        }

        private void RestoreAfterReconnect(Guid currentGameId)
        {
            if (boardSnapshotSaved)
            {
                try
                {
                    if (bgBoardStat.RestoreBoardStat())
                        boardSnapshotSaved = false;
                }
                catch (Exception ex)
                {
                    PluginLog.Error("Could not restore Battlegrounds board state:\n" + ex);
                    boardSnapshotSaved = false;
                    bgBoardStat.Clear();
                }
            }

            if (bobsBuddyInputSaved)
            {
                try
                {
                    var result = BobsBuddyHelper.Instance.RestoreInput(currentGameId);
                    if (result != BobsBuddyHelper.RestoreResult.NotReady)
                    {
                        if (result == BobsBuddyHelper.RestoreResult.IncompatibleApi)
                            PluginLog.Error("BobsBuddy input restore: " + result);
                        else
                            PluginLog.Info("BobsBuddy input restore: " + result);
                        bobsBuddyInputSaved = false;
                        BobsBuddyHelper.Instance.ClearSavedInput();
                    }
                }
                catch (Exception ex)
                {
                    PluginLog.Error("Could not restore BobsBuddy input:\n" + ex);
                    bobsBuddyInputSaved = false;
                    BobsBuddyHelper.Instance.ClearSavedInput();
                }
            }
        }

        private void ClearSavedReconnectState()
        {
            boardSnapshotSaved = false;
            bobsBuddyInputSaved = false;
            bgBoardStat.Clear();
            BobsBuddyHelper.Instance.ClearSavedInput();
        }

        private void ResumeConnectionState()
        {
            var startCooldown = cooldownPendingAfterReconnect;
            cooldownPendingAfterReconnect = false;
            disconnectTimer.Stop();
            connectionRestoreTimer.Stop();
            Interlocked.Increment(ref reconnectAttemptId);
            reconnectRemoteAddr = null;
            reconnectRemotePort = 0;
            reconnect.ResumeConnect();
            RestoreButtonVisual();

            if (startCooldown)
                StartPostReconnectCooldown();
        }

        private void StartPostReconnectCooldown()
        {
            var cooldownSeconds = Settings.Instance.ReconnectCooldownSeconds;
            if (cooldownSeconds <= 0)
            {
                cooldownEndsAtUtc = DateTime.MinValue;
                StopCooldownVisual();
                return;
            }

            cooldownEndsAtUtc = DateTime.UtcNow.AddSeconds(cooldownSeconds);
            StartCooldownVisual();
        }

        private async void ConnectionRestoreTimer_Tick(Object sender, EventArgs e)
        {
            if (disposed || reconnect.Status != Reconnector.CONNECTION_STATUS.DISCONNECTED)
            {
                connectionRestoreTimer.Stop();
                return;
            }

            if (Interlocked.CompareExchange(ref connectionCheckInProgress, 1, 0) != 0)
                return;

            var attemptId = Interlocked.Read(ref reconnectAttemptId);
            var remoteAddress = reconnectRemoteAddr;
            var remotePort = reconnectRemotePort;
            GetRemoteEndpoint(out var currentRemoteAddress, out var currentRemotePort);
            var currentEndpointIsDifferent =
                !String.IsNullOrWhiteSpace(currentRemoteAddress)
                && currentRemotePort != 0
                && (!String.Equals(remoteAddress, currentRemoteAddress, StringComparison.Ordinal)
                    || remotePort != currentRemotePort);

            try
            {
                var connected = await Task.Run(() =>
                    reconnect.HasEstablishedConnection(remoteAddress, remotePort)
                    || (currentEndpointIsDifferent
                        && reconnect.HasEstablishedConnection(currentRemoteAddress, currentRemotePort)));

                if (disposed
                    || attemptId != Interlocked.Read(ref reconnectAttemptId)
                    || reconnect.Status != Reconnector.CONNECTION_STATUS.DISCONNECTED
                    || !connected)
                    return;

                PluginLog.Info("Hearthstone TCP connection restored.");
                SetButtonText(Utils.GetLoc("Text_Reconnect"));
                ResumeConnectionState();
            }
            catch (Exception ex)
            {
                PluginLog.Error("TCP connection check failed:\n" + ex);
            }
            finally
            {
                Interlocked.Exchange(ref connectionCheckInProgress, 0);
            }
        }

        private void DisconnectedTimeout(Object sender, EventArgs e)
        {
            disconnectTimer.Stop();
            connectionRestoreTimer.Stop();
            if (disposed)
                return;

            PluginLog.Info("Disconnect timeout.");
            SetButtonText(Utils.GetLoc("Text_Reconnect"));
            ResumeConnectionState();
        }

        private string TryGetLog()
        {
            try
            {
                var logDirectory = Path.Combine(
                    Config.Instance.HearthstoneDirectory,
                    Config.Instance.HearthstoneLogsDirectoryName);

                if (!Directory.Exists(logDirectory))
                    return null;

                var latest = new DirectoryInfo(logDirectory)
                    .EnumerateDirectories()
                    .OrderByDescending(x => x.CreationTimeUtc)
                    .FirstOrDefault();
                if (latest == null)
                    return null;

                var logFile = latest
                    .EnumerateFiles(logSearchPattern)
                    .OrderByDescending(x => x.LastWriteTimeUtc)
                    .FirstOrDefault();
                if (logFile == null)
                    return null;

                logAccessErrorReported = false;
                PluginLog.Info(String.Format("Found {0}", logFile.FullName));

                return logFile.FullName;
            }
            catch (IOException)
            {
                return null;
            }
            catch (UnauthorizedAccessException ex)
            {
                ReportLogAccessErrorOnce(ex);
                return null;
            }
            catch (ArgumentException ex)
            {
                ReportLogAccessErrorOnce(ex);
                return null;
            }
        }

        private void ScheduleNextLogSearch()
        {
            nextLogSearchUtc = DateTime.UtcNow.AddSeconds(logSearchRetryDelaySeconds);

            if (logSearchRetryDelaySeconds >= 30)
            {
                if (!logSearchBackoffReported)
                {
                    PluginLog.Info("Hearthstone.log is still unavailable; checking every 30 seconds");
                    logSearchBackoffReported = true;
                }
                return;
            }

            if (logSearchRetryDelaySeconds < 5)
                logSearchRetryDelaySeconds = 5;
            else if (logSearchRetryDelaySeconds < 10)
                logSearchRetryDelaySeconds = 10;
            else
                logSearchRetryDelaySeconds = 30;
        }

        private void ResetLogSearchBackoff()
        {
            logSearchRetryDelaySeconds = 2;
            logSearchBackoffReported = false;
            logAccessErrorReported = false;
        }

        private void ReportLogAccessErrorOnce(Exception ex)
        {
            if (logAccessErrorReported)
                return;

            logAccessErrorReported = true;
            PluginLog.Error("Could not access Hearthstone logs; retries will continue with backoff:\n" + ex);
        }
    }
}
