using System;
using System.Drawing;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RewriteTool;

/// <summary>The Copilot-style popup that appears at the cursor.</summary>
class PopupForm : Form
{
    readonly Config _cfg;
    readonly IntPtr _prev;
    CancellationTokenSource _cts = new();

    TextBox _src, _ctx, _custom, _out;
    Label _status;
    Button _bImprove, _bCasual, _bConcise, _bProfessional, _bCustom, _bCompare, _bStop, _bApply, _bCopy, _bClose;
    bool _busy;

    public PopupForm(Config cfg, IntPtr prev, string selection)
    {
        _cfg = cfg;
        _prev = prev;

        Text = "Rewrite";
        FormBorderStyle = FormBorderStyle.FixedToolWindow;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        TopMost = true;
        KeyPreview = true;
        Font = new Font("Segoe UI", 9f);
        ClientSize = new Size(500, 528);

        const int M = 12, W = 476;

        Controls.Add(Lbl("Your text", M, 10));
        _src = Multi(selection ?? "", M, 30, W, 110);
        Controls.Add(_src);

        Controls.Add(Lbl("Extra context  (optional)", M, 148));
        _ctx = Multi("", M, 166, W, 40);
        Controls.Add(_ctx);

        Controls.Add(Lbl("Rewrite as...", M, 196));
        _bImprove = Btn("Improve", M, 214, 113);
        _bCasual = Btn("Casual", M + 121, 214, 113);
        _bConcise = Btn("Concise", M + 242, 214, 113);
        _bProfessional = Btn("Professional", M + 363, 214, 113);
        _bImprove.Click += async (s, e) => await RunStyle("improve");
        _bCasual.Click += async (s, e) => await RunStyle("casual");
        _bConcise.Click += async (s, e) => await RunStyle("concise");
        _bProfessional.Click += async (s, e) => await RunStyle("professional");

        Controls.Add(Lbl("...or a custom instruction  (e.g. \"make it a tweet\", \"sound confident\", \"translate to Spanish\")", M, 250));
        _custom = new TextBox { Left = M, Top = 270, Width = 388 };
        Controls.Add(_custom);
        _bCustom = Btn("Rewrite", M + 396, 269, 80);
        _bCustom.Click += async (s, e) => await RunCustom();

        _bCompare = Btn("Compare all 4", M, 304, 113);
        _bCompare.Click += async (s, e) => await CompareAll();
        _bStop = Btn("Stop", M + 121, 304, 70);
        _bStop.Enabled = false;
        _bStop.Click += (s, e) => { try { _cts?.Cancel(); } catch { } SetStatus("Stopping..."); };
        _status = new Label
        {
            Left = M + 199,
            Top = 309,
            Width = 277,
            Height = 20,
            AutoEllipsis = true,
            Text = string.IsNullOrEmpty(selection) ? "No selection grabbed - type or paste above." : "Ready. Pick a style."
        };
        Controls.Add(_status);

        Controls.Add(Lbl("Result", M, 338));
        _out = Multi("", M, 358, W, 120);
        Controls.Add(_out);

        _bApply = Btn("Apply  (paste back)", M, 486, 150);
        _bCopy = Btn("Copy", M + 158, 486, 90);
        _bClose = Btn("Close", M + 256, 486, 90);
        _bApply.Click += (s, e) => ApplyBack();
        _bCopy.Click += (s, e) => CopyOut();
        _bClose.Click += (s, e) => Close();

        AcceptButton = _bCustom; // Enter in the single-line custom box runs a custom rewrite
        FormClosing += (s, e) => { try { _cts.Cancel(); } catch { } };
        KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) Close(); };

        var pt = Cursor.Position;
        var wa = Screen.FromPoint(pt).WorkingArea;
        int x = Math.Min(Math.Max(pt.X - 60, wa.Left), wa.Right - Width);
        int y = Math.Min(Math.Max(pt.Y - 40, wa.Top), wa.Bottom - Height);
        StartPosition = FormStartPosition.Manual;
        Location = new Point(x, y);
    }

    // ---- control factories ----
    TextBox Multi(string text, int l, int t, int w, int h) => new TextBox
    {
        Multiline = true,
        ScrollBars = ScrollBars.Vertical,
        WordWrap = true,
        Left = l,
        Top = t,
        Width = w,
        Height = h,
        Text = text
    };
    Label Lbl(string s, int l, int t) => new Label { Text = s, Left = l, Top = t, AutoSize = true };
    Button Btn(string s, int l, int t, int w)
    {
        var b = new Button { Text = s, Left = l, Top = t, Width = w, Height = 26 };
        Controls.Add(b);
        return b;
    }

    // ---- ui helpers (thread-safe) ----
    void SetStatus(string s)
    {
        if (_status.InvokeRequired) _status.BeginInvoke(new Action(() => _status.Text = s));
        else _status.Text = s;
    }
    void Append(string s)
    {
        if (_out.InvokeRequired) _out.BeginInvoke(new Action(() => _out.AppendText(s)));
        else _out.AppendText(s);
    }
    void SetBusy(bool b)
    {
        _busy = b;
        foreach (var btn in new[] { _bImprove, _bCasual, _bConcise, _bProfessional, _bCustom, _bCompare })
            btn.Enabled = !b;
        _bStop.Enabled = b;
    }

    string BuildUser(string instr)
    {
        var sb = new StringBuilder();
        sb.Append("Instruction: ").Append(instr).Append('\n');
        var ctx = _ctx.Text.Trim();
        if (ctx.Length > 0) sb.Append("Context to honor: ").Append(ctx).Append('\n');
        sb.Append('\n').Append("Text to rewrite:").Append('\n').Append(_src.Text.Trim());
        return sb.ToString();
    }

    // ---- actions ----
    async Task RunStyle(string key) => await Generate(Prompts.Labels[key], Prompts.Styles[key]);

    async Task RunCustom()
    {
        var v = _custom.Text.Trim();
        if (v.Length == 0) { SetStatus("Type a custom instruction first."); return; }
        await Generate("Custom", v);
    }

    async Task Generate(string label, string instr)
    {
        if (_busy) return;
        if (_src.Text.Trim().Length == 0) { SetStatus("Add some text to rewrite."); return; }
        SetBusy(true);
        SetStatus($"Generating ({label})...");
        _out.Clear();
        _cts?.Dispose();
        _cts = new CancellationTokenSource();
        try
        {
            await LmClient.ChatStream(_cfg, Prompts.System, BuildUser(instr), Append, _cts.Token);
            _out.Text = _out.Text.Trim();
            SetStatus($"Done - {label}.  Apply pastes it back; Copy puts it on the clipboard.");
        }
        catch (OperationCanceledException) { SetStatus("Stopped."); }
        catch (Exception ex) { SetStatus("Error: " + ex.Message); }
        finally { SetBusy(false); }
    }

    async Task CompareAll()
    {
        if (_busy) return;
        if (_src.Text.Trim().Length == 0) { SetStatus("Add some text to rewrite."); return; }
        SetBusy(true);
        _out.Clear();
        _cts?.Dispose();
        _cts = new CancellationTokenSource();
        foreach (var key in new[] { "improve", "casual", "concise", "professional" })
        {
            SetStatus($"Comparing... ({Prompts.Labels[key]})");
            Append($"=== {Prompts.Labels[key]} ===\r\n");
            try { await LmClient.ChatStream(_cfg, Prompts.System, BuildUser(Prompts.Styles[key]), Append, _cts.Token); }
            catch (OperationCanceledException) { SetBusy(false); SetStatus("Stopped."); return; }
            catch (Exception ex) { Append($"(error: {ex.Message})"); }
            Append("\r\n\r\n");
        }
        SetBusy(false);
        SetStatus("Compared all 4. Edit the box to keep the one you want, then Apply or Copy.");
    }

    void ApplyBack()
    {
        var txt = _out.Text.Trim();
        if (txt.Length == 0) { SetStatus("Nothing to apply yet."); return; }
        try { Clipboard.SetText(txt); } catch { }
        Hide();
        if (_prev != IntPtr.Zero) Native.SetForegroundWindow(_prev);
        Thread.Sleep(120);
        Native.ReleaseModifiers();
        Native.SendCtrl(0x56); // Ctrl+V
        Close();
    }

    void CopyOut()
    {
        var txt = _out.Text.Trim();
        if (txt.Length == 0) return;
        try { Clipboard.SetText(txt); } catch { }
        SetStatus("Copied to clipboard.");
    }
}
