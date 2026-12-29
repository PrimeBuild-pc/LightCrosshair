using LightCrosshair.GpuDriver;
using LightCrosshair.Core;
using LightCrosshair.Contracts;
using System.Diagnostics;
using System.Text;

namespace LightCrosshair;

internal static class Program
{
    private static readonly object LogGate = new();
    internal static readonly string Version = typeof(Program).Assembly.GetName().Version!.ToString(3);
    internal static readonly AsyncLocal<string?> ScopedDataRoot = new();
    internal static string DataRoot => ScopedDataRoot.Value ?? Environment.GetEnvironmentVariable("LIGHTCROSSHAIR_DATA_ROOT") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LightCrosshair", "v2");
    // Opt-in test isolation for concurrent worktrees. Normal launches keep the exact contract names.
    private static readonly string TestSuffix = TestInstanceSuffix();
    internal static bool PerfProbesEnabled
    {
        get
        {
#if DEBUG
            return true;
#else
            return TestSuffix.Length != 0;
#endif
        }
    }
    internal static string PipeName => ContractInfo.PipeName(Process.GetCurrentProcess().SessionId) + TestSuffix;
    internal static string CommandPipeName => PipeName + ".cmd";
    private static string MutexName => @"Local\LightCrosshair.Core" + TestSuffix;
    internal static string QuitEventName => @"Local\LightCrosshair.Core.Quit" + TestSuffix;
    private static string TestInstanceSuffix()
    {
        string? value = Environment.GetEnvironmentVariable("LIGHTCROSSHAIR_TEST_INSTANCE");
        if (string.IsNullOrEmpty(value)) return "";
        if (value.Length > 32 || value.Any(c => !char.IsAsciiLetterOrDigit(c))) throw new InvalidOperationException("Invalid test instance.");
        return ".test." + value;
    }
    public static bool DebugLoggingEnabled { get; set; } = Environment.GetEnvironmentVariable("LIGHTCROSSHAIR_DEBUG_LOG") == "1";

    [STAThread]
    private static int Main(string[] args)
    {
        if (NvidiaHelperHost.IsHelperInvocation(args)) return NvidiaHelperHost.Run(args);
        // A command goes to the running copy and never starts one.
        if (CommandPipe.TryParse(args, out string? command))
        {
            if (command is null) return CommandPipe.ExitFailed;
            if (!Mutex.TryOpenExisting(MutexName, out var running)) return CommandPipe.ExitNotRunning;
            running.Dispose();
            return CommandPipe.Send(CommandPipeName, command);
        }
        using var mutex = new Mutex(true, MutexName, out bool created);
        bool cleanup = args is ["--cleanup"];
        if (cleanup && !Environment.UserInteractive) return 1;
        if (cleanup) UserCleanup.Language = "auto";
        if (!created)
        {
            if (cleanup)
                UserCleanup.ShowNotice(UserCleanup.T("CleanupExitFirst"));
            return cleanup ? 1 : 0;
        }
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.ThreadException += (_, e) => LogError(e.Exception, "UI thread");
        AppDomain.CurrentDomain.UnhandledException += (_, e) => { if (e.ExceptionObject is Exception ex) LogError(ex, "Unhandled"); };
        try
        {
            if (cleanup) return UserCleanup.Confirm() ? UserCleanup.RunInteractive() : 2;
            using (var form = new Form1())
            {
                Application.Run(form);
                cleanup = form.CleanupRequested;
            }
            return cleanup ? UserCleanup.RunInteractive() : 0;
        }
        catch (Exception ex) { LogError(ex, "Startup"); return 1; }
    }

    public static void LogError(Exception ex, string context, string? root = null) => WriteLog($"{context}: {ex}", root);
    public static void LogDebug(string message, string? context = null) { if (DebugLoggingEnabled) WriteLog(context is null ? message : $"{context}: {message}"); }
    public static void LogLifecycle(string message, string? context = null) => WriteLog(context is null ? message : $"{context}: {message}");
    internal static void WriteLog(string message, string? root = null)
    {
        try
        {
            lock (LogGate)
            {
                string directory = Path.Combine(root ?? DataRoot, "logs");
                Directory.CreateDirectory(directory);
                string path = Path.Combine(directory, "core.log");
                if (File.Exists(path) && new FileInfo(path).Length >= 1024 * 1024)
                {
                    if (File.Exists(path + ".1")) File.Move(path + ".1", path + ".2", true);
                    File.Move(path, path + ".1", true);
                }
                File.AppendAllText(path, $"{DateTimeOffset.UtcNow:O} {message}\n", Encoding.UTF8);
            }
        }
        catch { /* Diagnostics cannot prevent restoration or shutdown. */ }
    }
}
