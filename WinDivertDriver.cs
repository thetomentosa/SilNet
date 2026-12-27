using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace SilNet;

// Used only in the elevated worker, after closing DNS and waiting for winws2.
internal static class WinDivertDriver
{
    private const uint ScManagerConnect = 1, ServiceQueryStatus = 4, ServiceStop = 0x20;
    private const uint ControlStop = 1, Stopped = 1, StopPending = 3, Running = 4;
    private const int ServiceMissing = 1060, ServiceNotActive = 1062;
    internal const string Shared = "WinDivert başka bir uygulama tarafından kullanılıyor. Sürücü açık bırakıldı.";
    internal const string Unloaded = "WinDivert durduruldu.";

    internal static bool IsBundled(string? image)
    {
        if (string.IsNullOrWhiteSpace(image)) return false;
        image = image.Trim().Trim('"');
        if (image.StartsWith(@"\??\") || image.StartsWith(@"\\?\")) image = image[4..];
        return string.Equals(image, Path.Combine(EngineIntegrity.EngineDirectory, "WinDivert64.sys"),
            StringComparison.OrdinalIgnoreCase);
    }

    internal static string StopOwned(string? path, Func<bool> hasOpenHandles, Func<string> stop)
    {
        if (!IsBundled(path)) return "WinDivert bu SilNet kurulumuna ait olmadığı için açık bırakıldı.";
        return hasOpenHandles() ? Shared : stop();
    }

    internal static string StopIfIdle()
    {
        string message;
        try { message = StopService(); }
        catch (Exception ex)
        {
            AppLog.Write("WinDivert", ex.ToString());
            message = "WinDivert’in durduğu doğrulanamadı. Ayrıntılar Tanılama’da.";
        }
        if (message.Length > 0) AppLog.Write("WinDivert", message);
        return message;
    }

    private static string StopService()
    {
        using var manager = OpenSCManager(null, null, ScManagerConnect);
        if (manager.IsInvalid) throw new Win32Exception();
        using var service = OpenService(manager, "WinDivert", ServiceQueryStatus | ServiceStop);
        if (service.IsInvalid)
        {
            int error = Marshal.GetLastWin32Error();
            if (error == ServiceMissing) return "";
            throw new Win32Exception(error);
        }
        uint state = State(service);
        if (state == Stopped) return "";
        if (state == Running)
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\WinDivert");
            return StopOwned(key?.GetValue("ImagePath") as string, DnsBypass.HasOpenWinDivertHandles, () =>
            {
                if (!ControlService(service, ControlStop, out _) && Marshal.GetLastWin32Error() != ServiceNotActive)
                    throw new Win32Exception();
                return WaitForStop(service);
            });
        }
        if (state != StopPending) throw new IOException("WinDivert geçiş durumunda.");
        return WaitForStop(service);
    }

    private static string WaitForStop(ServiceHandle service)
    {
        for (int i = 0; i < 60; i++)
        {
            if (State(service) == Stopped) return Unloaded;
            Thread.Sleep(50);
        }
        throw new TimeoutException("WinDivert durdurma zaman aşımı.");
    }

    private static uint State(ServiceHandle service)
    {
        if (!QueryServiceStatus(service, out var status)) throw new Win32Exception();
        if (status.Type != 1) throw new IOException("WinDivert bir çekirdek sürücüsü değil.");
        return status.State;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ServiceStatus
    {
        internal uint Type, State, Accepted, Win32ExitCode, ServiceExitCode, CheckPoint, WaitHint;
    }

    private sealed class ServiceHandle : SafeHandleZeroOrMinusOneIsInvalid
    {
        public ServiceHandle() : base(true) { }
        protected override bool ReleaseHandle() => CloseServiceHandle(handle);
    }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern ServiceHandle OpenSCManager(string? machine, string? database, uint access);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern ServiceHandle OpenService(ServiceHandle manager, string name, uint access);
    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool QueryServiceStatus(ServiceHandle service, out ServiceStatus status);
    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool ControlService(ServiceHandle service, uint control, out ServiceStatus status);
    [DllImport("advapi32.dll")]
    private static extern bool CloseServiceHandle(IntPtr handle);
}
