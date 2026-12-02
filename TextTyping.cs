using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace FrackSpellTimers
{
    internal sealed class TypingHotkey : IDisposable
    {
        private const int KeyboardHook = 13;
        private const int Injected = 0x10;
        private const int Released = 0x80;
        private readonly HookCallback callback;
        private readonly Action<TypingTarget> onRelease;
        private IntPtr hook;
        private TypingTarget target;
        private Keys key;
        private bool held;

        internal TypingHotkey(Action<TypingTarget> onRelease)
        {
            this.onRelease = onRelease;
            callback = OnKey;
        }

        internal bool SetKey(Keys selected)
        {
            if (selected == key && (selected == Keys.None || hook != IntPtr.Zero)) return true;
            Dispose();
            key = selected;
            if (key == Keys.None) return true;
            held = HotkeyCapture.IsDown(key);
            hook = SetWindowsHookEx(KeyboardHook, callback, GetModuleHandle(null), 0);
            return hook != IntPtr.Zero;
        }

        private IntPtr OnKey(int code, IntPtr message, IntPtr data)
        {
            if (code == 0 && Marshal.ReadInt32(data) == (int)key)
            {
                int flags = Marshal.ReadInt32(data, 8);
                if ((flags & Injected) == 0 && HandlePhysicalKey((flags & Released) != 0))
                    return new IntPtr(1);
            }
            return CallNextHookEx(hook, code, message, data);
        }

        private bool HandlePhysicalKey(bool up)
        {
            if (!up)
            {
                if (!held)
                {
                    held = true;
                    if (!TextTyping.ModifiersHeld()) target = TypingTarget.Capture();
                }
                return target != null;
            }

            held = false;
            TypingTarget released = target;
            target = null;
            if (released == null) return false;
            onRelease(released);
            return true;
        }

        public void Dispose()
        {
            if (hook != IntPtr.Zero) UnhookWindowsHookEx(hook);
            hook = IntPtr.Zero;
            key = Keys.None;
            held = false;
            target = null;
        }

        private delegate IntPtr HookCallback(int code, IntPtr message, IntPtr data);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern IntPtr SetWindowsHookEx(int type, HookCallback callback, IntPtr module, uint threadId);
        [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(IntPtr handle);
        [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr handle, int code, IntPtr message, IntPtr data);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandle(string name);
    }

    internal sealed class TypingTarget
    {
        private readonly IntPtr window;
        private readonly IntPtr focus;
        private readonly uint thread;

        private TypingTarget(IntPtr window, IntPtr focus, uint thread)
        {
            this.window = window;
            this.focus = focus;
            this.thread = thread;
        }

        internal static TypingTarget Capture()
        {
            IntPtr window = GetForegroundWindow();
            if (window == IntPtr.Zero) return null;
            uint thread = GetWindowThreadProcessId(window, IntPtr.Zero);
            return thread == 0 ? null : new TypingTarget(window, FocusedControl(thread, window), thread);
        }

        internal bool IsCurrent()
        {
            return GetForegroundWindow() == window && FocusedControl(thread, window) == focus;
        }

        internal IntPtr KeyboardLayout()
        {
            uint focusThread = focus == IntPtr.Zero ? 0 : GetWindowThreadProcessId(focus, IntPtr.Zero);
            return GetKeyboardLayout(focusThread != 0 ? focusThread : thread);
        }

        private static IntPtr FocusedControl(uint thread, IntPtr window)
        {
            var info = new GuiThreadInfo { Size = Marshal.SizeOf(typeof(GuiThreadInfo)) };
            return GetGUIThreadInfo(thread, ref info) && info.Active == window
                ? info.Focus : IntPtr.Zero;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct GuiThreadInfo
        {
            internal int Size;
            internal int Flags;
            internal IntPtr Active;
            internal IntPtr Focus;
            internal IntPtr Capture;
            internal IntPtr MenuOwner;
            internal IntPtr MoveSize;
            internal IntPtr Caret;
            internal int CaretLeft;
            internal int CaretTop;
            internal int CaretRight;
            internal int CaretBottom;
        }

        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, IntPtr processId);
        [DllImport("user32.dll")] private static extern IntPtr GetKeyboardLayout(uint thread);
        [DllImport("user32.dll")] private static extern bool GetGUIThreadInfo(uint thread, ref GuiThreadInfo info);
    }

    internal enum TypingResult { Complete, Unavailable, Interrupted }

    internal static class TextTyping
    {
        private const uint KeyEvent = 1;
        private const uint Extended = 1;
        private const uint Unicode = 4;
        private const uint KeyUp = 2;
        private const uint ScanCode = 8;
        private const uint MapToScanCode = 4;
        private const int CharacterPauseMs = 5;
        private static readonly int InputSize = Marshal.SizeOf(typeof(Input));

        internal static bool ModifiersHeld()
        {
            return HotkeyCapture.IsDown(Keys.Menu) || HotkeyCapture.IsDown(Keys.ControlKey) ||
                HotkeyCapture.IsDown(Keys.ShiftKey) || HotkeyCapture.IsDown(Keys.LWin) || HotkeyCapture.IsDown(Keys.RWin);
        }

        internal static TypingResult Type(TypingTarget target, string text, bool capsLock)
        {
            if (target == null || text.Length == 0) return TypingResult.Unavailable;
            foreach (char character in text)
                if (char.IsControl(character)) return TypingResult.Unavailable;

            IntPtr layout = target.KeyboardLayout();
            var events = new Input[4];
            for (int i = 0; i < text.Length; i++)
            {
                if (i != 0) Thread.Sleep(CharacterPauseMs);
                if (!target.IsCurrent() || target.KeyboardLayout() != layout || ModifiersHeld())
                    return i == 0 ? TypingResult.Unavailable : TypingResult.Interrupted;

                int count = Encode(text[i], layout, capsLock, events);
                int sent = (int)SendInput((uint)count, events, InputSize);
                if (sent == count) continue;
                if (sent > 0)
                {
                    // Release only the keys Windows accepted. Never repeat a character.
                    int firstRelease = Math.Max(sent, count - sent);
                    Array.Copy(events, firstRelease, events, 0, count - firstRelease);
                    SendInput((uint)(count - firstRelease), events, InputSize);
                }
                return i == 0 && sent == 0 ? TypingResult.Unavailable : TypingResult.Interrupted;
            }
            return TypingResult.Complete;
        }

        internal static int Encode(char character, IntPtr layout, bool capsLock, Input[] events)
        {
            short mapping = VkKeyScanEx(character, layout);
            int shiftState = (mapping >> 8) & 0xff;
            uint scan = MapVirtualKeyEx((uint)(mapping & 0xff), MapToScanCode, layout);
            if (shiftState > 1 || scan == 0 || (scan > 0xff && (scan >> 8) != 0xe0))
            {
                events[0] = KeyInput(character, Unicode);
                events[1] = KeyInput(character, Unicode | KeyUp);
                return 2;
            }

            bool shift = (shiftState == 1) ^ (capsLock && char.IsLetter(character));
            uint flags = ScanCode | (scan > 0xff ? Extended : 0);
            if (!shift)
            {
                events[0] = KeyInput((ushort)(scan & 0xff), flags);
                events[1] = KeyInput((ushort)(scan & 0xff), flags | KeyUp);
                return 2;
            }

            ushort shiftScan = (ushort)MapVirtualKeyEx((uint)Keys.LShiftKey, MapToScanCode, layout);
            events[0] = KeyInput(shiftScan, ScanCode);
            events[1] = KeyInput((ushort)(scan & 0xff), flags);
            events[2] = KeyInput((ushort)(scan & 0xff), flags | KeyUp);
            events[3] = KeyInput(shiftScan, ScanCode | KeyUp);
            return 4;
        }

        private static Input KeyInput(ushort scan, uint flags)
        {
            return new Input { Type = KeyEvent, Payload = new InputPayload { Key = new KeyboardInput { Scan = scan, Flags = flags } } };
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

        [DllImport("user32.dll", SetLastError = true)] private static extern uint SendInput(uint count, [In] Input[] input, int size);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern short VkKeyScanEx(char character, IntPtr layout);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint MapVirtualKeyEx(uint code, uint mapType, IntPtr layout);
    }
}
