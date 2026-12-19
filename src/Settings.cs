using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace SpeechMike
{
    sealed class KeyBinding
    {
        public string Combo = "";
        public bool Hold;
    }

    sealed class PosBinding
    {
        public string Enter = "";
        public string Leave = "";
    }

    // Einstellungen als JSON-Datei neben der EXE (SpeechMike.json).
    sealed class Settings
    {
        // Belegung statt einer Tastenkombination: schaltet das Geraet ein/aus wie ein Klick aufs Symbol.
        public const string ToggleAction = "OnOff";

        public static string Normalize(string text)
        {
            return text == ToggleAction ? ToggleAction : KeyCombo.Parse(text).ToString();
        }

        public static readonly string[] KeyIds = { "BackSmall", "Eol", "Instr", "InsOvr", "FFwd", "FRwd" };
        public static readonly string[] KeyLabels = { "Rückseite klein", "EOL", "INSTR", "INS/OVR", "F.FWD", "F.RWD (Schieber, federnd)" };
        public static readonly string[] PosIds = { "Rec", "Stop", "Play" };
        public static readonly string[] PosLabels = { "REC", "STOP", "PLAY" };

        public readonly Dictionary<string, KeyBinding> KeyMap = new Dictionary<string, KeyBinding>();
        public readonly Dictionary<string, PosBinding> PosMap = new Dictionary<string, PosBinding>();
        // Vielfaches des Zeigerwegs, den Windows dem Trackball von sich aus gibt (1 bis 25, Vorgabe 19.12.).
        public const int MaxTrackballFactor = 25;
        public double TrackballFactor = 10.0;
        public bool Led = true;
        // Standardgeraete vor dem Einschalten ("render.console" -> Geraete-ID); null = nichts gemerkt.
        public Dictionary<string, string> PreviousDefaults;

        public static string FilePath
        {
            get { return Path.ChangeExtension(Application.ExecutablePath, ".json"); }
        }

        Settings()
        {
            foreach (string id in KeyIds) KeyMap[id] = new KeyBinding();
            foreach (string id in PosIds) PosMap[id] = new PosBinding();
            // Rechte Strg-Taste gehalten = "Dictate anywhere" der Claude-App (Quick write, Vorgabe der App).
            KeyMap["BackSmall"].Combo = "RControlKey";
            KeyMap["BackSmall"].Hold = true;
            KeyMap["Eol"].Combo = "Return";
            KeyMap["Instr"].Combo = ToggleAction;
            KeyMap["FFwd"].Combo = "MediaNextTrack";
            KeyMap["FRwd"].Combo = "MediaPreviousTrack";
            PosMap["Rec"].Enter = "R";
            PosMap["Rec"].Leave = "R";
            PosMap["Stop"].Enter = "MediaStop";
            PosMap["Play"].Enter = "MediaPlayPause";
        }

        public static Settings Load()
        {
            Settings s = new Settings();
            try
            {
                if (!File.Exists(FilePath)) return s;
                object parsed = new JavaScriptSerializer().DeserializeObject(File.ReadAllText(FilePath, Encoding.UTF8));
                Dictionary<string, object> root = parsed as Dictionary<string, object>;
                if (root == null) return s;

                Dictionary<string, object> keys = Sub(root, "keys");
                foreach (string id in KeyIds)
                {
                    Dictionary<string, object> k = Sub(keys, id);
                    if (k == null) continue;
                    s.KeyMap[id].Combo = Normalize(Str(k, "combo"));
                    s.KeyMap[id].Hold = Bool(k, "hold", false);
                }
                Dictionary<string, object> pos = Sub(root, "positions");
                foreach (string id in PosIds)
                {
                    Dictionary<string, object> p = Sub(pos, id);
                    if (p == null) continue;
                    s.PosMap[id].Enter = KeyCombo.Parse(Str(p, "enter")).ToString();
                    s.PosMap[id].Leave = KeyCombo.Parse(Str(p, "leave")).ToString();
                }
                object f;
                if (root.TryGetValue("trackballFactor", out f) && f != null)
                    s.TrackballFactor = Math.Max(1.0, Math.Min(MaxTrackballFactor, Convert.ToDouble(f, CultureInfo.InvariantCulture)));
                s.Led = Bool(root, "led", true);
                Dictionary<string, object> prev = Sub(root, "previousDefaults");
                if (prev != null)
                {
                    s.PreviousDefaults = new Dictionary<string, string>();
                    foreach (KeyValuePair<string, object> kv in prev)
                        s.PreviousDefaults[kv.Key] = kv.Value as string ?? "";
                }
            }
            catch (Exception)
            {
                // Unlesbare Datei: mit den Vorgaben weiterarbeiten.
            }
            return s;
        }

        public void Save()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("{\r\n  \"keys\": {\r\n");
            for (int i = 0; i < KeyIds.Length; i++)
            {
                KeyBinding k = KeyMap[KeyIds[i]];
                sb.Append("    ").Append(Q(KeyIds[i])).Append(": { \"combo\": ").Append(Q(k.Combo))
                  .Append(", \"hold\": ").Append(k.Hold ? "true" : "false").Append(" }")
                  .Append(i < KeyIds.Length - 1 ? ",\r\n" : "\r\n");
            }
            sb.Append("  },\r\n  \"positions\": {\r\n");
            for (int i = 0; i < PosIds.Length; i++)
            {
                PosBinding p = PosMap[PosIds[i]];
                sb.Append("    ").Append(Q(PosIds[i])).Append(": { \"enter\": ").Append(Q(p.Enter))
                  .Append(", \"leave\": ").Append(Q(p.Leave)).Append(" }")
                  .Append(i < PosIds.Length - 1 ? ",\r\n" : "\r\n");
            }
            sb.Append("  },\r\n  \"trackballFactor\": ")
              .Append(TrackballFactor.ToString("0.0", CultureInfo.InvariantCulture))
              .Append(",\r\n  \"led\": ").Append(Led ? "true" : "false");
            if (PreviousDefaults != null)
            {
                sb.Append(",\r\n  \"previousDefaults\": {\r\n");
                int n = 0;
                foreach (KeyValuePair<string, string> kv in PreviousDefaults)
                {
                    sb.Append("    ").Append(Q(kv.Key)).Append(": ").Append(Q(kv.Value))
                      .Append(++n < PreviousDefaults.Count ? ",\r\n" : "\r\n");
                }
                sb.Append("  }");
            }
            sb.Append("\r\n}\r\n");
            try
            {
                File.WriteAllText(FilePath, sb.ToString(), new UTF8Encoding(false));
            }
            catch (Exception)
            {
                // Nicht schreibbar: die Einstellung gilt dann nur fuer diesen Lauf.
            }
        }

        static string Q(string s)
        {
            StringBuilder sb = new StringBuilder("\"");
            foreach (char c in s ?? "")
            {
                if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                else if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4"));
                else sb.Append(c);
            }
            return sb.Append('"').ToString();
        }

        static Dictionary<string, object> Sub(Dictionary<string, object> d, string key)
        {
            object o;
            if (d == null || !d.TryGetValue(key, out o)) return null;
            return o as Dictionary<string, object>;
        }

        static string Str(Dictionary<string, object> d, string key)
        {
            object o;
            return d.TryGetValue(key, out o) ? o as string ?? "" : "";
        }

        static bool Bool(Dictionary<string, object> d, string key, bool fallback)
        {
            object o;
            return d.TryGetValue(key, out o) && o is bool ? (bool)o : fallback;
        }
    }
}
