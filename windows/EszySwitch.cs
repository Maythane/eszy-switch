// Tray app: brightness slider and "Switch to Mac" for the Mi Monitor, over DDC/CI (dxva2).
// Build: windows\build.bat (uses the csc.exe that ships with .NET Framework 4, no SDK needed).
// CLI, for scripts and testing:
//   EszySwitch.exe --get-brightness      exit code = brightness, -1 if the monitor does not answer
//   EszySwitch.exe --set-brightness N    exit code = brightness read back
//   EszySwitch.exe --switch-to-mac
using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

static class Ddc
{
    public const byte Brightness = 0x10, InputSelect = 0x60;
    public const uint MacInput = 15; // DisplayPort; the PC is HDMI = 17

    [StructLayout(LayoutKind.Sequential)] struct RECT { public int l, t, r, b; }
    delegate bool MonitorEnumProc(IntPtr hMon, IntPtr hdc, ref RECT r, IntPtr data);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct PHYSICAL_MONITOR
    {
        public IntPtr h;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string desc;
    }

    [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc proc, IntPtr data);
    [DllImport("dxva2.dll")] static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr hMon, out uint n);
    [DllImport("dxva2.dll")] static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr hMon, uint n, [Out] PHYSICAL_MONITOR[] arr);
    [DllImport("dxva2.dll")] static extern bool DestroyPhysicalMonitors(uint n, PHYSICAL_MONITOR[] arr);
    [DllImport("dxva2.dll")] static extern bool GetVCPFeatureAndVCPFeatureReply(IntPtr h, byte code, IntPtr type, out uint cur, out uint max);
    [DllImport("dxva2.dll")] static extern bool SetVCPFeature(IntPtr h, byte code, uint val);

    // Handles are opened per call: after an input switch old handles can go stale.
    // shortcut: uses the first monitor that answers DDC, fine for a one-monitor desk; add a picker if a second DDC monitor is added.
    static bool With(Func<IntPtr, bool> f)
    {
        // Only collect monitors in the callback: an exception thrown inside it kills the process.
        var monitors = new System.Collections.Generic.List<IntPtr>();
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, delegate(IntPtr hMon, IntPtr hdc, ref RECT r, IntPtr d) { monitors.Add(hMon); return true; }, IntPtr.Zero);
        foreach (var hMon in monitors)
        {
            uint n;
            if (!GetNumberOfPhysicalMonitorsFromHMONITOR(hMon, out n) || n == 0) continue;
            var arr = new PHYSICAL_MONITOR[n];
            if (!GetPhysicalMonitorsFromHMONITOR(hMon, n, arr)) continue;
            try
            {
                foreach (var pm in arr)
                {
                    uint cur, max;
                    if (GetVCPFeatureAndVCPFeatureReply(pm.h, Brightness, IntPtr.Zero, out cur, out max) && f(pm.h)) return true;
                }
            }
            finally { DestroyPhysicalMonitors(n, arr); }
        }
        return false;
    }

    public static bool Get(byte code, out uint cur, out uint max)
    {
        uint c = 0, m = 0;
        bool ok = With(h => GetVCPFeatureAndVCPFeatureReply(h, code, IntPtr.Zero, out c, out m));
        cur = c; max = m;
        return ok;
    }

    public static bool Set(byte code, uint val) { return With(h => SetVCPFeature(h, code, val)); }

    // Reads several codes with one monitor open: each open costs a DDC round trip.
    public static System.Collections.Generic.Dictionary<byte, uint[]> GetMany(params byte[] codes)
    {
        var r = new System.Collections.Generic.Dictionary<byte, uint[]>();
        With(h =>
        {
            foreach (var c in codes)
            {
                uint cur, max;
                if (GetVCPFeatureAndVCPFeatureReply(h, c, IntPtr.Zero, out cur, out max)) r[c] = new[] { cur, max };
            }
            return true;
        });
        return r;
    }
}

static class Theme
{
    public static readonly Color Back = Color.FromArgb(32, 32, 32);
    public static readonly Color Border = Color.FromArgb(60, 60, 60);
    public static readonly Color Track = Color.FromArgb(80, 80, 80);
    public static readonly Color Accent = Color.FromArgb(76, 194, 255);
    public static readonly Color Text = Color.FromArgb(242, 242, 242);
    public static readonly Color Muted = Color.FromArgb(160, 160, 160);
    public static readonly Color Error = Color.FromArgb(255, 153, 164);
    public static Font Ui(float size, FontStyle style = FontStyle.Regular) { return new Font("Segoe UI", size, style); }
}

// Flat slider in the Windows 11 style. Keys: arrows +-1, PageUp/PageDown +-10, Home/End.
class Slider : Control
{
    int value, maximum = 100;
    public event EventHandler ValueChanged;

    public Slider()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.Selectable | ControlStyles.ResizeRedraw, true);
        TabStop = true;
        Height = 28;
        Cursor = Cursors.Hand;
        AccessibleRole = AccessibleRole.Slider;
    }

    public int Maximum { get { return maximum; } set { maximum = Math.Max(1, value); Value = this.value; Invalidate(); } }

    public int Value
    {
        get { return value; }
        set
        {
            int v = Math.Max(0, Math.Min(maximum, value));
            if (v == this.value) return;
            this.value = v;
            AccessibleDescription = v.ToString();
            Invalidate();
            if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
        }
    }

    const int Pad = 10;
    int TrackWidth { get { return Width - 2 * Pad; } }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.Clear(BackColor);
        int y = Height / 2;
        float x = Pad + TrackWidth * (float)value / maximum;
        using (var track = new Pen(Theme.Track, 4) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round })
            g.DrawLine(track, Pad, y, Pad + TrackWidth, y);
        var fillColor = Enabled ? Theme.Accent : Theme.Muted;
        using (var fill = new Pen(fillColor, 4) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round })
            g.DrawLine(fill, Pad, y, x, y);
        using (var ring = new SolidBrush(Color.FromArgb(69, 69, 69))) g.FillEllipse(ring, x - 10, y - 10, 20, 20);
        using (var dot = new SolidBrush(fillColor)) g.FillEllipse(dot, x - 5, y - 5, 10, 10);
        if (Focused && ShowFocusCues)
            using (var focus = new Pen(Theme.Text, 1)) g.DrawEllipse(focus, x - 12, y - 12, 24, 24);
    }

    void SetFromMouse(int mouseX) { Value = (int)Math.Round((mouseX - Pad) * (double)maximum / TrackWidth); }
    protected override void OnMouseDown(MouseEventArgs e) { Focus(); if (e.Button == MouseButtons.Left) SetFromMouse(e.X); }
    protected override void OnMouseMove(MouseEventArgs e) { if (e.Button == MouseButtons.Left) SetFromMouse(e.X); }
    protected override void OnMouseWheel(MouseEventArgs e) { Value += Math.Sign(e.Delta) * 5; }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

    protected override bool IsInputKey(Keys k)
    {
        switch (k) { case Keys.Left: case Keys.Right: case Keys.Up: case Keys.Down: return true; }
        return base.IsInputKey(k);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        switch (e.KeyCode)
        {
            case Keys.Left: case Keys.Down: Value -= 1; break;
            case Keys.Right: case Keys.Up: Value += 1; break;
            case Keys.PageDown: Value -= 10; break;
            case Keys.PageUp: Value += 10; break;
            case Keys.Home: Value = 0; break;
            case Keys.End: Value = maximum; break;
            default: base.OnKeyDown(e); return;
        }
        e.Handled = true;
    }
}

class Popup : Form
{
    // Global hotkeys (RegisterHotKey). Ctrl+Alt+Shift+S stays with the Start Menu "Switch to Mac.lnk".
    const int HkOpen = 1, HkUp = 2, HkDown = 3, WM_HOTKEY = 0x0312, WM_INPUT = 0x00FF;
    const uint MOD_ALT = 1, MOD_CONTROL = 2, MOD_SHIFT = 4, MOD_NOREPEAT = 0x4000;
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hWnd, int id, uint mods, uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
    [StructLayout(LayoutKind.Sequential)] struct RAWINPUTDEVICE { public ushort page, usage; public uint flags; public IntPtr target; }
    [DllImport("user32.dll")] static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] d, uint n, uint size);
    [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr h, uint cmd, byte[] data, ref uint size, uint headerSize);

    // VCP codes this monitor reports in its capabilities string (Xiaomi A27Qi, MStar scaler).
    const byte Contrast = 0x12, ColorPreset = 0x14, GainR = 0x16, GainG = 0x18, GainB = 0x1A, Volume = 0x62,
               OsdLanguage = 0xCC, PowerMode = 0xD6, VFreq = 0xAE, Firmware = 0xC9, VcpVersion = 0xDF,
               ResetAll = 0x04, ResetPicture = 0x05, ResetColor = 0x08;
    const uint PresetUser = 0x0B;
    static readonly uint[] PresetValues = { 0x05, 0x08, PresetUser };
    static readonly string[] PresetNames = { "6500K", "9300K", "User" };
    // MCCS language codes in the order the monitor lists them; the OSD may label them differently.
    static readonly uint[] LangValues = { 0x02, 0x04, 0x14, 0x03, 0x05, 0x1E, 0x08, 0x09, 0x0A, 0x0F, 0x01, 0x0D, 0x07, 0x06 };
    static readonly string[] LangNames = { "English", "German", "Dutch", "French", "Italian", "Polish", "Portuguese", "Russian",
                                           "Spanish", "Arabic", "Chinese (Traditional)", "Chinese (Simplified)", "Korean", "Japanese" };

    // App-side picture modes: the monitor's own OSD modes are not reachable over DDC (DC writes are ignored).
    // Each mode = brightness, contrast, color preset, red, green, blue gain. Saved in %APPDATA%\EszySwitch\modes.txt.
    static readonly string ModesFile = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "EszySwitch", "modes.txt");
    static readonly string[] ModeNames = { "STD", "Reading", "Movie", "Game", "Night" };
    static readonly uint[][] ModeDefaults =
    {
        new uint[] { 50, 75, 0x05, 50, 50, 50 },
        new uint[] { 35, 60, PresetUser, 50, 46, 38 },
        new uint[] { 60, 80, 0x05, 50, 50, 50 },
        new uint[] { 90, 80, 0x08, 50, 50, 50 },
        new uint[] { 10, 60, PresetUser, 50, 40, 28 },
    };
    readonly uint[][] modes = new uint[ModeNames.Length][];
    readonly Button[] modeButtons = new Button[ModeNames.Length];
    readonly LinkLabel saveMode = new LinkLabel { AutoSize = true, Font = Theme.Ui(8f), LinkColor = Theme.Accent, ActiveLinkColor = Theme.Text, DisabledLinkColor = Theme.Muted, Margin = new Padding(0, 4, 0, 0) };
    int activeMode = -1;

    readonly System.Collections.Generic.Dictionary<byte, Slider> sliders = new System.Collections.Generic.Dictionary<byte, Slider>();
    readonly System.Collections.Generic.Dictionary<byte, Label> values = new System.Collections.Generic.Dictionary<byte, Label>();
    readonly System.Collections.Generic.Dictionary<byte, uint> pending = new System.Collections.Generic.Dictionary<byte, uint>();
    readonly Button[] presetButtons = new Button[3];
    readonly FlowLayoutPanel rgb = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Margin = Padding.Empty };
    readonly ComboBox lang = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, Width = 298, AccessibleName = "OSD language" };
    readonly Label subtitle = new Label { AutoSize = true, ForeColor = Theme.Muted, Font = Theme.Ui(8.5f) };
    readonly Label status = new Label { AutoSize = true, ForeColor = Theme.Error, Font = Theme.Ui(8.5f), Visible = false };
    readonly Label info = new Label { AutoSize = true, ForeColor = Theme.Muted, Font = Theme.Ui(8f) };
    readonly Label hints = new Label { AutoSize = true, ForeColor = Theme.Muted, Font = Theme.Ui(8f) };
    readonly Timer apply = new Timer { Interval = 150 };    // DDC writes are slow: send only the last value of each control
    readonly Timer autoHide = new Timer { Interval = 1500 }; // after a brightness key, the popup is only a short OSD
    bool loading, passive;
    uint preset;

    public Popup()
    {
        Text = "Eszy Switch";
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        KeyPreview = true;
        StartPosition = FormStartPosition.Manual;
        BackColor = Theme.Back;
        ForeColor = Theme.Text;
        Font = Theme.Ui(9.5f);
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;

        var panel = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Padding = new Padding(16, 14, 16, 12) };
        panel.Controls.Add(new Label { Text = "Mi Monitor", AutoSize = true, Font = Theme.Ui(11, FontStyle.Bold) });
        panel.Controls.Add(subtitle);

        LoadModes();
        panel.Controls.Add(Section("Mode"));
        var modeRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        for (int i = 0; i < ModeNames.Length; i++)
        {
            int idx = i;
            var b = FlatButton(ModeNames[i], 56);
            b.Font = Theme.Ui(8.5f);
            b.Padding = Padding.Empty;
            b.Margin = new Padding(0, 0, i < ModeNames.Length - 1 ? 4 : 0, 0);
            b.Click += delegate { ApplyMode(idx); };
            modeButtons[i] = b;
            modeRow.Controls.Add(b);
        }
        panel.Controls.Add(modeRow);
        saveMode.LinkClicked += delegate { if (activeMode >= 0) { modes[activeMode] = Current(); SaveModes(); } };
        panel.Controls.Add(saveMode);

        panel.Controls.Add(Section("Picture"));
        panel.Controls.Add(SliderRow("Brightness", Ddc.Brightness));
        panel.Controls.Add(SliderRow("Contrast", Contrast));
        panel.Controls.Add(SliderRow("Volume", Volume));

        panel.Controls.Add(Section("Color temperature"));
        var presets = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        for (int i = 0; i < 3; i++)
        {
            uint v = PresetValues[i];
            var b = FlatButton(PresetNames[i], 96);
            b.Margin = new Padding(0, 0, i < 2 ? 5 : 0, 0);
            b.Click += delegate { SetPreset(v); };
            presetButtons[i] = b;
            presets.Controls.Add(b);
        }
        panel.Controls.Add(presets);
        rgb.Controls.Add(SliderRow("Red", GainR));
        rgb.Controls.Add(SliderRow("Green", GainG));
        rgb.Controls.Add(SliderRow("Blue", GainB));
        panel.Controls.Add(rgb);

        panel.Controls.Add(Section("OSD language"));
        lang.BackColor = Color.FromArgb(45, 45, 45);
        lang.ForeColor = Theme.Text;
        lang.Items.AddRange(LangNames);
        lang.SelectedIndexChanged += delegate { if (!loading && lang.SelectedIndex >= 0) Queue(OsdLanguage, LangValues[lang.SelectedIndex]); };
        panel.Controls.Add(lang);

        var toMac = new Button
        {
            Text = "Switch to Mac", Width = 298, Height = 34, FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Accent, ForeColor = Color.Black, Font = Theme.Ui(9.5f, FontStyle.Bold), Cursor = Cursors.Hand,
            Margin = new Padding(0, 14, 0, 4)
        };
        toMac.FlatAppearance.BorderSize = 0;
        toMac.FlatAppearance.MouseOverBackColor = Color.FromArgb(120, 210, 255);
        toMac.Click += delegate { Hide(); SwitchToMac(); };
        panel.Controls.Add(toMac);

        panel.Controls.Add(Section("Display"));
        var tools = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Margin = Padding.Empty };
        tools.Controls.Add(Danger("Turn display off", PowerMode, 0x05,
            "Turn the monitor off? Wake it with the power button, or by moving the mouse if the monitor wakes on signal."));
        tools.Controls.Add(Danger("Reset colors", ResetColor, 1, "Reset the color settings to factory values?"));
        tools.Controls.Add(Danger("Reset brightness/contrast", ResetPicture, 1, "Reset brightness and contrast to factory values?"));
        tools.Controls.Add(Danger("Factory reset", ResetAll, 1,
            "Reset ALL monitor settings to factory values?\n\nIf the factory default turns DDC/CI off, this app and the hotkeys stop working until you turn DDC/CI back on in the monitor menu."));
        panel.Controls.Add(tools);

        panel.Controls.Add(status);
        info.Margin = new Padding(0, 10, 0, 0);
        panel.Controls.Add(info);
        panel.Controls.Add(hints);
        Controls.Add(panel);

        apply.Tick += delegate
        {
            apply.Stop();
            bool ok = true;
            foreach (var kv in pending) ok &= Ddc.Set(kv.Key, kv.Value);
            pending.Clear();
            ShowError(!ok);
        };
        autoHide.Tick += delegate { autoHide.Stop(); if (passive) Hide(); };
        Activated += delegate { passive = false; autoHide.Stop(); };
        Deactivate += delegate { Hide(); };
        SizeChanged += delegate { if (Visible) Place(); }; // the RGB rows change the height: stay above the taskbar
        KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) Hide(); };
    }

    static Label Section(string text)
    {
        return new Label { Text = text.ToUpperInvariant(), AutoSize = true, ForeColor = Theme.Muted, Font = Theme.Ui(7.5f, FontStyle.Bold), Margin = new Padding(0, 12, 0, 4) };
    }

    static Button FlatButton(string text, int width)
    {
        var b = new Button { Text = text, Width = width, Height = 30, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand, BackColor = Color.FromArgb(45, 45, 45), ForeColor = Theme.Text };
        b.FlatAppearance.BorderColor = Theme.Border;
        b.FlatAppearance.MouseOverBackColor = Color.FromArgb(60, 60, 60);
        return b;
    }

    Control SliderRow(string name, byte code)
    {
        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        var label = new Label { Text = name, AutoSize = false, Width = 78, Height = 28, TextAlign = ContentAlignment.MiddleLeft, Margin = Padding.Empty };
        var s = new Slider { Width = 180, AccessibleName = name, BackColor = Theme.Back, Margin = Padding.Empty };
        var v = new Label { AutoSize = false, Width = 40, Height = 28, TextAlign = ContentAlignment.MiddleRight, Font = Theme.Ui(10, FontStyle.Bold), Margin = Padding.Empty };
        s.ValueChanged += delegate { v.Text = s.Value.ToString(); if (!loading) Queue(code, (uint)s.Value); };
        sliders[code] = s;
        values[code] = v;
        row.Controls.AddRange(new Control[] { label, s, v });
        return row;
    }

    Control Danger(string text, byte code, uint value, string question)
    {
        var b = FlatButton(text, 146);
        b.Font = Theme.Ui(8.5f);
        b.Margin = new Padding(0, 0, 6, 6);
        b.Click += delegate
        {
            if (MessageBox.Show(question, "Eszy Switch", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            if (!Ddc.Set(code, value)) MessageBox.Show("Monitor did not answer.", "Eszy Switch");
        };
        return b;
    }

    void Queue(byte code, uint value) { pending[code] = value; apply.Stop(); apply.Start(); }

    void LoadModes()
    {
        for (int i = 0; i < ModeNames.Length; i++) modes[i] = (uint[])ModeDefaults[i].Clone();
        if (!System.IO.File.Exists(ModesFile)) return;
        foreach (var line in System.IO.File.ReadAllLines(ModesFile))
        {
            var kv = line.Split('=');
            int i = kv.Length == 2 ? Array.IndexOf(ModeNames, kv[0].Trim()) : -1;
            var parts = i >= 0 ? kv[1].Split(',') : new string[0];
            if (parts.Length != 6) continue;
            var v = new uint[6];
            bool ok = true;
            for (int j = 0; j < 6; j++) ok &= uint.TryParse(parts[j].Trim(), out v[j]);
            if (ok) modes[i] = v;
        }
    }

    void SaveModes()
    {
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(ModesFile));
        var lines = new string[ModeNames.Length];
        for (int i = 0; i < lines.Length; i++) lines[i] = ModeNames[i] + "=" + string.Join(",", Array.ConvertAll(modes[i], x => x.ToString()));
        System.IO.File.WriteAllLines(ModesFile, lines);
    }

    uint[] Current()
    {
        return new uint[] { (uint)sliders[Ddc.Brightness].Value, (uint)sliders[Contrast].Value, preset,
                            (uint)sliders[GainR].Value, (uint)sliders[GainG].Value, (uint)sliders[GainB].Value };
    }

    static bool Same(uint[] a, uint[] b)
    {
        int n = a[2] == PresetUser ? 6 : 3; // RGB gain only matters in the User preset
        for (int i = 0; i < n; i++) if (a[i] != b[i]) return false;
        return true;
    }

    void HighlightMode(int idx)
    {
        activeMode = idx;
        for (int i = 0; i < modeButtons.Length; i++)
        {
            modeButtons[i].BackColor = i == idx ? Theme.Accent : Color.FromArgb(45, 45, 45);
            modeButtons[i].ForeColor = i == idx ? Color.Black : Theme.Text;
        }
        saveMode.Text = idx >= 0 ? "Save current settings to " + ModeNames[idx] : "Pick a mode, adjust it, then save it here";
        saveMode.LinkArea = idx >= 0 ? new LinkArea(0, saveMode.Text.Length) : new LinkArea(0, 0); // not Enabled=false: that draws engraved text
        saveMode.ForeColor = Theme.Muted;
    }

    void ApplyMode(int i)
    {
        var v = modes[i];
        loading = true;
        sliders[Ddc.Brightness].Value = (int)v[0];
        sliders[Contrast].Value = (int)v[1];
        sliders[GainR].Value = (int)v[3]; sliders[GainG].Value = (int)v[4]; sliders[GainB].Value = (int)v[5];
        loading = false;
        ShowPreset(v[2]);
        pending.Clear(); apply.Stop();
        bool ok = Ddc.Set(Ddc.Brightness, v[0]) && Ddc.Set(Contrast, v[1]) && Ddc.Set(ColorPreset, v[2]);
        if (ok && v[2] == PresetUser) ok = Ddc.Set(GainR, v[3]) && Ddc.Set(GainG, v[4]) && Ddc.Set(GainB, v[5]);
        ShowError(!ok);
        HighlightMode(i);
    }

    void SetPreset(uint v)
    {
        Queue(ColorPreset, v);
        ShowPreset(v);
    }

    void ShowPreset(uint v)
    {
        preset = v;
        for (int i = 0; i < 3; i++)
        {
            bool on = PresetValues[i] == v;
            presetButtons[i].BackColor = on ? Theme.Accent : Color.FromArgb(45, 45, 45);
            presetButtons[i].ForeColor = on ? Color.Black : Theme.Text;
        }
        rgb.Visible = v == PresetUser; // RGB gain only applies to the User preset
    }

    protected override bool ShowWithoutActivation { get { return passive; } }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int round = 2; // DWMWA_WINDOW_CORNER_PREFERENCE = round (Windows 11; ignored on Windows 10)
        DwmSetWindowAttribute(Handle, 33, ref round, 4);
        uint mods = MOD_CONTROL | MOD_ALT | MOD_SHIFT;
        bool ok = RegisterHotKey(Handle, HkOpen, mods | MOD_NOREPEAT, (uint)Keys.M);
        ok &= RegisterHotKey(Handle, HkUp, mods, (uint)Keys.Up);
        ok &= RegisterHotKey(Handle, HkDown, mods, (uint)Keys.Down);
        // Keyboard brightness keys (Fn+F1/F2) arrive as HID consumer usages 0x70/0x6F; listen even when not focused.
        var dev = new[] { new RAWINPUTDEVICE { page = 0x0C, usage = 0x01, flags = 0x100 /* RIDEV_INPUTSINK */, target = Handle } };
        ok &= RegisterRawInputDevices(dev, 1, (uint)Marshal.SizeOf(typeof(RAWINPUTDEVICE)));
        hints.Text = "Fn+F1 / Fn+F2 brightness\n" +
                     "Ctrl+Alt+Shift +  M open   \u2191\u2193 brightness   S switch\n" +
                     "In here: arrows / PgUp / PgDn, Tab, Enter, Esc" +
                     (ok ? "" : "\nSome hotkeys are taken by another app");
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        UnregisterHotKey(Handle, HkOpen); UnregisterHotKey(Handle, HkUp); UnregisterHotKey(Handle, HkDown);
        base.OnFormClosed(e);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_HOTKEY)
        {
            int id = m.WParam.ToInt32();
            if (id == HkOpen) ShowNearTray();
            else Step(id == HkUp ? 10 : -10);
        }
        else if (m.Msg == WM_INPUT)
        {
            int key = BrightnessKey(m.LParam);
            if (key != 0) Step(key * 10);
        }
        base.WndProc(ref m);
    }

    // Returns +1 for Brightness Increment (0x6F), -1 for Decrement (0x70), 0 otherwise.
    // shortcut: assumes a report of [report id][16-bit usage]..., true for this keyboard; parse with HidP_GetUsages for others.
    static int BrightnessKey(IntPtr hRaw)
    {
        uint size = 0, header = (uint)(8 + IntPtr.Size * 2);
        GetRawInputData(hRaw, 0x10000003, null, ref size, header);
        var b = new byte[size];
        if (GetRawInputData(hRaw, 0x10000003, b, ref size, header) != size || BitConverter.ToUInt32(b, 0) != 2) return 0; // 2 = RIM_TYPEHID
        int o = (int)header;
        int reportSize = (int)BitConverter.ToUInt32(b, o), count = (int)BitConverter.ToUInt32(b, o + 4);
        for (int r = 0; r < count; r++)
            for (int i = o + 8 + r * reportSize + 1; i + 1 < o + 8 + (r + 1) * reportSize; i += 2)
            {
                int usage = BitConverter.ToUInt16(b, i);
                if (usage == 0x6F) return 1;
                if (usage == 0x70) return -1;
            }
        return 0;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using (var p = new Pen(Theme.Border)) e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
    }

    void ShowError(bool failed) { status.Text = failed ? "Monitor did not answer (is it showing the Mac?)" : ""; status.Visible = failed; }

    bool Reload()
    {
        loading = true;
        var r = Ddc.GetMany(Ddc.Brightness, Contrast, Volume, GainR, GainG, GainB, ColorPreset, OsdLanguage, Ddc.InputSelect, VFreq, Firmware, VcpVersion);
        bool ok = r.ContainsKey(Ddc.Brightness);
        foreach (var kv in sliders)
        {
            uint[] v;
            bool has = r.TryGetValue(kv.Key, out v);
            kv.Value.Enabled = has;
            if (has) { kv.Value.Maximum = (int)v[1]; kv.Value.Value = (int)Math.Min(v[0], v[1]); values[kv.Key].Text = kv.Value.Value.ToString(); }
            else values[kv.Key].Text = "-";
        }
        uint[] x;
        ShowPreset(r.TryGetValue(ColorPreset, out x) ? x[0] : 0);
        lang.SelectedIndex = r.TryGetValue(OsdLanguage, out x) ? Array.IndexOf(LangValues, x[0]) : -1;
        string showing = r.TryGetValue(Ddc.InputSelect, out x)
            ? (x[0] == Ddc.MacInput ? "Mac (DisplayPort)" : x[0] == 17 ? "PC (HDMI)" : "input " + x[0]) : "-";
        string hz = r.TryGetValue(VFreq, out x) ? (x[0] / 100.0).ToString("0.##") + " Hz" : "-";
        subtitle.Text = ok ? "Showing: " + showing + "  \u00B7  " + hz : "DDC/CI";
        string fw = r.TryGetValue(Firmware, out x) ? x[0].ToString() : "-";
        string mccs = r.TryGetValue(VcpVersion, out x) ? (x[0] >> 8) + "." + (x[0] & 0xFF) : "-";
        info.Text = "XMI3001  \u00B7  firmware " + fw + "  \u00B7  MCCS " + mccs;
        int match = -1;
        if (ok) { var cur = Current(); for (int i = 0; i < modes.Length; i++) if (Same(modes[i], cur)) { match = i; break; } }
        HighlightMode(match);
        ShowError(!ok);
        loading = false;
        return ok;
    }

    // Brightness key: change it right away and flash the popup without taking focus.
    void Step(int delta)
    {
        if (!Visible) { passive = true; Reload(); Place(); Show(); }
        var s = sliders[Ddc.Brightness];
        if (s.Enabled)
        {
            loading = true; s.Value += delta; loading = false;
            pending.Remove(Ddc.Brightness);
            ShowError(!Ddc.Set(Ddc.Brightness, (uint)s.Value));
        }
        if (passive) { autoHide.Stop(); autoHide.Start(); }
    }

    public void ShowNearTray()
    {
        passive = false;
        autoHide.Stop();
        Reload();
        Place();
        Show();
        Activate();
        if (sliders[Ddc.Brightness].Enabled) sliders[Ddc.Brightness].Focus();
    }

    void Place()
    {
        var wa = Screen.PrimaryScreen.WorkingArea;
        Location = new Point(wa.Right - Width - 12, wa.Bottom - Height - 12);
    }

    public static void SwitchToMac()
    {
        if (!Ddc.Set(Ddc.InputSelect, Ddc.MacInput))
            MessageBox.Show("Monitor did not answer the input switch.", "Eszy Switch");
    }
}

static class Program
{
    static Icon MakeIcon()
    {
        var bmp = new Bitmap(16, 16);
        using (var g = Graphics.FromImage(bmp))
        {
            g.Clear(Color.Transparent);
            g.FillRectangle(Brushes.White, 1, 2, 14, 9);   // screen
            g.FillRectangle(new SolidBrush(Theme.Accent), 2, 3, 12, 7);
            g.FillRectangle(Brushes.White, 7, 11, 2, 2);   // stand
            g.FillRectangle(Brushes.White, 4, 13, 8, 1);
        }
        return Icon.FromHandle(bmp.GetHicon());
    }

    [STAThread]
    static int Main(string[] args)
    {
        uint cur, max, val;
        if (args.Length == 1 && args[0] == "--get-brightness")
            return Ddc.Get(Ddc.Brightness, out cur, out max) ? (int)cur : -1;
        if (args.Length == 2 && args[0] == "--set-brightness" && uint.TryParse(args[1], out val))
            return Ddc.Set(Ddc.Brightness, val) && Ddc.Get(Ddc.Brightness, out cur, out max) ? (int)cur : -1;
        if (args.Length == 1 && args[0] == "--switch-to-mac")
            return Ddc.Set(Ddc.InputSelect, Ddc.MacInput) ? 0 : 1;

        bool first;
        using (new System.Threading.Mutex(true, "EszySwitch.Tray", out first))
        {
            if (!first) return 0; // already running: a second copy would fail to register the hotkeys

            Application.EnableVisualStyles();
            var popup = new Popup();
            var h = popup.Handle; // create the window now so the hotkeys work before the first click
            var menu = new ContextMenuStrip();
            menu.Items.Add("Open  (Ctrl+Alt+Shift+M)", null, delegate { popup.ShowNearTray(); });
            menu.Items.Add("Switch to Mac", null, delegate { Popup.SwitchToMac(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Exit", null, delegate { Application.Exit(); });
            var tray = new NotifyIcon { Icon = MakeIcon(), Text = "Eszy Switch", ContextMenuStrip = menu, Visible = true };
            tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) popup.ShowNearTray(); };
            Application.ApplicationExit += delegate { tray.Visible = false; popup.Close(); };
            Application.Run();
        }
        return 0;
    }
}
