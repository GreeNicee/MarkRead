namespace MarkRead.Core;

// Working area and window origin use physical pixels. Client size and offsets use logical units.
public record Display(string? Name, int X, int Y, int Width, int Height, double Scale, bool Primary);
public record WindowSnapshot(string? DisplayName, int WorkX, int WorkY,
    double Left, double Top, double Width, double Height, bool Maximized);
public record Placement(int X, int Y, double Width, double Height, bool Maximized)
{
    public static WindowSnapshot Capture(Display screen, int x, int y, double width, double height, bool maximized) =>
        new(screen.Name, screen.X, screen.Y, (x - screen.X) / screen.Scale,
            (y - screen.Y) / screen.Scale, width, height, maximized);

    public static Placement Restore(WindowSnapshot? saved, IReadOnlyList<Display> displays)
    {
        var primary = displays.FirstOrDefault(d => d.Primary) ?? displays.First();
        var matches = saved is null ? [] : displays.Where(d => d.Name == saved.DisplayName).ToArray();
        var target = matches.FirstOrDefault(d => d.X == saved!.WorkX && d.Y == saved.WorkY);
        if (target is null && matches.Length == 1 && !string.IsNullOrEmpty(saved?.DisplayName))
            target = matches[0];

        var screen = target ?? primary;
        var scale = screen.Scale > 0 ? screen.Scale : 1;
        // Leave room for the native window frame, especially when restoring on a smaller screen.
        double maxWidth = Math.Max(1, screen.Width / scale - 18);
        double maxHeight = Math.Max(1, screen.Height / scale - 48);
        var width = Math.Clamp(saved?.Width ?? 960, Math.Min(440, maxWidth), maxWidth);
        var height = Math.Clamp(saved?.Height ?? 800, Math.Min(320, maxHeight), maxHeight);
        double left = target is null ? (maxWidth - width) / 2 : saved!.Left;
        double top = target is null ? (maxHeight - height) / 2 : saved!.Top;
        int x = screen.X + (int)Math.Round(Math.Clamp(left, 0, maxWidth - width) * scale);
        int y = screen.Y + (int)Math.Round(Math.Clamp(top, 0, maxHeight - height) * scale);
        return new(x, y, width, height, saved?.Maximized ?? false);
    }
}
