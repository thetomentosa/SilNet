using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Threading;

namespace SilNet;

public sealed record NetworkSnapshot(string Fingerprint, string Label, bool Connected, bool ProfileIdentified = false);
internal sealed class NetworkMonitor : IDisposable
{
    private readonly Dispatcher dispatcher;
    private readonly DispatcherTimer debounce, poll;
    private readonly Func<NetworkSnapshot> capture;
    private readonly bool subscribed;
    private bool disposed;
    private string previous;
    public event Action? Changing;
    public event Action<NetworkSnapshot>? Settled;
    internal NetworkMonitor(Dispatcher dispatcher, Func<NetworkSnapshot>? capture = null, bool subscribe = true, TimeSpan? delay = null)
    {
        this.dispatcher = dispatcher; this.capture = capture ?? LocalNetwork.Capture; subscribed = subscribe;
        previous = this.capture().Fingerprint;
        debounce = new DispatcherTimer(DispatcherPriority.Background, dispatcher) { Interval = delay ?? TimeSpan.FromSeconds(2) };
        debounce.Tick += (_, _) => { debounce.Stop(); var state = this.capture(); previous = state.Fingerprint; Settled?.Invoke(state); };
        poll = new DispatcherTimer(DispatcherPriority.Background, dispatcher) { Interval = TimeSpan.FromSeconds(10) };
        poll.Tick += (_, _) => { if (this.capture().Fingerprint != previous) SignalChange(); };
        if (subscribe) { NetworkChange.NetworkAddressChanged += AddressChanged; NetworkChange.NetworkAvailabilityChanged += AvailabilityChanged; poll.Start(); }
    }
    private void AddressChanged(object? sender, EventArgs e) => SignalChange();
    private void AvailabilityChanged(object? sender, NetworkAvailabilityEventArgs e) => SignalChange();
    internal void SignalChange()
    {
        if (disposed || dispatcher.HasShutdownStarted) return;
        if (!dispatcher.CheckAccess())
        {
            try { dispatcher.BeginInvoke(SignalChange); } catch (InvalidOperationException) { }
            return;
        }
        if (disposed) return;
        Changing?.Invoke(); debounce.Stop(); debounce.Start();
    }
    public void Dispose()
    {
        disposed = true; debounce.Stop(); poll.Stop();
        if (subscribed) { NetworkChange.NetworkAddressChanged -= AddressChanged; NetworkChange.NetworkAvailabilityChanged -= AvailabilityChanged; }
    }
}

public static class RouteSnapshot
{
    internal static uint? BestInterface(AddressFamily family)
    {
        byte[] destination = new byte[family == AddressFamily.InterNetwork ? 16 : 28];
        BitConverter.GetBytes((ushort)family).CopyTo(destination, 0);
        IPAddress.Parse(family == AddressFamily.InterNetwork ? "1.1.1.1" : "2606:4700:4700::1111").GetAddressBytes().CopyTo(destination, family == AddressFamily.InterNetwork ? 4 : 8);
        return GetBestInterfaceEx(destination, out uint index) == 0 ? index : null;
    }
    internal static NetworkSnapshot Capture()
    {
        try
        {
            var available = NetworkInterface.GetAllNetworkInterfaces().Where(x => x.OperationalStatus == OperationalStatus.Up && x.NetworkInterfaceType != NetworkInterfaceType.Loopback).ToArray();
            NetworkInterface? selected = null;
            foreach (var family in new[] { AddressFamily.InterNetwork, AddressFamily.InterNetworkV6 })
            {
                var route = BestInterface(family);
                if (route is null) continue;
                selected = available.FirstOrDefault(adapter =>
                {
                    try { var properties = adapter.GetIPProperties(); return (family == AddressFamily.InterNetwork ? properties.GetIPv4Properties()?.Index : properties.GetIPv6Properties()?.Index) == route; }
                    catch (NetworkInformationException) { return false; }
                });
                if (selected is not null) break;
            }
            if (selected is null) return new("offline", "Ağ bağlantısı bulunamadı", false);
            var details = selected.GetIPProperties();
            string gateways = string.Join(',', details.GatewayAddresses.Select(x => x.Address.ToString()).Order(StringComparer.Ordinal));
            string addresses = string.Join(',', details.UnicastAddresses.Where(x => !x.Address.IsIPv6LinkLocal).Select(x => x.Address.AddressFamily == AddressFamily.InterNetwork ? x.Address.ToString() : "v6:" + Convert.ToHexString(x.Address.GetAddressBytes()[..8])).Distinct().Order(StringComparer.Ordinal));
            string dns = string.Join(',', details.DnsAddresses.Select(x => x.ToString()).Order(StringComparer.Ordinal));
            string wifi = ProfileIdentity(selected.Id);
            return new(Identity(selected.Id, gateways, addresses, dns, wifi), selected.Name, true, wifi.Length != 0);
        }
        catch (Exception ex) when (ex is NetworkInformationException or System.ComponentModel.Win32Exception or DllNotFoundException or EntryPointNotFoundException)
        { return new("offline", "Ağ bilgisi alınamadı", false); }
    }
    internal static string Identity(string adapter, string gateways, string addresses, string dns, string wifi = "") => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(adapter + "|" + gateways + "|" + addresses + "|" + dns + "|" + wifi)))[..24];
    internal static string ProfileIdentity(string adapter) => NetworkProfileId.Read(adapter);
    [DllImport("iphlpapi.dll")] private static extern uint GetBestInterfaceEx([In] byte[] destination, out uint bestIndex);
}
