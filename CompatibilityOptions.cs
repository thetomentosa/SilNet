using System.IO;
using Microsoft.Win32;

namespace SilNet;

public sealed record CompatibilityOptions
{
    public bool Discord { get; init; } = true;
    public bool Roblox { get; init; } = true;
    public string[] Executables { get; init; } = [];
    public string[] Domains { get; init; } = [];
    internal static readonly string[] ProtectedNames = ["RemotePlay.exe", "chiaki.exe", "chiaki-ng.exe", "SilNet.exe", "ProxiFyre.exe", "ciadpi.exe", "winws2.exe", "goodbyedpi.exe"];
    internal static string Executable(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 512 || value.Contains('*') || value.Contains('?') || value.Contains('"') || value.StartsWith(@"\\") || value.Length < 4 || value[1] != ':' || value[2] != '\\' || value[3..].Contains(':') || !Path.IsPathFullyQualified(value) || !value.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            throw new IOException("Yerel bir oyun veya uygulamanın .exe dosyasını seç.");
        string path = Path.GetFullPath(value);
        if (ProtectedNames.Contains(Path.GetFileName(path), StringComparer.OrdinalIgnoreCase)) throw new IOException("Bu uygulama uyumluluk listesine eklenemez; Remote Play her zaman doğrudan kalır.");
        return path;
    }
    internal CompatibilityOptions Validate()
    {
        if (Executables is null || Domains is null || Executables.Length > 24 || Domains.Length > 100) throw new IOException("En fazla 24 özel uygulama ve 100 alan adı eklenebilir.");
        if (!Discord && !Roblox && Executables.Length == 0) throw new IOException("En az bir uygulama seç.");
        return this with { Executables = Executables.Select(Executable).Distinct(StringComparer.OrdinalIgnoreCase).ToArray(), Domains = Domains.Select(SilNet.Domains.Normalize).Distinct(StringComparer.OrdinalIgnoreCase).ToArray() };
    }
    internal string[] Hosts => TargetService.All.Where(s => s.Id == "discord" && Discord || s.Id == "roblox" && Roblox).SelectMany(s => s.Hosts).Concat(Domains).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    internal string[] TestHosts => (Discord ? new[] { "discord.com" } : []).Concat(Roblox ? new[] { "roblox.com" } : []).Concat(Domains).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    internal string Label => string.Join(" + ", (Discord ? new[] { "Discord" } : []).Concat(Roblox ? new[] { "Roblox" } : []).Concat(Executables.Length > 0 ? [$"{Executables.Length} özel uygulama"] : []));
    internal string[] Patterns(string local, string programFiles, string programFilesX86, string? registeredRoblox = null)
    {
        var paths = new List<string>();
        if (Discord) paths.AddRange(CompatibilitySession.DiscordFolders(local).Select(p => p + @"\**"));
        if (Roblox)
        {
            foreach (var root in new[] { local, programFiles, programFilesX86 }.Where(p => !string.IsNullOrWhiteSpace(p)).Distinct(StringComparer.OrdinalIgnoreCase))
                foreach (string exe in new[] { "RobloxPlayerBeta.exe", "RobloxPlayerLauncher.exe", "RobloxPlayerInstaller.exe", "RobloxStudioBeta.exe" })
                    paths.Add(Path.Combine(root, "Roblox", "Versions", "**", exe));
            foreach (string exe in new[] { "RobloxPlayerBeta.exe", "Windows10Universal.exe" })
                paths.Add(Path.Combine(programFiles, "WindowsApps", "ROBLOXCORPORATION.ROBLOX_*", "**", exe));
            if (registeredRoblox is not null) paths.Add(ExactPattern(Executable(registeredRoblox)));
        }
        paths.AddRange(Executables.Select(Executable).Select(ExactPattern));
        return paths.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }
    // A plain path is a substring in ProxiFyre. A leading zero-segment ** forces
    // whole-path matching while the literal drive anchors this specific file.
    private static string ExactPattern(string path) => @"**\" + path;
    internal static string? RegisteredRoblox()
    {
        // Read only the current user's launch registration; never execute its command.
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Classes\roblox-player\shell\open\command");
            string value = (key?.GetValue(null) as string)?.Trim() ?? "";
            string exe = value.StartsWith('"') ? value[1..].Split('"')[0] : value.Split(' ')[0];
            if (!Path.GetFileName(exe).Equals("RobloxPlayerBeta.exe", StringComparison.OrdinalIgnoreCase) && !Path.GetFileName(exe).Equals("RobloxPlayerLauncher.exe", StringComparison.OrdinalIgnoreCase)) return null;
            return Executable(exe);
        }
        catch { return null; }
    }
}
