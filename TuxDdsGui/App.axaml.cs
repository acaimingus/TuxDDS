using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using TuxDdsGui.Views;

namespace TuxDdsGui;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var mainWindow = new MainWindow();
            desktop.MainWindow = mainWindow;

            if (desktop.Args is { Length: > 0 })
            {
                mainWindow.TryLoadInitialFileFromArgs(desktop.Args);
            }
        }

        base.OnFrameworkInitializationCompleted();
    }
}