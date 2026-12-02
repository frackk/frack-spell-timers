using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace FrackSpellTimers
{
    internal sealed class TypingHotkey : IDisposable
    {
        private const int KeyboardHook = 13;
        private const int Injected = 0x10;
        private const int Released = 0x80;
        private readonly HookCallback callback;
        private readonly Action<IntPtr> onPress;
        private IntPtr hook;
        private Keys key;
        private bool held;
        private bool ignoreUntilUp;

        internal TypingHotkey(Action<IntPtr> onPress)
        {
            this.onPress = onPress;
            callback = OnKey;
        }

        internal bool SetKey(Keys selected)
        {
            if (selected == key && (selected == Keys.None || hook != IntPtr.Zero)) return true;
            Dispose();
            key = selected;
            if (key == Keys.None) return true;
            ignoreUntilUp = HotkeyCapture.IsDown(key);
            hook = SetWindowsHookEx(KeyboardHook, callback, GetModuleHandle(null), 0);
            return hook != IntPtr.Zero;
        }

        private IntPtr OnKey(int code, IntPtr message, IntPtr data)
        {
            if (code >= 0 && Marshal.ReadInt32(data) == (int)key)
            {
                int flags = Marshal.ReadInt32(data, 8);
                if ((flags & Injected) == 0)
                {
                    bool up = (flags & Released) != 0;
                    if (ignoreUntilUp)
                    {
                        if (up) ignoreUntilUp = false;
                    }
                    else if (held)
                    {
                        if (up) held = false;
                        return new IntPtr(1);
                    }
                    else if (!up && !TextTyping.ModifiersHeld())
                    {
                        IntPtr target = TextTyping.Foreground();
                        if (TextTyping.IsAllowed(target))
                        {
                            onPress(target);
                            held = true;
                            return new IntPtr(1);
                        }
                    }
                }
            }
            return CallNextHookEx(hook, code, message, data);
        }

        public void Dispose()
        {
            if (hook != IntPtr.Zero) UnhookWindowsHookEx(hook);
            hook = IntPtr.Zero;
            key = Keys.None;
            held = false;
            ignoreUntilUp = false;
        }

        private delegate IntPtr HookCallback(int code, IntPtr message, IntPtr data);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern IntPtr SetWindowsHookEx(int type, HookCallback callback, IntPtr module, uint threadId);
        [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(IntPtr handle);
        [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr handle, int code, IntPtr message, IntPtr data);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandle(string name);
    }

    internal static class TextTyping
    {
        private const uint KeyEvent = 1;
        private const uint Unicode = 4;
        private const uint KeyUp = 2;
        private static readonly int InputSize = Marshal.SizeOf(typeof(Input));

        internal static IntPtr Foreground() { return GetForegroundWindow(); }

        internal static bool IsAllowed(IntPtr window)
        {
            int pid;
            if (window == IntPtr.Zero || GetWindowThreadProcessId(window, out pid) == 0) return false;
            try
            {
                using (var process = Process.GetProcessById(pid)) return IsAllowedProcess(process.ProcessName);
            }
            catch (ArgumentException) { return false; }
            catch (InvalidOperationException) { return false; }
            catch (System.ComponentModel.Win32Exception) { return false; }
        }

        internal static bool IsAllowedProcess(string name)
        {
            return !string.Equals(name, "League of Legends", StringComparison.OrdinalIgnoreCase) &&
                !name.StartsWith("LeagueClient", StringComparison.OrdinalIgnoreCase) &&
                !name.StartsWith("RiotClient", StringComparison.OrdinalIgnoreCase) &&
                !name.StartsWith("Riot Client", StringComparison.OrdinalIgnoreCase);
        }

        internal static bool ModifiersHeld()
        {
            return HotkeyCapture.IsDown(Keys.Menu) || HotkeyCapture.IsDown(Keys.ControlKey) ||
                HotkeyCapture.IsDown(Keys.ShiftKey) || HotkeyCapture.IsDown(Keys.LWin) || HotkeyCapture.IsDown(Keys.RWin);
        }

        internal static bool Type(IntPtr target, string text)
        {
            if (Foreground() != target || !IsAllowed(target)) return false;
            Input[] events = Encode(text);
            return events.Length != 0 && Foreground() == target && SendInput((uint)events.Length, events, InputSize) == events.Length;
        }

        internal static Input[] Encode(string text)
        {
            foreach (char character in text)
                if (char.IsControl(character)) return new Input[0];

            var events = new Input[text.Length * 2];
            for (int i = 0; i < text.Length; i++)
            {
                events[i * 2] = UnicodeInput(text[i], Unicode);
                events[i * 2 + 1] = UnicodeInput(text[i], Unicode | KeyUp);
            }
            return events;
        }

        private static Input UnicodeInput(char character, uint flags)
        {
            return new Input { Type = KeyEvent, Payload = new InputPayload { Key = new KeyboardInput { Scan = character, Flags = flags } } };
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct Input
        {
            internal uint Type;
            internal InputPayload Payload;
        }

        [StructLayout(LayoutKind.Explicit, Size = 32)]
        internal struct InputPayload
        {
            [FieldOffset(0)] internal KeyboardInput Key;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct KeyboardInput
        {
            internal ushort VirtualKey;
            internal ushort Scan;
            internal uint Flags;
            internal uint Time;
            internal UIntPtr Extra;
        }

        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out int processId);
        [DllImport("user32.dll", SetLastError = true)] private static extern uint SendInput(uint count, [In] Input[] input, int size);
    }
}
