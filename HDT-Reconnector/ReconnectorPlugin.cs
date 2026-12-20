using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;

using System.Windows.Controls;
using Hearthstone_Deck_Tracker.Plugins;
using Hearthstone_Deck_Tracker.API;
using MahApps.Metro.Controls.Dialogs;
using Hearthstone_Deck_Tracker.Utility.Logging;

using HDT_Reconnector.LogHandler;
using HDT_Reconnector.Native;

namespace HDT_Reconnector
{
    public class ReconnectorPlugin : IPlugin
    {
        private static readonly Version AssemblyVersion = typeof(ReconnectorPlugin).Assembly.GetName().Version;
        private static readonly Version PluginVersion = AssemblyVersion.Build > 0
            ? new Version(AssemblyVersion.Major, AssemblyVersion.Minor, AssemblyVersion.Build)
            : new Version(AssemblyVersion.Major, AssemblyVersion.Minor);

        public string Name => "REC";

        public string Description => "Quickly skip hearthstone animation by disconnecting and reconnecting\n\nFor more information and updates, check out:\n" + DonateWindow.GitHubUrl;

        public string ButtonText => "Settings";

        public string Author => "Hypervisor";

        public Version Version => PluginVersion;

        public MenuItem MenuItem { get; private set; }

        private ReconnectPanel reconnectPanel;
        private HotkeyManager hotkeyManager;
        private SettingsWindow settingsWindow;
        private MenuItem enabledMenuItem;
        private MenuItem showButtonMenuItem;
        private bool updatingMenu;

        public void OnButtonPress()
        {
            ShowSettingsWindow();
        }

        public void OnLoad()
        {
            Settings.Load();
            hotkeyManager = new HotkeyManager();
            hotkeyManager.Pressed += HotkeyManager_Pressed;
            CreateMenuItem();
            EnablePlugin();
        }

        public void OnUnload()
        {
            DisablePlugin();
            settingsWindow?.Close();
            hotkeyManager?.Dispose();
            hotkeyManager = null;
        }

        public void OnUpdate()
        {
            reconnectPanel?.OnUpdate();
        }

        private void CreateMenuItem()
        {
            MenuItem = new MenuItem()
            {
                Header = "REC"
            };

            MenuItem.Items.Add(new MenuItem
            {
                Header = "Version " + Version,
                FontSize = 11,
                IsEnabled = false
            });

            enabledMenuItem = new MenuItem
            {
                Header = "Enabled",
                IsCheckable = true,
                StaysOpenOnClick = true
            };
            enabledMenuItem.Checked += (sender, args) =>
            {
                if (updatingMenu)
                    return;
                EnablePlugin();
            };
            enabledMenuItem.Unchecked += (sender, args) =>
            {
                if (updatingMenu)
                    return;
                DisablePlugin();
            };
            MenuItem.Items.Add(enabledMenuItem);

            var settingsMenuItem = new MenuItem
            {
                Header = "Options..."
            };
            settingsMenuItem.Click += (sender, args) => ShowSettingsWindow();
            MenuItem.Items.Add(settingsMenuItem);

            showButtonMenuItem = new MenuItem
            {
                Header = "Show reconnect button",
                IsCheckable = true,
                IsChecked = Settings.Instance.ShowReconnectButton,
                StaysOpenOnClick = true
            };
            showButtonMenuItem.Checked += (sender, args) => SetShowButton(true);
            showButtonMenuItem.Unchecked += (sender, args) => SetShowButton(false);
            MenuItem.Items.Add(showButtonMenuItem);

            MenuItem.Items.Add(new Separator());

            var donateMenuItem = new MenuItem
            {
                Header = "Support development..."
            };
            donateMenuItem.Click += (sender, args) => ShowDonateWindow();
            MenuItem.Items.Add(donateMenuItem);

            var githubMenuItem = new MenuItem
            {
                Header = "GitHub"
            };
            githubMenuItem.Click += (sender, args) => DonateWindow.OpenExternalUrl(DonateWindow.GitHubUrl);
            MenuItem.Items.Add(githubMenuItem);
        }

        private void SetShowButton(bool show)
        {
            if (updatingMenu)
                return;

            Settings.Instance.ShowReconnectButton = show;
            Settings.Save();
            ApplyRuntimeSettings();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private async void ShowNotElevatedMessage()
        {
            try
            {
                await Core.MainWindow.ShowMessageAsync("Permission Denied", "Restart with admin privilege to enable reconnect feature");
            }
            catch (Exception ex)
            {
                PluginLog.Error("Failed to display permission denied dialog:\n" + ex);
            }
        }

        private void EnablePlugin()
        {
            try
            {
                if (!Utils.IsElevated())
                {
                    UpdateMenuState(false);
                    ShowNotElevatedMessage();
                    return;
                }

                if (reconnectPanel == null)
                {
                    var panel = new ReconnectPanel(applyInitialSettings: false);
                    try
                    {
                        Core.OverlayCanvas.Children.Add(panel);
                        reconnectPanel = panel;
                    }
                    catch
                    {
                        try
                        {
                            Core.OverlayCanvas.Children.Remove(panel);
                        }
                        finally
                        {
                            panel.Dispose();
                        }
                        throw;
                    }
                }

                ApplyRuntimeSettings();
                UpdateMenuState(true);
            }
            catch (Exception ex)
            {
                try
                {
                    DisablePlugin();
                }
                catch (Exception cleanupException)
                {
                    PluginLog.Error("Plugin cleanup failed after initialization error:\n" + cleanupException);
                }

                UpdateMenuState(false);
                PluginLog.Error(ex);
            }
        }

        private void DisablePlugin()
        {
            hotkeyManager?.Unregister();

            if (reconnectPanel != null)
            {
                var panel = reconnectPanel;
                reconnectPanel = null;
                try
                {
                    Core.OverlayCanvas.Children.Remove(panel);
                }
                catch (Exception ex)
                {
                    PluginLog.Error("Could not remove reconnect panel from overlay:\n" + ex);
                }
                finally
                {
                    panel.Dispose();
                }
            }

            UpdateMenuState(false);
        }

        private void ApplyRuntimeSettings()
        {
            Settings.Instance.Normalize();
            UpdateMenuState(reconnectPanel != null);

            reconnectPanel?.ApplySettings();

            if (reconnectPanel == null || settingsWindow != null)
            {
                hotkeyManager?.Unregister();
                return;
            }

            if (hotkeyManager != null
                && !hotkeyManager.Register(Settings.Instance.Hotkey, Settings.Instance.HotkeyModifiers))
            {
                PluginLog.Error("Configured reconnect hotkey could not be registered");
            }
        }

        private void UpdateMenuState(bool enabled)
        {
            updatingMenu = true;
            try
            {
                if (enabledMenuItem != null)
                    enabledMenuItem.IsChecked = enabled;
                if (showButtonMenuItem != null)
                    showButtonMenuItem.IsChecked = Settings.Instance.ShowReconnectButton;
            }
            finally
            {
                updatingMenu = false;
            }
        }

        private void HotkeyManager_Pressed()
        {
            var dispatcher = Core.MainWindow?.Dispatcher;
            if (dispatcher == null || dispatcher.HasShutdownStarted)
                return;

            if (dispatcher.CheckAccess())
                reconnectPanel?.ExecuteReconnect();
            else
                dispatcher.BeginInvoke(new Action(() => reconnectPanel?.ExecuteReconnect()));
        }

        private void ShowDonateWindow()
        {
            var dialog = new DonateWindow(Core.MainWindow);
            dialog.ShowDialog();
        }

        private void ShowSettingsWindow()
        {
            if (settingsWindow != null)
            {
                settingsWindow.Activate();
                return;
            }

            var window = new SettingsWindow(Version, ApplyRuntimeSettings, Core.MainWindow);

            hotkeyManager?.Unregister();
            settingsWindow = window;
            settingsWindow.Closed += (sender, args) =>
            {
                settingsWindow = null;
                ApplyRuntimeSettings();
            };

            try
            {
                settingsWindow.Show();
            }
            catch
            {
                settingsWindow = null;
                ApplyRuntimeSettings();
                throw;
            }
        }
    }
}
