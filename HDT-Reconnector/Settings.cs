using Hearthstone_Deck_Tracker;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using Hearthstone_Deck_Tracker.Utility.Logging;
using System.Windows.Input;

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
                    _settings = XmlManager<Settings>.Load(path);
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
                XmlManager<Settings>.Save(path, Instance);
            }
            catch(Exception ex)
            {
                PluginLog.Error("Error saving plugin settings:\n" + ex);
            }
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
