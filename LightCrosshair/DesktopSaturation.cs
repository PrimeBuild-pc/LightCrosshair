using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using LightCrosshair.Contracts;

namespace LightCrosshair
{
    /// <summary>Full-screen magnification. Offsets are Windows' own: unmagnified pixels from the primary monitor's corner.</summary>
    internal sealed record DesktopZoom(float Level, int X, int Y, bool Smooth)
    {
        // The whole desktop grows around this monitor's center, so the point under a centered crosshair stays under it.
        internal static DesktopZoom Around(Rectangle monitor, double level, bool smooth) => new((float)level,
            (int)Math.Round((monitor.Left + monitor.Width / 2) * (1 - 1 / level)),
            (int)Math.Round((monitor.Top + monitor.Height / 2) * (1 - 1 / level)), smooth);
    }

    // Real saturation, Dark Boost tint and zoom on any GPU through the Windows full-screen effects. Windows ties them
    // to the one thread that initialized the API (a second one would break the first) and drops them when the process ends, even if killed, so nothing
    // needs journaling: we only ever start from "no effect" and never touch somebody else's.
    internal sealed class DesktopSaturation(DesktopSaturation.IApi? api = null)
    {
        internal interface IApi
        {
            string? Start();
            float[]? Get();
            bool Set(float[] effect);
            (float Level, int X, int Y)? GetZoom();
            bool SetZoom(float level, int x, int y);
            void Smooth(bool on);
            void Stop();
        }

        internal const int Neutral = 50;
        private readonly IApi _api = api ?? new MagnificationApi();
        private readonly object _gate = new();
        private BlockingCollection<Action>? _work;
        private bool _started;
        private float[]? _applied;
        private DesktopZoom? _zoom;

        // Row vectors: each row is how much one input channel adds to R, G, B. 0 = grayscale, 50 = identity, 100 = double.
        internal static float[] Matrix(int vibrance)
        {
            float saturation = Math.Clamp(vibrance, 0, 100) / (float)Neutral;
            float[] luma = [0.2126f, 0.7152f, 0.0722f];
            var matrix = new float[25];
            for (int row = 0; row < 3; row++)
                for (int column = 0; column < 3; column++)
                    matrix[row * 5 + column] = luma[row] * (1 - saturation) + (row == column ? saturation : 0);
            matrix[18] = matrix[24] = 1;
            return matrix;
        }

        // One color on the image's own luminance: a dark-adapted single-color picture.
        internal static float[] Matrix(DarkBoostTint tint)
        {
            float[] color = tint switch
            {
                DarkBoostTint.Green => [0.25f, 1, 0.35f],
                DarkBoostTint.Amber => [1, 0.72f, 0.2f],
                DarkBoostTint.Cyan => [0.3f, 0.95f, 1],
                _ => throw new ArgumentOutOfRangeException(nameof(tint)),
            };
            var matrix = Matrix(0);
            for (int row = 0; row < 3; row++)
                for (int column = 0; column < 3; column++) matrix[row * 5 + column] *= color[column];
            return matrix;
        }

        // Returns null on success. Neutral removes our effect and never starts the API. Callers are serialized by ColorSession.
        internal string? Apply(int vibrance, DarkBoostTint tint = DarkBoostTint.Neutral)
        {
            bool neutral = vibrance == Neutral && tint == DarkBoostTint.Neutral;
            return Run(neutral ? Release : () => Write(tint == DarkBoostTint.Neutral ? Matrix(vibrance) : Matrix(tint)), !neutral).GetAwaiter().GetResult();
        }

        // Null restores 1x. Calls run in order; the caller does not wait for a color change in progress.
        internal Task<string?> ZoomAsync(DesktopZoom? zoom) => Run(zoom is null ? ReleaseZoom : () => WriteZoom(zoom), zoom is not null);

        private Task<string?> Run(Func<string?> action, bool start)
        {
            var result = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
            lock (_gate)
            {
                if (_work is null)
                {
                    if (!start) return Task.FromResult<string?>(null);
                    var work = _work = new();
                    new Thread(() => Loop(work)) { IsBackground = true, Name = "Desktop effects" }.Start();
                }
                _work.Add(() => { try { result.SetResult(action()); } catch (Exception ex) { result.SetResult(ex.Message); } });
            }
            return result.Task;
        }

        private void Loop(BlockingCollection<Action> work)
        {
            foreach (var action in work.GetConsumingEnumerable())
            {
                action();
                lock (_gate)
                    if (!_started && work.Count == 0) { _work = null; return; }
            }
        }

        private string? Start()
        {
            if (_started) return null;
            if (_api.Start() is { } error) return error;
            _started = true;
            return null;
        }

        private void StopWhenUnused()
        {
            if (!_started || _applied is not null || _zoom is not null) return;
            _api.Stop();
            _started = false;
        }

        private string? Write(float[] effect)
        {
            if (Start() is { } startError) return startError;
            if (_api.Get() is not { } current) { StopWhenUnused(); return "The current screen color effect could not be read."; }
            if (!Same(current, Matrix(Neutral)) && !Same(current, _applied)) { StopWhenUnused(); return "Another app or Windows accessibility feature is already changing screen colors."; }
            if (!_api.Set(effect)) { int code = Marshal.GetLastPInvokeError(); StopWhenUnused(); return $"Windows refused the screen color effect ({code})."; }
            _applied = effect;
            return Same(_api.Get(), effect) ? null : "The screen color effect could not be verified.";
        }

        private string? Release()
        {
            if (_applied is not null && Same(_api.Get(), _applied) && !_api.Set(Matrix(Neutral))) return "The screen color effect could not be removed.";
            _applied = null;
            StopWhenUnused();
            return null;
        }

        private string? WriteZoom(DesktopZoom zoom)
        {
            if (Start() is { } startError) return startError;
            if (_api.GetZoom() is not { } current) { StopWhenUnused(); return "The current screen magnification could not be read."; }
            if (current.Level != 1 && !IsOurs(current)) { StopWhenUnused(); return "Another app or Windows Magnifier is already magnifying the screen."; }
            if (zoom.Smooth != (_zoom?.Smooth ?? false)) _api.Smooth(zoom.Smooth);
            if (!_api.SetZoom(zoom.Level, zoom.X, zoom.Y))
            {
                int code = Marshal.GetLastPInvokeError();
                if (_zoom is null && zoom.Smooth) _api.Smooth(false);
                ReleaseZoom();
                return $"Windows refused the zoom ({code}).";
            }
            _zoom = zoom;
            return null;
        }

        private string? ReleaseZoom()
        {
            if (_zoom is not null)
            {
                if (_api.GetZoom() is { } current && IsOurs(current) && !_api.SetZoom(1, 0, 0)) return "The zoom could not be removed.";
                if (_zoom.Smooth) _api.Smooth(false);
            }
            _zoom = null;
            StopWhenUnused();
            return null;
        }

        private bool IsOurs((float Level, int X, int Y) current) => _zoom is { } zoom &&
            Math.Abs(current.Level - zoom.Level) < 0.001f && current.X == zoom.X && current.Y == zoom.Y;

        private static bool Same(float[]? a, float[]? b)
        {
            if (a is null || b is null) return false;
            for (int i = 0; i < 25; i++) if (!(Math.Abs(a[i] - b[i]) < 0.001f)) return false;
            return true;
        }

        private sealed class MagnificationApi : IApi
        {
            public string? Start()
            {
                if (DisplayColorEnvironment.IsHdrActive(out string details)) return $"HDR is active; screen effects are not applied. {details}";
                return MagInitialize() ? null : $"The Windows Magnification API is unavailable ({Marshal.GetLastPInvokeError()}).";
            }
            public float[]? Get() { var effect = new float[25]; return MagGetFullscreenColorEffect(effect) ? effect : null; }
            public bool Set(float[] effect) => MagSetFullscreenColorEffect(effect);
            public (float Level, int X, int Y)? GetZoom() => MagGetFullscreenTransform(out float level, out int x, out int y) ? (level, x, y) : null;
            public bool SetZoom(float level, int x, int y) => MagSetFullscreenTransform(level, x, y);
            // Exported by Windows but undocumented, so zoom works the same without it.
            public void Smooth(bool on) { try { MagSetFullscreenUseBitmapSmoothing(on); } catch (EntryPointNotFoundException) { } }
            public void Stop() => MagUninitialize();

            [DllImport("magnification.dll", SetLastError = true), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
            private static extern bool MagInitialize();
            [DllImport("magnification.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
            private static extern bool MagUninitialize();
            [DllImport("magnification.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
            private static extern bool MagGetFullscreenColorEffect([Out] float[] effect);
            [DllImport("magnification.dll", SetLastError = true), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
            private static extern bool MagSetFullscreenColorEffect([In] float[] effect);
            [DllImport("magnification.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
            private static extern bool MagGetFullscreenTransform(out float level, out int x, out int y);
            [DllImport("magnification.dll", SetLastError = true), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
            private static extern bool MagSetFullscreenTransform(float level, int x, int y);
            [DllImport("magnification.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
            private static extern bool MagSetFullscreenUseBitmapSmoothing(bool on);
        }
    }
}
