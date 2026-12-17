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
        var version = assembly.GetName().Version?.ToString(3) ?? "1.0.0";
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
