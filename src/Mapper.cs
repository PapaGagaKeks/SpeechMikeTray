using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace SpeechMike
{
    // Uebersetzt die Bitmaske des Geraets in Tastendruecke.
    // Tasten: druecken/loslassen. Schieber REC/STOP/PLAY: rastende Stellungen mit "Erreichen" und
    // "Verlassen". F.RWD federt nach PLAY zurueck und zaehlt deshalb als Taste, nicht als Stellung.
    sealed class Mapper
    {
        // Reihenfolge wie Settings.KeyIds: BackSmall, Eol, Instr, InsOvr, FFwd, FRwd
        static readonly int[] KeyBits = { 0x0020, 0x2000, 0x8000, 0x4000, 0x0800, 0x1000 };
        // Reihenfolge wie Settings.PosIds: Rec, Stop, Play
        static readonly int[] PosBits = { 0x0100, 0x0200, 0x0400 };
        const int AllKeyBits = 0x0020 | 0x2000 | 0x8000 | 0x4000 | 0x0800 | 0x1000;
        const int FRwdIndex = 5;
        // Eine Stellung gilt erst, wenn der Schieber so lange dort steht: STOP -> F.RWD streift PLAY.
        const int SettleMs = 150;

        readonly Settings settings;
        readonly Timer settle = new Timer();
        readonly Dictionary<string, KeyCombo> held = new Dictionary<string, KeyCombo>();
        int mask = -1;
        string settled;
        string pending;
        bool active;

        public event Action PositionChanged;
        public event Action ToggleRequested;

        public Mapper(Settings s)
        {
            settings = s;
            settle.Interval = SettleMs;
            settle.Tick += delegate { Settle(); };
        }

        public string Position { get { return settled; } }

        public bool Active
        {
            get { return active; }
            set
            {
                if (!value) ReleaseAll();
                active = value;
            }
        }

        public void OnMask(int m)
        {
            bool first = mask < 0;
            int old = first ? 0 : mask;
            mask = m;

            for (int i = 0; i < KeyBits.Length; i++)
            {
                bool was = (old & KeyBits[i]) != 0;
                bool now = (m & KeyBits[i]) != 0;
                if (was == now) continue;
                if (now && i == FRwdIndex) Settle();   // erst die Stellung, dann der Ruecklauf
                KeyEvent(Settings.KeyIds[i], now);
            }

            string pos = null;
            for (int j = 0; j < PosBits.Length; j++)
                if ((m & PosBits[j]) != 0) pos = Settings.PosIds[j];
            if (pos == null) return;   // F.RWD oder zwischen zwei Rasten

            // Erste Meldung ueberhaupt: kommt sie von einer Taste, steht der Schieber schon laenger dort.
            if (first && (m & AllKeyBits) != 0)
            {
                settled = pos;
                pending = pos;
                if (PositionChanged != null) PositionChanged();
                return;
            }
            if (pos != pending)
            {
                pending = pos;
                settle.Stop();
                settle.Start();
            }
        }

        void Settle()
        {
            settle.Stop();
            if (pending == null || pending == settled) return;
            string from = settled;
            settled = pending;
            if (active)
            {
                if (from != null) KeyCombo.Parse(settings.PosMap[from].Leave).Tap();
                KeyCombo.Parse(settings.PosMap[settled].Enter).Tap();
            }
            if (PositionChanged != null) PositionChanged();
        }

        void KeyEvent(string id, bool down)
        {
            KeyBinding b = settings.KeyMap[id];
            // Ein/Aus muss auch im Zustand "aus" wirken, sonst kaeme man per Taste nie wieder an.
            if (b.Combo == Settings.ToggleAction)
            {
                if (down && ToggleRequested != null) ToggleRequested();
                return;
            }
            if (!active) return;
            if (b.Hold)
            {
                KeyCombo c;
                if (down)
                {
                    c = KeyCombo.Parse(b.Combo);
                    if (c.IsEmpty) return;
                    c.Down();
                    held[id] = c;
                }
                else if (held.TryGetValue(id, out c))
                {
                    c.Up();
                    held.Remove(id);
                }
            }
            else if (down)
            {
                KeyCombo.Parse(b.Combo).Tap();
            }
        }

        void ReleaseAll()
        {
            foreach (KeyCombo c in held.Values) c.Up();
            held.Clear();
        }
    }
}
