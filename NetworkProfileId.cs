using System.Runtime.InteropServices;

namespace SilNet;
internal static class NetworkProfileId
{
    // Early-bound vtable declarations follow Microsoft's netlistmgr.h. GUID retval
    // methods cannot be invoked reliably through late-bound IDispatch/dynamic.
    internal static string Read(string adapter)
    {
        if (!Guid.TryParse(adapter, out var adapterId)) return "";
        Manager? manager = null; Connections? connections = null; var ids = new List<string>();
        try
        {
            manager = (Manager)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("DCB00C01-570F-4A9B-8D69-199FDBA5723B"))!)!;
            connections = manager.GetNetworkConnections();
            while (connections.Next(1, out var connection, out uint fetched) == 0 && fetched == 1)
            {
                Profile? profile = null;
                try
                {
                    if (!connection.IsConnected() || connection.GetAdapterId() != adapterId) continue;
                    profile = connection.GetNetwork(); ids.Add(profile.GetNetworkId().ToString());
                }
                finally { if (profile is not null) Marshal.ReleaseComObject(profile); Marshal.ReleaseComObject(connection); }
            }
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException or ArgumentException) { return ""; }
        finally { if (connections is not null) Marshal.ReleaseComObject(connections); if (manager is not null) Marshal.ReleaseComObject(manager); }
        return string.Join(',', ids.Distinct().Order(StringComparer.Ordinal));
    }
    [ComImport, Guid("DCB00000-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    private interface Manager
    {
        [return: MarshalAs(UnmanagedType.Interface)] object GetNetworks(int flags);
        [return: MarshalAs(UnmanagedType.Interface)] Profile GetNetwork(Guid id);
        [return: MarshalAs(UnmanagedType.Interface)] Connections GetNetworkConnections();
    }
    [ComImport, Guid("DCB00006-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    private interface Connections
    {
        [return: MarshalAs(UnmanagedType.IUnknown)] object GetNewEnum();
        [PreserveSig] int Next(uint count, [MarshalAs(UnmanagedType.Interface)] out Connection connection, out uint fetched);
    }
    [ComImport, Guid("DCB00005-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    private interface Connection
    {
        [return: MarshalAs(UnmanagedType.Interface)] Profile GetNetwork();
        [return: MarshalAs(UnmanagedType.VariantBool)] bool IsConnectedToInternet();
        [return: MarshalAs(UnmanagedType.VariantBool)] bool IsConnected();
        int GetConnectivity();
        Guid GetConnectionId();
        Guid GetAdapterId();
    }
    [ComImport, Guid("DCB00002-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    private interface Profile
    {
        [return: MarshalAs(UnmanagedType.BStr)] string GetName();
        void UnusedSetName([MarshalAs(UnmanagedType.BStr)] string name);
        [return: MarshalAs(UnmanagedType.BStr)] string GetDescription();
        void UnusedSetDescription([MarshalAs(UnmanagedType.BStr)] string description);
        Guid GetNetworkId();
    }
}
