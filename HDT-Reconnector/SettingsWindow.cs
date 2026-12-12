using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;

namespace HDT_Reconnector
{
    internal sealed class SettingsWindow : Window
    {
        private readonly Action applySettings;
        private readonly TextBox hotkeyTextBox;

        private int opacityPercent;
        private int scalePercent;
        private int cooldownSeconds;
        private bool showReconnectButton;
        private Key hotkey;
        private HotkeyModifiers hotkeyModifiers;

        public SettingsWindow(Version version, Action applySettings, Window owner = null)
        {
            this.applySettings = applySettings;

            LoadDraft();

            var canOwn = owner != null && owner.IsVisible;
            if (canOwn)
                Owner = owner;

            Title = "REC Settings";
            Width = 420;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = canOwn ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen;

            var root = new StackPanel
            {
                Margin = new Thickness(16)
            };

            var header = new DockPanel
            {
                Margin = new Thickness(0, 0, 0, 12)
            };

            var supportButton = DonateWindow.CreateSupportButton((sender, args) =>
            {
                var dialog = new DonateWindow(this);
                dialog.ShowDialog();
            });
            DockPanel.SetDock(supportButton, Dock.Right);
            header.Children.Add(supportButton);

            var versionText = new TextBlock
            {
                FontSize = 11.5,
                VerticalAlignment = VerticalAlignment.Center
            };
            versionText.Inlines.Add(new Run("Version " + version + "  ·  ") { Foreground = SystemColors.GrayTextBrush });
            versionText.Inlines.Add(DonateWindow.CreateLink("GitHub", DonateWindow.GitHubUrl));
            header.Children.Add(versionText);

            root.Children.Add(header);

            root.Children.Add(BuildSliderRow(
                "Opacity",
                opacityPercent,
                10,
                100,
                "%",
                value => opacityPercent = value));

            root.Children.Add(BuildSliderRow(
                "Scale",
                scalePercent,
                75,
                150,
                "%",
                value => scalePercent = value));

            root.Children.Add(BuildSliderRow(
                "Cooldown",
                cooldownSeconds,
                0,
                10,
                "s",
                value => cooldownSeconds = value));

            var showButton = new CheckBox
            {
                Content = "Show reconnect button",
                IsChecked = showReconnectButton,
                Margin = new Thickness(0, 10, 0, 10)
            };
            showButton.Checked += (sender, args) => showReconnectButton = true;
            showButton.Unchecked += (sender, args) => showReconnectButton = false;
            root.Children.Add(showButton);

            var hotkeyGrid = new Grid
            {
                Margin = new Thickness(0, 2, 0, 16)
            };
            hotkeyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            hotkeyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hotkeyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            hotkeyGrid.Children.Add(new TextBlock
            {
                Text = "Hotkey",
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0)
            });

            hotkeyTextBox = new TextBox
            {
                Text = FormatHotkey(hotkeyModifiers, hotkey),
                IsReadOnly = true,
                MinWidth = 170,
                Margin = new Thickness(0, 0, 8, 0)
            };
            hotkeyTextBox.GotKeyboardFocus += (sender, args) => hotkeyTextBox.Text = "Press shortcut...";
            hotkeyTextBox.LostKeyboardFocus += (sender, args) =>
                hotkeyTextBox.Text = FormatHotkey(hotkeyModifiers, hotkey);
            hotkeyTextBox.PreviewKeyDown += HotkeyTextBox_PreviewKeyDown;
            Grid.SetColumn(hotkeyTextBox, 1);
            hotkeyGrid.Children.Add(hotkeyTextBox);

            var resetButton = new Button
            {
                Content = "Reset",
                MinWidth = 68
            };
            resetButton.Click += (sender, args) =>
            {
                hotkey = Key.R;
                hotkeyModifiers = HotkeyModifiers.Control | HotkeyModifiers.Shift;
                hotkeyTextBox.Text = FormatHotkey(hotkeyModifiers, hotkey);
            };
            Grid.SetColumn(resetButton, 2);
            hotkeyGrid.Children.Add(resetButton);

            root.Children.Add(hotkeyGrid);

            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };

            buttons.Children.Add(BuildDialogButton("Apply", (sender, args) => ApplyDraft()));
            buttons.Children.Add(BuildDialogButton("OK", (sender, args) =>
            {
                ApplyDraft();
                Close();
            }));
            var cancelButton = BuildDialogButton("Cancel", (sender, args) => Close());
            cancelButton.IsCancel = true;
            buttons.Children.Add(cancelButton);

            root.Children.Add(buttons);
            Content = root;
        }

        private void LoadDraft()
        {
            var settings = Settings.Instance;
            settings.Normalize();
            opacityPercent = settings.OverlayOpacityPercent;
            scalePercent = settings.OverlayScalePercent;
            cooldownSeconds = settings.ReconnectCooldownSeconds;
            showReconnectButton = settings.ShowReconnectButton;
            hotkey = settings.Hotkey;
            hotkeyModifiers = settings.HotkeyModifiers;
        }

        private Grid BuildSliderRow(string label, int value, int min, int max, string suffix, Action<int> update)
        {
            var grid = new Grid
            {
                Margin = new Thickness(0, 0, 0, 8)
            };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(82) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(48) });

            grid.Children.Add(new TextBlock
            {
                Text = label,
                VerticalAlignment = VerticalAlignment.Center
            });

            var valueText = new TextBlock
            {
                Text = value + suffix,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right
            };

            var slider = new Slider
            {
                Minimum = min,
                Maximum = max,
                Value = value,
                TickFrequency = 1,
                IsSnapToTickEnabled = true,
                Margin = new Thickness(0, 0, 10, 0)
            };
            slider.ValueChanged += (sender, args) =>
            {
                var rounded = (int)Math.Round(args.NewValue);
                valueText.Text = rounded + suffix;
                update(rounded);
            };
            Grid.SetColumn(slider, 1);
            grid.Children.Add(slider);

            Grid.SetColumn(valueText, 2);
            grid.Children.Add(valueText);

            return grid;
        }

        private Button BuildDialogButton(string text, RoutedEventHandler click)
        {
            var button = new Button
            {
                Content = text,
                MinWidth = 76,
                Margin = new Thickness(8, 0, 0, 0)
            };
            button.Click += click;
            return button;
        }

        private void ApplyDraft()
        {
            var settings = Settings.Instance;
            settings.OverlayOpacityPercent = opacityPercent;
            settings.OverlayScalePercent = scalePercent;
            settings.ReconnectCooldownSeconds = cooldownSeconds;
            settings.ShowReconnectButton = showReconnectButton;
            settings.Hotkey = hotkey;
            settings.HotkeyModifiers = hotkeyModifiers;
            Settings.Save();
            applySettings?.Invoke();
        }

        private void HotkeyTextBox_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (key == Key.ImeProcessed)
                key = e.ImeProcessedKey;

            if (key == Key.Tab || key == Key.Escape)
                return;

            e.Handled = true;

            if (IsModifierKey(key))
                return;

            if (key == Key.F12)
            {
                hotkeyTextBox.Text = "F12 is reserved by Windows";
                return;
            }

            var modifiers = ReadKeyboardModifiers();
            if (modifiers == HotkeyModifiers.None)
            {
                hotkeyTextBox.Text = "Hold Ctrl, Alt, Shift or Win";
                return;
            }

            hotkey = key;
            hotkeyModifiers = modifiers;
            hotkeyTextBox.Text = FormatHotkey(hotkeyModifiers, hotkey);
        }

        private static bool IsModifierKey(Key key)
        {
            return key == Key.LeftCtrl ||
                key == Key.RightCtrl ||
                key == Key.LeftShift ||
                key == Key.RightShift ||
                key == Key.LeftAlt ||
                key == Key.RightAlt ||
                key == Key.LWin ||
                key == Key.RWin;
        }

        private static HotkeyModifiers ReadKeyboardModifiers()
        {
            var result = HotkeyModifiers.None;
            if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
                result |= HotkeyModifiers.Control;
            if ((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift)
                result |= HotkeyModifiers.Shift;
            if ((Keyboard.Modifiers & ModifierKeys.Alt) == ModifierKeys.Alt)
                result |= HotkeyModifiers.Alt;
            if ((Keyboard.Modifiers & ModifierKeys.Windows) == ModifierKeys.Windows)
                result |= HotkeyModifiers.Windows;
            return result;
        }

        internal static string FormatHotkey(HotkeyModifiers modifiers, Key key)
        {
            if (key == Key.None)
                return "None";

            var text = string.Empty;
            if ((modifiers & HotkeyModifiers.Control) == HotkeyModifiers.Control)
                text += "Ctrl+";
            if ((modifiers & HotkeyModifiers.Shift) == HotkeyModifiers.Shift)
                text += "Shift+";
            if ((modifiers & HotkeyModifiers.Alt) == HotkeyModifiers.Alt)
                text += "Alt+";
            if ((modifiers & HotkeyModifiers.Windows) == HotkeyModifiers.Windows)
                text += "Win+";

            return text + key;
        }
    }
}
