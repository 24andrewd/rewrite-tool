using System;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RewriteTool;

static class Program
{
    static Mutex _mutex;

    [STAThread]
    static void Main()
    {
        _mutex = new Mutex(true, "RewriteTool_SingleInstance_v1", out bool created);
        if (!created) return; // already running

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        try { Application.SetHighDpiMode(HighDpiMode.PerMonitorV2); } catch { }
        Application.Run(new TrayContext());
    }
}

/// <summary>Hidden window that receives WM_HOTKEY for the global shortcut.</summary>
class HotkeyWindow : Form
{
    public event Action HotkeyPressed;

    public HotkeyWindow()
    {
        ShowInTaskbar = false;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        Location = new Point(-2000, -2000);
        Size = new Size(1, 1);
    }

    protected override void SetVisibleCore(bool value) => base.SetVisibleCore(false); // never show

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0312) HotkeyPressed?.Invoke(); // WM_HOTKEY
        base.WndProc(ref m);
    }
}

/// <summary>Tray icon, hotkey registration, and orchestration.</summary>
class TrayContext : ApplicationContext
{
    const int HOTKEY_ID = 0xB001;
    readonly NotifyIcon _tray;
    readonly HotkeyWindow _hk;
    readonly Config _cfg;
    bool _settingsOpen;

    public TrayContext()
    {
        _cfg = Config.Load();

        _hk = new HotkeyWindow();
        _hk.HotkeyPressed += OnHotkey;
        _ = _hk.Handle; // force native handle creation so RegisterHotKey has a target
        RegisterHotkey();

        _tray = new NotifyIcon { Icon = SystemIcons.Application, Visible = true, Text = "Rewrite" };
        var menu = new ContextMenuStrip();
        menu.Items.Add("Settings", null, (s, e) => OpenSettings());
        menu.Items.Add("Test connection", null, async (s, e) => await ReloadModels(false));
        menu.Items.Add("Reload models", null, async (s, e) => await ReloadModels(false));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (s, e) => ExitApp());
        _tray.ContextMenuStrip = menu;
        _tray.DoubleClick += (s, e) => OpenSettings();

        _tray.ShowBalloonTip(3000, "Rewrite is running",
            $"Select text, then press {_cfg.Hotkey}. Right-click the tray icon for settings.", ToolTipIcon.Info);

        _ = ReloadModels(true); // warm up + auto-pick a model
    }

    void RegisterHotkey()
    {
        try { Native.UnregisterHotKey(_hk.Handle, HOTKEY_ID); } catch { }

        if (TryParseHotkey(_cfg.Hotkey, out uint mods, out uint vk))
        {
            bool ok = Native.RegisterHotKey(_hk.Handle, HOTKEY_ID, mods | Native.MOD_NOREPEAT, vk);
            if (!ok)
                _tray?.ShowBalloonTip(4000, "Rewrite",
                    $"Couldn't register hotkey '{_cfg.Hotkey}' (it may be in use). Change it in Settings.", ToolTipIcon.Warning);
        }
        else
        {
            _tray?.ShowBalloonTip(4000, "Rewrite",
                $"Hotkey '{_cfg.Hotkey}' is invalid. Open Settings to fix it.", ToolTipIcon.Warning);
        }
    }

    static bool TryParseHotkey(string s, out uint mods, out uint vk)
    {
        mods = 0; vk = 0;
        if (string.IsNullOrWhiteSpace(s)) return false;
        foreach (var raw in s.Split('+'))
        {
            var t = raw.Trim();
            var tl = t.ToLowerInvariant();
            if (tl == "ctrl" || tl == "control") mods |= Native.MOD_CONTROL;
            else if (tl == "alt") mods |= Native.MOD_ALT;
            else if (tl == "shift") mods |= Native.MOD_SHIFT;
            else if (tl == "win" || tl == "windows") mods |= Native.MOD_WIN;
            else if (t.Length > 0)
            {
                var key = t;
                if (key.Length == 1 && char.IsDigit(key[0])) key = "D" + key; // "1" -> Keys.D1
                if (Enum.TryParse<Keys>(key, true, out var k)) vk = (uint)k;
                else return false;
            }
        }
        return vk != 0;
    }

    async void OnHotkey()
    {
        IntPtr prev = Native.GetForegroundWindow();
        string prevClip = SafeGetText();

        Native.ReleaseModifiers();
        try { Clipboard.Clear(); } catch { }
        Native.SendCtrl(0x43); // Ctrl+C

        string sel = "";
        for (int i = 0; i < 16; i++)
        {
            await Task.Delay(25);
            try { if (Clipboard.ContainsText()) { sel = Clipboard.GetText(); break; } } catch { }
        }

        try { if (!string.IsNullOrEmpty(prevClip)) Clipboard.SetText(prevClip); } catch { }

        var popup = new PopupForm(_cfg, prev, sel);
        popup.Show();
        popup.Activate();
    }

    static string SafeGetText()
    {
        try { return Clipboard.ContainsText() ? Clipboard.GetText() : ""; } catch { return ""; }
    }

    void OpenSettings()
    {
        if (_settingsOpen) return;
        _settingsOpen = true;
        var f = new SettingsForm(_cfg, RegisterHotkey);
        f.FormClosed += (s, e) => _settingsOpen = false;
        f.Show();
        f.Activate();
    }

    async Task ReloadModels(bool silent)
    {
        try
        {
            var models = await LmClient.GetModels(_cfg.ServerUrl);
            if (string.IsNullOrEmpty(_cfg.Model) && models.Count > 0) { _cfg.Model = models[0]; _cfg.Save(); }
            if (!silent)
                _tray.ShowBalloonTip(3000, "Rewrite",
                    $"Connected. {models.Count} model(s). Using: {(string.IsNullOrEmpty(_cfg.Model) ? "-" : _cfg.Model)}", ToolTipIcon.Info);
        }
        catch (Exception ex)
        {
            if (!silent) _tray.ShowBalloonTip(3000, "Rewrite", "Connection failed: " + ex.Message, ToolTipIcon.Error);
        }
    }

    void ExitApp()
    {
        try { Native.UnregisterHotKey(_hk.Handle, HOTKEY_ID); } catch { }
        _tray.Visible = false;
        _tray.Dispose();
        ExitThread();
    }
}
