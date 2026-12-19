using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SpeechMike
{
    // Unsichtbares Fenster, das die Meldungen des SpeechMike ueber Raw Input empfaengt.
    // Die Tasten-Schnittstelle ist immer angemeldet, die Maus nur auf Wunsch: sonst liefe
    // jede Bewegung jeder Maus durch dieses Programm.
    sealed class InputWindow : NativeWindow
    {
        public event Action<int> ButtonMask;
        public event Action<int, int> TrackballMove;
        public event Action DevicesChanged;

        const int BufferSize = 1024;
        static readonly int Header = 8 + 2 * IntPtr.Size;
        readonly IntPtr buffer = Marshal.AllocHGlobal(BufferSize);
        readonly Dictionary<IntPtr, bool> known = new Dictionary<IntPtr, bool>();
        bool mouse;

        // Zaehlt jede Mausmeldung, auch fremde: fuer die Selbstpruefung (--diag).
        public int MouseMessages;

        public InputWindow()
        {
            CreateHandle(new CreateParams());
            Register(0xFFA0, 0x0001, Native.RIDEV_INPUTSINK | Native.RIDEV_DEVNOTIFY, true);
        }

        void Register(ushort page, ushort usage, uint flags, bool on)
        {
            Native.RAWINPUTDEVICE[] d = new Native.RAWINPUTDEVICE[1];
            d[0].UsagePage = page;
            d[0].Usage = usage;
            d[0].Flags = on ? flags : Native.RIDEV_REMOVE;
            d[0].Target = on ? Handle : IntPtr.Zero;
            Native.RegisterRawInputDevices(d, 1, (uint)Marshal.SizeOf(typeof(Native.RAWINPUTDEVICE)));
        }

        public void ListenToMouse(bool on)
        {
            if (on == mouse) return;
            mouse = on;
            Register(0x0001, 0x0002, Native.RIDEV_INPUTSINK, on);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_INPUT)
            {
                OnInput(m.LParam);
            }
            else if (m.Msg == Native.WM_INPUT_DEVICE_CHANGE)
            {
                known.Clear();
                if (DevicesChanged != null) DevicesChanged();
            }
            base.WndProc(ref m);
        }

        void OnInput(IntPtr rawInput)
        {
            uint size = BufferSize;
            uint got = Native.GetRawInputData(rawInput, Native.RID_INPUT, buffer, ref size, (uint)Header);
            if (got == uint.MaxValue || got < Header) return;
            uint type = (uint)Marshal.ReadInt32(buffer, 0);
            IntPtr device = Marshal.ReadIntPtr(buffer, 8);
            if (type == Native.RIM_TYPEMOUSE) MouseMessages++;
            if (device == IntPtr.Zero) return;   // selbst erzeugte Eingaben
            bool mine;
            if (!known.TryGetValue(device, out mine))
            {
                mine = Device.DeviceName(device).IndexOf(Device.UsbId, StringComparison.OrdinalIgnoreCase) >= 0;
                known[device] = mine;
            }
            if (!mine) return;

            if (type == Native.RIM_TYPEHID)
            {
                int sizeHid = Marshal.ReadInt32(buffer, Header);
                int count = Marshal.ReadInt32(buffer, Header + 4);
                for (int n = 0; n < count; n++)
                {
                    int o = Header + 8 + n * sizeHid;
                    if (sizeHid < 10 || o + sizeHid > got) break;
                    // Byte 0 = Report-ID, Byte 1 = 0x80 (Tastenereignis), Bytes 8/9 = Bitmaske.
                    if (Marshal.ReadByte(buffer, o + 1) != 0x80) continue;
                    int mask = Marshal.ReadByte(buffer, o + 8) | (Marshal.ReadByte(buffer, o + 9) << 8);
                    if (ButtonMask != null) ButtonMask(mask);
                }
            }
            else if (type == Native.RIM_TYPEMOUSE)
            {
                int flags = (ushort)Marshal.ReadInt16(buffer, Header);
                if ((flags & 1) != 0) return;   // absolute Koordinaten
                int dx = Marshal.ReadInt32(buffer, Header + 12);
                int dy = Marshal.ReadInt32(buffer, Header + 16);
                if ((dx != 0 || dy != 0) && TrackballMove != null) TrackballMove(dx, dy);
            }
        }
    }
}
