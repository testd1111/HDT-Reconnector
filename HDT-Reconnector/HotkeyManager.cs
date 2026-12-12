using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Interop;

namespace HDT_Reconnector
{
    [Flags]
    public enum HotkeyModifiers
    {
        None = 0,
        Alt = 1,
        Control = 2,
        Shift = 4,
        Windows = 8
    }

    internal sealed class HotkeyManager : IDisposable
    {
        private const int WmHotkey = 0x0312;
        private const uint ModNoRepeat = 0x4000;

        private bool registered;
        private ushort hotkeyAtom;
        private int HotkeyId => hotkeyAtom;

        public event Action Pressed;

        public HotkeyManager()
        {
            int processId;
            using (var currentProcess = Process.GetCurrentProcess())
                processId = currentProcess.Id;

            hotkeyAtom = GlobalAddAtom(
                "HDT-Reconnector-" +
                processId +
                "-" +
                Guid.NewGuid().ToString("N"));

            if (hotkeyAtom == 0)
                throw new Win32Exception(Marshal.GetLastWin32Error());

            ComponentDispatcher.ThreadFilterMessage += ComponentDispatcher_ThreadFilterMessage;
        }

        public bool Register(Key key, HotkeyModifiers modifiers)
        {
            Unregister();

            if (key == Key.None || key == Key.F12 || modifiers == HotkeyModifiers.None)
            {
                if (key == Key.F12)
                    PluginLog.Error("F12 cannot be registered as a global hotkey because it is reserved by Windows");
                else if (key != Key.None)
                    PluginLog.Error("Refusing to register a modifier-less global hotkey: " + key);
                return false;
            }

            var virtualKey = KeyInterop.VirtualKeyFromKey(key);
            registered = RegisterHotKey(IntPtr.Zero, HotkeyId, (uint)modifiers | ModNoRepeat, (uint)virtualKey);
            if (!registered)
                PluginLog.Error(String.Format("RegisterHotKey failed: {0} {1}", modifiers, key));
            return registered;
        }

        public void Unregister()
        {
            if (!registered)
                return;

            UnregisterHotKey(IntPtr.Zero, HotkeyId);
            registered = false;
        }

        public void Dispose()
        {
            Unregister();
            ComponentDispatcher.ThreadFilterMessage -= ComponentDispatcher_ThreadFilterMessage;

            if (hotkeyAtom != 0)
            {
                GlobalDeleteAtom(hotkeyAtom);
                hotkeyAtom = 0;
            }
        }

        private void ComponentDispatcher_ThreadFilterMessage(ref MSG msg, ref bool handled)
        {
            if (msg.message == WmHotkey && msg.wParam == new IntPtr(HotkeyId))
            {
                handled = true;
                Pressed?.Invoke();
            }
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern ushort GlobalAddAtom(string value);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern ushort GlobalDeleteAtom(ushort atom);
    }
}
