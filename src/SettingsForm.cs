using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RewriteTool;

class SettingsForm : Form
{
    readonly Config _cfg;
    readonly Action _onSaved;

    TextBox _server, _hotkey;
    ComboBox _model;
    NumericUpDown _temp;
    Label _info;

    public SettingsForm(Config cfg, Action onSaved)
    {
        _cfg = cfg;
        _onSaved = onSaved;

        Text = "Rewrite - Settings";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 9f);
        ClientSize = new Size(440, 300);

        const int M = 14, W = 412;

        Controls.Add(L("LM Studio server URL  (e.g. http://192.168.1.50:1234)", M, 12));
        _server = new TextBox { Left = M, Top = 32, Width = W, Text = _cfg.ServerUrl };
        Controls.Add(_server);

        Controls.Add(L("Model  (leave blank to auto-use the loaded model)", M, 66));
        _model = new ComboBox { Left = M, Top = 86, Width = W - 92, DropDownStyle = ComboBoxStyle.DropDown, Text = _cfg.Model };
        Controls.Add(_model);
        var detect = new Button { Left = M + W - 86, Top = 85, Width = 86, Height = 24, Text = "Detect" };
        detect.Click += async (s, e) => await Detect();
        Controls.Add(detect);

        Controls.Add(L("Creativity (temperature)   0 = precise ... 2 = creative", M, 122));
        _temp = new NumericUpDown
        {
            Left = M,
            Top = 142,
            Width = 80,
            DecimalPlaces = 2,
            Increment = 0.05M,
            Minimum = 0M,
            Maximum = 2M,
            Value = ClampDec((decimal)_cfg.Temperature)
        };
        Controls.Add(_temp);

        Controls.Add(L("Hotkey  (e.g. Ctrl+Alt+R).  Map your MX Master 3 button to the same combo in Logi Options+.", M, 178));
        _hotkey = new TextBox { Left = M, Top = 198, Width = 200, Text = _cfg.Hotkey };
        Controls.Add(_hotkey);

        _info = new Label { Left = M, Top = 232, Width = W, Height = 20, ForeColor = Color.Gray, Text = "" };
        Controls.Add(_info);

        var save = new Button { Left = M, Top = 258, Width = 110, Height = 28, Text = "Save" };
        var test = new Button { Left = M + 118, Top = 258, Width = 100, Height = 28, Text = "Test" };
        var close = new Button { Left = M + 226, Top = 258, Width = 90, Height = 28, Text = "Close" };
        save.Click += (s, e) => DoSave();
        test.Click += async (s, e) => await Test();
        close.Click += (s, e) => Close();
        Controls.Add(save);
        Controls.Add(test);
        Controls.Add(close);
        AcceptButton = save;
    }

    static decimal ClampDec(decimal v) => v < 0 ? 0M : (v > 2M ? 2M : v);
    Label L(string s, int l, int t) => new Label { Text = s, Left = l, Top = t, AutoSize = true };

    async Task Detect()
    {
        _info.Text = "Detecting...";
        try
        {
            var models = await LmClient.GetModels(_server.Text);
            _model.Items.Clear();
            foreach (var m in models) _model.Items.Add(m);
            if (models.Count > 0) { _model.Text = models[0]; _info.Text = $"Found {models.Count} model(s)."; }
            else _info.Text = "Connected, but no model is loaded in LM Studio.";
        }
        catch (Exception ex) { _info.Text = "Cannot connect: " + ex.Message; }
    }

    async Task Test()
    {
        _info.Text = "Testing...";
        try { var m = await LmClient.GetModels(_server.Text); _info.Text = $"Connected. {m.Count} model(s) available."; }
        catch (Exception ex) { _info.Text = "Failed: " + ex.Message; }
    }

    void DoSave()
    {
        _cfg.ServerUrl = _server.Text.Trim();
        _cfg.Model = _model.Text.Trim();
        _cfg.Temperature = (double)_temp.Value;
        _cfg.Hotkey = string.IsNullOrWhiteSpace(_hotkey.Text) ? "Ctrl+Alt+R" : _hotkey.Text.Trim();
        _cfg.Save();
        _onSaved?.Invoke();
        _info.Text = "Saved.";
        Close();
    }
}
