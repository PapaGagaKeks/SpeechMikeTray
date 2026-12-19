using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using Timer = System.Windows.Forms.Timer;

namespace SpeechMike
{
    // Das Symbol im Infobereich und der Zustand "Geraet ein/aus".
    // Klick = ein/aus, Doppelklick oder Menue = Einstellungen, Menue = Beenden.
    sealed class TrayApp : ApplicationContext
    {
        readonly Settings settings = Settings.Load();
        readonly NotifyIcon tray = new NotifyIcon();
        readonly InputWindow input = new InputWindow();
        readonly Mapper mapper;
        public const string QuitSignalName = "SpeechMike.Tray.Quit";
        readonly Timer clickTimer = new Timer();
        readonly Timer quitTimer = new Timer();
        readonly EventWaitHandle quitSignal;
        readonly ToolStripMenuItem toggleItem = new ToolStripMenuItem("Eingeschaltet");
        readonly Icon iconOn = MakeIcon(true, SystemInformation.SmallIconSize.Width);
        readonly Icon iconOff = MakeIcon(false, SystemInformation.SmallIconSize.Width);
        SettingsForm form;
        bool on;
        double restX;
        double restY;

        public bool IsOn { get { return on; } }
        public bool Present { get { return Device.FindHidPath() != null; } }

        public TrayApp()
        {
            mapper = new Mapper(settings);
            if (!File.Exists(Settings.FilePath)) settings.Save();
            // Reste eines Laufs, der nicht sauber endete: die alten Standardgeraete zuruecksetzen.
            RestoreDefaults();

            input.ButtonMask += mapper.OnMask;
            input.TrackballMove += OnTrackball;
            input.DevicesChanged += OnDevicesChanged;
            mapper.PositionChanged += UpdateLed;
            mapper.ToggleRequested += Toggle;

            // Sauberes Beenden von aussen ("SpeechMike.exe --quit"), z. B. vor einem Neubau: stellt die
            // Standardgeraete zurueck, statt den Prozess hart zu beenden.
            quitSignal = new EventWaitHandle(false, EventResetMode.AutoReset, QuitSignalName);
            quitTimer.Interval = 500;
            quitTimer.Tick += delegate { if (quitSignal.WaitOne(0)) Quit(); };
            quitTimer.Start();

            ContextMenuStrip menu = new ContextMenuStrip();
            ToolStripMenuItem open = new ToolStripMenuItem("Einstellungen…");
            open.Font = new Font(open.Font, FontStyle.Bold);
            open.Click += delegate { ShowSettings(); };
            toggleItem.Click += delegate { Toggle(); };
            ToolStripMenuItem quit = new ToolStripMenuItem("Beenden");
            quit.Click += delegate { Quit(); };
            menu.Items.Add(open);
            menu.Items.Add(toggleItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(quit);

            // Ein Doppelklick beginnt mit einem Klick: der einfache Klick wartet deshalb die
            // Doppelklick-Zeit ab, bevor er schaltet.
            clickTimer.Interval = SystemInformation.DoubleClickTime + 20;
            clickTimer.Tick += delegate { clickTimer.Stop(); Toggle(); };
            tray.MouseClick += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                clickTimer.Stop();
                clickTimer.Start();
            };
            tray.MouseDoubleClick += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                clickTimer.Stop();
                ShowSettings();
            };
            tray.ContextMenuStrip = menu;
            SystemEvents.SessionEnding += OnSessionEnding;
            UpdateMute();
            UpdateLed();
            UpdateMouseListening();
            UpdateIcon();
            tray.Visible = true;
        }

        // Vorgabe 19.12.: aus = leeres Quadrat (nur Rahmen), ein = volle runde Flaeche in kraeftigem
        // Gruen. Gezeichnet wird in der Groesse, die der Infobereich wirklich zeigt.
        internal static Icon MakeIcon(bool active, int size)
        {
            Color grey = Color.FromArgb(150, 150, 150);
            using (Bitmap bmp = new Bitmap(size, size))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                using (Brush green = new SolidBrush(Color.FromArgb(0, 200, 70)))
                using (Brush glyphFill = new SolidBrush(active ? Color.White : grey))
                using (Pen glyphPen = new Pen(active ? Color.White : grey, 2.6f))
                using (Pen frame = new Pen(grey, 3f))
                using (GraphicsPath capsule = new GraphicsPath())
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.Clear(Color.Transparent);
                    g.ScaleTransform(size / 32f, size / 32f);
                    if (active) g.FillEllipse(green, 0, 0, 32, 32);
                    else g.DrawRectangle(frame, 2.5f, 2.5f, 27, 27);
                    capsule.AddArc(12, 5, 8, 8, 180, 180);
                    capsule.AddArc(12, 11, 8, 8, 0, 180);
                    capsule.CloseFigure();
                    g.FillPath(glyphFill, capsule);
                    g.DrawArc(glyphPen, 9, 8, 14, 14, 0, 180);
                    g.DrawLine(glyphPen, 16, 22, 16, 26.5f);
                    g.DrawLine(glyphPen, 11.5f, 26.5f, 20.5f, 26.5f);
                }
                IntPtr handle = bmp.GetHicon();
                try
                {
                    using (Icon temp = Icon.FromHandle(handle)) return (Icon)temp.Clone();
                }
                finally
                {
                    Native.DestroyIcon(handle);
                }
            }
        }

        void UpdateIcon()
        {
            tray.Icon = on ? iconOn : iconOff;
            tray.Text = on ? "SpeechMike – ein" : "SpeechMike – aus";
            toggleItem.Checked = on;
            if (form != null) form.RefreshStatus();
        }

        void ShowSettings()
        {
            if (form == null || form.IsDisposed)
            {
                form = new SettingsForm(settings, this);
                form.Icon = iconOn;
            }
            form.Show();
            form.Activate();
        }

        public void SettingsChanged()
        {
            UpdateMouseListening();
            UpdateLed();
        }

        void Toggle()
        {
            if (on) SwitchOff(); else SwitchOn();
        }

        void SwitchOn()
        {
            Endpoint render = Audio.FindSpeechMike(Audio.Render);
            Endpoint capture = Audio.FindSpeechMike(Audio.Capture);
            if (render == null && capture == null)
            {
                tray.ShowBalloonTip(3000, "SpeechMike", "Das Gerät ist nicht angeschlossen.", ToolTipIcon.Info);
                return;
            }
            // Erst merken und auf die Platte schreiben, dann umstellen.
            Dictionary<string, string> previous = new Dictionary<string, string>();
            for (int flow = 0; flow < 2; flow++)
                for (int role = 0; role < 3; role++)
                    previous[Audio.FlowNames[flow] + "." + Audio.RoleNames[role]] = Audio.GetDefault(flow, role);
            settings.PreviousDefaults = previous;
            settings.Save();
            for (int role = 0; role < 3; role++)
            {
                if (render != null) Audio.SetDefault(render.Id, role);
                if (capture != null) Audio.SetDefault(capture.Id, role);
            }
            on = true;
            UpdateMute();
            mapper.Active = true;
            UpdateMouseListening();
            UpdateLed();
            UpdateIcon();
        }

        void SwitchOff()
        {
            mapper.Active = false;
            on = false;
            UpdateMute();
            RestoreDefaults();
            UpdateMouseListening();
            UpdateLed();
            UpdateIcon();
        }

        void RestoreDefaults()
        {
            if (settings.PreviousDefaults == null) return;
            foreach (KeyValuePair<string, string> kv in settings.PreviousDefaults)
            {
                int role = Array.IndexOf(Audio.RoleNames, kv.Key.Substring(kv.Key.IndexOf('.') + 1));
                if (role >= 0 && kv.Value != "" && Audio.IsActive(kv.Value)) Audio.SetDefault(kv.Value, role);
            }
            settings.PreviousDefaults = null;
            settings.Save();
        }

        // Vorgabe 19.12.: "aus" heisst auch stumm. Sonst nimmt das Mikrofon weiter auf, wenn das Geraet
        // schon vor dem Einschalten das Windows-Standardgeraet war. Die Lautstaerke bleibt unberuehrt.
        void UpdateMute()
        {
            for (int flow = 0; flow < 2; flow++)
            {
                Endpoint e = Audio.FindSpeechMike(flow);
                if (e != null) Audio.SetMute(e.Id, !on);
            }
        }

        void UpdateMouseListening()
        {
            // Vorgabe 19.12.: Das Tempo gilt immer, solange das Programm laeuft -- unabhaengig von ein/aus.
            input.ListenToMouse(settings.TrackballFactor > 1.0);
            restX = 0;
            restY = 0;
        }

        void UpdateLed()
        {
            if (!settings.Led || !on) Device.SetLed(Device.LedOff);
            else Device.SetLed(mapper.Position == "Rec" ? Device.LedRed : Device.LedGreen);
        }

        // Windows kennt nur ein Zeigertempo fuer alle Maeuse. Fuer den Trackball wird die fehlende
        // Strecke deshalb nachgeschoben.
        void OnTrackball(int dx, int dy)
        {
            double extra = settings.TrackballFactor - 1.0;
            if (extra <= 0) return;
            restX += dx * extra;
            restY += dy * extra;
            int moveX = (int)Math.Truncate(restX);
            int moveY = (int)Math.Truncate(restY);
            restX -= moveX;
            restY -= moveY;
            if (moveX != 0 || moveY != 0) Native.MoveMouse(moveX, moveY);
        }

        void OnDevicesChanged()
        {
            if (on && !Present) SwitchOff();
            else if (form != null) form.RefreshStatus();
        }

        void OnSessionEnding(object sender, SessionEndingEventArgs e)
        {
            if (on) SwitchOff();
        }

        void Quit()
        {
            quitTimer.Stop();
            clickTimer.Stop();
            if (on) SwitchOff();
            SystemEvents.SessionEnding -= OnSessionEnding;
            tray.Visible = false;
            ExitThread();
        }
    }
}
