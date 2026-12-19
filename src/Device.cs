using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SpeechMike
{
    // Das Geraet selbst: finden, LED schalten, Maus-Teil in Windows ein-/ausschalten.
    static class Device
    {
        public const string UsbId = "VID_0911&PID_149A";

        public static string DeviceName(IntPtr device)
        {
            uint size = 0;
            Native.GetRawInputDeviceInfo(device, Native.RIDI_DEVICENAME, IntPtr.Zero, ref size);
            if (size == 0) return "";
            IntPtr buffer = Marshal.AllocHGlobal((int)(size + 1) * 2);
            try
            {
                uint got = Native.GetRawInputDeviceInfo(device, Native.RIDI_DEVICENAME, buffer, ref size);
                if (got == 0 || got == uint.MaxValue) return "";
                return Marshal.PtrToStringUni(buffer) ?? "";
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        public static List<string> RawDeviceNames()
        {
            List<string> names = new List<string>();
            uint count = 0;
            uint size = (uint)Marshal.SizeOf(typeof(Native.RAWINPUTDEVICELIST));
            Native.GetRawInputDeviceList(null, ref count, size);
            if (count == 0) return names;
            Native.RAWINPUTDEVICELIST[] list = new Native.RAWINPUTDEVICELIST[count];
            uint got = Native.GetRawInputDeviceList(list, ref count, size);
            if (got == uint.MaxValue) return names;
            for (int i = 0; i < got; i++) names.Add(DeviceName(list[i].Device));
            return names;
        }

        // Pfad der Tasten-Schnittstelle (MI_04) oder null, wenn das Geraet fehlt.
        public static string FindHidPath()
        {
            foreach (string name in RawDeviceNames())
                if (name.IndexOf(UsbId + "&MI_04", StringComparison.OrdinalIgnoreCase) >= 0) return name;
            return null;
        }

        public const byte LedOff = 0x00;
        public const byte LedGreen = 0x03;
        public const byte LedRed = 0x0C;

        // Ring am Mikrofon: Befehl 0x02, LED-Bits im 6. Nutzbyte (gemessen 19.12.: 0x03 gruen, 0x0C rot,
        // 0x04 rot langsam blinkend, 0x08 rot schnell blinkend; 0x30/0xC0 = kleine LED bei INSTR gruen/rot).
        public static bool SetLed(byte value)
        {
            string path = FindHidPath();
            if (path == null) return false;
            IntPtr h = Native.CreateFile(path, Native.GENERIC_WRITE, Native.FILE_SHARE_READ_WRITE, IntPtr.Zero,
                                         Native.OPEN_EXISTING, 0, IntPtr.Zero);
            if (h == IntPtr.Zero || h == Native.InvalidHandle) return false;
            try
            {
                byte[] report = new byte[10];
                report[1] = 0x02;
                report[7] = value;
                uint written;
                return Native.WriteFile(h, report, (uint)report.Length, out written, IntPtr.Zero);
            }
            finally
            {
                Native.CloseHandle(h);
            }
        }

        // Treiberknoten des Maus-Teils (MI_03). Liefert null, wenn er fehlt.
        public static string MouseNode(out bool enabled)
        {
            enabled = false;
            try
            {
                string query = "SELECT DeviceID, ConfigManagerErrorCode FROM Win32_PnPEntity " +
                               "WHERE DeviceID LIKE 'USB%" + UsbId + "&MI_03%'";
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(query))
                {
                    foreach (ManagementBaseObject o in searcher.Get())
                    {
                        string id = o["DeviceID"] as string;
                        if (string.IsNullOrEmpty(id)) continue;
                        enabled = Convert.ToInt32(o["ConfigManagerErrorCode"] ?? 0) != 22;
                        return id;
                    }
                }
            }
            catch (Exception)
            {
            }
            return null;
        }

        // Schaltet den Maus-Teil in Windows. Braucht Administratorrechte (Windows fragt nach).
        // false = abgelehnt oder fehlgeschlagen.
        public static bool SetMouseEnabled(string node, bool enable)
        {
            try
            {
                ProcessStartInfo info = new ProcessStartInfo();
                info.FileName = Path.Combine(Environment.SystemDirectory, "pnputil.exe");
                info.Arguments = (enable ? "/enable-device \"" : "/disable-device \"") + node + "\"";
                info.Verb = "runas";
                info.UseShellExecute = true;
                info.WindowStyle = ProcessWindowStyle.Hidden;
                using (Process p = Process.Start(info))
                {
                    if (p == null) return false;
                    p.WaitForExit(30000);
                    return p.HasExited && p.ExitCode == 0;
                }
            }
            catch (Win32Exception)
            {
                return false;   // Abfrage abgelehnt
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static string AutostartLink
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "SpeechMike.lnk"); }
        }

        public static bool SetAutostart(bool on)
        {
            try
            {
                if (!on)
                {
                    if (File.Exists(AutostartLink)) File.Delete(AutostartLink);
                    return true;
                }
                Type type = Type.GetTypeFromProgID("WScript.Shell");
                object shell = Activator.CreateInstance(type);
                object link = type.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod,
                                                null, shell, new object[] { AutostartLink });
                Type lt = link.GetType();
                lt.InvokeMember("TargetPath", System.Reflection.BindingFlags.SetProperty, null, link,
                                new object[] { Application.ExecutablePath });
                lt.InvokeMember("WorkingDirectory", System.Reflection.BindingFlags.SetProperty, null, link,
                                new object[] { Path.GetDirectoryName(Application.ExecutablePath) });
                lt.InvokeMember("Save", System.Reflection.BindingFlags.InvokeMethod, null, link, null);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
