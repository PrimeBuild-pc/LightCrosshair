using System.Diagnostics;
using System.Runtime.InteropServices;

namespace LightCrosshair.Core;

// Keeps a window at the mouse cursor. An out-of-context WinEvent hook, not a low-level mouse hook: it is
// delivered after the cursor has moved and can never delay input. Installed only while following.
internal sealed class CursorFollower : IDisposable
{
    private const uint LocationChange = 0x800B;
    private const int CursorObject = -9; // OBJID_CURSOR
    private readonly IntPtr _window;
    private readonly WinEventProc _callback;
    private readonly System.Windows.Forms.Timer _trailing = new();
    private IntPtr _hook;
    private long _interval, _lastMove;
    private Size _offset;
    private Point? _position;

    public CursorFollower(IntPtr window)
    {
        _window = window;
        _callback = OnEvent;
        _trailing.Tick += (_, _) => Move();
    }

    internal bool Active => _hook != IntPtr.Zero;

    /// <summary>Window position = cursor + offset. Moves immediately, then on every cursor move.</summary>
    public void Start(Size offset, int refreshRate)
    {
        _offset = offset;
        _interval = Stopwatch.Frequency / Math.Clamp(refreshRate, 30, 1000);
        _trailing.Interval = Math.Max(1, 1000 / Math.Clamp(refreshRate, 30, 1000));
        if (_hook == IntPtr.Zero)
        {
            _position = null;
            _hook = SetWinEventHook(LocationChange, LocationChange, IntPtr.Zero, _callback, 0, 0, 0);
            if (_hook == IntPtr.Zero) Program.WriteLog("Cursor follow hook failed.");
        }
        _position = null; // The window may have been repainted elsewhere.
        Move();
    }

    public void Stop()
    {
        _trailing.Stop();
        if (_hook != IntPtr.Zero) UnhookWinEvent(_hook);
        _hook = IntPtr.Zero;
    }

    private void OnEvent(IntPtr hook, uint eventId, IntPtr window, int objectId, int childId, uint thread, uint time)
    {
        if (objectId != CursorObject || _hook == IntPtr.Zero) return;
        // At most one move per screen refresh; the timer catches the last position of a burst.
        if (Stopwatch.GetTimestamp() - _lastMove >= _interval) Move();
        else _trailing.Start();
    }

    private void Move()
    {
        _trailing.Stop();
        if (!GetCursorPos(out var cursor)) return;
        var target = cursor + _offset;
        if (target == _position) return;
        _position = target;
        _lastMove = Stopwatch.GetTimestamp();
        SetWindowPos(_window, IntPtr.Zero, target.X, target.Y, 0, 0, 0x1 | 0x4 | 0x10); // NOSIZE | NOZORDER | NOACTIVATE
    }

    /// <summary>Refresh rate of a display device, 60 when unknown.</summary>
    internal static int RefreshRate(string deviceName)
    {
        IntPtr dc = CreateDC(null, deviceName, null, IntPtr.Zero);
        if (dc == IntPtr.Zero) return 60;
        try { int rate = GetDeviceCaps(dc, 116); return rate > 1 ? rate : 60; } // VREFRESH
        finally { DeleteDC(dc); }
    }

    public void Dispose() { Stop(); _trailing.Dispose(); }

    private delegate void WinEventProc(IntPtr hook, uint eventId, IntPtr window, int objectId, int childId, uint thread, uint time);
    [DllImport("user32.dll")] private static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr module, WinEventProc callback, uint process, uint thread, uint flags);
    [DllImport("user32.dll")] private static extern bool UnhookWinEvent(IntPtr hook);
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out Point point);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr CreateDC(string? driver, string device, string? output, IntPtr mode);
    [DllImport("gdi32.dll")] private static extern int GetDeviceCaps(IntPtr dc, int index);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
}
