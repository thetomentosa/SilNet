using System.ComponentModel;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Principal;

namespace SilNet;

// The NDIS redirector reflects selected TCP packets into its own local listener.
// Windows Firewall needs an inbound exception for that exact executable/port pair.
// Never disable a firewall profile or create a blanket port-only exception.
internal sealed class CompatibilityFirewall : IDisposable
{
    internal static string RuleName => "SilNet Discord compatibility " + WindowsIdentity.GetCurrent().User!.Value;
    internal static int[] ListeningPorts(int pid)
    {
        var ports = new HashSet<int>();
        foreach (int family in new[] { 2, 23 })
        {
            int size = 0;
            uint error = GetExtendedTcpTable(IntPtr.Zero, ref size, false, family, 3, 0);
            if (error != 122 && error != 0) throw new Win32Exception((int)error);
            for (int retry = 0; retry < 4; retry++)
            {
                int allocated = size; var table = Marshal.AllocHGlobal(allocated);
                try
                {
                    error = GetExtendedTcpTable(table, ref size, false, family, 3, 0);
                    if (error == 122) continue;
                    if (error != 0) throw new Win32Exception((int)error);
                    int count = Marshal.ReadInt32(table), stride = family == 2 ? 24 : 56;
                    if (count < 0 || count > (allocated - 4) / stride) throw new IOException("Geçersiz TCP tablosu.");
                    for (int i = 0; i < count; i++)
                    {
                        var row = IntPtr.Add(table, 4 + i * stride);
                        if (Marshal.ReadInt32(row, family == 2 ? 20 : 52) != pid) continue;
                        int port = (ushort)IPAddress.NetworkToHostOrder((short)Marshal.ReadInt32(row, family == 2 ? 8 : 20));
                        if (port > 0) ports.Add(port);
                    }
                    break;
                }
                finally { Marshal.FreeHGlobal(table); }
            }
            if (error != 0) throw new Win32Exception((int)error);
        }
        return ports.Order().ToArray();
    }
    internal CompatibilityFirewall(int pid, string executable)
    {
        var ports = ListeningPorts(pid);
        if (ports.Length == 0 || ports.Length > 8) throw new IOException("Uyumluluk dinleme portları doğrulanamadı.");
        Remove();
        dynamic policy = Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FwPolicy2")!)!;
        dynamic rule = Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FWRule")!)!;
        try
        {
            rule.Name = RuleName;
            rule.Description = "SilNet uyumluluk oturumunun uygulama ve TCP portlarıyla sınırlı yerel yönlendirme izni.";
            rule.ApplicationName = executable;
            rule.Protocol = 6; rule.LocalPorts = string.Join(",", ports);
            rule.Direction = 1; rule.Action = 1; rule.Enabled = true; rule.Profiles = int.MaxValue;
            rule.EdgeTraversal = false;
            policy.Rules.Add(rule);
        }
        finally { Marshal.FinalReleaseComObject(rule); Marshal.FinalReleaseComObject(policy); }
    }
    internal static void Remove()
    {
        dynamic policy = Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FwPolicy2")!)!;
        try { policy.Rules.Remove(RuleName); }
        catch (COMException ex) when (ex.HResult == unchecked((int)0x80070002)) { }
        finally { Marshal.FinalReleaseComObject(policy); }
    }
    public void Dispose()
    {
        try { Remove(); } catch (Exception ex) { AppLog.Write("Compatibility firewall cleanup", ex.Message); }
    }
    [DllImport("iphlpapi.dll")]
    private static extern uint GetExtendedTcpTable(IntPtr table, ref int size, [MarshalAs(UnmanagedType.Bool)] bool order, int family, int tableClass, uint reserved);
}
