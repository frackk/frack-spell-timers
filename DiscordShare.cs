using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace FrackSpellTimers
{
    internal static class DiscordShare
    {
        internal static bool PasteIntoFocusedDiscord()
        {
            IntPtr foreground = GetForegroundWindow();
            int pid;
            GetWindowThreadProcessId(foreground, out pid);
            if (pid == 0) return false;
            try
            {
                using (var process = Process.GetProcessById(pid))
                {
                    if (!IsDiscord(process.ProcessName) || GetForegroundWindow() != foreground) return false;
                    if (HotkeyCapture.IsDown(Keys.Menu) || HotkeyCapture.IsDown(Keys.ShiftKey) ||
                        HotkeyCapture.IsDown(Keys.ControlKey) || HotkeyCapture.IsDown(Keys.LWin) || HotkeyCapture.IsDown(Keys.RWin)) return false;
                    SendKeys.SendWait("^v");
                    return true;
                }
            }
            catch (ArgumentException) { return false; }
            catch (InvalidOperationException) { return false; }
            catch (System.ComponentModel.Win32Exception) { return false; }
        }

        internal static bool IsDiscord(string name)
        {
            return string.Equals(name, "Discord", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(name, "DiscordCanary", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(name, "DiscordPTB", StringComparison.OrdinalIgnoreCase);
        }

        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out int processId);
    }
}
