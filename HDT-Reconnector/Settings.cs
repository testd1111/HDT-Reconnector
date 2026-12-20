using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Input;
using System.Xml;
using Hearthstone_Deck_Tracker;

namespace HDT_Reconnector
{
    public class ResizeSettings
    {
        public double Height;
        public double Width;
        public double FontSize;
        public double Top;
        public double Left;
    }

    public class Settings
    {

        private static Settings _settings;
        public ResizeSettings reconnect = new ResizeSettings();
        public int OverlayOpacityPercent = 100;
        public int OverlayScalePercent = 100;
        public int ReconnectCooldownSeconds = 2;
        public bool ShowReconnectButton = true;
        public Key Hotkey = Key.R;
        public HotkeyModifiers HotkeyModifiers = HotkeyModifiers.Control | HotkeyModifiers.Shift;

        public Settings()
        {
            reconnect.Height = 40;
            reconnect.Width = 140;
            reconnect.Top = 1080 * 90 / 100;
            reconnect.Left = 1920 - reconnect.Width;
            reconnect.FontSize = 20;

        }

        public static Settings Instance
		{
			get
			{
				if (_settings == null)
				{
					_settings = new Settings();
				}

				return _settings;
			}
		}

        public static void Load()
        {
            string path = Path.Combine(Config.AppDataPath, "reconnector.xml");
            if (File.Exists(path))
            {
                try
                {
                    _settings = LoadFromXml(path);
                    Instance.Normalize();
                }
                catch(Exception ex)
                {
                    PluginLog.Error("Error loading plugin settings:\n" + ex);
                }
            }
        }

        public static void Save()
        {
            string path = Path.Combine(Config.AppDataPath, "reconnector.xml");
            try
            {
                Instance.Normalize();
                SaveToXml(path, Instance);
            }
            catch(Exception ex)
            {
                PluginLog.Error("Error saving plugin settings:\n" + ex);
            }
        }

        private static Settings LoadFromXml(string path)
        {
            var settings = new Settings();
            var readerSettings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                IgnoreComments = true,
                IgnoreWhitespace = true
            };

            using (var reader = XmlReader.Create(path, readerSettings))
            {
                if (reader.MoveToContent() != XmlNodeType.Element || reader.IsEmptyElement)
                    return settings;

                reader.ReadStartElement();
                while (reader.MoveToContent() == XmlNodeType.Element)
                {
                    switch (reader.LocalName)
                    {
                        case "reconnect":
                            ReadReconnectSettings(reader, settings.reconnect);
                            break;
                        case "OverlayOpacityPercent":
                            settings.OverlayOpacityPercent = ParseInt(reader.ReadElementContentAsString(), settings.OverlayOpacityPercent);
                            break;
                        case "OverlayScalePercent":
                            settings.OverlayScalePercent = ParseInt(reader.ReadElementContentAsString(), settings.OverlayScalePercent);
                            break;
                        case "ReconnectCooldownSeconds":
                            settings.ReconnectCooldownSeconds = ParseInt(reader.ReadElementContentAsString(), settings.ReconnectCooldownSeconds);
                            break;
                        case "ShowReconnectButton":
                            settings.ShowReconnectButton = ParseBool(reader.ReadElementContentAsString(), settings.ShowReconnectButton);
                            break;
                        case "Hotkey":
                            settings.Hotkey = ParseKey(reader.ReadElementContentAsString(), settings.Hotkey);
                            break;
                        case "HotkeyModifiers":
                            settings.HotkeyModifiers = ParseModifiers(reader.ReadElementContentAsString(), settings.HotkeyModifiers);
                            break;
                        default:
                            reader.Skip();
                            break;
                    }
                }
            }

            return settings;
        }

        private static void ReadReconnectSettings(XmlReader reader, ResizeSettings target)
        {
            if (reader.IsEmptyElement)
            {
                reader.ReadStartElement();
                return;
            }

            reader.ReadStartElement();
            while (reader.MoveToContent() == XmlNodeType.Element)
            {
                switch (reader.LocalName)
                {
                    case "Height":
                        target.Height = ParseDouble(reader.ReadElementContentAsString(), target.Height);
                        break;
                    case "Width":
                        target.Width = ParseDouble(reader.ReadElementContentAsString(), target.Width);
                        break;
                    case "FontSize":
                        target.FontSize = ParseDouble(reader.ReadElementContentAsString(), target.FontSize);
                        break;
                    case "Top":
                        target.Top = ParseDouble(reader.ReadElementContentAsString(), target.Top);
                        break;
                    case "Left":
                        target.Left = ParseDouble(reader.ReadElementContentAsString(), target.Left);
                        break;
                    default:
                        reader.Skip();
                        break;
                }
            }

            if (reader.NodeType == XmlNodeType.EndElement)
                reader.ReadEndElement();
        }

        private static void SaveToXml(string path, Settings settings)
        {
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            var writerSettings = new XmlWriterSettings
            {
                Indent = true,
                Encoding = new UTF8Encoding(false)
            };

            using (var writer = XmlWriter.Create(path, writerSettings))
            {
                writer.WriteStartDocument();
                writer.WriteStartElement("Settings");

                writer.WriteStartElement("reconnect");
                writer.WriteElementString("Height", settings.reconnect.Height.ToString("R", CultureInfo.InvariantCulture));
                writer.WriteElementString("Width", settings.reconnect.Width.ToString("R", CultureInfo.InvariantCulture));
                writer.WriteElementString("FontSize", settings.reconnect.FontSize.ToString("R", CultureInfo.InvariantCulture));
                writer.WriteElementString("Top", settings.reconnect.Top.ToString("R", CultureInfo.InvariantCulture));
                writer.WriteElementString("Left", settings.reconnect.Left.ToString("R", CultureInfo.InvariantCulture));
                writer.WriteEndElement();

                writer.WriteElementString("OverlayOpacityPercent", settings.OverlayOpacityPercent.ToString(CultureInfo.InvariantCulture));
                writer.WriteElementString("OverlayScalePercent", settings.OverlayScalePercent.ToString(CultureInfo.InvariantCulture));
                writer.WriteElementString("ReconnectCooldownSeconds", settings.ReconnectCooldownSeconds.ToString(CultureInfo.InvariantCulture));
                writer.WriteElementString("ShowReconnectButton", settings.ShowReconnectButton ? "true" : "false");
                writer.WriteElementString("Hotkey", settings.Hotkey.ToString());
                writer.WriteElementString("HotkeyModifiers", FormatModifiers(settings.HotkeyModifiers));

                writer.WriteEndElement();
                writer.WriteEndDocument();
            }
        }

        private static double ParseDouble(string value, double fallback)
        {
            return double.TryParse(value, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var parsed)
                ? parsed
                : fallback;
        }

        private static int ParseInt(string value, int fallback)
        {
            return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
                ? parsed
                : fallback;
        }

        private static bool ParseBool(string value, bool fallback)
        {
            return bool.TryParse(value, out var parsed) ? parsed : fallback;
        }

        private static Key ParseKey(string value, Key fallback)
        {
            return Enum.TryParse(value, true, out Key parsed) ? parsed : fallback;
        }

        private static HotkeyModifiers ParseModifiers(string value, HotkeyModifiers fallback)
        {
            if (string.IsNullOrWhiteSpace(value))
                return fallback;

            var result = HotkeyModifiers.None;
            var any = false;
            var tokens = value.Split(new[] { ' ', ',', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var token in tokens)
            {
                if (!Enum.TryParse(token, true, out HotkeyModifiers flag))
                    return fallback;
                result |= flag;
                any = true;
            }

            return any ? result : fallback;
        }

        private static string FormatModifiers(HotkeyModifiers modifiers)
        {
            if (modifiers == HotkeyModifiers.None)
                return "None";

            var parts = new List<string>(4);
            if ((modifiers & HotkeyModifiers.Alt) == HotkeyModifiers.Alt)
                parts.Add("Alt");
            if ((modifiers & HotkeyModifiers.Control) == HotkeyModifiers.Control)
                parts.Add("Control");
            if ((modifiers & HotkeyModifiers.Shift) == HotkeyModifiers.Shift)
                parts.Add("Shift");
            if ((modifiers & HotkeyModifiers.Windows) == HotkeyModifiers.Windows)
                parts.Add("Windows");

            return parts.Count > 0 ? string.Join(" ", parts) : "None";
        }

        public void Normalize()
        {
            if (reconnect == null)
                reconnect = new ResizeSettings();
            NormalizeResizeSettings(reconnect, 140, 40, 20, 1780, 972);
            OverlayOpacityPercent = Clamp(OverlayOpacityPercent, 10, 100);
            OverlayScalePercent = Clamp(OverlayScalePercent, 75, 150);
            ReconnectCooldownSeconds = Clamp(ReconnectCooldownSeconds, 0, 10);
            if (Hotkey == Key.F12
                || (Hotkey != Key.None && HotkeyModifiers == HotkeyModifiers.None))
            {
                Hotkey = Key.R;
                HotkeyModifiers = HotkeyModifiers.Control | HotkeyModifiers.Shift;
            }
        }

        private static void NormalizeResizeSettings(
            ResizeSettings settings,
            double fallbackWidth,
            double fallbackHeight,
            double fallbackFontSize,
            double fallbackLeft,
            double fallbackTop)
        {
            settings.Width = NormalizeDouble(settings.Width, fallbackWidth, 40, 600);
            settings.Height = NormalizeDouble(settings.Height, fallbackHeight, 20, 300);
            settings.FontSize = NormalizeDouble(settings.FontSize, fallbackFontSize, 6, 100);
            settings.Left = NormalizeDouble(settings.Left, fallbackLeft, 0, 1920);
            settings.Top = NormalizeDouble(settings.Top, fallbackTop, 0, 1080);
        }

        private static double NormalizeDouble(double value, double fallback, double min, double max)
        {
            if (Double.IsNaN(value) || Double.IsInfinity(value))
                return fallback;

            return Math.Max(min, Math.Min(max, value));
        }

        private static int Clamp(int value, int min, int max)
        {
            if (value < min)
                return min;
            if (value > max)
                return max;
            return value;
        }
    }
}
