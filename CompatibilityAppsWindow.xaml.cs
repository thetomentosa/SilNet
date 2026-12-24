using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using Microsoft.Win32;

namespace SilNet;
public partial class CompatibilityAppsWindow : Window
{
    private readonly ObservableCollection<string> executables;
    public CompatibilityOptions Options { get; private set; }
    public CompatibilityAppsWindow(CompatibilityOptions options)
    {
        InitializeComponent(); Options = options;
        executables = new(options.Executables); ExecutableList.ItemsSource = executables;
        DiscordChoice.IsChecked = options.Discord; RobloxChoice.IsChecked = options.Roblox;
        DomainsEditor.Text = string.Join(Environment.NewLine, options.Domains);
        MinHeight = Math.Min(MinHeight, SystemParameters.WorkArea.Height - 40);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height - 30);
    }
    private void Add_Click(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFileDialog { Title = "Oyunun veya uygulamanın gerçek .exe dosyasını seç", Filter = "Uygulama (*.exe)|*.exe", CheckFileExists = true, Multiselect = true };
        if (picker.ShowDialog(this) != true) return;
        try
        {
            var paths = picker.FileNames.Select(CompatibilityOptions.Executable).ToArray();
            if (executables.Union(paths, StringComparer.OrdinalIgnoreCase).Count() > 24) throw new IOException("En fazla 24 özel uygulama ekleyebilirsin.");
            foreach (var path in paths) if (!executables.Contains(path, StringComparer.OrdinalIgnoreCase)) executables.Add(path);
            ErrorText.Text = "";
        }
        catch (Exception ex) { ErrorText.Text = ex.Message; }
    }
    private void Remove_Click(object sender, RoutedEventArgs e) { if (ExecutableList.SelectedItem is string path) executables.Remove(path); }
    private void Save_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Options = new CompatibilityOptions { Discord = DiscordChoice.IsChecked == true, Roblox = RobloxChoice.IsChecked == true, Executables = executables.ToArray(), Domains = string.IsNullOrWhiteSpace(DomainsEditor.Text) ? [] : Domains.Parse(DomainsEditor.Text) }.Validate();
            DialogResult = true;
        }
        catch (Exception ex) { ErrorText.Text = ex.Message; }
    }
    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
