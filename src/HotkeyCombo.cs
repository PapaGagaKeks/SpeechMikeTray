using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace SpeechMike
{
    // Feld fuer eine Tastenkombination: anwaehlen und Tasten druecken, oder aus der Liste waehlen
    // (Medientasten und Kombinationen, die Windows selbst abfaengt).
    sealed class HotkeyCombo : ComboBox
    {
        static readonly string[] Presets =
        {
            "", "MediaPlayPause", "MediaStop", "MediaNextTrack", "MediaPreviousTrack",
            "VolumeUp", "VolumeDown", "VolumeMute", "RControlKey", "Win+H"
        };

        readonly List<string> values = new List<string>();
        readonly bool allowToggle;
        string value = "";
        bool filling;

        public event EventHandler ValueChanged;

        // allowToggle: bietet zusaetzlich "Geraet ein/aus" an (nur fuer Tasten, nicht fuer den Schieber).
        public HotkeyCombo(bool allowToggle)
        {
            this.allowToggle = allowToggle;
            DropDownStyle = ComboBoxStyle.DropDownList;
            Fill();
        }

        public string Value
        {
            get { return value; }
            set
            {
                string v = Settings.Normalize(value);
                this.value = v == Settings.ToggleAction && !allowToggle ? "" : v;
                Fill();
            }
        }

        static string Describe(string v)
        {
            if (v == Settings.ToggleAction) return "Gerät ein/aus";
            string text = KeyCombo.Parse(v).Display();
            if (v == "RControlKey") text += "  (Claude-Diktat, mit „halten“)";
            if (v == "Win+H") text += "  (Windows-Diktat)";
            return text;
        }

        void Fill()
        {
            filling = true;
            values.Clear();
            values.AddRange(Presets);
            if (allowToggle) values.Insert(1, Settings.ToggleAction);
            if (!values.Contains(value)) values.Add(value);
            Items.Clear();
            foreach (string v in values) Items.Add(Describe(v));
            SelectedIndex = values.IndexOf(value);
            filling = false;
        }

        void Raise()
        {
            if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
        }

        protected override void OnSelectedIndexChanged(EventArgs e)
        {
            base.OnSelectedIndexChanged(e);
            if (filling || SelectedIndex < 0) return;
            string v = values[SelectedIndex];
            if (v == value) return;
            value = v;
            Raise();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (DroppedDown || (msg.Msg != Native.WM_KEYDOWN && msg.Msg != Native.WM_SYSKEYDOWN))
                return base.ProcessCmdKey(ref msg, keyData);
            Keys code = keyData & Keys.KeyCode;
            if (code == Keys.Tab) return base.ProcessCmdKey(ref msg, keyData);
            if (code == Keys.None || code == Keys.ControlKey || code == Keys.ShiftKey || code == Keys.Menu
                || code == Keys.LWin || code == Keys.RWin)
                return true;

            KeyCombo c = new KeyCombo();
            c.Key = code;
            c.Ctrl = (keyData & Keys.Control) != 0;
            c.Alt = (keyData & Keys.Alt) != 0;
            c.Shift = (keyData & Keys.Shift) != 0;
            c.Win = Native.GetKeyState((int)Keys.LWin) < 0 || Native.GetKeyState((int)Keys.RWin) < 0;
            string v = c.ToString();
            if (v != value)
            {
                value = v;
                Fill();
                Raise();
            }
            return true;
        }

        protected override void WndProc(ref Message m)
        {
            // Das Mausrad soll die Belegung nicht versehentlich aendern.
            if (m.Msg == Native.WM_MOUSEWHEEL && !DroppedDown) return;
            base.WndProc(ref m);
        }
    }
}
