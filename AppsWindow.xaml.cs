using System.Windows;
namespace SilNet;
public partial class AppsWindow : Window
{
    private readonly string[] existing;
    private readonly ServiceChoice[] choices;
    public string[] Hosts { get; private set; }
    public AppsWindow(string[] hosts)
    {
        existing = hosts; Hosts = hosts; InitializeComponent();
        choices = TargetService.All.Select(s => new ServiceChoice(s, s.Hosts.Any(hosts.Contains))).ToArray(); ChoicesList.ItemsSource = choices;
        MinHeight = Math.Min(MinHeight, SystemParameters.WorkArea.Height - 40);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height - 30);
        SizeChanged += (_, _) => ResizeChoices();
        Loaded += (_, _) => ResizeChoices();
    }
    private void ResizeChoices()
    {
        System.Windows.Controls.Primitives.UniformGrid? FindGrid(DependencyObject element)
        {
            if (element is System.Windows.Controls.Primitives.UniformGrid grid) return grid;
            for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(element); i++)
                if (FindGrid(System.Windows.Media.VisualTreeHelper.GetChild(element, i)) is { } found) return found;
            return null;
        }
        if (FindGrid(ChoicesList) is { } panel) panel.Columns = ActualWidth < 700 ? 2 : 3;
    }
    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var hosts = TargetService.Merge(existing, choices.Where(x => x.Selected).Select(x => x.Service));
        if (hosts.Length == 0) { ErrorText.Text = "En az bir uygulama veya özel alan adı seçili olmalı."; return; }
        Hosts = hosts; DialogResult = true;
    }
    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
    private void Service_Checked(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.CheckBox { DataContext: ServiceChoice choice } && choice.Service.Id == "pornhub")
        { EasterEgg.Visibility = Visibility.Visible; EasterEggText.Text = "🧪 Araştırma modu açıldı. Peçeteni hazırla; bu araştırma göz yaşartabilir. 😉😘"; }
    }
    private void Service_Unchecked(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.CheckBox { DataContext: ServiceChoice choice } && choice.Service.Id == "pornhub") EasterEgg.Visibility = Visibility.Collapsed;
    }
}
