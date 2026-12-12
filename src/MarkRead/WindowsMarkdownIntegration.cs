using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32;

namespace MarkRead;

internal enum MarkdownRegistration { Unregistered, ThisInstallation, AnotherInstallation }

[SupportedOSPlatform("windows")]
internal static class WindowsMarkdownIntegration
{
    internal const string ProgId = "MarkRead.Markdown";
    internal const string ApplicationName = "MarkRead.Markdown";
    internal const string CapabilitiesPath = @"Software\MarkRead\Capabilities";
    internal const string DefaultAppsUri = "ms-settings:defaultapps?registeredAppUser=MarkRead.Markdown";
    private const string ProgIdPath = @"Software\Classes\" + ProgId;
    private const string CommandPath = ProgIdPath + @"\shell\open\command";
    private const string OpenWithPath = @"Software\Classes\.md\OpenWithProgids";
    private const string RegisteredApplicationsPath = @"Software\RegisteredApplications";
    private const string OwnerValue = "MarkReadRegistrationOwner";

    public static MarkdownRegistration GetStatus(string exePath) => GetStatus(Registry.CurrentUser, exePath);

    public static bool RegisterOpenWith(string exePath) => WithLock(() =>
    {
        bool changed = RegisterOpenWith(Registry.CurrentUser, exePath);
        if (changed) NotifyShell();
        return changed;
    });

    public static bool UnregisterOpenWith(string exePath) => WithLock(() =>
    {
        bool changed = UnregisterOpenWith(Registry.CurrentUser, exePath);
        if (changed) NotifyShell();
        return changed;
    });

    public static bool OpenDefaultAppsSettings()
    {
        // Windows handles this constant URI; document links never launch this scheme.
        using var settings = Process.Start(new ProcessStartInfo(DefaultAppsUri) { UseShellExecute = true });
        // Shell activation can reuse an existing Settings process and return no process handle.
        return true;
    }

    private static string ExactPath(string exePath)
    {
        if (!Path.IsPathFullyQualified(exePath) || exePath.Contains('"') ||
            exePath.Any(char.IsControl) || !string.Equals(Path.GetFileName(exePath), "MarkRead.exe", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Expected a fully qualified MarkRead.exe path.", nameof(exePath));
        return Path.GetFullPath(exePath);
    }

    internal static string OpenCommand(string exePath) => $"\"{ExactPath(exePath)}\" \"%1\"";

    internal static MarkdownRegistration GetStatus(RegistryKey root, string exePath)
    {
        string path = ExactPath(exePath);
        using var prog = root.OpenSubKey(ProgIdPath);
        using var command = root.OpenSubKey(CommandPath);
        if (prog is null) return MarkdownRegistration.Unregistered;
        var owner = prog.GetValue(OwnerValue) as string;
        var existingCommand = command?.GetValue(null) as string;
        if (string.Equals(owner, path, StringComparison.OrdinalIgnoreCase) &&
            (existingCommand is null || string.Equals(existingCommand, OpenCommand(path), StringComparison.OrdinalIgnoreCase)))
            return MarkdownRegistration.ThisInstallation;
        // Never take over an existing entry with missing or ambiguous ownership.
        return MarkdownRegistration.AnotherInstallation;
    }

    // RegistryKey overloads support a disposable test hive without accessing the real profile or shell.
    internal static bool RegisterOpenWith(RegistryKey root, string exePath)
    {
        string path = ExactPath(exePath);
        if (GetStatus(root, path) == MarkdownRegistration.AnotherInstallation) return false;

        using var prog = root.CreateSubKey(ProgIdPath);
        prog.SetValue(OwnerValue, path, RegistryValueKind.String);
        prog.SetValue(null, "Markdown document", RegistryValueKind.String);
        using var command = root.CreateSubKey(CommandPath);
        command.SetValue(null, OpenCommand(path), RegistryValueKind.String);
        using var icon = prog.CreateSubKey("DefaultIcon");
        icon.SetValue(null, $"\"{path}\",0", RegistryValueKind.String);

        using var capabilities = root.CreateSubKey(CapabilitiesPath);
        capabilities.SetValue("ApplicationName", "MarkRead", RegistryValueKind.String);
        capabilities.SetValue("ApplicationDescription", "Markdown reader", RegistryValueKind.String);
        capabilities.SetValue("ApplicationIcon", $"\"{path}\",0", RegistryValueKind.String);
        using var associations = capabilities.CreateSubKey("FileAssociations");
        associations.SetValue(".md", ProgId, RegistryValueKind.String);
        using var apps = root.CreateSubKey(RegisteredApplicationsPath);
        apps.SetValue(ApplicationName, CapabilitiesPath, RegistryValueKind.String);
        using var openWith = root.CreateSubKey(OpenWithPath);
        openWith.SetValue(ProgId, Array.Empty<byte>(), RegistryValueKind.None);
        return true;
    }

    internal static bool UnregisterOpenWith(RegistryKey root, string exePath)
    {
        string path = ExactPath(exePath);
        if (GetStatus(root, path) != MarkdownRegistration.ThisInstallation) return false;
        using var openWith = root.OpenSubKey(OpenWithPath, writable: true);
        openWith?.DeleteValue(ProgId, throwOnMissingValue: false);
        using var apps = root.OpenSubKey(RegisteredApplicationsPath, writable: true);
        if (string.Equals(apps?.GetValue(ApplicationName) as string, CapabilitiesPath, StringComparison.OrdinalIgnoreCase))
            apps!.DeleteValue(ApplicationName, throwOnMissingValue: false);
        root.DeleteSubKeyTree(CapabilitiesPath, throwOnMissingSubKey: false);
        root.DeleteSubKeyTree(ProgIdPath, throwOnMissingSubKey: false);
        return true;
    }

    private static bool WithLock(Func<bool> change)
    {
        // Same user, including different desktop sessions; unrelated users have separate gates.
        using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
        using var gate = new Mutex(false, @"Global\MarkRead.Markdown." + identity.User!.Value);
        bool acquired = false;
        try
        {
            try { acquired = gate.WaitOne(TimeSpan.FromSeconds(5)); }
            catch (AbandonedMutexException) { acquired = true; }
            if (!acquired) throw new TimeoutException("Markdown registration is busy.");
            return change();
        }
        finally { if (acquired) gate.ReleaseMutex(); }
    }

    private static void NotifyShell() => SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);

    [DllImport("shell32.dll")]
    private static extern void SHChangeNotify(int eventId, uint flags, IntPtr first, IntPtr second);
}
