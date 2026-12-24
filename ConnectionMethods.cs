namespace SilNet;
public sealed record ConnectionMethod(string Id, string Name)
{
    public static readonly ConnectionMethod[] All = [new("warp", "WARP · tüm internet"), new("standard", "Standart DPI yöntemleri"), new("apps", "Seçili uygulamalar")];
}
