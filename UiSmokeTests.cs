using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace SilNet;

internal static class UiSmokeTests
{
    internal static async Task RunAsync(MainWindow window, string destination)
    {
        var results = new List<string>();
        window.PreviewCompatibility(null);
        void Check(bool valid, string label)
        {
            if (!valid) throw new InvalidOperationException("UI FAIL: " + label);
            results.Add("PASS: " + label);
        }
        FrameworkElement Element(string name) => (FrameworkElement)window.FindName(name);
        Rect Bounds(string name)
        {
            var element = Element(name);
            return element.TransformToAncestor(window).TransformBounds(new Rect(element.RenderSize));
        }
        foreach (var size in new[] { (640d, 560d), (720d, 660d), (900d, 740d), (1180d, 830d) })
        {
            window.Width = size.Item1; window.Height = size.Item2;
            foreach (var page in new[] { "home", "targets", "diagnostics", "settings" })
            {
                window.ShowPage(page);
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                window.UpdateLayout();
                var selected = page switch { "targets" => "TargetsPage", "diagnostics" => "DiagnosticsPage", "settings" => "SettingsPage", _ => "HomePage" };
                Check(Element(selected).IsVisible, $"{size.Item1}px: {page} navigation displays its page");
                Check(!Bounds("PageTitle").IntersectsWith(Bounds("UpdatePill")), $"{size.Item1}px: {page} heading and update action do not overlap");
                if (page == "home")
                {
                    Check(!Bounds("HeroCard").IntersectsWith(Bounds("OptionsPanel")), $"{size.Item1}px: connection and provider panels do not overlap");
                    Check(Element("OptionsPanel").ActualWidth > 200, $"{size.Item1}px: provider controls retain usable width");
                }
                if (page == "settings")
                {
                    Check(Element("ConnectionModePicker").IsVisible && Element("ConnectionModePicker").ActualWidth > 180, $"{size.Item1}px: connection mode control is visible and usable");
                    var scroll = (ScrollViewer)window.FindName("PageScroll");
                    scroll.ScrollToBottom();
                    await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                    Check(scroll.ScrollableHeight <= 0 || scroll.VerticalOffset > 0, $"{size.Item1}px: settings remain scrollable");
                    scroll.ScrollToTop();
                }
            }
        }
        window.PreviewCompatibility(new());
        foreach (double width in new[] { 640d, 720d, 1180d })
        {
            window.Width = width; window.ShowPage("home");
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle); window.UpdateLayout();
            Check(((CheckBox)window.FindName("RobloxChip")).IsChecked == true && Element("RobloxChip").IsEnabled, $"{width}px: Roblox is selected and editable in compatibility mode");
            Check(((TextBlock)window.FindName("ModeStatus")).Text.Contains("Roblox"), $"{width}px: compatibility mode names Roblox");
            Check(!Bounds("HeroCard").IntersectsWith(Bounds("OptionsPanel")), $"{width}px: compatibility home panels do not overlap");
        }
        var selection = new CompatibilityAppsWindow(new()) { Left = -10000, Top = -10000, ShowInTaskbar = false };
        selection.Show(); await Dispatcher.Yield(DispatcherPriority.ApplicationIdle); selection.UpdateLayout();
        Check(((CheckBox)selection.FindName("RobloxChoice")).IsChecked == true && ((CheckBox)selection.FindName("DiscordChoice")).IsChecked == true, "Compatibility picker preserves default Discord and Roblox choices");
        Check(((FrameworkElement)selection.Content).ActualWidth > 400, "Compatibility picker has usable content width");
        selection.Close();
        window.PreviewWarp();
        foreach (double width in new[] { 640d, 720d, 1180d })
        {
            window.Width = width; window.ShowPage("home");
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle); window.UpdateLayout();
            Check(Element("OptionsPanel").Visibility == Visibility.Collapsed && Grid.GetColumnSpan(Element("HeroCard")) == 3, $"{width}px: WARP home has one connection action without ISP/app selectors");
            window.ShowPage("settings"); await Dispatcher.Yield(DispatcherPriority.ApplicationIdle); window.UpdateLayout();
            Check(Element("WarpSettingsCard").IsVisible && !Element("CompatibilityCard").IsVisible, $"{width}px: WARP settings show the official client setup");
        }
        var consent = new WarpSetupWindow(new EngineClient(false)) { Left = -10000, Top = -10000, ShowInTaskbar = false };
        consent.Show(); await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Check(!((Button)consent.FindName("InstallButton")).IsEnabled && ((CheckBox)consent.FindName("ConsentCheck")).IsChecked != true, "WARP setup requires explicit unchecked-by-default Cloudflare consent");
        consent.Close();
        await File.WriteAllTextAsync(destination, JsonSerializer.Serialize(results, new JsonSerializerOptions { WriteIndented = true }));
    }
}
