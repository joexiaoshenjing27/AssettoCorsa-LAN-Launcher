using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ACLanLauncher
{
    public static class DpiHelper
    {
        public const int WM_DPICHANGED = 0x02E0;

        [StructLayout(LayoutKind.Sequential)]
        public struct NativeRect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [DllImport("user32.dll")]
        private static extern bool SetProcessDpiAwarenessContext(IntPtr dpiFlag);

        [DllImport("shcore.dll")]
        private static extern int SetProcessDpiAwareness(int awareness);

        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr hwnd);

        public static void EnableHighDpiSupport()
        {
            try
            {
                if (SetProcessDpiAwarenessContext(new IntPtr(-4))) return;
            }
            catch { }
            try
            {
                if (SetProcessDpiAwareness(2) == 0) return;
            }
            catch { }
            try
            {
                SetProcessDPIAware();
            }
            catch { }
        }

        public static float GetPrimaryScreenDpi()
        {
            try
            {
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
                {
                    if (g.DpiX >= 72f && g.DpiX <= 480f) return g.DpiX;
                }
            }
            catch { }
            return 96f;
        }

        public static float GetWindowDpi(IntPtr hwnd)
        {
            if (hwnd != IntPtr.Zero)
            {
                try
                {
                    uint d = GetDpiForWindow(hwnd);
                    if (d >= 72 && d <= 480) return (float)d;
                }
                catch { }
            }
            return GetPrimaryScreenDpi();
        }
    }

    public class DpiScaler : IDisposable
    {
        private class ControlMetrics
        {
            public Control Ctrl;
            public Rectangle BaseBounds;
            public bool BaseAutoSize;
            public DockStyle BaseDock;
            public Padding BasePadding;
            public int BaseItemHeight;
            public List<int> BaseColWidths;
            public Point BaseTabPadding;
            public Font BaseFont;
            public bool HasOwnFont;
        }

        private readonly Form _form;
        private readonly Size _baseClientSize;
        private readonly Size _baseMinimumSize;
        private readonly float _primaryDpi;
        private readonly List<ControlMetrics> _items = new List<ControlMetrics>();
        private readonly List<Font> _ownedScaledFonts = new List<Font>();
        private float _appliedDpi = 96f;

        public float CurrentDpi { get { return _appliedDpi; } }
        public float PrimaryDpi { get { return _primaryDpi; } }

        public DpiScaler(Form form, Size baseClientSize, Size baseMinimumSize)
        {
            _form = form;
            _baseClientSize = baseClientSize;
            _baseMinimumSize = baseMinimumSize;
            _primaryDpi = DpiHelper.GetPrimaryScreenDpi();
            CaptureTree(form, null);
        }

        private void CaptureTree(Control c, Font parentFont)
        {
            ControlMetrics m = new ControlMetrics();
            m.Ctrl = c;
            m.BaseBounds = new Rectangle(c.Location, c.Size);
            m.BaseAutoSize = c.AutoSize;
            m.BaseDock = c.Dock;
            m.BasePadding = c.Padding;
            m.BaseFont = c.Font;
            m.HasOwnFont = (parentFont == null) || !FontsEqual(c.Font, parentFont);

            ComboBox cb = c as ComboBox;
            if (cb != null && cb.DrawMode == DrawMode.OwnerDrawFixed)
            {
                m.BaseItemHeight = cb.ItemHeight;
            }
            ListBox lb = c as ListBox;
            if (lb != null && lb.DrawMode == DrawMode.OwnerDrawFixed)
            {
                m.BaseItemHeight = lb.ItemHeight;
            }
            ListView lv = c as ListView;
            if (lv != null)
            {
                m.BaseColWidths = new List<int>();
                foreach (ColumnHeader col in lv.Columns)
                {
                    m.BaseColWidths.Add(col.Width);
                }
            }
            TabControl tc = c as TabControl;
            if (tc != null)
            {
                m.BaseTabPadding = tc.Padding;
            }

            _items.Add(m);

            foreach (Control child in c.Controls)
            {
                CaptureTree(child, c.Font);
            }
        }

        private static bool FontsEqual(Font a, Font b)
        {
            if (object.ReferenceEquals(a, b)) return true;
            if (a == null || b == null) return false;
            return string.Equals(a.Name, b.Name, StringComparison.OrdinalIgnoreCase) &&
                   Math.Abs(a.Size - b.Size) < 0.01f &&
                   a.Style == b.Style &&
                   a.Unit == b.Unit;
        }

        private static int ScalePx(int v, float scale)
        {
            return (int)Math.Round(v * scale);
        }

        private void SuspendTree(Control c)
        {
            c.SuspendLayout();
            ScrollableControl sc = c as ScrollableControl;
            if (sc != null && sc.AutoScroll)
            {
                sc.AutoScrollPosition = Point.Empty;
            }
            foreach (Control child in c.Controls)
            {
                SuspendTree(child);
            }
        }

        private void ResumeTree(Control c)
        {
            foreach (Control child in c.Controls)
            {
                ResumeTree(child);
            }
            c.ResumeLayout(true);
        }

        public void ApplyDpi(float targetDpi, bool fromWmDpiChanged, Rectangle? suggestedBounds)
        {
            if (targetDpi < 72f || targetDpi > 480f) targetDpi = 96f;
            float geomScale = targetDpi / 96f;
            float fontScale = targetDpi / _primaryDpi;

            if (!fromWmDpiChanged && Math.Abs(targetDpi - _appliedDpi) < 0.5f && Math.Abs(fontScale - 1.0f) < 0.005f)
            {
                return;
            }

            List<Font> oldFonts = new List<Font>(_ownedScaledFonts);
            _ownedScaledFonts.Clear();

            SuspendTree(_form);
            try
            {
                // 1. Update Fonts first so AutoSize labels & single-line inputs measure accurately
                bool needFontScale = Math.Abs(fontScale - 1.0f) > 0.005f;
                for (int i = 0; i < _items.Count; i++)
                {
                    ControlMetrics m = _items[i];
                    if (m.Ctrl.IsDisposed || !m.HasOwnFont || m.BaseFont == null) continue;
                    if (needFontScale)
                    {
                        Font nf = new Font(m.BaseFont.FontFamily, m.BaseFont.Size * fontScale, m.BaseFont.Style, m.BaseFont.Unit);
                        _ownedScaledFonts.Add(nf);
                        m.Ctrl.Font = nf;
                    }
                    else
                    {
                        m.Ctrl.Font = m.BaseFont;
                    }
                }

                // 2. Update Form size & minimum size clamped to current screen WorkingArea
                _form.MinimumSize = Size.Empty;
                Rectangle workArea = _form.IsHandleCreated
                    ? Screen.FromHandle(_form.Handle).WorkingArea
                    : Screen.PrimaryScreen.WorkingArea;

                if (fromWmDpiChanged && suggestedBounds.HasValue)
                {
                    _form.Bounds = suggestedBounds.Value;
                }
                else
                {
                    int frameW = _form.IsHandleCreated ? Math.Max(0, _form.Width - _form.ClientSize.Width) : ScalePx(16, geomScale);
                    int frameH = _form.IsHandleCreated ? Math.Max(0, _form.Height - _form.ClientSize.Height) : ScalePx(39, geomScale);
                    int targetW = ScalePx(_baseClientSize.Width, geomScale);
                    int targetH = ScalePx(_baseClientSize.Height, geomScale);
                    int maxClientW = Math.Max(360, workArea.Width - frameW - ScalePx(12, geomScale));
                    int maxClientH = Math.Max(280, workArea.Height - frameH - ScalePx(12, geomScale));
                    if (targetW > maxClientW) targetW = maxClientW;
                    if (targetH > maxClientH) targetH = maxClientH;
                    _form.ClientSize = new Size(targetW, targetH);
                }

                if (_baseMinimumSize != Size.Empty)
                {
                    int minW = Math.Min(ScalePx(_baseMinimumSize.Width, geomScale), Math.Max(360, workArea.Width - ScalePx(16, geomScale)));
                    int minH = Math.Min(ScalePx(_baseMinimumSize.Height, geomScale), Math.Max(280, workArea.Height - ScalePx(16, geomScale)));
                    _form.MinimumSize = new Size(minW, minH);
                }

                // 3. Scale child control bounds, padding, ListView columns, owner-drawn item heights
                for (int i = 1; i < _items.Count; i++)
                {
                    ControlMetrics m = _items[i];
                    Control c = m.Ctrl;
                    if (c.IsDisposed) continue;

                    if (m.BasePadding != Padding.Empty)
                    {
                        c.Padding = new Padding(
                            ScalePx(m.BasePadding.Left, geomScale),
                            ScalePx(m.BasePadding.Top, geomScale),
                            ScalePx(m.BasePadding.Right, geomScale),
                            ScalePx(m.BasePadding.Bottom, geomScale));
                    }

                    if (m.BaseDock == DockStyle.Left || m.BaseDock == DockStyle.Right)
                    {
                        c.Width = Math.Max(1, ScalePx(m.BaseBounds.Width, geomScale));
                    }
                    else if (m.BaseDock == DockStyle.Top || m.BaseDock == DockStyle.Bottom)
                    {
                        c.Height = Math.Max(1, ScalePx(m.BaseBounds.Height, geomScale));
                    }
                    else if (m.BaseDock == DockStyle.None)
                    {
                        c.Location = new Point(ScalePx(m.BaseBounds.X, geomScale), ScalePx(m.BaseBounds.Y, geomScale));
                        if (!m.BaseAutoSize)
                        {
                            bool singleLineInput = (c is ComboBox) || (c is NumericUpDown) || (c is TextBox && !((TextBox)c).Multiline);
                            if (singleLineInput)
                            {
                                c.Width = Math.Max(16, ScalePx(m.BaseBounds.Width, geomScale));
                            }
                            else
                            {
                                c.Size = new Size(
                                    Math.Max(1, ScalePx(m.BaseBounds.Width, geomScale)),
                                    Math.Max(1, ScalePx(m.BaseBounds.Height, geomScale)));
                            }
                        }
                    }

                    ComboBox cb = c as ComboBox;
                    if (cb != null && cb.DrawMode == DrawMode.OwnerDrawFixed && m.BaseItemHeight > 0)
                    {
                        cb.ItemHeight = Math.Max(18, ScalePx(m.BaseItemHeight, geomScale));
                    }
                    ListBox lb = c as ListBox;
                    if (lb != null && lb.DrawMode == DrawMode.OwnerDrawFixed && m.BaseItemHeight > 0)
                    {
                        lb.ItemHeight = Math.Max(18, ScalePx(m.BaseItemHeight, geomScale));
                    }
                    ListView lv = c as ListView;
                    if (lv != null && m.BaseColWidths != null)
                    {
                        int count = Math.Min(lv.Columns.Count, m.BaseColWidths.Count);
                        for (int ci = 0; ci < count; ci++)
                        {
                            lv.Columns[ci].Width = Math.Max(24, ScalePx(m.BaseColWidths[ci], geomScale));
                        }
                    }
                    TabControl tc = c as TabControl;
                    if (tc != null)
                    {
                        tc.Padding = new Point(ScalePx(m.BaseTabPadding.X, geomScale), ScalePx(m.BaseTabPadding.Y, geomScale));
                    }
                    ScrollableControl sc = c as ScrollableControl;
                    if (sc != null && sc.AutoScroll)
                    {
                        sc.AutoScrollMargin = new Size(0, ScalePx(14, geomScale));
                    }
                }

                _appliedDpi = targetDpi;
            }
            finally
            {
                ResumeTree(_form);
            }

            foreach (Font oldF in oldFonts)
            {
                try { oldF.Dispose(); }
                catch { }
            }

            _form.Invalidate(true);
        }

        public void Dispose()
        {
            foreach (Font f in _ownedScaledFonts)
            {
                try { f.Dispose(); }
                catch { }
            }
            _ownedScaledFonts.Clear();
        }
    }

    public enum ContentOrigin
    {
        BaseGame = 0,
        OfficialDlc = 1,
        UserMod = 2
    }

    public interface IOriginItem
    {
        ContentOrigin Origin { get; }
        string DisplayName { get; }
        string SubLabel { get; }
    }

    public class CarInfo : IOriginItem
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Brand { get; set; }
        public string Author { get; set; }
        public string FolderPath { get; set; }
        public ContentOrigin Origin { get; set; }
        public bool IsMissingLocally { get; set; }
        public List<string> Skins { get; set; }

        public string DisplayName
        {
            get { return string.IsNullOrEmpty(Name) ? Id : Name; }
        }

        public string SubLabel
        {
            get { return IsMissingLocally ? (Id + " (本机未安装)") : Id; }
        }

        public CarInfo()
        {
            Skins = new List<string>();
            Origin = ContentOrigin.UserMod;
            IsMissingLocally = false;
            Author = "";
            FolderPath = "";
        }

        public override string ToString()
        {
            return DisplayName + " [" + SubLabel + "]";
        }
    }

    public class TrackInfo : IOriginItem
    {
        public string Id { get; set; }
        public string Config { get; set; }
        public string Name { get; set; }
        public string Author { get; set; }
        public string FolderPath { get; set; }
        public ContentOrigin Origin { get; set; }

        public string FullKey
        {
            get { return string.IsNullOrEmpty(Config) ? Id : (Id + "/" + Config); }
        }

        public string DisplayName
        {
            get { return string.IsNullOrEmpty(Name) ? FullKey : Name; }
        }

        public string SubLabel
        {
            get { return FullKey; }
        }

        public TrackInfo()
        {
            Origin = ContentOrigin.UserMod;
            Author = "";
            FolderPath = "";
        }

        public override string ToString()
        {
            return DisplayName + " [" + FullKey + "]";
        }
    }

    public class LanRoomInfo
    {
        public string Name { get; set; }
        public string HostIp { get; set; }
        public int Port { get; set; }
        public int HttpPort { get; set; }
        public string Track { get; set; }
        public string TrackConfig { get; set; }
        public string Cars { get; set; }
        public int MaxClients { get; set; }
        public bool HasPassword { get; set; }
        public string ContentTags { get; set; }
        public bool IsAiServer { get; set; }
        public DateTime LastSeen { get; set; }
    }

    public class ModInstallItem
    {
        public string Kind { get; set; }
        public string Id { get; set; }
        public string Name { get; set; }
        public string Author { get; set; }
        public string SourcePath { get; set; }
        public string TargetRelPath { get; set; }
        public bool AlreadyExists { get; set; }
    }

    public class InstalledModEntry
    {
        public string Kind { get; set; } // "车辆 MOD" / "赛道 MOD"
        public string Id { get; set; }
        public string Name { get; set; }
        public string Author { get; set; }
        public string FolderPath { get; set; }
    }

    public class AppConfig
    {
        public string AcPath { get; set; }
        public string PlayerName { get; set; }
        public string TeamName { get; set; }
        public string SteamGuid { get; set; }
        public int DefaultPort { get; set; }
        public int DefaultHttpPort { get; set; }
        public string AssettoServerPath { get; set; }
        public bool ConfirmBeforeHost { get; set; }
        public bool ConfirmBeforeInstallMod { get; set; }
        public bool DarkTheme { get; set; }

        public AppConfig()
        {
            ResetToDefaults();
        }

        public void ResetToDefaults()
        {
            AcPath = "";
            AssettoServerPath = "";
            PlayerName = Environment.UserName;
            TeamName = "LAN Racing";
            SteamGuid = "";
            DefaultPort = 9600;
            DefaultHttpPort = 8081;
            ConfirmBeforeHost = true;
            ConfirmBeforeInstallMod = true;
            DarkTheme = true;
        }
    }

    public static class ContentClassifier
    {
        private static readonly HashSet<string> BaseCars = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "abarth500", "abarth500_s1", "alfa_romeo_giulietta_qv", "alfa_romeo_giulietta_qv_le",
            "bmw_1m", "bmw_1m_s3", "bmw_m3_e30", "bmw_m3_e30_drift", "bmw_m3_e30_dtm",
            "bmw_m3_e30_gra", "bmw_m3_e30_s1", "bmw_m3_e92", "bmw_m3_e92_drift",
            "bmw_m3_e92_s1", "bmw_m3_gt2", "bmw_z4", "bmw_z4_drift", "bmw_z4_gt3", "bmw_z4_s1",
            "ferrari_312t", "ferrari_458", "ferrari_458_gt2", "ferrari_458_s3",
            "ferrari_599xxevo", "ferrari_f40", "ferrari_f40_s3", "ferrari_laferrari",
            "ktm_xbow_r", "lotus_2_eleven", "lotus_2_eleven_gt4", "lotus_49", "lotus_98t",
            "lotus_elise_sc", "lotus_elise_sc_s1", "lotus_elise_sc_s2", "lotus_evora_gtc",
            "lotus_evora_gte", "lotus_evora_gte_carbon", "lotus_evora_gx", "lotus_evora_s",
            "lotus_evora_s_s2", "lotus_exige_240", "lotus_exige_240_s3", "lotus_exige_scura",
            "lotus_exige_v6_cup", "lotus_exos_125", "lotus_exos_125_s1",
            "mclaren_mp412c", "mclaren_mp412c_gt3", "mercedes_sls", "mercedes_sls_gt3",
            "p4-5_2011", "pagani_huayra", "pagani_zonda_r", "ruf_yellowbird",
            "shelby_cobra_427sc", "tatuusfa1",
            "ks_abarth_595ss", "ks_abarth_595ss_s1", "ks_abarth_595ss_s2",
            "ks_alfa_romeo_mito_qv", "ks_alfa_romeo_giulia_qv", "ks_alfa_romeo_33_stradale",
            "ks_audi_sport_quattro", "ks_audi_sport_quattro_s1",
            "ks_corvette_c7_stingray", "ks_lamborghini_huracan_performante",
            "ks_lamborghini_miura_sv", "ks_lamborghini_sesto_elemento",
            "ks_maserati_alfieri", "ks_maserati_levante", "ks_maserati_quattroporte",
            "ks_nissan_gtr", "ks_pagani_huayra_bc", "ks_porsche_cayenne",
            "ks_porsche_macan", "ks_porsche_panamera", "ks_toyota_gt86"
        };

        private static readonly HashSet<string> DlcNonKsCars = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "alfa_romeo_155_v6", "alfa_romeo_4c", "alfa_romeo_gta",
            "bmw_m235i_racing", "corvette_c7r", "mclaren_f1_gtr", "mclaren_p1",
            "mercedes_190_evo2", "mercedes_c9", "nissan_gtr_gt3",
            "ruf_rt12r", "ruf_rt12r_awd"
        };

        private static readonly HashSet<string> BaseTracks = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "drift", "drag", "imola", "magione", "monza", "monza66", "mugello",
            "silverstone", "silverstone-international", "spa", "trento-bondone", "vallelunga",
            "ks_zandvoort", "ks_black_cat_county", "ks_highlands", "ks_laguna_seca"
        };

        private static readonly HashSet<string> DlcTracks = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "ks_nordschleife", "ks_barcelona", "ks_brands_hatch", "ks_red_bull_ring",
            "ks_silverstone1967", "ks_monza66"
        };

        public static ContentOrigin ClassifyCar(string carId, string author)
        {
            if (BaseCars.Contains(carId)) return ContentOrigin.BaseGame;
            if (DlcNonKsCars.Contains(carId)) return ContentOrigin.OfficialDlc;
            if (carId.StartsWith("ks_", StringComparison.OrdinalIgnoreCase))
            {
                if (!string.IsNullOrEmpty(author) && author.IndexOf("Kunos", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    return ContentOrigin.UserMod;
                }
                return ContentOrigin.OfficialDlc;
            }
            return ContentOrigin.UserMod;
        }

        public static ContentOrigin ClassifyTrack(string trackId, string author)
        {
            if (BaseTracks.Contains(trackId)) return ContentOrigin.BaseGame;
            if (DlcTracks.Contains(trackId)) return ContentOrigin.OfficialDlc;
            if (trackId.StartsWith("ks_", StringComparison.OrdinalIgnoreCase))
            {
                if (!string.IsNullOrEmpty(author) && author.IndexOf("Kunos", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    return ContentOrigin.UserMod;
                }
                return ContentOrigin.OfficialDlc;
            }
            return ContentOrigin.UserMod;
        }

        public static string GetOriginLabel(ContentOrigin origin)
        {
            if (origin == ContentOrigin.BaseGame) return "自带";
            if (origin == ContentOrigin.OfficialDlc) return "DLC";
            return "MOD";
        }

        public static Color GetOriginColor(ContentOrigin origin)
        {
            if (origin == ContentOrigin.BaseGame) return Color.FromArgb(2, 132, 199);
            if (origin == ContentOrigin.OfficialDlc) return Color.FromArgb(217, 119, 6);
            return Color.FromArgb(147, 51, 234);
        }
    }

    public class MainForm : Form
    {
        private const int DiscoveryPort = 45678;

        // Dynamic Theme Colors (Dark / Light)
        private Color BgDark = Color.FromArgb(15, 17, 23);
        private Color BgSidebar = Color.FromArgb(22, 25, 34);
        private Color BgLogo = Color.FromArgb(19, 22, 30);
        private Color BgCard = Color.FromArgb(27, 31, 41);
        private Color BgInput = Color.FromArgb(37, 42, 56);
        private Color BgSelected = Color.FromArgb(51, 65, 85);
        private Color BgConsole = Color.FromArgb(12, 14, 18);
        private Color BorderSubtle = Color.FromArgb(48, 54, 68);
        private Color BtnNeutral = Color.FromArgb(51, 58, 74);
        private Color AccentRed = Color.FromArgb(225, 29, 72);
        private Color AccentGreen = Color.FromArgb(16, 185, 129);
        private Color AccentBlue = Color.FromArgb(59, 130, 246);
        private Color AccentPurple = Color.FromArgb(147, 51, 234);
        private Color TextPrimary = Color.FromArgb(241, 245, 249);
        private Color TextMuted = Color.FromArgb(148, 163, 184);
        private int _currentPageIndex = 0;

        private AppConfig _config = new AppConfig();
        private List<CarInfo> _cars = new List<CarInfo>();
        private List<TrackInfo> _tracks = new List<TrackInfo>();
        private List<InstalledModEntry> _installedMods = new List<InstalledModEntry>();
        private Dictionary<string, LanRoomInfo> _discoveredRooms = new Dictionary<string, LanRoomInfo>();
        private HashSet<string> _selectedHostCarIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Server & Network state
        private Process _serverProcess = null;
        private System.Windows.Forms.Timer _beaconTimer = null;
        private System.Windows.Forms.Timer _cleanupTimer = null;
        private System.Windows.Forms.Timer _gameWatchTimer = null;
        private bool _isGameRunning = false;
        private Thread _listenerThread = null;
        private UdpClient _listenerUdp = null;
        private volatile bool _isClosing = false;
        private LanRoomInfo _currentHostRoom = null;

        // Navigation
        private List<Button> _navButtons = new List<Button>();
        private List<Panel> _pages = new List<Panel>();
        private Label _lblStatusBadge;
        private Label _lblIpBanner;

        // Page 0: Home (Single Player)
        private ComboBox _cmbSpCarFilter;
        private ComboBox _cmbSpCar;
        private ComboBox _cmbSpSkin;
        private ComboBox _cmbSpTrackFilter;
        private ComboBox _cmbSpTrack;
        private ComboBox _cmbSpMode;
        private NumericUpDown _numSpPracticeMin;
        private NumericUpDown _numSpQualifyMin;
        private NumericUpDown _numSpRaceLaps;
        private NumericUpDown _numSpAiCount;
        private NumericUpDown _numSpAiLevel;
        private ComboBox _cmbSpWeather;
        private ComboBox _cmbSpTime;
        private ComboBox _cmbSpAbs;
        private ComboBox _cmbSpTc;
        private NumericUpDown _numSpTyreWear;
        private NumericUpDown _numSpFuelRate;
        private NumericUpDown _numSpDamage;
        private CheckBox _chkSpPenalties;
        private NumericUpDown _numSpTyresOut;
        private CheckBox _chkSpStability;
        private CheckBox _chkSpAutoClutch;
        private CheckBox _chkSpAutoShifter;
        private CheckBox _chkSpBlankets;
        private Button _btnStartSp;
        private Label _lblHomeStats;

        // Page 1: MOD Browser & Manager
        private ComboBox _cmbModTypeFilter;
        private TextBox _txtModSearch;
        private ListView _lvMods;
        private Label _lblModCount;

        // Page 2: Multiplayer (Join + Host)
        // Join
        private ListView _lvRooms;
        private Button _btnRefreshRooms;
        private TextBox _txtJoinIp;
        private NumericUpDown _numJoinPort;
        private NumericUpDown _numJoinHttpPort;
        private TextBox _txtJoinPassword;
        private ComboBox _cmbJoinCar;
        private CheckBox _chkJoinAutoShifter;
        private Button _btnJoinServer;
        private Label _lblJoinRoomDetail;
        private string _joinRoomTrack = "";
        private string _joinRoomTrackConfig = "";
        private string _joinRoomName = "AC LAN Room";
        private bool _joinRoomIsAi = false;
        // Host
        private TextBox _txtRoomName;
        private ComboBox _cmbHostTrackFilter;
        private ComboBox _cmbHostTrack;
        private NumericUpDown _numMaxClients;
        private CheckBox _chkHostUsePassword;
        private TextBox _txtHostPassword;
        private CheckBox _chkShowHostPwd;
        private NumericUpDown _numHostPort;
        private NumericUpDown _numHostHttpPort;
        private ComboBox _cmbHostMode;
        private NumericUpDown _numHostPracticeMin;
        private NumericUpDown _numHostQualifyMin;
        private NumericUpDown _numHostRaceLaps;
        private ComboBox _cmbHostWeather;
        private ComboBox _cmbHostTime;
        private ComboBox _cmbHostAbs;
        private ComboBox _cmbHostTc;
        private NumericUpDown _numHostTyreWear;
        private NumericUpDown _numHostFuelRate;
        private NumericUpDown _numHostDamage;
        private NumericUpDown _numHostTyresOut;
        private CheckBox _chkHostStability;
        private CheckBox _chkHostAutoClutch;
        private CheckBox _chkHostAutoShifter;
        private CheckBox _chkHostBlankets;
        private ComboBox _cmbServerEngine;
        private ComboBox _cmbHostAiDifficulty;
        private NumericUpDown _numHostAiCount;
        private Label _lblHostAiStatus;
        private int _savedHumanHostMode = 3;
        private TextBox _txtCarSearch;
        private ComboBox _cmbHostCarFilter;
        private ListBox _lstHostCars;
        private Label _lblHostModWarning;
        private Button _btnStartServer;
        private Button _btnStopServer;
        private ComboBox _cmbHostMyCar;
        private Button _btnJoinOwnServer;
        private RichTextBox _rtbServerLog;

        // Page 3: Settings
        private TextBox _txtAcPath;
        private TextBox _txtPlayerName;
        private TextBox _txtTeamName;
        private TextBox _txtSteamGuid;
        private NumericUpDown _numSetDefaultPort;
        private NumericUpDown _numSetDefaultHttpPort;
        private TextBox _txtAssettoServerPath;
        private ComboBox _cmbThemeMode;
        private CheckBox _chkSetConfirmHost;
        private CheckBox _chkSetConfirmMod;
        private TextBox _txtDiagLog;

        // High-DPI Scaling State (Per-Monitor V2 crisp rendering for 16:9 & 16:10 displays)
        private DpiScaler _dpiScaler;
        private float _currentDpi = 96f;
        private float _primaryDpi = 96f;
        private bool _isHandlingDpiChange = false;

        private int ScalePx(int v)
        {
            return (int)Math.Round(v * (_currentDpi / 96f));
        }

        public MainForm()
        {
            AutoScaleMode = AutoScaleMode.None;
            _primaryDpi = DpiHelper.GetPrimaryScreenDpi();
            _currentDpi = _primaryDpi;

            Text = "神力科莎 Steam & 本地联机启动器 v2.3.10";
            ClientSize = new Size(1204, 761);
            MinimumSize = new Size(1120, 740);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = BgDark;
            ForeColor = TextPrimary;
            Font = new Font("Microsoft YaHei UI", 9.2f, FontStyle.Regular);
            AllowDrop = true;

            try
            {
                string icoPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "app.ico");
                if (File.Exists(icoPath)) Icon = new Icon(icoPath);
            }
            catch { }

            LoadConfig();
            if (string.IsNullOrEmpty(_config.AcPath) || !Directory.Exists(_config.AcPath))
            {
                string detected = DetectAssettoCorsaPath();
                if (!string.IsNullOrEmpty(detected))
                {
                    _config.AcPath = detected;
                    SaveConfig();
                }
            }
            if (string.IsNullOrWhiteSpace(_config.SteamGuid))
            {
                _config.SteamGuid = DetectOrGenerateSteamGuid();
                SaveConfig();
            }
            if (string.IsNullOrWhiteSpace(_config.AssettoServerPath) || !File.Exists(_config.AssettoServerPath))
            {
                string defaultAsExe = GetDefaultManagedAssettoServerExe();
                if (File.Exists(defaultAsExe))
                {
                    _config.AssettoServerPath = defaultAsExe;
                    SaveConfig();
                }
            }

            ApplyThemePalette(_config.DarkTheme);
            InitializeUi();
            ApplyThemeToAllControls();

            // Snapshot exact 96-DPI base geometry and apply crisp monitor DPI scaling
            _dpiScaler = new DpiScaler(this, new Size(1204, 761), new Size(1120, 740));
            _currentDpi = DpiHelper.GetWindowDpi(this.Handle);
            _dpiScaler.ApplyDpi(_currentDpi, false, null);

            EnableDragDropRecursive(this);
            ScanContentAndRefreshUi();
            StartLanListener();

            _cleanupTimer = new System.Windows.Forms.Timer();
            _cleanupTimer.Interval = 3000;
            _cleanupTimer.Tick += new EventHandler(OnCleanupTimerTick);
            _cleanupTimer.Start();

            _gameWatchTimer = new System.Windows.Forms.Timer();
            _gameWatchTimer.Interval = 1000;
            _gameWatchTimer.Tick += new EventHandler(OnGameWatchTimerTick);
            _gameWatchTimer.Start();
            UpdateGameRunningUi();

            FormClosing += new FormClosingEventHandler(OnMainFormClosing);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == DpiHelper.WM_DPICHANGED && _dpiScaler != null && !_isHandlingDpiChange)
            {
                _isHandlingDpiChange = true;
                try
                {
                    int newDpi = m.WParam.ToInt32() & 0xFFFF;
                    if (newDpi >= 72 && newDpi <= 480)
                    {
                        DpiHelper.NativeRect rc = (DpiHelper.NativeRect)Marshal.PtrToStructure(m.LParam, typeof(DpiHelper.NativeRect));
                        Rectangle suggested = Rectangle.FromLTRB(rc.Left, rc.Top, rc.Right, rc.Bottom);
                        _currentDpi = (float)newDpi;
                        _dpiScaler.ApplyDpi(_currentDpi, true, suggested);
                        RefreshDiagnostics();
                    }
                    m.Result = IntPtr.Zero;
                    return;
                }
                catch { }
                finally
                {
                    _isHandlingDpiChange = false;
                }
            }
            base.WndProc(ref m);
        }

        private void EnableDragDropRecursive(Control root)
        {
            root.AllowDrop = true;
            root.DragEnter += new DragEventHandler(OnWindowDragEnter);
            root.DragDrop += new DragEventHandler(OnWindowDragDrop);
            foreach (Control child in root.Controls)
            {
                EnableDragDropRecursive(child);
            }
        }

        private void OnWindowDragEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
                if (files != null && files.Length > 0 && IsSupportedModArchive(files[0]))
                {
                    e.Effect = DragDropEffects.Copy;
                    return;
                }
            }
            e.Effect = DragDropEffects.None;
        }

        private void OnWindowDragDrop(object sender, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
            if (files == null || files.Length == 0) return;

            foreach (string file in files)
            {
                if (IsSupportedModArchive(file))
                {
                    ProcessModArchiveInstall(file);
                }
            }
        }

        private bool IsSupportedModArchive(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return false;
            string ext = Path.GetExtension(path).ToLowerInvariant();
            return ext == ".zip" || ext == ".7z" || ext == ".rar";
        }

        private string GetConfigFilePath()
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ACLanLauncher");
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            return Path.Combine(dir, "config.ini");
        }

        private void LoadConfig()
        {
            string path = GetConfigFilePath();
            if (!File.Exists(path)) return;
            try
            {
                string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                foreach (string raw in lines)
                {
                    int idx = raw.IndexOf('=');
                    if (idx <= 0) continue;
                    string key = raw.Substring(0, idx).Trim();
                    string val = raw.Substring(idx + 1).Trim();
                    if (key == "AcPath") _config.AcPath = val;
                    else if (key == "PlayerName" && !string.IsNullOrEmpty(val)) _config.PlayerName = val;
                    else if (key == "TeamName") _config.TeamName = val;
                    else if (key == "SteamGuid") _config.SteamGuid = val;
                    else if (key == "DefaultPort")
                    {
                        int p;
                        if (int.TryParse(val, out p) && p >= 1024 && p <= 65535) _config.DefaultPort = p;
                    }
                    else if (key == "DefaultHttpPort")
                    {
                        int hp;
                        if (int.TryParse(val, out hp) && hp >= 1024 && hp <= 65535) _config.DefaultHttpPort = hp;
                    }
                    else if (key == "ConfirmBeforeHost") _config.ConfirmBeforeHost = (val != "0");
                    else if (key == "ConfirmBeforeInstallMod") _config.ConfirmBeforeInstallMod = (val != "0");
                    else if (key == "AssettoServerPath") _config.AssettoServerPath = val;
                    else if (key == "DarkTheme") _config.DarkTheme = (val != "0");
                }
            }
            catch { }
        }

        private void SaveConfig()
        {
            try
            {
                string path = GetConfigFilePath();
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("AcPath=" + _config.AcPath);
                sb.AppendLine("PlayerName=" + _config.PlayerName);
                sb.AppendLine("TeamName=" + _config.TeamName);
                sb.AppendLine("SteamGuid=" + _config.SteamGuid);
                sb.AppendLine("DefaultPort=" + _config.DefaultPort);
                sb.AppendLine("DefaultHttpPort=" + _config.DefaultHttpPort);
                sb.AppendLine("ConfirmBeforeHost=" + (_config.ConfirmBeforeHost ? "1" : "0"));
                sb.AppendLine("ConfirmBeforeInstallMod=" + (_config.ConfirmBeforeInstallMod ? "1" : "0"));
                sb.AppendLine("AssettoServerPath=" + (_config.AssettoServerPath ?? ""));
                sb.AppendLine("DarkTheme=" + (_config.DarkTheme ? "1" : "0"));
                File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
            }
            catch { }
        }

        private string DetectAssettoCorsaPath()
        {
            List<string> steamRoots = new List<string>();
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("SteamPath");
                        if (val != null) steamRoots.Add(val.ToString().Replace('/', '\\'));
                    }
                }
            }
            catch { }

            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Valve\Steam"))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("InstallPath");
                        if (val != null) steamRoots.Add(val.ToString());
                    }
                }
            }
            catch { }

            steamRoots.Add(@"C:\Program Files (x86)\Steam");
            steamRoots.Add(@"C:\Program Files\Steam");
            steamRoots.Add(@"D:\Steam");
            steamRoots.Add(@"E:\Steam");

            List<string> libraries = new List<string>();
            foreach (string root in steamRoots.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (!Directory.Exists(root)) continue;
                libraries.Add(root);
                string vdf = Path.Combine(root, @"steamapps\libraryfolders.vdf");
                if (File.Exists(vdf))
                {
                    try
                    {
                        string text = File.ReadAllText(vdf, Encoding.UTF8);
                        MatchCollection matches = Regex.Matches(text, "\"path\"\\s+\"([^\"]+)\"");
                        foreach (Match m in matches)
                        {
                            string libPath = m.Groups[1].Value.Replace("\\\\", "\\");
                            if (Directory.Exists(libPath)) libraries.Add(libPath);
                        }
                    }
                    catch { }
                }
            }

            foreach (string lib in libraries.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                string candidate = Path.Combine(lib, @"steamapps\common\assettocorsa");
                if (Directory.Exists(candidate) && File.Exists(Path.Combine(candidate, "acs.exe")))
                {
                    return candidate;
                }
            }

            string[] directCandidates = new string[]
            {
                @"D:\SteamLibrary\steamapps\common\assettocorsa",
                @"E:\SteamLibrary\steamapps\common\assettocorsa",
                @"F:\SteamLibrary\steamapps\common\assettocorsa"
            };
            foreach (string c in directCandidates)
            {
                if (Directory.Exists(c) && File.Exists(Path.Combine(c, "acs.exe"))) return c;
            }
            return "";
        }

        // ============================================================
        // Main Layout: Left Sidebar Menu + Right Content Pages
        // ============================================================
        private void InitializeUi()
        {
            Panel sidebar = new Panel();
            sidebar.Dock = DockStyle.Left;
            sidebar.Width = 200;
            sidebar.BackColor = BgSidebar;
            sidebar.Tag = "bg_sidebar";

            Panel logoBox = new Panel();
            logoBox.Dock = DockStyle.Top;
            logoBox.Height = 82;
            logoBox.BackColor = BgLogo;
            logoBox.Tag = "bg_logo";

            Panel redStrip = new Panel();
            redStrip.Dock = DockStyle.Left;
            redStrip.Width = 5;
            redStrip.BackColor = AccentRed;
            logoBox.Controls.Add(redStrip);

            Label lblLogo = new Label();
            lblLogo.Text = "ASSETTO CORSA";
            lblLogo.Font = new Font("Microsoft YaHei UI", 12.5f, FontStyle.Bold);
            lblLogo.ForeColor = TextPrimary;
            lblLogo.Location = new Point(18, 16);
            lblLogo.AutoSize = true;
            logoBox.Controls.Add(lblLogo);

            Label lblLogoSub = new Label();
            lblLogoSub.Text = "神力科莎启动器 v2.3.10";
            lblLogoSub.Font = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Regular);
            lblLogoSub.ForeColor = TextMuted;
            lblLogoSub.Location = new Point(20, 44);
            lblLogoSub.AutoSize = true;
            logoBox.Controls.Add(lblLogoSub);

            sidebar.Controls.Add(logoBox);

            string[] menuNames = new string[]
            {
                "  主页 · 单人游戏",
                "  MOD 浏览与管理",
                "  本地联机 (加入/主持)",
                "  启动器设置"
            };

            for (int i = 0; i < menuNames.Length; i++)
            {
                int pageIndex = i;
                Button btn = new Button();
                btn.Text = menuNames[i];
                btn.Location = new Point(10, 98 + i * 52);
                btn.Size = new Size(180, 44);
                btn.FlatStyle = FlatStyle.Flat;
                btn.FlatAppearance.BorderSize = 0;
                btn.TextAlign = ContentAlignment.MiddleLeft;
                btn.Font = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold);
                btn.Cursor = Cursors.Hand;
                btn.Click += new EventHandler(delegate(object s, EventArgs e) { SwitchPage(pageIndex); });
                sidebar.Controls.Add(btn);
                _navButtons.Add(btn);
            }

            // Sidebar bottom quick status & Steam launch (docked bottom so it stays pinned at any DPI/aspect ratio)
            Panel sideBottom = new Panel();
            sideBottom.Dock = DockStyle.Bottom;
            sideBottom.Height = 132;
            sideBottom.BackColor = BgSidebar;
            sideBottom.Tag = "bg_sidebar";

            Button btnSideSteam = CreateStyledButton("通过 Steam 启动原版", AccentBlue, 12, 8, 176, 36);
            btnSideSteam.Click += new EventHandler(OnLaunchSteamClick);
            sideBottom.Controls.Add(btnSideSteam);

            Button btnSideOrig = CreateStyledButton("打开原版启动器", Color.FromArgb(51, 58, 74), 12, 52, 176, 34);
            btnSideOrig.Click += new EventHandler(OnLaunchOriginalClick);
            sideBottom.Controls.Add(btnSideOrig);

            Label lblDragHint = new Label();
            lblDragHint.Text = "支持直接拖入 MOD / AI 补丁包";
            lblDragHint.Font = new Font("Microsoft YaHei UI", 7.8f, FontStyle.Regular);
            lblDragHint.ForeColor = TextMuted;
            lblDragHint.Location = new Point(12, 96);
            lblDragHint.Size = new Size(176, 22);
            lblDragHint.TextAlign = ContentAlignment.MiddleCenter;
            sideBottom.Controls.Add(lblDragHint);

            sidebar.Controls.Add(sideBottom);

            // Top status bar on right
            Panel topBar = new Panel();
            topBar.Dock = DockStyle.Top;
            topBar.Height = 44;
            topBar.BackColor = BgCard;
            topBar.Tag = "bg_card";

            _lblStatusBadge = new Label();
            _lblStatusBadge.Text = "正在检测游戏...";
            _lblStatusBadge.Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold);
            _lblStatusBadge.ForeColor = AccentGreen;
            _lblStatusBadge.Location = new Point(16, 12);
            _lblStatusBadge.AutoSize = true;
            topBar.Controls.Add(_lblStatusBadge);

            _lblIpBanner = new Label();
            _lblIpBanner.Text = "本机局域网 IP: " + GetPrimaryLocalIp();
            _lblIpBanner.Font = new Font("Microsoft YaHei UI", 8.8f, FontStyle.Regular);
            _lblIpBanner.ForeColor = TextMuted;
            _lblIpBanner.TextAlign = ContentAlignment.MiddleRight;
            _lblIpBanner.Dock = DockStyle.Right;
            _lblIpBanner.Width = 390;
            _lblIpBanner.Padding = new Padding(0, 0, 16, 0);
            topBar.Controls.Add(_lblIpBanner);

            // Right content container
            Panel contentHost = new Panel();
            contentHost.Dock = DockStyle.Fill;
            contentHost.BackColor = BgDark;
            contentHost.Tag = "bg_dark";

            Panel pageHome = new Panel();
            pageHome.Dock = DockStyle.Fill;
            pageHome.AutoScroll = true;
            BuildHomePage(pageHome);

            Panel pageMods = new Panel();
            pageMods.Dock = DockStyle.Fill;
            pageMods.AutoScroll = true;
            BuildModsPage(pageMods);

            Panel pageLan = new Panel();
            pageLan.Dock = DockStyle.Fill;
            BuildLanPage(pageLan);

            Panel pageSettings = new Panel();
            pageSettings.Dock = DockStyle.Fill;
            pageSettings.AutoScroll = true;
            BuildSettingsPage(pageSettings);

            _pages.Add(pageHome);
            _pages.Add(pageMods);
            _pages.Add(pageLan);
            _pages.Add(pageSettings);

            foreach (Panel p in _pages)
            {
                p.Visible = false;
                contentHost.Controls.Add(p);
            }

            Controls.Add(contentHost);
            Controls.Add(topBar);
            Controls.Add(sidebar);

            SwitchPage(0);
        }

        private void SwitchPage(int idx)
        {
            _currentPageIndex = idx;
            for (int i = 0; i < _pages.Count; i++)
            {
                _pages[i].Visible = (i == idx);
                if (i == idx)
                {
                    _navButtons[i].BackColor = AccentRed;
                    _navButtons[i].ForeColor = Color.White;
                }
                else
                {
                    _navButtons[i].BackColor = BgSidebar;
                    _navButtons[i].ForeColor = TextMuted;
                }
            }
        }

        // ============================================================
        // Custom Vector Icon Badge Renderer (自带 / DLC / MOD)
        // ============================================================
        private void DrawOriginBadge(Graphics g, ContentOrigin origin, int x, int y, int height)
        {
            float s = _currentDpi / 96f;
            float fontScale = _currentDpi / _primaryDpi;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            Color badgeBg = ContentClassifier.GetOriginColor(origin);
            int badgeW = ScalePx(60);
            int badgeH = Math.Min(height - ScalePx(4), ScalePx(20));
            if (badgeH < 12) badgeH = Math.Max(10, height - 2);
            int badgeY = y + (height - badgeH) / 2;
            int radius = Math.Max(3, ScalePx(5));

            using (GraphicsPath path = CreateRoundedRect(x, badgeY, badgeW, badgeH, radius))
            using (SolidBrush br = new SolidBrush(badgeBg))
            {
                g.FillPath(br, path);
            }

            int iconCx = x + ScalePx(10);
            int iconCy = badgeY + badgeH / 2;
            int r5 = ScalePx(5);
            int r4 = ScalePx(4);
            int r3 = ScalePx(3);
            int r2 = ScalePx(2);
            using (SolidBrush whiteBrush = new SolidBrush(Color.White))
            using (Pen whitePen = new Pen(Color.White, Math.Max(1.2f, 1.5f * s)))
            {
                if (origin == ContentOrigin.BaseGame)
                {
                    Point[] shield = new Point[]
                    {
                        new Point(iconCx, iconCy - r5),
                        new Point(iconCx + r5, iconCy - r3),
                        new Point(iconCx + r4, iconCy + r2),
                        new Point(iconCx, iconCy + r5),
                        new Point(iconCx - r4, iconCy + r2),
                        new Point(iconCx - r5, iconCy - r3)
                    };
                    g.FillPolygon(whiteBrush, shield);
                }
                else if (origin == ContentOrigin.OfficialDlc)
                {
                    Point[] diamond = new Point[]
                    {
                        new Point(iconCx, iconCy - r5),
                        new Point(iconCx + r5, iconCy),
                        new Point(iconCx, iconCy + r5),
                        new Point(iconCx - r5, iconCy)
                    };
                    g.FillPolygon(whiteBrush, diamond);
                }
                else
                {
                    g.DrawRectangle(whitePen, iconCx - r4, iconCy - r4, r4 * 2, r4 * 2);
                    g.DrawLine(whitePen, iconCx - r2, iconCy, iconCx + r2, iconCy);
                    g.DrawLine(whitePen, iconCx, iconCy - r2, iconCx, iconCy + r2);
                }
            }

            string label = ContentClassifier.GetOriginLabel(origin);
            using (Font f = new Font("Microsoft YaHei UI", 7.6f * fontScale, FontStyle.Bold))
            using (SolidBrush textBrush = new SolidBrush(Color.White))
            {
                SizeF sz = g.MeasureString(label, f);
                float ty = badgeY + (badgeH - sz.Height) / 2f;
                g.DrawString(label, f, textBrush, x + ScalePx(18), ty);
            }
        }

        private GraphicsPath CreateRoundedRect(int x, int y, int w, int h, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            int d = radius * 2;
            path.AddArc(x, y, d, d, 180, 90);
            path.AddArc(x + w - d, y, d, d, 270, 90);
            path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            path.AddArc(x, y + h - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private void AttachOriginComboDraw(ComboBox cb)
        {
            cb.DrawMode = DrawMode.OwnerDrawFixed;
            cb.ItemHeight = 25;
            cb.DrawItem += new DrawItemEventHandler(delegate(object sender, DrawItemEventArgs e) {
                if (e.Index < 0) return;
                ComboBox box = (ComboBox)sender;
                float fontScale = _currentDpi / _primaryDpi;
                bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
                e.Graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
                using (SolidBrush bg = new SolidBrush(selected ? BgSelected : BgInput))
                {
                    e.Graphics.FillRectangle(bg, e.Bounds);
                }

                IOriginItem item = box.Items[e.Index] as IOriginItem;
                if (item != null)
                {
                    DrawOriginBadge(e.Graphics, item.Origin, e.Bounds.X + ScalePx(4), e.Bounds.Y, e.Bounds.Height);
                    int textX = e.Bounds.X + ScalePx(70);
                    string mainText = item.DisplayName;
                    string subText = " [" + item.SubLabel + "]";

                    using (SolidBrush brMain = new SolidBrush(TextPrimary))
                    using (SolidBrush brSub = new SolidBrush(TextMuted))
                    using (Font fMain = new Font("Microsoft YaHei UI", 9f * fontScale, FontStyle.Regular))
                    using (Font fSub = new Font("Microsoft YaHei UI", 8f * fontScale, FontStyle.Regular))
                    {
                        SizeF sz = e.Graphics.MeasureString(mainText, fMain);
                        float textY = e.Bounds.Y + (e.Bounds.Height - sz.Height) / 2f;
                        e.Graphics.DrawString(mainText, fMain, brMain, textX, textY);
                        if (textX + sz.Width + ScalePx(10) < e.Bounds.Right)
                        {
                            SizeF szSub = e.Graphics.MeasureString(subText, fSub);
                            float subY = e.Bounds.Y + (e.Bounds.Height - szSub.Height) / 2f;
                            e.Graphics.DrawString(subText, fSub, brSub, textX + sz.Width, subY);
                        }
                    }
                }
                else
                {
                    using (SolidBrush br = new SolidBrush(TextPrimary))
                    {
                        SizeF sz = e.Graphics.MeasureString(box.Items[e.Index].ToString(), e.Font);
                        float ty = e.Bounds.Y + (e.Bounds.Height - sz.Height) / 2f;
                        e.Graphics.DrawString(box.Items[e.Index].ToString(), e.Font, br, e.Bounds.X + ScalePx(6), ty);
                    }
                }
            });
        }

        private Panel CreateLegendBar(int x, int y, int w)
        {
            Panel pnl = new Panel();
            pnl.Location = new Point(x, y);
            pnl.Size = new Size(w, 26);
            pnl.BackColor = BgCard;
            pnl.Paint += new PaintEventHandler(delegate(object s, PaintEventArgs e) {
                float fontScale = _currentDpi / _primaryDpi;
                int cx = 0;
                int badgeH = Math.Max(14, pnl.Height - ScalePx(4));
                int badgeY = ScalePx(2);
                e.Graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
                using (Font f = new Font("Microsoft YaHei UI", 8.2f * fontScale, FontStyle.Regular))
                using (SolidBrush br = new SolidBrush(TextMuted))
                {
                    float textY = (pnl.Height - e.Graphics.MeasureString("图例：", f).Height) / 2f;
                    e.Graphics.DrawString("图例：", f, br, cx, textY);
                    cx += Math.Max(ScalePx(44), (int)Math.Ceiling(e.Graphics.MeasureString("图例：", f).Width) + ScalePx(4));
                    DrawOriginBadge(e.Graphics, ContentOrigin.BaseGame, cx, badgeY, badgeH);
                    cx += ScalePx(66);
                    e.Graphics.DrawString("自带", f, br, cx, textY);
                    cx += Math.Max(ScalePx(38), (int)Math.Ceiling(e.Graphics.MeasureString("自带", f).Width) + ScalePx(8));
                    DrawOriginBadge(e.Graphics, ContentOrigin.OfficialDlc, cx, badgeY, badgeH);
                    cx += ScalePx(66);
                    e.Graphics.DrawString("官方DLC", f, br, cx, textY);
                    cx += Math.Max(ScalePx(56), (int)Math.Ceiling(e.Graphics.MeasureString("官方DLC", f).Width) + ScalePx(8));
                    DrawOriginBadge(e.Graphics, ContentOrigin.UserMod, cx, badgeY, badgeH);
                    cx += ScalePx(66);
                    e.Graphics.DrawString("用户MOD", f, br, cx, textY);
                }
            });
            return pnl;
        }

        private ComboBox CreateOriginFilterCombo(int x, int y, int w)
        {
            ComboBox cb = CreateComboBox(x, y, w);
            cb.Items.AddRange(new object[] { "全部来源", "仅游戏自带", "仅官方 DLC", "仅用户 MOD" });
            cb.SelectedIndex = 0;
            return cb;
        }

        private bool MatchesOriginFilter(ContentOrigin origin, int filterIndex)
        {
            if (filterIndex == 1) return origin == ContentOrigin.BaseGame;
            if (filterIndex == 2) return origin == ContentOrigin.OfficialDlc;
            if (filterIndex == 3) return origin == ContentOrigin.UserMod;
            return true;
        }

        private Panel CreateCard(int x, int y, int w, int h, string title)
        {
            Panel card = new Panel();
            card.Location = new Point(x, y);
            card.Size = new Size(w, h);
            card.BackColor = BgCard;
            card.Tag = "bg_card";

            Label lbl = new Label();
            lbl.Text = title;
            lbl.Font = new Font("Microsoft YaHei UI", 10.2f, FontStyle.Bold);
            lbl.ForeColor = TextPrimary;
            lbl.Tag = "lbl_primary";
            lbl.Location = new Point(14, 11);
            lbl.AutoSize = true;
            card.Controls.Add(lbl);

            Panel sep = new Panel();
            sep.Location = new Point(14, 36);
            sep.Size = new Size(w - 28, 1);
            sep.BackColor = BorderSubtle;
            sep.Tag = "sep";
            card.Controls.Add(sep);

            return card;
        }

        private Button CreateStyledButton(string text, Color bg, int x, int y, int w, int h)
        {
            Button btn = new Button();
            btn.Text = text;
            btn.Location = new Point(x, y);
            btn.Size = new Size(w, h);
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 0;
            btn.BackColor = bg;
            btn.ForeColor = Color.White;
            btn.Font = new Font("Microsoft YaHei UI", 9.2f, FontStyle.Bold);
            btn.Cursor = Cursors.Hand;
            return btn;
        }

        private Label CreateFieldLabel(string text, int x, int y)
        {
            Label lbl = new Label();
            lbl.Text = text;
            lbl.Location = new Point(x, y);
            lbl.AutoSize = true;
            lbl.ForeColor = TextMuted;
            lbl.Tag = "lbl_muted";
            lbl.Font = new Font("Microsoft YaHei UI", 8.6f, FontStyle.Regular);
            return lbl;
        }

        private TextBox CreateTextBox(int x, int y, int w, string initial)
        {
            TextBox tb = new TextBox();
            tb.Location = new Point(x, y);
            tb.Width = w;
            tb.Text = initial;
            tb.BackColor = BgInput;
            tb.ForeColor = TextPrimary;
            tb.BorderStyle = BorderStyle.FixedSingle;
            tb.Font = new Font("Microsoft YaHei UI", 9.2f, FontStyle.Regular);
            return tb;
        }

        private ComboBox CreateComboBox(int x, int y, int w)
        {
            ComboBox cb = new ComboBox();
            cb.Location = new Point(x, y);
            cb.Width = w;
            cb.DropDownStyle = ComboBoxStyle.DropDownList;
            cb.BackColor = BgInput;
            cb.ForeColor = TextPrimary;
            cb.FlatStyle = FlatStyle.Flat;
            cb.Font = new Font("Microsoft YaHei UI", 9.2f, FontStyle.Regular);
            return cb;
        }

        private NumericUpDown CreateNumeric(int x, int y, int w, int min, int max, int val)
        {
            NumericUpDown num = new NumericUpDown();
            num.Location = new Point(x, y);
            num.Width = w;
            num.Minimum = min;
            num.Maximum = max;
            num.Value = val;
            num.BackColor = BgInput;
            num.ForeColor = TextPrimary;
            num.BorderStyle = BorderStyle.FixedSingle;
            num.Font = new Font("Microsoft YaHei UI", 9.2f, FontStyle.Regular);
            return num;
        }

        // ============================================================
        // PAGE 0: HOME (SINGLE PLAYER)
        // ============================================================
        private void BuildHomePage(Panel page)
        {
            // Left Card: Car, Track & Session
            Panel cardDrive = CreateCard(16, 16, 510, 560, "车辆、赛道与比赛阶段");

            cardDrive.Controls.Add(CreateLegendBar(14, 42, 480));

            cardDrive.Controls.Add(CreateFieldLabel("选择车辆", 16, 74));
            _cmbSpCarFilter = CreateOriginFilterCombo(374, 70, 120);
            _cmbSpCarFilter.SelectedIndexChanged += new EventHandler(delegate(object s, EventArgs e) { RefreshSpCarDropdown(); });
            cardDrive.Controls.Add(_cmbSpCarFilter);

            _cmbSpCar = CreateComboBox(16, 98, 478);
            AttachOriginComboDraw(_cmbSpCar);
            _cmbSpCar.SelectedIndexChanged += new EventHandler(OnSpCarChanged);
            cardDrive.Controls.Add(_cmbSpCar);

            cardDrive.Controls.Add(CreateFieldLabel("涂装 (Skin)", 16, 136));
            _cmbSpSkin = CreateComboBox(16, 156, 478);
            cardDrive.Controls.Add(_cmbSpSkin);

            cardDrive.Controls.Add(CreateFieldLabel("选择地图 / 赛道布局", 16, 194));
            _cmbSpTrackFilter = CreateOriginFilterCombo(374, 190, 120);
            _cmbSpTrackFilter.SelectedIndexChanged += new EventHandler(delegate(object s, EventArgs e) { RefreshSpTrackDropdown(); });
            cardDrive.Controls.Add(_cmbSpTrackFilter);

            _cmbSpTrack = CreateComboBox(16, 218, 478);
            AttachOriginComboDraw(_cmbSpTrack);
            cardDrive.Controls.Add(_cmbSpTrack);

            cardDrive.Controls.Add(CreateFieldLabel("比赛阶段 / 模式", 16, 260));
            _cmbSpMode = CreateComboBox(16, 280, 478);
            _cmbSpMode.Items.AddRange(new object[] {
                "最快圈速 (Hotlap)",
                "练习赛 (Practice)",
                "冲刺赛 (Sprint Race)",
                "正赛 (Race)",
                "完整比赛周末 (练习 + 排位 + 正赛)"
            });
            _cmbSpMode.SelectedIndex = 1;
            _cmbSpMode.SelectedIndexChanged += new EventHandler(OnSpModeChanged);
            cardDrive.Controls.Add(_cmbSpMode);

            cardDrive.Controls.Add(CreateFieldLabel("练习时长(分)", 16, 322));
            _numSpPracticeMin = CreateNumeric(16, 342, 108, 0, 180, 15);
            cardDrive.Controls.Add(_numSpPracticeMin);

            cardDrive.Controls.Add(CreateFieldLabel("排位时长(分)", 138, 322));
            _numSpQualifyMin = CreateNumeric(138, 342, 108, 0, 90, 10);
            cardDrive.Controls.Add(_numSpQualifyMin);

            cardDrive.Controls.Add(CreateFieldLabel("正赛/冲刺圈数", 260, 322));
            _numSpRaceLaps = CreateNumeric(260, 342, 108, 1, 100, 5);
            cardDrive.Controls.Add(_numSpRaceLaps);

            cardDrive.Controls.Add(CreateFieldLabel("AI 对手数量", 382, 322));
            _numSpAiCount = CreateNumeric(382, 342, 112, 0, 23, 7);
            cardDrive.Controls.Add(_numSpAiCount);

            cardDrive.Controls.Add(CreateFieldLabel("AI 难度 (%)", 16, 384));
            _numSpAiLevel = CreateNumeric(16, 404, 146, 70, 100, 92);
            cardDrive.Controls.Add(_numSpAiLevel);

            cardDrive.Controls.Add(CreateFieldLabel("天气", 176, 384));
            _cmbSpWeather = CreateComboBox(176, 404, 154);
            _cmbSpWeather.Items.AddRange(new object[] {
                "3_clear (晴朗)",
                "4_mid_clear (少云)",
                "5_light_clouds (微云)",
                "6_mid_clouds (多云)",
                "7_heavy_clouds (阴天)"
            });
            _cmbSpWeather.SelectedIndex = 0;
            cardDrive.Controls.Add(_cmbSpWeather);

            cardDrive.Controls.Add(CreateFieldLabel("时间段", 344, 384));
            _cmbSpTime = CreateComboBox(344, 404, 150);
            _cmbSpTime.Items.AddRange(new object[] {
                "09:30 (早晨)",
                "13:00 (正午)",
                "16:30 (午后)",
                "17:45 (黄昏)"
            });
            _cmbSpTime.SelectedIndex = 1;
            cardDrive.Controls.Add(_cmbSpTime);

            _btnStartSp = CreateStyledButton("开始本地单人游戏 (acs.exe)", AccentRed, 16, 466, 478, 52);
            _btnStartSp.Font = new Font("Microsoft YaHei UI", 11f, FontStyle.Bold);
            _btnStartSp.Click += new EventHandler(OnStartSinglePlayerClick);
            cardDrive.Controls.Add(_btnStartSp);

            page.Controls.Add(cardDrive);

            // Right Card: Realism, Difficulty & Systems
            Panel cardRules = CreateCard(542, 16, 444, 560, "难度、辅助与真实系统设置");

            cardRules.Controls.Add(CreateFieldLabel("ABS 防抱死系统", 16, 52));
            _cmbSpAbs = CreateComboBox(16, 72, 200);
            _cmbSpAbs.Items.AddRange(new object[] { "关闭 (Off)", "原厂设定 (Factory)", "强制开启 (On)" });
            _cmbSpAbs.SelectedIndex = 1;
            cardRules.Controls.Add(_cmbSpAbs);

            cardRules.Controls.Add(CreateFieldLabel("牵引力控制 (TC)", 228, 52));
            _cmbSpTc = CreateComboBox(228, 72, 200);
            _cmbSpTc.Items.AddRange(new object[] { "关闭 (Off)", "原厂设定 (Factory)", "强制开启 (On)" });
            _cmbSpTc.SelectedIndex = 1;
            cardRules.Controls.Add(_cmbSpTc);

            cardRules.Controls.Add(CreateFieldLabel("轮胎磨损倍率 (%) [0=关闭]", 16, 118));
            _numSpTyreWear = CreateNumeric(16, 138, 200, 0, 500, 100);
            cardRules.Controls.Add(_numSpTyreWear);

            cardRules.Controls.Add(CreateFieldLabel("油量消耗倍率 (%) [0=关闭]", 228, 118));
            _numSpFuelRate = CreateNumeric(228, 138, 200, 0, 500, 100);
            cardRules.Controls.Add(_numSpFuelRate);

            cardRules.Controls.Add(CreateFieldLabel("碰撞与车损倍率 (%) [0=无损]", 16, 184));
            _numSpDamage = CreateNumeric(16, 204, 200, 0, 100, 50);
            cardRules.Controls.Add(_numSpDamage);

            cardRules.Controls.Add(CreateFieldLabel("超出赛道允许出界轮胎数", 228, 184));
            _numSpTyresOut = CreateNumeric(228, 204, 200, 2, 4, 2);
            cardRules.Controls.Add(_numSpTyresOut);

            _chkSpPenalties = new CheckBox();
            _chkSpPenalties.Text = "启用超出赛道限制惩罚 (切弯/出界判罚)";
            _chkSpPenalties.Checked = true;
            _chkSpPenalties.Location = new Point(16, 254);
            _chkSpPenalties.AutoSize = true;
            cardRules.Controls.Add(_chkSpPenalties);

            _chkSpStability = new CheckBox();
            _chkSpStability.Text = "启用车身稳定控制 (Stability Control)";
            _chkSpStability.Checked = false;
            _chkSpStability.Location = new Point(16, 286);
            _chkSpStability.AutoSize = true;
            cardRules.Controls.Add(_chkSpStability);

            _chkSpAutoClutch = new CheckBox();
            _chkSpAutoClutch.Text = "启用自动离合 (Auto Clutch)";
            _chkSpAutoClutch.Checked = true;
            _chkSpAutoClutch.Location = new Point(16, 318);
            _chkSpAutoClutch.AutoSize = true;
            cardRules.Controls.Add(_chkSpAutoClutch);

            _chkSpAutoShifter = new CheckBox();
            _chkSpAutoShifter.Text = "启用自动换挡 (Auto Shifter)";
            _chkSpAutoShifter.Checked = false;
            _chkSpAutoShifter.Location = new Point(228, 318);
            _chkSpAutoShifter.AutoSize = true;
            cardRules.Controls.Add(_chkSpAutoShifter);

            _chkSpBlankets = new CheckBox();
            _chkSpBlankets.Text = "启用暖胎毯 (出站即达工作胎温)";
            _chkSpBlankets.Checked = true;
            _chkSpBlankets.Location = new Point(16, 350);
            _chkSpBlankets.AutoSize = true;
            cardRules.Controls.Add(_chkSpBlankets);

            // Quick Realism Presets
            cardRules.Controls.Add(CreateFieldLabel("快捷难度预设：", 16, 396));
            Button btnPresetGamer = CreateStyledButton("新手友好", Color.FromArgb(45, 58, 78), 16, 420, 128, 34);
            btnPresetGamer.Click += new EventHandler(delegate(object s, EventArgs e) {
                _cmbSpAbs.SelectedIndex = 2; _cmbSpTc.SelectedIndex = 2;
                _numSpTyreWear.Value = 0; _numSpFuelRate.Value = 0; _numSpDamage.Value = 0;
                _chkSpPenalties.Checked = false; _chkSpStability.Checked = true; _chkSpAutoClutch.Checked = true; _chkSpAutoShifter.Checked = true; _chkSpBlankets.Checked = true;
            });
            cardRules.Controls.Add(btnPresetGamer);

            Button btnPresetBalanced = CreateStyledButton("标准拟真", Color.FromArgb(45, 58, 78), 156, 420, 128, 34);
            btnPresetBalanced.Click += new EventHandler(delegate(object s, EventArgs e) {
                _cmbSpAbs.SelectedIndex = 1; _cmbSpTc.SelectedIndex = 1;
                _numSpTyreWear.Value = 100; _numSpFuelRate.Value = 100; _numSpDamage.Value = 50;
                _chkSpPenalties.Checked = true; _numSpTyresOut.Value = 2; _chkSpStability.Checked = false; _chkSpAutoClutch.Checked = true; _chkSpBlankets.Checked = true;
            });
            cardRules.Controls.Add(btnPresetBalanced);

            Button btnPresetPro = CreateStyledButton("硬核 Pro", AccentRed, 296, 420, 132, 34);
            btnPresetPro.Click += new EventHandler(delegate(object s, EventArgs e) {
                _cmbSpAbs.SelectedIndex = 0; _cmbSpTc.SelectedIndex = 0;
                _numSpTyreWear.Value = 100; _numSpFuelRate.Value = 100; _numSpDamage.Value = 100;
                _chkSpPenalties.Checked = true; _numSpTyresOut.Value = 2; _chkSpStability.Checked = false; _chkSpAutoClutch.Checked = false; _chkSpAutoShifter.Checked = false; _chkSpBlankets.Checked = false;
            });
            cardRules.Controls.Add(btnPresetPro);

            Button btnRescan = CreateStyledButton("重新扫描车辆与赛道库", AccentGreen, 16, 480, 412, 38);
            btnRescan.Click += new EventHandler(delegate(object s, EventArgs e) {
                ScanContentAndRefreshUi();
                MessageBox.Show(string.Format("扫描完成：共 {0} 辆车、{1} 条赛道布局。", _cars.Count, _tracks.Count), "扫描完成", MessageBoxButtons.OK, MessageBoxIcon.Information);
            });
            cardRules.Controls.Add(btnRescan);

            page.Controls.Add(cardRules);

            // Bottom stats bar
            Panel cardStats = CreateCard(16, 590, 970, 110, "游戏内容统计");
            _lblHomeStats = new Label();
            _lblHomeStats.Location = new Point(16, 46);
            _lblHomeStats.Size = new Size(936, 54);
            _lblHomeStats.ForeColor = TextMuted;
            cardStats.Controls.Add(_lblHomeStats);
            page.Controls.Add(cardStats);

            OnSpModeChanged(null, EventArgs.Empty);
        }

        private void OnSpModeChanged(object sender, EventArgs e)
        {
            int m = _cmbSpMode.SelectedIndex;
            // 0=Hotlap, 1=Practice, 2=Sprint, 3=Race, 4=Weekend
            _numSpPracticeMin.Enabled = (m == 1 || m == 4);
            _numSpQualifyMin.Enabled = (m == 4);
            _numSpRaceLaps.Enabled = (m == 2 || m == 3 || m == 4);
            _numSpAiCount.Enabled = (m == 2 || m == 3 || m == 4);
            _numSpAiLevel.Enabled = (m == 2 || m == 3 || m == 4);
            if (m == 2 && _numSpRaceLaps.Value > 5) _numSpRaceLaps.Value = 3;
            if (m == 3 && _numSpRaceLaps.Value < 5) _numSpRaceLaps.Value = 8;
        }

        private void OnStartSinglePlayerClick(object sender, EventArgs e)
        {
            if (IsGameProcessRunning())
            {
                CloseRunningGame();
                return;
            }
            if (!ValidateAcExecutable()) return;
            CarInfo car = _cmbSpCar.SelectedItem as CarInfo;
            TrackInfo track = _cmbSpTrack.SelectedItem as TrackInfo;
            if (car == null || track == null)
            {
                MessageBox.Show("请先选择车辆和赛道。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string skin = _cmbSpSkin.SelectedItem != null ? _cmbSpSkin.SelectedItem.ToString() : "";
            string weatherRaw = _cmbSpWeather.SelectedItem != null ? _cmbSpWeather.SelectedItem.ToString() : "3_clear";
            string weather = weatherRaw.Split(' ')[0];
            int sunAngle = GetSunAngleFromIndex(_cmbSpTime.SelectedIndex);

            WriteSinglePlayerAssistsIni();
            WriteSinglePlayerRaceIni(car, skin, track, weather, sunAngle);
            LaunchAcsExe();
        }

        private int GetSunAngleFromIndex(int idx)
        {
            if (idx == 0) return -40;
            if (idx == 1) return 0;
            if (idx == 2) return 40;
            if (idx == 3) return 64;
            return 0;
        }

        private void WriteSinglePlayerAssistsIni()
        {
            string cfgDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), @"Assetto Corsa\cfg");
            if (!Directory.Exists(cfgDir)) Directory.CreateDirectory(cfgDir);
            string assistsIni = Path.Combine(cfgDir, "assists.ini");

            double dmgRatio = ((double)_numSpDamage.Value) / 100.0;
            double fuelRate = ((double)_numSpFuelRate.Value) / 100.0;
            double tyreRate = ((double)_numSpTyreWear.Value) / 100.0;

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("[ASSISTS]");
            sb.AppendLine("IDEAL_LINE=0");
            sb.AppendLine("AUTO_BLIP=1");
            sb.AppendLine("STABILITY_CONTROL=" + (_chkSpStability.Checked ? "50" : "0"));
            sb.AppendLine("AUTO_BRAKE=0");
            sb.AppendLine("AUTO_SHIFTER=" + (_chkSpAutoShifter.Checked ? "1" : "0"));
            sb.AppendLine("ABS=" + _cmbSpAbs.SelectedIndex);
            sb.AppendLine("TRACTION_CONTROL=" + _cmbSpTc.SelectedIndex);
            sb.AppendLine("AUTO_CLUTCH=" + (_chkSpAutoClutch.Checked ? "1" : "0"));
            sb.AppendLine("VISUAL_DAMAGE=" + (_numSpDamage.Value > 0 ? "1" : "0"));
            sb.AppendLine("DAMAGE=" + dmgRatio.ToString("0.00", CultureInfo.InvariantCulture));
            sb.AppendLine("FUEL_RATE=" + fuelRate.ToString("0.00", CultureInfo.InvariantCulture));
            sb.AppendLine("TYRE_WEAR=" + tyreRate.ToString("0.00", CultureInfo.InvariantCulture));
            sb.AppendLine("TYRE_BLANKETS=" + (_chkSpBlankets.Checked ? "1" : "0"));
            sb.AppendLine("SLIPSTREAM=1");

            File.WriteAllText(assistsIni, sb.ToString(), new UTF8Encoding(false));
        }

        private void WriteSinglePlayerRaceIni(CarInfo playerCar, string skin, TrackInfo track, string weather, int sunAngle)
        {
            string cfgDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), @"Assetto Corsa\cfg");
            if (!Directory.Exists(cfgDir)) Directory.CreateDirectory(cfgDir);
            string raceIni = Path.Combine(cfgDir, "race.ini");

            int mode = _cmbSpMode.SelectedIndex; // 0=Hotlap, 1=Practice, 2=Sprint, 3=Race, 4=Weekend
            bool hasAi = (mode == 2 || mode == 3 || mode == 4);
            int totalCars = hasAi ? (1 + (int)_numSpAiCount.Value) : 1;
            int laps = (int)_numSpRaceLaps.Value;

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("[RACE]");
            sb.AppendLine("TRACK=" + track.Id);
            sb.AppendLine("CONFIG_TRACK=" + (track.Config ?? ""));
            sb.AppendLine("MODEL=" + playerCar.Id);
            sb.AppendLine("CARS=" + totalCars);
            sb.AppendLine("AI_LEVEL=" + (int)_numSpAiLevel.Value);
            sb.AppendLine("FIXED_SETUP=0");
            sb.AppendLine("PENALTIES=" + (_chkSpPenalties.Checked ? "1" : "0"));
            sb.AppendLine("ALLOWED_TYRES_OUT=" + (int)_numSpTyresOut.Value);
            sb.AppendLine("DRIFT_MODE=0");
            sb.AppendLine("RACE_LAPS=" + laps);
            sb.AppendLine("JUMP_START_PENALTY=1");
            sb.AppendLine();

            // Player Car
            sb.AppendLine("[CAR_0]");
            sb.AppendLine("SETUP=");
            sb.AppendLine("SKIN=" + (skin ?? ""));
            sb.AppendLine("MODEL=-");
            sb.AppendLine("MODEL_CONFIG=");
            sb.AppendLine("BALLAST=0");
            sb.AppendLine("RESTRICTOR=0");
            sb.AppendLine("DRIVER_NAME=" + _config.PlayerName);
            sb.AppendLine("NATIONALITY=CHN");
            sb.AppendLine("NATION_CODE=CHN");
            sb.AppendLine();

            // AI Cars
            for (int i = 1; i < totalCars; i++)
            {
                string aiSkin = playerCar.Skins.Count > 0 ? playerCar.Skins[i % playerCar.Skins.Count] : "";
                sb.AppendLine("[CAR_" + i + "]");
                sb.AppendLine("MODEL=" + playerCar.Id);
                sb.AppendLine("SKIN=" + aiSkin);
                sb.AppendLine("DRIVER_NAME=AI Driver " + i);
                sb.AppendLine("AI_LEVEL=" + (int)_numSpAiLevel.Value);
                sb.AppendLine("AI_AGGRESSION=40");
                sb.AppendLine("NATIONALITY=ITA");
                sb.AppendLine("NATION_CODE=ITA");
                sb.AppendLine();
            }

            // Sessions
            if (mode == 0) // Hotlap
            {
                sb.AppendLine("[SESSION_0]");
                sb.AppendLine("NAME=Hotlap");
                sb.AppendLine("DURATION_MINUTES=0");
                sb.AppendLine("SPAWN_SET=HOTLAP_START");
                sb.AppendLine("TYPE=4");
                sb.AppendLine("LAPS=0");
                sb.AppendLine("STARTING_POSITION=1");
            }
            else if (mode == 1) // Practice
            {
                sb.AppendLine("[SESSION_0]");
                sb.AppendLine("NAME=Practice");
                sb.AppendLine("DURATION_MINUTES=" + (int)_numSpPracticeMin.Value);
                sb.AppendLine("SPAWN_SET=PIT");
                sb.AppendLine("TYPE=1");
                sb.AppendLine("LAPS=0");
                sb.AppendLine("STARTING_POSITION=1");
            }
            else if (mode == 2 || mode == 3) // Sprint / Race
            {
                sb.AppendLine("[SESSION_0]");
                sb.AppendLine("NAME=" + (mode == 2 ? "Sprint Race" : "Race"));
                sb.AppendLine("DURATION_MINUTES=0");
                sb.AppendLine("SPAWN_SET=START");
                sb.AppendLine("TYPE=3");
                sb.AppendLine("LAPS=" + laps);
                sb.AppendLine("STARTING_POSITION=" + totalCars);
            }
            else // Full Race Weekend
            {
                int sessIdx = 0;
                if ((int)_numSpPracticeMin.Value > 0)
                {
                    sb.AppendLine("[SESSION_" + sessIdx + "]");
                    sb.AppendLine("NAME=Practice");
                    sb.AppendLine("DURATION_MINUTES=" + (int)_numSpPracticeMin.Value);
                    sb.AppendLine("SPAWN_SET=PIT");
                    sb.AppendLine("TYPE=1");
                    sb.AppendLine("LAPS=0");
                    sb.AppendLine();
                    sessIdx++;
                }
                if ((int)_numSpQualifyMin.Value > 0)
                {
                    sb.AppendLine("[SESSION_" + sessIdx + "]");
                    sb.AppendLine("NAME=Qualifying");
                    sb.AppendLine("DURATION_MINUTES=" + (int)_numSpQualifyMin.Value);
                    sb.AppendLine("SPAWN_SET=PIT");
                    sb.AppendLine("TYPE=2");
                    sb.AppendLine("LAPS=0");
                    sb.AppendLine();
                    sessIdx++;
                }
                sb.AppendLine("[SESSION_" + sessIdx + "]");
                sb.AppendLine("NAME=Race");
                sb.AppendLine("DURATION_MINUTES=0");
                sb.AppendLine("SPAWN_SET=START");
                sb.AppendLine("TYPE=3");
                sb.AppendLine("LAPS=" + laps);
                sb.AppendLine("STARTING_POSITION=" + totalCars);
            }

            sb.AppendLine();
            sb.AppendLine("[LIGHTING]");
            sb.AppendLine("SUN_ANGLE=" + sunAngle);
            sb.AppendLine("TIME_MULT=1.0");
            sb.AppendLine("CLOUD_SPEED=0.2");
            sb.AppendLine();
            sb.AppendLine("[WEATHER]");
            sb.AppendLine("NAME=" + weather);
            sb.AppendLine();
            sb.AppendLine("[TEMPERATURE]");
            sb.AppendLine("AMBIENT=24");
            sb.AppendLine("ROAD=32");
            sb.AppendLine();
            sb.AppendLine("[REMOTE]");
            sb.AppendLine("ACTIVE=0");
            sb.AppendLine("SERVER_IP=");
            sb.AppendLine("SERVER_PORT=9600");
            sb.AppendLine("NAME=" + _config.PlayerName);
            sb.AppendLine("TEAM=" + _config.TeamName);
            sb.AppendLine("GUID=" + _config.SteamGuid);
            sb.AppendLine("REQUESTED_CAR=");
            sb.AppendLine("PASSWORD=");

            File.WriteAllText(raceIni, sb.ToString(), new UTF8Encoding(false));
        }

        // ============================================================
        // PAGE 1: MOD BROWSER & MANAGER + POPULAR MOD SITES
        // ============================================================
        private void BuildModsPage(Panel page)
        {
            // Left: Installed MODs Manager
            Panel cardList = CreateCard(16, 16, 660, 684, "已安装的用户 MOD 管理（支持安装与删除）");

            // Drag & Drop banner
            Panel dropBanner = new Panel();
            dropBanner.Location = new Point(16, 48);
            dropBanner.Size = new Size(628, 64);
            dropBanner.BackColor = Color.FromArgb(34, 26, 52);
            dropBanner.Tag = "drop_box";
            dropBanner.Cursor = Cursors.Hand;
            dropBanner.Paint += new PaintEventHandler(delegate(object s, PaintEventArgs e) {
                float sc = _currentDpi / 96f;
                int pad = ScalePx(2);
                int shrink = ScalePx(5);
                using (Pen p = new Pen(AccentPurple, Math.Max(1.5f, 2f * sc)))
                {
                    p.DashStyle = DashStyle.Dash;
                    e.Graphics.DrawRectangle(p, pad, pad, Math.Max(4, dropBanner.Width - shrink), Math.Max(4, dropBanner.Height - shrink));
                }
            });

            Label lblDrop = new Label();
            lblDrop.Text = "将 MOD / AssettoServer / CSP 压缩包 (.zip/.7z/.rar) 拖入窗口或点击此处自动识别安装";
            lblDrop.Font = new Font("Microsoft YaHei UI", 9.2f, FontStyle.Bold);
            lblDrop.ForeColor = Color.FromArgb(216, 180, 254);
            lblDrop.Location = new Point(16, 22);
            lblDrop.AutoSize = true;
            dropBanner.Controls.Add(lblDrop);

            EventHandler pickMod = new EventHandler(delegate(object s, EventArgs e) {
                using (OpenFileDialog ofd = new OpenFileDialog())
                {
                    ofd.Title = "选择神力科莎 MOD 压缩包";
                    ofd.Filter = "MOD 压缩包 (*.zip;*.7z;*.rar)|*.zip;*.7z;*.rar|ZIP 压缩包 (*.zip)|*.zip";
                    if (ofd.ShowDialog() == DialogResult.OK)
                    {
                        ProcessModArchiveInstall(ofd.FileName);
                    }
                }
            });
            dropBanner.Click += pickMod;
            lblDrop.Click += pickMod;
            cardList.Controls.Add(dropBanner);

            // Search, export & filter bar
            _cmbModTypeFilter = CreateComboBox(16, 124, 104);
            _cmbModTypeFilter.Items.AddRange(new object[] { "全部 MOD", "仅车辆 MOD", "仅赛道 MOD" });
            _cmbModTypeFilter.SelectedIndex = 0;
            _cmbModTypeFilter.SelectedIndexChanged += new EventHandler(delegate(object s, EventArgs e) { RefreshModsListView(); });
            cardList.Controls.Add(_cmbModTypeFilter);

            _txtModSearch = CreateTextBox(126, 124, 164, "");
            _txtModSearch.TextChanged += new EventHandler(delegate(object s, EventArgs e) { RefreshModsListView(); });
            cardList.Controls.Add(_txtModSearch);

            Button btnExportMod = CreateStyledButton("导出为 ZIP", AccentBlue, 298, 122, 124, 28);
            btnExportMod.Click += new EventHandler(OnExportSelectedModsClick);
            cardList.Controls.Add(btnExportMod);

            Button btnOpenModFolder = CreateStyledButton("打开目录", Color.FromArgb(51, 58, 74), 430, 122, 94, 28);
            btnOpenModFolder.Click += new EventHandler(OnOpenSelectedModFolderClick);
            cardList.Controls.Add(btnOpenModFolder);

            Button btnDeleteMod = CreateStyledButton("删除 MOD", AccentRed, 532, 122, 112, 28);
            btnDeleteMod.Click += new EventHandler(OnDeleteSelectedModClick);
            cardList.Controls.Add(btnDeleteMod);

            _lvMods = new ListView();
            _lvMods.Location = new Point(16, 162);
            _lvMods.Size = new Size(628, 480);
            _lvMods.View = View.Details;
            _lvMods.FullRowSelect = true;
            _lvMods.MultiSelect = true;
            _lvMods.BackColor = BgInput;
            _lvMods.ForeColor = TextPrimary;
            _lvMods.BorderStyle = BorderStyle.FixedSingle;
            _lvMods.Columns.Add("类型", 88);
            _lvMods.Columns.Add("MOD 名称", 230);
            _lvMods.Columns.Add("文件夹 ID", 150);
            _lvMods.Columns.Add("作者", 145);
            cardList.Controls.Add(_lvMods);

            _lblModCount = new Label();
            _lblModCount.Location = new Point(16, 650);
            _lblModCount.Size = new Size(628, 24);
            _lblModCount.ForeColor = TextMuted;
            _lblModCount.Text = "共扫描到 0 个用户 MOD（安全保护：列表仅显示用户 MOD，不会误删游戏自带和官方 DLC）";
            cardList.Controls.Add(_lblModCount);

            page.Controls.Add(cardList);

            // Right: Popular Assetto Corsa MOD Websites
            Panel cardSites = CreateCard(692, 16, 294, 684, "神力科莎热门 MOD 网站");

            string[,] sites = new string[,]
            {
                { "Overtake.gg (原 RaceDepartment)", "全球最大神力科莎综合 MOD 社区，车辆/赛道/涂装/插件最全", "https://www.overtake.gg/downloads/categories/assetto-corsa.1/" },
                { "Assetto World", "界面清爽、免注册高速下载的海量车辆与赛道 MOD 库", "https://www.assettoworld.com/" },
                { "Vosán (漂移专精)", "漂移车包、山道与漂移赛道最全的热门 MOD 站", "https://www.vosan.co/" },
                { "Shutoko Revival Project (首都高)", "神力科莎最火的东京首都高联机高速巡航地图", "https://shutokorevivalproject.com/" },
                { "Race Sim Studio (RSS)", "顶级 F1 / GT3 / 方程式高精度赛车 MOD 团队", "https://racesimstudio.com/" },
                { "VRC Modding Team", "高品质耐力赛、原型车与经典方程式 MOD", "https://www.virtual-racing-cars.com/" },
                { "Assetto Corsa Club", "经典老牌免费车辆与赛道 MOD 精选集合", "https://assettocorsa.club/" }
            };

            for (int i = 0; i < sites.GetLength(0); i++)
            {
                string title = sites[i, 0];
                string desc = sites[i, 1];
                string url = sites[i, 2];

                Panel siteCard = new Panel();
                siteCard.Location = new Point(14, 48 + i * 88);
                siteCard.Size = new Size(266, 78);
                siteCard.BackColor = BgInput;
                siteCard.Tag = "site_card";
                siteCard.Cursor = Cursors.Hand;

                Label lTitle = new Label();
                lTitle.Text = title + "  ↗";
                lTitle.Font = new Font("Microsoft YaHei UI", 9.2f, FontStyle.Bold);
                lTitle.ForeColor = AccentBlue;
                lTitle.Location = new Point(10, 8);
                lTitle.AutoSize = true;
                siteCard.Controls.Add(lTitle);

                Label lDesc = new Label();
                lDesc.Text = desc;
                lDesc.Font = new Font("Microsoft YaHei UI", 8f, FontStyle.Regular);
                lDesc.ForeColor = TextMuted;
                lDesc.Location = new Point(10, 30);
                lDesc.Size = new Size(246, 42);
                siteCard.Controls.Add(lDesc);

                EventHandler openSite = new EventHandler(delegate(object s, EventArgs e) {
                    try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
                    catch (Exception ex) { MessageBox.Show("无法打开浏览器：\r\n" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error); }
                });
                siteCard.Click += openSite;
                lTitle.Click += openSite;
                lDesc.Click += openSite;

                cardSites.Controls.Add(siteCard);
            }

            page.Controls.Add(cardSites);
        }

        private void RefreshModsListView()
        {
            if (_lvMods == null) return;
            _installedMods.Clear();

            foreach (CarInfo c in _cars)
            {
                if (c.Origin == ContentOrigin.UserMod)
                {
                    InstalledModEntry entry = new InstalledModEntry();
                    entry.Kind = "车辆 MOD";
                    entry.Id = c.Id;
                    entry.Name = c.DisplayName;
                    entry.Author = string.IsNullOrEmpty(c.Author) ? "未知" : c.Author;
                    entry.FolderPath = c.FolderPath;
                    _installedMods.Add(entry);
                }
            }

            HashSet<string> seenTrackFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (TrackInfo t in _tracks)
            {
                if (t.Origin == ContentOrigin.UserMod && !seenTrackFolders.Contains(t.Id))
                {
                    seenTrackFolders.Add(t.Id);
                    InstalledModEntry entry = new InstalledModEntry();
                    entry.Kind = "赛道 MOD";
                    entry.Id = t.Id;
                    entry.Name = t.DisplayName;
                    entry.Author = string.IsNullOrEmpty(t.Author) ? "未知" : t.Author;
                    entry.FolderPath = t.FolderPath;
                    _installedMods.Add(entry);
                }
            }

            int typeFilter = _cmbModTypeFilter != null ? _cmbModTypeFilter.SelectedIndex : 0;
            string kw = _txtModSearch != null ? _txtModSearch.Text.Trim() : "";

            _lvMods.BeginUpdate();
            _lvMods.Items.Clear();
            int shown = 0;
            foreach (InstalledModEntry m in _installedMods)
            {
                if (typeFilter == 1 && m.Kind != "车辆 MOD") continue;
                if (typeFilter == 2 && m.Kind != "赛道 MOD") continue;
                if (!string.IsNullOrEmpty(kw) &&
                    m.Name.IndexOf(kw, StringComparison.OrdinalIgnoreCase) < 0 &&
                    m.Id.IndexOf(kw, StringComparison.OrdinalIgnoreCase) < 0 &&
                    m.Author.IndexOf(kw, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                ListViewItem item = new ListViewItem(m.Kind);
                item.SubItems.Add(m.Name);
                item.SubItems.Add(m.Id);
                item.SubItems.Add(m.Author);
                item.Tag = m;
                _lvMods.Items.Add(item);
                shown++;
            }
            _lvMods.EndUpdate();

            _lblModCount.Text = string.Format("共 {0} 个用户 MOD（当前显示 {1} 个）| 支持按住 Ctrl/Shift 多选后一键导出为 ZIP 分享给好友", _installedMods.Count, shown);
        }

        private void OnExportSelectedModsClick(object sender, EventArgs e)
        {
            if (_lvMods.SelectedItems.Count == 0)
            {
                MessageBox.Show("请先在列表中选中 1 个或多个要导出的 MOD（按住 Ctrl 或 Shift 可多选）。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            List<InstalledModEntry> selected = new List<InstalledModEntry>();
            foreach (ListViewItem lvi in _lvMods.SelectedItems)
            {
                InstalledModEntry entry = lvi.Tag as InstalledModEntry;
                if (entry != null && !string.IsNullOrEmpty(entry.FolderPath) && Directory.Exists(entry.FolderPath))
                {
                    selected.Add(entry);
                }
            }
            if (selected.Count == 0)
            {
                MessageBox.Show("所选 MOD 目录不存在，请刷新列表后重试。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string defaultName = selected.Count == 1
                ? (selected[0].Id + "_AC_MOD.zip")
                : ("AC_MOD_Pack_" + DateTime.Now.ToString("yyyyMMdd_HHmm") + ".zip");

            using (SaveFileDialog sfd = new SaveFileDialog())
            {
                sfd.Title = "导出 MOD 压缩包（可直接分享给好友拖入启动器安装）";
                sfd.Filter = "ZIP 压缩包 (*.zip)|*.zip";
                sfd.FileName = defaultName;
                if (sfd.ShowDialog(this) != DialogResult.OK) return;

                string outZip = sfd.FileName;
                try
                {
                    Cursor = Cursors.WaitCursor;
                    if (File.Exists(outZip)) File.Delete(outZip);

                    using (ZipArchive archive = ZipFile.Open(outZip, ZipArchiveMode.Create))
                    {
                        foreach (InstalledModEntry entry in selected)
                        {
                            string basePrefix = entry.Kind == "车辆 MOD"
                                ? ("content/cars/" + entry.Id)
                                : ("content/tracks/" + entry.Id);
                            AddDirectoryToZip(archive, entry.FolderPath, basePrefix);
                        }
                    }

                    Cursor = Cursors.Default;
                    DialogResult openDir = MessageBox.Show(
                        string.Format("成功导出 {0} 个 MOD 到压缩包：\r\n{1}\r\n\r\n好友收到此 ZIP 后，直接拖入本启动器窗口即可一键安装！\r\n是否立即打开导出文件所在文件夹？",
                            selected.Count, outZip),
                        "导出成功", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                    if (openDir == DialogResult.Yes)
                    {
                        Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + outZip + "\"") { UseShellExecute = true });
                    }
                }
                catch (Exception ex)
                {
                    Cursor = Cursors.Default;
                    MessageBox.Show("导出 MOD 压缩包失败：\r\n" + ex.Message, "导出失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void AddDirectoryToZip(ZipArchive archive, string sourceDir, string zipPrefix)
        {
            int rootLen = sourceDir.TrimEnd('\\', '/').Length + 1;
            foreach (string filePath in Directory.GetFiles(sourceDir, "*", SearchOption.AllDirectories))
            {
                string relPath = filePath.Substring(rootLen).Replace('\\', '/');
                string entryName = zipPrefix + "/" + relPath;
                archive.CreateEntryFromFile(filePath, entryName, CompressionLevel.Optimal);
            }
        }

        private void OnOpenSelectedModFolderClick(object sender, EventArgs e)
        {
            if (_lvMods.SelectedItems.Count == 0)
            {
                MessageBox.Show("请先在列表中选中一个 MOD。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            InstalledModEntry entry = _lvMods.SelectedItems[0].Tag as InstalledModEntry;
            if (entry != null) OpenFolderSafe(entry.FolderPath);
        }

        private void OnDeleteSelectedModClick(object sender, EventArgs e)
        {
            if (_lvMods.SelectedItems.Count == 0)
            {
                MessageBox.Show("请先在列表中选中要删除的 MOD。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            InstalledModEntry entry = _lvMods.SelectedItems[0].Tag as InstalledModEntry;
            if (entry == null || string.IsNullOrEmpty(entry.FolderPath)) return;

            DialogResult res = MessageBox.Show(
                string.Format("确定要永久删除以下 MOD 吗？\r\n\r\n类型：{0}\r\n名称：{1}\r\n目录：{2}", entry.Kind, entry.Name, entry.FolderPath),
                "确认删除 MOD", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);

            if (res != DialogResult.Yes) return;

            try
            {
                if (Directory.Exists(entry.FolderPath))
                {
                    Directory.Delete(entry.FolderPath, true);
                }
                ScanContentAndRefreshUi();
                MessageBox.Show("已成功删除 MOD：" + entry.Name, "删除完成", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("删除 MOD 失败（请确认游戏未在运行中）：\r\n" + ex.Message, "删除失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ============================================================
        // PAGE 2: MULTIPLAYER (JOIN + HOST WITH FULL RACE RULES)
        // ============================================================
        private void BuildLanPage(Panel page)
        {
            TabControl subTabs = new TabControl();
            subTabs.Dock = DockStyle.Fill;
            subTabs.Font = new Font("Microsoft YaHei UI", 9.8f, FontStyle.Bold);
            subTabs.Padding = new Point(16, 6);

            TabPage tabJoin = new TabPage("  加入局域网房间  ");
            tabJoin.BackColor = BgDark;
            tabJoin.AutoScroll = true;
            BuildLanJoinSubTab(tabJoin);

            TabPage tabHost = new TabPage("  主持局域网房间 (主机设置)  ");
            tabHost.BackColor = BgDark;
            tabHost.AutoScroll = true;
            BuildLanHostSubTab(tabHost);

            subTabs.TabPages.Add(tabJoin);
            subTabs.TabPages.Add(tabHost);
            page.Controls.Add(subTabs);
        }

        private void BuildLanJoinSubTab(TabPage page)
        {
            Panel cardList = CreateCard(14, 14, 962, 310, "自动发现的局域网房间（显示每个服务器使用的 MOD / DLC 名称）");

            _btnRefreshRooms = CreateStyledButton("刷新房间列表", AccentBlue, 816, 6, 132, 26);
            _btnRefreshRooms.Font = new Font("Microsoft YaHei UI", 8.6f, FontStyle.Bold);
            _btnRefreshRooms.Click += new EventHandler(OnRefreshRoomsClick);
            cardList.Controls.Add(_btnRefreshRooms);

            _lvRooms = new ListView();
            _lvRooms.Location = new Point(14, 48);
            _lvRooms.Size = new Size(934, 246);
            _lvRooms.View = View.Details;
            _lvRooms.FullRowSelect = true;
            _lvRooms.BackColor = BgInput;
            _lvRooms.ForeColor = TextPrimary;
            _lvRooms.BorderStyle = BorderStyle.FixedSingle;
            _lvRooms.Columns.Add("房间名称", 180);
            _lvRooms.Columns.Add("房主 IP", 115);
            _lvRooms.Columns.Add("端口", 58);
            _lvRooms.Columns.Add("赛道", 150);
            _lvRooms.Columns.Add("使用的 MOD / DLC 名称", 245);
            _lvRooms.Columns.Add("允许车辆 ID", 130);
            _lvRooms.Columns.Add("密码", 48);
            _lvRooms.SelectedIndexChanged += new EventHandler(OnRoomListSelected);
            cardList.Controls.Add(_lvRooms);

            page.Controls.Add(cardList);

            Panel cardDirect = CreateCard(14, 338, 962, 300, "加入房间 / 直连设置 (局域网 / Radmin VPN / ZeroTier)");

            cardDirect.Controls.Add(CreateLegendBar(14, 44, 520));

            _chkJoinAutoShifter = new CheckBox();
            _chkJoinAutoShifter.Text = "进房时启用自动换挡 (Auto Shifter)";
            _chkJoinAutoShifter.Checked = true;
            _chkJoinAutoShifter.Location = new Point(638, 46);
            _chkJoinAutoShifter.AutoSize = true;
            cardDirect.Controls.Add(_chkJoinAutoShifter);

            cardDirect.Controls.Add(CreateFieldLabel("房主 IP 地址", 14, 78));
            _txtJoinIp = CreateTextBox(14, 98, 210, "127.0.0.1");
            cardDirect.Controls.Add(_txtJoinIp);

            cardDirect.Controls.Add(CreateFieldLabel("游戏端口", 238, 78));
            _numJoinPort = CreateNumeric(238, 98, 92, 1024, 65535, _config.DefaultPort);
            cardDirect.Controls.Add(_numJoinPort);

            cardDirect.Controls.Add(CreateFieldLabel("HTTP 端口", 344, 78));
            _numJoinHttpPort = CreateNumeric(344, 98, 92, 1024, 65535, _config.DefaultHttpPort);
            cardDirect.Controls.Add(_numJoinHttpPort);

            Button btnProbe = CreateStyledButton("探测房间信息 (HTTP)", AccentBlue, 450, 94, 174, 30);
            btnProbe.Click += new EventHandler(OnProbeRoomClick);
            cardDirect.Controls.Add(btnProbe);

            cardDirect.Controls.Add(CreateFieldLabel("房间密码 (如无留空)", 638, 78));
            _txtJoinPassword = CreateTextBox(638, 98, 308, "");
            cardDirect.Controls.Add(_txtJoinPassword);

            cardDirect.Controls.Add(CreateFieldLabel("选择出战车辆（含 自带 / DLC / MOD 图标标注）", 14, 144));
            _cmbJoinCar = CreateComboBox(14, 166, 610);
            AttachOriginComboDraw(_cmbJoinCar);
            cardDirect.Controls.Add(_cmbJoinCar);

            _btnJoinServer = CreateStyledButton("立即直连加入比赛 (acs.exe)", AccentRed, 638, 162, 308, 44);
            _btnJoinServer.Click += new EventHandler(OnJoinServerClick);
            cardDirect.Controls.Add(_btnJoinServer);

            _lblJoinRoomDetail = new Label();
            _lblJoinRoomDetail.Location = new Point(14, 222);
            _lblJoinRoomDetail.Size = new Size(732, 60);
            _lblJoinRoomDetail.ForeColor = AccentGreen;
            _lblJoinRoomDetail.Text = "提示：点击上方自动发现的房间，或输入房主 IP 后点击“探测房间信息”，即可查看所需 MOD/DLC 并一键进房。\r\n若房主开启了【AI 车流模式】，进房玩家无需装服务端，只需点击右侧按钮装好 CSP 补丁即可！";
            cardDirect.Controls.Add(_lblJoinRoomDetail);

            Button btnJoinAiGuide = CreateStyledButton("进 AI 房必看：CSP 安装向导", AccentPurple, 756, 226, 190, 40);
            btnJoinAiGuide.Click += new EventHandler(delegate(object s, EventArgs e) { ShowAiSetupGuideDialog(); });
            cardDirect.Controls.Add(btnJoinAiGuide);

            page.Controls.Add(cardDirect);
        }

        private void BuildLanHostSubTab(TabPage page)
        {
            // Left column: Room + Track + Cars
            Panel cardRoom = CreateCard(14, 14, 480, 640, "房间基础信息、赛道与允许车辆");

            cardRoom.Controls.Add(CreateFieldLabel("房间名称", 14, 44));
            _txtRoomName = CreateTextBox(14, 64, 360, _config.PlayerName + " 的神力科莎联机房");
            cardRoom.Controls.Add(_txtRoomName);

            cardRoom.Controls.Add(CreateFieldLabel("玩家人数", 384, 44));
            _numMaxClients = CreateNumeric(384, 64, 82, 2, 24, 8);
            cardRoom.Controls.Add(_numMaxClients);

            _chkHostUsePassword = new CheckBox();
            _chkHostUsePassword.Text = "设置服务器密码";
            _chkHostUsePassword.Checked = false;
            _chkHostUsePassword.Location = new Point(14, 98);
            _chkHostUsePassword.AutoSize = true;
            _chkHostUsePassword.CheckedChanged += new EventHandler(delegate(object s, EventArgs e) {
                _txtHostPassword.Enabled = _chkHostUsePassword.Checked;
                _chkShowHostPwd.Enabled = _chkHostUsePassword.Checked;
                if (!_chkHostUsePassword.Checked) _txtHostPassword.Text = "";
            });
            cardRoom.Controls.Add(_chkHostUsePassword);

            _txtHostPassword = CreateTextBox(142, 96, 240, "");
            _txtHostPassword.UseSystemPasswordChar = true;
            _txtHostPassword.Enabled = false;
            cardRoom.Controls.Add(_txtHostPassword);

            _chkShowHostPwd = new CheckBox();
            _chkShowHostPwd.Text = "显示密码";
            _chkShowHostPwd.Checked = false;
            _chkShowHostPwd.Enabled = false;
            _chkShowHostPwd.Location = new Point(390, 98);
            _chkShowHostPwd.AutoSize = true;
            _chkShowHostPwd.CheckedChanged += new EventHandler(delegate(object s, EventArgs e) {
                _txtHostPassword.UseSystemPasswordChar = !_chkShowHostPwd.Checked;
            });
            cardRoom.Controls.Add(_chkShowHostPwd);

            cardRoom.Controls.Add(CreateFieldLabel("选择地图 / 赛道布局（含图标标注）", 14, 130));
            _cmbHostTrackFilter = CreateOriginFilterCombo(346, 126, 120);
            _cmbHostTrackFilter.SelectedIndexChanged += new EventHandler(delegate(object s, EventArgs e) { RefreshHostTrackDropdown(); });
            cardRoom.Controls.Add(_cmbHostTrackFilter);

            _cmbHostTrack = CreateComboBox(14, 152, 452);
            AttachOriginComboDraw(_cmbHostTrack);
            _cmbHostTrack.SelectedIndexChanged += new EventHandler(delegate(object s, EventArgs e) {
                UpdateHostModWarning();
                UpdateHostAiStatusUi();
            });
            cardRoom.Controls.Add(_cmbHostTrack);

            cardRoom.Controls.Add(CreateFieldLabel("UDP/TCP 端口", 14, 190));
            _numHostPort = CreateNumeric(14, 210, 102, 1024, 65535, _config.DefaultPort);
            cardRoom.Controls.Add(_numHostPort);

            cardRoom.Controls.Add(CreateFieldLabel("HTTP 端口", 128, 190));
            _numHostHttpPort = CreateNumeric(128, 210, 102, 1024, 65535, _config.DefaultHttpPort);
            cardRoom.Controls.Add(_numHostHttpPort);

            cardRoom.Controls.Add(CreateFieldLabel("天气", 242, 190));
            _cmbHostWeather = CreateComboBox(242, 210, 114);
            _cmbHostWeather.Items.AddRange(new object[] { "3_clear", "4_mid_clear", "5_light_clouds", "6_mid_clouds", "7_heavy_clouds" });
            _cmbHostWeather.SelectedIndex = 0;
            cardRoom.Controls.Add(_cmbHostWeather);

            cardRoom.Controls.Add(CreateFieldLabel("时间段", 364, 190));
            _cmbHostTime = CreateComboBox(364, 210, 102);
            _cmbHostTime.Items.AddRange(new object[] { "09:30", "13:00", "16:30", "17:45" });
            _cmbHostTime.SelectedIndex = 1;
            cardRoom.Controls.Add(_cmbHostTime);

            cardRoom.Controls.Add(CreateFieldLabel("允许车辆（点击行勾选/取消，支持搜索与来源筛选）", 14, 246));
            _txtCarSearch = CreateTextBox(14, 266, 322, "");
            _txtCarSearch.TextChanged += new EventHandler(delegate(object s, EventArgs e) { RefreshHostCarList(); });
            cardRoom.Controls.Add(_txtCarSearch);

            _cmbHostCarFilter = CreateOriginFilterCombo(346, 266, 120);
            _cmbHostCarFilter.SelectedIndexChanged += new EventHandler(delegate(object s, EventArgs e) { RefreshHostCarList(); });
            cardRoom.Controls.Add(_cmbHostCarFilter);

            _lstHostCars = new ListBox();
            _lstHostCars.Location = new Point(14, 298);
            _lstHostCars.Size = new Size(452, 298);
            _lstHostCars.BackColor = BgInput;
            _lstHostCars.ForeColor = TextPrimary;
            _lstHostCars.BorderStyle = BorderStyle.FixedSingle;
            _lstHostCars.DrawMode = DrawMode.OwnerDrawFixed;
            _lstHostCars.ItemHeight = 25;
            _lstHostCars.DrawItem += new DrawItemEventHandler(OnDrawHostCarItem);
            _lstHostCars.MouseClick += new MouseEventHandler(OnHostCarListClick);
            cardRoom.Controls.Add(_lstHostCars);

            _lblHostModWarning = new Label();
            _lblHostModWarning.Location = new Point(14, 602);
            _lblHostModWarning.Size = new Size(452, 30);
            _lblHostModWarning.Font = new Font("Microsoft YaHei UI", 8.2f, FontStyle.Regular);
            _lblHostModWarning.ForeColor = TextMuted;
            cardRoom.Controls.Add(_lblHostModWarning);

            page.Controls.Add(cardRoom);

            // Right top: Full Race Rules, Server Engine & AI Traffic
            Panel cardHostRules = CreateCard(506, 14, 470, 412, "联机比赛阶段、AI 车流与物理规则");

            cardHostRules.Controls.Add(CreateFieldLabel("比赛阶段模式", 14, 46));
            _cmbHostMode = CreateComboBox(14, 66, 216);
            _cmbHostMode.Items.AddRange(new object[] {
                "自由练习赛 (仅练习)",
                "冲刺赛 (短圈数正赛)",
                "标准正赛 (练习 + 正赛)",
                "完整比赛周末 (练习 + 排位 + 正赛)"
            });
            _cmbHostMode.SelectedIndex = 3;
            cardHostRules.Controls.Add(_cmbHostMode);

            cardHostRules.Controls.Add(CreateFieldLabel("练习(分)", 242, 46));
            _numHostPracticeMin = CreateNumeric(242, 66, 68, 0, 180, 15);
            cardHostRules.Controls.Add(_numHostPracticeMin);

            cardHostRules.Controls.Add(CreateFieldLabel("排位(分)", 318, 46));
            _numHostQualifyMin = CreateNumeric(318, 66, 68, 0, 90, 10);
            cardHostRules.Controls.Add(_numHostQualifyMin);

            cardHostRules.Controls.Add(CreateFieldLabel("正赛圈", 394, 46));
            _numHostRaceLaps = CreateNumeric(394, 66, 62, 1, 100, 5);
            cardHostRules.Controls.Add(_numHostRaceLaps);

            cardHostRules.Controls.Add(CreateFieldLabel("ABS 允许规则", 14, 104));
            _cmbHostAbs = CreateComboBox(14, 124, 216);
            _cmbHostAbs.Items.AddRange(new object[] { "禁用 (0)", "原厂允许 (1)", "强制开启 (2)" });
            _cmbHostAbs.SelectedIndex = 1;
            cardHostRules.Controls.Add(_cmbHostAbs);

            cardHostRules.Controls.Add(CreateFieldLabel("TC 牵引力控制规则", 242, 104));
            _cmbHostTc = CreateComboBox(242, 124, 214);
            _cmbHostTc.Items.AddRange(new object[] { "禁用 (0)", "原厂允许 (1)", "强制开启 (2)" });
            _cmbHostTc.SelectedIndex = 1;
            cardHostRules.Controls.Add(_cmbHostTc);

            cardHostRules.Controls.Add(CreateFieldLabel("轮胎磨损(%)", 14, 162));
            _numHostTyreWear = CreateNumeric(14, 182, 102, 0, 500, 100);
            cardHostRules.Controls.Add(_numHostTyreWear);

            cardHostRules.Controls.Add(CreateFieldLabel("油量消耗(%)", 126, 162));
            _numHostFuelRate = CreateNumeric(126, 182, 102, 0, 500, 100);
            cardHostRules.Controls.Add(_numHostFuelRate);

            cardHostRules.Controls.Add(CreateFieldLabel("碰撞车损(%)", 238, 162));
            _numHostDamage = CreateNumeric(238, 182, 102, 0, 100, 50);
            cardHostRules.Controls.Add(_numHostDamage);

            cardHostRules.Controls.Add(CreateFieldLabel("出界允许胎数", 350, 162));
            _numHostTyresOut = CreateNumeric(350, 182, 106, 2, 4, 2);
            cardHostRules.Controls.Add(_numHostTyresOut);

            _chkHostStability = new CheckBox();
            _chkHostStability.Text = "稳定控制";
            _chkHostStability.Checked = false;
            _chkHostStability.Location = new Point(14, 224);
            _chkHostStability.AutoSize = true;
            cardHostRules.Controls.Add(_chkHostStability);

            _chkHostAutoClutch = new CheckBox();
            _chkHostAutoClutch.Text = "自动离合";
            _chkHostAutoClutch.Checked = true;
            _chkHostAutoClutch.Location = new Point(116, 224);
            _chkHostAutoClutch.AutoSize = true;
            cardHostRules.Controls.Add(_chkHostAutoClutch);

            _chkHostAutoShifter = new CheckBox();
            _chkHostAutoShifter.Text = "自动换挡";
            _chkHostAutoShifter.Checked = true;
            _chkHostAutoShifter.Location = new Point(218, 224);
            _chkHostAutoShifter.AutoSize = true;
            cardHostRules.Controls.Add(_chkHostAutoShifter);

            _chkHostBlankets = new CheckBox();
            _chkHostBlankets.Text = "暖胎毯";
            _chkHostBlankets.Checked = true;
            _chkHostBlankets.Location = new Point(320, 224);
            _chkHostBlankets.AutoSize = true;
            cardHostRules.Controls.Add(_chkHostBlankets);

            // Server Engine & AI Traffic Difficulty (AssettoServer)
            cardHostRules.Controls.Add(CreateFieldLabel("联机服务端引擎", 14, 254));
            _cmbServerEngine = CreateComboBox(14, 274, 202);
            _cmbServerEngine.Items.AddRange(new object[] {
                "官方服务端 (acServer - 纯真人)",
                "AssettoServer (AI 车流，需 CSP)"
            });
            _cmbServerEngine.SelectedIndex = 0;
            _cmbServerEngine.SelectedIndexChanged += new EventHandler(OnServerEngineSelectionChanged);
            cardHostRules.Controls.Add(_cmbServerEngine);

            cardHostRules.Controls.Add(CreateFieldLabel("AI 难度(按玩家水平)", 224, 254));
            _cmbHostAiDifficulty = CreateComboBox(224, 274, 158);
            _cmbHostAiDifficulty.Items.AddRange(new object[] {
                "新手轻松 (65 km/h)",
                "普通标准 (95 km/h)",
                "进阶熟练 (125 km/h)",
                "硬核穿梭 (155 km/h)"
            });
            _cmbHostAiDifficulty.SelectedIndex = 1;
            _cmbHostAiDifficulty.Enabled = false;
            cardHostRules.Controls.Add(_cmbHostAiDifficulty);

            cardHostRules.Controls.Add(CreateFieldLabel("AI 数量", 390, 254));
            _numHostAiCount = CreateNumeric(390, 274, 66, 2, 60, 16);
            _numHostAiCount.Enabled = false;
            cardHostRules.Controls.Add(_numHostAiCount);

            _lblHostAiStatus = new Label();
            _lblHostAiStatus.Location = new Point(14, 310);
            _lblHostAiStatus.Size = new Size(274, 32);
            _lblHostAiStatus.Font = new Font("Microsoft YaHei UI", 8.0f, FontStyle.Regular);
            _lblHostAiStatus.ForeColor = TextMuted;
            _lblHostAiStatus.Text = "想加 AI 人机一起跑？点击右侧按钮查看保姆级安装与一键导入教程 →";
            cardHostRules.Controls.Add(_lblHostAiStatus);

            Button btnHostAiGuide = CreateStyledButton("AI 人机安装教程 / 一键导入", AccentPurple, 294, 310, 162, 30);
            btnHostAiGuide.Font = new Font("Microsoft YaHei UI", 8.6f, FontStyle.Bold);
            btnHostAiGuide.Click += new EventHandler(delegate(object s, EventArgs e) { ShowAiSetupGuideDialog(); });
            cardHostRules.Controls.Add(btnHostAiGuide);

            // Server Action Buttons
            _btnStartServer = CreateStyledButton("启动本地联机房", AccentGreen, 14, 352, 152, 42);
            _btnStartServer.Click += new EventHandler(OnStartServerClick);
            cardHostRules.Controls.Add(_btnStartServer);

            _btnStopServer = CreateStyledButton("停止房间", AccentRed, 176, 352, 118, 42);
            _btnStopServer.Enabled = false;
            _btnStopServer.Click += new EventHandler(OnStopServerClick);
            cardHostRules.Controls.Add(_btnStopServer);

            _btnJoinOwnServer = CreateStyledButton("本机一键加入", AccentBlue, 304, 352, 152, 42);
            _btnJoinOwnServer.Enabled = false;
            _btnJoinOwnServer.Click += new EventHandler(OnJoinOwnServerClick);
            cardHostRules.Controls.Add(_btnJoinOwnServer);

            page.Controls.Add(cardHostRules);

            // Right bottom: Host's own car selector + Server console
            Panel cardConsole = CreateCard(506, 436, 470, 218, "房主出战车辆与服务器日志");

            cardConsole.Controls.Add(CreateFieldLabel("本机加入时驾驶的车辆：", 14, 44));
            _cmbHostMyCar = CreateComboBox(156, 40, 300);
            AttachOriginComboDraw(_cmbHostMyCar);
            cardConsole.Controls.Add(_cmbHostMyCar);

            Button btnCopyIp = CreateStyledButton("复制我的局域网 IP (" + GetPrimaryLocalIp() + ")", Color.FromArgb(51, 58, 74), 14, 72, 442, 26);
            btnCopyIp.Click += new EventHandler(delegate(object s, EventArgs e) {
                string ip = GetPrimaryLocalIp();
                Clipboard.SetText(ip);
                AppendServerLog("[提示] 已复制本机局域网 IP: " + ip);
            });
            cardConsole.Controls.Add(btnCopyIp);

            _rtbServerLog = new RichTextBox();
            _rtbServerLog.Location = new Point(14, 104);
            _rtbServerLog.Size = new Size(442, 102);
            _rtbServerLog.Tag = "bg_console";
            _rtbServerLog.BackColor = Color.FromArgb(12, 14, 18);
            _rtbServerLog.ForeColor = Color.FromArgb(203, 213, 225);
            _rtbServerLog.BorderStyle = BorderStyle.FixedSingle;
            _rtbServerLog.ReadOnly = true;
            _rtbServerLog.Font = new Font("Consolas", 8.8f, FontStyle.Regular);
            _rtbServerLog.Text = "等待启动本地联机服务器...\r\n提示：点击“启动本地联机房”将弹出确认框，确认后启动 acServer.exe 并开启局域网广播。\r\n";
            cardConsole.Controls.Add(_rtbServerLog);

            page.Controls.Add(cardConsole);
        }

        // ============================================================
        // PAGE 3: SETTINGS + RESTORE DEFAULTS + NETWORK DIAGNOSTICS
        // ============================================================
        private void BuildSettingsPage(Panel page)
        {
            Panel cardSet = CreateCard(16, 16, 560, 684, "启动器全局设置");

            cardSet.Controls.Add(CreateFieldLabel("神力科莎安装目录 (包含 acs.exe)", 16, 54));
            _txtAcPath = CreateTextBox(16, 76, 428, _config.AcPath);
            cardSet.Controls.Add(_txtAcPath);

            Button btnBrowse = CreateStyledButton("浏览...", Color.FromArgb(55, 65, 81), 454, 74, 88, 28);
            btnBrowse.Click += new EventHandler(OnBrowseAcPathClick);
            cardSet.Controls.Add(btnBrowse);

            Button btnAutoDetect = CreateStyledButton("自动检测 Steam 游戏路径", AccentBlue, 16, 114, 220, 34);
            btnAutoDetect.Click += new EventHandler(OnAutoDetectClick);
            cardSet.Controls.Add(btnAutoDetect);

            cardSet.Controls.Add(CreateFieldLabel("车手昵称 (Driver Name)", 16, 166));
            _txtPlayerName = CreateTextBox(16, 188, 340, _config.PlayerName);
            cardSet.Controls.Add(_txtPlayerName);

            cardSet.Controls.Add(CreateFieldLabel("车队名称 (Team)", 16, 228));
            _txtTeamName = CreateTextBox(16, 250, 340, _config.TeamName);
            cardSet.Controls.Add(_txtTeamName);

            cardSet.Controls.Add(CreateFieldLabel("Steam64 ID / GUID (可选)", 16, 290));
            _txtSteamGuid = CreateTextBox(16, 312, 340, _config.SteamGuid);
            cardSet.Controls.Add(_txtSteamGuid);

            cardSet.Controls.Add(CreateFieldLabel("默认联机 UDP/TCP 端口", 16, 356));
            _numSetDefaultPort = CreateNumeric(16, 378, 150, 1024, 65535, _config.DefaultPort);
            cardSet.Controls.Add(_numSetDefaultPort);

            cardSet.Controls.Add(CreateFieldLabel("默认联机 HTTP 查询端口", 190, 356));
            _numSetDefaultHttpPort = CreateNumeric(190, 378, 166, 1024, 65535, _config.DefaultHttpPort);
            cardSet.Controls.Add(_numSetDefaultHttpPort);

            cardSet.Controls.Add(CreateFieldLabel("界面主题模式（即时切换）", 374, 356));
            _cmbThemeMode = CreateComboBox(374, 378, 168);
            _cmbThemeMode.Items.AddRange(new object[] { "深色模式 (Dark)", "浅色模式 (Light)" });
            _cmbThemeMode.SelectedIndex = _config.DarkTheme ? 0 : 1;
            _cmbThemeMode.SelectedIndexChanged += new EventHandler(delegate(object s, EventArgs e) {
                _config.DarkTheme = (_cmbThemeMode.SelectedIndex == 0);
                ApplyThemePalette(_config.DarkTheme);
                ApplyThemeToAllControls();
                SaveConfig();
            });
            cardSet.Controls.Add(_cmbThemeMode);

            cardSet.Controls.Add(CreateFieldLabel("AssettoServer.exe 路径（联机 AI 车流模式，支持下载压缩包后一键导入）", 16, 418));
            _txtAssettoServerPath = CreateTextBox(16, 438, 250, _config.AssettoServerPath ?? "");
            cardSet.Controls.Add(_txtAssettoServerPath);

            Button btnBrowseAs = CreateStyledButton("浏览...", Color.FromArgb(55, 65, 81), 272, 436, 62, 26);
            btnBrowseAs.Click += new EventHandler(delegate(object s, EventArgs e) {
                PromptSelectOrImportAssettoServer(false);
            });
            cardSet.Controls.Add(btnBrowseAs);

            Button btnImportAs = CreateStyledButton("一键导入包", AccentGreen, 340, 436, 90, 26);
            btnImportAs.Click += new EventHandler(delegate(object s, EventArgs e) {
                PromptSelectOrImportAssettoServer(true);
            });
            cardSet.Controls.Add(btnImportAs);

            Button btnAiGuideSet = CreateStyledButton("AI 安装教程", AccentPurple, 436, 436, 106, 26);
            btnAiGuideSet.Click += new EventHandler(delegate(object s, EventArgs e) {
                ShowAiSetupGuideDialog();
            });
            cardSet.Controls.Add(btnAiGuideSet);

            _chkSetConfirmMod = new CheckBox();
            _chkSetConfirmMod.Text = "拖入/安装 MOD 压缩包前弹出确认窗口";
            _chkSetConfirmMod.Checked = _config.ConfirmBeforeInstallMod;
            _chkSetConfirmMod.Location = new Point(16, 476);
            _chkSetConfirmMod.AutoSize = true;
            cardSet.Controls.Add(_chkSetConfirmMod);

            _chkSetConfirmHost = new CheckBox();
            _chkSetConfirmHost.Text = "开启本地联机服务器前弹出确认窗口";
            _chkSetConfirmHost.Checked = _config.ConfirmBeforeHost;
            _chkSetConfirmHost.Location = new Point(16, 504);
            _chkSetConfirmHost.AutoSize = true;
            cardSet.Controls.Add(_chkSetConfirmHost);

            Button btnSave = CreateStyledButton("保存全部设置", AccentGreen, 16, 542, 180, 42);
            btnSave.Click += new EventHandler(OnSaveSettingsClick);
            cardSet.Controls.Add(btnSave);

            Button btnRestore = CreateStyledButton("还原原定默认设置", AccentRed, 212, 542, 180, 42);
            btnRestore.Click += new EventHandler(OnRestoreDefaultSettingsClick);
            cardSet.Controls.Add(btnRestore);

            Button btnOpenCfgDir = CreateStyledButton("打开游戏配置目录", Color.FromArgb(51, 58, 74), 16, 598, 180, 36);
            btnOpenCfgDir.Click += new EventHandler(delegate(object s, EventArgs e) {
                OpenFolderSafe(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Assetto Corsa"));
            });
            cardSet.Controls.Add(btnOpenCfgDir);

            Button btnOpenGameDir = CreateStyledButton("打开游戏根目录", Color.FromArgb(51, 58, 74), 212, 598, 180, 36);
            btnOpenGameDir.Click += new EventHandler(delegate(object s, EventArgs e) {
                OpenFolderSafe(_config.AcPath);
            });
            cardSet.Controls.Add(btnOpenGameDir);

            page.Controls.Add(cardSet);

            // Right: Network & Firewall Diagnostics
            Panel cardDiag = CreateCard(592, 16, 394, 684, "联机网络诊断与防火墙");

            Button btnFirewall = CreateStyledButton("一键放行联机防火墙端口 (管理员)", AccentRed, 16, 54, 362, 42);
            btnFirewall.Click += new EventHandler(OnAddFirewallRulesClick);
            cardDiag.Controls.Add(btnFirewall);

            Button btnRunDiag = CreateStyledButton("刷新本机网络与文件自检", AccentBlue, 16, 108, 362, 36);
            btnRunDiag.Click += new EventHandler(delegate(object s, EventArgs e) { RefreshDiagnostics(); });
            cardDiag.Controls.Add(btnRunDiag);

            _txtDiagLog = new TextBox();
            _txtDiagLog.Location = new Point(16, 158);
            _txtDiagLog.Size = new Size(362, 506);
            _txtDiagLog.Multiline = true;
            _txtDiagLog.ScrollBars = ScrollBars.Vertical;
            _txtDiagLog.ReadOnly = true;
            _txtDiagLog.BackColor = BgConsole;
            _txtDiagLog.Tag = "bg_console";
            _txtDiagLog.ForeColor = TextMuted;
            _txtDiagLog.BorderStyle = BorderStyle.FixedSingle;
            _txtDiagLog.Font = new Font("Consolas", 9f, FontStyle.Regular);
            cardDiag.Controls.Add(_txtDiagLog);

            page.Controls.Add(cardDiag);
            RefreshDiagnostics();
        }

        private void OnRestoreDefaultSettingsClick(object sender, EventArgs e)
        {
            DialogResult res = MessageBox.Show(
                "确定要将启动器的所有设置还原为原定默认值吗？\r\n（包含默认端口、单人/联机物理规则、确认弹窗开关，并自动重新检测 Steam 游戏路径；不会删除任何游戏或 MOD 文件）",
                "确认还原默认设置", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);

            if (res != DialogResult.Yes) return;

            _config.ResetToDefaults();
            string detected = DetectAssettoCorsaPath();
            if (!string.IsNullOrEmpty(detected)) _config.AcPath = detected;
            string defaultAs = GetDefaultManagedAssettoServerExe();
            if (File.Exists(defaultAs)) _config.AssettoServerPath = defaultAs;
            SaveConfig();

            // Sync Settings page UI
            _txtAcPath.Text = _config.AcPath;
            _txtPlayerName.Text = _config.PlayerName;
            _txtTeamName.Text = _config.TeamName;
            _txtSteamGuid.Text = _config.SteamGuid;
            _numSetDefaultPort.Value = _config.DefaultPort;
            _numSetDefaultHttpPort.Value = _config.DefaultHttpPort;
            _txtAssettoServerPath.Text = _config.AssettoServerPath;
            _cmbThemeMode.SelectedIndex = _config.DarkTheme ? 0 : 1;
            ApplyThemePalette(_config.DarkTheme);
            ApplyThemeToAllControls();
            _chkSetConfirmMod.Checked = _config.ConfirmBeforeInstallMod;
            _chkSetConfirmHost.Checked = _config.ConfirmBeforeHost;

            // Reset Single Player & Host UI controls to standard defaults
            _cmbSpMode.SelectedIndex = 1;
            _numSpPracticeMin.Value = 15; _numSpQualifyMin.Value = 10; _numSpRaceLaps.Value = 5;
            _numSpAiCount.Value = 7; _numSpAiLevel.Value = 92;
            _cmbSpAbs.SelectedIndex = 1; _cmbSpTc.SelectedIndex = 1;
            _numSpTyreWear.Value = 100; _numSpFuelRate.Value = 100; _numSpDamage.Value = 50;
            _chkSpPenalties.Checked = true; _numSpTyresOut.Value = 2;
            _chkSpStability.Checked = false; _chkSpAutoClutch.Checked = true; _chkSpBlankets.Checked = true;

            _numHostPort.Value = _config.DefaultPort;
            _numHostHttpPort.Value = _config.DefaultHttpPort;
            _numJoinPort.Value = _config.DefaultPort;
            _numJoinHttpPort.Value = _config.DefaultHttpPort;
            _cmbHostMode.SelectedIndex = 3;
            _numHostPracticeMin.Value = 15; _numHostQualifyMin.Value = 10; _numHostRaceLaps.Value = 5;
            _cmbHostAbs.SelectedIndex = 1; _cmbHostTc.SelectedIndex = 1;
            _numHostTyreWear.Value = 100; _numHostFuelRate.Value = 100; _numHostDamage.Value = 50;
            _numHostTyresOut.Value = 2;
            _chkHostStability.Checked = false; _chkHostAutoClutch.Checked = true; _chkHostAutoShifter.Checked = true; _chkHostBlankets.Checked = true;

            ScanContentAndRefreshUi();
            MessageBox.Show("已还原为原定默认设置！", "还原完成", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        // ============================================================
        // Host Car List Drawing & Selection
        // ============================================================
        private void OnDrawHostCarItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            CarInfo car = _lstHostCars.Items[e.Index] as CarInfo;
            if (car == null) return;

            float s = _currentDpi / 96f;
            float fontScale = _currentDpi / _primaryDpi;
            e.Graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            bool isChecked = _selectedHostCarIds.Contains(car.Id);
            Color rowBg = isChecked ? Color.FromArgb(40, 54, 74) : BgInput;
            using (SolidBrush bg = new SolidBrush(rowBg))
            {
                e.Graphics.FillRectangle(bg, e.Bounds);
            }

            int cbSize = ScalePx(14);
            int cbX = e.Bounds.X + ScalePx(6);
            int cbY = e.Bounds.Y + (e.Bounds.Height - cbSize) / 2;
            Rectangle cbRect = new Rectangle(cbX, cbY, cbSize, cbSize);
            using (Pen borderPen = new Pen(isChecked ? AccentGreen : TextMuted, Math.Max(1.2f, 1.5f * s)))
            {
                if (isChecked)
                {
                    using (SolidBrush fillBr = new SolidBrush(AccentGreen))
                    {
                        e.Graphics.FillRectangle(fillBr, cbRect);
                    }
                    using (Pen chkPen = new Pen(Color.White, Math.Max(1.6f, 2f * s)))
                    {
                        e.Graphics.DrawLine(chkPen, cbX + ScalePx(3), cbY + ScalePx(7), cbX + ScalePx(6), cbY + ScalePx(11));
                        e.Graphics.DrawLine(chkPen, cbX + ScalePx(6), cbY + ScalePx(11), cbX + ScalePx(11), cbY + ScalePx(4));
                    }
                }
                else
                {
                    e.Graphics.DrawRectangle(borderPen, cbRect);
                }
            }

            DrawOriginBadge(e.Graphics, car.Origin, e.Bounds.X + ScalePx(26), e.Bounds.Y, e.Bounds.Height);

            int textX = e.Bounds.X + ScalePx(92);
            using (SolidBrush brMain = new SolidBrush(TextPrimary))
            using (SolidBrush brSub = new SolidBrush(TextMuted))
            using (Font fMain = new Font("Microsoft YaHei UI", 8.8f * fontScale, isChecked ? FontStyle.Bold : FontStyle.Regular))
            using (Font fSub = new Font("Microsoft YaHei UI", 7.8f * fontScale, FontStyle.Regular))
            {
                SizeF sz = e.Graphics.MeasureString(car.DisplayName, fMain);
                float textY = e.Bounds.Y + (e.Bounds.Height - sz.Height) / 2f;
                e.Graphics.DrawString(car.DisplayName, fMain, brMain, textX, textY);
                if (textX + sz.Width + ScalePx(6) < e.Bounds.Right)
                {
                    string idTxt = " [" + car.Id + "]";
                    SizeF szSub = e.Graphics.MeasureString(idTxt, fSub);
                    float subY = e.Bounds.Y + (e.Bounds.Height - szSub.Height) / 2f;
                    e.Graphics.DrawString(idTxt, fSub, brSub, textX + sz.Width, subY);
                }
            }
        }

        private void OnHostCarListClick(object sender, MouseEventArgs e)
        {
            int idx = _lstHostCars.IndexFromPoint(e.Location);
            if (idx < 0 || idx >= _lstHostCars.Items.Count) return;
            CarInfo car = _lstHostCars.Items[idx] as CarInfo;
            if (car == null) return;

            if (_selectedHostCarIds.Contains(car.Id)) _selectedHostCarIds.Remove(car.Id);
            else _selectedHostCarIds.Add(car.Id);

            _lstHostCars.Invalidate();
            UpdateHostModWarning();
        }

        private void RefreshHostMyCarDropdown()
        {
            if (_cmbHostMyCar == null) return;
            CarInfo prev = _cmbHostMyCar.SelectedItem as CarInfo;
            string prevId = prev != null ? prev.Id : "";

            _cmbHostMyCar.Items.Clear();
            int restoreIdx = 0;
            int idx = 0;
            foreach (CarInfo c in _cars)
            {
                if (_selectedHostCarIds.Contains(c.Id))
                {
                    _cmbHostMyCar.Items.Add(c);
                    if (string.Equals(c.Id, prevId, StringComparison.OrdinalIgnoreCase)) restoreIdx = idx;
                    idx++;
                }
            }
            if (_cmbHostMyCar.Items.Count > 0) _cmbHostMyCar.SelectedIndex = restoreIdx;
        }

        private void UpdateHostModWarning()
        {
            RefreshHostMyCarDropdown();
            if (_lblHostModWarning == null) return;
            bool hasMod = false;
            TrackInfo track = _cmbHostTrack != null ? (_cmbHostTrack.SelectedItem as TrackInfo) : null;
            if (track != null && track.Origin == ContentOrigin.UserMod) hasMod = true;

            foreach (CarInfo c in _cars)
            {
                if (_selectedHostCarIds.Contains(c.Id) && c.Origin == ContentOrigin.UserMod)
                {
                    hasMod = true;
                    break;
                }
            }

            if (hasMod)
            {
                _lblHostModWarning.ForeColor = Color.FromArgb(216, 180, 254);
                _lblHostModWarning.Text = string.Format("已选车辆：{0} 辆 | ⚠ 包含用户 MOD，好友必须安装相同 MOD 才能进房", _selectedHostCarIds.Count);
            }
            else
            {
                _lblHostModWarning.ForeColor = TextMuted;
                _lblHostModWarning.Text = string.Format("已选车辆：{0} 辆 | 所选内容均为官方自带 / DLC", _selectedHostCarIds.Count);
            }
        }

        // ============================================================
        // MOD / AssettoServer / CSP Archive Drag & Drop Installer
        // ============================================================
        private void ExtractArchiveToDirectory(string archivePath, string destDir)
        {
            string ext = Path.GetExtension(archivePath).ToLowerInvariant();
            if (ext == ".zip")
            {
                ZipFile.ExtractToDirectory(archivePath, destDir);
            }
            else
            {
                string sevenZip = Find7ZipExecutable();
                if (!string.IsNullOrEmpty(sevenZip))
                {
                    ProcessStartInfo psi = new ProcessStartInfo(sevenZip, string.Format("x \"{0}\" -o\"{1}\" -y", archivePath, destDir));
                    psi.UseShellExecute = false;
                    psi.CreateNoWindow = true;
                    Process p = Process.Start(psi);
                    p.WaitForExit();
                    if (p.ExitCode != 0) throw new Exception("7-Zip 解压失败，退出码：" + p.ExitCode);
                }
                else
                {
                    throw new InvalidOperationException("当前系统未检测到 7-Zip，暂仅原生支持 .zip 格式压缩包。\r\n请下载 .zip 格式版本，或安装 7-Zip 后再导入。");
                }
            }
        }

        private void ProcessModArchiveInstall(string archivePath)
        {
            string tempRoot = Path.Combine(Path.GetTempPath(), "ACModInstall_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempRoot);

            try
            {
                Cursor = Cursors.WaitCursor;
                ExtractArchiveToDirectory(archivePath, tempRoot);
                Cursor = Cursors.Default;

                // 1. Auto-detect AssettoServer package (e.g. assetto-server-win-x64.zip)
                if (TryInstallAssettoServerFromStaging(tempRoot, Path.GetFileName(archivePath), true))
                {
                    return;
                }

                if (!ValidateAcExecutable()) return;

                // 2. Auto-detect Custom Shaders Patch (CSP) package (dwrite.dll + extension/)
                if (TryInstallCspFromStaging(tempRoot, Path.GetFileName(archivePath), true))
                {
                    return;
                }

                // 3. Standard Car / Track MOD detection
                List<ModInstallItem> items = DetectModItems(tempRoot);
                if (items.Count == 0)
                {
                    MessageBox.Show(
                        "未能在此压缩包中识别出神力科莎的【车辆/赛道 MOD】、【AssettoServer 服务端】或【CSP 补丁 (dwrite.dll)】。\r\n\r\n" +
                        "提示：若你下载的是 Linux/macOS 版服务端，请改下 assetto-server-win-x64.zip。",
                        "未识别的压缩包内容", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                bool approved = !_config.ConfirmBeforeInstallMod || ShowModInstallConfirmDialog(Path.GetFileName(archivePath), items);
                if (approved)
                {
                    int installedCount = 0;
                    foreach (ModInstallItem item in items)
                    {
                        string dest = Path.Combine(_config.AcPath, item.TargetRelPath);
                        CopyDirectoryRecursive(item.SourcePath, dest);
                        installedCount++;
                    }
                    ScanContentAndRefreshUi();
                    MessageBox.Show(string.Format("MOD 安装成功！共安装/更新 {0} 项内容，已刷新所有列表。", installedCount),
                        "安装完成", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (InvalidOperationException ioe)
            {
                Cursor = Cursors.Default;
                MessageBox.Show(ioe.Message, "不支持的压缩格式", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (Exception ex)
            {
                Cursor = Cursors.Default;
                MessageBox.Show("解析或安装压缩包时出错：\r\n" + ex.Message, "安装失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                Cursor = Cursors.Default;
                try { if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true); }
                catch { }
            }
        }

        // ============================================================
        // AI Multiplayer Setup Helpers & Interactive Step-by-Step Guide
        // ============================================================
        private string GetDefaultManagedAssettoServerDir()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"ACLanLauncher\AssettoServer");
        }

        private string GetDefaultManagedAssettoServerExe()
        {
            return Path.Combine(GetDefaultManagedAssettoServerDir(), "AssettoServer.exe");
        }

        private bool IsAssettoServerConfigured()
        {
            string p = (_config.AssettoServerPath ?? "").Trim();
            return !string.IsNullOrEmpty(p) && File.Exists(p);
        }

        private bool IsCspInstalled()
        {
            if (string.IsNullOrEmpty(_config.AcPath) || !Directory.Exists(_config.AcPath)) return false;
            string dwrite = Path.Combine(_config.AcPath, "dwrite.dll");
            string extDir = Path.Combine(_config.AcPath, "extension");
            return File.Exists(dwrite) && Directory.Exists(extDir);
        }

        private string DetectAspNetCoreRuntimeStatus(out bool isReady)
        {
            isReady = false;
            try
            {
                // If current AssettoServer folder bundles coreclr.dll (self-contained build), runtime is embedded
                if (IsAssettoServerConfigured())
                {
                    string srvDir = Path.GetDirectoryName(_config.AssettoServerPath);
                    if (!string.IsNullOrEmpty(srvDir) && File.Exists(Path.Combine(srvDir, "coreclr.dll")))
                    {
                        isReady = true;
                        return "服务端自带独立运行库 (Self-Contained)";
                    }
                }

                List<string> candidateRoots = new List<string>();
                string pf64 = Environment.GetEnvironmentVariable("ProgramW6432");
                if (!string.IsNullOrEmpty(pf64)) candidateRoots.Add(Path.Combine(pf64, @"dotnet\shared\Microsoft.AspNetCore.App"));
                string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
                if (!string.IsNullOrEmpty(pf)) candidateRoots.Add(Path.Combine(pf, @"dotnet\shared\Microsoft.AspNetCore.App"));
                string dotnetRoot = Environment.GetEnvironmentVariable("DOTNET_ROOT");
                if (!string.IsNullOrEmpty(dotnetRoot)) candidateRoots.Add(Path.Combine(dotnetRoot, @"shared\Microsoft.AspNetCore.App"));

                List<string> versions = new List<string>();
                foreach (string root in candidateRoots)
                {
                    if (Directory.Exists(root))
                    {
                        foreach (string sub in Directory.GetDirectories(root))
                        {
                            string v = Path.GetFileName(sub);
                            if (!string.IsNullOrEmpty(v) && !versions.Contains(v)) versions.Add(v);
                        }
                    }
                }

                if (versions.Count > 0)
                {
                    versions.Sort();
                    bool has8Plus = false;
                    foreach (string v in versions)
                    {
                        if (v.StartsWith("8.") || v.StartsWith("9.") || v.StartsWith("10.")) has8Plus = true;
                    }
                    if (has8Plus)
                    {
                        isReady = true;
                        return "ASP.NET Core " + versions[versions.Count - 1];
                    }
                    return "仅检测到旧版 (" + versions[versions.Count - 1] + ")，建议安装 .NET 8.0";
                }
            }
            catch { }
            return "未检测到 Microsoft.AspNetCore.App 8.0";
        }

        private bool HasTrackAiSpline(TrackInfo track)
        {
            if (track == null || string.IsNullOrEmpty(_config.AcPath)) return false;
            string trackRoot = Path.Combine(_config.AcPath, @"content\tracks\" + track.Id);
            if (!Directory.Exists(trackRoot)) return false;

            if (!string.IsNullOrEmpty(track.Config))
            {
                string cfgAi = Path.Combine(trackRoot, track.Config + @"\ai\fast_lane.ai");
                string cfgAip = Path.Combine(trackRoot, track.Config + @"\ai\fast_lane.aip");
                if (File.Exists(cfgAi) || File.Exists(cfgAip)) return true;
            }
            string rootAi = Path.Combine(trackRoot, @"ai\fast_lane.ai");
            string rootAip = Path.Combine(trackRoot, @"ai\fast_lane.aip");
            return File.Exists(rootAi) || File.Exists(rootAip);
        }

        private void OnServerEngineSelectionChanged(object sender, EventArgs e)
        {
            bool aiOn = (_cmbServerEngine != null && _cmbServerEngine.SelectedIndex == 1);
            if (_cmbHostAiDifficulty != null) _cmbHostAiDifficulty.Enabled = aiOn;
            if (_numHostAiCount != null) _numHostAiCount.Enabled = aiOn;

            if (_cmbHostMode != null)
            {
                if (aiOn)
                {
                    if (_cmbHostMode.Enabled) _savedHumanHostMode = _cmbHostMode.SelectedIndex;
                    _cmbHostMode.SelectedIndex = 0; // AssettoServer AI Traffic supports Practice mode only
                    _cmbHostMode.Enabled = false;
                    if (_numHostQualifyMin != null) _numHostQualifyMin.Enabled = false;
                    if (_numHostRaceLaps != null) _numHostRaceLaps.Enabled = false;
                }
                else
                {
                    _cmbHostMode.Enabled = true;
                    if (_savedHumanHostMode >= 0 && _savedHumanHostMode < _cmbHostMode.Items.Count)
                    {
                        _cmbHostMode.SelectedIndex = _savedHumanHostMode;
                    }
                    if (_numHostQualifyMin != null) _numHostQualifyMin.Enabled = true;
                    if (_numHostRaceLaps != null) _numHostRaceLaps.Enabled = true;
                }
            }
            UpdateHostAiStatusUi();
        }

        private void UpdateHostAiStatusUi()
        {
            if (_lblHostAiStatus == null) return;
            bool aiOn = (_cmbServerEngine != null && _cmbServerEngine.SelectedIndex == 1);
            if (!aiOn)
            {
                _lblHostAiStatus.ForeColor = TextMuted;
                _lblHostAiStatus.Text = "当前：纯真人联机。想加 AI 人机车流？点右侧【AI 人机安装教程】一键部署 →";
                return;
            }

            bool srvOk = IsAssettoServerConfigured();
            bool cspOk = IsCspInstalled();
            TrackInfo trk = _cmbHostTrack != null ? (_cmbHostTrack.SelectedItem as TrackInfo) : null;
            bool trkOk = (trk == null) || HasTrackAiSpline(trk);

            if (!srvOk)
            {
                _lblHostAiStatus.ForeColor = Color.FromArgb(245, 158, 11);
                _lblHostAiStatus.Text = "⚠ 尚未绑定 AssettoServer！下载后点右侧【AI 人机安装教程】一键自动安装 →";
            }
            else if (!cspOk)
            {
                _lblHostAiStatus.ForeColor = Color.FromArgb(245, 158, 11);
                _lblHostAiStatus.Text = "⚠ 服务端已就绪，但本机尚未安装 CSP 补丁！请点右侧按钮一键安装 CSP →";
            }
            else if (!trkOk)
            {
                _lblHostAiStatus.ForeColor = Color.FromArgb(245, 158, 11);
                _lblHostAiStatus.Text = "⚠ 当前赛道缺少 AI 路线 (fast_lane.ai)，请更换自带/DLC 赛道或首都高 SRP 含 AI 图";
            }
            else
            {
                _lblHostAiStatus.ForeColor = AccentGreen;
                _lblHostAiStatus.Text = "✔ AI 车流环境已就绪（服务端 + CSP + 赛道 AI 路线齐全，赛程已锁定为无限练习）";
            }
        }

        private bool TryInstallAssettoServerFromStaging(string stagingRoot, string sourceLabel, bool confirmFirst)
        {
            string[] asExes = Directory.GetFiles(stagingRoot, "AssettoServer.exe", SearchOption.AllDirectories);
            if (asExes == null || asExes.Length == 0) return false;

            string srcDir = Path.GetDirectoryName(asExes[0]);
            string destDir = GetDefaultManagedAssettoServerDir();
            string destExe = Path.Combine(destDir, "AssettoServer.exe");

            if (confirmFirst)
            {
                DialogResult dr = MessageBox.Show(
                    string.Format("检测到【AssettoServer 联机 AI 服务端】安装包：\r\n{0}\r\n\r\n" +
                    "是否自动解压安装到独立安全目录（避免污染神力科莎根目录）：\r\n{1}\r\n并自动绑定到启动器？",
                    sourceLabel, destDir),
                    "识别到 AssettoServer 服务端", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (dr != DialogResult.Yes) return true;
            }

            StopServerProcess();
            try
            {
                foreach (Process p in Process.GetProcessesByName("AssettoServer"))
                {
                    try { p.Kill(); p.WaitForExit(1500); } catch { }
                }
            }
            catch { }

            if (!Directory.Exists(destDir)) Directory.CreateDirectory(destDir);
            CopyDirectoryRecursive(srcDir, destDir);

            _config.AssettoServerPath = destExe;
            if (_txtAssettoServerPath != null) _txtAssettoServerPath.Text = destExe;
            SaveConfig();
            UpdateHostAiStatusUi();
            RefreshDiagnostics();

            MessageBox.Show(
                "AssettoServer 服务端已自动解压安装并完成绑定！\r\n\r\n" +
                "安装位置：" + destExe + "\r\n\r\n" +
                "下一步提醒：\r\n" +
                "1. 确保房主与进房好友均已安装【CSP 补丁 (dwrite.dll)】；\r\n" +
                "2. 若开服秒退，请在《AI 安装教程》第 2 步安装微软 .NET 8 运行库。",
                "AssettoServer 一键部署完成", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return true;
        }

        private bool TryInstallCspFromStaging(string stagingRoot, string sourceLabel, bool confirmFirst)
        {
            string[] dwrites = Directory.GetFiles(stagingRoot, "dwrite.dll", SearchOption.AllDirectories);
            string cspRoot = null;
            if (dwrites != null)
            {
                foreach (string dw in dwrites)
                {
                    string dir = Path.GetDirectoryName(dw);
                    if (!string.IsNullOrEmpty(dir) && Directory.Exists(Path.Combine(dir, "extension")))
                    {
                        cspRoot = dir;
                        break;
                    }
                }
            }
            if (string.IsNullOrEmpty(cspRoot)) return false;

            if (!ValidateAcExecutable()) return true;

            if (IsGameProcessRunning())
            {
                MessageBox.Show("检测到神力科莎 (acs.exe) 正在运行，文件被占用。\r\n请先关闭游戏后再安装 CSP 补丁！",
                    "请先关闭游戏", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return true;
            }

            if (confirmFirst)
            {
                DialogResult dr = MessageBox.Show(
                    string.Format("检测到【CSP 补丁 (Custom Shaders Patch)】安装包：\r\n{0}\r\n\r\n" +
                    "是否将 dwrite.dll 与 extension 文件夹自动安装到神力科莎根目录：\r\n{1} ？\r\n（这是开启与加入 AI 车流联机房的全员必备补丁）",
                    sourceLabel, _config.AcPath),
                    "识别到 CSP 补丁包", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (dr != DialogResult.Yes) return true;
            }

            File.Copy(Path.Combine(cspRoot, "dwrite.dll"), Path.Combine(_config.AcPath, "dwrite.dll"), true);
            CopyDirectoryRecursive(Path.Combine(cspRoot, "extension"), Path.Combine(_config.AcPath, "extension"));

            UpdateHostAiStatusUi();
            RefreshDiagnostics();

            MessageBox.Show(
                "CSP 补丁 (Custom Shaders Patch) 已成功安装到神力科莎根目录！\r\n\r\n" +
                "提示：如果好友也要进你的 AI 人机房，把这个压缩包发给好友，让好友直接拖进启动器即可一键安装！",
                "CSP 补丁安装成功", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return true;
        }

        private string FindRecentDownloadedFile(string[] wildcardPatterns)
        {
            List<string> searchDirs = new List<string>();
            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrEmpty(userProfile))
            {
                searchDirs.Add(Path.Combine(userProfile, "Downloads"));
            }
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            if (!string.IsNullOrEmpty(desktop))
            {
                searchDirs.Add(desktop);
            }

            FileInfo best = null;
            foreach (string dir in searchDirs)
            {
                if (!Directory.Exists(dir)) continue;
                foreach (string pat in wildcardPatterns)
                {
                    try
                    {
                        foreach (string f in Directory.GetFiles(dir, pat, SearchOption.TopDirectoryOnly))
                        {
                            string ext = Path.GetExtension(f).ToLowerInvariant();
                            if (ext != ".zip" && ext != ".7z" && ext != ".rar") continue;
                            FileInfo fi = new FileInfo(f);
                            if (best == null || fi.LastWriteTimeUtc > best.LastWriteTimeUtc)
                            {
                                best = fi;
                            }
                        }
                    }
                    catch { }
                }
            }
            return best != null ? best.FullName : "";
        }

        private void PromptSelectOrImportAssettoServer(bool autoScanDownloadsFirst)
        {
            if (autoScanDownloadsFirst)
            {
                string autoFound = FindRecentDownloadedFile(new string[] { "*assetto*server*win*", "*assetto*server*", "*AssettoServer*" });
                if (!string.IsNullOrEmpty(autoFound))
                {
                    if (autoFound.IndexOf("linux", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        autoFound.IndexOf("osx", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        MessageBox.Show(
                            "在你的下载目录中发现了：\r\n" + Path.GetFileName(autoFound) + "\r\n\r\n" +
                            "注意：这是 Linux / macOS 版本的服务端，无法在 Windows 运行！\r\n请重新下载文件名包含 win-x64 的【assetto-server-win-x64.zip】。",
                            "下错系统版本啦", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                    else
                    {
                        DialogResult ask = MessageBox.Show(
                            "自动在你的【下载 / 桌面】文件夹中找到了安装包：\r\n" + autoFound + "\r\n\r\n" +
                            "点击【是】立即自动解压到安全目录并完成绑定（推荐）；\r\n" +
                            "点击【否】手动浏览选择其他位置的文件；\r\n" +
                            "点击【取消】返回。",
                            "发现已下载的 AssettoServer 压缩包", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                        if (ask == DialogResult.Cancel) return;
                        if (ask == DialogResult.Yes)
                        {
                            ProcessModArchiveInstall(autoFound);
                            return;
                        }
                    }
                }
            }

            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Title = autoScanDownloadsFirst
                    ? "请选择下载好的 assetto-server-win-x64.zip 压缩包（或已解压的 AssettoServer.exe）"
                    : "选择 AssettoServer.exe 或其压缩包 (.zip/.7z/.rar)";
                ofd.Filter = "AssettoServer 压缩包或程序 (*.zip;*.7z;*.rar;AssettoServer.exe)|*.zip;*.7z;*.rar;AssettoServer.exe|可执行文件 (*.exe)|*.exe|所有文件 (*.*)|*.*";
                if (ofd.ShowDialog(this) != DialogResult.OK) return;

                string picked = ofd.FileName;
                string ext = Path.GetExtension(picked).ToLowerInvariant();
                if (ext == ".zip" || ext == ".7z" || ext == ".rar")
                {
                    ProcessModArchiveInstall(picked);
                    return;
                }

                // User picked an .exe directly
                string pickedDir = Path.GetDirectoryName(picked) ?? "";
                string acDirTrim = (_config.AcPath ?? "").TrimEnd('\\', '/');
                string pickedDirTrim = pickedDir.TrimEnd('\\', '/');
                if (!string.IsNullOrEmpty(acDirTrim) && string.Equals(pickedDirTrim, acDirTrim, StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show(
                        "⚠ 警告：检测到你把 AssettoServer 解压到了《神力科莎》游戏根目录！\r\n\r\n" +
                        "官方明确禁止将 AssettoServer 直接混入游戏根目录（其自带的 steam_api64.dll 会与游戏本体冲突）。\r\n" +
                        "请将 assetto-server-win-x64.zip 重新导入（直接拖进本启动器即可自动装到独立目录），并在 Steam 验证一次游戏完整性。",
                        "目录冲突风险提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                _config.AssettoServerPath = picked;
                if (_txtAssettoServerPath != null) _txtAssettoServerPath.Text = picked;
                SaveConfig();
                UpdateHostAiStatusUi();
                RefreshDiagnostics();
                MessageBox.Show("已成功绑定 AssettoServer 路径：\r\n" + picked, "绑定成功", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void PromptSelectOrImportCsp(bool autoScanDownloadsFirst)
        {
            if (!ValidateAcExecutable()) return;

            if (autoScanDownloadsFirst)
            {
                string autoFound = FindRecentDownloadedFile(new string[] { "*lights-patch*", "*lights_patch*", "*custom*shaders*patch*", "*csp*" });
                if (!string.IsNullOrEmpty(autoFound))
                {
                    DialogResult ask = MessageBox.Show(
                        "自动在你的【下载 / 桌面】文件夹中找到了 CSP 补丁压缩包：\r\n" + autoFound + "\r\n\r\n" +
                        "点击【是】立即自动将 dwrite.dll 与 extension 安装到神力科莎根目录；\r\n" +
                        "点击【否】手动浏览选择其他位置的文件；\r\n" +
                        "点击【取消】返回。",
                        "发现已下载的 CSP 补丁包", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                    if (ask == DialogResult.Cancel) return;
                    if (ask == DialogResult.Yes)
                    {
                        ProcessModArchiveInstall(autoFound);
                        return;
                    }
                }
            }

            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Title = "请选择下载好的 CSP 补丁压缩包 (如 lights-patch-v0.2.xx.zip) 或解压出的 dwrite.dll";
                ofd.Filter = "CSP 补丁压缩包或 dwrite.dll (*.zip;*.7z;*.rar;dwrite.dll)|*.zip;*.7z;*.rar;dwrite.dll|所有文件 (*.*)|*.*";
                if (ofd.ShowDialog(this) != DialogResult.OK) return;

                string picked = ofd.FileName;
                if (string.Equals(Path.GetFileName(picked), "dwrite.dll", StringComparison.OrdinalIgnoreCase))
                {
                    string parent = Path.GetDirectoryName(picked);
                    if (!string.IsNullOrEmpty(parent) && Directory.Exists(Path.Combine(parent, "extension")))
                    {
                        TryInstallCspFromStaging(parent, picked, true);
                        return;
                    }
                    MessageBox.Show("所选 dwrite.dll 同级目录下未找到 extension 文件夹，请直接选择完整的 CSP .zip 压缩包导入！",
                        "文件不完整", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                ProcessModArchiveInstall(picked);
            }
        }

        private void ShowAiSetupGuideDialog()
        {
            Form dlg = new Form();
            dlg.AutoScaleMode = AutoScaleMode.None;
            dlg.AutoScroll = true;
            dlg.Text = "联机 AI 人机 (AssettoServer 车流模式) 保姆级安装教程与一键部署";
            dlg.ClientSize = new Size(780, 650);
            dlg.StartPosition = FormStartPosition.CenterParent;
            dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
            dlg.MaximizeBox = false;
            dlg.MinimizeBox = false;
            dlg.BackColor = BgDark;
            dlg.ForeColor = TextPrimary;
            dlg.Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Regular);

            // Top Banner
            Panel header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = 62;
            header.BackColor = BgCard;

            Panel purpleBar = new Panel();
            purpleBar.Dock = DockStyle.Left;
            purpleBar.Width = 5;
            purpleBar.BackColor = AccentPurple;
            header.Controls.Add(purpleBar);

            Label lblTitle = new Label();
            lblTitle.Text = "联机 AI 人机 (AssettoServer 车流模式) 保姆级安装与一键部署";
            lblTitle.Font = new Font("Microsoft YaHei UI", 12f, FontStyle.Bold);
            lblTitle.ForeColor = TextPrimary;
            lblTitle.Location = new Point(18, 10);
            lblTitle.AutoSize = true;
            header.Controls.Add(lblTitle);

            Label lblSub = new Label();
            lblSub.Text = "下载完压缩包不知道干什么？按下面 3 步点【自动扫描下载夹 / 一键安装】，启动器全自动帮你解压并配置！";
            lblSub.Font = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Regular);
            lblSub.ForeColor = TextMuted;
            lblSub.Location = new Point(20, 36);
            lblSub.AutoSize = true;
            header.Controls.Add(lblSub);
            dlg.Controls.Add(header);

            // Live Environment Status Card
            Panel cardStatus = new Panel();
            cardStatus.Location = new Point(14, 70);
            cardStatus.Size = new Size(752, 124);
            cardStatus.BackColor = BgCard;
            cardStatus.BorderStyle = BorderStyle.FixedSingle;

            Label lblStatHead = new Label();
            lblStatHead.Text = "本机 AI 联机环境实时自检（全绿即可直接开服）：";
            lblStatHead.Font = new Font("Microsoft YaHei UI", 9.2f, FontStyle.Bold);
            lblStatHead.ForeColor = TextPrimary;
            lblStatHead.Location = new Point(12, 8);
            lblStatHead.AutoSize = true;
            cardStatus.Controls.Add(lblStatHead);

            Label lblChk1 = new Label(); lblChk1.Location = new Point(14, 34); lblChk1.Size = new Size(724, 20);
            Label lblChk2 = new Label(); lblChk2.Location = new Point(14, 55); lblChk2.Size = new Size(724, 20);
            Label lblChk3 = new Label(); lblChk3.Location = new Point(14, 76); lblChk3.Size = new Size(724, 20);
            Label lblChk4 = new Label(); lblChk4.Location = new Point(14, 97); lblChk4.Size = new Size(724, 20);
            cardStatus.Controls.Add(lblChk1);
            cardStatus.Controls.Add(lblChk2);
            cardStatus.Controls.Add(lblChk3);
            cardStatus.Controls.Add(lblChk4);

            Color warnColor = Color.FromArgb(245, 158, 11);
            Action refreshWizardChecks = delegate() {
                bool srvOk = IsAssettoServerConfigured();
                lblChk1.ForeColor = srvOk ? AccentGreen : warnColor;
                lblChk1.Text = srvOk
                    ? ("✔ [房主必装] 1. AssettoServer 服务端：已就绪 (" + _config.AssettoServerPath + ")")
                    : "✖ [房主必装] 1. AssettoServer 服务端：未安装（下载 win-x64.zip 后点下方【步骤 1 一键安装】自动搞定）";

                bool netOk;
                string netMsg = DetectAspNetCoreRuntimeStatus(out netOk);
                lblChk2.ForeColor = netOk ? AccentGreen : warnColor;
                lblChk2.Text = netOk
                    ? ("✔ [房主必装] 2. 微软 .NET 8 服务端运行库：已就绪 (" + netMsg + ")")
                    : ("⚠ [房主必装] 2. 微软 .NET 8 服务端运行库：" + netMsg + "（若开服秒退请按【步骤 2】安装）");

                bool cspOk = IsCspInstalled();
                lblChk3.ForeColor = cspOk ? AccentGreen : warnColor;
                lblChk3.Text = cspOk
                    ? "✔ [全员必装] 3. CSP 补丁 (dwrite.dll + extension)：本机已安装（提醒：进房好友也必须装 CSP）"
                    : "✖ [全员必装] 3. CSP 补丁 (Custom Shaders Patch)：本机未安装（下载后点下方【步骤 3 一键安装】）";

                TrackInfo trk = _cmbHostTrack != null ? (_cmbHostTrack.SelectedItem as TrackInfo) : null;
                if (trk == null)
                {
                    lblChk4.ForeColor = TextMuted;
                    lblChk4.Text = "• [当前赛道] 4. 赛道 AI 路线检测：尚未在联机主持页选择赛道";
                }
                else
                {
                    bool trkAi = HasTrackAiSpline(trk);
                    lblChk4.ForeColor = trkAi ? AccentGreen : warnColor;
                    lblChk4.Text = trkAi
                        ? ("✔ [当前赛道] 4. 赛道 AI 路线 (fast_lane.ai)：【" + trk.DisplayName + "】支持 AI 车流")
                        : ("⚠ [当前赛道] 4. 赛道 AI 路线：【" + trk.DisplayName + "】无 AI 路线文件，开服前请换自带/DLC/SRP 等地图");
                }
                UpdateHostAiStatusUi();
            };

            Button btnRefreshStat = CreateStyledButton("刷新检测", BtnNeutral, 650, 5, 88, 24);
            btnRefreshStat.Font = new Font("Microsoft YaHei UI", 8.2f, FontStyle.Bold);
            btnRefreshStat.Click += new EventHandler(delegate(object s, EventArgs e) { refreshWizardChecks(); });
            cardStatus.Controls.Add(btnRefreshStat);
            dlg.Controls.Add(cardStatus);

            // Step 1 Card: AssettoServer
            Panel step1 = new Panel();
            step1.Location = new Point(14, 202);
            step1.Size = new Size(752, 108);
            step1.BackColor = BgCard;
            step1.BorderStyle = BorderStyle.FixedSingle;

            Label s1Title = new Label();
            s1Title.Text = "【步骤 1 · 仅房主需要】下载并一键安装 AssettoServer 服务端（进房好友不用装）";
            s1Title.Font = new Font("Microsoft YaHei UI", 9.3f, FontStyle.Bold);
            s1Title.ForeColor = AccentBlue;
            s1Title.Location = new Point(12, 7);
            s1Title.AutoSize = true;
            step1.Controls.Add(s1Title);

            Label s1Desc = new Label();
            s1Desc.Text = "① 点【1. 打开下载页】，在网页下方 Assets 里下载 assetto-server-win-x64.zip（认准 win-x64，不要下 linux/osx，也别手动放进游戏目录）。\r\n" +
                          "② 下载完不知道干什么？不用自己解压！直接点【2. 自动扫描下载夹 / 一键导入安装】，自动解压到独立安全目录并绑定好路径！";
            s1Desc.Font = new Font("Microsoft YaHei UI", 8.2f, FontStyle.Regular);
            s1Desc.ForeColor = TextPrimary;
            s1Desc.Location = new Point(12, 30);
            s1Desc.Size = new Size(728, 38);
            step1.Controls.Add(s1Desc);

            Button btnS1Dl = CreateStyledButton("1. 打开下载页 (下 win-x64.zip) ↗", AccentBlue, 12, 72, 214, 28);
            btnS1Dl.Font = new Font("Microsoft YaHei UI", 8.4f, FontStyle.Bold);
            btnS1Dl.Click += new EventHandler(delegate(object s, EventArgs e) {
                try { Process.Start(new ProcessStartInfo("https://github.com/compujuckel/AssettoServer/releases/latest") { UseShellExecute = true }); }
                catch { }
            });
            step1.Controls.Add(btnS1Dl);

            Button btnS1Auto = CreateStyledButton("2. 自动扫描“下载”夹 / 选择压缩包一键安装", AccentGreen, 234, 72, 272, 28);
            btnS1Auto.Font = new Font("Microsoft YaHei UI", 8.4f, FontStyle.Bold);
            btnS1Auto.Click += new EventHandler(delegate(object s, EventArgs e) {
                PromptSelectOrImportAssettoServer(true);
                refreshWizardChecks();
            });
            step1.Controls.Add(btnS1Auto);

            Button btnS1Pick = CreateStyledButton("手动选已有 exe", BtnNeutral, 514, 72, 114, 28);
            btnS1Pick.Font = new Font("Microsoft YaHei UI", 8.2f, FontStyle.Bold);
            btnS1Pick.Click += new EventHandler(delegate(object s, EventArgs e) {
                PromptSelectOrImportAssettoServer(false);
                refreshWizardChecks();
            });
            step1.Controls.Add(btnS1Pick);

            Button btnS1Open = CreateStyledButton("打开服务端目录", BtnNeutral, 634, 72, 106, 28);
            btnS1Open.Font = new Font("Microsoft YaHei UI", 8.2f, FontStyle.Bold);
            btnS1Open.Click += new EventHandler(delegate(object s, EventArgs e) {
                string dir = IsAssettoServerConfigured() ? Path.GetDirectoryName(_config.AssettoServerPath) : GetDefaultManagedAssettoServerDir();
                OpenFolderSafe(dir);
            });
            step1.Controls.Add(btnS1Open);
            dlg.Controls.Add(step1);

            // Step 2 Card: ASP.NET Core Runtime 8.0
            Panel step2 = new Panel();
            step2.Location = new Point(14, 318);
            step2.Size = new Size(752, 84);
            step2.BackColor = BgCard;
            step2.BorderStyle = BorderStyle.FixedSingle;

            Label s2Title = new Label();
            s2Title.Text = "【步骤 2 · 仅房主需要】检查微软 ASP.NET Core Runtime 8.0 运行库（进房好友不用装）";
            s2Title.Font = new Font("Microsoft YaHei UI", 9.3f, FontStyle.Bold);
            s2Title.ForeColor = AccentBlue;
            s2Title.Location = new Point(12, 7);
            s2Title.AutoSize = true;
            step2.Controls.Add(s2Title);

            Label s2Desc = new Label();
            s2Desc.Text = "AssettoServer 需要微软 .NET 8 运行环境才能启动。如果上方第 2 项显示“未检测到”或开服后秒退，请点右侧按钮打开微软官网，\r\n在【ASP.NET Core Runtime 8.0】下点击下载 Windows【Hosting Bundle】或【x64】安装包，双击装完后点上方“刷新检测”。";
            s2Desc.Font = new Font("Microsoft YaHei UI", 8.2f, FontStyle.Regular);
            s2Desc.ForeColor = TextPrimary;
            s2Desc.Location = new Point(12, 30);
            s2Desc.Size = new Size(532, 44);
            step2.Controls.Add(s2Desc);

            Button btnS2Dl = CreateStyledButton("打开微软 .NET 8 下载页 ↗", AccentBlue, 552, 34, 188, 34);
            btnS2Dl.Font = new Font("Microsoft YaHei UI", 8.6f, FontStyle.Bold);
            btnS2Dl.Click += new EventHandler(delegate(object s, EventArgs e) {
                try { Process.Start(new ProcessStartInfo("https://dotnet.microsoft.com/zh-cn/download/dotnet/8.0") { UseShellExecute = true }); }
                catch { }
            });
            step2.Controls.Add(btnS2Dl);
            dlg.Controls.Add(step2);

            // Step 3 Card: CSP (Host + All Friends)
            Panel step3 = new Panel();
            step3.Location = new Point(14, 410);
            step3.Size = new Size(752, 108);
            step3.BackColor = BgCard;
            step3.BorderStyle = BorderStyle.FixedSingle;

            Label s3Title = new Label();
            s3Title.Text = "【步骤 3 · 房主 + 所有进房好友必装】安装 CSP 补丁 (Custom Shaders Patch)";
            s3Title.Font = new Font("Microsoft YaHei UI", 9.3f, FontStyle.Bold);
            s3Title.ForeColor = AccentPurple;
            s3Title.Location = new Point(12, 7);
            s3Title.AutoSize = true;
            step3.Controls.Add(s3Title);

            Label s3Desc = new Label();
            s3Desc.Text = "① 原版客户端无法同步 AI 车流，房主和每位进房好友都必须装 CSP！点【1. 打开 CSP 官网】下载最新包 (lights-patch-v0.2.xx.zip)。\r\n" +
                          "② 下载完同样不用手动解压找目录！点【2. 自动扫描下载夹 / 一键安装 CSP】，自动把 dwrite.dll 与 extension 装入游戏根目录！";
            s3Desc.Font = new Font("Microsoft YaHei UI", 8.2f, FontStyle.Regular);
            s3Desc.ForeColor = TextPrimary;
            s3Desc.Location = new Point(12, 30);
            s3Desc.Size = new Size(728, 38);
            step3.Controls.Add(s3Desc);

            Button btnS3Dl = CreateStyledButton("1. 打开 CSP 官网下载补丁 ↗", AccentBlue, 12, 72, 214, 28);
            btnS3Dl.Font = new Font("Microsoft YaHei UI", 8.4f, FontStyle.Bold);
            btnS3Dl.Click += new EventHandler(delegate(object s, EventArgs e) {
                try { Process.Start(new ProcessStartInfo("https://acstuff.club/patch/") { UseShellExecute = true }); }
                catch { }
            });
            step3.Controls.Add(btnS3Dl);

            Button btnS3Auto = CreateStyledButton("2. 自动扫描“下载”夹 / 选择 CSP 压缩包一键安装", AccentGreen, 234, 72, 296, 28);
            btnS3Auto.Font = new Font("Microsoft YaHei UI", 8.4f, FontStyle.Bold);
            btnS3Auto.Click += new EventHandler(delegate(object s, EventArgs e) {
                PromptSelectOrImportCsp(true);
                refreshWizardChecks();
            });
            step3.Controls.Add(btnS3Auto);

            Button btnS3OpenAc = CreateStyledButton("打开游戏根目录", BtnNeutral, 538, 72, 120, 28);
            btnS3OpenAc.Font = new Font("Microsoft YaHei UI", 8.2f, FontStyle.Bold);
            btnS3OpenAc.Click += new EventHandler(delegate(object s, EventArgs e) {
                OpenFolderSafe(_config.AcPath);
            });
            step3.Controls.Add(btnS3OpenAc);
            dlg.Controls.Add(step3);

            // Step 4 Card: How to Host & Join
            Panel step4 = new Panel();
            step4.Location = new Point(14, 526);
            step4.Size = new Size(752, 74);
            step4.BackColor = BgCard;
            step4.BorderStyle = BorderStyle.FixedSingle;

            Label s4Title = new Label();
            s4Title.Text = "【步骤 4 · 正式开服与好友进房流程】";
            s4Title.Font = new Font("Microsoft YaHei UI", 9.2f, FontStyle.Bold);
            s4Title.ForeColor = AccentGreen;
            s4Title.Location = new Point(12, 6);
            s4Title.AutoSize = true;
            step4.Controls.Add(s4Title);

            Label s4Desc = new Label();
            s4Desc.Text = "1) 房主点下方【切换到 AI 车流模式】，选一条带 AI 路线的赛道（原版/DLC 赛道或首都高 SRP 含 AI 版）并勾选车辆（同时作为玩家车与 AI 车流）；\r\n" +
                          "2) 设好 AI 难度与数量 → 点【启动本地联机房】→ 房主点【本机一键加入】；好友装好 CSP 与相同车辆/地图 MOD 后在【加入房间】直接进房即可！";
            s4Desc.Font = new Font("Microsoft YaHei UI", 8.1f, FontStyle.Regular);
            s4Desc.ForeColor = TextPrimary;
            s4Desc.Location = new Point(12, 28);
            s4Desc.Size = new Size(728, 40);
            step4.Controls.Add(s4Desc);
            dlg.Controls.Add(step4);

            // Footer
            Label lblFootTip = new Label();
            lblFootTip.Text = "小贴士：以后下载的任何 MOD / AssettoServer / CSP 压缩包，直接拖入主窗口也能自动识别安装！";
            lblFootTip.Font = new Font("Microsoft YaHei UI", 8.1f, FontStyle.Regular);
            lblFootTip.ForeColor = TextMuted;
            lblFootTip.Location = new Point(14, 614);
            lblFootTip.AutoSize = true;
            dlg.Controls.Add(lblFootTip);

            Button btnUseAiNow = CreateStyledButton("切换到 AI 车流模式", AccentGreen, 502, 608, 152, 32);
            btnUseAiNow.Click += new EventHandler(delegate(object s, EventArgs e) {
                if (_cmbServerEngine != null) _cmbServerEngine.SelectedIndex = 1;
                SwitchPage(2);
                dlg.DialogResult = DialogResult.OK;
                dlg.Close();
            });
            dlg.Controls.Add(btnUseAiNow);

            Button btnClose = CreateStyledButton("关闭", BtnNeutral, 662, 608, 104, 32);
            btnClose.DialogResult = DialogResult.Cancel;
            dlg.Controls.Add(btnClose);
            dlg.CancelButton = btnClose;

            refreshWizardChecks();
            using (DpiScaler dlgScaler = new DpiScaler(dlg, new Size(780, 650), Size.Empty))
            {
                dlgScaler.ApplyDpi(_currentDpi, false, null);
                dlg.ShowDialog(this);
            }
        }

        private string Find7ZipExecutable()
        {
            string[] candidates = new string[] { @"C:\Program Files\7-Zip\7z.exe", @"C:\Program Files (x86)\7-Zip\7z.exe" };
            foreach (string c in candidates) { if (File.Exists(c)) return c; }
            return "";
        }

        private List<ModInstallItem> DetectModItems(string stagingRoot)
        {
            List<ModInstallItem> results = new List<ModInstallItem>();
            HashSet<string> seenTargets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            JavaScriptSerializer serializer = new JavaScriptSerializer();

            foreach (string uiCar in Directory.GetFiles(stagingRoot, "ui_car.json", SearchOption.AllDirectories))
            {
                string uiDir = Path.GetDirectoryName(uiCar);
                if (!string.Equals(Path.GetFileName(uiDir), "ui", StringComparison.OrdinalIgnoreCase)) continue;
                string carDir = Path.GetDirectoryName(uiDir);
                string carId = Path.GetFileName(carDir);
                string rel = @"content\cars\" + carId;
                if (seenTargets.Contains(rel)) continue;
                seenTargets.Add(rel);

                string carName = carId;
                string brand = "";
                string author = "";
                try
                {
                    Dictionary<string, object> obj = serializer.Deserialize<Dictionary<string, object>>(File.ReadAllText(uiCar, Encoding.UTF8));
                    if (obj != null)
                    {
                        if (obj.ContainsKey("name") && obj["name"] != null) carName = obj["name"].ToString().Trim();
                        if (obj.ContainsKey("brand") && obj["brand"] != null) brand = obj["brand"].ToString().Trim();
                        if (obj.ContainsKey("author") && obj["author"] != null) author = obj["author"].ToString().Trim();
                    }
                }
                catch { }

                ModInstallItem item = new ModInstallItem();
                item.Kind = "车辆 MOD";
                item.Id = carId;
                item.Name = string.IsNullOrEmpty(brand) ? carName : (brand + " - " + carName);
                item.Author = string.IsNullOrEmpty(author) ? "未知作者" : author;
                item.SourcePath = carDir;
                item.TargetRelPath = rel;
                item.AlreadyExists = Directory.Exists(Path.Combine(_config.AcPath, rel));
                results.Add(item);
            }

            foreach (string uiTrack in Directory.GetFiles(stagingRoot, "ui_track.json", SearchOption.AllDirectories))
            {
                string parentDir = Path.GetDirectoryName(uiTrack);
                string trackDir = null;
                if (string.Equals(Path.GetFileName(parentDir), "ui", StringComparison.OrdinalIgnoreCase))
                {
                    trackDir = Path.GetDirectoryName(parentDir);
                }
                else
                {
                    string maybeUi = Path.GetDirectoryName(parentDir);
                    if (maybeUi != null && string.Equals(Path.GetFileName(maybeUi), "ui", StringComparison.OrdinalIgnoreCase))
                    {
                        trackDir = Path.GetDirectoryName(maybeUi);
                    }
                }
                if (string.IsNullOrEmpty(trackDir)) continue;

                string trackId = Path.GetFileName(trackDir);
                string rel = @"content\tracks\" + trackId;
                if (seenTargets.Contains(rel)) continue;
                seenTargets.Add(rel);

                string trackName = trackId;
                string author = "";
                try
                {
                    Dictionary<string, object> obj = serializer.Deserialize<Dictionary<string, object>>(File.ReadAllText(uiTrack, Encoding.UTF8));
                    if (obj != null)
                    {
                        if (obj.ContainsKey("name") && obj["name"] != null) trackName = obj["name"].ToString().Trim();
                        if (obj.ContainsKey("author") && obj["author"] != null) author = obj["author"].ToString().Trim();
                    }
                }
                catch { }

                ModInstallItem item = new ModInstallItem();
                item.Kind = "赛道 MOD";
                item.Id = trackId;
                item.Name = trackName;
                item.Author = string.IsNullOrEmpty(author) ? "未知作者" : author;
                item.SourcePath = trackDir;
                item.TargetRelPath = rel;
                item.AlreadyExists = Directory.Exists(Path.Combine(_config.AcPath, rel));
                results.Add(item);
            }

            foreach (string dir in Directory.GetDirectories(stagingRoot, "cars", SearchOption.AllDirectories))
            {
                foreach (string sub in Directory.GetDirectories(dir))
                {
                    string carId = Path.GetFileName(sub);
                    string rel = @"content\cars\" + carId;
                    if (seenTargets.Contains(rel)) continue;
                    seenTargets.Add(rel);
                    ModInstallItem item = new ModInstallItem();
                    item.Kind = "车辆补丁/涂装";
                    item.Id = carId;
                    item.Name = carId;
                    item.Author = "补丁包";
                    item.SourcePath = sub;
                    item.TargetRelPath = rel;
                    item.AlreadyExists = Directory.Exists(Path.Combine(_config.AcPath, rel));
                    results.Add(item);
                }
            }

            foreach (string dir in Directory.GetDirectories(stagingRoot, "tracks", SearchOption.AllDirectories))
            {
                foreach (string sub in Directory.GetDirectories(dir))
                {
                    string trackId = Path.GetFileName(sub);
                    string rel = @"content\tracks\" + trackId;
                    if (seenTargets.Contains(rel)) continue;
                    seenTargets.Add(rel);
                    ModInstallItem item = new ModInstallItem();
                    item.Kind = "赛道补丁";
                    item.Id = trackId;
                    item.Name = trackId;
                    item.Author = "补丁包";
                    item.SourcePath = sub;
                    item.TargetRelPath = rel;
                    item.AlreadyExists = Directory.Exists(Path.Combine(_config.AcPath, rel));
                    results.Add(item);
                }
            }

            return results;
        }

        private bool ShowModInstallConfirmDialog(string archiveName, List<ModInstallItem> items)
        {
            Form dlg = new Form();
            dlg.AutoScaleMode = AutoScaleMode.None;
            dlg.AutoScroll = true;
            dlg.Text = "检测到 MOD 压缩包 - 确认安装";
            dlg.ClientSize = new Size(624, 405);
            dlg.StartPosition = FormStartPosition.CenterParent;
            dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
            dlg.MaximizeBox = false;
            dlg.MinimizeBox = false;
            dlg.BackColor = BgDark;
            dlg.ForeColor = TextPrimary;
            dlg.Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Regular);

            Label lblHead = new Label();
            lblHead.Text = "是否安装压缩包：" + archiveName + " ？";
            lblHead.Font = new Font("Microsoft YaHei UI", 11.5f, FontStyle.Bold);
            lblHead.ForeColor = TextPrimary;
            lblHead.Location = new Point(20, 18);
            lblHead.AutoSize = true;
            dlg.Controls.Add(lblHead);

            Label lblTarget = new Label();
            lblTarget.Text = "安装目录：" + _config.AcPath;
            lblTarget.Font = new Font("Microsoft YaHei UI", 8.8f, FontStyle.Regular);
            lblTarget.ForeColor = TextMuted;
            lblTarget.Location = new Point(22, 48);
            lblTarget.AutoSize = true;
            dlg.Controls.Add(lblTarget);

            ListView lv = new ListView();
            lv.Location = new Point(20, 78);
            lv.Size = new Size(584, 252);
            lv.View = View.Details;
            lv.FullRowSelect = true;
            lv.BackColor = BgInput;
            lv.ForeColor = TextPrimary;
            lv.BorderStyle = BorderStyle.FixedSingle;
            lv.Columns.Add("类型", 90);
            lv.Columns.Add("名称", 190);
            lv.Columns.Add("文件夹 ID", 120);
            lv.Columns.Add("作者", 90);
            lv.Columns.Add("状态", 80);

            foreach (ModInstallItem it in items)
            {
                ListViewItem lvi = new ListViewItem(it.Kind);
                lvi.SubItems.Add(it.Name);
                lvi.SubItems.Add(it.Id);
                lvi.SubItems.Add(it.Author);
                lvi.SubItems.Add(it.AlreadyExists ? "覆盖更新" : "全新安装");
                lv.Items.Add(lvi);
            }
            dlg.Controls.Add(lv);

            Button btnOk = CreateStyledButton("确认安装 MOD", AccentGreen, 344, 348, 136, 40);
            btnOk.DialogResult = DialogResult.OK;
            dlg.Controls.Add(btnOk);

            Button btnCancel = CreateStyledButton("取消", Color.FromArgb(55, 65, 81), 492, 348, 112, 40);
            btnCancel.DialogResult = DialogResult.Cancel;
            dlg.Controls.Add(btnCancel);

            dlg.AcceptButton = btnOk;
            dlg.CancelButton = btnCancel;
            using (DpiScaler dlgScaler = new DpiScaler(dlg, new Size(624, 405), Size.Empty))
            {
                dlgScaler.ApplyDpi(_currentDpi, false, null);
                return dlg.ShowDialog(this) == DialogResult.OK;
            }
        }

        private void CopyDirectoryRecursive(string sourceDir, string targetDir)
        {
            if (!Directory.Exists(targetDir)) Directory.CreateDirectory(targetDir);
            foreach (string file in Directory.GetFiles(sourceDir))
            {
                File.Copy(file, Path.Combine(targetDir, Path.GetFileName(file)), true);
            }
            foreach (string subDir in Directory.GetDirectories(sourceDir))
            {
                CopyDirectoryRecursive(subDir, Path.Combine(targetDir, Path.GetFileName(subDir)));
            }
        }

        // ============================================================
        // Content Scanning & Refreshing
        // ============================================================
        private void ScanContentAndRefreshUi()
        {
            _cars.Clear();
            _tracks.Clear();

            bool valid = !string.IsNullOrEmpty(_config.AcPath) && File.Exists(Path.Combine(_config.AcPath, "acs.exe"));
            if (valid)
            {
                _lblStatusBadge.Text = "● 已检测到神力科莎 (Steam)";
                _lblStatusBadge.ForeColor = AccentGreen;
                ScanCars();
                ScanTracks();
            }
            else
            {
                _lblStatusBadge.Text = "● 未检测到游戏目录，请在“启动器设置”中指定";
                _lblStatusBadge.ForeColor = AccentRed;
            }

            if (_selectedHostCarIds.Count == 0 && _cars.Count > 0) _selectedHostCarIds.Add(_cars[0].Id);

            RefreshSpCarDropdown();
            RefreshSpTrackDropdown();
            RefreshHostTrackDropdown();
            RefreshHostCarList();
            RefreshModsListView();

            _cmbJoinCar.Items.Clear();
            foreach (CarInfo c in _cars) _cmbJoinCar.Items.Add(c);
            if (_cmbJoinCar.Items.Count > 0) _cmbJoinCar.SelectedIndex = 0;

            int baseCars = _cars.Count(delegate(CarInfo c) { return c.Origin == ContentOrigin.BaseGame; });
            int dlcCars = _cars.Count(delegate(CarInfo c) { return c.Origin == ContentOrigin.OfficialDlc; });
            int modCars = _cars.Count(delegate(CarInfo c) { return c.Origin == ContentOrigin.UserMod; });
            int baseTracks = _tracks.Count(delegate(TrackInfo t) { return t.Origin == ContentOrigin.BaseGame; });
            int dlcTracks = _tracks.Count(delegate(TrackInfo t) { return t.Origin == ContentOrigin.OfficialDlc; });
            int modTracks = _tracks.Count(delegate(TrackInfo t) { return t.Origin == ContentOrigin.UserMod; });

            string serverExe = string.IsNullOrEmpty(_config.AcPath) ? "" : Path.Combine(_config.AcPath, @"server\acServer.exe");
            bool hasServer = !string.IsNullOrEmpty(serverExe) && File.Exists(serverExe);

            _lblHomeStats.Text = string.Format(
                "游戏路径：{0}    |    联机服务端 (acServer.exe)：{1}\r\n" +
                "车辆库：共 {2} 辆（自带 {3} / 官方DLC {4} / 用户MOD {5}）    |    赛道库：共 {6} 条布局（自带 {7} / 官方DLC {8} / 用户MOD {9}）",
                string.IsNullOrEmpty(_config.AcPath) ? "未配置" : _config.AcPath,
                hasServer ? "可用" : "未找到",
                _cars.Count, baseCars, dlcCars, modCars,
                _tracks.Count, baseTracks, dlcTracks, modTracks
            );
            UpdateHostModWarning();
            RefreshDiagnostics();
        }

        private string BuildRoomContentTags(string trackId, string[] carIds)
        {
            List<string> mods = new List<string>();
            List<string> dlcs = new List<string>();

            if (!string.IsNullOrEmpty(trackId))
            {
                TrackInfo localTrack = _tracks.FirstOrDefault(delegate(TrackInfo t) {
                    return string.Equals(t.Id, trackId, StringComparison.OrdinalIgnoreCase);
                });
                ContentOrigin tOrigin = localTrack != null ? localTrack.Origin : ContentClassifier.ClassifyTrack(trackId, "");
                string tName = localTrack != null ? localTrack.DisplayName : trackId;
                if (tOrigin == ContentOrigin.UserMod) mods.Add("赛道:" + tName);
                else if (tOrigin == ContentOrigin.OfficialDlc) dlcs.Add("赛道:" + tName);
            }

            if (carIds != null)
            {
                foreach (string rawId in carIds)
                {
                    string id = rawId.Trim();
                    if (string.IsNullOrEmpty(id)) continue;
                    CarInfo localCar = _cars.FirstOrDefault(delegate(CarInfo c) {
                        return string.Equals(c.Id, id, StringComparison.OrdinalIgnoreCase);
                    });
                    ContentOrigin cOrigin = localCar != null ? localCar.Origin : ContentClassifier.ClassifyCar(id, "");
                    string cName = localCar != null ? localCar.DisplayName : id;
                    if (cOrigin == ContentOrigin.UserMod) { if (!mods.Contains(cName)) mods.Add(cName); }
                    else if (cOrigin == ContentOrigin.OfficialDlc) { if (!dlcs.Contains(cName)) dlcs.Add(cName); }
                }
            }

            List<string> parts = new List<string>();
            if (mods.Count > 0) parts.Add("MOD: " + string.Join(", ", mods.ToArray()));
            if (dlcs.Count > 0) parts.Add("DLC: " + string.Join(", ", dlcs.ToArray()));
            if (parts.Count == 0) return "仅游戏自带 (无额外DLC/MOD)";
            return string.Join(" | ", parts.ToArray());
        }

        private void RefreshSpCarDropdown()
        {
            if (_cmbSpCar == null) return;
            int filterIdx = _cmbSpCarFilter != null ? _cmbSpCarFilter.SelectedIndex : 0;
            _cmbSpCar.Items.Clear();
            foreach (CarInfo c in _cars) { if (MatchesOriginFilter(c.Origin, filterIdx)) _cmbSpCar.Items.Add(c); }
            if (_cmbSpCar.Items.Count > 0) _cmbSpCar.SelectedIndex = 0;
            else _cmbSpSkin.Items.Clear();
        }

        private void RefreshSpTrackDropdown()
        {
            if (_cmbSpTrack == null) return;
            int filterIdx = _cmbSpTrackFilter != null ? _cmbSpTrackFilter.SelectedIndex : 0;
            _cmbSpTrack.Items.Clear();
            foreach (TrackInfo t in _tracks) { if (MatchesOriginFilter(t.Origin, filterIdx)) _cmbSpTrack.Items.Add(t); }
            if (_cmbSpTrack.Items.Count > 0) _cmbSpTrack.SelectedIndex = 0;
        }

        private void RefreshHostTrackDropdown()
        {
            if (_cmbHostTrack == null) return;
            int filterIdx = _cmbHostTrackFilter != null ? _cmbHostTrackFilter.SelectedIndex : 0;
            _cmbHostTrack.Items.Clear();
            foreach (TrackInfo t in _tracks) { if (MatchesOriginFilter(t.Origin, filterIdx)) _cmbHostTrack.Items.Add(t); }
            if (_cmbHostTrack.Items.Count > 0) _cmbHostTrack.SelectedIndex = 0;
            UpdateHostModWarning();
            UpdateHostAiStatusUi();
        }

        private void RefreshHostCarList()
        {
            if (_lstHostCars == null) return;
            string kw = _txtCarSearch != null ? _txtCarSearch.Text.Trim() : "";
            int filterIdx = _cmbHostCarFilter != null ? _cmbHostCarFilter.SelectedIndex : 0;

            _lstHostCars.BeginUpdate();
            _lstHostCars.Items.Clear();
            foreach (CarInfo c in _cars)
            {
                if (!MatchesOriginFilter(c.Origin, filterIdx)) continue;
                if (!string.IsNullOrEmpty(kw) &&
                    c.DisplayName.IndexOf(kw, StringComparison.OrdinalIgnoreCase) < 0 &&
                    c.Id.IndexOf(kw, StringComparison.OrdinalIgnoreCase) < 0) continue;
                _lstHostCars.Items.Add(c);
            }
            _lstHostCars.EndUpdate();
        }

        private void ScanCars()
        {
            string carsDir = Path.Combine(_config.AcPath, @"content\cars");
            if (!Directory.Exists(carsDir)) return;
            JavaScriptSerializer serializer = new JavaScriptSerializer();

            foreach (string dir in Directory.GetDirectories(carsDir))
            {
                string id = Path.GetFileName(dir);
                CarInfo car = new CarInfo();
                car.Id = id;
                car.Name = id;
                car.FolderPath = dir;
                string author = "";

                string uiJson = Path.Combine(dir, @"ui\ui_car.json");
                if (File.Exists(uiJson))
                {
                    try
                    {
                        Dictionary<string, object> obj = serializer.Deserialize<Dictionary<string, object>>(File.ReadAllText(uiJson, Encoding.UTF8));
                        if (obj != null)
                        {
                            if (obj.ContainsKey("name") && obj["name"] != null) car.Name = obj["name"].ToString().Trim();
                            if (obj.ContainsKey("brand") && obj["brand"] != null) car.Brand = obj["brand"].ToString().Trim();
                            if (obj.ContainsKey("author") && obj["author"] != null) author = obj["author"].ToString().Trim();
                        }
                    }
                    catch { }
                }

                car.Author = author;
                car.Origin = ContentClassifier.ClassifyCar(id, author);

                string skinsDir = Path.Combine(dir, "skins");
                if (Directory.Exists(skinsDir))
                {
                    foreach (string sDir in Directory.GetDirectories(skinsDir)) car.Skins.Add(Path.GetFileName(sDir));
                }
                _cars.Add(car);
            }
            _cars.Sort(delegate(CarInfo a, CarInfo b) {
                int cmp = a.Origin.CompareTo(b.Origin);
                return cmp != 0 ? cmp : string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase);
            });
        }

        private void ScanTracks()
        {
            string tracksDir = Path.Combine(_config.AcPath, @"content\tracks");
            if (!Directory.Exists(tracksDir)) return;
            JavaScriptSerializer serializer = new JavaScriptSerializer();

            foreach (string dir in Directory.GetDirectories(tracksDir))
            {
                string id = Path.GetFileName(dir);
                string uiDir = Path.Combine(dir, "ui");
                string rootJson = Path.Combine(uiDir, "ui_track.json");

                if (File.Exists(rootJson))
                {
                    string author = "";
                    TrackInfo t = new TrackInfo();
                    t.Id = id; t.Config = ""; t.FolderPath = dir;
                    t.Name = ReadTrackMeta(rootJson, id, serializer, out author);
                    t.Author = author;
                    t.Origin = ContentClassifier.ClassifyTrack(id, author);
                    _tracks.Add(t);
                }
                else if (Directory.Exists(uiDir))
                {
                    string[] subDirs = Directory.GetDirectories(uiDir);
                    if (subDirs.Length > 0)
                    {
                        foreach (string sub in subDirs)
                        {
                            string cfg = Path.GetFileName(sub);
                            string subJson = Path.Combine(sub, "ui_track.json");
                            string author = "";
                            TrackInfo t = new TrackInfo();
                            t.Id = id; t.Config = cfg; t.FolderPath = dir;
                            t.Name = File.Exists(subJson) ? ReadTrackMeta(subJson, id + " - " + cfg, serializer, out author) : (id + " - " + cfg);
                            t.Author = author;
                            t.Origin = ContentClassifier.ClassifyTrack(id, author);
                            _tracks.Add(t);
                        }
                    }
                    else
                    {
                        TrackInfo t = new TrackInfo();
                        t.Id = id; t.Config = ""; t.Name = id; t.FolderPath = dir;
                        t.Origin = ContentClassifier.ClassifyTrack(id, "");
                        _tracks.Add(t);
                    }
                }
            }
            _tracks.Sort(delegate(TrackInfo a, TrackInfo b) {
                int cmp = a.Origin.CompareTo(b.Origin);
                return cmp != 0 ? cmp : string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase);
            });
        }

        private string ReadTrackMeta(string jsonPath, string fallback, JavaScriptSerializer serializer, out string author)
        {
            author = "";
            try
            {
                Dictionary<string, object> obj = serializer.Deserialize<Dictionary<string, object>>(File.ReadAllText(jsonPath, Encoding.UTF8));
                if (obj != null)
                {
                    if (obj.ContainsKey("author") && obj["author"] != null) author = obj["author"].ToString().Trim();
                    if (obj.ContainsKey("name") && obj["name"] != null) return obj["name"].ToString().Trim();
                }
            }
            catch { }
            return fallback;
        }

        private void OnSpCarChanged(object sender, EventArgs e)
        {
            _cmbSpSkin.Items.Clear();
            CarInfo car = _cmbSpCar.SelectedItem as CarInfo;
            if (car == null) return;
            foreach (string s in car.Skins) _cmbSpSkin.Items.Add(s);
            if (_cmbSpSkin.Items.Count > 0) _cmbSpSkin.SelectedIndex = 0;
        }

        private void OnLaunchSteamClick(object sender, EventArgs e)
        {
            try { Process.Start(new ProcessStartInfo("steam://rungameid/244210") { UseShellExecute = true }); }
            catch (Exception ex) { MessageBox.Show("无法调用 Steam 启动：\r\n" + ex.Message, "启动失败", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private void OnLaunchOriginalClick(object sender, EventArgs e)
        {
            string exe = Path.Combine(_config.AcPath, "AssettoCorsa.exe");
            if (!File.Exists(exe))
            {
                MessageBox.Show("未找到 AssettoCorsa.exe，请在“启动器设置”中检查游戏目录。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = _config.AcPath, UseShellExecute = true });
        }

        private string DetectOrGenerateSteamGuid()
        {
            // 1. Read active logged-in Steam user from HKCU\Software\Valve\Steam\ActiveProcess\ActiveUser
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam\ActiveProcess"))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("ActiveUser");
                        if (val != null)
                        {
                            long steam32 = Convert.ToInt64(val);
                            if (steam32 > 0)
                            {
                                return (76561197960265728L + steam32).ToString();
                            }
                        }
                    }
                }
            }
            catch { }

            // 2. Fallback: parse Steam\config\loginusers.vdf for first 17-digit Steam64 ID
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
                {
                    if (key != null)
                    {
                        object sp = key.GetValue("SteamPath");
                        if (sp != null)
                        {
                            string vdf = Path.Combine(sp.ToString().Replace('/', '\\'), @"config\loginusers.vdf");
                            if (File.Exists(vdf))
                            {
                                string txt = File.ReadAllText(vdf, Encoding.UTF8);
                                Match m = Regex.Match(txt, "\"(7656119\\d{10})\"");
                                if (m.Success) return m.Groups[1].Value;
                            }
                        }
                    }
                }
            }
            catch { }

            // 3. Deterministic fallback 17-digit numeric GUID for LAN
            int hash = Math.Abs((Environment.MachineName + "_" + Environment.UserName).GetHashCode()) % 900000000 + 100000000;
            return "76561198" + hash.ToString("D9");
        }

        private void ResolveTrackAndConfigFromServerString(string rawTrack, out string trackId, out string trackConfig)
        {
            trackId = rawTrack ?? "";
            trackConfig = "";
            if (string.IsNullOrEmpty(rawTrack)) return;

            // Check exact match in scanned tracks first
            foreach (TrackInfo t in _tracks)
            {
                string combined = string.IsNullOrEmpty(t.Config) ? t.Id : (t.Id + "-" + t.Config);
                if (string.Equals(combined, rawTrack, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(t.FullKey, rawTrack, StringComparison.OrdinalIgnoreCase))
                {
                    trackId = t.Id;
                    trackConfig = t.Config ?? "";
                    return;
                }
            }

            // Fallback split on '-' if folder exists
            int dash = rawTrack.IndexOf('-');
            if (dash > 0)
            {
                string candidateId = rawTrack.Substring(0, dash);
                string candidateCfg = rawTrack.Substring(dash + 1);
                if (!string.IsNullOrEmpty(_config.AcPath) && Directory.Exists(Path.Combine(_config.AcPath, @"content\tracks\" + candidateId)))
                {
                    trackId = candidateId;
                    trackConfig = candidateCfg;
                }
            }
        }

        private void WriteRemoteRaceIni(string ip, int port, int httpPort, string carId, string trackId, string trackConfig, string password, string serverName)
        {
            string cfgDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), @"Assetto Corsa\cfg");
            if (!Directory.Exists(cfgDir)) Directory.CreateDirectory(cfgDir);
            string raceIni = Path.Combine(cfgDir, "race.ini");

            string guid = string.IsNullOrWhiteSpace(_config.SteamGuid) ? DetectOrGenerateSteamGuid() : _config.SteamGuid.Trim();
            string skin = "";
            CarInfo carObj = _cars.FirstOrDefault(delegate(CarInfo c) { return string.Equals(c.Id, carId, StringComparison.OrdinalIgnoreCase); });
            if (carObj != null && carObj.Skins.Count > 0) skin = carObj.Skins[0];

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("[REMOTE]");
            sb.AppendLine("ACTIVE=1");
            sb.AppendLine("SERVER_IP=" + ip);
            sb.AppendLine("SERVER_PORT=" + port);
            sb.AppendLine("SERVER_HTTP_PORT=" + httpPort);
            sb.AppendLine("SERVER_NAME=" + (serverName ?? "AC LAN Room"));
            sb.AppendLine("NAME=" + _config.PlayerName);
            sb.AppendLine("TEAM=" + _config.TeamName);
            sb.AppendLine("GUID=" + guid);
            sb.AppendLine("REQUESTED_CAR=" + carId);
            sb.AppendLine("PASSWORD=" + (password ?? ""));
            sb.AppendLine();
            sb.AppendLine("[RACE]");
            sb.AppendLine("TRACK=" + (trackId ?? ""));
            sb.AppendLine("CONFIG_TRACK=" + (trackConfig ?? ""));
            sb.AppendLine("MODEL=" + carId);
            sb.AppendLine("CARS=1");
            sb.AppendLine("AI_LEVEL=95");
            sb.AppendLine("DRIFT_MODE=0");
            sb.AppendLine("FIXED_SETUP=0");
            sb.AppendLine("PENALTIES=1");
            sb.AppendLine();
            sb.AppendLine("[CAR_0]");
            sb.AppendLine("SETUP=");
            sb.AppendLine("SKIN=" + skin);
            sb.AppendLine("MODEL=-");
            sb.AppendLine("MODEL_CONFIG=");
            sb.AppendLine("BALLAST=0");
            sb.AppendLine("RESTRICTOR=0");
            sb.AppendLine("DRIVER_NAME=" + _config.PlayerName);
            sb.AppendLine("NATIONALITY=CHN");
            sb.AppendLine("NATION_CODE=CHN");
            sb.AppendLine();
            sb.AppendLine("[SESSION_0]");
            sb.AppendLine("NAME=Multiplayer");
            sb.AppendLine("TYPE=1");
            sb.AppendLine("DURATION_MINUTES=0");
            sb.AppendLine("SPAWN_SET=PIT");

            File.WriteAllText(raceIni, sb.ToString(), new UTF8Encoding(false));
        }

        private void UpdateClientAutoShifterAssist(bool autoShifter)
        {
            try
            {
                string cfgDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), @"Assetto Corsa\cfg");
                if (!Directory.Exists(cfgDir)) Directory.CreateDirectory(cfgDir);
                string assistsIni = Path.Combine(cfgDir, "assists.ini");
                string val = autoShifter ? "1" : "0";
                if (File.Exists(assistsIni))
                {
                    string text = File.ReadAllText(assistsIni, Encoding.UTF8);
                    if (Regex.IsMatch(text, @"AUTO_SHIFTER\s*="))
                    {
                        text = Regex.Replace(text, @"AUTO_SHIFTER\s*=\s*\d+", "AUTO_SHIFTER=" + val);
                    }
                    else
                    {
                        text = text + "\r\nAUTO_SHIFTER=" + val + "\r\n";
                    }
                    File.WriteAllText(assistsIni, text, new UTF8Encoding(false));
                }
                else
                {
                    StringBuilder sb = new StringBuilder();
                    sb.AppendLine("[ASSISTS]");
                    sb.AppendLine("AUTO_SHIFTER=" + val);
                    sb.AppendLine("AUTO_CLUTCH=1");
                    sb.AppendLine("ABS=1");
                    sb.AppendLine("TRACTION_CONTROL=1");
                    File.WriteAllText(assistsIni, sb.ToString(), new UTF8Encoding(false));
                }
            }
            catch { }
        }

        private bool ValidateAcExecutable()
        {
            if (string.IsNullOrEmpty(_config.AcPath) || !File.Exists(Path.Combine(_config.AcPath, "acs.exe")))
            {
                MessageBox.Show("未找到 acs.exe，请先在“启动器设置”中设置正确的神力科莎安装目录。", "未找到游戏", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            return true;
        }

        private void EnsureSteamAppIdFile()
        {
            try
            {
                if (string.IsNullOrEmpty(_config.AcPath) || !Directory.Exists(_config.AcPath)) return;
                string appIdFile = Path.Combine(_config.AcPath, "steam_appid.txt");
                bool needWrite = true;
                if (File.Exists(appIdFile))
                {
                    string existing = File.ReadAllText(appIdFile, Encoding.ASCII).Trim();
                    if (existing == "244210") needWrite = false;
                }
                if (needWrite)
                {
                    File.WriteAllText(appIdFile, "244210", Encoding.ASCII);
                }
            }
            catch { }
        }

        private void LaunchAcsExe()
        {
            try
            {
                // Auto-create steam_appid.txt (244210) AND pass SteamAppId env var so Steam never
                // intercepts acs.exe and redirects back to the vanilla AssettoCorsa.exe launcher.
                EnsureSteamAppIdFile();

                if (Process.GetProcessesByName("steam").Length == 0)
                {
                    DialogResult st = MessageBox.Show(
                        "检测到 Steam 客户端当前未在运行！\r\n神力科莎需要保持 Steam 登录运行才能直接进入比赛/联机房。\r\n\r\n点击【是】仍尝试直接启动游戏；点击【否】先去打开 Steam。",
                        "Steam 未运行提醒", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                    if (st != DialogResult.Yes) return;
                }

                string acsPath = Path.Combine(_config.AcPath, "acs.exe");
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo(acsPath);
                    psi.WorkingDirectory = _config.AcPath;
                    psi.UseShellExecute = false;
                    psi.EnvironmentVariables["SteamAppId"] = "244210";
                    psi.EnvironmentVariables["SteamGameId"] = "244210";
                    Process.Start(psi);
                }
                catch
                {
                    ProcessStartInfo fallback = new ProcessStartInfo(acsPath);
                    fallback.WorkingDirectory = _config.AcPath;
                    fallback.UseShellExecute = true;
                    Process.Start(fallback);
                }
                UpdateGameRunningUi();
            }
            catch (Exception ex)
            {
                MessageBox.Show("启动 acs.exe 失败：\r\n" + ex.Message, "启动失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private bool IsGameProcessRunning()
        {
            try
            {
                if (Process.GetProcessesByName("acs").Length > 0) return true;
                if (Process.GetProcessesByName("acs_x86").Length > 0) return true;
            }
            catch { }
            return false;
        }

        private void CloseRunningGame()
        {
            try
            {
                List<Process> procs = new List<Process>();
                procs.AddRange(Process.GetProcessesByName("acs"));
                procs.AddRange(Process.GetProcessesByName("acs_x86"));
                foreach (Process p in procs)
                {
                    try
                    {
                        if (!p.HasExited)
                        {
                            p.CloseMainWindow();
                            if (!p.WaitForExit(1500))
                            {
                                p.Kill();
                            }
                        }
                    }
                    catch { }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("关闭游戏时出错：\r\n" + ex.Message, "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            UpdateGameRunningUi();
        }

        private void OnGameWatchTimerTick(object sender, EventArgs e)
        {
            UpdateGameRunningUi();
        }

        private void UpdateGameRunningUi()
        {
            bool running = IsGameProcessRunning();
            if (running == _isGameRunning && _btnStartSp != null && _btnStartSp.Tag != null) return;
            _isGameRunning = running;

            Color activeColor = Color.FromArgb(217, 119, 6);
            if (_btnStartSp != null)
            {
                _btnStartSp.Tag = "init";
                _btnStartSp.Text = running ? "游戏已启动（点击关闭游戏）" : "开始本地单人游戏 (acs.exe)";
                _btnStartSp.BackColor = running ? activeColor : AccentRed;
            }
            if (_btnJoinServer != null)
            {
                _btnJoinServer.Text = running ? "游戏已启动（点击关闭游戏）" : "立即直连加入比赛 (acs.exe)";
                _btnJoinServer.BackColor = running ? activeColor : AccentRed;
            }
            if (_btnJoinOwnServer != null)
            {
                _btnJoinOwnServer.Text = running ? "游戏已启动（点击关闭）" : "本机一键加入";
                _btnJoinOwnServer.BackColor = running ? activeColor : AccentBlue;
            }
        }

        // ============================================================
        // LAN Host Server Start / Confirmation / Stop
        // ============================================================
        private void OnStartServerClick(object sender, EventArgs e)
        {
            if (!ValidateAcExecutable()) return;
            bool useAssettoServer = (_cmbServerEngine != null && _cmbServerEngine.SelectedIndex == 1);
            string serverDir;
            string serverExe;
            if (useAssettoServer)
            {
                serverExe = (_config.AssettoServerPath ?? "").Trim();
                if (string.IsNullOrEmpty(serverExe) || !File.Exists(serverExe))
                {
                    DialogResult guideRes = MessageBox.Show(
                        "你选择了【AssettoServer (AI 车流模式)】，但尚未绑定 AssettoServer.exe！\r\n\r\n" +
                        "如果你已经下载了压缩包但不知道怎么装（或还没下载），请点击【是】打开《联机 AI 人机保姆级安装与一键导入向导》！\r\n" +
                        "（点击【否】可直接手动浏览已有的 AssettoServer.exe）",
                        "尚未完成 AI 服务端部署", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Information);
                    if (guideRes == DialogResult.Cancel) return;
                    if (guideRes == DialogResult.Yes)
                    {
                        ShowAiSetupGuideDialog();
                        serverExe = (_config.AssettoServerPath ?? "").Trim();
                        if (string.IsNullOrEmpty(serverExe) || !File.Exists(serverExe)) return;
                    }
                    else
                    {
                        PromptSelectOrImportAssettoServer(false);
                        serverExe = (_config.AssettoServerPath ?? "").Trim();
                        if (string.IsNullOrEmpty(serverExe) || !File.Exists(serverExe)) return;
                    }
                }
                serverDir = Path.GetDirectoryName(serverExe);
            }
            else
            {
                serverDir = Path.Combine(_config.AcPath, "server");
                serverExe = Path.Combine(serverDir, "acServer.exe");
                if (!File.Exists(serverExe))
                {
                    MessageBox.Show("未找到 server\\acServer.exe，请在 Steam 中验证游戏完整性。", "缺少服务端", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
            }

            TrackInfo track = _cmbHostTrack.SelectedItem as TrackInfo;
            if (track == null)
            {
                MessageBox.Show("请选择一条赛道。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (useAssettoServer && !HasTrackAiSpline(track))
            {
                DialogResult noAiRes = MessageBox.Show(
                    string.Format("当前所选赛道【{0}】不包含 AI 行驶路线文件 (ai\\fast_lane.ai)！\r\n\r\n" +
                    "AssettoServer 开启 AI 人机车流时，赛道必须带有 AI 路线（所有游戏自带/官方 DLC 赛道，以及首都高 SRP 含 AI 版均自带该文件），否则服务端可能直接报错停止或刷不出 AI。\r\n\r\n" +
                    "建议点【否】返回更换赛道；是否仍要强行尝试启动？", track.DisplayName),
                    "当前赛道缺少 AI 路线", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (noAiRes != DialogResult.Yes) return;
            }

            List<CarInfo> selectedCars = _cars.Where(delegate(CarInfo c) { return _selectedHostCarIds.Contains(c.Id); }).ToList();
            if (selectedCars.Count == 0)
            {
                MessageBox.Show("请至少勾选 1 辆允许进入房间的车辆。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string roomName = string.IsNullOrWhiteSpace(_txtRoomName.Text) ? "AC LAN Room" : _txtRoomName.Text.Trim();
            int maxClients = (int)_numMaxClients.Value;
            int port = (int)_numHostPort.Value;
            int httpPort = (int)_numHostHttpPort.Value;
            string pwd = _chkHostUsePassword.Checked ? _txtHostPassword.Text.Trim() : "";
            if (_chkHostUsePassword.Checked && string.IsNullOrEmpty(pwd))
            {
                MessageBox.Show("你已勾选“设置服务器密码”，请输入密码或取消勾选。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            string weather = _cmbHostWeather.SelectedItem != null ? _cmbHostWeather.SelectedItem.ToString() : "3_clear";
            int sunAngle = GetSunAngleFromIndex(_cmbHostTime.SelectedIndex);
            string baseTags = BuildRoomContentTags(track.Id, selectedCars.Select(delegate(CarInfo c) { return c.Id; }).ToArray());
            string contentTags = useAssettoServer ? ("[AI车流·需CSP] " + baseTags) : baseTags;

            if (_config.ConfirmBeforeHost)
            {
                if (!ShowStartServerConfirmDialog(roomName, track, selectedCars, maxClients, port, httpPort, !string.IsNullOrEmpty(pwd), weather, contentTags))
                {
                    return;
                }
            }

            try
            {
                string cfgDir = Path.Combine(serverDir, "cfg");
                if (!Directory.Exists(cfgDir)) Directory.CreateDirectory(cfgDir);

                string carIdsJoined = string.Join(";", selectedCars.Select(delegate(CarInfo c) { return c.Id; }).ToArray());

                StringBuilder sc = new StringBuilder();
                sc.AppendLine("[SERVER]");
                sc.AppendLine("NAME=" + roomName);
                sc.AppendLine("CARS=" + carIdsJoined);
                sc.AppendLine("CONFIG_TRACK=" + (track.Config ?? ""));
                sc.AppendLine("TRACK=" + track.Id);
                sc.AppendLine("SUN_ANGLE=" + sunAngle);
                sc.AppendLine("PASSWORD=" + pwd);
                sc.AppendLine("ADMIN_PASSWORD=admin123");
                sc.AppendLine("UDP_PORT=" + port);
                sc.AppendLine("TCP_PORT=" + port);
                sc.AppendLine("HTTP_PORT=" + httpPort);
                sc.AppendLine("MAX_BALLAST_KG=0");
                sc.AppendLine("QUALIFY_MAX_WAIT_PERC=120");
                sc.AppendLine("RACE_PIT_WINDOW_START=0");
                sc.AppendLine("RACE_PIT_WINDOW_END=0");
                sc.AppendLine("REVERSED_GRID_RACE_POSITIONS=0");
                sc.AppendLine("LOCKED_ENTRY_LIST=0");
                sc.AppendLine("PICKUP_MODE_ENABLED=1");
                sc.AppendLine("LOOP_MODE=1");
                sc.AppendLine("SLEEP_TIME=1");
                sc.AppendLine("CLIENT_SEND_INTERVAL_HZ=18");
                sc.AppendLine("SEND_BUFFER_SIZE=0");
                sc.AppendLine("RECV_BUFFER_SIZE=0");
                sc.AppendLine("RACE_OVER_TIME=60");
                sc.AppendLine("KICK_QUORUM=85");
                sc.AppendLine("VOTING_QUORUM=80");
                sc.AppendLine("VOTE_DURATION=20");
                sc.AppendLine("BLACKLIST_MODE=1");
                sc.AppendLine("FUEL_RATE=" + (int)_numHostFuelRate.Value);
                sc.AppendLine("DAMAGE_MULTIPLIER=" + (int)_numHostDamage.Value);
                sc.AppendLine("TYRE_WEAR_RATE=" + (int)_numHostTyreWear.Value);
                sc.AppendLine("ALLOWED_TYRES_OUT=" + (int)_numHostTyresOut.Value);
                sc.AppendLine("ABS_ALLOWED=" + _cmbHostAbs.SelectedIndex);
                sc.AppendLine("TC_ALLOWED=" + _cmbHostTc.SelectedIndex);
                sc.AppendLine("STABILITY_ALLOWED=" + (_chkHostStability.Checked ? "1" : "0"));
                sc.AppendLine("AUTOCLUTCH_ALLOWED=" + (_chkHostAutoClutch.Checked ? "1" : "0"));
                sc.AppendLine("AUTO_SHIFTER_ALLOWED=" + (_chkHostAutoShifter.Checked ? "1" : "0"));
                sc.AppendLine("TYRE_BLANKETS_ALLOWED=" + (_chkHostBlankets.Checked ? "1" : "0"));
                sc.AppendLine("FORCE_VIRTUAL_MIRROR=0");
                sc.AppendLine("REGISTER_TO_LOBBY=0");
                int aiCount = useAssettoServer ? (int)_numHostAiCount.Value : 0;
                sc.AppendLine("MAX_CLIENTS=" + (maxClients + aiCount));
                sc.AppendLine("UDP_PLUGIN_LOCAL_PORT=0");
                sc.AppendLine("UDP_PLUGIN_ADDRESS=");
                sc.AppendLine("AUTH_PLUGIN_ADDRESS=");
                sc.AppendLine("LEGAL_TYRES=SV;SM;ST;H;M;S;SS");
                sc.AppendLine("WELCOME_MESSAGE=Welcome to AC LAN Room!");
                sc.AppendLine();

                int hostMode = _cmbHostMode.SelectedIndex; // 0=Practice, 1=Sprint, 2=Practice+Race, 3=Weekend
                if (useAssettoServer)
                {
                    // AssettoServer AI Traffic strictly requires Practice-only freeroam session
                    int pMin = Math.Max(60, (int)_numHostPracticeMin.Value);
                    sc.AppendLine("[PRACTICE]");
                    sc.AppendLine("NAME=AI Freeroam Practice");
                    sc.AppendLine("TIME=" + pMin);
                    sc.AppendLine("IS_OPEN=1");
                    sc.AppendLine("INFINITE=1");
                    sc.AppendLine();
                }
                else
                {
                    if (hostMode == 0 || hostMode == 2 || hostMode == 3)
                    {
                        int pMin = Math.Max(1, (int)_numHostPracticeMin.Value);
                        sc.AppendLine("[PRACTICE]");
                        sc.AppendLine("NAME=Practice");
                        sc.AppendLine("TIME=" + pMin);
                        sc.AppendLine("IS_OPEN=1");
                        sc.AppendLine();
                    }
                    if (hostMode == 3 && (int)_numHostQualifyMin.Value > 0)
                    {
                        sc.AppendLine("[QUALIFY]");
                        sc.AppendLine("NAME=Qualify");
                        sc.AppendLine("TIME=" + (int)_numHostQualifyMin.Value);
                        sc.AppendLine("IS_OPEN=1");
                        sc.AppendLine();
                    }
                    if (hostMode == 1 || hostMode == 2 || hostMode == 3)
                    {
                        sc.AppendLine("[RACE]");
                        sc.AppendLine("NAME=Race");
                        sc.AppendLine("LAPS=" + (int)_numHostRaceLaps.Value);
                        sc.AppendLine("WAIT_TIME=30");
                        sc.AppendLine("IS_OPEN=1");
                        sc.AppendLine();
                    }
                }

                sc.AppendLine("[DYNAMIC_TRACK]");
                sc.AppendLine("SESSION_START=96");
                sc.AppendLine("RANDOMNESS=2");
                sc.AppendLine("SESSION_TRANSFER=90");
                sc.AppendLine("LAP_GAIN=10");
                sc.AppendLine();
                sc.AppendLine("[WEATHER_0]");
                sc.AppendLine("GRAPHICS=" + weather);
                sc.AppendLine("BASE_TEMPERATURE_AMBIENT=24");
                sc.AppendLine("BASE_TEMPERATURE_ROAD=30");
                sc.AppendLine("VARIATION_AMBIENT=2");
                sc.AppendLine("VARIATION_ROAD=2");

                File.WriteAllText(Path.Combine(cfgDir, "server_cfg.ini"), sc.ToString(), new UTF8Encoding(false));

                StringBuilder el = new StringBuilder();
                for (int i = 0; i < maxClients; i++)
                {
                    CarInfo car = selectedCars[i % selectedCars.Count];
                    string skin = car.Skins.Count > 0 ? car.Skins[i % car.Skins.Count] : "";
                    el.AppendLine("[CAR_" + i + "]");
                    el.AppendLine("MODEL=" + car.Id);
                    el.AppendLine("SKIN=" + skin);
                    el.AppendLine("SPECTATOR_MODE=0");
                    el.AppendLine("DRIVERNAME=");
                    el.AppendLine("TEAM=");
                    el.AppendLine("GUID=");
                    el.AppendLine("BALLAST=0");
                    el.AppendLine("RESTRICTOR=0");
                    el.AppendLine();
                }
                if (useAssettoServer && aiCount > 0)
                {
                    for (int j = 0; j < aiCount; j++)
                    {
                        int slotIdx = maxClients + j;
                        CarInfo aiCar = selectedCars[j % selectedCars.Count];
                        string aiSkin = aiCar.Skins.Count > 0 ? aiCar.Skins[j % aiCar.Skins.Count] : "";
                        el.AppendLine("[CAR_" + slotIdx + "]");
                        el.AppendLine("MODEL=" + aiCar.Id);
                        el.AppendLine("SKIN=" + aiSkin);
                        el.AppendLine("SPECTATOR_MODE=0");
                        el.AppendLine("DRIVERNAME=AI Traffic " + (j + 1));
                        el.AppendLine("TEAM=AI");
                        el.AppendLine("GUID=");
                        el.AppendLine("BALLAST=0");
                        el.AppendLine("RESTRICTOR=0");
                        el.AppendLine("AI=fixed");
                        el.AppendLine();
                    }
                    SyncAssettoServerContent(serverDir, track, selectedCars);
                    WriteAssettoServerExtraCfg(cfgDir, _cmbHostAiDifficulty.SelectedIndex, aiCount);
                }
                File.WriteAllText(Path.Combine(cfgDir, "entry_list.ini"), el.ToString(), new UTF8Encoding(false));

                _rtbServerLog.Clear();
                int cleaned = CleanupResidualServerProcesses();
                if (cleaned > 0)
                {
                    AppendServerLog(string.Format("[系统] 已自动清理 {0} 个后台残留的旧服务端进程，释放联机端口。", cleaned));
                }
                AppendServerLog(string.Format("[系统] 正在启动本地联机房：{0} (端口 {1}/{2})", roomName, port, httpPort));

                ProcessStartInfo psi = new ProcessStartInfo(serverExe);
                psi.WorkingDirectory = serverDir;
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.CreateNoWindow = true;

                _serverProcess = new Process();
                _serverProcess.StartInfo = psi;
                _serverProcess.EnableRaisingEvents = true;
                _serverProcess.OutputDataReceived += new DataReceivedEventHandler(delegate(object s, DataReceivedEventArgs args) {
                    if (!string.IsNullOrEmpty(args.Data))
                    {
                        AppendServerLog(args.Data);
                        CheckServerLogForAiHints(args.Data);
                    }
                });
                _serverProcess.ErrorDataReceived += new DataReceivedEventHandler(delegate(object s, DataReceivedEventArgs args) {
                    if (!string.IsNullOrEmpty(args.Data))
                    {
                        AppendServerLog("[ERR] " + args.Data);
                        CheckServerLogForAiHints(args.Data);
                    }
                });
                _serverProcess.Exited += new EventHandler(delegate(object s, EventArgs args) {
                    if (!IsDisposed && IsHandleCreated)
                    {
                        BeginInvoke(new Action(delegate() {
                            StopBeacon();
                            _btnStartServer.Enabled = true;
                            _btnStopServer.Enabled = false;
                            _btnJoinOwnServer.Enabled = false;
                            AppendServerLog("[系统] 联机服务器已停止。");
                        }));
                    }
                });

                _serverProcess.Start();
                _serverProcess.BeginOutputReadLine();
                _serverProcess.BeginErrorReadLine();

                _currentHostRoom = new LanRoomInfo();
                _currentHostRoom.Name = roomName;
                _currentHostRoom.HostIp = GetPrimaryLocalIp();
                _currentHostRoom.Port = port;
                _currentHostRoom.HttpPort = httpPort;
                _currentHostRoom.Track = track.Id;
                _currentHostRoom.TrackConfig = track.Config ?? "";
                _currentHostRoom.Cars = carIdsJoined;
                _currentHostRoom.MaxClients = maxClients;
                _currentHostRoom.HasPassword = !string.IsNullOrEmpty(pwd);
                _currentHostRoom.ContentTags = contentTags;
                _currentHostRoom.IsAiServer = useAssettoServer;

                StartBeacon();
                _btnStartServer.Enabled = false;
                _btnStopServer.Enabled = true;
                _btnJoinOwnServer.Enabled = true;
                AppendServerLog("[系统] 局域网广播已开启，本机 IP: " + _currentHostRoom.HostIp);
                AppendServerLog("[系统] 房间内容标注: " + contentTags);
            }
            catch (Exception ex)
            {
                MessageBox.Show("启动联机服务器失败：\r\n" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private bool ShowStartServerConfirmDialog(
            string roomName, TrackInfo track, List<CarInfo> selectedCars,
            int maxClients, int port, int httpPort, bool hasPassword,
            string weatherText, string contentTags)
        {
            Form dlg = new Form();
            dlg.AutoScaleMode = AutoScaleMode.None;
            dlg.AutoScroll = true;
            dlg.Text = "确认开启本地联机服务器";
            dlg.ClientSize = new Size(584, 444);
            dlg.StartPosition = FormStartPosition.CenterParent;
            dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
            dlg.MaximizeBox = false;
            dlg.MinimizeBox = false;
            dlg.BackColor = BgDark;
            dlg.ForeColor = TextPrimary;
            dlg.Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Regular);

            Label lblHead = new Label();
            lblHead.Text = "确认开启本地局域网服务器吗？";
            lblHead.Font = new Font("Microsoft YaHei UI", 12f, FontStyle.Bold);
            lblHead.ForeColor = TextPrimary;
            lblHead.Location = new Point(20, 16);
            lblHead.AutoSize = true;
            dlg.Controls.Add(lblHead);

            bool aiMode = (_cmbServerEngine != null && _cmbServerEngine.SelectedIndex == 1);
            Label lblSub = new Label();
            lblSub.Text = aiMode
                ? "开启后将启动 AssettoServer (AI 车流模式) 并向局域网广播房间信息："
                : "开启后将启动官方 acServer.exe 并向局域网广播房间信息：";
            lblSub.Font = new Font("Microsoft YaHei UI", 8.8f, FontStyle.Regular);
            lblSub.ForeColor = TextMuted;
            lblSub.Location = new Point(22, 46);
            lblSub.AutoSize = true;
            dlg.Controls.Add(lblSub);

            StringBuilder info = new StringBuilder();
            info.AppendLine("房间名称：" + roomName);
            info.AppendLine("本机 IP ：" + GetPrimaryLocalIp());
            info.AppendLine(string.Format("赛道    ：[{0}] {1}", ContentClassifier.GetOriginLabel(track.Origin), track.DisplayName));
            info.AppendLine(string.Format("人数/密码：最多 {0} 名真人{1} | {2}", maxClients,
                aiMode ? (" + " + (int)_numHostAiCount.Value + " 辆 AI 车流") : "",
                hasPassword ? "已设密码" : "无密码"));
            info.AppendLine(string.Format("端口    ：UDP/TCP {0} | HTTP {1}", port, httpPort));
            if (aiMode)
            {
                info.AppendLine("赛程模式：AI 无限自由练习巡航 (AssettoServer AI 专用模式)");
            }
            else
            {
                info.AppendLine(string.Format("赛程模式：{0} (练习{1}分 / 排位{2}分 / 正赛{3}圈)",
                    _cmbHostMode.SelectedItem.ToString(), (int)_numHostPracticeMin.Value, (int)_numHostQualifyMin.Value, (int)_numHostRaceLaps.Value));
            }
            info.AppendLine(string.Format("物理规则：胎耗 {0}% | 油耗 {1}% | 车损 {2}% | 出界限 {3} 胎 | 天气 {4}",
                (int)_numHostTyreWear.Value, (int)_numHostFuelRate.Value, (int)_numHostDamage.Value, (int)_numHostTyresOut.Value, weatherText));
            info.AppendLine(string.Format("电子辅助：ABS({0}) / TC({1}) / 稳定({2}) / 自动离合({3}) / 自动换挡({4}) / 暖胎毯({5})",
                _cmbHostAbs.SelectedItem.ToString(), _cmbHostTc.SelectedItem.ToString(),
                _chkHostStability.Checked ? "开" : "关", _chkHostAutoClutch.Checked ? "开" : "关",
                _chkHostAutoShifter.Checked ? "开" : "关", _chkHostBlankets.Checked ? "开" : "关"));
            info.AppendLine("服务端  ：" + (aiMode ? string.Format("AssettoServer AI 车流模式（{0}，{1} 辆 AI，需全员安装 CSP）", _cmbHostAiDifficulty.SelectedItem.ToString(), (int)_numHostAiCount.Value) : "官方 acServer.exe（纯真人联机）"));
            info.AppendLine("所需内容：" + contentTags);
            info.AppendLine();
            info.AppendLine("允许出战车辆（共 " + selectedCars.Count + " 辆）：");
            foreach (CarInfo c in selectedCars)
            {
                info.AppendLine(string.Format("  - [{0}] {1} ({2})", ContentClassifier.GetOriginLabel(c.Origin), c.DisplayName, c.Id));
            }

            TextBox txtSummary = new TextBox();
            txtSummary.Location = new Point(20, 76);
            txtSummary.Size = new Size(544, 294);
            txtSummary.Multiline = true;
            txtSummary.ScrollBars = ScrollBars.Vertical;
            txtSummary.ReadOnly = true;
            txtSummary.BackColor = BgInput;
            txtSummary.ForeColor = TextPrimary;
            txtSummary.BorderStyle = BorderStyle.FixedSingle;
            txtSummary.Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Regular);
            txtSummary.Text = info.ToString();
            txtSummary.SelectionStart = 0;
            txtSummary.SelectionLength = 0;
            dlg.Controls.Add(txtSummary);

            Button btnOk = CreateStyledButton("确认开启服务器", AccentGreen, 300, 386, 144, 40);
            btnOk.DialogResult = DialogResult.OK;
            dlg.Controls.Add(btnOk);

            Button btnCancel = CreateStyledButton("取消", Color.FromArgb(55, 65, 81), 454, 386, 110, 40);
            btnCancel.DialogResult = DialogResult.Cancel;
            dlg.Controls.Add(btnCancel);

            dlg.AcceptButton = btnOk;
            dlg.CancelButton = btnCancel;
            using (DpiScaler dlgScaler = new DpiScaler(dlg, new Size(584, 444), Size.Empty))
            {
                dlgScaler.ApplyDpi(_currentDpi, false, null);
                return dlg.ShowDialog(this) == DialogResult.OK;
            }
        }

        private void WriteAssettoServerExtraCfg(string cfgDir, int difficultyIdx, int aiCount)
        {
            // Calibrate AI Traffic speed, spacing & lane change aggressiveness to player skill level
            int maxSpeed = 95;
            int minSpeed = 65;
            double density = 1.0;
            int playerRadius = 260;
            double laneChangeFreq = 0.25;
            double aggression = 0.25;

            if (difficultyIdx == 0) // Beginner
            {
                maxSpeed = 65; minSpeed = 45; density = 0.65; playerRadius = 320; laneChangeFreq = 0.10; aggression = 0.10;
            }
            else if (difficultyIdx == 1) // Standard
            {
                maxSpeed = 95; minSpeed = 65; density = 1.00; playerRadius = 260; laneChangeFreq = 0.25; aggression = 0.25;
            }
            else if (difficultyIdx == 2) // Advanced
            {
                maxSpeed = 125; minSpeed = 85; density = 1.35; playerRadius = 220; laneChangeFreq = 0.45; aggression = 0.50;
            }
            else // Hardcore
            {
                maxSpeed = 155; minSpeed = 105; density = 1.75; playerRadius = 190; laneChangeFreq = 0.65; aggression = 0.75;
            }

            StringBuilder yml = new StringBuilder();
            yml.AppendLine("EnableAi: true");
            yml.AppendLine("EnableClientMessages: true");
            yml.AppendLine("AiParams:");
            yml.AppendLine("  MaxAiTargetCount: " + aiCount);
            yml.AppendLine("  AiPerPlayerTargetCount: " + aiCount);
            yml.AppendLine("  MaxSpeedKph: " + maxSpeed);
            yml.AppendLine("  MinSpeedKph: " + minSpeed);
            yml.AppendLine("  TrafficDensity: " + density.ToString("0.00", CultureInfo.InvariantCulture));
            yml.AppendLine("  PlayerRadiusMeters: " + playerRadius);
            yml.AppendLine("  LaneChangeFrequency: " + laneChangeFreq.ToString("0.00", CultureInfo.InvariantCulture));
            yml.AppendLine("  RightLaneOffsetKph: 10");
            yml.AppendLine("  NamePrefix: \"AI \"");
            yml.AppendLine("  # DifficultyAggression: " + aggression.ToString("0.00", CultureInfo.InvariantCulture));
            yml.AppendLine("IgnoreConfigurationErrors:");
            yml.AppendLine("  MissingCarChecksums: true");
            yml.AppendLine("  MissingTrackParams: true");

            File.WriteAllText(Path.Combine(cfgDir, "extra_cfg.yml"), yml.ToString(), new UTF8Encoding(false));
        }

        private void SyncAssettoServerContent(string serverDir, TrackInfo track, List<CarInfo> selectedCars)
        {
            try
            {
                // 1. Copy car data.acd for checksum verification
                foreach (CarInfo c in selectedCars)
                {
                    string srcAcd = Path.Combine(_config.AcPath, @"content\cars\" + c.Id + @"\data.acd");
                    if (File.Exists(srcAcd))
                    {
                        string dstCarDir = Path.Combine(serverDir, @"content\cars\" + c.Id);
                        if (!Directory.Exists(dstCarDir)) Directory.CreateDirectory(dstCarDir);
                        File.Copy(srcAcd, Path.Combine(dstCarDir, "data.acd"), true);
                    }
                }

                // 2. Copy track server metadata & AI spline files (fast_lane.ai / fast_lane.aip / surfaces.ini / models*.ini)
                string srcTrackDir = Path.Combine(_config.AcPath, @"content\tracks\" + track.Id);
                string dstTrackDir = Path.Combine(serverDir, @"content\tracks\" + track.Id);
                if (Directory.Exists(srcTrackDir))
                {
                    if (!Directory.Exists(dstTrackDir)) Directory.CreateDirectory(dstTrackDir);
                    foreach (string iniFile in Directory.GetFiles(srcTrackDir, "models*.ini"))
                    {
                        File.Copy(iniFile, Path.Combine(dstTrackDir, Path.GetFileName(iniFile)), true);
                    }

                    string[] subDirsToCopy = string.IsNullOrEmpty(track.Config)
                        ? new string[] { "data", "ai", "ui" }
                        : new string[] { "data", "ai", "ui", track.Config + @"\data", track.Config + @"\ai", @"ui\" + track.Config };

                    foreach (string relSub in subDirsToCopy)
                    {
                        string sSub = Path.Combine(srcTrackDir, relSub);
                        if (Directory.Exists(sSub))
                        {
                            string dSub = Path.Combine(dstTrackDir, relSub);
                            CopyDirectoryRecursive(sSub, dSub);
                        }
                    }

                    // Ensure top-level ai\fast_lane.ai exists if layout has one
                    if (!string.IsNullOrEmpty(track.Config))
                    {
                        string layoutAiDir = Path.Combine(srcTrackDir, track.Config + @"\ai");
                        string rootAiDir = Path.Combine(dstTrackDir, "ai");
                        if (Directory.Exists(layoutAiDir) && !Directory.Exists(rootAiDir))
                        {
                            CopyDirectoryRecursive(layoutAiDir, rootAiDir);
                        }
                    }
                }
            }
            catch { }
        }

        private void ApplyThemePalette(bool dark)
        {
            if (dark)
            {
                BgDark = Color.FromArgb(15, 17, 23);
                BgSidebar = Color.FromArgb(22, 25, 34);
                BgLogo = Color.FromArgb(19, 22, 30);
                BgCard = Color.FromArgb(27, 31, 41);
                BgInput = Color.FromArgb(37, 42, 56);
                BgSelected = Color.FromArgb(51, 65, 85);
                BgConsole = Color.FromArgb(12, 14, 18);
                BorderSubtle = Color.FromArgb(48, 54, 68);
                BtnNeutral = Color.FromArgb(51, 58, 74);
                TextPrimary = Color.FromArgb(241, 245, 249);
                TextMuted = Color.FromArgb(148, 163, 184);
            }
            else
            {
                BgDark = Color.FromArgb(241, 245, 249);
                BgSidebar = Color.FromArgb(255, 255, 255);
                BgLogo = Color.FromArgb(248, 250, 252);
                BgCard = Color.FromArgb(255, 255, 255);
                BgInput = Color.FromArgb(248, 250, 252);
                BgSelected = Color.FromArgb(219, 234, 254);
                BgConsole = Color.FromArgb(248, 250, 252);
                BorderSubtle = Color.FromArgb(226, 232, 240);
                BtnNeutral = Color.FromArgb(100, 116, 139);
                TextPrimary = Color.FromArgb(15, 23, 42);
                TextMuted = Color.FromArgb(100, 116, 139);
            }
        }

        private void ApplyThemeToAllControls()
        {
            BackColor = BgDark;
            ForeColor = TextPrimary;
            ApplyThemeRecursive(this);
            UpdateHostAiStatusUi();
            SwitchPage(_currentPageIndex);
            Invalidate(true);
            Refresh();
        }

        private void ApplyThemeRecursive(Control ctrl)
        {
            string tag = ctrl.Tag as string;

            if (tag == "bg_dark") ctrl.BackColor = BgDark;
            else if (tag == "bg_sidebar") ctrl.BackColor = BgSidebar;
            else if (tag == "bg_logo") ctrl.BackColor = BgLogo;
            else if (tag == "bg_card") ctrl.BackColor = BgCard;
            else if (tag == "sep") ctrl.BackColor = BorderSubtle;
            else if (tag == "drop_box") ctrl.BackColor = _config.DarkTheme ? Color.FromArgb(34, 26, 52) : Color.FromArgb(245, 243, 255);
            else if (tag == "site_card") ctrl.BackColor = BgInput;
            else if (tag == "bg_console")
            {
                ctrl.BackColor = BgConsole;
                ctrl.ForeColor = TextPrimary;
            }
            else if (ctrl is TabPage)
            {
                ctrl.BackColor = BgDark;
                ctrl.ForeColor = TextPrimary;
            }
            else if (ctrl is TextBox || ctrl is ComboBox || ctrl is NumericUpDown || ctrl is ListBox || ctrl is ListView)
            {
                ctrl.BackColor = BgInput;
                ctrl.ForeColor = TextPrimary;
            }
            else if (ctrl is CheckBox)
            {
                ctrl.ForeColor = TextPrimary;
            }
            else if (ctrl is Label)
            {
                if (tag == "lbl_muted") ctrl.ForeColor = TextMuted;
                else if (tag == "lbl_primary") ctrl.ForeColor = TextPrimary;
                else if (ctrl != _lblStatusBadge && ctrl != _lblJoinRoomDetail && ctrl != _lblHostModWarning && ctrl != _lblHostAiStatus && ctrl.ForeColor != AccentBlue && ctrl.ForeColor != AccentGreen && ctrl.ForeColor != AccentRed)
                {
                    ctrl.ForeColor = _config.DarkTheme ? TextPrimary : TextPrimary;
                }
            }

            foreach (Control child in ctrl.Controls)
            {
                ApplyThemeRecursive(child);
            }
        }

        private void OnStopServerClick(object sender, EventArgs e)
        {
            StopServerProcess();
        }

        private void StopServerProcess()
        {
            StopBeacon();
            try
            {
                if (_serverProcess != null && !_serverProcess.HasExited)
                {
                    _serverProcess.Kill();
                    _serverProcess.WaitForExit(2000);
                }
            }
            catch { }
            _serverProcess = null;
            _currentHostRoom = null;
            if (!IsDisposed)
            {
                _btnStartServer.Enabled = true;
                _btnStopServer.Enabled = false;
                _btnJoinOwnServer.Enabled = false;
            }
        }

        private bool ConfirmCspReadyBeforeJoiningAiRoom()
        {
            if (IsCspInstalled()) return true;
            DialogResult res = MessageBox.Show(
                "当前要进入的房间开启了【AssettoServer AI 人机车流模式】，但检测到本机尚未安装 CSP 补丁 (dwrite.dll)！\r\n\r\n" +
                "未安装 CSP 直接启动原版游戏会导致无法进房、秒退或看不见路上的 AI 车流。\r\n\r\n" +
                "点击【是】立即打开《AI / CSP 一键安装向导》（推荐）；\r\n" +
                "点击【否】仍尝试强行启动进房；\r\n" +
                "点击【取消】返回。",
                "缺少联机 AI 必备的 CSP 补丁", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning);
            if (res == DialogResult.Cancel) return false;
            if (res == DialogResult.Yes)
            {
                ShowAiSetupGuideDialog();
                return IsCspInstalled();
            }
            return true;
        }

        private int CleanupResidualServerProcesses()
        {
            int killed = 0;
            string[] names = new string[] { "acServer", "AssettoServer" };
            foreach (string procName in names)
            {
                try
                {
                    Process[] procs = Process.GetProcessesByName(procName);
                    foreach (Process p in procs)
                    {
                        try
                        {
                            if (!p.HasExited)
                            {
                                p.Kill();
                                p.WaitForExit(1500);
                                killed++;
                            }
                        }
                        catch { }
                    }
                }
                catch { }
            }
            if (killed > 0) Thread.Sleep(300);
            return killed;
        }

        private void CheckServerLogForAiHints(string line)
        {
            if (string.IsNullOrEmpty(line)) return;
            if (line.IndexOf("You must install or update .NET", StringComparison.OrdinalIgnoreCase) >= 0 ||
                line.IndexOf("Microsoft.AspNetCore.App", StringComparison.OrdinalIgnoreCase) >= 0 ||
                line.IndexOf("hostfxr", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                AppendServerLog("[排障提示] 检测到本机缺少微软 ASP.NET Core Runtime 8.0 运行库！请点击上方【AI 人机安装教程 / 一键导入】按【步骤 2】下载安装。");
            }
            else if (line.IndexOf("fast_lane", StringComparison.OrdinalIgnoreCase) >= 0 &&
                     (line.IndexOf("not found", StringComparison.OrdinalIgnoreCase) >= 0 || line.IndexOf("missing", StringComparison.OrdinalIgnoreCase) >= 0 || line.IndexOf("No AI", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                AppendServerLog("[排障提示] 当前赛道缺少 AI 行驶路线 (ai\\fast_lane.ai)，请更换原版/DLC 赛道或首都高 SRP 含 AI 版地图！");
            }
            else if (line.IndexOf("bind 10048", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     line.IndexOf("Only one usage of each socket address", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                AppendServerLog("[排障提示] 端口被其他程序占用 (10048)，可尝试重新点击启动或在左侧更改 UDP/TCP 与 HTTP 端口号。");
            }
        }

        private void OnJoinOwnServerClick(object sender, EventArgs e)
        {
            if (IsGameProcessRunning())
            {
                CloseRunningGame();
                return;
            }
            if (_currentHostRoom == null) return;
            if (_currentHostRoom.IsAiServer && !ConfirmCspReadyBeforeJoiningAiRoom()) return;
            CarInfo myCar = _cmbHostMyCar != null ? (_cmbHostMyCar.SelectedItem as CarInfo) : null;
            string chosenCarId = (myCar != null && _currentHostRoom.Cars.Split(';').Contains(myCar.Id))
                ? myCar.Id
                : _currentHostRoom.Cars.Split(';')[0];
            string pwd = _chkHostUsePassword.Checked ? _txtHostPassword.Text.Trim() : "";
            UpdateClientAutoShifterAssist(_chkHostAutoShifter.Checked);
            WriteRemoteRaceIni("127.0.0.1", _currentHostRoom.Port, _currentHostRoom.HttpPort, chosenCarId, _currentHostRoom.Track, _currentHostRoom.TrackConfig, pwd, _currentHostRoom.Name);
            LaunchAcsExe();
        }

        private void StartBeacon()
        {
            StopBeacon();
            _beaconTimer = new System.Windows.Forms.Timer();
            _beaconTimer.Interval = 2000;
            _beaconTimer.Tick += new EventHandler(delegate(object s, EventArgs e) { SendLanBeacon(); });
            _beaconTimer.Start();
            SendLanBeacon();
        }

        private void StopBeacon()
        {
            if (_beaconTimer != null)
            {
                _beaconTimer.Stop();
                _beaconTimer.Dispose();
                _beaconTimer = null;
            }
        }

        private string BuildLanBeaconPayload()
        {
            if (_currentHostRoom == null) return "";
            string tags = (_currentHostRoom.ContentTags ?? "").Replace("|", "/");
            return string.Format("ACLAN|{0}|{1}|{2}|{3}|{4}|{5}|{6}|{7}|{8}|{9}",
                _currentHostRoom.Name.Replace("|", " "),
                _currentHostRoom.Port,
                _currentHostRoom.HttpPort,
                _currentHostRoom.Track,
                _currentHostRoom.TrackConfig,
                _currentHostRoom.Cars,
                _currentHostRoom.MaxClients,
                _currentHostRoom.HasPassword ? "1" : "0",
                tags,
                _currentHostRoom.IsAiServer ? "1" : "0");
        }

        private void SendLanBeaconToAddress(IPAddress targetIp)
        {
            if (_currentHostRoom == null || targetIp == null) return;
            try
            {
                string payload = BuildLanBeaconPayload();
                if (string.IsNullOrEmpty(payload)) return;
                byte[] bytes = Encoding.UTF8.GetBytes(payload);
                using (UdpClient udp = new UdpClient())
                {
                    udp.Send(bytes, bytes.Length, new IPEndPoint(targetIp, DiscoveryPort));
                }
            }
            catch { }
        }

        private void BroadcastUdpPayloadOnAllNics(byte[] bytes)
        {
            bool sentAny = false;
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (UnicastIPAddressInformation ua in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        string ipStr = ua.Address.ToString();
                        if (ipStr.StartsWith("169.254.")) continue;

                        try
                        {
                            using (UdpClient nicUdp = new UdpClient(new IPEndPoint(ua.Address, 0)))
                            {
                                nicUdp.EnableBroadcast = true;
                                nicUdp.Send(bytes, bytes.Length, new IPEndPoint(IPAddress.Broadcast, DiscoveryPort));
                                if (ua.IPv4Mask != null)
                                {
                                    byte[] ipBytes = ua.Address.GetAddressBytes();
                                    byte[] maskBytes = ua.IPv4Mask.GetAddressBytes();
                                    if (ipBytes.Length == 4 && maskBytes.Length == 4)
                                    {
                                        byte[] bcast = new byte[4];
                                        for (int i = 0; i < 4; i++) bcast[i] = (byte)(ipBytes[i] | (~maskBytes[i] & 0xFF));
                                        IPAddress subnetBcast = new IPAddress(bcast);
                                        if (!subnetBcast.Equals(IPAddress.Broadcast))
                                        {
                                            nicUdp.Send(bytes, bytes.Length, new IPEndPoint(subnetBcast, DiscoveryPort));
                                        }
                                    }
                                }
                                sentAny = true;
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }

            if (!sentAny)
            {
                try
                {
                    using (UdpClient udp = new UdpClient())
                    {
                        udp.EnableBroadcast = true;
                        udp.Send(bytes, bytes.Length, new IPEndPoint(IPAddress.Broadcast, DiscoveryPort));
                    }
                }
                catch { }
            }
        }

        private void SendLanBeacon()
        {
            if (_currentHostRoom == null) return;
            try
            {
                string payload = BuildLanBeaconPayload();
                if (string.IsNullOrEmpty(payload)) return;
                BroadcastUdpPayloadOnAllNics(Encoding.UTF8.GetBytes(payload));
            }
            catch { }
        }

        private void OnRefreshRoomsClick(object sender, EventArgs e)
        {
            lock (_discoveredRooms) { _discoveredRooms.Clear(); }
            RefreshRoomListView();

            if (_listenerThread == null || !_listenerThread.IsAlive)
            {
                StartLanListener();
            }

            if (_btnRefreshRooms != null)
            {
                _btnRefreshRooms.Enabled = false;
                _btnRefreshRooms.Text = "正在搜索...";
            }
            if (_lblJoinRoomDetail != null)
            {
                _lblJoinRoomDetail.Text = "正在向局域网发送房间搜索请求，请稍候...";
            }

            // Actively broadcast discovery query so running hosts respond immediately
            ThreadPool.QueueUserWorkItem(delegate(object state) {
                try
                {
                    byte[] query = Encoding.UTF8.GetBytes("ACLAN_DISCOVER");
                    BroadcastUdpPayloadOnAllNics(query);
                    if (_currentHostRoom != null) SendLanBeacon();
                }
                catch { }
            });

            System.Windows.Forms.Timer finishTimer = new System.Windows.Forms.Timer();
            finishTimer.Interval = 2000;
            finishTimer.Tick += new EventHandler(delegate(object s, EventArgs args) {
                finishTimer.Stop();
                finishTimer.Dispose();
                if (IsDisposed) return;
                if (_btnRefreshRooms != null)
                {
                    _btnRefreshRooms.Enabled = true;
                    _btnRefreshRooms.Text = "刷新房间列表";
                }
                int count;
                lock (_discoveredRooms) { count = _discoveredRooms.Count; }
                RefreshRoomListView();
                if (_lblJoinRoomDetail != null && _lvRooms != null && _lvRooms.SelectedItems.Count == 0)
                {
                    _lblJoinRoomDetail.Text = count > 0
                        ? string.Format("刷新完成！共发现 {0} 个局域网房间，点击上方列表中的房间即可选中并一键加入。", count)
                        : "刷新完成：暂未自动发现局域网房间（如房主已开服，请确认同网段/放行防火墙，或在下方输入房主 IP 点“探测房间信息”）。";
                }
            });
            finishTimer.Start();
        }

        private void StartLanListener()
        {
            _listenerThread = new Thread(new ThreadStart(LanListenLoop));
            _listenerThread.IsBackground = true;
            _listenerThread.Start();
        }

        private void LanListenLoop()
        {
            try
            {
                _listenerUdp = new UdpClient();
                _listenerUdp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                _listenerUdp.Client.Bind(new IPEndPoint(IPAddress.Any, DiscoveryPort));

                while (!_isClosing)
                {
                    IPEndPoint remote = new IPEndPoint(IPAddress.Any, 0);
                    byte[] data = _listenerUdp.Receive(ref remote);
                    string msg = Encoding.UTF8.GetString(data);
                    if (msg == "ACLAN_DISCOVER")
                    {
                        if (_currentHostRoom != null)
                        {
                            SendLanBeaconToAddress(remote.Address);
                            SendLanBeacon();
                        }
                    }
                    else if (msg.StartsWith("ACLAN|"))
                    {
                        string[] parts = msg.Split('|');
                        if (parts.Length >= 9)
                        {
                            LanRoomInfo room = new LanRoomInfo();
                            room.Name = parts[1];
                            room.HostIp = remote.Address.ToString();
                            int p, hp, mc;
                            room.Port = int.TryParse(parts[2], out p) ? p : 9600;
                            room.HttpPort = int.TryParse(parts[3], out hp) ? hp : 8081;
                            room.Track = parts[4];
                            room.TrackConfig = parts[5];
                            room.Cars = parts[6];
                            room.MaxClients = int.TryParse(parts[7], out mc) ? mc : 8;
                            room.HasPassword = parts[8] == "1";
                            room.ContentTags = parts.Length >= 10 && !string.IsNullOrEmpty(parts[9])
                                ? parts[9]
                                : BuildRoomContentTags(room.Track, room.Cars.Split(';'));
                            room.IsAiServer = (parts.Length >= 11 && parts[10] == "1") ||
                                              (room.ContentTags != null && room.ContentTags.IndexOf("AI车流", StringComparison.OrdinalIgnoreCase) >= 0);
                            room.LastSeen = DateTime.Now;

                            string key = room.HostIp + ":" + room.Port;
                            lock (_discoveredRooms) { _discoveredRooms[key] = room; }
                            if (!IsDisposed && IsHandleCreated) BeginInvoke(new Action(RefreshRoomListView));
                        }
                    }
                }
            }
            catch { }
        }

        private void OnCleanupTimerTick(object sender, EventArgs e)
        {
            bool changed = false;
            lock (_discoveredRooms)
            {
                List<string> expired = new List<string>();
                foreach (KeyValuePair<string, LanRoomInfo> kv in _discoveredRooms)
                {
                    if ((DateTime.Now - kv.Value.LastSeen).TotalSeconds > 8) expired.Add(kv.Key);
                }
                foreach (string k in expired) { _discoveredRooms.Remove(k); changed = true; }
            }
            if (changed) RefreshRoomListView();
        }

        private void RefreshRoomListView()
        {
            if (_lvRooms == null || _lvRooms.IsDisposed) return;
            string selectedKey = _lvRooms.SelectedItems.Count > 0 ? (_lvRooms.SelectedItems[0].Tag as string) : null;

            _lvRooms.BeginUpdate();
            _lvRooms.Items.Clear();
            lock (_discoveredRooms)
            {
                foreach (KeyValuePair<string, LanRoomInfo> kv in _discoveredRooms)
                {
                    LanRoomInfo r = kv.Value;
                    ContentOrigin trackOrigin = ContentClassifier.ClassifyTrack(r.Track, "");
                    string trackDisplay = "[" + ContentClassifier.GetOriginLabel(trackOrigin) + "] " +
                        (string.IsNullOrEmpty(r.TrackConfig) ? r.Track : (r.Track + "/" + r.TrackConfig));
                    string contentTags = !string.IsNullOrEmpty(r.ContentTags)
                        ? r.ContentTags
                        : BuildRoomContentTags(r.Track, r.Cars.Split(';'));

                    ListViewItem item = new ListViewItem(r.Name);
                    item.SubItems.Add(r.HostIp);
                    item.SubItems.Add(r.Port.ToString());
                    item.SubItems.Add(trackDisplay);
                    item.SubItems.Add(contentTags);
                    item.SubItems.Add(r.Cars);
                    item.SubItems.Add(r.HasPassword ? "有" : "无");
                    item.Tag = kv.Key;
                    if (selectedKey == kv.Key) item.Selected = true;
                    _lvRooms.Items.Add(item);
                }
            }
            _lvRooms.EndUpdate();
        }

        private void OnRoomListSelected(object sender, EventArgs e)
        {
            if (_lvRooms.SelectedItems.Count == 0) return;
            string key = _lvRooms.SelectedItems[0].Tag as string;
            if (string.IsNullOrEmpty(key)) return;

            LanRoomInfo room = null;
            lock (_discoveredRooms) { if (_discoveredRooms.ContainsKey(key)) room = _discoveredRooms[key]; }
            if (room == null) return;

            _txtJoinIp.Text = room.HostIp;
            _numJoinPort.Value = Math.Max(1024, Math.Min(65535, room.Port));
            _numJoinHttpPort.Value = Math.Max(1024, Math.Min(65535, room.HttpPort));
            _joinRoomTrack = room.Track ?? "";
            _joinRoomTrackConfig = room.TrackConfig ?? "";
            _joinRoomName = room.Name ?? "AC LAN Room";
            _joinRoomIsAi = room.IsAiServer;
            PopulateJoinCarDropdown(room.Cars.Split(';'));

            string contentTags = !string.IsNullOrEmpty(room.ContentTags)
                ? room.ContentTags
                : BuildRoomContentTags(room.Track, room.Cars.Split(';'));

            _lblJoinRoomDetail.Text = string.Format("已选中房间：{0} | 赛道：{1} | 最大人数：{2}\r\n所需内容：{3}",
                room.Name, room.Track, room.MaxClients, contentTags);
        }

        private void OnProbeRoomClick(object sender, EventArgs e)
        {
            string ip = _txtJoinIp.Text.Trim();
            int httpPort = (int)_numJoinHttpPort.Value;
            if (string.IsNullOrEmpty(ip))
            {
                MessageBox.Show("请输入房主 IP 地址。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(string.Format("http://{0}:{1}/INFO", ip, httpPort));
                req.Timeout = 3000;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    JavaScriptSerializer serializer = new JavaScriptSerializer();
                    Dictionary<string, object> obj = serializer.Deserialize<Dictionary<string, object>>(sr.ReadToEnd());
                    if (obj != null)
                    {
                        string name = obj.ContainsKey("name") ? obj["name"].ToString() : "未知房间";
                        string track = obj.ContainsKey("track") ? obj["track"].ToString() : "";
                        string clients = obj.ContainsKey("clients") ? obj["clients"].ToString() : "0";
                        string maxClients = obj.ContainsKey("maxclients") ? obj["maxclients"].ToString() : "?";
                        if (obj.ContainsKey("port"))
                        {
                            int p;
                            if (int.TryParse(obj["port"].ToString(), out p) && p >= 1024 && p <= 65535) _numJoinPort.Value = p;
                        }
                        List<string> carIds = new List<string>();
                        if (obj.ContainsKey("cars") && obj["cars"] is IEnumerable && !(obj["cars"] is string))
                        {
                            foreach (object rc in (IEnumerable)obj["cars"]) { if (rc != null) carIds.Add(rc.ToString()); }
                            PopulateJoinCarDropdown(carIds.ToArray());
                        }
                        string resolvedTrack, resolvedCfg;
                        ResolveTrackAndConfigFromServerString(track, out resolvedTrack, out resolvedCfg);
                        _joinRoomTrack = resolvedTrack;
                        _joinRoomTrackConfig = resolvedCfg;
                        _joinRoomName = name;
                        bool extraTrue = (obj.ContainsKey("extra") && obj["extra"] is bool && (bool)obj["extra"]);
                        bool detectedAi = extraTrue ||
                            (obj.ContainsKey("description") && obj["description"] != null && obj["description"].ToString().IndexOf("Custom Shaders Patch", StringComparison.OrdinalIgnoreCase) >= 0);
                        _joinRoomIsAi = detectedAi;
                        string baseTags = BuildRoomContentTags(resolvedTrack, carIds.ToArray());
                        string contentTags = detectedAi ? ("[AI车流·需CSP] " + baseTags) : baseTags;
                        _lblJoinRoomDetail.Text = string.Format("探测成功！房间：{0} | 赛道：{1} | 在线人数：{2}/{3}\r\n所需内容：{4}",
                            name, track, clients, maxClients, contentTags);
                    }
                }
            }
            catch (Exception ex)
            {
                _lblJoinRoomDetail.Text = "探测失败：无法连接到 " + ip + ":" + httpPort;
                MessageBox.Show("无法探测到房间信息：\r\n" + ex.Message, "探测失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void PopulateJoinCarDropdown(string[] allowedCarIds)
        {
            if (allowedCarIds == null || allowedCarIds.Length == 0) return;
            _cmbJoinCar.Items.Clear();
            foreach (string rawId in allowedCarIds)
            {
                string id = rawId.Trim();
                if (string.IsNullOrEmpty(id)) continue;
                CarInfo found = _cars.FirstOrDefault(delegate(CarInfo c) { return string.Equals(c.Id, id, StringComparison.OrdinalIgnoreCase); });
                if (found != null) _cmbJoinCar.Items.Add(found);
                else
                {
                    CarInfo stub = new CarInfo();
                    stub.Id = id; stub.Name = id;
                    stub.Origin = ContentClassifier.ClassifyCar(id, "");
                    stub.IsMissingLocally = true;
                    _cmbJoinCar.Items.Add(stub);
                }
            }
            if (_cmbJoinCar.Items.Count > 0) _cmbJoinCar.SelectedIndex = 0;
        }

        private void OnJoinServerClick(object sender, EventArgs e)
        {
            if (IsGameProcessRunning())
            {
                CloseRunningGame();
                return;
            }
            if (!ValidateAcExecutable()) return;
            string ip = _txtJoinIp.Text.Trim();
            if (string.IsNullOrEmpty(ip)) { MessageBox.Show("请输入房主 IP 地址。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            CarInfo car = _cmbJoinCar.SelectedItem as CarInfo;
            if (car == null) { MessageBox.Show("请选择一辆出战车辆。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (car.IsMissingLocally)
            {
                DialogResult dr = MessageBox.Show("本机未安装车辆：" + car.Id + "，继续直连可能会报错，是否继续？", "缺少车辆", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (dr != DialogResult.Yes) return;
            }

            // Auto-query server HTTP /INFO to guarantee exact TRACK, CONFIG_TRACK & reachability
            string trackToJoin = _joinRoomTrack;
            string configToJoin = _joinRoomTrackConfig;
            string roomNameToJoin = _joinRoomName;
            int joinPort = (int)_numJoinPort.Value;
            int joinHttpPort = (int)_numJoinHttpPort.Value;

            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(string.Format("http://{0}:{1}/INFO", ip, joinHttpPort));
                req.Timeout = 2500;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    JavaScriptSerializer serializer = new JavaScriptSerializer();
                    Dictionary<string, object> obj = serializer.Deserialize<Dictionary<string, object>>(sr.ReadToEnd());
                    if (obj != null)
                    {
                        if (obj.ContainsKey("name") && obj["name"] != null) roomNameToJoin = obj["name"].ToString();
                        if (obj.ContainsKey("track") && obj["track"] != null)
                        {
                            ResolveTrackAndConfigFromServerString(obj["track"].ToString(), out trackToJoin, out configToJoin);
                            _joinRoomTrack = trackToJoin;
                            _joinRoomTrackConfig = configToJoin;
                        }
                        if (obj.ContainsKey("port") && obj["port"] != null)
                        {
                            int sp;
                            if (int.TryParse(obj["port"].ToString(), out sp) && sp >= 1024 && sp <= 65535) joinPort = sp;
                        }
                        bool extraTrue = (obj.ContainsKey("extra") && obj["extra"] is bool && (bool)obj["extra"]);
                        if (extraTrue ||
                            (obj.ContainsKey("description") && obj["description"] != null && obj["description"].ToString().IndexOf("Custom Shaders Patch", StringComparison.OrdinalIgnoreCase) >= 0))
                        {
                            _joinRoomIsAi = true;
                        }
                    }
                }
            }
            catch
            {
                if (string.IsNullOrEmpty(trackToJoin))
                {
                    DialogResult cont = MessageBox.Show(
                        string.Format("无法连接到服务器 http://{0}:{1}/INFO。\r\n请确认：\r\n1. 房主已成功开启服务器\r\n2. 房主已在“启动器设置”点击一键放行防火墙端口\r\n3. 房主 IP 地址填写正确\r\n\r\n是否仍要强行尝试连接？", ip, joinHttpPort),
                        "服务器未响应", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                    if (cont != DialogResult.Yes) return;
                }
            }

            if (_joinRoomIsAi && !ConfirmCspReadyBeforeJoiningAiRoom()) return;

            UpdateClientAutoShifterAssist(_chkJoinAutoShifter.Checked);
            WriteRemoteRaceIni(ip, joinPort, joinHttpPort, car.Id, trackToJoin, configToJoin, _txtJoinPassword.Text.Trim(), roomNameToJoin);
            LaunchAcsExe();
        }

        private void OnBrowseAcPathClick(object sender, EventArgs e)
        {
            using (FolderBrowserDialog fbd = new FolderBrowserDialog())
            {
                fbd.Description = "请选择神力科莎安装目录 (包含 acs.exe)";
                if (Directory.Exists(_txtAcPath.Text)) fbd.SelectedPath = _txtAcPath.Text;
                if (fbd.ShowDialog() == DialogResult.OK) _txtAcPath.Text = fbd.SelectedPath;
            }
        }

        private void OnAutoDetectClick(object sender, EventArgs e)
        {
            string detected = DetectAssettoCorsaPath();
            if (!string.IsNullOrEmpty(detected))
            {
                _txtAcPath.Text = detected;
                MessageBox.Show("已自动找到神力科莎路径：\r\n" + detected, "检测成功", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else MessageBox.Show("未能自动检测到 Steam 中的神力科莎，请手动选择目录。", "未找到", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private void OnSaveSettingsClick(object sender, EventArgs e)
        {
            _config.AcPath = _txtAcPath.Text.Trim();
            _config.PlayerName = string.IsNullOrWhiteSpace(_txtPlayerName.Text) ? Environment.UserName : _txtPlayerName.Text.Trim();
            _config.TeamName = _txtTeamName.Text.Trim();
            _config.SteamGuid = _txtSteamGuid.Text.Trim();
            _config.DefaultPort = (int)_numSetDefaultPort.Value;
            _config.DefaultHttpPort = (int)_numSetDefaultHttpPort.Value;
            _config.AssettoServerPath = _txtAssettoServerPath.Text.Trim();
            _config.DarkTheme = (_cmbThemeMode.SelectedIndex == 0);
            _config.ConfirmBeforeInstallMod = _chkSetConfirmMod.Checked;
            _config.ConfirmBeforeHost = _chkSetConfirmHost.Checked;
            SaveConfig();

            _numHostPort.Value = _config.DefaultPort;
            _numHostHttpPort.Value = _config.DefaultHttpPort;
            _numJoinPort.Value = _config.DefaultPort;
            _numJoinHttpPort.Value = _config.DefaultHttpPort;

            ScanContentAndRefreshUi();
            MessageBox.Show("全部设置已保存！", "已保存", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void OnAddFirewallRulesClick(object sender, EventArgs e)
        {
            try
            {
                string cmd = "/c " +
                    "netsh advfirewall firewall delete rule name=\"AC_LAN_UDP_9600\" >nul 2>&1 & " +
                    "netsh advfirewall firewall delete rule name=\"AC_LAN_TCP_9600\" >nul 2>&1 & " +
                    "netsh advfirewall firewall delete rule name=\"AC_LAN_HTTP_8081\" >nul 2>&1 & " +
                    "netsh advfirewall firewall delete rule name=\"AC_LAN_Discovery_45678\" >nul 2>&1 & " +
                    "netsh advfirewall firewall add rule name=\"AC_LAN_UDP_9600\" dir=in action=allow protocol=UDP localport=9600 & " +
                    "netsh advfirewall firewall add rule name=\"AC_LAN_TCP_9600\" dir=in action=allow protocol=TCP localport=9600 & " +
                    "netsh advfirewall firewall add rule name=\"AC_LAN_HTTP_8081\" dir=in action=allow protocol=TCP localport=8081 & " +
                    "netsh advfirewall firewall add rule name=\"AC_LAN_Discovery_45678\" dir=in action=allow protocol=UDP localport=45678";

                ProcessStartInfo psi = new ProcessStartInfo("cmd.exe", cmd);
                psi.Verb = "runas";
                psi.UseShellExecute = true;
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                Process p = Process.Start(psi);
                p.WaitForExit();
                MessageBox.Show("已添加 Windows 防火墙入站放行规则 (9600 / 8081 / 45678)！", "完成", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("未能添加防火墙规则：\r\n" + ex.Message, "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void RefreshDiagnostics()
        {
            if (_txtDiagLog == null) return;
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("=== 本机网络接口 (IPv4) ===");
            foreach (string ip in GetAllLocalIpv4Addresses()) sb.AppendLine("  * " + ip);
            sb.AppendLine();
            sb.AppendLine("=== 屏幕显示与高清缩放 (DPI) ===");
            int dpiPct = (int)Math.Round(_currentDpi * 100f / 96f);
            sb.AppendLine(string.Format("  当前窗口 DPI  : {0} DPI ({1}% 缩放 · Per-Monitor V2 高清矢量渲染)", (int)Math.Round(_currentDpi), dpiPct));
            sb.AppendLine();
            sb.AppendLine("=== 游戏核心文件自检 ===");
            string acs = string.IsNullOrEmpty(_config.AcPath) ? "" : Path.Combine(_config.AcPath, "acs.exe");
            string srv = string.IsNullOrEmpty(_config.AcPath) ? "" : Path.Combine(_config.AcPath, @"server\acServer.exe");
            string appIdTxt = string.IsNullOrEmpty(_config.AcPath) ? "" : Path.Combine(_config.AcPath, "steam_appid.txt");
            sb.AppendLine("  acs.exe        : " + (File.Exists(acs) ? "OK" : "缺失"));
            sb.AppendLine("  acServer.exe   : " + (File.Exists(srv) ? "OK" : "缺失"));
            sb.AppendLine("  steam_appid.txt: " + (File.Exists(appIdTxt) ? "OK (244210)" : "启动游戏时将自动创建"));
            sb.AppendLine("  已扫描车辆   : " + _cars.Count);
            sb.AppendLine("  已扫描赛道   : " + _tracks.Count);
            sb.AppendLine("  用户 MOD 数  : " + _installedMods.Count);
            sb.AppendLine();
            sb.AppendLine("=== 联机 AI 车流环境自检 ===");
            sb.AppendLine("  AssettoServer: " + (IsAssettoServerConfigured() ? "OK (已绑定)" : "未安装/未绑定"));
            bool netReady;
            string netDesc = DetectAspNetCoreRuntimeStatus(out netReady);
            sb.AppendLine("  .NET 运行库  : " + (netReady ? ("OK (" + netDesc + ")") : netDesc));
            sb.AppendLine("  CSP 补丁     : " + (IsCspInstalled() ? "OK (dwrite.dll 已安装)" : "未安装 (进 AI 房必装)"));
            sb.AppendLine();
            sb.AppendLine("=== 远程联机提示 ===");
            sb.AppendLine("1. 同局域网/Wi-Fi：直接建房，好友在联机页自动发现房间。");
            sb.AppendLine("2. 异地联机：推荐双方安装 Radmin VPN 或 ZeroTier，输入虚拟 IP 探测并直连。");
            sb.AppendLine("3. 好友无法连接时，房主点击上方“一键放行联机防火墙端口”。");
            sb.AppendLine("4. 联机加 AI 人机：点击联机页或设置页的【AI 安装教程】一键导入部署。");
            _txtDiagLog.Text = sb.ToString();
        }

        private void AppendServerLog(string line)
        {
            if (IsDisposed || _rtbServerLog == null || _rtbServerLog.IsDisposed) return;
            if (InvokeRequired) { BeginInvoke(new Action<string>(AppendServerLog), line); return; }
            _rtbServerLog.AppendText(line + "\r\n");
            _rtbServerLog.SelectionStart = _rtbServerLog.TextLength;
            _rtbServerLog.ScrollToCaret();
        }

        private void OpenFolderSafe(string path)
        {
            if (!string.IsNullOrEmpty(path) && Directory.Exists(path))
                Process.Start(new ProcessStartInfo("explorer.exe", path) { UseShellExecute = true });
            else
                MessageBox.Show("目录不存在：" + path, "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private string GetPrimaryLocalIp()
        {
            List<string> ips = GetAllLocalIpv4Addresses();
            return ips.Count > 0 ? ips[0] : "127.0.0.1";
        }

        private List<string> GetAllLocalIpv4Addresses()
        {
            List<string> physicalLan = new List<string>();
            List<string> otherUp = new List<string>();
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    string meta = ((ni.Name ?? "") + " " + (ni.Description ?? "")).ToLowerInvariant();
                    bool isVirtualOrVpn =
                        meta.Contains("virtual") || meta.Contains("vmware") || meta.Contains("hyper-v") ||
                        meta.Contains("vethernet") || meta.Contains("wintun") || meta.Contains("tap-") ||
                        meta.Contains("tun") || meta.Contains("quickfox") || meta.Contains("clash") ||
                        meta.Contains("radmin") || meta.Contains("zerotier") || meta.Contains("tailscale") ||
                        meta.Contains("vpn");

                    foreach (UnicastIPAddressInformation ua in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily == AddressFamily.InterNetwork)
                        {
                            string ipStr = ua.Address.ToString();
                            if (ipStr.StartsWith("169.254.")) continue;
                            if (!isVirtualOrVpn && (ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 || ni.NetworkInterfaceType == NetworkInterfaceType.Ethernet))
                            {
                                if (!physicalLan.Contains(ipStr)) physicalLan.Add(ipStr);
                            }
                            else
                            {
                                if (!otherUp.Contains(ipStr)) otherUp.Add(ipStr);
                            }
                        }
                    }
                }
            }
            catch { }

            List<string> result = new List<string>();
            result.AddRange(physicalLan);
            foreach (string ip in otherUp)
            {
                if (!result.Contains(ip)) result.Add(ip);
            }
            return result;
        }

        private void OnMainFormClosing(object sender, FormClosingEventArgs e)
        {
            _isClosing = true;
            StopServerProcess();
            if (_cleanupTimer != null) _cleanupTimer.Stop();
            if (_gameWatchTimer != null) _gameWatchTimer.Stop();
            try { if (_listenerUdp != null) _listenerUdp.Close(); }
            catch { }
            if (_dpiScaler != null) { _dpiScaler.Dispose(); _dpiScaler = null; }
        }

        [STAThread]
        public static void Main()
        {
            DpiHelper.EnableHighDpiSupport();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }
}
