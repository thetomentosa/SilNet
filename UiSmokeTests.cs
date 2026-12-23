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
                    Check(Element("CompatibilityCheck").IsVisible && Element("CompatibilityCheck").ActualWidth > 180, $"{size.Item1}px: Discord compatibility control is visible and usable");
                    var scroll = (ScrollViewer)window.FindName("PageScroll");
                    scroll.ScrollToBottom();
                    await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                    Check(scroll.ScrollableHeight <= 0 || scroll.VerticalOffset > 0, $"{size.Item1}px: settings remain scrollable");
                    scroll.ScrollToTop();
                }
            }
        }
        await File.WriteAllTextAsync(destination, JsonSerializer.Serialize(results, new JsonSerializerOptions { WriteIndented = true }));
    }
}
