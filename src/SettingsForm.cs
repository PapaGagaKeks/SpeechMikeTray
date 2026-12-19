using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace SpeechMike
{
    // Das Einstellungsfenster. Jede Aenderung gilt sofort und wird gleich gespeichert.
    sealed class SettingsForm : Form
    {
        readonly Settings s;
        readonly TrayApp app;
        readonly float k;
        readonly CheckBox mouseBox = new CheckBox();
        readonly CheckBox ledBox = new CheckBox();
        readonly CheckBox autoBox = new CheckBox();
        readonly TrackBar speed = new TrackBar();
        readonly Label speedText = new Label();
        readonly Label status = new Label();
        bool loading;
        string mouseNode;

        int P(int px) { return (int)Math.Round(px * k); }

        public SettingsForm(Settings settings, TrayApp owner)
        {
            s = settings;
            app = owner;
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) k = g.DpiX / 96f;

            Text = "SpeechMike";
            Font = SystemFonts.MessageBoxFont;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(P(10));

            TableLayoutPanel root = NewTable(1);
            root.Location = new Point(P(10), P(10));
            root.Controls.Add(KeyGroup());
            root.Controls.Add(PosGroup());
            root.Controls.Add(TrackballGroup());
            root.Controls.Add(Options());
            Controls.Add(root);
        }

        TableLayoutPanel NewTable(int columns)
        {
            TableLayoutPanel t = new TableLayoutPanel();
            t.AutoSize = true;
            t.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            t.ColumnCount = columns;
            t.Margin = Padding.Empty;
            for (int i = 0; i < columns; i++) t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            return t;
        }

        GroupBox Group(string title, Control content)
        {
            GroupBox g = new GroupBox();
            g.Text = title;
            g.AutoSize = true;
            g.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            g.Dock = DockStyle.Fill;
            g.Padding = new Padding(P(10), P(4), P(4), P(8));
            g.Margin = new Padding(0, 0, 0, P(8));
            content.Location = new Point(P(10), P(22));
            g.Controls.Add(content);
            return g;
        }

        Label Caption(string text)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = true;
            l.Anchor = AnchorStyles.Left;
            l.Margin = new Padding(0, 0, P(10), 0);
            return l;
        }

        Label Hint(string text, int width)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = true;
            l.MaximumSize = new Size(P(width), 0);
            l.ForeColor = SystemColors.GrayText;
            l.Margin = new Padding(0, P(4), 0, 0);
            return l;
        }

        HotkeyCombo Combo(string value, bool allowToggle)
        {
            HotkeyCombo c = new HotkeyCombo(allowToggle);
            c.Width = P(250);
            c.Margin = new Padding(0, P(2), P(10), P(2));
            c.Value = value;
            return c;
        }

        void Changed()
        {
            s.Save();
            if (app != null) app.SettingsChanged();
        }

        Control KeyGroup()
        {
            TableLayoutPanel t = NewTable(3);
            for (int i = 0; i < Settings.KeyIds.Length; i++)
            {
                KeyBinding b = s.KeyMap[Settings.KeyIds[i]];
                HotkeyCombo combo = Combo(b.Combo, true);
                CheckBox hold = new CheckBox();
                hold.Text = "halten";
                hold.AutoSize = true;
                hold.Anchor = AnchorStyles.Left;
                hold.Margin = new Padding(0, 0, P(6), 0);
                hold.Checked = b.Hold;
                combo.ValueChanged += delegate { b.Combo = combo.Value; Changed(); };
                hold.CheckedChanged += delegate { b.Hold = hold.Checked; Changed(); };
                t.Controls.Add(Caption(Settings.KeyLabels[i]), 0, i);
                t.Controls.Add(combo, 1, i);
                t.Controls.Add(hold, 2, i);
            }
            Label hint = Hint("Feld anwählen und Tastenkombination drücken – oder aus der Liste wählen. " +
                              "„halten“: Die Taste bleibt gedrückt, solange du am Gerät drückst. " +
                              "„Gerät ein/aus“ wirkt auch bei ausgeschaltetem Gerät.", 470);
            t.Controls.Add(hint, 0, Settings.KeyIds.Length);
            t.SetColumnSpan(hint, 3);
            return Group("Tasten", t);
        }

        Control PosGroup()
        {
            TableLayoutPanel t = NewTable(3);
            t.Controls.Add(Caption(""), 0, 0);
            t.Controls.Add(Caption("beim Erreichen"), 1, 0);
            t.Controls.Add(Caption("beim Verlassen"), 2, 0);
            for (int i = 0; i < Settings.PosIds.Length; i++)
            {
                PosBinding b = s.PosMap[Settings.PosIds[i]];
                HotkeyCombo enter = Combo(b.Enter, false);
                HotkeyCombo leave = Combo(b.Leave, false);
                enter.Width = P(200);
                leave.Width = P(200);
                enter.ValueChanged += delegate { b.Enter = enter.Value; Changed(); };
                leave.ValueChanged += delegate { b.Leave = leave.Value; Changed(); };
                t.Controls.Add(Caption(Settings.PosLabels[i]), 0, i + 1);
                t.Controls.Add(enter, 1, i + 1);
                t.Controls.Add(leave, 2, i + 1);
            }
            return Group("Schiebeschalter", t);
        }

        Control TrackballGroup()
        {
            TableLayoutPanel t = NewTable(3);
            speed.AutoSize = false;
            speed.Size = new Size(P(250), P(30));
            speed.Minimum = 1;
            speed.Maximum = Settings.MaxTrackballFactor;
            speed.TickFrequency = 1;
            speed.SmallChange = 1;
            speed.LargeChange = 5;
            speed.Margin = new Padding(0, 0, P(6), 0);
            speed.Value = Math.Max(1, Math.Min(Settings.MaxTrackballFactor, (int)Math.Round(s.TrackballFactor)));
            speed.ValueChanged += delegate
            {
                s.TrackballFactor = speed.Value;
                ShowSpeed();
                Changed();
            };
            speedText.AutoSize = true;
            speedText.Anchor = AnchorStyles.Left;
            ShowSpeed();
            t.Controls.Add(Caption("Tempo"), 0, 0);
            t.Controls.Add(speed, 1, 0);
            t.Controls.Add(speedText, 2, 0);

            mouseBox.Text = "Mausfunktion des Geräts (Trackball und Maustasten)";
            mouseBox.AutoSize = true;
            mouseBox.Enabled = false;
            mouseBox.Margin = new Padding(0, P(6), 0, 0);
            mouseBox.CheckedChanged += delegate { if (!loading) SwitchMouse(mouseBox.Checked); };
            t.Controls.Add(mouseBox, 0, 1);
            t.SetColumnSpan(mouseBox, 3);

            Label hint = Hint("Das Tempo gilt, solange dieses Programm läuft – auch bei ausgeschaltetem Gerät. " +
                              "Das Umschalten der Mausfunktion fragt nach Administratorrechten.", 470);
            t.Controls.Add(hint, 0, 2);
            t.SetColumnSpan(hint, 3);
            return Group("Trackball", t);
        }

        Control Options()
        {
            TableLayoutPanel t = NewTable(1);
            ledBox.Text = "Leuchtring am Mikrofon zeigt den Zustand (grün = ein, rot = REC)";
            ledBox.AutoSize = true;
            ledBox.Checked = s.Led;
            ledBox.CheckedChanged += delegate { s.Led = ledBox.Checked; Changed(); };
            autoBox.Text = "Mit Windows starten";
            autoBox.AutoSize = true;
            autoBox.CheckedChanged += delegate
            {
                if (loading) return;
                if (!Device.SetAutostart(autoBox.Checked)) ReadAutostart();
            };
            status.AutoSize = true;
            status.ForeColor = SystemColors.GrayText;
            status.Margin = new Padding(P(3), P(8), 0, 0);
            t.Controls.Add(ledBox);
            t.Controls.Add(autoBox);
            t.Controls.Add(status);
            ReadAutostart();
            RefreshStatus();
            return t;
        }

        void ShowSpeed()
        {
            speedText.Text = speed.Value.ToString(CultureInfo.InvariantCulture) + "-fach";
        }

        void ReadAutostart()
        {
            loading = true;
            autoBox.Checked = File.Exists(Device.AutostartLink);
            loading = false;
        }

        public void RefreshStatus()
        {
            if (app == null) { status.Text = "SpeechMike"; return; }
            if (!app.Present) status.Text = "SpeechMike nicht angeschlossen";
            else status.Text = app.IsOn ? "SpeechMike angeschlossen – eingeschaltet"
                                        : "SpeechMike angeschlossen – ausgeschaltet";
        }

        void Post(MethodInvoker action)
        {
            try
            {
                if (IsHandleCreated && !IsDisposed) BeginInvoke(action);
            }
            catch (Exception)
            {
            }
        }

        void QueryMouse()
        {
            mouseBox.Enabled = false;
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool enabled;
                string node = Device.MouseNode(out enabled);
                Post(delegate
                {
                    mouseNode = node;
                    loading = true;
                    mouseBox.Checked = node != null && enabled;
                    mouseBox.Enabled = node != null;
                    loading = false;
                });
            });
        }

        void SwitchMouse(bool enable)
        {
            string node = mouseNode;
            if (node == null) return;
            mouseBox.Enabled = false;
            ThreadPool.QueueUserWorkItem(delegate
            {
                Device.SetMouseEnabled(node, enable);
                Post(delegate { QueryMouse(); });   // den echten Zustand zeigen, auch nach einer Ablehnung
            });
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (!Visible) return;
            RefreshStatus();
            ReadAutostart();
            QueryMouse();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
            }
            base.OnFormClosing(e);
        }
    }
}
