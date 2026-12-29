using System.Diagnostics;
using System.Runtime.InteropServices;

namespace LightCrosshair.Core;

// Follows one process's window with a WinEvent hook scoped to it: no polling, nothing hooked while off.
// Construct/use/dispose on the UI thread: OUTOFCONTEXT callbacks arrive through its message loop.
internal sealed class GameWindowTracker : IDisposable
{
    private const uint LocationChange = 0x800B;
    private readonly WinEventProc _callback;
    private readonly Action _moved;
    private IntPtr _hook, _window;
    private int _pid;
    private Rectangle? _last;

    public GameWindowTracker(Action moved)
    {
        _moved = moved;
        _callback = (_, _, window, objectId, childId, _, _) =>
        {
            if (objectId != 0 || childId != 0 || window == IntPtr.Zero) return;
            if (window != _window)
            {
                // Games may replace their window (display mode changes): adopt the new one once it is in front.
                if (window != ForegroundOwner(_pid)) return;
                _window = window;
            }
            var area = Read();
            if (area == _last) return;
            _last = area;
            _moved();
        };
    }

    /// <summary>Screen rectangle of the tracked window's client area; null when off, minimized or gone.</summary>
    public Rectangle? ClientArea => _last;

    /// <summary>0 stops tracking.</summary>
    public void Watch(int pid)
    {
        if (pid != _pid)
        {
            Unhook();
            _pid = pid; _window = IntPtr.Zero;
            if (pid != 0) _hook = SetWinEventHook(LocationChange, LocationChange, IntPtr.Zero, _callback, (uint)pid, 0, 0);
        }
        if (pid == 0) { _window = IntPtr.Zero; _last = null; return; }
        var front = ForegroundOwner(pid);
        if (front != IntPtr.Zero) _window = front;
        else if (!IsWindow(_window)) _window = MainWindow(pid);
        _last = Read();
    }

    private Rectangle? Read()
    {
        if (_window == IntPtr.Zero || !IsWindow(_window) || IsIconic(_window) || !GetClientRect(_window, out var client)) return null;
        var origin = new Point();
        if (client.Right <= 0 || client.Bottom <= 0 || !ClientToScreen(_window, ref origin)) return null;
        return new Rectangle(origin.X, origin.Y, client.Right, client.Bottom);
    }
    // A dialog owned by the game must not steal the center, hence the root owner.
    private static IntPtr ForegroundOwner(int pid)
    {
        var window = GetForegroundWindow();
        if (window == IntPtr.Zero) return IntPtr.Zero;
        GetWindowThreadProcessId(window, out uint owner);
        return owner == pid ? GetAncestor(window, 3) : IntPtr.Zero;
    }
    private static IntPtr MainWindow(int pid)
    {
        try { using var process = Process.GetProcessById(pid); return process.MainWindowHandle; }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { return IntPtr.Zero; }
    }
    private void Unhook() { if (_hook != IntPtr.Zero) UnhookWinEvent(_hook); _hook = IntPtr.Zero; }
    public void Dispose() { Unhook(); GC.KeepAlive(_callback); }

    private delegate void WinEventProc(IntPtr hook, uint type, IntPtr window, int objectId, int childId, uint thread, uint time);
    [StructLayout(LayoutKind.Sequential)] private struct NativeRect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] private static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr module, WinEventProc callback, uint process, uint thread, uint flags);
    [DllImport("user32.dll")] private static extern bool UnhookWinEvent(IntPtr hook);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr window, uint flags);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
    [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr window);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr window, out NativeRect rect);
    [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr window, ref Point point);
}
