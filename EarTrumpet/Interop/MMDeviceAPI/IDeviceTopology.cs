using System;
using System.Runtime.InteropServices;

namespace EarTrumpet.Interop.MMDeviceAPI
{
    // DeviceTopology API (devicetopology.h). Each interface declares its vtable up to
    // the last method used; trailing methods are omitted.

    public enum PartType : uint
    {
        Connector = 0,
        Subunit = 1,
    }

    [Guid("2A07407E-6497-4A18-9787-32F79BD0D98F")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IDeviceTopology
    {
        uint GetConnectorCount();
        [return: MarshalAs(UnmanagedType.Interface)]
        IConnector GetConnector(uint index);
    }

    [Guid("9C2C4058-23F5-41DE-877A-DF3AF236A09E")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IConnector
    {
        uint GetConnectorType();
        uint GetDataFlow();
        void ConnectTo([MarshalAs(UnmanagedType.Interface)] IConnector connectTo);
        void Disconnect();
        [return: MarshalAs(UnmanagedType.Bool)]
        bool IsConnected();
        [return: MarshalAs(UnmanagedType.Interface)]
        IConnector GetConnectedTo();
    }

    [Guid("AE2DE0E4-5BCA-4F2D-AA46-5D13F8FDB3A9")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IPart
    {
        [return: MarshalAs(UnmanagedType.LPWStr)]
        string GetName();
        uint GetLocalId();
        [return: MarshalAs(UnmanagedType.LPWStr)]
        string GetGlobalId();
        PartType GetPartType();
        Guid GetSubType();
        uint GetControlInterfaceCount();
        [return: MarshalAs(UnmanagedType.Interface)]
        IControlInterface GetControlInterface(uint index);
        [return: MarshalAs(UnmanagedType.Interface)]
        IPartsList EnumPartsIncoming();
        [return: MarshalAs(UnmanagedType.Interface)]
        IPartsList EnumPartsOutgoing();
        [return: MarshalAs(UnmanagedType.Interface)]
        object GetTopologyObject();
        void Activate(uint dwClsContext, ref Guid refiid, [MarshalAs(UnmanagedType.Interface)] out object ppvObject);
    }

    [Guid("6DAA848C-5EB0-45CC-AEA5-998A2CDA1FFB")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IPartsList
    {
        uint GetCount();
        [return: MarshalAs(UnmanagedType.Interface)]
        IPart GetPart(uint index);
    }

    [Guid("45D37C3F-5140-444A-AE24-400789F3CBF3")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IControlInterface
    {
        [return: MarshalAs(UnmanagedType.LPWStr)]
        string GetName();
        Guid GetIID();
    }

    // IAudioVolumeLevel adds nothing to IPerChannelDbLevel, so this is that vtable.
    [Guid("7FB7B48F-531D-44A2-BCB3-5AD5A134B3DC")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IAudioVolumeLevel
    {
        uint GetChannelCount();
        void GetLevelRange(uint channel, out float minLevelDb, out float maxLevelDb, out float steppingDb);
        float GetLevel(uint channel);
    }

    [Guid("DF45AEEA-B74A-4B6B-AFAD-2366B6AA012E")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IAudioMute
    {
        void SetMute([MarshalAs(UnmanagedType.Bool)] bool muted, IntPtr eventContext);
        [return: MarshalAs(UnmanagedType.Bool)]
        bool GetMute();
    }
}
