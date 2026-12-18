using System.Reflection;
using System.Runtime.InteropServices;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace TuxDdsGui.Views;

public partial class AboutWindow : Window
{
    public AboutWindow()
    {
        InitializeComponent();

        var assembly = Assembly.GetExecutingAssembly();
        var infoVersion = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        var version = !string.IsNullOrWhiteSpace(infoVersion)
            ? infoVersion.Split('+')[0]
            : assembly.GetName().Version?.ToString(3) ?? "unknown";
        var copyright = assembly.GetCustomAttribute<AssemblyCopyrightAttribute>()?.Copyright ?? string.Empty;

        TbVersion.Text = $"v{version}";
        TbCopyright.Text = copyright;
        TbRuntimeInfo.Text = $"{RuntimeInformation.FrameworkDescription} · {RuntimeInformation.OSArchitecture}";
    }

    private void OnOkClick(object? sender, RoutedEventArgs e)
    {
        Close();
    }
}
