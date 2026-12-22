using System.Collections.Concurrent;
using System.Runtime.InteropServices;

namespace LightCrosshair
{
    // Real saturation on any GPU through the Windows full-screen color effect. Windows ties the effect
    // to the thread that initialized it and drops it when the process ends, even if killed, so nothing
    // needs journaling: we only ever start from "no effect" and never touch somebody else's.
    internal sealed class DesktopSaturation(DesktopSaturation.IApi? api = null)
    {
        internal interface IApi
        {
            string? Start();
            float[]? Get();
            bool Set(float[] effect);
            void Stop();
        }

        internal const int Neutral = 50;
        private readonly IApi _api = api ?? new MagnificationApi();
        private BlockingCollection<Action>? _work;
        private bool _started;
        private float[]? _applied;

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

        // Returns null on success. Neutral removes our effect and never starts the API. Callers are serialized by ColorSession.
        internal string? Apply(int vibrance)
        {
            if (vibrance != Neutral)
            {
                if (_work is null)
                {
                    var work = _work = new();
                    new Thread(() => { foreach (var action in work.GetConsumingEnumerable()) action(); }) { IsBackground = true, Name = "Desktop saturation" }.Start();
                }
                return Run(() => Write(Matrix(vibrance)));
            }
            if (_work is null) return null;
            string? error = Run(Release);
            if (error is null) { _work.CompleteAdding(); _work = null; }
            return error;
        }

        private string? Run(Func<string?> action)
        {
            var result = new TaskCompletionSource<string?>();
            _work!.Add(() => { try { result.SetResult(action()); } catch (Exception ex) { result.SetResult(ex.Message); } });
            return result.Task.GetAwaiter().GetResult();
        }

        private string? Write(float[] effect)
        {
            if (!_started)
            {
                if (_api.Start() is { } startError) return startError;
                _started = true;
            }
            if (_api.Get() is not { } current) return "The current screen color effect could not be read.";
            if (!Same(current, Matrix(Neutral)) && !Same(current, _applied)) return "Another app or Windows accessibility feature is already changing screen colors.";
            if (!_api.Set(effect)) return $"Windows refused the screen color effect ({Marshal.GetLastPInvokeError()}).";
            _applied = effect;
            return Same(_api.Get(), effect) ? null : "The screen color effect could not be verified.";
        }

        private string? Release()
        {
            if (_applied is not null && Same(_api.Get(), _applied) && !_api.Set(Matrix(Neutral))) return "The screen color effect could not be removed.";
            _applied = null;
            if (_started) _api.Stop();
            _started = false;
            return null;
        }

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
                if (DisplayColorEnvironment.IsHdrActive(out string details)) return $"HDR is active; saturation is not applied. {details}";
                return MagInitialize() ? null : $"The Windows Magnification API is unavailable ({Marshal.GetLastPInvokeError()}).";
            }
            public float[]? Get() { var effect = new float[25]; return MagGetFullscreenColorEffect(effect) ? effect : null; }
            public bool Set(float[] effect) => MagSetFullscreenColorEffect(effect);
            public void Stop() => MagUninitialize();

            [DllImport("magnification.dll", SetLastError = true), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
            private static extern bool MagInitialize();
            [DllImport("magnification.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
            private static extern bool MagUninitialize();
            [DllImport("magnification.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
            private static extern bool MagGetFullscreenColorEffect([Out] float[] effect);
            [DllImport("magnification.dll", SetLastError = true), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
            private static extern bool MagSetFullscreenColorEffect([In] float[] effect);
        }
    }
}
