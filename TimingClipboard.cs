using System;
using System.Runtime.InteropServices;

namespace FrackSpellTimers
{
    internal sealed class TimingClipboard
    {
        private const uint UnicodeText = 13;
        private const uint Moveable = 2;
        private bool published;

        internal bool Write(IntPtr owner, string text, bool onlyIfOwned)
        {
            if (onlyIfOwned && !StillOwned(owner)) return true;
            if (!OpenClipboard(owner)) return false;
            try
            {
                if (onlyIfOwned && !StillOwned(owner)) return true;
                if (text.Length == 0)
                {
                    if (!EmptyClipboard()) return false;
                    published = false;
                    return true;
                }

                char[] characters = (text + '\0').ToCharArray();
                IntPtr memory = GlobalAlloc(Moveable, (UIntPtr)(characters.Length * sizeof(char)));
                if (memory == IntPtr.Zero) return false;
                try
                {
                    IntPtr destination = GlobalLock(memory);
                    if (destination == IntPtr.Zero) return false;
                    try { Marshal.Copy(characters, 0, destination, characters.Length); }
                    finally { GlobalUnlock(memory); }

                    if (!EmptyClipboard()) return false;
                    published = false;
                    if (SetClipboardData(UnicodeText, memory) == IntPtr.Zero) return false;
                    memory = IntPtr.Zero; // Windows owns the buffer after SetClipboardData.
                    published = true;
                    return true;
                }
                finally
                {
                    if (memory != IntPtr.Zero) GlobalFree(memory);
                }
            }
            finally { CloseClipboard(); }
        }

        private bool StillOwned(IntPtr owner)
        {
            return published && GetClipboardOwner() == owner;
        }

        [DllImport("user32.dll")] private static extern bool OpenClipboard(IntPtr owner);
        [DllImport("user32.dll")] private static extern bool CloseClipboard();
        [DllImport("user32.dll")] private static extern bool EmptyClipboard();
        [DllImport("user32.dll")] private static extern IntPtr GetClipboardOwner();
        [DllImport("user32.dll")] private static extern IntPtr SetClipboardData(uint format, IntPtr memory);
        [DllImport("kernel32.dll")] private static extern IntPtr GlobalAlloc(uint flags, UIntPtr bytes);
        [DllImport("kernel32.dll")] private static extern IntPtr GlobalLock(IntPtr memory);
        [DllImport("kernel32.dll")] private static extern bool GlobalUnlock(IntPtr memory);
        [DllImport("kernel32.dll")] private static extern IntPtr GlobalFree(IntPtr memory);
    }
}
