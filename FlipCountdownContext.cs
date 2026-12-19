using FlipCountdown.Core;
using FlipCountdown.Interop;
using Microsoft.Win32;

namespace FlipCountdown.UI;

public sealed class FlipCountdownContext : ApplicationContext
{
    private readonly AppSettings _settings;
    private readonly WallpaperManager _wallpaper = new();
    private readonly NotifyIcon _tray;
    private readonly ToolStripMenuItem _pauseItem;
    private readonly System.Windows.Forms.Timer _tick = new() { Interval = 1000 };
    private readonly System.Windows.Forms.Timer _startupRestore = new() { Interval = 2500 };
    private readonly EventWaitHandle _showSettingsSignal = new(false, EventResetMode.AutoReset, FlipCountdown.Program.ShowSettingsEventName);
    private SettingsForm? _settingsForm;
    private readonly Control _dispatcher = new();
    private bool _paused;
    private CountdownParts? _frozenParts;
    private DateTime _lastShellCheck = DateTime.MinValue;
    private int _startupRestoreAttempts;

    public FlipCountdownContext(AppSettings settings)
    {
        _settings = settings;
        StartupManager.EnsureEnabled(_settings.StartWithWindows);
        _ = _dispatcher.Handle;
        WebAssets.ExtractEmbeddedFiles();

        var menu = new ContextMenuStrip();
        menu.Items.Add("Settings…", null, (_, _) => ShowSettings());
        _pauseItem = new ToolStripMenuItem("Pause") { CheckOnClick = false };
        _pauseItem.Click += (_, _) => TogglePause();
        menu.Items.Add(_pauseItem);
        var startup = new ToolStripMenuItem("Start with Windows") { CheckOnClick = true, Checked = StartupManager.IsEnabled() };
        startup.CheckedChanged += (_, _) =>
        {
            try { StartupManager.SetEnabled(startup.Checked); _settings.StartWithWindows = startup.Checked; SettingsStore.Save(_settings); }
            catch (Exception ex) { startup.Checked = !startup.Checked; MessageBox.Show($"Could not update Windows startup.\r\n{ex.Message}", "FlipCountdown", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        };
        menu.Items.Add(startup);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Quit", null, (_, _) => ExitThread());

        _tray = new NotifyIcon
        {
            Icon = SystemIcons.Application,
            Text = "FlipCountdown",
            Visible = true,
            ContextMenuStrip = menu
        };
        _tray.DoubleClick += (_, _) => ShowSettings();
        _tick.Tick += (_, _) => Tick();
        _startupRestore.Tick += (_, _) =>
        {
            try
            {
                _wallpaper.Rebuild(_settings);
                Tick();
            }
            catch (Exception ex) { Program.LogFailure(ex); }
            if (++_startupRestoreAttempts >= 6) _startupRestore.Stop();
        };
        ApplicationEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
        // Do not create or show wallpaper forms until Application.Run has started
        // processing Windows messages. Showing WinForms windows in the context
        // constructor can fail with "Error creating window handle".
        _dispatcher.BeginInvoke(new Action(() =>
        {
            _wallpaper.Rebuild(_settings);
            Tick();
            _tick.Start();
            // Explorer can finish creating its desktop WorkerW layer after
            // Run-key startup apps have already launched. Reattach for a few
            // seconds so the live wallpaper survives that startup race.
            _startupRestoreAttempts = 0;
            _startupRestore.Start();
            if (!_settings.HasOpenedSettings || string.IsNullOrWhiteSpace(_settings.WallpaperFile))
                ShowSettings();
        }));
    }

    private void ShowSettings()
    {
        if (_settingsForm is { IsDisposed: false })
        {
            _settingsForm.WindowState = FormWindowState.Normal;
            _settingsForm.Activate();
            return;
        }
        _settingsForm = new SettingsForm(_settings);
        _settingsForm.SettingsChanged += (_, e) =>
        {
            SettingsStore.Save(_settings);
            if (e.RebuildMonitors) _wallpaper.Rebuild(_settings);
            Tick();
        };
        _settingsForm.FormClosed += (_, _) => _settingsForm = null;
        _settingsForm.Show();
        _settingsForm.Activate();
        if (!_settings.HasOpenedSettings)
        {
            _settings.HasOpenedSettings = true;
            SettingsStore.Save(_settings);
        }
    }

    private void TogglePause()
    {
        if (!_paused)
        {
            _frozenParts = CountdownCalculator.Calculate(_settings.SelectedTimer.TargetLocal);
            _paused = true;
        }
        else
        {
            _paused = false;
            _frozenParts = null;
        }
        _pauseItem.Text = _paused ? "Resume" : "Pause";
        Tick();
    }

    private void Tick()
    {
        if (_showSettingsSignal.WaitOne(0)) ShowSettings();
        if (_settings.Timers.Count == 0) return;
        var timer = _settings.SelectedTimer;
        var parts = _paused && _frozenParts is not null ? _frozenParts : CountdownCalculator.Calculate(timer.TargetLocal);
        var wallpaperPath = Path.Combine(SettingsStore.WallpaperDirectory, Path.GetFileName(_settings.WallpaperFile));
        var exists = !string.IsNullOrWhiteSpace(_settings.WallpaperFile) && File.Exists(wallpaperPath);
        var ext = exists ? Path.GetExtension(wallpaperPath).ToLowerInvariant() : "";
        var type = ext == ".mp4" ? "video" : exists ? "image" : "";
        var frame = new WallpaperFrame(
            timer.Title,
            timer.CompletionMessage,
            parts,
            exists ? WebAssets.WallpaperUrl(_settings.WallpaperFile) : "",
            type,
            _settings.WallpaperFit,
            _settings.WallpaperX,
            _settings.WallpaperY,
            _settings.WallpaperZoom,
            _settings.Overlay,
            _settings.Blur,
            _settings.Brightness,
            _settings.Position,
            _settings.Scale,
            _settings.Theme,
            _settings.CardColor,
            _settings.DigitColor,
            _settings.GlowColor,
            _settings.FlipEnabled,
            timer.PlaySound,
            timer.Confetti,
            _paused,
            timer.Id.ToString("N"));
        _wallpaper.Apply(frame, _settings);
        _settingsForm?.UpdatePreview(frame);
        if (DateTime.Now - _lastShellCheck > TimeSpan.FromSeconds(5))
        {
            _lastShellCheck = DateTime.Now;
            _wallpaper.ReattachAll();
        }
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        if (!Application.MessageLoop) return;
            try { _dispatcher.BeginInvoke(new Action(() => { _wallpaper.Rebuild(_settings); _settingsForm?.ReloadMonitorChoices(); Tick(); })); }
        catch (InvalidOperationException) { }
    }

    protected override void ExitThreadCore()
    {
        _tick.Stop();
        _startupRestore.Stop();
        _tick.Dispose();
        _startupRestore.Dispose();
        ApplicationEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        _settingsForm?.Close();
        _wallpaper.Dispose();
        _showSettingsSignal.Dispose();
        _dispatcher.Dispose();
        _tray.Visible = false;
        _tray.Dispose();
        base.ExitThreadCore();
    }
}

internal static class ApplicationEvents
{
    public static event EventHandler? DisplaySettingsChanged;
    static ApplicationEvents() => SystemEvents.DisplaySettingsChanged += (s, e) => DisplaySettingsChanged?.Invoke(s, e);
}
