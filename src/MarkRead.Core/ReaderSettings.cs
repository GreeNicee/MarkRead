using System.Text.Json;
using System.Text.Json.Serialization;

namespace MarkRead.Core;

public enum ReaderTheme { System, Light, Dark }
public enum NetworkMode { Automatic, Ask, Offline }
public enum ReaderWidth { Comfortable, Wide, Full, Custom }
public enum ReaderAccent { Teal, Blue, Plum, Amber, Rose }

public sealed record ReaderSettings(
    ReaderTheme Theme = ReaderTheme.System, NetworkMode Network = NetworkMode.Automatic,
    int FontSize = ReaderSettings.DefaultFontSize, WindowSnapshot? Window = null,
    ReaderWidth WidthMode = ReaderWidth.Comfortable, int CustomWidthPercent = ReaderSettings.DefaultWidthPercent,
    int LineHeightPercent = ReaderSettings.DefaultLineHeightPercent, bool WrapCode = false,
    ReaderAccent Accent = ReaderAccent.Teal, bool CodeLineNumbers = false)
{
    public const int DefaultFontSize = 18;
    public const int DefaultWidthPercent = 85;
    public const int DefaultLineHeightPercent = 155;

    public ReaderSettings Normalize() => this with
    {
        FontSize = Math.Clamp(FontSize, 14, 32),
        CustomWidthPercent = Math.Clamp(CustomWidthPercent, 30, 100),
        LineHeightPercent = Math.Clamp(LineHeightPercent, 120, 200)
    };

    public bool CanFetch(bool allowedForDocument) =>
        Network == NetworkMode.Automatic || (Network == NetworkMode.Ask && allowedForDocument);
}

public sealed class SettingsStore(string file)
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters =
        {
            new JsonStringEnumConverter<ReaderTheme>(allowIntegerValues: false),
            new JsonStringEnumConverter<NetworkMode>(allowIntegerValues: false),
            new JsonStringEnumConverter<ReaderWidth>(allowIntegerValues: false),
            new JsonStringEnumConverter<ReaderAccent>(allowIntegerValues: false)
        }
    };

    public static SettingsStore Local(string? executablePath = null)
    {
        var folder = Environment.GetEnvironmentVariable("MARKREAD_CONFIG_HOME");
        if (string.IsNullOrWhiteSpace(folder) || !Path.IsPathFullyQualified(folder))
        {
            var executableFolder = Path.GetDirectoryName(executablePath);
            folder = !string.IsNullOrEmpty(executableFolder) && File.Exists(Path.Combine(executableFolder, "portable.flag"))
                ? Path.Combine(executableFolder, "Data")
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MarkRead");
        }
        return new SettingsStore(Path.Combine(folder, "settings.json"));
    }

    public ReaderSettings Read()
    {
        try
        {
            if (!File.Exists(file)) return new();
            var value = JsonSerializer.Deserialize<ReaderSettings>(File.ReadAllText(file), Options);
            return value is null
                ? new(Network: NetworkMode.Offline)
                : value.Normalize();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            // A corrupted preference must not silently turn networking back on.
            return new(Network: NetworkMode.Offline);
        }
    }

    public bool Save(ReaderSettings settings)
    {
        var temp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
            File.WriteAllText(temp, JsonSerializer.Serialize(settings, Options));
            File.Move(temp, file, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            try { File.Delete(temp); } catch (Exception) { /* Inaccessible settings directory. */ }
            return false;
        }
    }
}
