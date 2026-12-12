using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace HDT_Reconnector
{
    internal sealed class DonateWindow : Window
    {
        internal const string GitHubUrl = "https://github.com/testd1111/HDT-Reconnector";
        internal const string BoostyUrl = "https://boosty.to/numbereleven";
        private const string BoostyDisplay = "boosty.to/numbereleven";
        private const string TonWalletAddress = "UQCPR4mSZ_FgQ54Ng-0pHg8ZuBA3OtPQFccw9CKCyFGWBPFU";
        private const string TonQrUri = "pack://application:,,,/HDT-Reconnector;component/Resources/ton-qr.png";

        private static readonly Brush WindowBg = Freeze(Color.FromRgb(0x12, 0x16, 0x1C));
        private static readonly Brush CardBg = Freeze(Color.FromRgb(0x1A, 0x20, 0x29));
        private static readonly Brush CardBorder = Freeze(Color.FromRgb(0x28, 0x32, 0x40));
        private static readonly Brush ControlBg = Freeze(Color.FromRgb(0x14, 0x19, 0x21));
        private static readonly Brush ControlBorder = Freeze(Color.FromRgb(0x34, 0x41, 0x52));
        private static readonly Brush PrimaryText = Freeze(Color.FromRgb(0xEC, 0xF1, 0xF8));
        private static readonly Brush MutedText = Freeze(Color.FromRgb(0x93, 0xA0, 0xB2));
        private static readonly Brush SecondaryBtnBg = Freeze(Color.FromRgb(0x23, 0x2B, 0x36));
        private static readonly Brush SecondaryBtnHoverBg = Freeze(Color.FromRgb(0x2D, 0x37, 0x46));
        private static readonly Brush SecondaryBtnBorder = Freeze(Color.FromRgb(0x3A, 0x47, 0x59));
        private static readonly Brush PrimaryBtnBg = Freeze(Color.FromRgb(0x1F, 0x6F, 0xEB));
        private static readonly Brush PrimaryBtnHoverBg = Freeze(Color.FromRgb(0x38, 0x8B, 0xFD));
        internal static readonly Brush AccentBrush = Freeze(Color.FromRgb(0x4C, 0xC2, 0xFF));
        internal static readonly Brush GoldAccent = Freeze(Color.FromRgb(0xFF, 0xC2, 0x3A));
        private static readonly Brush DonateBtnBg = Freeze(Color.FromRgb(0x2A, 0x23, 0x16));
        private static readonly Brush DonateBtnHoverBg = Freeze(Color.FromRgb(0x36, 0x2D, 0x1C));
        private static readonly Brush DonateBtnBorder = Freeze(Color.FromRgb(0x9C, 0x7A, 0x2E));
        private static readonly Brush DonateBtnText = Freeze(Color.FromRgb(0xFF, 0xD4, 0x66));

        private readonly DispatcherTimer copyResetTimer;
        private readonly Button copyButton;

        public DonateWindow(Window owner)
        {
            var canOwn = owner != null && owner.IsVisible;
            if (canOwn)
                Owner = owner;
            Title = "Support development";
            Width = 500;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = canOwn ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen;
            ShowInTaskbar = false;
            Background = WindowBg;
            Foreground = PrimaryText;
            FontFamily = new FontFamily("Segoe UI");

            if (owner?.Icon != null)
                Icon = owner.Icon;

            copyResetTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            copyResetTimer.Tick += (s, e) =>
            {
                copyResetTimer.Stop();
                if (copyButton != null)
                    copyButton.Content = "Copy";
            };
            Closed += (s, e) => copyResetTimer.Stop();

            var root = new StackPanel { Margin = new Thickness(18) };

            root.Children.Add(new TextBlock
            {
                Text = "Support HDT-Reconnector",
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                Foreground = GoldAccent,
                Margin = new Thickness(0, 0, 0, 6)
            });

            root.Children.Add(new TextBlock
            {
                Text = "If you find this project useful, you can support its continued development.",
                TextWrapping = TextWrapping.Wrap,
                Foreground = MutedText,
                FontSize = 12.5,
                Margin = new Thickness(0, 0, 0, 14)
            });

            // Boosty card
            var boostyGrid = new Grid();
            boostyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            boostyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var boostyInfo = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            boostyInfo.Children.Add(new TextBlock
            {
                Text = "Boosty",
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = PrimaryText
            });
            var boostyLinkText = new TextBlock { FontSize = 12, Margin = new Thickness(0, 2, 0, 0) };
            boostyLinkText.Inlines.Add(CreateLink(BoostyDisplay, BoostyUrl));
            boostyInfo.Children.Add(boostyLinkText);
            boostyGrid.Children.Add(boostyInfo);

            var boostyButton = CreateStyledButton(
                "Open Boosty",
                PrimaryBtnBg,
                PrimaryBtnHoverBg,
                PrimaryBtnBg,
                Brushes.White,
                new Thickness(14, 7, 14, 7));
            boostyButton.VerticalAlignment = VerticalAlignment.Center;
            boostyButton.Click += (s, e) => OpenExternalUrl(BoostyUrl);
            Grid.SetColumn(boostyButton, 1);
            boostyGrid.Children.Add(boostyButton);
            root.Children.Add(CreateCard(boostyGrid));

            // Telegram Wallet (USDT on TON) card
            var tonStack = new StackPanel();
            tonStack.Children.Add(new TextBlock
            {
                Text = "Telegram Wallet",
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = PrimaryText
            });
            tonStack.Children.Add(new TextBlock
            {
                Text = "USDT on the TON network",
                FontSize = 12,
                Foreground = MutedText,
                Margin = new Thickness(0, 2, 0, 12)
            });

            var qrImage = TryLoadTonQrImage();
            if (qrImage != null)
            {
                var image = new Image
                {
                    Source = qrImage,
                    Width = 180,
                    Height = 180,
                    Stretch = Stretch.Uniform
                };
                RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
                tonStack.Children.Add(new Border
                {
                    Background = Brushes.White,
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(10),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 0, 0, 12),
                    Child = image
                });
            }

            var walletGrid = new Grid();
            walletGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            walletGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var addressBox = new TextBox
            {
                Text = TonWalletAddress,
                IsReadOnly = true,
                FontFamily = new FontFamily("Consolas"),
                FontSize = 11.5,
                Background = ControlBg,
                Foreground = PrimaryText,
                BorderBrush = ControlBorder,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 6, 8, 6),
                VerticalContentAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            };
            addressBox.GotKeyboardFocus += (s, e) => addressBox.SelectAll();
            addressBox.PreviewMouseLeftButtonDown += (s, e) =>
            {
                if (!addressBox.IsKeyboardFocusWithin)
                {
                    e.Handled = true;
                    addressBox.Focus();
                }
            };
            walletGrid.Children.Add(addressBox);

            copyButton = CreateStyledButton(
                "Copy",
                SecondaryBtnBg,
                SecondaryBtnHoverBg,
                SecondaryBtnBorder,
                PrimaryText,
                new Thickness(12, 6, 12, 6));
            copyButton.MinWidth = 92;
            copyButton.VerticalAlignment = VerticalAlignment.Center;
            copyButton.Click += CopyAddress_Click;
            Grid.SetColumn(copyButton, 1);
            walletGrid.Children.Add(copyButton);

            tonStack.Children.Add(walletGrid);
            root.Children.Add(CreateCard(tonStack));

            // Footer
            var footer = new DockPanel { Margin = new Thickness(0, 2, 0, 0) };
            var closeButton = CreateStyledButton(
                "Close",
                SecondaryBtnBg,
                SecondaryBtnHoverBg,
                SecondaryBtnBorder,
                PrimaryText,
                new Thickness(12, 6, 12, 6));
            closeButton.IsCancel = true;
            closeButton.MinWidth = 88;
            closeButton.Click += (s, e) => Close();
            DockPanel.SetDock(closeButton, Dock.Right);
            footer.Children.Add(closeButton);

            var thanks = new TextBlock
            {
                Foreground = MutedText,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center
            };
            thanks.Inlines.Add(new Run("Thank you for your support!  "));
            thanks.Inlines.Add(CreateLink("GitHub", GitHubUrl));
            footer.Children.Add(thanks);
            root.Children.Add(footer);

            Content = root;
        }

        internal static Button CreateSupportButton(RoutedEventHandler onClick)
        {
            var heart = new Path
            {
                Width = 11,
                Height = 10,
                Stretch = Stretch.Uniform,
                Fill = GoldAccent,
                Margin = new Thickness(0, 1, 6, 0),
                Data = Geometry.Parse("M12,21.35L10.55,20.03C5.4,15.36 2,12.27 2,8.5C2,5.41 4.42,3 7.5,3C9.24,3 10.91,3.81 12,5.08C13.09,3.81 14.76,3 16.5,3C19.58,3 22,5.41 22,8.5C22,12.27 18.6,15.36 13.45,20.03L12,21.35Z")
            };
            var label = new TextBlock
            {
                Text = "Support",
                Foreground = DonateBtnText,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            var content = new StackPanel { Orientation = Orientation.Horizontal };
            content.Children.Add(heart);
            content.Children.Add(label);

            var button = CreateStyledButton(
                content,
                DonateBtnBg,
                DonateBtnHoverBg,
                DonateBtnBorder,
                DonateBtnText,
                new Thickness(10, 4, 10, 4));
            button.ToolTip = "Support development (Boosty / USDT TON)";
            button.Click += onClick;
            return button;
        }

        internal static Hyperlink CreateLink(string text, string url)
        {
            var link = new Hyperlink(new Run(text))
            {
                Foreground = AccentBrush,
                ToolTip = url
            };
            link.Click += (s, e) => OpenExternalUrl(url);
            return link;
        }

        internal static void OpenExternalUrl(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
                || !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = uri.AbsoluteUri,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                PluginLog.Error("Could not open link (" + ex.GetType().Name + "): " + ex.Message);
            }
        }

        private void CopyAddress_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Clipboard.SetText(TonWalletAddress);
                copyButton.Content = "Copied!";
                copyResetTimer.Stop();
                copyResetTimer.Start();
            }
            catch (Exception ex)
            {
                PluginLog.Error("Could not copy TON address to clipboard: " + ex.Message);
            }
        }

        private static BitmapImage TryLoadTonQrImage()
        {
            try
            {
                var image = new BitmapImage();
                image.BeginInit();
                image.UriSource = new Uri(TonQrUri, UriKind.Absolute);
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.EndInit();
                image.Freeze();
                return image;
            }
            catch (Exception ex)
            {
                PluginLog.Error("Could not load embedded TON QR image: " + ex.Message);
                return null;
            }
        }

        private static Button CreateStyledButton(
            object content,
            Brush background,
            Brush hoverBackground,
            Brush borderBrush,
            Brush foreground,
            Thickness padding)
        {
            var borderFactory = new FrameworkElementFactory(typeof(Border), "Bd");
            borderFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            borderFactory.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
            borderFactory.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
            borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
            borderFactory.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));

            var presenterFactory = new FrameworkElementFactory(typeof(ContentPresenter));
            presenterFactory.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            presenterFactory.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            borderFactory.AppendChild(presenterFactory);

            var template = new ControlTemplate(typeof(Button)) { VisualTree = borderFactory };
            var hoverTrigger = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hoverTrigger.Setters.Add(new Setter(Border.BackgroundProperty, hoverBackground, "Bd"));
            template.Triggers.Add(hoverTrigger);

            return new Button
            {
                Content = content,
                Background = background,
                BorderBrush = borderBrush,
                BorderThickness = new Thickness(1),
                Foreground = foreground,
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Padding = padding,
                Cursor = Cursors.Hand,
                Template = template
            };
        }

        private static Border CreateCard(UIElement child)
        {
            return new Border
            {
                Background = CardBg,
                BorderBrush = CardBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(14, 12, 14, 12),
                Margin = new Thickness(0, 0, 0, 12),
                Child = child
            };
        }

        private static Brush Freeze(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }
    }
}
