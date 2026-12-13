using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("YasakSikici 3000")]
[assembly: AssemblyDescription("DPI & Şifreli DNS Kontrol Merkezi")]
[assembly: AssemblyCompany("YasakSikici")]
[assembly: AssemblyProduct("YasakSikici 3000")]
[assembly: AssemblyCopyright("Copyright © 2026")]
[assembly: AssemblyVersion("2.0.0.0")]
[assembly: AssemblyFileVersion("2.0.0.0")]

namespace YasakSikiciGui
{
    static class Program
    {
        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        internal static extern uint RegisterWindowMessage(string lpString);

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        internal static readonly IntPtr HWND_BROADCAST = new IntPtr(0xffff);
        internal static uint WmShowExisting;

        [STAThread]
        static void Main()
        {
            WmShowExisting = RegisterWindowMessage("WM_YASAKSIKICI3000_SHOW_EXISTING");
            bool createdNew;
            using (Mutex mutex = new Mutex(true, "Local\\YasakSikici3000_SingleInstance", out createdNew))
            {
                if (!createdNew)
                {
                    PostMessage(HWND_BROADCAST, WmShowExisting, IntPtr.Zero, IntPtr.Zero);
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MainForm());
            }
        }
    }

    internal sealed class StrategyOption
    {
        public string Key;
        public string Display;
        public override string ToString() { return Display; }
    }

    internal sealed class ModernButton : Button
    {
        public int CornerRadius { get; set; }
        public Color NormalBg { get; set; }
        public Color HoverBg { get; set; }
        public Color DownBg { get; set; }
        public Color BorderCol { get; set; }
        public Color AccentDot { get; set; }
        public bool ShowDot { get; set; }
        public bool IsActive { get; set; }
        public bool Compact { get; set; }

        private bool _hovered;
        private bool _pressed;

        public ModernButton()
        {
            CornerRadius = 3;
            NormalBg = Color.FromArgb(37, 40, 47);
            HoverBg = Color.FromArgb(49, 53, 62);
            DownBg = Color.FromArgb(27, 29, 34);
            BorderCol = Color.FromArgb(52, 55, 64);
            AccentDot = Color.Transparent;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            FlatStyle = FlatStyle.Flat;
            TabStop = true;
        }

        protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs mevent) { if (mevent.Button == MouseButtons.Left) { _pressed = true; Invalidate(); } base.OnMouseDown(mevent); }
        protected override void OnMouseUp(MouseEventArgs mevent) { _pressed = false; Invalidate(); base.OnMouseUp(mevent); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            Graphics g = pevent.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Color.FromArgb(18, 19, 22));

            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            Color bg = NormalBg;
            if (!Enabled)
            {
                bg = Color.FromArgb(24, 26, 30);
            }
            else if (_pressed)
            {
                bg = DownBg;
            }
            else if (_hovered)
            {
                bg = HoverBg;
            }

            Color border = Focused && ShowFocusCues ? Color.FromArgb(184, 147, 90) : BorderCol;
            if (!Enabled) border = Color.FromArgb(41, 44, 51);

            using (GraphicsPath path = MainForm.RoundedRect(rect, Math.Min(CornerRadius, Math.Max(2, Height / 2 - 1))))
            using (SolidBrush br = new SolidBrush(bg))
            using (Pen pen = new Pen(border, Focused && ShowFocusCues ? 1.5f : 1f))
            {
                g.FillPath(br, path);
                g.DrawPath(pen, path);
            }

            Color fg = Enabled ? ForeColor : Color.FromArgb(100, 116, 139);
            Rectangle textRect = Compact
                ? new Rectangle(0, 0, Width, Height)
                : new Rectangle(6, 0, Width - 12, Height);

            if (ShowDot)
            {
                int dotD = Math.Max(6, Height / 4);
                int dotX = 12;
                int dotY = (Height - dotD) / 2;
                using (SolidBrush dotBr = new SolidBrush(Enabled ? AccentDot : Color.FromArgb(71, 85, 105)))
                {
                    g.FillEllipse(dotBr, dotX, dotY, dotD, dotD);
                }
                textRect = new Rectangle(dotX + dotD + 6, 0, Width - (dotX + dotD + 12), Height);
            }

            TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
                (Compact ? TextFormatFlags.HorizontalCenter : (TextFormatFlags.EndEllipsis | (ShowDot ? TextFormatFlags.Left : TextFormatFlags.HorizontalCenter)));
            TextRenderer.DrawText(g, Text, Font, textRect, fg, flags);
        }
    }

    internal sealed class ToggleSwitchControl : Control
    {
        private bool _checked;
        private bool _hovered;

        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked != value)
                {
                    _checked = value;
                    Invalidate();
                }
            }
        }

        public Color OnColor { get; set; }
        public Color OffColor { get; set; }
        public event EventHandler Toggled;

        public ToggleSwitchControl()
        {
            OnColor = Color.FromArgb(90, 143, 107);
            OffColor = Color.FromArgb(56, 59, 68);
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            TabStop = true;
        }

        protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            if (!Enabled) return;
            EventHandler h = Toggled;
            if (h != null) h(this, EventArgs.Empty);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (Enabled && (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter))
            {
                e.Handled = true;
                EventHandler h = Toggled;
                if (h != null) h(this, EventArgs.Empty);
            }
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Color.FromArgb(25, 27, 31));

            int h = Height - 2;
            int w = Width - 2;
            Rectangle track = new Rectangle(1, 1, w, h);
            Color trackColor = !Enabled
                ? Color.FromArgb(36, 38, 44)
                : (_checked ? OnColor : (_hovered ? Color.FromArgb(74, 78, 88) : OffColor));

            using (GraphicsPath path = MainForm.RoundedRect(track, Math.Max(4, h / 2)))
            using (SolidBrush br = new SolidBrush(trackColor))
            {
                g.FillPath(br, path);
                if (Focused && ShowFocusCues)
                {
                    using (Pen pen = new Pen(Color.FromArgb(184, 147, 90), 1.5f))
                        g.DrawPath(pen, path);
                }
            }

            int pad = Math.Max(2, h / 7);
            int knob = h - (pad * 2);
            int kx = _checked ? (1 + w - pad - knob) : (1 + pad);
            int ky = 1 + pad;

            using (SolidBrush knobBr = new SolidBrush(Enabled ? Color.White : Color.FromArgb(148, 163, 184)))
            {
                g.FillEllipse(knobBr, kx, ky, knob, knob);
            }
        }
    }

    internal sealed class SmoothProgressBar : Control
    {
        private bool _active;
        private float _pos;
        private readonly System.Windows.Forms.Timer _animTimer;

        public bool Active
        {
            get { return _active; }
            set
            {
                _active = value;
                if (_active)
                {
                    _pos = 0f;
                    _animTimer.Start();
                }
                else
                {
                    _animTimer.Stop();
                }
                Invalidate();
            }
        }

        public SmoothProgressBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            _animTimer = new System.Windows.Forms.Timer { Interval = 24 };
            _animTimer.Tick += delegate
            {
                _pos += 0.025f;
                if (_pos > 1.35f) _pos = -0.35f;
                Invalidate();
            };
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _animTimer.Stop();
                _animTimer.Dispose();
            }
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Color.FromArgb(18, 19, 22));

            Rectangle track = new Rectangle(0, 0, Width - 1, Height - 1);
            using (SolidBrush bg = new SolidBrush(Color.FromArgb(30, 32, 37)))
            {
                g.FillRectangle(bg, track);
            }

            if (!_active) return;

            int barW = Math.Max(40, (int)(Width * 0.32f));
            int x = (int)(_pos * Width) - (barW / 2);
            Rectangle bar = new Rectangle(x, 0, barW, Height);
            using (SolidBrush br = new SolidBrush(Color.FromArgb(184, 147, 90)))
            {
                g.FillRectangle(br, bar);
            }
        }
    }

    public class MainForm : Form
    {
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        private const int DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1 = 19;
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int WM_DPICHANGED = 0x02E0;

        // Mat Bazalt Taş & Pirinç Arşiv Paleti
        private static readonly Color BgDark = Color.FromArgb(18, 19, 22);
        private static readonly Color SurfaceBg = Color.FromArgb(25, 27, 31);
        private static readonly Color CardBg = Color.FromArgb(30, 32, 37);
        private static readonly Color CardBorder = Color.FromArgb(52, 55, 64);
        private static readonly Color DividerColor = Color.FromArgb(41, 44, 51);
        private static readonly Color BtnBg = Color.FromArgb(37, 40, 47);
        private static readonly Color BtnHover = Color.FromArgb(49, 53, 62);
        private static readonly Color BtnDown = Color.FromArgb(27, 29, 34);
        private static readonly Color InputBg = Color.FromArgb(21, 23, 27);
        private static readonly Color TextPrimary = Color.FromArgb(234, 230, 223);
        private static readonly Color TextSecondary = Color.FromArgb(190, 184, 174);
        private static readonly Color TextMuted = Color.FromArgb(136, 131, 122);
        private static readonly Color AccentGreen = Color.FromArgb(90, 143, 107);
        private static readonly Color AccentGreenHover = Color.FromArgb(75, 122, 90);
        private static readonly Color AccentGreenDark = Color.FromArgb(58, 97, 70);
        private static readonly Color AccentAmber = Color.FromArgb(194, 150, 75);
        private static readonly Color AccentAmberHover = Color.FromArgb(166, 126, 59);
        private static readonly Color AccentBlue = Color.FromArgb(184, 147, 90);
        private static readonly Color AccentBlueHover = Color.FromArgb(156, 122, 71);
        private static readonly Color AccentRed = Color.FromArgb(184, 84, 80);
        private static readonly Color AccentRedBg = Color.FromArgb(56, 32, 34);
        private static readonly Color AccentRedHover = Color.FromArgb(77, 41, 44);
        private static readonly Color LogBg = Color.FromArgb(16, 17, 20);

        private readonly string _appDir;
        private readonly string _binDir;
        private readonly string _logsDir;
        private readonly string _managerPs1;
        private readonly string _excludeFile;

        private float _scale = 1.0f;
        private const int BaseWidth = 684;
        private const int BaseHeight = 674;
        private const int BasePad = 20;

        // Fonts
        private Font _fontTitle;
        private Font _fontSubtitle;
        private Font _fontSection;
        private Font _fontRegular;
        private Font _fontBold;
        private Font _fontButtonBold;
        private Font _fontSmall;
        private Font _fontSmallBold;
        private Font _fontMono;
        private Font _fontKpi;

        // Shared components
        private ToolTip _toolTip;
        private System.Windows.Forms.Timer _pollTimer;
        private System.Windows.Forms.Timer _netDebounceTimer;

        // Header & Nav
        private Panel _headerIconBox;
        private Label _lblTitle;
        private Label _lblSubtitle;
        private Panel _statusPill;
        private ModernButton _btnRefreshTop;
        private string _pillText = "KONTROL";
        private Color _pillColor = AccentAmber;

        private Panel _navBar;
        private ModernButton[] _navButtons;
        private Panel[] _tabPages;
        private int _activeTab = 0;

        // Tab 0: Kontrol
        private Panel _cardProtection;
        private Label _valProtection;
        private Label _subProtection;
        private Panel _cardDns;
        private Label _valDns;
        private Label _subDns;
        private Panel _cardDriver;
        private Label _valDriver;
        private Label _subDriver;
        private Panel _cardNetSync;
        private Label _valNetSync;
        private Label _subNetSync;

        private ModernButton _btnPrimary;
        private ModernButton _btnRestart;
        private ModernButton _btnReinstall;

        private ComboBox _cmbStrategy;
        private ModernButton _btnApplyStrategy;
        private ModernButton _btnBenchmark;

        private ModernButton _btnDnsCloudflare;
        private ModernButton _btnDnsGoogle;
        private ModernButton _btnDnsQuad9;
        private ModernButton _btnDnsAdGuard;

        private ToggleSwitchControl _swNetSync;
        private ToggleSwitchControl _swIpv6;
        private ToggleSwitchControl _swQuic;

        private ModernButton _btnQuickDiag;
        private ModernButton _btnExclusion;
        private ModernButton _btnUninstall;

        // Tab 1: Tanı & Debug
        private ModernButton _btnRunDiag;
        private TextBox _txtCustomUrl;
        private ModernButton _btnProbeCustom;
        private ListView _lvProbes;
        private TextBox _txtSysInfo;
        private ModernButton _btnFlushDns;
        private ModernButton _btnResetWinDivert;
        private ModernButton _btnExportReport;
        private ModernButton _btnCopySys;
        private ModernButton _btnOpenLogsDiag;

        // Tab 2: Hariç Tutulanlar
        private TextBox _txtExcludeSearch;
        private Label _lblExcludeCount;
        private TextBox _txtExcludeAdd;
        private ModernButton _btnExcludeAdd;
        private ListBox _lstExcludes;
        private ModernButton _btnExcludeRemove;
        private ModernButton _btnExcludeReload;
        private ModernButton _btnExcludeSave;
        private ModernButton _btnExcludeSaveRestart;
        private readonly List<string> _allExcludes = new List<string>();
        private bool _excludesDirty;

        // Tab 3: Günlük
        private RichTextBox _rtbLog;
        private ModernButton _btnLogClear;
        private ModernButton _btnLogCopy;
        private ModernButton _btnLogOpenFile;
        private ModernButton _btnLogOpenDir;

        // Footer
        private SmoothProgressBar _progressBar;
        private Label _lblActivity;
        private ModernButton _btnCancel;

        // Runtime State
        private volatile bool _isBusy;
        private volatile bool _cancelRequested;
        private string _activeDnsConfig = "Cloudflare";
        private string _activeStrategy = "";
        private bool _ipv6Filter;
        private bool _quicBypass = true;
        private string _serviceState = "NONE";
        private string _winDivertState = "NONE";
        private string _procSummary = "Çalışmıyor";
        private bool _netSyncEnabled;
        private string _dnsLabel = "Kontrol ediliyor...";
        private string _conflictLabel = "Kontrol ediliyor...";
        private readonly Dictionary<string, string> _sysSnapshot = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        private Process _activeProcess;
        private readonly object _procLock = new object();
        private bool _refreshInFlight;

        private static readonly StrategyOption[] StrategyItems = new StrategyOption[]
        {
            new StrategyOption { Key = "AUTO", Display = "Otomatik — En Uygun Yöntemi Bul" },
            new StrategyOption { Key = "Yöntem 1", Display = "Yöntem 1 — MultiDisorder Hızlı (pos=2, seqovl=1)" },
            new StrategyOption { Key = "Yöntem 2", Display = "Yöntem 2 — MultiDisorder MidSLD (pos=1,midsld)" },
            new StrategyOption { Key = "Yöntem 3", Display = "Yöntem 3 — MultiSplit + Fake TLS (TTL=5)" },
            new StrategyOption { Key = "Yöntem 4", Display = "Yöntem 4 — FakedSplit AutoTTL (midsld)" },
            new StrategyOption { Key = "Yöntem 5", Display = "Yöntem 5 — FakedDisorder BadSum (midsld)" },
            new StrategyOption { Key = "Yöntem 6", Display = "Yöntem 6 — Fake Zero Payload (TTL=5)" },
            new StrategyOption { Key = "Yöntem 7", Display = "Yöntem 7 — OOB Urgent Pointer (urp=b)" }
        };

        public MainForm()
        {
            string asmLoc = typeof(MainForm).Assembly.Location;
            _appDir = (!string.IsNullOrEmpty(asmLoc) ? Path.GetDirectoryName(asmLoc) : AppDomain.CurrentDomain.BaseDirectory).TrimEnd('\\');
            _binDir = Path.Combine(_appDir, "bin");
            _logsDir = Path.Combine(_appDir, "logs");
            _managerPs1 = Path.Combine(_binDir, "manager.ps1");
            _excludeFile = Path.Combine(_binDir, "splitwire-exclude.txt");

            InitFonts();
            InitializeWindow();
            BuildLayout();
            InitMonitoring();
            LoadExcludeList();
        }

        private int S(int px)
        {
            return (int)Math.Round(px * _scale);
        }

        private void InitFonts()
        {
            _fontTitle = new Font("Georgia", 14.5f, FontStyle.Bold);
            _fontSubtitle = new Font("Segoe UI", 8.5f, FontStyle.Regular);
            _fontSection = new Font("Segoe UI", 8.2f, FontStyle.Bold);
            _fontRegular = new Font("Segoe UI", 9f, FontStyle.Regular);
            _fontBold = new Font("Segoe UI", 9f, FontStyle.Bold);
            _fontButtonBold = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            _fontSmall = new Font("Segoe UI", 8.2f, FontStyle.Regular);
            _fontSmallBold = new Font("Segoe UI", 8f, FontStyle.Bold);
            _fontMono = new Font("Consolas", 8.5f, FontStyle.Regular);
            _fontKpi = new Font("Segoe UI", 10.5f, FontStyle.Bold);
        }

        private void InitializeWindow()
        {
            AutoScaleMode = AutoScaleMode.None;
            using (Graphics g = CreateGraphics())
            {
                if (g.DpiX > 0) _scale = g.DpiX / 96f;
            }

            Text = "YasakSikici 3000";
            ClientSize = new Size(S(BaseWidth), S(BaseHeight));
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = BgDark;
            ForeColor = TextPrimary;
            Font = _fontRegular;
            DoubleBuffered = true;
            KeyPreview = true;

            _toolTip = new ToolTip
            {
                AutoPopDelay = 6000,
                InitialDelay = 450,
                ReshowDelay = 200,
                ShowAlways = true
            };

            try
            {
                string exePath = typeof(MainForm).Assembly.Location;
                if (string.IsNullOrEmpty(exePath)) exePath = Application.ExecutablePath;
                Icon appIcon = Icon.ExtractAssociatedIcon(exePath);
                if (appIcon != null) Icon = appIcon;
            }
            catch { }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == (int)Program.WmShowExisting && Program.WmShowExisting != 0)
            {
                BringExistingToFront();
                return;
            }
            if (m.Msg == WM_DPICHANGED)
            {
                // Keep layout stable without distorted partial scaling
                int newDpi = (int)(m.WParam.ToInt64() & 0xFFFF);
                if (newDpi >= 96 && newDpi <= 288)
                {
                    float targetScale = newDpi / 96f;
                    if (Math.Abs(targetScale - _scale) > 0.05f)
                    {
                        _scale = targetScale;
                        RebuildForNewDpi();
                        return;
                    }
                }
            }
            base.WndProc(ref m);
        }

        private void RebuildForNewDpi()
        {
            SuspendLayout();
            int prevTab = _activeTab;
            string prevLog = _rtbLog != null ? _rtbLog.Text : "";
            string prevSys = _txtSysInfo != null ? _txtSysInfo.Text : "";

            foreach (Control c in Controls) c.Dispose();
            Controls.Clear();

            ClientSize = new Size(S(BaseWidth), S(BaseHeight));
            BuildLayout();
            SwitchTab(prevTab);
            if (!string.IsNullOrEmpty(prevLog)) _rtbLog.Text = prevLog;
            if (!string.IsNullOrEmpty(prevSys)) _txtSysInfo.Text = prevSys;
            RefreshExcludeListView();
            ApplyStatusToUi();
            ResumeLayout(true);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            EnableDarkTitleBar();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            RefreshStatusAsync();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.F5)
            {
                e.Handled = true;
                RefreshStatusAsync();
                _lblActivity.Text = "Durum yenileniyor...";
                return;
            }
            if (e.Control && e.KeyCode == Keys.D1) { e.Handled = true; SwitchTab(0); return; }
            if (e.Control && e.KeyCode == Keys.D2) { e.Handled = true; SwitchTab(1); return; }
            if (e.Control && e.KeyCode == Keys.D3) { e.Handled = true; SwitchTab(2); return; }
            if (e.Control && e.KeyCode == Keys.D4) { e.Handled = true; SwitchTab(3); return; }
            if (e.Control && e.KeyCode == Keys.T)
            {
                e.Handled = true;
                SwitchTab(1);
                RunManagerAction("Diagnose", "", "", "", "", "", false);
                return;
            }
            if (e.Control && e.KeyCode == Keys.L) { e.Handled = true; SwitchTab(3); return; }
            base.OnKeyDown(e);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_excludesDirty && e.CloseReason == CloseReason.UserClosing)
            {
                DialogResult ans = MessageBox.Show(
                    "Hariç tutma listesinde kaydedilmemiş değişiklikler var. Çıkmadan önce kaydedilsin mi?",
                    "Kaydedilmemiş Değişiklikler",
                    MessageBoxButtons.YesNoCancel,
                    MessageBoxIcon.Question);
                if (ans == DialogResult.Cancel)
                {
                    e.Cancel = true;
                    return;
                }
                if (ans == DialogResult.Yes)
                {
                    SaveExcludeList(false);
                }
            }

            KillActiveProcessTree();
            if (_pollTimer != null) _pollTimer.Stop();
            if (_netDebounceTimer != null) _netDebounceTimer.Stop();
            NetworkChange.NetworkAddressChanged -= OnNetworkChanged;
            NetworkChange.NetworkAvailabilityChanged -= OnNetworkAvailabilityChanged;

            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_pollTimer != null) { _pollTimer.Dispose(); _pollTimer = null; }
                if (_netDebounceTimer != null) { _netDebounceTimer.Dispose(); _netDebounceTimer = null; }
                if (_toolTip != null) { _toolTip.Dispose(); _toolTip = null; }

                DisposeFont(_fontTitle);
                DisposeFont(_fontSubtitle);
                DisposeFont(_fontSection);
                DisposeFont(_fontRegular);
                DisposeFont(_fontBold);
                DisposeFont(_fontButtonBold);
                DisposeFont(_fontSmall);
                DisposeFont(_fontSmallBold);
                DisposeFont(_fontMono);
                DisposeFont(_fontKpi);
            }
            base.Dispose(disposing);
        }

        private static void DisposeFont(Font f)
        {
            if (f != null) f.Dispose();
        }

        private void EnableDarkTitleBar()
        {
            try
            {
                int useDark = 1;
                if (DwmSetWindowAttribute(Handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref useDark, sizeof(int)) != 0)
                {
                    DwmSetWindowAttribute(Handle, DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1, ref useDark, sizeof(int));
                }
            }
            catch { }
        }

        // ==================== LAYOUT ====================

        private void BuildLayout()
        {
            int pad = S(BasePad);
            int contentW = ClientSize.Width - (pad * 2);

            // Header
            _headerIconBox = new Panel
            {
                Location = new Point(pad, S(16)),
                Size = new Size(S(38), S(38)),
                BackColor = BgDark
            };
            _headerIconBox.Paint += HeaderIcon_Paint;
            Controls.Add(_headerIconBox);

            int titleX = pad + S(48);
            _lblTitle = new Label
            {
                Text = "YasakSikici 3000",
                Font = _fontTitle,
                ForeColor = TextPrimary,
                Location = new Point(titleX, S(13)),
                AutoSize = true
            };
            Controls.Add(_lblTitle);

            _lblSubtitle = new Label
            {
                Text = "v2.0  •  DPI & Şifreli DNS Kontrol Merkezi",
                Font = _fontSubtitle,
                ForeColor = TextMuted,
                Location = new Point(titleX + S(1), S(39)),
                AutoSize = true,
                UseMnemonic = false
            };
            Controls.Add(_lblSubtitle);

            int topBtnSize = S(32);
            _btnRefreshTop = CreateButton("↻", ClientSize.Width - pad - topBtnSize, S(18), topBtnSize, topBtnSize, SurfaceBg, BtnHover, TextSecondary);
            _btnRefreshTop.Font = _fontButtonBold;
            _btnRefreshTop.Compact = true;
            _btnRefreshTop.Click += delegate { RefreshStatusAsync(); _lblActivity.Text = "Durum yenileniyor..."; };
            _toolTip.SetToolTip(_btnRefreshTop, "Durumu yenile (F5)");
            Controls.Add(_btnRefreshTop);

            int pillW = S(132);
            int pillH = S(30);
            _statusPill = new Panel
            {
                Size = new Size(pillW, pillH),
                Location = new Point(_btnRefreshTop.Left - S(10) - pillW, S(19)),
                BackColor = BgDark
            };
            _statusPill.Paint += StatusPill_Paint;
            Controls.Add(_statusPill);

            // Navigation Tab Bar
            _navBar = new Panel
            {
                Location = new Point(pad, S(66)),
                Size = new Size(contentW, S(36)),
                BackColor = SurfaceBg
            };
            _navBar.Paint += NavBar_Paint;
            Controls.Add(_navBar);

            string[] tabTitles = { "Kontrol", "Tanı & Debug", "Hariç Tutulanlar", "Günlük" };
            _navButtons = new ModernButton[tabTitles.Length];
            int navPad = S(4);
            int navBtnW = (contentW - (navPad * 2) - (S(4) * (tabTitles.Length - 1))) / tabTitles.Length;
            for (int i = 0; i < tabTitles.Length; i++)
            {
                int idx = i;
                int bx = navPad + i * (navBtnW + S(4));
                int bw = (i == tabTitles.Length - 1) ? (contentW - navPad - bx) : navBtnW;
                ModernButton nb = CreateButton(tabTitles[i], bx, navPad, bw, _navBar.Height - (navPad * 2), SurfaceBg, BtnBg, TextMuted);
                nb.CornerRadius = S(2);
                nb.BorderCol = SurfaceBg;
                nb.Font = _fontSmallBold;
                nb.Click += delegate { SwitchTab(idx); };
                _toolTip.SetToolTip(nb, tabTitles[i] + " sekmesi (Ctrl+" + (idx + 1) + ")");
                _navBar.Controls.Add(nb);
                _navButtons[i] = nb;
            }

            // Tab Container Area
            int pageTop = S(112);
            int footerH = S(50);
            int pageH = ClientSize.Height - pageTop - footerH;

            _tabPages = new Panel[4];
            for (int i = 0; i < 4; i++)
            {
                Panel p = new Panel
                {
                    Location = new Point(pad, pageTop),
                    Size = new Size(contentW, pageH),
                    BackColor = BgDark,
                    Visible = (i == 0)
                };
                Controls.Add(p);
                _tabPages[i] = p;
            }

            BuildControlTab(_tabPages[0], contentW);
            BuildDiagnoseTab(_tabPages[1], contentW, pageH);
            BuildExcludeTab(_tabPages[2], contentW, pageH);
            BuildLogTab(_tabPages[3], contentW, pageH);

            // Footer
            int footTop = ClientSize.Height - footerH;
            _progressBar = new SmoothProgressBar
            {
                Location = new Point(pad, footTop + S(2)),
                Size = new Size(contentW, S(4))
            };
            Controls.Add(_progressBar);

            int cancelW = S(86);
            _btnCancel = CreateButton("İptal Et", pad + contentW - cancelW, footTop + S(14), cancelW, S(26), AccentRedBg, AccentRedHover, Color.FromArgb(254, 202, 202));
            _btnCancel.BorderCol = Color.FromArgb(127, 29, 29);
            _btnCancel.Font = _fontSmallBold;
            _btnCancel.Visible = false;
            _btnCancel.Click += delegate { CancelRunningAction(); };
            _toolTip.SetToolTip(_btnCancel, "Çalışan işlemi ve alt süreçleri anında durdur");
            Controls.Add(_btnCancel);

            _lblActivity = new Label
            {
                Text = "Durum kontrol ediliyor...",
                Font = _fontSmall,
                ForeColor = TextMuted,
                Location = new Point(pad, footTop + S(18)),
                Size = new Size(contentW - cancelW - S(10), S(20)),
                AutoEllipsis = true
            };
            Controls.Add(_lblActivity);

            SwitchTab(0);
        }

        private void BuildControlTab(Panel page, int w)
        {
            int gap = S(10);
            int halfW = (w - gap) / 2;
            int cardH = S(64);

            // 2x2 Durum Panelleri (Başlık Düzeni)
            _cardProtection = CreateKpiCard("Koruma ve Strateji", 0, 0, halfW, cardH, out _valProtection, out _subProtection);
            _cardDns = CreateKpiCard("Şifreli DNS (DoH)", halfW + gap, 0, w - halfW - gap, cardH, out _valDns, out _subDns);
            _cardDriver = CreateKpiCard("Sürücü ve Süreç", 0, cardH + S(8), halfW, cardH, out _valDriver, out _subDriver);
            _cardNetSync = CreateKpiCard("Ağ Takibi ve Çakışma", halfW + gap, cardH + S(8), w - halfW - gap, cardH, out _valNetSync, out _subNetSync);

            page.Controls.Add(_cardProtection);
            page.Controls.Add(_cardDns);
            page.Controls.Add(_cardDriver);
            page.Controls.Add(_cardNetSync);

            // Primary Action Row
            int y = (cardH * 2) + S(20);
            int primaryH = S(42);
            int sideBtnW = S(124);

            _btnPrimary = CreateButton("Durum kontrol ediliyor...", 0, y, w, primaryH, BtnBg, BtnHover, TextPrimary);
            _btnPrimary.Font = _fontButtonBold;
            _btnPrimary.Click += BtnPrimary_Click;
            page.Controls.Add(_btnPrimary);

            _btnRestart = CreateButton("Yeniden Başlat", 0, y, sideBtnW, primaryH, BtnBg, BtnHover, TextPrimary);
            _btnRestart.Visible = false;
            _btnRestart.Click += delegate { RunManagerAction("Restart", "", "", "", "", "", false); };
            _toolTip.SetToolTip(_btnRestart, "Zapret2 servisini güncel ayarlar ve hariç tutma listesiyle yeniden başlatır");
            page.Controls.Add(_btnRestart);

            _btnReinstall = CreateButton("Yeniden Kur", w - sideBtnW, y, sideBtnW, primaryH, BtnBg, BtnHover, TextPrimary);
            _btnReinstall.Visible = false;
            _btnReinstall.Click += delegate { RunManagerAction("Install", "", "", "", "", "", false); };
            _toolTip.SetToolTip(_btnReinstall, "Tüm yöntemleri baştan tarayarak en uygun stratejiyle yeniden kurar");
            page.Controls.Add(_btnReinstall);

            // Strategy Selector Section
            y += primaryH + S(16);
            page.Controls.Add(CreateSectionLabel("DPI Bypass Stratejisi", 0, y));

            y += S(18);
            int applyW = S(100);
            int benchW = S(136);
            int cmbW = w - applyW - benchW - (gap * 2);

            _cmbStrategy = new ComboBox
            {
                Location = new Point(0, y + S(2)),
                Size = new Size(cmbW, S(34)),
                DropDownStyle = ComboBoxStyle.DropDownList,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = S(26),
                BackColor = InputBg,
                ForeColor = TextPrimary,
                Font = _fontRegular,
                FlatStyle = FlatStyle.Flat
            };
            _cmbStrategy.Items.AddRange(StrategyItems);
            _cmbStrategy.SelectedIndex = 0;
            _cmbStrategy.DrawItem += CmbStrategy_DrawItem;
            page.Controls.Add(_cmbStrategy);

            _btnApplyStrategy = CreateButton("Uygula", cmbW + gap, y, applyW, S(34), Color.FromArgb(62, 54, 42), AccentBlueHover, TextPrimary);
            _btnApplyStrategy.BorderCol = AccentBlue;
            _btnApplyStrategy.Font = _fontSmallBold;
            _btnApplyStrategy.Click += BtnApplyStrategy_Click;
            _toolTip.SetToolTip(_btnApplyStrategy, "Seçili stratejiyi anında uygular ve doğrular");
            page.Controls.Add(_btnApplyStrategy);

            _btnBenchmark = CreateButton("Kıyasla (Benchmark)", cmbW + gap + applyW + gap, y, benchW, S(34), BtnBg, BtnHover, TextPrimary);
            _btnBenchmark.Font = _fontSmallBold;
            _btnBenchmark.Click += delegate
            {
                SwitchTab(3);
                RunManagerAction("Benchmark", "", "", "", "", "", false);
            };
            _toolTip.SetToolTip(_btnBenchmark, "7 stratejinin tamamını test edip en düşük gecikmeli çalışanı kurar");
            page.Controls.Add(_btnBenchmark);

            // DNS Selector Section (4 providers)
            y += S(48);
            page.Controls.Add(CreateSectionLabel("Şifreli DNS Sağlayıcısı (DoH)", 0, y));

            y += S(18);
            int dnsGap = S(8);
            int dnsW = (w - (dnsGap * 3)) / 4;
            int dnsH = S(36);

            _btnDnsCloudflare = CreateButton("Cloudflare", 0, y, dnsW, dnsH, BtnBg, BtnHover, TextPrimary);
            _btnDnsCloudflare.Click += delegate { RunManagerAction("SetDns", "Cloudflare", "", "", "", "", false); };
            _toolTip.SetToolTip(_btnDnsCloudflare, "Cloudflare 1.1.1.1 / 1.0.0.1 — En hızlı genel DoH");
            page.Controls.Add(_btnDnsCloudflare);

            _btnDnsGoogle = CreateButton("Google", dnsW + dnsGap, y, dnsW, dnsH, BtnBg, BtnHover, TextPrimary);
            _btnDnsGoogle.Click += delegate { RunManagerAction("SetDns", "Google", "", "", "", "", false); };
            _toolTip.SetToolTip(_btnDnsGoogle, "Google 8.8.8.8 / 8.8.4.4 — Yüksek uyumluluk");
            page.Controls.Add(_btnDnsGoogle);

            _btnDnsQuad9 = CreateButton("Quad9", (dnsW + dnsGap) * 2, y, dnsW, dnsH, BtnBg, BtnHover, TextPrimary);
            _btnDnsQuad9.Click += delegate { RunManagerAction("SetDns", "Quad9", "", "", "", "", false); };
            _toolTip.SetToolTip(_btnDnsQuad9, "Quad9 9.9.9.9 — Zararlı yazılım korumalı DoH");
            page.Controls.Add(_btnDnsQuad9);

            _btnDnsAdGuard = CreateButton("AdGuard", (dnsW + dnsGap) * 3, y, w - ((dnsW + dnsGap) * 3), dnsH, BtnBg, BtnHover, TextPrimary);
            _btnDnsAdGuard.Click += delegate { RunManagerAction("SetDns", "AdGuard", "", "", "", "", false); };
            _toolTip.SetToolTip(_btnDnsAdGuard, "AdGuard 94.140.14.14 — Reklam ve takip engelleyici DoH");
            page.Controls.Add(_btnDnsAdGuard);

            // Toggles Card (2x2)
            y += dnsH + S(16);
            page.Controls.Add(CreateSectionLabel("Otomasyon ve Gelişmiş Seçenekler", 0, y));

            y += S(18);
            int togCardH = S(84);
            Panel togCard = new Panel
            {
                Location = new Point(0, y),
                Size = new Size(w, togCardH),
                BackColor = BgDark
            };
            togCard.Paint += SimpleCard_Paint;
            page.Controls.Add(togCard);

            int colW = (w - S(36)) / 2;
            _swNetSync = AddToggleRow(togCard, "Ağ Değişiminde Otomatik DNS", S(14), S(11), colW,
                "Yeni bir Wi-Fi ağına geçince seçili şifreli DNS'i otomatik yeniler",
                delegate { RunManagerAction("ToggleNetSync", "", "", "", "", "", false); });

            _swIpv6 = AddToggleRow(togCard, "IPv6 DPI Filtreleme", S(22) + colW, S(11), colW,
                "IPv6 destekleyen ISS'lerde --wf-l3=ipv4,ipv6 filtresini etkinleştirir",
                delegate { RunManagerAction("SetOption", "", "", "", "Ipv6Filter", _ipv6Filter ? "false" : "true", false); });

            _swQuic = AddToggleRow(togCard, "QUIC (UDP 443) Bypass", S(14), S(47), colW,
                "HTTP/3 / QUIC trafiği için fake UDP desync (sorunlu ağlarda kapatılabilir)",
                delegate { RunManagerAction("SetOption", "", "", "", "QuicBypass", _quicBypass ? "false" : "true", false); });

            Label lblSilentNote = new Label
            {
                Text = "Arka planda servis olarak sessiz çalışır",
                Font = _fontSmall,
                ForeColor = TextMuted,
                BackColor = CardBg,
                Location = new Point(S(22) + colW, S(50)),
                Size = new Size(colW, S(18)),
                AutoEllipsis = true
            };
            togCard.Controls.Add(lblSilentNote);

            // Bottom Tool Row
            y += togCardH + S(14);
            int toolW = (w - (dnsGap * 2)) / 3;
            int toolH = S(36);

            _btnQuickDiag = CreateButton("Bağlantı Testi", 0, y, toolW, toolH, BtnBg, BtnHover, TextPrimary);
            _btnQuickDiag.Click += delegate
            {
                SwitchTab(1);
                RunManagerAction("Diagnose", "", "", "", "", "", false);
            };
            _toolTip.SetToolTip(_btnQuickDiag, "Kapsamlı bağlantı, DNS ve sistem teşhisini başlatır (Ctrl+T)");
            page.Controls.Add(_btnQuickDiag);

            _btnExclusion = CreateButton("Defender İstisnası", toolW + dnsGap, y, toolW, toolH, BtnBg, BtnHover, TextPrimary);
            _btnExclusion.Click += delegate { RunManagerAction("AddExclusion", "", "", "", "", "", false); };
            _toolTip.SetToolTip(_btnExclusion, "Klasörü Windows Defender istisnalarına ekleyerek WinDivert engellemesini önler");
            page.Controls.Add(_btnExclusion);

            _btnUninstall = CreateButton("Servisi Kaldır", (toolW + dnsGap) * 2, y, w - ((toolW + dnsGap) * 2), toolH, AccentRedBg, AccentRedHover, Color.FromArgb(254, 202, 202));
            _btnUninstall.BorderCol = Color.FromArgb(127, 29, 29);
            _btnUninstall.Click += BtnUninstall_Click;
            _toolTip.SetToolTip(_btnUninstall, "Zapret2 servisini ve zamanlanmış görevi kaldırır, DNS ayarlarını DHCP'ye sıfırlar");
            page.Controls.Add(_btnUninstall);
        }

        private void BuildDiagnoseTab(Panel page, int w, int h)
        {
            int gap = S(8);
            int topH = S(34);
            int runW = S(156);
            int probeW = S(86);
            int urlW = w - runW - probeW - (gap * 2);

            _btnRunDiag = CreateButton("Tam Bağlantı Testi", 0, 0, runW, topH, AccentGreen, AccentGreenHover, Color.FromArgb(11, 15, 25));
            _btnRunDiag.BorderCol = AccentGreen;
            _btnRunDiag.Font = _fontSmallBold;
            _btnRunDiag.Click += delegate { RunManagerAction("Diagnose", "", "", "", "", "", false); };
            page.Controls.Add(_btnRunDiag);

            _txtCustomUrl = new TextBox
            {
                Location = new Point(runW + gap, S(5)),
                Size = new Size(urlW, S(26)),
                BackColor = InputBg,
                ForeColor = TextPrimary,
                BorderStyle = BorderStyle.FixedSingle,
                Font = _fontRegular
            };
            SetCueBanner(_txtCustomUrl, "Özel site test et (örn: reddit.com)...");
            _txtCustomUrl.KeyDown += delegate(object s, KeyEventArgs ev)
            {
                if (ev.KeyCode == Keys.Enter)
                {
                    ev.SuppressKeyPress = true;
                    ProbeCustomUrl();
                }
            };
            _toolTip.SetToolTip(_txtCustomUrl, "Test etmek istediğiniz herhangi bir domain veya URL yazın ve Enter'a basın");
            page.Controls.Add(_txtCustomUrl);

            _btnProbeCustom = CreateButton("Test Et", runW + gap + urlW + gap, 0, probeW, topH, BtnBg, BtnHover, TextPrimary);
            _btnProbeCustom.Font = _fontSmallBold;
            _btnProbeCustom.Click += delegate { ProbeCustomUrl(); };
            page.Controls.Add(_btnProbeCustom);

            // Probe Results Table (OwnerDraw Dark ListView)
            int lvTop = topH + S(10);
            int lvH = S(186);
            _lvProbes = new ListView
            {
                Location = new Point(0, lvTop),
                Size = new Size(w, lvH),
                View = View.Details,
                FullRowSelect = true,
                GridLines = false,
                OwnerDraw = true,
                BackColor = SurfaceBg,
                ForeColor = TextPrimary,
                BorderStyle = BorderStyle.FixedSingle,
                Font = _fontSmall,
                HeaderStyle = ColumnHeaderStyle.Nonclickable
            };
            _lvProbes.Columns.Add("Hedef", S(84));
            _lvProbes.Columns.Add("Durum", S(62));
            _lvProbes.Columns.Add("HTTP", S(48));
            _lvProbes.Columns.Add("DNS", S(56));
            _lvProbes.Columns.Add("TLS", S(56));
            _lvProbes.Columns.Add("Toplam", S(64));
            _lvProbes.Columns.Add("Teşhis / IP", w - S(84 + 62 + 48 + 56 + 56 + 64) - 4);
            _lvProbes.DrawColumnHeader += LvProbes_DrawColumnHeader;
            _lvProbes.DrawSubItem += LvProbes_DrawSubItem;
            _lvProbes.DoubleClick += delegate
            {
                if (_lvProbes.SelectedItems.Count == 0) return;
                ListViewItem it = _lvProbes.SelectedItems[0];
                string line = string.Format("{0} | {1} | HTTP {2} | DNS {3} | TLS {4} | Toplam {5} | {6}",
                    it.SubItems[0].Text, it.SubItems[1].Text, it.SubItems[2].Text,
                    it.SubItems[3].Text, it.SubItems[4].Text, it.SubItems[5].Text, it.SubItems[6].Text);
                Clipboard.SetText(line);
                _lblActivity.Text = "Test satırı panoya kopyalandı: " + it.SubItems[0].Text;
            };
            page.Controls.Add(_lvProbes);

            // System Snapshot Box
            int sysLblTop = lvTop + lvH + S(10);
            page.Controls.Add(CreateSectionLabel("Sistem, Servis ve Çakışma Özeti", 0, sysLblTop));

            int sysTop = sysLblTop + S(18);
            int btnRowH = S(34);
            int sysH = h - sysTop - btnRowH - S(12);

            _txtSysInfo = new TextBox
            {
                Location = new Point(0, sysTop),
                Size = new Size(w, Math.Max(S(100), sysH)),
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = LogBg,
                ForeColor = TextSecondary,
                BorderStyle = BorderStyle.FixedSingle,
                Font = _fontMono,
                Text = "Detaylı sistem telemetrisi için 'Tam Bağlantı Testi' butonuna basın."
            };
            page.Controls.Add(_txtSysInfo);

            // Debug Actions Row
            int dy = h - btnRowH;
            int dGap = S(6);
            int bw = (w - (dGap * 4)) / 5;

            _btnFlushDns = CreateButton("DNS Temizle", 0, dy, bw, btnRowH, BtnBg, BtnHover, TextPrimary);
            _btnFlushDns.Font = _fontSmall;
            _btnFlushDns.Click += delegate { RunManagerAction("FlushDns", "", "", "", "", "", false); };
            _toolTip.SetToolTip(_btnFlushDns, "Windows DNS önbelleğini (ipconfig /flushdns) temizler");
            page.Controls.Add(_btnFlushDns);

            _btnResetWinDivert = CreateButton("WinDivert Sıfırla", bw + dGap, dy, bw, btnRowH, BtnBg, BtnHover, AccentAmber);
            _btnResetWinDivert.Font = _fontSmall;
            _btnResetWinDivert.Click += delegate { RunManagerAction("ResetWinDivert", "", "", "", "", "", false); };
            _toolTip.SetToolTip(_btnResetWinDivert, "Takılan WinDivert çekirdek sürücüsünü temizce sıfırlar ve servisi yeniden açar");
            page.Controls.Add(_btnResetWinDivert);

            _btnExportReport = CreateButton("Rapor Kaydet", (bw + dGap) * 2, dy, bw, btnRowH, BtnBg, BtnHover, TextPrimary);
            _btnExportReport.Font = _fontSmall;
            _btnExportReport.Click += delegate { RunManagerAction("ExportReport", "", "", "", "", "", false); };
            _toolTip.SetToolTip(_btnExportReport, "Tam debug raporunu logs/ klasörüne metin dosyası olarak kaydeder");
            page.Controls.Add(_btnExportReport);

            _btnCopySys = CreateButton("Özeti Kopyala", (bw + dGap) * 3, dy, bw, btnRowH, BtnBg, BtnHover, TextPrimary);
            _btnCopySys.Font = _fontSmall;
            _btnCopySys.Click += CopyDiagnoseSummary;
            _toolTip.SetToolTip(_btnCopySys, "Tablo ve sistem telemetrisini panoya kopyalar");
            page.Controls.Add(_btnCopySys);

            _btnOpenLogsDiag = CreateButton("Log Klasörü", (bw + dGap) * 4, dy, w - ((bw + dGap) * 4), btnRowH, BtnBg, BtnHover, TextPrimary);
            _btnOpenLogsDiag.Font = _fontSmall;
            _btnOpenLogsDiag.Click += delegate { OpenLogsFolder(); };
            page.Controls.Add(_btnOpenLogsDiag);
        }

        private void BuildExcludeTab(Panel page, int w, int h)
        {
            int gap = S(8);

            // Search + Counter Row
            int countW = S(130);
            _txtExcludeSearch = new TextBox
            {
                Location = new Point(0, S(3)),
                Size = new Size(w - countW - gap, S(26)),
                BackColor = InputBg,
                ForeColor = TextPrimary,
                BorderStyle = BorderStyle.FixedSingle,
                Font = _fontRegular
            };
            SetCueBanner(_txtExcludeSearch, "Hariç tutulan domainler içinde ara...");
            _txtExcludeSearch.TextChanged += delegate { RefreshExcludeListView(); };
            _toolTip.SetToolTip(_txtExcludeSearch, "Hariç tutulan domainler içinde ara (splitwire-exclude.txt)");
            page.Controls.Add(_txtExcludeSearch);

            _lblExcludeCount = new Label
            {
                Text = "0 domain",
                Font = _fontSmallBold,
                ForeColor = TextMuted,
                Location = new Point(w - countW, S(6)),
                Size = new Size(countW, S(20)),
                TextAlign = ContentAlignment.MiddleRight
            };
            page.Controls.Add(_lblExcludeCount);

            // Add Domain Row
            int addY = S(38);
            int addBtnW = S(110);
            _txtExcludeAdd = new TextBox
            {
                Location = new Point(0, addY + S(3)),
                Size = new Size(w - addBtnW - gap, S(26)),
                BackColor = InputBg,
                ForeColor = TextPrimary,
                BorderStyle = BorderStyle.FixedSingle,
                Font = _fontRegular
            };
            SetCueBanner(_txtExcludeAdd, "Yeni domain ekle (örn: bankam.com.tr veya https://site.com)...");
            _txtExcludeAdd.KeyDown += delegate(object s, KeyEventArgs ev)
            {
                if (ev.KeyCode == Keys.Enter)
                {
                    ev.SuppressKeyPress = true;
                    AddExcludeDomain();
                }
            };
            _toolTip.SetToolTip(_txtExcludeAdd, "DPI bypass dışında bırakılacak domain yazın (örn: bankam.com.tr) ve Enter'a basın");
            page.Controls.Add(_txtExcludeAdd);

            _btnExcludeAdd = CreateButton("+ Domain Ekle", w - addBtnW, addY, addBtnW, S(30), Color.FromArgb(62, 54, 42), AccentBlueHover, TextPrimary);
            _btnExcludeAdd.BorderCol = AccentBlue;
            _btnExcludeAdd.Font = _fontSmallBold;
            _btnExcludeAdd.Click += delegate { AddExcludeDomain(); };
            page.Controls.Add(_btnExcludeAdd);

            // Domain List
            int listTop = addY + S(38);
            int botH = S(36);
            int listH = h - listTop - botH - S(12);

            _lstExcludes = new ListBox
            {
                Location = new Point(0, listTop),
                Size = new Size(w, Math.Max(S(140), listH)),
                BackColor = SurfaceBg,
                ForeColor = TextPrimary,
                BorderStyle = BorderStyle.FixedSingle,
                Font = _fontMono,
                SelectionMode = SelectionMode.MultiExtended,
                IntegralHeight = false
            };
            _lstExcludes.KeyDown += delegate(object s, KeyEventArgs ev)
            {
                if (ev.KeyCode == Keys.Delete) { RemoveSelectedExcludes(); }
            };
            page.Controls.Add(_lstExcludes);

            // Bottom Action Row
            int by = h - botH;
            int rmW = S(110);
            int rlW = S(104);
            int svW = S(104);
            int srW = w - rmW - rlW - svW - (gap * 3);

            _btnExcludeRemove = CreateButton("Seçiliyi Sil", 0, by, rmW, botH, AccentRedBg, AccentRedHover, Color.FromArgb(254, 202, 202));
            _btnExcludeRemove.BorderCol = Color.FromArgb(127, 29, 29);
            _btnExcludeRemove.Font = _fontSmallBold;
            _btnExcludeRemove.Click += delegate { RemoveSelectedExcludes(); };
            page.Controls.Add(_btnExcludeRemove);

            _btnExcludeReload = CreateButton("Yeniden Yükle", rmW + gap, by, rlW, botH, BtnBg, BtnHover, TextPrimary);
            _btnExcludeReload.Font = _fontSmall;
            _btnExcludeReload.Click += delegate { LoadExcludeList(); _lblActivity.Text = "Hariç tutma listesi diskten yenilendi."; };
            page.Controls.Add(_btnExcludeReload);

            _btnExcludeSave = CreateButton("Kaydet", rmW + gap + rlW + gap, by, svW, botH, BtnBg, BtnHover, TextPrimary);
            _btnExcludeSave.Font = _fontSmallBold;
            _btnExcludeSave.Click += delegate { SaveExcludeList(false); };
            page.Controls.Add(_btnExcludeSave);

            _btnExcludeSaveRestart = CreateButton("Kaydet ve Servisi Yeniden Başlat", rmW + gap + rlW + gap + svW + gap, by, srW, botH, AccentGreen, AccentGreenHover, Color.FromArgb(18, 19, 22));
            _btnExcludeSaveRestart.BorderCol = AccentGreen;
            _btnExcludeSaveRestart.Font = _fontSmallBold;
            _btnExcludeSaveRestart.Click += delegate { SaveExcludeList(true); };
            page.Controls.Add(_btnExcludeSaveRestart);
        }

        private void BuildLogTab(Panel page, int w, int h)
        {
            int gap = S(8);
            int barH = S(32);
            int bw = (w - (gap * 3)) / 4;

            _btnLogClear = CreateButton("Ekranı Temizle", 0, 0, bw, barH, BtnBg, BtnHover, TextPrimary);
            _btnLogClear.Font = _fontSmall;
            _btnLogClear.Click += delegate { _rtbLog.Clear(); };
            page.Controls.Add(_btnLogClear);

            _btnLogCopy = CreateButton("Günlüğü Kopyala", bw + gap, 0, bw, barH, BtnBg, BtnHover, TextPrimary);
            _btnLogCopy.Font = _fontSmall;
            _btnLogCopy.Click += delegate
            {
                if (!string.IsNullOrEmpty(_rtbLog.Text))
                {
                    Clipboard.SetText(_rtbLog.Text);
                    _lblActivity.Text = "Günlük çıktısı panoya kopyalandı.";
                }
            };
            page.Controls.Add(_btnLogCopy);

            _btnLogOpenFile = CreateButton("Kalıcı Logu Aç", (bw + gap) * 2, 0, bw, barH, BtnBg, BtnHover, TextPrimary);
            _btnLogOpenFile.Font = _fontSmall;
            _btnLogOpenFile.Click += delegate { OpenLogFile(); };
            page.Controls.Add(_btnLogOpenFile);

            _btnLogOpenDir = CreateButton("Log Klasörü", (bw + gap) * 3, 0, w - ((bw + gap) * 3), barH, BtnBg, BtnHover, TextPrimary);
            _btnLogOpenDir.Font = _fontSmall;
            _btnLogOpenDir.Click += delegate { OpenLogsFolder(); };
            page.Controls.Add(_btnLogOpenDir);

            _rtbLog = new RichTextBox
            {
                Location = new Point(0, barH + S(10)),
                Size = new Size(w, h - barH - S(10)),
                ReadOnly = true,
                BackColor = LogBg,
                ForeColor = TextSecondary,
                BorderStyle = BorderStyle.FixedSingle,
                Font = _fontMono,
                WordWrap = true,
                DetectUrls = false
            };
            page.Controls.Add(_rtbLog);
        }

        private Panel CreateKpiCard(string title, int x, int y, int w, int h, out Label lblVal, out Label lblSub)
        {
            Panel card = new Panel
            {
                Location = new Point(x, y),
                Size = new Size(w, h),
                BackColor = BgDark
            };
            card.Paint += SimpleCard_Paint;

            Label lblTitle = new Label
            {
                Text = title,
                Font = _fontSection,
                ForeColor = TextMuted,
                BackColor = CardBg,
                Location = new Point(S(14), S(9)),
                Size = new Size(w - S(28), S(14)),
                AutoEllipsis = true,
                UseMnemonic = false
            };
            card.Controls.Add(lblTitle);

            lblVal = new Label
            {
                Text = "...",
                Font = _fontKpi,
                ForeColor = TextPrimary,
                BackColor = CardBg,
                Location = new Point(S(13), S(24)),
                Size = new Size(w - S(26), S(21)),
                AutoEllipsis = true
            };
            card.Controls.Add(lblVal);

            lblSub = new Label
            {
                Text = "",
                Font = _fontSmall,
                ForeColor = TextMuted,
                BackColor = CardBg,
                Location = new Point(S(14), S(45)),
                Size = new Size(w - S(28), S(15)),
                AutoEllipsis = true
            };
            card.Controls.Add(lblSub);

            return card;
        }

        private ToggleSwitchControl AddToggleRow(Panel card, string title, int x, int y, int width, string tip, EventHandler onToggle)
        {
            int swW = S(40);
            int swH = S(22);

            Label lbl = new Label
            {
                Text = title,
                Font = _fontSmall,
                ForeColor = TextSecondary,
                BackColor = CardBg,
                Location = new Point(x, y + S(3)),
                Size = new Size(width - swW - S(8), S(18)),
                AutoEllipsis = true
            };
            _toolTip.SetToolTip(lbl, tip);
            card.Controls.Add(lbl);

            ToggleSwitchControl sw = new ToggleSwitchControl
            {
                Location = new Point(x + width - swW, y),
                Size = new Size(swW, swH)
            };
            sw.Toggled += onToggle;
            _toolTip.SetToolTip(sw, tip);
            card.Controls.Add(sw);
            return sw;
        }

        private static void SetCueBanner(TextBox box, string placeholder)
        {
            if (box == null) return;
            box.Tag = placeholder;
            box.Text = placeholder;
            box.ForeColor = TextMuted;

            box.GotFocus += delegate
            {
                if (box.ForeColor == TextMuted && box.Text == placeholder)
                {
                    box.Text = "";
                    box.ForeColor = TextPrimary;
                }
            };
            box.LostFocus += delegate
            {
                if (string.IsNullOrWhiteSpace(box.Text))
                {
                    box.Text = placeholder;
                    box.ForeColor = TextMuted;
                }
            };
        }

        private static string GetInputValue(TextBox box)
        {
            if (box == null) return "";
            string ph = box.Tag as string;
            if (box.ForeColor == TextMuted && ph != null && box.Text == ph) return "";
            return (box.Text ?? "").Trim();
        }

        private Label CreateSectionLabel(string text, int x, int y)
        {
            return new Label
            {
                Text = text,
                Font = _fontSection,
                ForeColor = TextMuted,
                Location = new Point(x, y),
                AutoSize = true,
                UseMnemonic = false
            };
        }

        private ModernButton CreateButton(string text, int x, int y, int w, int h, Color bg, Color hover, Color fg)
        {
            return new ModernButton
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(w, h),
                NormalBg = bg,
                HoverBg = hover,
                DownBg = BtnDown,
                BorderCol = CardBorder,
                ForeColor = fg,
                Font = _fontRegular,
                CornerRadius = S(3)
            };
        }

        private void SwitchTab(int index)
        {
            if (index < 0 || index >= _tabPages.Length) return;
            _activeTab = index;
            for (int i = 0; i < _tabPages.Length; i++)
            {
                _tabPages[i].Visible = (i == index);
                ModernButton nb = _navButtons[i];
                if (i == index)
                {
                    nb.NormalBg = CardBg;
                    nb.HoverBg = CardBg;
                    nb.BorderCol = AccentBlue;
                    nb.ForeColor = TextPrimary;
                    nb.IsActive = true;
                }
                else
                {
                    nb.NormalBg = SurfaceBg;
                    nb.HoverBg = BtnBg;
                    nb.BorderCol = SurfaceBg;
                    nb.ForeColor = TextMuted;
                    nb.IsActive = false;
                }
                nb.Invalidate();
            }
        }

        // ==================== CUSTOM PAINT ====================

        private void HeaderIcon_Paint(object sender, PaintEventArgs e)
        {
            if (Icon == null) return;
            e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            e.Graphics.DrawIcon(Icon, new Rectangle(0, 0, _headerIconBox.Width, _headerIconBox.Height));
        }

        private void SimpleCard_Paint(object sender, PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Panel p = (Panel)sender;
            Rectangle outer = new Rectangle(0, 0, p.Width - 1, p.Height - 1);
            Rectangle inner = new Rectangle(S(3), S(3), p.Width - 1 - S(6), p.Height - 1 - S(6));
            using (GraphicsPath path = RoundedRect(outer, S(3)))
            using (SolidBrush bg = new SolidBrush(CardBg))
            using (Pen border = new Pen(CardBorder, 1))
            using (Pen innerBorder = new Pen(DividerColor, 1))
            {
                e.Graphics.FillPath(bg, path);
                e.Graphics.DrawPath(border, path);
                if (inner.Width > 8 && inner.Height > 8)
                {
                    e.Graphics.DrawRectangle(innerBorder, inner);
                }
            }
        }

        private void NavBar_Paint(object sender, PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Panel p = (Panel)sender;
            Rectangle rect = new Rectangle(0, 0, p.Width - 1, p.Height - 1);
            using (GraphicsPath path = RoundedRect(rect, S(3)))
            using (SolidBrush bg = new SolidBrush(SurfaceBg))
            using (Pen border = new Pen(CardBorder, 1))
            {
                e.Graphics.FillPath(bg, path);
                e.Graphics.DrawPath(border, path);
            }
        }

        private void StatusPill_Paint(object sender, PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle rect = new Rectangle(0, 0, _statusPill.Width - 1, _statusPill.Height - 1);
            int radius = S(3);

            using (GraphicsPath path = RoundedRect(rect, radius))
            using (SolidBrush bg = new SolidBrush(Color.FromArgb(30, _pillColor)))
            using (Pen border = new Pen(Color.FromArgb(110, _pillColor), 1))
            {
                e.Graphics.FillPath(bg, path);
                e.Graphics.DrawPath(border, path);
            }

            int dotSize = S(8);
            int dotX = S(12);
            int dotY = (_statusPill.Height - dotSize) / 2;
            using (SolidBrush dot = new SolidBrush(_pillColor))
            {
                e.Graphics.FillEllipse(dot, dotX, dotY, dotSize, dotSize);
            }

            Rectangle textRect = new Rectangle(dotX + dotSize + S(4), 0, _statusPill.Width - (dotX + dotSize + S(10)), _statusPill.Height);
            TextRenderer.DrawText(e.Graphics, _pillText, _fontSmallBold, textRect, _pillColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }

        private void CmbStrategy_DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            Color bg = selected ? Color.FromArgb(62, 54, 42) : InputBg;
            Color fg = selected ? TextPrimary : TextSecondary;

            using (SolidBrush br = new SolidBrush(bg))
            {
                e.Graphics.FillRectangle(br, e.Bounds);
            }

            string text = _cmbStrategy.Items[e.Index].ToString();
            Rectangle tr = new Rectangle(e.Bounds.X + S(6), e.Bounds.Y, e.Bounds.Width - S(10), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, text, _fontSmall, tr, fg, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }

        private void LvProbes_DrawColumnHeader(object sender, DrawListViewColumnHeaderEventArgs e)
        {
            using (SolidBrush bg = new SolidBrush(CardBg))
            using (Pen line = new Pen(CardBorder))
            {
                e.Graphics.FillRectangle(bg, e.Bounds);
                e.Graphics.DrawLine(line, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
            }
            Rectangle tr = new Rectangle(e.Bounds.X + S(6), e.Bounds.Y, e.Bounds.Width - S(8), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, e.Header.Text, _fontSmallBold, tr, TextMuted, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }

        private void LvProbes_DrawSubItem(object sender, DrawListViewSubItemEventArgs e)
        {
            bool even = (e.ItemIndex % 2 == 0);
            Color rowBg = e.Item.Selected ? Color.FromArgb(30, 48, 82) : (even ? SurfaceBg : Color.FromArgb(15, 21, 35));
            using (SolidBrush bg = new SolidBrush(rowBg))
            {
                e.Graphics.FillRectangle(bg, e.Bounds);
            }

            Color fg = TextSecondary;
            Font font = _fontSmall;
            if (e.ColumnIndex == 0)
            {
                fg = TextPrimary;
                font = _fontSmallBold;
            }
            else if (e.ColumnIndex == 1)
            {
                bool ok = e.SubItem.Text == "AÇIK";
                fg = ok ? AccentGreen : AccentRed;
                font = _fontSmallBold;
            }
            else if (e.ColumnIndex == 5)
            {
                fg = TextPrimary;
            }

            Rectangle tr = new Rectangle(e.Bounds.X + S(6), e.Bounds.Y, e.Bounds.Width - S(8), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, e.SubItem.Text, font, tr, fg, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }

        internal static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        {
            int r = Math.Max(1, radius);
            int d = r * 2;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        // ==================== MONITORING ====================

        private void BringExistingToFront()
        {
            if (!Visible) Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
            BringToFront();
            RefreshStatusAsync();
        }

        private void InitMonitoring()
        {
            _pollTimer = new System.Windows.Forms.Timer { Interval = 5000 };
            _pollTimer.Tick += delegate
            {
                if (!_isBusy) RefreshStatusAsync();
            };
            _pollTimer.Start();

            _netDebounceTimer = new System.Windows.Forms.Timer { Interval = 1500 };
            _netDebounceTimer.Tick += delegate
            {
                _netDebounceTimer.Stop();
                if (!_isBusy) RefreshStatusAsync();
            };

            NetworkChange.NetworkAddressChanged += OnNetworkChanged;
            NetworkChange.NetworkAvailabilityChanged += OnNetworkAvailabilityChanged;
        }

        private void OnNetworkChanged(object sender, EventArgs e)
        {
            TriggerNetworkDebounce();
        }

        private void OnNetworkAvailabilityChanged(object sender, NetworkAvailabilityEventArgs e)
        {
            TriggerNetworkDebounce();
        }

        private void TriggerNetworkDebounce()
        {
            if (IsDisposed || !IsHandleCreated) return;
            try
            {
                BeginInvoke(new Action(delegate
                {
                    if (IsDisposed || _netDebounceTimer == null) return;
                    _netDebounceTimer.Stop();
                    _netDebounceTimer.Start();
                }));
            }
            catch { }
        }

        // ==================== STATUS & CONFIG ====================

        private void RefreshStatusAsync()
        {
            if (_refreshInFlight) return;
            _refreshInFlight = true;

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    string dnsConfig, strategy;
                    bool ipv6, quic;
                    ReadConfig(out dnsConfig, out strategy, out ipv6, out quic);

                    string svcState = ReadServiceStatus("zapret2");
                    string wdState = ReadServiceStatus("WinDivert");
                    string procSum = ReadWinwsProcessSummary();
                    bool netSync = File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), @"System32\Tasks\Zapret2-NetSync"));
                    string dnsLabel = GetActivePhysicalDnsLabel(dnsConfig);
                    string conflict = DetectQuickConflicts();

                    if (IsDisposed || !IsHandleCreated) return;
                    BeginInvoke(new Action(delegate
                    {
                        if (IsDisposed) return;
                        _activeDnsConfig = dnsConfig;
                        _activeStrategy = strategy;
                        _ipv6Filter = ipv6;
                        _quicBypass = quic;
                        _serviceState = svcState;
                        _winDivertState = wdState;
                        _procSummary = procSum;
                        _netSyncEnabled = netSync;
                        _dnsLabel = dnsLabel;
                        _conflictLabel = conflict;
                        ApplyStatusToUi();
                        if (!_isBusy && (_lblActivity.Text == "Durum kontrol ediliyor..." || _lblActivity.Text == "Durum yenileniyor..."))
                        {
                            _lblActivity.Text = "Hazır.";
                        }
                    }));
                }
                catch { }
                finally
                {
                    _refreshInFlight = false;
                }
            });
        }

        private void ApplyStatusToUi()
        {
            int w = _tabPages[0].Width;
            int splitGap = S(8);
            int sideBtnW = S(118);

            if (_isBusy)
            {
                _pillText = "İŞLEMDE";
                _pillColor = AccentBlue;
            }
            else if (_serviceState == "RUNNING")
            {
                _pillText = "AKTİF";
                _pillColor = AccentGreen;
                _valProtection.Text = "Koruma Aktif";
                _valProtection.ForeColor = AccentGreen;
                _subProtection.Text = string.IsNullOrEmpty(_activeStrategy) ? "Strateji: Varsayılan" : "Strateji: " + _activeStrategy;

                _btnPrimary.Text = "Duraklat (Otel / Kafe Wi-Fi)";
                _btnPrimary.NormalBg = AccentAmber;
                _btnPrimary.HoverBg = AccentAmberHover;
                _btnPrimary.BorderCol = AccentAmber;
                _btnPrimary.ForeColor = Color.FromArgb(15, 23, 42);
                _btnPrimary.Width = w - (sideBtnW * 2) - (splitGap * 2);

                _btnRestart.Left = _btnPrimary.Right + splitGap;
                _btnRestart.Width = sideBtnW;
                _btnRestart.Visible = true;
                _btnReinstall.Left = _btnRestart.Right + splitGap;
                _btnReinstall.Width = w - _btnReinstall.Left;
                _btnReinstall.Visible = true;
            }
            else if (_serviceState == "STOPPED")
            {
                _pillText = "DURAKLATILDI";
                _pillColor = AccentAmber;
                _valProtection.Text = "Duraklatıldı";
                _valProtection.ForeColor = AccentAmber;
                _subProtection.Text = string.IsNullOrEmpty(_activeStrategy) ? "Servis durduruldu" : "Kayıtlı: " + _activeStrategy;

                _btnPrimary.Text = "Devam Et (Tekrar Başlat)";
                _btnPrimary.NormalBg = AccentGreen;
                _btnPrimary.HoverBg = AccentGreenHover;
                _btnPrimary.BorderCol = AccentGreen;
                _btnPrimary.ForeColor = Color.FromArgb(18, 19, 22);
                _btnPrimary.Width = w - (sideBtnW * 2) - (splitGap * 2);

                _btnRestart.Left = _btnPrimary.Right + splitGap;
                _btnRestart.Width = sideBtnW;
                _btnRestart.Visible = true;
                _btnReinstall.Left = _btnRestart.Right + splitGap;
                _btnReinstall.Width = w - _btnReinstall.Left;
                _btnReinstall.Visible = true;
            }
            else
            {
                _pillText = "KURULU DEĞİL";
                _pillColor = AccentRed;
                _valProtection.Text = "Kurulu Değil";
                _valProtection.ForeColor = AccentRed;
                _subProtection.Text = "Kur ve Başlat ile aktif edin";

                _btnPrimary.Text = "Kur ve Başlat (Otomatik En İyi Strateji)";
                _btnPrimary.NormalBg = AccentGreen;
                _btnPrimary.HoverBg = AccentGreenHover;
                _btnPrimary.BorderCol = AccentGreen;
                _btnPrimary.ForeColor = Color.FromArgb(18, 19, 22);
                _btnPrimary.Width = w;

                _btnRestart.Visible = false;
                _btnReinstall.Visible = false;
            }

            _valDns.Text = _dnsLabel;
            _valDns.ForeColor = _dnsLabel.Contains("Şifreli") ? AccentGreen : TextPrimary;
            _subDns.Text = "Kayıtlı profil: " + _activeDnsConfig + (_ipv6Filter ? " • IPv6 Açık" : " • IPv4");

            _valDriver.Text = _winDivertState == "RUNNING" ? "WinDivert Aktif" : (_winDivertState == "STOPPED" ? "WinDivert Durdu" : "Yüklü Değil");
            _valDriver.ForeColor = _winDivertState == "RUNNING" ? AccentGreen : TextMuted;
            _subDriver.Text = _procSummary;

            _valNetSync.Text = _netSyncEnabled ? "Ağ Takibi Açık" : "Ağ Takibi Kapalı";
            _valNetSync.ForeColor = _netSyncEnabled ? AccentGreen : TextMuted;
            _subNetSync.Text = _conflictLabel;
            _subNetSync.ForeColor = _conflictLabel == "Çakışma yok" ? TextMuted : AccentAmber;

            _swNetSync.Checked = _netSyncEnabled;
            _swIpv6.Checked = _ipv6Filter;
            _swQuic.Checked = _quicBypass;

            StyleDnsButton(_btnDnsCloudflare, _activeDnsConfig == "Cloudflare");
            StyleDnsButton(_btnDnsGoogle, _activeDnsConfig == "Google");
            StyleDnsButton(_btnDnsQuad9, _activeDnsConfig == "Quad9");
            StyleDnsButton(_btnDnsAdGuard, _activeDnsConfig == "AdGuard");

            if (!_cmbStrategy.DroppedDown && !string.IsNullOrEmpty(_activeStrategy))
            {
                for (int i = 0; i < StrategyItems.Length; i++)
                {
                    if (StrategyItems[i].Key == _activeStrategy)
                    {
                        if (_cmbStrategy.SelectedIndex == 0) _cmbStrategy.SelectedIndex = i;
                        break;
                    }
                }
            }

            _btnPrimary.Invalidate();
            _statusPill.Invalidate();
        }

        private void StyleDnsButton(ModernButton btn, bool active)
        {
            if (active)
            {
                btn.NormalBg = Color.FromArgb(26, 54, 118);
                btn.HoverBg = Color.FromArgb(34, 68, 146);
                btn.BorderCol = AccentBlue;
                btn.ForeColor = TextPrimary;
                btn.Font = _fontSmallBold;
                btn.ShowDot = true;
                btn.AccentDot = AccentGreen;
            }
            else
            {
                btn.NormalBg = BtnBg;
                btn.HoverBg = BtnHover;
                btn.BorderCol = CardBorder;
                btn.ForeColor = TextMuted;
                btn.Font = _fontSmall;
                btn.ShowDot = false;
            }
            btn.Invalidate();
        }

        private void ReadConfig(out string dnsConfig, out string activeStrategy, out bool ipv6, out bool quic)
        {
            dnsConfig = "Cloudflare";
            activeStrategy = "";
            ipv6 = false;
            quic = true;

            string cfgPath = Path.Combine(_binDir, "config.json");
            if (!File.Exists(cfgPath)) return;

            try
            {
                string json = File.ReadAllText(cfgPath, Encoding.UTF8);
                Match mDns = Regex.Match(json, "\"DnsProvider\"\\s*:\\s*\"([^\"]+)\"");
                if (mDns.Success)
                {
                    string v = mDns.Groups[1].Value;
                    if (v == "Cloudflare" || v == "Google" || v == "Quad9" || v == "AdGuard") dnsConfig = v;
                }
                Match mStr = Regex.Match(json, "\"ActiveStrategy\"\\s*:\\s*\"([^\"]*)\"");
                if (mStr.Success)
                {
                    string raw = mStr.Groups[1].Value;
                    activeStrategy = Regex.Replace(raw, "^Yontem\\s*(\\d+)$", "Yöntem $1");
                }
                Match mIpv6 = Regex.Match(json, "\"Ipv6Filter\"\\s*:\\s*(true|false)", RegexOptions.IgnoreCase);
                if (mIpv6.Success) ipv6 = mIpv6.Groups[1].Value.Equals("true", StringComparison.OrdinalIgnoreCase);

                Match mQuic = Regex.Match(json, "\"QuicBypass\"\\s*:\\s*(true|false)", RegexOptions.IgnoreCase);
                if (mQuic.Success) quic = mQuic.Groups[1].Value.Equals("true", StringComparison.OrdinalIgnoreCase);
            }
            catch { }
        }

        private static string ReadServiceStatus(string name)
        {
            try
            {
                using (ServiceController sc = new ServiceController(name))
                {
                    return (sc.Status == ServiceControllerStatus.Running) ? "RUNNING" : "STOPPED";
                }
            }
            catch
            {
                return "NONE";
            }
        }

        private static string ReadWinwsProcessSummary()
        {
            try
            {
                Process[] procs = Process.GetProcessesByName("winws");
                if (procs.Length == 0) return "winws.exe çalışmıyor";
                try
                {
                    Process p = procs[0];
                    double mb = Math.Round(p.WorkingSet64 / (1024.0 * 1024.0), 1);
                    string up = "";
                    try
                    {
                        TimeSpan ts = DateTime.Now - p.StartTime;
                        up = ts.TotalHours >= 1
                            ? string.Format(" • {0}sa {1}dk", (int)ts.TotalHours, ts.Minutes)
                            : string.Format(" • {0}dk {1}sn", ts.Minutes, ts.Seconds);
                    }
                    catch { }
                    return string.Format("PID {0} • {1:0.0} MB{2}", p.Id, mb, up);
                }
                finally
                {
                    foreach (Process p in procs) p.Dispose();
                }
            }
            catch
            {
                return "Okunamadı";
            }
        }

        private static string DetectQuickConflicts()
        {
            try
            {
                foreach (string name in new[] { "goodbyedpi", "warp-svc", "winws2" })
                {
                    Process[] ps = Process.GetProcessesByName(name);
                    int count = ps.Length;
                    foreach (Process p in ps) p.Dispose();
                    if (count > 0) return "Çakışma: " + name;
                }

                Process[] ww = Process.GetProcessesByName("winws");
                int wCount = ww.Length;
                foreach (Process p in ww) p.Dispose();
                if (wCount > 1) return "Uyarı: " + wCount + " winws süreci";

                using (Microsoft.Win32.RegistryKey rk = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings"))
                {
                    if (rk != null)
                    {
                        object en = rk.GetValue("ProxyEnable");
                        object srv = rk.GetValue("ProxyServer");
                        if (en != null && Convert.ToInt32(en) == 1 && srv != null && !string.IsNullOrEmpty(srv.ToString()))
                        {
                            return "Sistem Proxy aktif";
                        }
                    }
                }
            }
            catch { }
            return "Çakışma yok";
        }

        private static string GetActivePhysicalDnsLabel(string fallbackProvider)
        {
            try
            {
                bool anyAddr = false;
                string firstIp = "";
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType != NetworkInterfaceType.Ethernet &&
                        ni.NetworkInterfaceType != NetworkInterfaceType.Wireless80211) continue;
                    if (Regex.IsMatch(ni.Description, "Virtual|Hyper-V|VMware|Tailscale|TAP|TUN|Loopback|Bluetooth|Wi-Fi Direct", RegexOptions.IgnoreCase))
                        continue;

                    foreach (var addr in ni.GetIPProperties().DnsAddresses)
                    {
                        anyAddr = true;
                        string ip = addr.ToString();
                        if (string.IsNullOrEmpty(firstIp)) firstIp = ip;
                        if (ip == "1.1.1.1" || ip == "2606:4700:4700::1111") return "Cloudflare • Şifreli";
                        if (ip == "8.8.8.8" || ip == "2001:4860:4860::8888") return "Google • Şifreli";
                        if (ip == "9.9.9.9" || ip == "2620:fe::fe") return "Quad9 • Şifreli";
                        if (ip == "94.140.14.14" || ip == "2a10:50c0::ad1:ff") return "AdGuard • Şifreli";
                    }
                }
                if (!anyAddr) return fallbackProvider + " • Beklemede";
                return "Otomatik (" + firstIp + ")";
            }
            catch { }
            return "Otomatik";
        }

        // ==================== ACTIONS ====================

        private void BtnPrimary_Click(object sender, EventArgs e)
        {
            if (_serviceState == "RUNNING")
                RunManagerAction("Pause", "", "", "", "", "", false);
            else if (_serviceState == "STOPPED")
                RunManagerAction("Resume", "", "", "", "", "", false);
            else
                RunManagerAction("Install", "", "", "", "", "", false);
        }

        private void BtnApplyStrategy_Click(object sender, EventArgs e)
        {
            StrategyOption sel = _cmbStrategy.SelectedItem as StrategyOption;
            if (sel == null) return;
            if (sel.Key == "AUTO")
            {
                RunManagerAction("Install", "", "", "", "", "", false);
            }
            else
            {
                RunManagerAction("ApplyStrategy", "", sel.Key, "", "", "", false);
            }
        }

        private void BtnUninstall_Click(object sender, EventArgs e)
        {
            DialogResult res = MessageBox.Show(
                "Zapret2 servisi ve ağ takibi görevi kaldırılacak, DNS ayarları varsayılana (DHCP) döndürülecek. Devam edilsin mi?",
                "Kaldırma Onayı",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (res == DialogResult.Yes)
            {
                RunManagerAction("Uninstall", "", "", "", "", "", false);
            }
        }

        private void ProbeCustomUrl()
        {
            string url = GetInputValue(_txtCustomUrl);
            if (string.IsNullOrEmpty(url))
            {
                _lblActivity.Text = "Test için bir domain veya URL girin.";
                return;
            }
            RunManagerAction("ProbeUrl", "", "", url, "", "", false);
        }

        private void CopyDiagnoseSummary(object sender, EventArgs e)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("=== YasakSikici 3000 Tanı Özeti ===");
            sb.AppendLine(_txtSysInfo.Text);
            if (_lvProbes.Items.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("--- Site Testleri ---");
                foreach (ListViewItem it in _lvProbes.Items)
                {
                    sb.AppendLine(string.Format("{0,-10} | {1,-4} | HTTP {2} | DNS {3} | TLS {4} | Toplam {5} | {6}",
                        it.SubItems[0].Text, it.SubItems[1].Text, it.SubItems[2].Text,
                        it.SubItems[3].Text, it.SubItems[4].Text, it.SubItems[5].Text, it.SubItems[6].Text));
                }
            }
            Clipboard.SetText(sb.ToString());
            _lblActivity.Text = "Tanı ve sistem özeti panoya kopyalandı.";
        }

        private void OpenLogsFolder()
        {
            try
            {
                if (!Directory.Exists(_logsDir)) Directory.CreateDirectory(_logsDir);
                Process.Start("explorer.exe", "\"" + _logsDir + "\"");
            }
            catch (Exception ex)
            {
                _lblActivity.Text = "Klasör açılamadı: " + ex.Message;
            }
        }

        private void OpenLogFile()
        {
            string logPath = Path.Combine(_logsDir, "yasaksikici.log");
            if (!File.Exists(logPath))
            {
                _lblActivity.Text = "Henüz kalıcı log dosyası oluşmadı.";
                return;
            }
            try
            {
                Process.Start(new ProcessStartInfo { FileName = logPath, UseShellExecute = true });
            }
            catch (Exception ex)
            {
                _lblActivity.Text = "Log açılamadı: " + ex.Message;
            }
        }

        // ==================== EXCLUDE MANAGER ====================

        private void LoadExcludeList()
        {
            _allExcludes.Clear();
            _excludesDirty = false;
            if (File.Exists(_excludeFile))
            {
                try
                {
                    foreach (string raw in File.ReadAllLines(_excludeFile, Encoding.UTF8))
                    {
                        string d = raw.Trim();
                        if (!string.IsNullOrEmpty(d) && !d.StartsWith("#"))
                        {
                            _allExcludes.Add(d);
                        }
                    }
                }
                catch { }
            }
            RefreshExcludeListView();
        }

        private void RefreshExcludeListView()
        {
            if (_lstExcludes == null) return;
            string q = GetInputValue(_txtExcludeSearch).ToLowerInvariant();
            _lstExcludes.BeginUpdate();
            _lstExcludes.Items.Clear();
            int shown = 0;
            foreach (string d in _allExcludes)
            {
                if (string.IsNullOrEmpty(q) || d.ToLowerInvariant().Contains(q))
                {
                    _lstExcludes.Items.Add(d);
                    shown++;
                }
            }
            _lstExcludes.EndUpdate();

            if (_lblExcludeCount != null)
            {
                string dirtyTag = _excludesDirty ? " • Kaydedilmedi" : "";
                _lblExcludeCount.Text = (string.IsNullOrEmpty(q)
                    ? _allExcludes.Count + " domain"
                    : shown + " / " + _allExcludes.Count) + dirtyTag;
                _lblExcludeCount.ForeColor = _excludesDirty ? AccentAmber : TextMuted;
            }
        }

        private void AddExcludeDomain()
        {
            string raw = GetInputValue(_txtExcludeAdd).ToLowerInvariant();
            if (string.IsNullOrEmpty(raw)) return;

            raw = Regex.Replace(raw, "^https?://", "");
            raw = Regex.Replace(raw, "^www\\.", "");
            int slash = raw.IndexOf('/');
            if (slash >= 0) raw = raw.Substring(0, slash);
            int colon = raw.IndexOf(':');
            if (colon >= 0) raw = raw.Substring(0, colon);
            raw = raw.Trim();

            if (!Regex.IsMatch(raw, "^[a-z0-9]([a-z0-9\\-]*[a-z0-9])?(\\.[a-z0-9]([a-z0-9\\-]*[a-z0-9])?)+$"))
            {
                _lblActivity.Text = "Geçersiz domain biçimi: " + raw;
                return;
            }

            foreach (string existing in _allExcludes)
            {
                if (existing.Equals(raw, StringComparison.OrdinalIgnoreCase))
                {
                    _lblActivity.Text = "Bu domain zaten listede: " + raw;
                    return;
                }
            }

            _allExcludes.Insert(0, raw);
            _excludesDirty = true;
            _txtExcludeAdd.Clear();
            RefreshExcludeListView();
            _lblActivity.Text = "Listeye eklendi (kaydetmeyi unutmayın): " + raw;
        }

        private void RemoveSelectedExcludes()
        {
            if (_lstExcludes.SelectedItems.Count == 0) return;
            List<string> toRemove = new List<string>();
            foreach (object item in _lstExcludes.SelectedItems)
            {
                toRemove.Add(item.ToString());
            }
            foreach (string r in toRemove)
            {
                _allExcludes.Remove(r);
            }
            _excludesDirty = true;
            RefreshExcludeListView();
            _lblActivity.Text = toRemove.Count + " domain listeden çıkarıldı.";
        }

        private void SaveExcludeList(bool restartService)
        {
            try
            {
                string tmp = _excludeFile + ".tmp";
                File.WriteAllLines(tmp, _allExcludes.ToArray(), new UTF8Encoding(false));
                if (File.Exists(_excludeFile)) File.Delete(_excludeFile);
                File.Move(tmp, _excludeFile);
                _excludesDirty = false;
                RefreshExcludeListView();
                _lblActivity.Text = "Hariç tutma listesi kaydedildi (" + _allExcludes.Count + " domain).";

                if (restartService)
                {
                    RunManagerAction("Restart", "", "", "", "", "", false);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Liste kaydedilemedi: " + ex.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ==================== PROCESS RUNNER & LOGGING ====================

        private void SetBusy(bool busy, string activityText)
        {
            _isBusy = busy;
            _btnPrimary.Enabled = !busy;
            _btnRestart.Enabled = !busy;
            _btnReinstall.Enabled = !busy;
            _cmbStrategy.Enabled = !busy;
            _btnApplyStrategy.Enabled = !busy;
            _btnBenchmark.Enabled = !busy;
            _btnDnsCloudflare.Enabled = !busy;
            _btnDnsGoogle.Enabled = !busy;
            _btnDnsQuad9.Enabled = !busy;
            _btnDnsAdGuard.Enabled = !busy;
            _swNetSync.Enabled = !busy;
            _swIpv6.Enabled = !busy;
            _swQuic.Enabled = !busy;
            _btnQuickDiag.Enabled = !busy;
            _btnExclusion.Enabled = !busy;
            _btnUninstall.Enabled = !busy;

            _btnRunDiag.Enabled = !busy;
            _btnProbeCustom.Enabled = !busy;
            _btnFlushDns.Enabled = !busy;
            _btnResetWinDivert.Enabled = !busy;
            _btnExportReport.Enabled = !busy;
            _btnExcludeSaveRestart.Enabled = !busy;

            _progressBar.Active = busy;
            _btnCancel.Visible = busy;
            _lblActivity.Text = activityText;
            Cursor = busy ? Cursors.WaitCursor : Cursors.Default;
            ApplyStatusToUi();
        }

        private void CancelRunningAction()
        {
            _cancelRequested = true;
            KillActiveProcessTree();
            AppendStyledLog("[UYARI] İşlem kullanıcı tarafından iptal edildi.");
            _lblActivity.Text = "İşlem iptal edildi.";
        }

        private void KillActiveProcessTree()
        {
            int pid = -1;
            lock (_procLock)
            {
                if (_activeProcess != null)
                {
                    try
                    {
                        if (!_activeProcess.HasExited) pid = _activeProcess.Id;
                    }
                    catch { }
                }
            }
            if (pid > 0)
            {
                try
                {
                    using (Process killer = Process.Start(new ProcessStartInfo
                    {
                        FileName = "taskkill.exe",
                        Arguments = "/PID " + pid + " /T /F",
                        UseShellExecute = false,
                        CreateNoWindow = true
                    }))
                    {
                        if (killer != null) killer.WaitForExit(3000);
                    }
                }
                catch { }
            }
        }

        private void HandleOutputLine(string line, bool isError)
        {
            if (string.IsNullOrEmpty(line) || IsDisposed || !IsHandleCreated) return;

            if (InvokeRequired)
            {
                try { BeginInvoke(new Action<string, bool>(HandleOutputLine), line, isError); }
                catch { }
                return;
            }
            if (IsDisposed) return;

            if (!isError && line.StartsWith("[PROBE] "))
            {
                ParseAndAddProbe(line.Substring(8));
                return;
            }
            if (!isError && line.StartsWith("[SYS] "))
            {
                ParseSysLine(line.Substring(6));
                return;
            }

            string displayLine = isError ? ("[HATA] " + line) : line;
            AppendStyledLog(displayLine);

            string trimmed = displayLine.Trim();
            if (!string.IsNullOrEmpty(trimmed) && !trimmed.StartsWith("===") && !trimmed.StartsWith("---"))
            {
                _lblActivity.Text = trimmed;
            }
        }

        private void ParseAndAddProbe(string payload)
        {
            string[] parts = payload.Split('|');
            if (parts.Length < 9) return;

            string name = parts[0];
            string code = parts[1];
            string dns = parts[2] + " ms";
            string tls = parts[4] + " ms";
            string tot = parts[5] + " ms";
            string ip = parts[6];
            bool ok = parts[7] == "OK";
            string diag = parts[8];
            string detail = string.IsNullOrEmpty(ip) ? diag : (diag + " (" + ip + ")");

            // Update existing item if same target re-probed
            ListViewItem target = null;
            foreach (ListViewItem it in _lvProbes.Items)
            {
                if (it.Text.Equals(name, StringComparison.OrdinalIgnoreCase))
                {
                    target = it;
                    break;
                }
            }

            if (target == null)
            {
                target = new ListViewItem(name);
                target.SubItems.Add(ok ? "AÇIK" : "HATA");
                target.SubItems.Add(code);
                target.SubItems.Add(dns);
                target.SubItems.Add(tls);
                target.SubItems.Add(tot);
                target.SubItems.Add(detail);
                _lvProbes.Items.Add(target);
            }
            else
            {
                target.SubItems[1].Text = ok ? "AÇIK" : "HATA";
                target.SubItems[2].Text = code;
                target.SubItems[3].Text = dns;
                target.SubItems[4].Text = tls;
                target.SubItems[5].Text = tot;
                target.SubItems[6].Text = detail;
            }
            _lvProbes.Invalidate();
        }

        private void ParseSysLine(string payload)
        {
            int eq = payload.IndexOf('=');
            if (eq <= 0) return;
            string key = payload.Substring(0, eq).Trim();
            string val = payload.Substring(eq + 1).Trim();
            _sysSnapshot[key] = val;

            StringBuilder sb = new StringBuilder();
            string[] order = { "Sistem", "Internet", "Servis", "Strateji", "Surucu", "Surec", "DNS", "DoH", "IPv6", "QUIC", "Dosyalar", "Defender", "Cakisma", "Komut" };
            foreach (string k in order)
            {
                string v;
                if (_sysSnapshot.TryGetValue(k, out v))
                {
                    sb.AppendLine(string.Format("{0,-10}: {1}", k, v));
                }
            }
            _txtSysInfo.Text = sb.ToString().TrimEnd();
        }

        private void AppendStyledLog(string line)
        {
            if (_rtbLog == null || _rtbLog.IsDisposed) return;

            Color col = TextSecondary;
            string t = line.TrimStart();
            if (t.StartsWith("[OK]") || t.StartsWith("[SONUÇ]") && t.Contains("sorunsuz"))
                col = AccentGreen;
            else if (t.StartsWith("[HATA]") || t.StartsWith("[FAIL]"))
                col = AccentRed;
            else if (t.StartsWith("[UYARI]") || t.StartsWith("[!]"))
                col = AccentAmber;
            else if (t.StartsWith("===") || t.StartsWith("---"))
                col = Color.FromArgb(96, 165, 250);
            else if (t.StartsWith("[i]") || t.StartsWith("->"))
                col = Color.FromArgb(125, 211, 252);

            string stamp = DateTime.Now.ToString("HH:mm:ss");
            _rtbLog.SelectionStart = _rtbLog.TextLength;
            _rtbLog.SelectionLength = 0;
            _rtbLog.SelectionColor = Color.FromArgb(100, 116, 139);
            _rtbLog.AppendText("[" + stamp + "] ");
            _rtbLog.SelectionColor = col;
            _rtbLog.AppendText(line + Environment.NewLine);
            _rtbLog.SelectionStart = _rtbLog.TextLength;
            _rtbLog.ScrollToCaret();
        }

        private static string EscapePsArg(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("\"", "`\"");
        }

        private void RunManagerAction(string action, string dnsProvider, string strategy, string url, string optName, string optVal, bool switchToLog)
        {
            if (_isBusy) return;
            if (!File.Exists(_managerPs1))
            {
                MessageBox.Show("manager.ps1 bulunamadı: " + _managerPs1, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            if (switchToLog) SwitchTab(3);
            if (action == "Diagnose")
            {
                _lvProbes.Items.Clear();
                _sysSnapshot.Clear();
                _txtSysInfo.Text = "Sistem telemetrisi toplanıyor...";
            }

            _cancelRequested = false;
            SetBusy(true, "İşlem yürütülüyor: " + action + "...");

            StringBuilder psArgs = new StringBuilder();
            psArgs.Append("-NoProfile -ExecutionPolicy Bypass -File \"");
            psArgs.Append(_managerPs1);
            psArgs.Append("\" -Action ");
            psArgs.Append(action);
            if (!string.IsNullOrEmpty(dnsProvider))
                psArgs.Append(" -DnsProvider \"" + EscapePsArg(dnsProvider) + "\"");
            if (!string.IsNullOrEmpty(strategy))
                psArgs.Append(" -Strategy \"" + EscapePsArg(strategy) + "\"");
            if (!string.IsNullOrEmpty(url))
                psArgs.Append(" -Url \"" + EscapePsArg(url) + "\"");
            if (!string.IsNullOrEmpty(optName))
                psArgs.Append(" -OptionName \"" + EscapePsArg(optName) + "\" -OptionValue \"" + EscapePsArg(optVal) + "\"");
            psArgs.Append(" -NoPause");

            string arguments = psArgs.ToString();
            string psExe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), @"WindowsPowerShell\v1.0\powershell.exe");

            ThreadPool.QueueUserWorkItem(delegate
            {
                int exitCode = 0;
                Process proc = new Process();
                proc.StartInfo = new ProcessStartInfo
                {
                    FileName = psExe,
                    Arguments = arguments,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8,
                    WorkingDirectory = _binDir
                };

                proc.OutputDataReceived += delegate(object s, DataReceivedEventArgs ev)
                {
                    if (ev.Data != null) HandleOutputLine(ev.Data, false);
                };
                proc.ErrorDataReceived += delegate(object s, DataReceivedEventArgs ev)
                {
                    if (ev.Data != null) HandleOutputLine(ev.Data, true);
                };

                try
                {
                    lock (_procLock) { _activeProcess = proc; }
                    proc.Start();
                    proc.BeginOutputReadLine();
                    proc.BeginErrorReadLine();
                    proc.WaitForExit();
                    exitCode = proc.ExitCode;
                }
                catch (Exception ex)
                {
                    exitCode = 1;
                    HandleOutputLine("Başlatılamadı: " + ex.Message, true);
                }
                finally
                {
                    lock (_procLock)
                    {
                        if (_activeProcess == proc) _activeProcess = null;
                    }
                    proc.Dispose();
                }

                if (IsDisposed || !IsHandleCreated) return;
                try
                {
                    BeginInvoke(new Action(delegate
                    {
                        if (IsDisposed) return;
                        string finalMsg = _cancelRequested
                            ? "İşlem iptal edildi."
                            : (exitCode == 0
                                ? (string.IsNullOrEmpty(_lblActivity.Text) || _lblActivity.Text.StartsWith("İşlem yürütülüyor") ? "Tamamlandı." : _lblActivity.Text)
                                : "İşlem uyarıyla/hatayla tamamlandı (Günlük sekmesini kontrol edin).");
                        SetBusy(false, finalMsg);
                        RefreshStatusAsync();
                    }));
                }
                catch { }
            });
        }
    }
}
