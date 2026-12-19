using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace SpeechMike
{
    sealed class Endpoint
    {
        public string Id;
        public string Name;
        public string Hardware;
        public int Flow;
    }

    // Windows-Standardgeraete lesen und setzen (Core Audio + IPolicyConfig).
    static class Audio
    {
        public const int Render = 0;
        public const int Capture = 1;
        public static readonly string[] FlowNames = { "render", "capture" };
        public static readonly string[] RoleNames = { "console", "multimedia", "communications" };
        const int StateActive = 1;

        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        class MMDeviceEnumerator { }

        [ComImport, Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")]
        class PolicyConfigClient { }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceEnumerator
        {
            [PreserveSig] int EnumAudioEndpoints(int flow, int stateMask, out IMMDeviceCollection devices);
            [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
            [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
        }

        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceCollection
        {
            [PreserveSig] int GetCount(out int count);
            [PreserveSig] int Item(int index, out IMMDevice device);
        }

        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDevice
        {
            [PreserveSig] int Activate(ref Guid iid, int context, IntPtr activationParams,
                                       [MarshalAs(UnmanagedType.IUnknown)] out object instance);
            [PreserveSig] int OpenPropertyStore(int access, out IPropertyStore store);
            [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
            [PreserveSig] int GetState(out int state);
        }

        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPropertyStore
        {
            [PreserveSig] int GetCount(out int count);
            [PreserveSig] int GetAt(int index, out PROPERTYKEY key);
            [PreserveSig] int GetValue(ref PROPERTYKEY key, out PROPVARIANT value);
        }

        // Nur SetDefaultEndpoint wird gerufen; die zehn Eintraege davor halten die Reihenfolge der Tabelle.
        [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPolicyConfig
        {
            [PreserveSig] int GetMixFormat();
            [PreserveSig] int GetDeviceFormat();
            [PreserveSig] int ResetDeviceFormat();
            [PreserveSig] int SetDeviceFormat();
            [PreserveSig] int GetProcessingPeriod();
            [PreserveSig] int SetProcessingPeriod();
            [PreserveSig] int GetShareMode();
            [PreserveSig] int SetShareMode();
            [PreserveSig] int GetPropertyValue();
            [PreserveSig] int SetPropertyValue();
            [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string deviceId, int role);
        }

        // Nur SetMute/GetMute werden gerufen; die elf Eintraege davor halten die Reihenfolge der Tabelle.
        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioEndpointVolume
        {
            [PreserveSig] int RegisterControlChangeNotify();
            [PreserveSig] int UnregisterControlChangeNotify();
            [PreserveSig] int GetChannelCount();
            [PreserveSig] int SetMasterVolumeLevel();
            [PreserveSig] int SetMasterVolumeLevelScalar();
            [PreserveSig] int GetMasterVolumeLevel();
            [PreserveSig] int GetMasterVolumeLevelScalar();
            [PreserveSig] int SetChannelVolumeLevel();
            [PreserveSig] int SetChannelVolumeLevelScalar();
            [PreserveSig] int GetChannelVolumeLevel();
            [PreserveSig] int GetChannelVolumeLevelScalar();
            [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, IntPtr context);
            [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
        }

        static IAudioEndpointVolume Volume(string id)
        {
            IMMDevice dev;
            if (string.IsNullOrEmpty(id) || Enumerator().GetDevice(id, out dev) != 0 || dev == null) return null;
            Guid iid = typeof(IAudioEndpointVolume).GUID;
            object instance;
            if (dev.Activate(ref iid, 0x17, IntPtr.Zero, out instance) != 0) return null;
            return instance as IAudioEndpointVolume;
        }

        // Stummschaltung des Endpunkts in Windows (gilt fuer alle Programme).
        public static bool SetMute(string id, bool mute)
        {
            try
            {
                IAudioEndpointVolume v = Volume(id);
                return v != null && v.SetMute(mute, IntPtr.Zero) >= 0;
            }
            catch (Exception)
            {
                return false;
            }
        }

        // null = nicht lesbar
        public static bool? GetMute(string id)
        {
            try
            {
                IAudioEndpointVolume v = Volume(id);
                bool mute;
                if (v == null || v.GetMute(out mute) != 0) return null;
                return mute;
            }
            catch (Exception)
            {
                return null;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        struct PROPERTYKEY
        {
            public Guid Format;
            public uint Id;
            public PROPERTYKEY(string guid, uint id) { Format = new Guid(guid); Id = id; }
        }

        [StructLayout(LayoutKind.Sequential)]
        struct PROPVARIANT
        {
            public ushort Type;
            public ushort Reserved1;
            public ushort Reserved2;
            public ushort Reserved3;
            public IntPtr Pointer;
            public IntPtr Extra;
        }

        [DllImport("ole32.dll")]
        static extern int PropVariantClear(ref PROPVARIANT value);

        static readonly PROPERTYKEY FriendlyNameKey = new PROPERTYKEY("A45C254E-DF1C-4EFD-8020-67D146A850E0", 14);
        // Traegt den Pfad des Treiberknotens, z. B. "{1}.USB\VID_0911&PID_149A&MI_00\...".
        static readonly PROPERTYKEY HardwareKey = new PROPERTYKEY("B3F8FA53-0004-438E-9003-51A46E139BFC", 2);

        static IMMDeviceEnumerator Enumerator()
        {
            return (IMMDeviceEnumerator)new MMDeviceEnumerator();
        }

        static string ReadString(IPropertyStore store, PROPERTYKEY key)
        {
            PROPVARIANT v;
            if (store.GetValue(ref key, out v) != 0) return "";
            string s = v.Type == 31 && v.Pointer != IntPtr.Zero ? Marshal.PtrToStringUni(v.Pointer) : "";
            PropVariantClear(ref v);
            return s ?? "";
        }

        public static List<Endpoint> List(int flow)
        {
            List<Endpoint> result = new List<Endpoint>();
            IMMDeviceCollection col;
            if (Enumerator().EnumAudioEndpoints(flow, StateActive, out col) != 0 || col == null) return result;
            int count;
            col.GetCount(out count);
            for (int i = 0; i < count; i++)
            {
                IMMDevice dev;
                if (col.Item(i, out dev) != 0 || dev == null) continue;
                Endpoint e = new Endpoint();
                e.Flow = flow;
                dev.GetId(out e.Id);
                IPropertyStore store;
                if (dev.OpenPropertyStore(0, out store) == 0 && store != null)
                {
                    e.Name = ReadString(store, FriendlyNameKey);
                    e.Hardware = ReadString(store, HardwareKey);
                }
                result.Add(e);
            }
            return result;
        }

        public static Endpoint FindSpeechMike(int flow)
        {
            List<Endpoint> all = List(flow);
            foreach (Endpoint e in all)
                if ((e.Hardware ?? "").IndexOf(Device.UsbId, StringComparison.OrdinalIgnoreCase) >= 0) return e;
            foreach (Endpoint e in all)
                if ((e.Name ?? "").IndexOf("SpeechMike", StringComparison.OrdinalIgnoreCase) >= 0) return e;
            return null;
        }

        public static string GetDefault(int flow, int role)
        {
            IMMDevice dev;
            if (Enumerator().GetDefaultAudioEndpoint(flow, role, out dev) != 0 || dev == null) return "";
            string id;
            dev.GetId(out id);
            return id ?? "";
        }

        public static bool IsActive(string id)
        {
            IMMDevice dev;
            if (Enumerator().GetDevice(id, out dev) != 0 || dev == null) return false;
            int state;
            return dev.GetState(out state) == 0 && state == StateActive;
        }

        public static bool SetDefault(string id, int role)
        {
            if (string.IsNullOrEmpty(id)) return false;
            try
            {
                IPolicyConfig config = (IPolicyConfig)new PolicyConfigClient();
                return config.SetDefaultEndpoint(id, role) == 0;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
