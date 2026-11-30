using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace FrackSpellTimers
{
    internal sealed class HotkeyCapture
    {
        private static readonly Keys[] KeyboardKeys = Array.FindAll((Keys[])Enum.GetValues(typeof(Keys)), IsKeyboardKey);
        private readonly bool[] held = new bool[255];

        internal HotkeyCapture()
        {
            foreach (Keys key in KeyboardKeys) held[(int)key] = IsDown(key);
        }

        internal Keys Read()
        {
            foreach (Keys key in KeyboardKeys)
            {
                bool down = IsDown(key);
                if (down && !held[(int)key]) return key;
                held[(int)key] = down;
            }
            return Keys.None;
        }

        internal static bool IsKeyboardKey(Keys key)
        {
            return key >= Keys.Back && (int)key < 255 && key != Keys.ShiftKey && key != Keys.ControlKey &&
                key != Keys.Menu && key != Keys.ProcessKey && key != Keys.Packet && Enum.IsDefined(typeof(Keys), key);
        }

        internal static string Display(Keys key)
        {
            if (key >= Keys.D0 && key <= Keys.D9) return ((int)key - (int)Keys.D0).ToString();
            if (key >= Keys.NumPad0 && key <= Keys.NumPad9) return "Num " + ((int)key - (int)Keys.NumPad0);
            return new KeysConverter().ConvertToString(key);
        }

        internal static bool IsDown(Keys key) { return (GetAsyncKeyState((int)key) & 0x8000) != 0; }

        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int virtualKey);
    }
}
