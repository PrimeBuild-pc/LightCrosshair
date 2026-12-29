using System.Text.Json;
using LightCrosshair.Contracts;
using LightCrosshair.Core;

namespace LightCrosshair;

internal sealed partial class Form1
{
    private readonly InputCapture _capture = new();
    private System.Windows.Forms.Timer? _captureTimer;
    private void SetInputCapture(bool active)
    {
        _capture.Set(active);
        _captureTimer?.Stop();
        if (active)
        {
            _ = FinishAdjustAsync(); // the recorder needs every key
            if (_captureTimer is null)
            {
                _captureTimer = new() { Interval = InputCapture.TimeoutMilliseconds };
                _captureTimer.Tick += (_, _) => SetInputCapture(false);
            }
            _captureTimer.Start();
        }
        else { _captureTimer?.Dispose(); _captureTimer = null; }
        _bindingsKey = null; ConfigureInput(); RefreshOverlay(); QueueRuntimeEvent();
    }
    private VisibilityInputHook? _input;
    private List<BoundAction> _bindings = [];
    private readonly Dictionary<int, VisibilityBindingState> _bindingStates = new();
    private string? _bindingsKey;
    private bool? _manualVisibility;
    private readonly CrosshairSwitching _switching = new();
    private System.Windows.Forms.Timer? _recordingTimer;
    private bool _recording;
    private void ConfigureInput()
    {
        if (_context is null) return;
        if (_capture.Active)
        {
            HotkeyManager.Instance.UnregisterAll();
            _input?.Configure([], false);
            _bindings.Clear(); _bindingStates.Clear(); _holdOverride = null; _switching.Clear();
            return;
        }
        var bindings = InputBindings.Resolve(Document.Settings, _context);
        string key = Document.Settings.Language + JsonSerializer.Serialize(bindings.Select(b => new { b.Action, b.Input, b.CrosshairId, b.Alternate }), ContractJson.Options);
        if (_bindingsKey == key) return;
        _bindingsKey = key; _holdOverride = null; _bindingStates.Clear(); _switching.Clear();
        _input ??= new(Handle);
        var manager = HotkeyManager.Instance;
        manager.SetWindowHandle(Handle); manager.UnregisterAll();
        Runtime.HotkeyErrors.Clear();
        var conflicts = InputBindings.Conflicts(bindings);
        _bindings = [];
        foreach (var action in bindings)
        {
            if (conflicts.Contains(action.HotkeyId))
            { Runtime.HotkeyErrors.Add(new() { Action = action.Action, Binding = action.Input, Message = TextFor("HotkeyConflict") }); continue; }
            if (action.Consumed && !manager.RegisterHotkeyWithId(action.HotkeyId, action.Binding.Modifiers, action.Binding.Key))
            { Runtime.HotkeyErrors.Add(new() { Action = action.Action, Binding = action.Input, Message = TextFor("HotkeyRegistrationFailed") }); continue; }
            _bindings.Add(action);
            var state = new VisibilityBindingState();
            if (action.Binding.Mode != BindingMode.Toggle) state.CancelUntilRelease(VisibilityInputHook.IsTriggerHeld(action.Binding));
            _bindingStates[action.HotkeyId] = state;
        }
        if (_adjusting) RegisterAdjustKeys(); // after the user's bindings, which win any clash
        _input.Configure(_bindings.Where(a => !a.Consumed).Select(a => a.Binding).ToArray(), false);
    }
    private void ConfigureRecording()
    {
        if (!Document.Settings.HideDuringScreenRecording)
        { _recordingTimer?.Dispose(); _recordingTimer = null; _recording = false; return; }
        if (_recordingTimer is not null) return;
        _recordingTimer = new() { Interval = 2000 };
        _recordingTimer.Tick += (_, _) => CheckRecording(); _recordingTimer.Start(); CheckRecording();
    }
    private void CheckRecording()
    {
        bool recording = false;
        foreach (string name in new[] { "obs64", "obs32", "bandicam", "XSplit.Core", "NVIDIA Share" })
        {
            var processes = System.Diagnostics.Process.GetProcessesByName(name);
            recording |= processes.Length > 0; foreach (var process in processes) process.Dispose();
        }
        if (_recording == recording) return;
        _recording = recording; RefreshOverlay(); QueueRuntimeEvent();
    }
    protected override void WndProc(ref Message m)
    {
        if (Program.PerfProbesEnabled)
        {
            if (m.Msg == 0x8066) { m.Result = (IntPtr)(_pipe?.IsConnected == true ? 1 : 0); return; }
            if (m.Msg == 0x8067) { m.Result = (IntPtr)((_fps.Enabled ? 1 : 0) + (_recordingTimer?.Enabled == true ? 1 : 0)); return; }
            if (m.Msg == 0x8070) { m.Result = (IntPtr)(_input?.ActiveHookMask ?? 0); return; }
        }
        if (_capture.Active && m.Msg is 0x312 or VisibilityInputHook.InputMessage or VisibilityInputHook.ResetMessage) return;
        if (m.Msg == 0x312)
        {
            int id = (int)m.WParam;
            if (!HandleAdjustKey(id) && _bindings.Any(a => a.HotkeyId == id)) _ = RunInputActionAsync(id);
            return;
        }
        if (m.Msg == VisibilityInputHook.InputMessage && _input is not null && (int)m.LParam == _input.Generation)
        {
            int data = (int)m.WParam;
            var input = (BindingInput)(data & 255); int key = (data >> 8) & 255, modifiers = (data >> 16) & 15;
            bool down = (data & (1 << 20)) != 0;
            foreach (var action in _bindings)
            {
                if (action.Consumed) continue;
                var state = _bindingStates[action.HotkeyId];
                // Game keys and aim are pressed while sprinting or crouching, so extra modifiers don't stop them.
                bool anyModifiers = action.Watched || action.HotkeyId is InputBindings.AimId or InputBindings.ZoomId or InputBindings.DarkBoostId;
                bool pressed = state.Process(action.Binding, input, key, modifiers, down, anyModifiers);
                // A held aim key brings a hidden crosshair back; a pressed one does it in RunInputActionAsync.
                if (action.HotkeyId == InputBindings.AimId && action.Binding.Mode != BindingMode.Toggle && state.Override is not null) _switching.Restore();
                if (action.Watched && action.CrosshairId is { } id && action.Alternate == AlternateMode.Hold) _switching.Hold(action.HotkeyId, id, state.Override is not null);
                if (pressed) _ = RunInputActionAsync(action.HotkeyId);
            }
            _holdOverride = HoldOverride();
            RefreshOverlay(); QueueRuntimeEvent(); return;
        }
        if (m.Msg == VisibilityInputHook.ResetMessage)
        {
            foreach (var state in _bindingStates.Values) state.Reset(); _holdOverride = null; _switching.ReleaseHolds();
            if (_input?.Error is { } error)
                foreach (var action in _bindings.Where(a => !a.Consumed))
                    if (!Runtime.HotkeyErrors.Any(e => e.Action == action.Action && e.Message == TextFor("HookRegistrationFailed")))
                        Runtime.HotkeyErrors.Add(new() { Action = action.Action, Binding = action.Input, Message = TextFor("HookRegistrationFailed") });
            RefreshOverlay(); QueueRuntimeEvent(); return;
        }
        base.WndProc(ref m);
    }
    private bool EffectActive(int id) => _bindingStates.GetValueOrDefault(id)?.Override is not null;
    private bool? HoldOverride() => _bindingStates.GetValueOrDefault(9004)?.Override ?? _bindingStates.GetValueOrDefault(9000)?.Override;
    private void ReleaseHolds()
    {
        foreach (var state in _bindingStates.Values) state.CancelUntilRelease();
        _holdOverride = null; _switching.ReleaseHolds();
    }
    private async Task RunInputActionAsync(int id)
    {
        if (_closing || _capture.Active) return;
        try
        {
            switch (id)
            {
                case 9000: await ToggleVisibilityAsync(); break;
                case 9001: case 9002:
                    await CycleCrosshairAsync(id == 9001);
                    break;
                case 9004: // aim binding in toggle mode
                    // Aiming again after a hide key only brings the crosshair back.
                    if (!_switching.Restore() && _bindingStates.TryGetValue(9004, out var aim)) aim.Flip();
                    _holdOverride = HoldOverride(); RefreshOverlay(); QueueRuntimeEvent();
                    break;
                case 9006: case 9007: // zoom and Dark Boost in toggle mode; holds change state without coming here
                    if (_bindingStates.TryGetValue(id, out var effect)) effect.Flip();
                    RefreshOverlay();
                    break;
                case 9005:
                    await MutateAsync(next => { next.Settings.FpsOverlay.Enabled = !next.Settings.FpsOverlay.Enabled; return Task.FromResult<object?>(null); });
                    break;
                case >= InputBindings.CrosshairKeyFirstId:
                    await RunListActionAsync(id);
                    break;
                case AdjustHotkeyId:
                    ToggleAdjust();
                    break;
                case 9003:
                    if (_pipe?.IsConnected == true && !UiLaunch.IsParked(_pipe.ClientProcessId)) _pipe.Publish(IpcEvents.CloseRequested, null); else OpenSettings();
                    break;
            }
        }
        catch (Exception ex) { Program.LogError(ex, "Input action"); }
    }
    private async Task CycleCrosshairAsync(bool forward)
    {
        _switching.Clear();
        await MutateAsync(next => Task.FromResult<object?>(CrosshairCycling.Apply(next, Runtime.ActiveCrosshairId, Runtime.ActiveGameProfileId, forward)));
    }
    private async Task RunListActionAsync(int id)
    {
        if (_bindings.FirstOrDefault(a => a.HotkeyId == id) is not { } action) return;
        if (action.CrosshairId is not { } crosshair) _switching.Hide();
        else if (action.Watched) _switching.Press(action.Alternate, crosshair);
        else { await SelectCrosshairAsync(crosshair); return; }
        RefreshOverlay(); QueueRuntimeEvent();
    }
    /// <summary>A crosshair picked by name (its shortcut or the tray) also ends what watched keys had swapped in.</summary>
    private async Task SelectCrosshairAsync(string id)
    {
        _switching.Clear();
        await MutateAsync(next => Task.FromResult<object?>(CrosshairCycling.Select(next, Runtime.ActiveGameProfileId, id)));
        RefreshOverlay();
    }
}
