using System;
using System.Runtime.InteropServices;

namespace EarTrumpet.Interop.MMDeviceAPI
{
    [StructLayout(LayoutKind.Sequential)]
    struct AUDIO_VOLUME_NOTIFICATION_DATA
    {
        public Guid guidEventContext;
        public int bMuted;
        public float fMasterVolume;
        public uint nChannels;
        // First element of the native float afChannelVolumes[1] (offset 28 on every architecture).
        // Declared as IntPtr it would sit at 32 on 64-bit, shifting every channel by one.
        public float afChannelVolumes;
    }
}