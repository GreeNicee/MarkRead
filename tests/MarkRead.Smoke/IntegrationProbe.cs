using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using MarkRead;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

internal static class IntegrationProbe
{
    [SupportedOSPlatform("windows")]
    public static void Check(string temporaryRoot, Action<bool, string> require)
    {
        const int access = 0xF003F; // KEY_ALL_ACCESS, scoped to this disposable app hive only.
        const int processAppKey = 1;
        string hive = Path.Combine(temporaryRoot, "markdown-test.hive");
        int error = RegLoadAppKey(hive, out var handle, access, processAppKey, 0);
        if (error != 0) throw new Win32Exception(error, "Could not open disposable application hive.");
        using var native = handle;
        using var root = RegistryKey.FromHandle(native);
        using var md = root.CreateSubKey(@"Software\Classes\.md");
        using var openWith = md.CreateSubKey("OpenWithProgids");
        md.SetValue("", "Other.Viewer");
        openWith.SetValue("Other.Viewer", Array.Empty<byte>(), RegistryValueKind.None);
        string app = Path.Combine(temporaryRoot, "Папка с пробелами", "MarkRead.exe");
        string other = Path.Combine(temporaryRoot, "Other", "MarkRead.exe");
        var progId = WindowsMarkdownIntegration.ProgId;

        require(WindowsMarkdownIntegration.GetStatus(root, app) == MarkdownRegistration.Unregistered,
            "fresh isolated registry has no registration");
        require(WindowsMarkdownIntegration.RegisterOpenWith(root, app), "registers in isolated registry");
        using (var command = root.OpenSubKey($@"Software\Classes\{progId}\shell\open\command"))
            require((string?)command?.GetValue("") == $"\"{app}\" \"%1\"", "Windows command quotes Unicode and spaces");
        require(WindowsMarkdownIntegration.GetStatus(root, app) == MarkdownRegistration.ThisInstallation,
            "registration belongs to exact executable");
        require(openWith.GetValueKind(progId) == RegistryValueKind.None,
            ".md Open With lists MarkRead as a candidate, not as the default");
        using (var chosen = root.OpenSubKey(@"Software\RegisteredApplications"))
            require((string?)chosen?.GetValue(WindowsMarkdownIntegration.ApplicationName) ==
                WindowsMarkdownIntegration.CapabilitiesPath, "registrations link to per-user Default Apps capabilities");
        require(md.GetValue("") as string == "Other.Viewer", "existing default not touched");
        require(!WindowsMarkdownIntegration.RegisterOpenWith(root, other) &&
            !WindowsMarkdownIntegration.UnregisterOpenWith(root, other), "different executable cannot take over or delete registration");
        require(WindowsMarkdownIntegration.UnregisterOpenWith(root, app), "unregisters this installation");
        require(WindowsMarkdownIntegration.GetStatus(root, app) == MarkdownRegistration.Unregistered &&
            md.GetValue("") as string == "Other.Viewer" &&
            openWith.GetValueKind("Other.Viewer") == RegistryValueKind.None &&
            !openWith.GetValueNames().Contains(progId), "cleanup leaves the other .md application and default alone");
        using var apps = root.OpenSubKey(@"Software\RegisteredApplications");
        require(apps?.GetValue(WindowsMarkdownIntegration.ApplicationName) is null, "owned default apps entry removed");
    }

    [DllImport("advapi32.dll", EntryPoint = "RegLoadAppKeyW", CharSet = CharSet.Unicode)]
    static extern int RegLoadAppKey(string file, out SafeRegistryHandle key, int access, int options, int reserved);
}
