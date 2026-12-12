using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;
using MarkRead.Core;

[assembly: InternalsVisibleTo("MarkRead.Smoke")]

namespace MarkRead;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (args is ["--register-markdown" or "--unregister-markdown"])
        {
            if (!OperatingSystem.IsWindows() || !IsAppExecutable(Environment.ProcessPath)) return 1;
            try
            {
                if (args[0] == "--unregister-markdown")
                {
                    WindowsMarkdownIntegration.UnregisterOpenWith(Environment.ProcessPath!);
                    return 0;
                }
                return WindowsMarkdownIntegration.RegisterOpenWith(Environment.ProcessPath!) ? 0 : 2;
            }
            catch (Exception) { return 1; }
        }
        return AppBuilder.Configure<App>().UsePlatformDetect().StartWithClassicDesktopLifetime(args);
    }

    internal static bool IsAppExecutable(string? path) =>
        string.Equals(Path.GetFileName(path), "MarkRead.exe", StringComparison.OrdinalIgnoreCase);
}

public sealed class App : Application
{
    public override void Initialize() => Styles.Add(new FluentTheme());

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var args = desktop.Args ?? [];
            var file = args.FirstOrDefault(arg => arg != "--no-activate");
            desktop.MainWindow = new ReaderWindow(SettingsStore.Local(Environment.ProcessPath), new RemoteContent(), file)
            {
                ShowActivated = !args.Contains("--no-activate")
            };
        }
        base.OnFrameworkInitializationCompleted();
    }
}
