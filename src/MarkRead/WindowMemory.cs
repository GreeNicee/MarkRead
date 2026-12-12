using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;
using MarkRead.Core;

namespace MarkRead;

internal sealed class WindowMemory
{
    readonly Window _window;
    WindowSnapshot? _normal;
    bool _maximized;
    bool _applying;
    bool _ready;

    public WindowMemory(Window window, WindowSnapshot? saved)
    {
        _window = window;
        _normal = saved;
        _maximized = saved?.Maximized ?? false;
        _window.WindowStartupLocation = WindowStartupLocation.Manual;
        Apply(saved);
        _window.Opened += (_, _) =>
        {
            // A native window can be created on the primary display first and change DPI on Show.
            Apply(saved);
            _ready = true;
            if (_maximized) _window.WindowState = WindowState.Maximized;
            _window.Screens.Changed += OnScreensChanged;
        };
        _window.PositionChanged += (_, _) => Remember();
        _window.Resized += (_, _) => Remember();
        _window.Closed += (_, _) => _window.Screens.Changed -= OnScreensChanged;
    }

    static Display Describe(Screen s) => new(s.DisplayName, s.WorkingArea.X, s.WorkingArea.Y,
        s.WorkingArea.Width, s.WorkingArea.Height, s.Scaling, s.IsPrimary);

    void Apply(WindowSnapshot? saved)
    {
        var displays = _window.Screens.All.Select(Describe).ToArray();
        if (displays.Length == 0) return;
        var placement = Placement.Restore(saved, displays);
        _applying = true;
        try
        {
            _window.Position = new PixelPoint(placement.X, placement.Y);
            _window.Width = placement.Width;
            _window.Height = placement.Height;
        }
        finally { _applying = false; }
    }

    void OnScreensChanged(object? sender, EventArgs args)
    {
        if (_window.WindowState == WindowState.Normal) Apply(_normal);
    }

    void Remember()
    {
        if (!_ready || _applying || _window.WindowState == WindowState.Minimized) return;
        var screen = _window.Screens.ScreenFromWindow(_window);
        if (screen is null) return;
        var d = Describe(screen);
        _maximized = _window.WindowState == WindowState.Maximized;
        if (_maximized && _normal is not null)
        {
            _normal = _normal with { DisplayName = d.Name, WorkX = d.X, WorkY = d.Y, Maximized = true };
            return;
        }
        var p = _window.Position;
        var size = _window.ClientSize;
        if (size.Width < 1 || size.Height < 1) return;
        _normal = Placement.Capture(d, p.X, p.Y, size.Width, size.Height, _maximized);
    }

    public WindowSnapshot? Capture()
    {
        Remember();
        return _normal;
    }
}
