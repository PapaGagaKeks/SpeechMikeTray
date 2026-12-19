using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("SpeechMike")]
[assembly: AssemblyProduct("SpeechMike")]
[assembly: AssemblyVersion("1.0.0.0")]

namespace SpeechMike
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            // Pruefhilfen ohne Bildschirm: --diag <datei> schreibt, was das Programm vom Geraet sieht
            // (nur lesend); --shot <datei.png> malt das Einstellungsfenster in eine Bilddatei.
            if (args.Length == 2 && args[0] == "--diag") { Diag(args[1]); return 0; }
            if (args.Length == 2 && args[0] == "--shot") { Shot(args[1]); return 0; }
            // --quit bittet die laufende Instanz, sich sauber zu beenden (Ergebnis 1 = es lief keine).
            if (args.Length == 1 && args[0] == "--quit")
            {
                EventWaitHandle signal;
                if (!EventWaitHandle.TryOpenExisting(TrayApp.QuitSignalName, out signal)) return 1;
                signal.Set();
                return 0;
            }

            bool created;
            using (Mutex single = new Mutex(true, "SpeechMike.Tray.SingleInstance", out created))
            {
                if (!created) return 0;
                Application.Run(new TrayApp());
            }
            return 0;
        }

        static void Diag(string file)
        {
            StringBuilder sb = new StringBuilder();
            try
            {
                sb.AppendLine("Einstellungsdatei: " + Settings.FilePath);
                sb.AppendLine("Tasten-Schnittstelle: " + (Device.FindHidPath() ?? "(nicht gefunden)"));
                foreach (string name in Device.RawDeviceNames())
                    if (name.IndexOf(Device.UsbId, StringComparison.OrdinalIgnoreCase) >= 0)
                        sb.AppendLine("  Raw-Geraet: " + name);
                for (int flow = 0; flow < 2; flow++)
                {
                    sb.AppendLine("Endpunkte " + Audio.FlowNames[flow] + ":");
                    foreach (Endpoint e in Audio.List(flow))
                        sb.AppendLine("  " + e.Name + " | " + e.Id + " | " + e.Hardware);
                    Endpoint mine = Audio.FindSpeechMike(flow);
                    sb.AppendLine("  -> SpeechMike: " + (mine == null ? "(nicht gefunden)" : mine.Name + " | " + mine.Id));
                    if (mine != null)
                    {
                        bool? mute = Audio.GetMute(mine.Id);
                        sb.AppendLine("  Stumm " + Audio.FlowNames[flow] + ": " + (mute.HasValue ? mute.Value.ToString() : "(nicht lesbar)"));
                    }
                    for (int role = 0; role < 3; role++)
                    {
                        string id = Audio.GetDefault(flow, role);
                        sb.AppendLine("  Standard " + Audio.RoleNames[role] + ": " + id +
                                      (id != "" ? " (aktiv: " + Audio.IsActive(id) + ")" : ""));
                    }
                }
                bool enabled;
                string node = Device.MouseNode(out enabled);
                sb.AppendLine("Maus-Knoten: " + (node ?? "(nicht gefunden)") + (node != null ? " | aktiv: " + enabled : ""));
                sb.AppendLine("Autostart: " + Device.AutostartLink + " | vorhanden: " + File.Exists(Device.AutostartLink));
                // Selbstpruefung der Maus-Kette: 20 winzige Bewegungen einspeisen (zusammen null) und
                // zaehlen, wie viele als Raw Input ankommen.
                InputWindow probe = new InputWindow();
                probe.ListenToMouse(true);
                Application.DoEvents();
                int before = probe.MouseMessages;
                for (int i = 0; i < 10; i++) { Native.MoveMouse(1, 0); Native.MoveMouse(-1, 0); }
                DateTime until = DateTime.UtcNow.AddMilliseconds(400);
                while (DateTime.UtcNow < until) { Application.DoEvents(); Thread.Sleep(5); }
                sb.AppendLine("Maus-Kette: 20 eingespeist, " + (probe.MouseMessages - before) + " oder mehr empfangen");
                // Was kostet das Mithoeren? 4000 Meldungen einspeisen und die verbrauchte Rechenzeit messen
                // (Obergrenze: das Einspeisen selbst zaehlt mit).
                System.Diagnostics.Process self = System.Diagnostics.Process.GetCurrentProcess();
                before = probe.MouseMessages;
                TimeSpan cpu = self.TotalProcessorTime;
                for (int i = 0; i < 2000; i++)
                {
                    Native.MoveMouse(1, 0);
                    Native.MoveMouse(-1, 0);
                    if (i % 50 == 0) Application.DoEvents();
                }
                until = DateTime.UtcNow.AddMilliseconds(400);
                while (DateTime.UtcNow < until) { Application.DoEvents(); Thread.Sleep(5); }
                self.Refresh();
                int seen = probe.MouseMessages - before;
                double ms = (self.TotalProcessorTime - cpu).TotalMilliseconds;
                sb.AppendLine("Maus-Last: " + seen + " Meldungen, " + ms.ToString("0") + " ms Rechenzeit, " +
                              (seen > 0 ? (ms * 1000.0 / seen).ToString("0.0") : "?") + " Mikrosekunden je Meldung");
                probe.ListenToMouse(false);
                probe.DestroyHandle();
                foreach (string text in new string[] { "", "R", "Ctrl+Alt+F5", "RControlKey", "Win+H", "MediaPlayPause", "Murks" })
                    sb.AppendLine("Kombination \"" + text + "\" -> \"" + KeyCombo.Parse(text) + "\" | " + KeyCombo.Parse(text).Display());
            }
            catch (Exception ex)
            {
                sb.AppendLine("FEHLER: " + ex);
            }
            File.WriteAllText(file, sb.ToString(), new UTF8Encoding(false));
        }

        static void Shot(string file)
        {
            using (SettingsForm form = new SettingsForm(Settings.Load(), null))
            {
                form.StartPosition = FormStartPosition.Manual;
                form.Location = new Point(-5000, -5000);
                form.ShowInTaskbar = false;
                form.Show();
                Application.DoEvents();
                using (Bitmap bmp = new Bitmap(form.Width, form.Height))
                {
                    form.DrawToBitmap(bmp, new Rectangle(0, 0, form.Width, form.Height));
                    bmp.Save(file, ImageFormat.Png);
                }
            }
            // Die Tray-Symbole in den ueblichen Groessen, sechsfach vergroessert, auf dunkel und hell.
            int[] sizes = { 16, 20, 24, 32 };
            using (Bitmap sheet = new Bitmap(4 * 220, 2 * 220))
            {
                using (Graphics g = Graphics.FromImage(sheet))
                {
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
                    g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
                    for (int row = 0; row < 2; row++)
                    {
                        using (Brush back = new SolidBrush(row == 0 ? Color.FromArgb(32, 32, 32) : Color.FromArgb(243, 243, 243)))
                            g.FillRectangle(back, 0, row * 220, sheet.Width, 220);
                        for (int i = 0; i < sizes.Length; i++)
                        {
                            for (int state = 0; state < 2; state++)
                            {
                                using (Icon icon = TrayApp.MakeIcon(state == 1, sizes[i]))
                                using (Bitmap small = icon.ToBitmap())
                                {
                                    int scale = state == 0 ? 3 : 3;
                                    g.DrawImage(small, i * 220 + 8 + state * 105, row * 220 + 8,
                                                sizes[i] * scale, sizes[i] * scale);
                                    g.DrawImage(small, i * 220 + 8 + state * 105, row * 220 + 150);
                                }
                            }
                        }
                    }
                }
                sheet.Save(file + ".icons.png", ImageFormat.Png);
            }
        }
    }
}
