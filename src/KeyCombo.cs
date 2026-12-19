using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace SpeechMike
{
    // Eine Tastenkombination. Textform in der Einstellungsdatei: "Ctrl+Alt+Shift+Win+<Taste>",
    // <Taste> ist ein Name aus System.Windows.Forms.Keys (z. B. R, F5, Return, MediaPlayPause).
    sealed class KeyCombo
    {
        public bool Ctrl;
        public bool Alt;
        public bool Shift;
        public bool Win;
        public Keys Key = Keys.None;

        public bool IsEmpty { get { return Key == Keys.None; } }

        public static KeyCombo Parse(string text)
        {
            KeyCombo c = new KeyCombo();
            if (string.IsNullOrEmpty(text)) return c;
            string[] parts = text.Split('+');
            for (int i = 0; i < parts.Length - 1; i++)
            {
                string p = parts[i].Trim().ToLowerInvariant();
                if (p == "ctrl") c.Ctrl = true;
                else if (p == "alt") c.Alt = true;
                else if (p == "shift") c.Shift = true;
                else if (p == "win") c.Win = true;
            }
            Keys k;
            if (Enum.TryParse<Keys>(parts[parts.Length - 1].Trim(), true, out k) && (k & Keys.Modifiers) == 0)
                c.Key = k;
            else
                return new KeyCombo();
            return c;
        }

        public override string ToString()
        {
            if (IsEmpty) return "";
            StringBuilder sb = new StringBuilder();
            if (Ctrl) sb.Append("Ctrl+");
            if (Alt) sb.Append("Alt+");
            if (Shift) sb.Append("Shift+");
            if (Win) sb.Append("Win+");
            sb.Append(Key.ToString());
            return sb.ToString();
        }

        public string Display()
        {
            if (IsEmpty) return "(keine)";
            StringBuilder sb = new StringBuilder();
            if (Ctrl) sb.Append("Strg+");
            if (Alt) sb.Append("Alt+");
            if (Shift) sb.Append("Umschalt+");
            if (Win) sb.Append("Win+");
            sb.Append(KeyName(Key));
            return sb.ToString();
        }

        static string KeyName(Keys k)
        {
            switch (k)
            {
                case Keys.Return: return "Enter";
                case Keys.Escape: return "Esc";
                case Keys.Space: return "Leertaste";
                case Keys.Back: return "Rücktaste";
                case Keys.Delete: return "Entf";
                case Keys.Insert: return "Einfg";
                case Keys.Home: return "Pos1";
                case Keys.End: return "Ende";
                case Keys.PageUp: return "Bild auf";
                case Keys.PageDown: return "Bild ab";
                case Keys.Left: return "Links";
                case Keys.Right: return "Rechts";
                case Keys.Up: return "Auf";
                case Keys.Down: return "Ab";
                case Keys.Scroll: return "Rollen";
                case Keys.PrintScreen: return "Druck";
                case Keys.RControlKey: return "Strg rechts";
                case Keys.LControlKey: return "Strg links";
                case Keys.RMenu: return "Alt Gr";
                case Keys.RShiftKey: return "Umschalt rechts";
                case Keys.MediaPlayPause: return "Medien: Wiedergabe/Pause";
                case Keys.MediaStop: return "Medien: Stopp";
                case Keys.MediaNextTrack: return "Medien: Nächster Titel";
                case Keys.MediaPreviousTrack: return "Medien: Vorheriger Titel";
                case Keys.VolumeUp: return "Lauter";
                case Keys.VolumeDown: return "Leiser";
                case Keys.VolumeMute: return "Stumm";
            }
            if (k >= Keys.D0 && k <= Keys.D9) return ((int)(k - Keys.D0)).ToString();
            if (k >= Keys.NumPad0 && k <= Keys.NumPad9) return "Num " + ((int)(k - Keys.NumPad0)).ToString();
            return k.ToString();
        }

        static bool IsExtended(Keys k)
        {
            switch (k)
            {
                case Keys.Insert: case Keys.Delete: case Keys.Home: case Keys.End:
                case Keys.PageUp: case Keys.PageDown:
                case Keys.Left: case Keys.Right: case Keys.Up: case Keys.Down:
                case Keys.NumLock: case Keys.PrintScreen: case Keys.Divide:
                case Keys.LWin: case Keys.RWin: case Keys.Apps:
                case Keys.RControlKey: case Keys.RMenu:
                    return true;
            }
            int v = (int)k;
            return v >= 0xA6 && v <= 0xB7;   // Browser-, Lautstaerke- und Medientasten
        }

        static Native.INPUT KeyInput(Keys k, bool up)
        {
            Native.INPUT i = new Native.INPUT();
            i.type = Native.INPUT_KEYBOARD;
            i.u.ki.wVk = (ushort)k;
            i.u.ki.wScan = (ushort)Native.MapVirtualKey((uint)k, 0);
            uint flags = 0;
            if (IsExtended(k)) flags |= Native.KEYEVENTF_EXTENDEDKEY;
            if (up) flags |= Native.KEYEVENTF_KEYUP;
            i.u.ki.dwFlags = flags;
            return i;
        }

        void AddDown(List<Native.INPUT> list)
        {
            if (Ctrl) list.Add(KeyInput(Keys.ControlKey, false));
            if (Alt) list.Add(KeyInput(Keys.Menu, false));
            if (Shift) list.Add(KeyInput(Keys.ShiftKey, false));
            if (Win) list.Add(KeyInput(Keys.LWin, false));
            list.Add(KeyInput(Key, false));
        }

        void AddUp(List<Native.INPUT> list)
        {
            list.Add(KeyInput(Key, true));
            if (Win) list.Add(KeyInput(Keys.LWin, true));
            if (Shift) list.Add(KeyInput(Keys.ShiftKey, true));
            if (Alt) list.Add(KeyInput(Keys.Menu, true));
            if (Ctrl) list.Add(KeyInput(Keys.ControlKey, true));
        }

        static void Send(List<Native.INPUT> list)
        {
            if (list.Count == 0) return;
            Native.SendInput((uint)list.Count, list.ToArray(), Marshal.SizeOf(typeof(Native.INPUT)));
        }

        public void Down()
        {
            if (IsEmpty) return;
            List<Native.INPUT> list = new List<Native.INPUT>();
            AddDown(list);
            Send(list);
        }

        public void Up()
        {
            if (IsEmpty) return;
            List<Native.INPUT> list = new List<Native.INPUT>();
            AddUp(list);
            Send(list);
        }

        public void Tap()
        {
            if (IsEmpty) return;
            List<Native.INPUT> list = new List<Native.INPUT>();
            AddDown(list);
            AddUp(list);
            Send(list);
        }
    }
}
