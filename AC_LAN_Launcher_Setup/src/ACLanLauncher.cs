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
        private bool _forceReapply = false;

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

            if (!fromWmDpiChanged && !_forceReapply && Math.Abs(targetDpi - _appliedDpi) < 0.5f && Math.Abs(fontScale - 1.0f) < 0.005f)
            {
                return;
            }
            _forceReapply = false;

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

        public void UpdateFontFamily(string fontName)
        {
            if (string.IsNullOrEmpty(fontName)) return;
            for (int i = 0; i < _items.Count; i++)
            {
                ControlMetrics m = _items[i];
                if (m.BaseFont == null) continue;
                if (string.Equals(m.BaseFont.Name, "Consolas", StringComparison.OrdinalIgnoreCase)) continue;
                if (!string.Equals(m.BaseFont.Name, fontName, StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        m.BaseFont = new Font(fontName, m.BaseFont.Size, m.BaseFont.Style, m.BaseFont.Unit);
                    }
                    catch { }
                }
            }
            _forceReapply = true;
            ApplyDpi(_appliedDpi, false, null);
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
            get { return IsMissingLocally ? I18n.F("car.missing_local", Id) : Id; }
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
        public bool IsCar { get; set; }
        public string Kind { get; set; }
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
        public string Language { get; set; }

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
            Language = "";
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
            if (origin == ContentOrigin.BaseGame) return I18n.T("origin.base");
            if (origin == ContentOrigin.OfficialDlc) return I18n.T("origin.dlc");
            return I18n.T("origin.mod");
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
        private const string AppVersion = "2.4.0";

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
        private ComboBox _cmbLanguage;
        private CheckBox _chkSetConfirmHost;
        private CheckBox _chkSetConfirmMod;
        private TextBox _txtDiagLog;
        private Button _btnCopyIp;
        private string _lastAutoRoomName = "";

        // Live Multi-Language Localization Bindings
        private readonly List<KeyValuePair<Control, string>> _i18nControls = new List<KeyValuePair<Control, string>>();
        private readonly List<KeyValuePair<Control, string>> _i18nArrowControls = new List<KeyValuePair<Control, string>>();
        private readonly List<KeyValuePair<ColumnHeader, string>> _i18nColumns = new List<KeyValuePair<ColumnHeader, string>>();
        private readonly List<KeyValuePair<ComboBox, string[]>> _i18nCombos = new List<KeyValuePair<ComboBox, string[]>>();
        private bool _isUpdatingI18n = false;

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

            Text = I18n.F("app.title", AppVersion);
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
            I18n.SetLanguage(string.IsNullOrEmpty(_config.Language) ? I18n.DetectSystemLanguage() : _config.Language);
            Text = I18n.F("app.title", AppVersion);
            Font = new Font(I18n.GetUiFontName(), 9.2f, FontStyle.Regular);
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
            ApplyLanguageToUi();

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
                    else if (key == "Language") _config.Language = val;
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
                sb.AppendLine("Language=" + (_config.Language ?? ""));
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
            lblLogoSub.Text = I18n.F("app.sidebar_sub", AppVersion);
            lblLogoSub.Tag = "i18n_sidebar_sub";
            lblLogoSub.Font = new Font(I18n.GetUiFontName(), 8.5f, FontStyle.Regular);
            lblLogoSub.ForeColor = TextMuted;
            lblLogoSub.Location = new Point(20, 44);
            lblLogoSub.AutoSize = true;
            logoBox.Controls.Add(lblLogoSub);
            _i18nControls.Add(new KeyValuePair<Control, string>(lblLogoSub, "app.sidebar_sub"));

            sidebar.Controls.Add(logoBox);

            string[] menuKeys = new string[]
            {
                "nav.home",
                "nav.mods",
                "nav.lan",
                "nav.settings"
            };

            for (int i = 0; i < menuKeys.Length; i++)
            {
                int pageIndex = i;
                Button btn = new Button();
                btn.Text = I18n.T(menuKeys[i]);
                btn.Location = new Point(10, 98 + i * 52);
                btn.Size = new Size(180, 44);
                btn.FlatStyle = FlatStyle.Flat;
                btn.FlatAppearance.BorderSize = 0;
                btn.TextAlign = ContentAlignment.MiddleLeft;
                btn.Font = new Font(I18n.GetUiFontName(), 9.2f, FontStyle.Bold);
                btn.Cursor = Cursors.Hand;
                btn.Click += new EventHandler(delegate(object s, EventArgs e) { SwitchPage(pageIndex); });
                sidebar.Controls.Add(btn);
                _navButtons.Add(btn);
                BindText(btn, menuKeys[i]);
            }

            // Sidebar bottom quick status & Steam launch (docked bottom so it stays pinned at any DPI/aspect ratio)
            Panel sideBottom = new Panel();
            sideBottom.Dock = DockStyle.Bottom;
            sideBottom.Height = 136;
            sideBottom.BackColor = BgSidebar;
            sideBottom.Tag = "bg_sidebar";

            Button btnSideSteam = CreateStyledButton(I18n.T("side.launch_steam"), AccentBlue, 12, 6, 176, 36);
            btnSideSteam.Click += new EventHandler(OnLaunchSteamClick);
            sideBottom.Controls.Add(btnSideSteam);
            BindText(btnSideSteam, "side.launch_steam");

            Button btnSideOrig = CreateStyledButton(I18n.T("side.launch_orig"), Color.FromArgb(51, 58, 74), 12, 48, 176, 34);
            btnSideOrig.Click += new EventHandler(OnLaunchOriginalClick);
            sideBottom.Controls.Add(btnSideOrig);
            BindText(btnSideOrig, "side.launch_orig");

            Label lblDragHint = new Label();
            lblDragHint.Text = I18n.T("side.drag_hint");
            lblDragHint.Font = new Font(I18n.GetUiFontName(), 7.8f, FontStyle.Regular);
            lblDragHint.ForeColor = TextMuted;
            lblDragHint.Tag = "lbl_muted";
            lblDragHint.Location = new Point(8, 88);
            lblDragHint.Size = new Size(184, 38);
            lblDragHint.TextAlign = ContentAlignment.MiddleCenter;
            sideBottom.Controls.Add(lblDragHint);
            BindText(lblDragHint, "side.drag_hint");

            sidebar.Controls.Add(sideBottom);

            // Top status bar on right
            Panel topBar = new Panel();
            topBar.Dock = DockStyle.Top;
            topBar.Height = 44;
            topBar.BackColor = BgCard;
            topBar.Tag = "bg_card";

            _lblStatusBadge = new Label();
            _lblStatusBadge.Text = I18n.T("status.detecting");
            _lblStatusBadge.Font = new Font(I18n.GetUiFontName(), 9f, FontStyle.Bold);
            _lblStatusBadge.ForeColor = AccentGreen;
            _lblStatusBadge.Location = new Point(16, 12);
            _lblStatusBadge.AutoSize = true;
            topBar.Controls.Add(_lblStatusBadge);

            _lblIpBanner = new Label();
            _lblIpBanner.Text = I18n.F("top.ip_banner", GetPrimaryLocalIp());
            _lblIpBanner.Font = new Font(I18n.GetUiFontName(), 8.8f, FontStyle.Regular);
            _lblIpBanner.ForeColor = TextMuted;
            _lblIpBanner.Tag = "lbl_muted";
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
        // Custom Vector Icon Badge Renderer (Base / DLC / MOD)
        // ============================================================
        private void DrawOriginBadge(Graphics g, ContentOrigin origin, int x, int y, int height)
        {
            float s = _currentDpi / 96f;
            float fontScale = _currentDpi / _primaryDpi;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            Color badgeBg = ContentClassifier.GetOriginColor(origin);
            int badgeW = ScalePx(66);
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
            using (Font f = new Font(I18n.GetUiFontName(), 7.5f * fontScale, FontStyle.Bold))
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
                string uiFont = I18n.GetUiFontName();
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
                    int textX = e.Bounds.X + ScalePx(76);
                    string mainText = item.DisplayName;
                    string subText = " [" + item.SubLabel + "]";

                    using (SolidBrush brMain = new SolidBrush(TextPrimary))
                    using (SolidBrush brSub = new SolidBrush(TextMuted))
                    using (Font fMain = new Font(uiFont, 9f * fontScale, FontStyle.Regular))
                    using (Font fSub = new Font(uiFont, 8f * fontScale, FontStyle.Regular))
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
            pnl.Tag = "bg_card";
            pnl.Paint += new PaintEventHandler(delegate(object s, PaintEventArgs e) {
                float fontScale = _currentDpi / _primaryDpi;
                int cx = 0;
                int badgeH = Math.Max(14, pnl.Height - ScalePx(4));
                int badgeY = ScalePx(2);
                string tPref = I18n.T("legend.prefix");
                string tBase = I18n.T("legend.base");
                string tDlc = I18n.T("legend.dlc");
                string tMod = I18n.T("legend.mod");
                e.Graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
                using (Font f = new Font(I18n.GetUiFontName(), 8.1f * fontScale, FontStyle.Regular))
                using (SolidBrush br = new SolidBrush(TextMuted))
                {
                    float textY = (pnl.Height - e.Graphics.MeasureString(tPref, f).Height) / 2f;
                    e.Graphics.DrawString(tPref, f, br, cx, textY);
                    cx += Math.Max(ScalePx(40), (int)Math.Ceiling(e.Graphics.MeasureString(tPref, f).Width) + ScalePx(4));
                    DrawOriginBadge(e.Graphics, ContentOrigin.BaseGame, cx, badgeY, badgeH);
                    cx += ScalePx(70);
                    e.Graphics.DrawString(tBase, f, br, cx, textY);
                    cx += Math.Max(ScalePx(36), (int)Math.Ceiling(e.Graphics.MeasureString(tBase, f).Width) + ScalePx(8));
                    DrawOriginBadge(e.Graphics, ContentOrigin.OfficialDlc, cx, badgeY, badgeH);
                    cx += ScalePx(70);
                    e.Graphics.DrawString(tDlc, f, br, cx, textY);
                    cx += Math.Max(ScalePx(52), (int)Math.Ceiling(e.Graphics.MeasureString(tDlc, f).Width) + ScalePx(8));
                    DrawOriginBadge(e.Graphics, ContentOrigin.UserMod, cx, badgeY, badgeH);
                    cx += ScalePx(70);
                    e.Graphics.DrawString(tMod, f, br, cx, textY);
                }
            });
            return pnl;
        }

        private void BindText(Control ctrl, string key)
        {
            if (ctrl != null && !string.IsNullOrEmpty(key))
            {
                _i18nControls.Add(new KeyValuePair<Control, string>(ctrl, key));
            }
        }

        private void BindArrowText(Control ctrl, string key)
        {
            if (ctrl != null && !string.IsNullOrEmpty(key))
            {
                _i18nArrowControls.Add(new KeyValuePair<Control, string>(ctrl, key));
            }
        }

        private void BindCol(ColumnHeader col, string key)
        {
            if (col != null && !string.IsNullOrEmpty(key))
            {
                _i18nColumns.Add(new KeyValuePair<ColumnHeader, string>(col, key));
            }
        }

        private void BindCombo(ComboBox cb, string[] itemKeys)
        {
            if (cb != null && itemKeys != null)
            {
                _i18nCombos.Add(new KeyValuePair<ComboBox, string[]>(cb, itemKeys));
            }
        }

        private ComboBox CreateOriginFilterCombo(int x, int y, int w)
        {
            string[] keys = new string[] { "origin.filter_all", "origin.filter_base", "origin.filter_dlc", "origin.filter_mod" };
            ComboBox cb = CreateComboBox(x, y, w);
            for (int i = 0; i < keys.Length; i++) cb.Items.Add(I18n.T(keys[i]));
            cb.SelectedIndex = 0;
            BindCombo(cb, keys);
            return cb;
        }

        private bool MatchesOriginFilter(ContentOrigin origin, int filterIndex)
        {
            if (filterIndex == 1) return origin == ContentOrigin.BaseGame;
            if (filterIndex == 2) return origin == ContentOrigin.OfficialDlc;
            if (filterIndex == 3) return origin == ContentOrigin.UserMod;
            return true;
        }

        private Panel CreateCard(int x, int y, int w, int h, string titleKey)
        {
            Panel card = new Panel();
            card.Location = new Point(x, y);
            card.Size = new Size(w, h);
            card.BackColor = BgCard;
            card.Tag = "bg_card";

            Label lbl = new Label();
            lbl.Text = I18n.T(titleKey);
            lbl.Font = new Font(I18n.GetUiFontName(), 10.2f, FontStyle.Bold);
            lbl.ForeColor = TextPrimary;
            lbl.Tag = "lbl_primary";
            lbl.Location = new Point(14, 11);
            lbl.AutoSize = true;
            card.Controls.Add(lbl);
            BindText(lbl, titleKey);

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
            btn.Font = new Font(I18n.GetUiFontName(), 9.0f, FontStyle.Bold);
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
            lbl.Font = new Font(I18n.GetUiFontName(), 8.5f, FontStyle.Regular);
            return lbl;
        }

        private Label CreateBoundFieldLabel(string key, int x, int y)
        {
            Label lbl = CreateFieldLabel(I18n.T(key), x, y);
            BindText(lbl, key);
            return lbl;
        }

        private ComboBox CreateBoundCombo(int x, int y, int w, string[] keys, int defaultIdx)
        {
            ComboBox cb = CreateComboBox(x, y, w);
            for (int i = 0; i < keys.Length; i++) cb.Items.Add(I18n.T(keys[i]));
            if (defaultIdx >= 0 && defaultIdx < cb.Items.Count) cb.SelectedIndex = defaultIdx;
            BindCombo(cb, keys);
            return cb;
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
            tb.Font = new Font(I18n.GetUiFontName(), 9.2f, FontStyle.Regular);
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
            cb.Font = new Font(I18n.GetUiFontName(), 9.2f, FontStyle.Regular);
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
            num.Font = new Font(I18n.GetUiFontName(), 9.2f, FontStyle.Regular);
            return num;
        }

        // ============================================================
        // PAGE 0: HOME (SINGLE PLAYER)
        // ============================================================
        private void BuildHomePage(Panel page)
        {
            // Left Card: Car, Track & Session
            Panel cardDrive = CreateCard(16, 16, 510, 560, "home.card_drive");

            cardDrive.Controls.Add(CreateLegendBar(14, 42, 480));

            cardDrive.Controls.Add(CreateBoundFieldLabel("home.lbl_car", 16, 74));
            _cmbSpCarFilter = CreateOriginFilterCombo(366, 70, 128);
            _cmbSpCarFilter.SelectedIndexChanged += new EventHandler(delegate(object s, EventArgs e) { if (!_isUpdatingI18n) RefreshSpCarDropdown(); });
            cardDrive.Controls.Add(_cmbSpCarFilter);

            _cmbSpCar = CreateComboBox(16, 98, 478);
            AttachOriginComboDraw(_cmbSpCar);
            _cmbSpCar.SelectedIndexChanged += new EventHandler(OnSpCarChanged);
            cardDrive.Controls.Add(_cmbSpCar);

            cardDrive.Controls.Add(CreateBoundFieldLabel("home.lbl_skin", 16, 136));
            _cmbSpSkin = CreateComboBox(16, 156, 478);
            cardDrive.Controls.Add(_cmbSpSkin);

            cardDrive.Controls.Add(CreateBoundFieldLabel("home.lbl_track", 16, 194));
            _cmbSpTrackFilter = CreateOriginFilterCombo(366, 190, 128);
            _cmbSpTrackFilter.SelectedIndexChanged += new EventHandler(delegate(object s, EventArgs e) { if (!_isUpdatingI18n) RefreshSpTrackDropdown(); });
            cardDrive.Controls.Add(_cmbSpTrackFilter);

            _cmbSpTrack = CreateComboBox(16, 218, 478);
            AttachOriginComboDraw(_cmbSpTrack);
            cardDrive.Controls.Add(_cmbSpTrack);

            cardDrive.Controls.Add(CreateBoundFieldLabel("home.lbl_mode", 16, 260));
            _cmbSpMode = CreateBoundCombo(16, 280, 478, new string[] {
                "home.mode.0", "home.mode.1", "home.mode.2", "home.mode.3", "home.mode.4"
            }, 1);
            _cmbSpMode.SelectedIndexChanged += new EventHandler(OnSpModeChanged);
            cardDrive.Controls.Add(_cmbSpMode);

            cardDrive.Controls.Add(CreateBoundFieldLabel("home.lbl_practice_min", 16, 322));
            _numSpPracticeMin = CreateNumeric(16, 342, 108, 0, 180, 15);
            cardDrive.Controls.Add(_numSpPracticeMin);

            cardDrive.Controls.Add(CreateBoundFieldLabel("home.lbl_qualify_min", 138, 322));
            _numSpQualifyMin = CreateNumeric(138, 342, 108, 0, 90, 10);
            cardDrive.Controls.Add(_numSpQualifyMin);

            cardDrive.Controls.Add(CreateBoundFieldLabel("home.lbl_race_laps", 260, 322));
            _numSpRaceLaps = CreateNumeric(260, 342, 108, 1, 100, 5);
            cardDrive.Controls.Add(_numSpRaceLaps);

            cardDrive.Controls.Add(CreateBoundFieldLabel("home.lbl_ai_count", 382, 322));
            _numSpAiCount = CreateNumeric(382, 342, 112, 0, 23, 7);
            cardDrive.Controls.Add(_numSpAiCount);

            cardDrive.Controls.Add(CreateBoundFieldLabel("home.lbl_ai_level", 16, 384));
            _numSpAiLevel = CreateNumeric(16, 404, 146, 70, 100, 92);
            cardDrive.Controls.Add(_numSpAiLevel);

            cardDrive.Controls.Add(CreateBoundFieldLabel("home.lbl_weather", 176, 384));
            _cmbSpWeather = CreateBoundCombo(176, 404, 154, new string[] {
                "home.weather.0", "home.weather.1", "home.weather.2", "home.weather.3", "home.weather.4"
            }, 0);
            cardDrive.Controls.Add(_cmbSpWeather);

            cardDrive.Controls.Add(CreateBoundFieldLabel("home.lbl_time", 344, 384));
            _cmbSpTime = CreateBoundCombo(344, 404, 150, new string[] {
                "home.time.0", "home.time.1", "home.time.2", "home.time.3"
            }, 1);
            cardDrive.Controls.Add(_cmbSpTime);

            _btnStartSp = CreateStyledButton(I18n.T("home.btn_start"), AccentRed, 16, 466, 478, 52);
            _btnStartSp.Font = new Font(I18n.GetUiFontName(), 11f, FontStyle.Bold);
            _btnStartSp.Click += new EventHandler(OnStartSinglePlayerClick);
            cardDrive.Controls.Add(_btnStartSp);

            page.Controls.Add(cardDrive);

            // Right Card: Realism, Difficulty & Systems
            Panel cardRules = CreateCard(542, 16, 444, 560, "home.card_rules");

            cardRules.Controls.Add(CreateBoundFieldLabel("home.lbl_abs", 16, 52));
            _cmbSpAbs = CreateBoundCombo(16, 72, 200, new string[] { "home.assist.0", "home.assist.1", "home.assist.2" }, 1);
            cardRules.Controls.Add(_cmbSpAbs);

            cardRules.Controls.Add(CreateBoundFieldLabel("home.lbl_tc", 228, 52));
            _cmbSpTc = CreateBoundCombo(228, 72, 200, new string[] { "home.assist.0", "home.assist.1", "home.assist.2" }, 1);
            cardRules.Controls.Add(_cmbSpTc);

            cardRules.Controls.Add(CreateBoundFieldLabel("home.lbl_tyre_wear", 16, 118));
            _numSpTyreWear = CreateNumeric(16, 138, 200, 0, 500, 100);
            cardRules.Controls.Add(_numSpTyreWear);

            cardRules.Controls.Add(CreateBoundFieldLabel("home.lbl_fuel_rate", 228, 118));
            _numSpFuelRate = CreateNumeric(228, 138, 200, 0, 500, 100);
            cardRules.Controls.Add(_numSpFuelRate);

            cardRules.Controls.Add(CreateBoundFieldLabel("home.lbl_damage", 16, 184));
            _numSpDamage = CreateNumeric(16, 204, 200, 0, 100, 50);
            cardRules.Controls.Add(_numSpDamage);

            cardRules.Controls.Add(CreateBoundFieldLabel("home.lbl_tyres_out", 228, 184));
            _numSpTyresOut = CreateNumeric(228, 204, 200, 2, 4, 2);
            cardRules.Controls.Add(_numSpTyresOut);

            _chkSpPenalties = new CheckBox();
            _chkSpPenalties.Text = I18n.T("home.chk_penalties");
            _chkSpPenalties.Checked = true;
            _chkSpPenalties.Location = new Point(16, 254);
            _chkSpPenalties.AutoSize = true;
            cardRules.Controls.Add(_chkSpPenalties);
            BindText(_chkSpPenalties, "home.chk_penalties");

            _chkSpStability = new CheckBox();
            _chkSpStability.Text = I18n.T("home.chk_stability");
            _chkSpStability.Checked = false;
            _chkSpStability.Location = new Point(16, 286);
            _chkSpStability.AutoSize = true;
            cardRules.Controls.Add(_chkSpStability);
            BindText(_chkSpStability, "home.chk_stability");

            _chkSpAutoClutch = new CheckBox();
            _chkSpAutoClutch.Text = I18n.T("home.chk_autoclutch");
            _chkSpAutoClutch.Checked = true;
            _chkSpAutoClutch.Location = new Point(16, 318);
            _chkSpAutoClutch.AutoSize = true;
            cardRules.Controls.Add(_chkSpAutoClutch);
            BindText(_chkSpAutoClutch, "home.chk_autoclutch");

            _chkSpAutoShifter = new CheckBox();
            _chkSpAutoShifter.Text = I18n.T("home.chk_autoshifter");
            _chkSpAutoShifter.Checked = false;
            _chkSpAutoShifter.Location = new Point(228, 318);
            _chkSpAutoShifter.AutoSize = true;
            cardRules.Controls.Add(_chkSpAutoShifter);
            BindText(_chkSpAutoShifter, "home.chk_autoshifter");

            _chkSpBlankets = new CheckBox();
            _chkSpBlankets.Text = I18n.T("home.chk_blankets");
            _chkSpBlankets.Checked = true;
            _chkSpBlankets.Location = new Point(16, 350);
            _chkSpBlankets.AutoSize = true;
            cardRules.Controls.Add(_chkSpBlankets);
            BindText(_chkSpBlankets, "home.chk_blankets");

            // Quick Realism Presets
            cardRules.Controls.Add(CreateBoundFieldLabel("home.lbl_presets", 16, 396));
            Button btnPresetGamer = CreateStyledButton(I18n.T("home.btn_preset_gamer"), Color.FromArgb(45, 58, 78), 16, 420, 128, 34);
            btnPresetGamer.Click += new EventHandler(delegate(object s, EventArgs e) {
                _cmbSpAbs.SelectedIndex = 2; _cmbSpTc.SelectedIndex = 2;
                _numSpTyreWear.Value = 0; _numSpFuelRate.Value = 0; _numSpDamage.Value = 0;
                _chkSpPenalties.Checked = false; _chkSpStability.Checked = true; _chkSpAutoClutch.Checked = true; _chkSpAutoShifter.Checked = true; _chkSpBlankets.Checked = true;
            });
            cardRules.Controls.Add(btnPresetGamer);
            BindText(btnPresetGamer, "home.btn_preset_gamer");

            Button btnPresetBalanced = CreateStyledButton(I18n.T("home.btn_preset_balanced"), Color.FromArgb(45, 58, 78), 156, 420, 128, 34);
            btnPresetBalanced.Click += new EventHandler(delegate(object s, EventArgs e) {
                _cmbSpAbs.SelectedIndex = 1; _cmbSpTc.SelectedIndex = 1;
                _numSpTyreWear.Value = 100; _numSpFuelRate.Value = 100; _numSpDamage.Value = 50;
                _chkSpPenalties.Checked = true; _numSpTyresOut.Value = 2; _chkSpStability.Checked = false; _chkSpAutoClutch.Checked = true; _chkSpBlankets.Checked = true;
            });
            cardRules.Controls.Add(btnPresetBalanced);
            BindText(btnPresetBalanced, "home.btn_preset_balanced");

            Button btnPresetPro = CreateStyledButton(I18n.T("home.btn_preset_pro"), AccentRed, 296, 420, 132, 34);
            btnPresetPro.Click += new EventHandler(delegate(object s, EventArgs e) {
                _cmbSpAbs.SelectedIndex = 0; _cmbSpTc.SelectedIndex = 0;
                _numSpTyreWear.Value = 100; _numSpFuelRate.Value = 100; _numSpDamage.Value = 100;
                _chkSpPenalties.Checked = true; _numSpTyresOut.Value = 2; _chkSpStability.Checked = false; _chkSpAutoClutch.Checked = false; _chkSpAutoShifter.Checked = false; _chkSpBlankets.Checked = false;
            });
            cardRules.Controls.Add(btnPresetPro);
            BindText(btnPresetPro, "home.btn_preset_pro");

            Button btnRescan = CreateStyledButton(I18n.T("home.btn_rescan"), AccentGreen, 16, 480, 412, 38);
            btnRescan.Click += new EventHandler(delegate(object s, EventArgs e) {
                ScanContentAndRefreshUi();
                MessageBox.Show(I18n.F("home.rescan_done_msg", _cars.Count, _tracks.Count), I18n.T("home.rescan_done_title"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            });
            cardRules.Controls.Add(btnRescan);
            BindText(btnRescan, "home.btn_rescan");

            page.Controls.Add(cardRules);

            // Bottom stats bar
            Panel cardStats = CreateCard(16, 590, 970, 110, "home.card_stats");
            _lblHomeStats = new Label();
            _lblHomeStats.Location = new Point(16, 46);
            _lblHomeStats.Size = new Size(936, 54);
            _lblHomeStats.ForeColor = TextMuted;
            _lblHomeStats.Tag = "lbl_muted";
            cardStats.Controls.Add(_lblHomeStats);
            page.Controls.Add(cardStats);

            OnSpModeChanged(null, EventArgs.Empty);
        }

        private void OnSpModeChanged(object sender, EventArgs e)
        {
            if (_isUpdatingI18n) return;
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
                MessageBox.Show(I18n.T("msg.select_car_track"), I18n.T("common.tip"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
            Panel cardList = CreateCard(16, 16, 660, 684, "mods.card_list");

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
            lblDrop.Text = I18n.T("mods.drop_banner");
            lblDrop.Font = new Font(I18n.GetUiFontName(), 9.0f, FontStyle.Bold);
            lblDrop.ForeColor = Color.FromArgb(216, 180, 254);
            lblDrop.Location = new Point(14, 8);
            lblDrop.Size = new Size(600, 48);
            lblDrop.TextAlign = ContentAlignment.MiddleCenter;
            dropBanner.Controls.Add(lblDrop);
            BindText(lblDrop, "mods.drop_banner");

            EventHandler pickMod = new EventHandler(delegate(object s, EventArgs e) {
                using (OpenFileDialog ofd = new OpenFileDialog())
                {
                    ofd.Title = I18n.T("mods.ofd_title");
                    ofd.Filter = I18n.T("mods.ofd_filter");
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
            _cmbModTypeFilter = CreateBoundCombo(16, 124, 108, new string[] { "mods.filter.0", "mods.filter.1", "mods.filter.2" }, 0);
            _cmbModTypeFilter.SelectedIndexChanged += new EventHandler(delegate(object s, EventArgs e) { if (!_isUpdatingI18n) RefreshModsListView(); });
            cardList.Controls.Add(_cmbModTypeFilter);

            _txtModSearch = CreateTextBox(130, 124, 158, "");
            _txtModSearch.TextChanged += new EventHandler(delegate(object s, EventArgs e) { RefreshModsListView(); });
            cardList.Controls.Add(_txtModSearch);

            Button btnExportMod = CreateStyledButton(I18n.T("mods.btn_export"), AccentBlue, 296, 122, 120, 28);
            btnExportMod.Click += new EventHandler(OnExportSelectedModsClick);
            cardList.Controls.Add(btnExportMod);
            BindText(btnExportMod, "mods.btn_export");

            Button btnOpenModFolder = CreateStyledButton(I18n.T("mods.btn_open_folder"), Color.FromArgb(51, 58, 74), 424, 122, 106, 28);
            btnOpenModFolder.Click += new EventHandler(OnOpenSelectedModFolderClick);
            cardList.Controls.Add(btnOpenModFolder);
            BindText(btnOpenModFolder, "mods.btn_open_folder");

            Button btnDeleteMod = CreateStyledButton(I18n.T("mods.btn_delete"), AccentRed, 538, 122, 106, 28);
            btnDeleteMod.Click += new EventHandler(OnDeleteSelectedModClick);
            cardList.Controls.Add(btnDeleteMod);
            BindText(btnDeleteMod, "mods.btn_delete");

            _lvMods = new ListView();
            _lvMods.Location = new Point(16, 162);
            _lvMods.Size = new Size(628, 480);
            _lvMods.View = View.Details;
            _lvMods.FullRowSelect = true;
            _lvMods.MultiSelect = true;
            _lvMods.BackColor = BgInput;
            _lvMods.ForeColor = TextPrimary;
            _lvMods.BorderStyle = BorderStyle.FixedSingle;
            BindCol(_lvMods.Columns.Add(I18n.T("mods.col_type"), 88), "mods.col_type");
            BindCol(_lvMods.Columns.Add(I18n.T("mods.col_name"), 230), "mods.col_name");
            BindCol(_lvMods.Columns.Add(I18n.T("mods.col_id"), 150), "mods.col_id");
            BindCol(_lvMods.Columns.Add(I18n.T("mods.col_author"), 145), "mods.col_author");
            cardList.Controls.Add(_lvMods);

            _lblModCount = new Label();
            _lblModCount.Location = new Point(16, 650);
            _lblModCount.Size = new Size(628, 24);
            _lblModCount.ForeColor = TextMuted;
            _lblModCount.Tag = "lbl_muted";
            _lblModCount.Text = I18n.T("mods.count_initial");
            cardList.Controls.Add(_lblModCount);

            page.Controls.Add(cardList);

            // Right: Popular Assetto Corsa MOD Websites
            Panel cardSites = CreateCard(692, 16, 294, 684, "mods.card_sites");

            string[] siteUrls = new string[]
            {
                "https://www.overtake.gg/downloads/categories/assetto-corsa.1/",
                "https://www.assettoworld.com/",
                "https://www.vosan.co/",
                "https://shutokorevivalproject.com/",
                "https://racesimstudio.com/",
                "https://www.virtual-racing-cars.com/",
                "https://assettocorsa.club/"
            };

            for (int i = 0; i < siteUrls.Length; i++)
            {
                string titleKey = "mods.site." + i + ".title";
                string descKey = "mods.site." + i + ".desc";
                string url = siteUrls[i];

                Panel siteCard = new Panel();
                siteCard.Location = new Point(14, 48 + i * 88);
                siteCard.Size = new Size(266, 78);
                siteCard.BackColor = BgInput;
                siteCard.Tag = "site_card";
                siteCard.Cursor = Cursors.Hand;

                Label lTitle = new Label();
                lTitle.Text = I18n.T(titleKey) + "  ↗";
                lTitle.Font = new Font(I18n.GetUiFontName(), 9.1f, FontStyle.Bold);
                lTitle.ForeColor = AccentBlue;
                lTitle.Location = new Point(10, 8);
                lTitle.AutoSize = true;
                siteCard.Controls.Add(lTitle);
                BindArrowText(lTitle, titleKey);

                Label lDesc = new Label();
                lDesc.Text = I18n.T(descKey);
                lDesc.Font = new Font(I18n.GetUiFontName(), 8f, FontStyle.Regular);
                lDesc.ForeColor = TextMuted;
                lDesc.Tag = "lbl_muted";
                lDesc.Location = new Point(10, 30);
                lDesc.Size = new Size(246, 42);
                siteCard.Controls.Add(lDesc);
                BindText(lDesc, descKey);

                EventHandler openSite = new EventHandler(delegate(object s, EventArgs e) {
                    try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
                    catch (Exception ex) { MessageBox.Show(I18n.F("mods.open_browser_err", ex.Message), I18n.T("common.error"), MessageBoxButtons.OK, MessageBoxIcon.Error); }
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

            string carTypeText = I18n.T("mods.type_car");
            string trackTypeText = I18n.T("mods.type_track");
            string unknownText = I18n.T("common.unknown");

            foreach (CarInfo c in _cars)
            {
                if (c.Origin == ContentOrigin.UserMod)
                {
                    InstalledModEntry entry = new InstalledModEntry();
                    entry.IsCar = true;
                    entry.Kind = carTypeText;
                    entry.Id = c.Id;
                    entry.Name = c.DisplayName;
                    entry.Author = string.IsNullOrEmpty(c.Author) ? unknownText : c.Author;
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
                    entry.IsCar = false;
                    entry.Kind = trackTypeText;
                    entry.Id = t.Id;
                    entry.Name = t.DisplayName;
                    entry.Author = string.IsNullOrEmpty(t.Author) ? unknownText : t.Author;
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
                if (typeFilter == 1 && !m.IsCar) continue;
                if (typeFilter == 2 && m.IsCar) continue;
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

            _lblModCount.Text = I18n.F("mods.count_fmt", _installedMods.Count, shown);
        }

        private void OnExportSelectedModsClick(object sender, EventArgs e)
        {
            if (_lvMods.SelectedItems.Count == 0)
            {
                MessageBox.Show(I18n.T("mods.export_none"), I18n.T("common.tip"), MessageBoxButtons.OK, MessageBoxIcon.Information);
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
                MessageBox.Show(I18n.T("mods.export_dir_missing"), I18n.T("common.tip"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string defaultName = selected.Count == 1
                ? (selected[0].Id + "_AC_MOD.zip")
                : ("AC_MOD_Pack_" + DateTime.Now.ToString("yyyyMMdd_HHmm") + ".zip");

            using (SaveFileDialog sfd = new SaveFileDialog())
            {
                sfd.Title = I18n.T("mods.export_sfd_title");
                sfd.Filter = I18n.T("mods.export_sfd_filter");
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
                            string basePrefix = entry.IsCar
                                ? ("content/cars/" + entry.Id)
                                : ("content/tracks/" + entry.Id);
                            AddDirectoryToZip(archive, entry.FolderPath, basePrefix);
                        }
                    }

                    Cursor = Cursors.Default;
                    DialogResult openDir = MessageBox.Show(
                        I18n.F("mods.export_ok_msg", selected.Count, outZip),
                        I18n.T("mods.export_ok_title"), MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                    if (openDir == DialogResult.Yes)
                    {
                        Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + outZip + "\"") { UseShellExecute = true });
                    }
                }
                catch (Exception ex)
                {
                    Cursor = Cursors.Default;
                    MessageBox.Show(I18n.F("mods.export_err_msg", ex.Message), I18n.T("mods.export_err_title"), MessageBoxButtons.OK, MessageBoxIcon.Error);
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
                MessageBox.Show(I18n.T("mods.open_none"), I18n.T("common.tip"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            InstalledModEntry entry = _lvMods.SelectedItems[0].Tag as InstalledModEntry;
            if (entry != null) OpenFolderSafe(entry.FolderPath);
        }

        private void OnDeleteSelectedModClick(object sender, EventArgs e)
        {
            if (_lvMods.SelectedItems.Count == 0)
            {
                MessageBox.Show(I18n.T("mods.del_none"), I18n.T("common.tip"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            InstalledModEntry entry = _lvMods.SelectedItems[0].Tag as InstalledModEntry;
            if (entry == null || string.IsNullOrEmpty(entry.FolderPath)) return;

            DialogResult res = MessageBox.Show(
                I18n.F("mods.del_confirm_msg", entry.Kind, entry.Name, entry.FolderPath),
                I18n.T("mods.del_confirm_title"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning);

            if (res != DialogResult.Yes) return;

            try
            {
                if (Directory.Exists(entry.FolderPath))
                {
                    Directory.Delete(entry.FolderPath, true);
                }
                ScanContentAndRefreshUi();
                MessageBox.Show(I18n.F("mods.del_done_msg", entry.Name), I18n.T("mods.del_done_title"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(I18n.F("mods.del_err_msg", ex.Message), I18n.T("mods.del_err_title"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ============================================================
        // PAGE 2: MULTIPLAYER (JOIN + HOST WITH FULL RACE RULES)
        // ============================================================
        private void BuildLanPage(Panel page)
        {
            TabControl subTabs = new TabControl();
            subTabs.Dock = DockStyle.Fill;
            subTabs.Font = new Font(I18n.GetUiFontName(), 9.6f, FontStyle.Bold);
            subTabs.Padding = new Point(16, 6);

            TabPage tabJoin = new TabPage(I18n.T("lan.tab_join"));
            tabJoin.BackColor = BgDark;
            tabJoin.AutoScroll = true;
            BuildLanJoinSubTab(tabJoin);
            BindText(tabJoin, "lan.tab_join");

            TabPage tabHost = new TabPage(I18n.T("lan.tab_host"));
            tabHost.BackColor = BgDark;
            tabHost.AutoScroll = true;
            BuildLanHostSubTab(tabHost);
            BindText(tabHost, "lan.tab_host");

            subTabs.TabPages.Add(tabJoin);
            subTabs.TabPages.Add(tabHost);
            page.Controls.Add(subTabs);
        }

        private void BuildLanJoinSubTab(TabPage page)
        {
            Panel cardList = CreateCard(14, 14, 962, 310, "join.card_list");

            _btnRefreshRooms = CreateStyledButton(I18n.T("join.btn_refresh"), AccentBlue, 798, 6, 150, 26);
            _btnRefreshRooms.Font = new Font(I18n.GetUiFontName(), 8.5f, FontStyle.Bold);
            _btnRefreshRooms.Click += new EventHandler(OnRefreshRoomsClick);
            cardList.Controls.Add(_btnRefreshRooms);
            BindText(_btnRefreshRooms, "join.btn_refresh");

            _lvRooms = new ListView();
            _lvRooms.Location = new Point(14, 48);
            _lvRooms.Size = new Size(934, 246);
            _lvRooms.View = View.Details;
            _lvRooms.FullRowSelect = true;
            _lvRooms.BackColor = BgInput;
            _lvRooms.ForeColor = TextPrimary;
            _lvRooms.BorderStyle = BorderStyle.FixedSingle;
            BindCol(_lvRooms.Columns.Add(I18n.T("join.col_room"), 180), "join.col_room");
            BindCol(_lvRooms.Columns.Add(I18n.T("join.col_ip"), 115), "join.col_ip");
            BindCol(_lvRooms.Columns.Add(I18n.T("join.col_port"), 58), "join.col_port");
            BindCol(_lvRooms.Columns.Add(I18n.T("join.col_track"), 150), "join.col_track");
            BindCol(_lvRooms.Columns.Add(I18n.T("join.col_tags"), 245), "join.col_tags");
            BindCol(_lvRooms.Columns.Add(I18n.T("join.col_cars"), 130), "join.col_cars");
            BindCol(_lvRooms.Columns.Add(I18n.T("join.col_pwd"), 48), "join.col_pwd");
            _lvRooms.SelectedIndexChanged += new EventHandler(OnRoomListSelected);
            cardList.Controls.Add(_lvRooms);

            page.Controls.Add(cardList);

            Panel cardDirect = CreateCard(14, 338, 962, 300, "join.card_direct");

            cardDirect.Controls.Add(CreateLegendBar(14, 44, 580));

            _chkJoinAutoShifter = new CheckBox();
            _chkJoinAutoShifter.Text = I18n.T("join.chk_autoshifter");
            _chkJoinAutoShifter.Checked = true;
            _chkJoinAutoShifter.Location = new Point(610, 46);
            _chkJoinAutoShifter.AutoSize = true;
            cardDirect.Controls.Add(_chkJoinAutoShifter);
            BindText(_chkJoinAutoShifter, "join.chk_autoshifter");

            cardDirect.Controls.Add(CreateBoundFieldLabel("join.lbl_ip", 14, 78));
            _txtJoinIp = CreateTextBox(14, 98, 210, "127.0.0.1");
            cardDirect.Controls.Add(_txtJoinIp);

            cardDirect.Controls.Add(CreateBoundFieldLabel("join.lbl_port", 238, 78));
            _numJoinPort = CreateNumeric(238, 98, 92, 1024, 65535, _config.DefaultPort);
            cardDirect.Controls.Add(_numJoinPort);

            cardDirect.Controls.Add(CreateBoundFieldLabel("join.lbl_http_port", 344, 78));
            _numJoinHttpPort = CreateNumeric(344, 98, 92, 1024, 65535, _config.DefaultHttpPort);
            cardDirect.Controls.Add(_numJoinHttpPort);

            Button btnProbe = CreateStyledButton(I18n.T("join.btn_probe"), AccentBlue, 450, 94, 174, 30);
            btnProbe.Click += new EventHandler(OnProbeRoomClick);
            cardDirect.Controls.Add(btnProbe);
            BindText(btnProbe, "join.btn_probe");

            cardDirect.Controls.Add(CreateBoundFieldLabel("join.lbl_pwd", 638, 78));
            _txtJoinPassword = CreateTextBox(638, 98, 308, "");
            cardDirect.Controls.Add(_txtJoinPassword);

            cardDirect.Controls.Add(CreateBoundFieldLabel("join.lbl_car", 14, 144));
            _cmbJoinCar = CreateComboBox(14, 166, 610);
            AttachOriginComboDraw(_cmbJoinCar);
            cardDirect.Controls.Add(_cmbJoinCar);

            _btnJoinServer = CreateStyledButton(I18n.T("join.btn_join"), AccentRed, 638, 162, 308, 44);
            _btnJoinServer.Click += new EventHandler(OnJoinServerClick);
            cardDirect.Controls.Add(_btnJoinServer);

            _lblJoinRoomDetail = new Label();
            _lblJoinRoomDetail.Location = new Point(14, 222);
            _lblJoinRoomDetail.Size = new Size(722, 62);
            _lblJoinRoomDetail.ForeColor = AccentGreen;
            _lblJoinRoomDetail.Text = I18n.T("join.detail_default");
            cardDirect.Controls.Add(_lblJoinRoomDetail);

            Button btnJoinAiGuide = CreateStyledButton(I18n.T("join.btn_ai_guide"), AccentPurple, 746, 226, 200, 40);
            btnJoinAiGuide.Click += new EventHandler(delegate(object s, EventArgs e) { ShowAiSetupGuideDialog(); });
            cardDirect.Controls.Add(btnJoinAiGuide);
            BindText(btnJoinAiGuide, "join.btn_ai_guide");

            page.Controls.Add(cardDirect);
        }

        private void BuildLanHostSubTab(TabPage page)
        {
            // Left column: Room + Track + Cars
            Panel cardRoom = CreateCard(14, 14, 480, 640, "host.card_room");

            cardRoom.Controls.Add(CreateBoundFieldLabel("host.lbl_room_name", 14, 44));
            _lastAutoRoomName = I18n.F("host.default_room_name", _config.PlayerName);
            _txtRoomName = CreateTextBox(14, 64, 360, _lastAutoRoomName);
            cardRoom.Controls.Add(_txtRoomName);

            cardRoom.Controls.Add(CreateBoundFieldLabel("host.lbl_max_clients", 384, 44));
            _numMaxClients = CreateNumeric(384, 64, 82, 2, 24, 8);
            cardRoom.Controls.Add(_numMaxClients);

            _chkHostUsePassword = new CheckBox();
            _chkHostUsePassword.Text = I18n.T("host.chk_use_pwd");
            _chkHostUsePassword.Checked = false;
            _chkHostUsePassword.Location = new Point(14, 98);
            _chkHostUsePassword.AutoSize = true;
            _chkHostUsePassword.CheckedChanged += new EventHandler(delegate(object s, EventArgs e) {
                _txtHostPassword.Enabled = _chkHostUsePassword.Checked;
                _chkShowHostPwd.Enabled = _chkHostUsePassword.Checked;
                if (!_chkHostUsePassword.Checked) _txtHostPassword.Text = "";
            });
            cardRoom.Controls.Add(_chkHostUsePassword);
            BindText(_chkHostUsePassword, "host.chk_use_pwd");

            _txtHostPassword = CreateTextBox(162, 96, 208, "");
            _txtHostPassword.UseSystemPasswordChar = true;
            _txtHostPassword.Enabled = false;
            cardRoom.Controls.Add(_txtHostPassword);

            _chkShowHostPwd = new CheckBox();
            _chkShowHostPwd.Text = I18n.T("host.chk_show_pwd");
            _chkShowHostPwd.Checked = false;
            _chkShowHostPwd.Enabled = false;
            _chkShowHostPwd.Location = new Point(378, 98);
            _chkShowHostPwd.AutoSize = true;
            _chkShowHostPwd.CheckedChanged += new EventHandler(delegate(object s, EventArgs e) {
                _txtHostPassword.UseSystemPasswordChar = !_chkShowHostPwd.Checked;
            });
            cardRoom.Controls.Add(_chkShowHostPwd);
            BindText(_chkShowHostPwd, "host.chk_show_pwd");

            cardRoom.Controls.Add(CreateBoundFieldLabel("host.lbl_track", 14, 130));
            _cmbHostTrackFilter = CreateOriginFilterCombo(340, 126, 126);
            _cmbHostTrackFilter.SelectedIndexChanged += new EventHandler(delegate(object s, EventArgs e) { if (!_isUpdatingI18n) RefreshHostTrackDropdown(); });
            cardRoom.Controls.Add(_cmbHostTrackFilter);

            _cmbHostTrack = CreateComboBox(14, 152, 452);
            AttachOriginComboDraw(_cmbHostTrack);
            _cmbHostTrack.SelectedIndexChanged += new EventHandler(delegate(object s, EventArgs e) {
                if (_isUpdatingI18n) return;
                UpdateHostModWarning();
                UpdateHostAiStatusUi();
            });
            cardRoom.Controls.Add(_cmbHostTrack);

            cardRoom.Controls.Add(CreateBoundFieldLabel("host.lbl_port", 14, 190));
            _numHostPort = CreateNumeric(14, 210, 102, 1024, 65535, _config.DefaultPort);
            cardRoom.Controls.Add(_numHostPort);

            cardRoom.Controls.Add(CreateBoundFieldLabel("host.lbl_http_port", 128, 190));
            _numHostHttpPort = CreateNumeric(128, 210, 102, 1024, 65535, _config.DefaultHttpPort);
            cardRoom.Controls.Add(_numHostHttpPort);

            cardRoom.Controls.Add(CreateBoundFieldLabel("host.lbl_weather", 242, 190));
            _cmbHostWeather = CreateComboBox(242, 210, 114);
            _cmbHostWeather.Items.AddRange(new object[] { "3_clear", "4_mid_clear", "5_light_clouds", "6_mid_clouds", "7_heavy_clouds" });
            _cmbHostWeather.SelectedIndex = 0;
            cardRoom.Controls.Add(_cmbHostWeather);

            cardRoom.Controls.Add(CreateBoundFieldLabel("host.lbl_time", 364, 190));
            _cmbHostTime = CreateComboBox(364, 210, 102);
            _cmbHostTime.Items.AddRange(new object[] { "09:30", "13:00", "16:30", "17:45" });
            _cmbHostTime.SelectedIndex = 1;
            cardRoom.Controls.Add(_cmbHostTime);

            cardRoom.Controls.Add(CreateBoundFieldLabel("host.lbl_cars", 14, 246));
            _txtCarSearch = CreateTextBox(14, 266, 316, "");
            _txtCarSearch.TextChanged += new EventHandler(delegate(object s, EventArgs e) { RefreshHostCarList(); });
            cardRoom.Controls.Add(_txtCarSearch);

            _cmbHostCarFilter = CreateOriginFilterCombo(340, 266, 126);
            _cmbHostCarFilter.SelectedIndexChanged += new EventHandler(delegate(object s, EventArgs e) { if (!_isUpdatingI18n) RefreshHostCarList(); });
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
            _lblHostModWarning.Font = new Font(I18n.GetUiFontName(), 8.2f, FontStyle.Regular);
            _lblHostModWarning.ForeColor = TextMuted;
            cardRoom.Controls.Add(_lblHostModWarning);

            page.Controls.Add(cardRoom);

            // Right top: Full Race Rules, Server Engine & AI Traffic
            Panel cardHostRules = CreateCard(506, 14, 470, 412, "host.card_rules");

            cardHostRules.Controls.Add(CreateBoundFieldLabel("host.lbl_mode", 14, 46));
            _cmbHostMode = CreateBoundCombo(14, 66, 216, new string[] {
                "host.mode.0", "host.mode.1", "host.mode.2", "host.mode.3"
            }, 3);
            cardHostRules.Controls.Add(_cmbHostMode);

            cardHostRules.Controls.Add(CreateBoundFieldLabel("host.lbl_practice", 242, 46));
            _numHostPracticeMin = CreateNumeric(242, 66, 68, 0, 180, 15);
            cardHostRules.Controls.Add(_numHostPracticeMin);

            cardHostRules.Controls.Add(CreateBoundFieldLabel("host.lbl_qualify", 318, 46));
            _numHostQualifyMin = CreateNumeric(318, 66, 68, 0, 90, 10);
            cardHostRules.Controls.Add(_numHostQualifyMin);

            cardHostRules.Controls.Add(CreateBoundFieldLabel("host.lbl_laps", 394, 46));
            _numHostRaceLaps = CreateNumeric(394, 66, 62, 1, 100, 5);
            cardHostRules.Controls.Add(_numHostRaceLaps);

            cardHostRules.Controls.Add(CreateBoundFieldLabel("host.lbl_abs", 14, 104));
            _cmbHostAbs = CreateBoundCombo(14, 124, 216, new string[] { "host.assist.0", "host.assist.1", "host.assist.2" }, 1);
            cardHostRules.Controls.Add(_cmbHostAbs);

            cardHostRules.Controls.Add(CreateBoundFieldLabel("host.lbl_tc", 242, 104));
            _cmbHostTc = CreateBoundCombo(242, 124, 214, new string[] { "host.assist.0", "host.assist.1", "host.assist.2" }, 1);
            cardHostRules.Controls.Add(_cmbHostTc);

            cardHostRules.Controls.Add(CreateBoundFieldLabel("host.lbl_tyre_wear", 14, 162));
            _numHostTyreWear = CreateNumeric(14, 182, 102, 0, 500, 100);
            cardHostRules.Controls.Add(_numHostTyreWear);

            cardHostRules.Controls.Add(CreateBoundFieldLabel("host.lbl_fuel_rate", 126, 162));
            _numHostFuelRate = CreateNumeric(126, 182, 102, 0, 500, 100);
            cardHostRules.Controls.Add(_numHostFuelRate);

            cardHostRules.Controls.Add(CreateBoundFieldLabel("host.lbl_damage", 238, 162));
            _numHostDamage = CreateNumeric(238, 182, 102, 0, 100, 50);
            cardHostRules.Controls.Add(_numHostDamage);

            cardHostRules.Controls.Add(CreateBoundFieldLabel("host.lbl_tyres_out", 350, 162));
            _numHostTyresOut = CreateNumeric(350, 182, 106, 2, 4, 2);
            cardHostRules.Controls.Add(_numHostTyresOut);

            _chkHostStability = new CheckBox();
            _chkHostStability.Text = I18n.T("host.chk_stability");
            _chkHostStability.Checked = false;
            _chkHostStability.Location = new Point(14, 224);
            _chkHostStability.AutoSize = true;
            cardHostRules.Controls.Add(_chkHostStability);
            BindText(_chkHostStability, "host.chk_stability");

            _chkHostAutoClutch = new CheckBox();
            _chkHostAutoClutch.Text = I18n.T("host.chk_autoclutch");
            _chkHostAutoClutch.Checked = true;
            _chkHostAutoClutch.Location = new Point(116, 224);
            _chkHostAutoClutch.AutoSize = true;
            cardHostRules.Controls.Add(_chkHostAutoClutch);
            BindText(_chkHostAutoClutch, "host.chk_autoclutch");

            _chkHostAutoShifter = new CheckBox();
            _chkHostAutoShifter.Text = I18n.T("host.chk_autoshifter");
            _chkHostAutoShifter.Checked = true;
            _chkHostAutoShifter.Location = new Point(226, 224);
            _chkHostAutoShifter.AutoSize = true;
            cardHostRules.Controls.Add(_chkHostAutoShifter);
            BindText(_chkHostAutoShifter, "host.chk_autoshifter");

            _chkHostBlankets = new CheckBox();
            _chkHostBlankets.Text = I18n.T("host.chk_blankets");
            _chkHostBlankets.Checked = true;
            _chkHostBlankets.Location = new Point(338, 224);
            _chkHostBlankets.AutoSize = true;
            cardHostRules.Controls.Add(_chkHostBlankets);
            BindText(_chkHostBlankets, "host.chk_blankets");

            // Server Engine & AI Traffic Difficulty (AssettoServer)
            cardHostRules.Controls.Add(CreateBoundFieldLabel("host.lbl_engine", 14, 254));
            _cmbServerEngine = CreateBoundCombo(14, 274, 202, new string[] { "host.engine.0", "host.engine.1" }, 0);
            _cmbServerEngine.SelectedIndexChanged += new EventHandler(OnServerEngineSelectionChanged);
            cardHostRules.Controls.Add(_cmbServerEngine);

            cardHostRules.Controls.Add(CreateBoundFieldLabel("host.lbl_ai_diff", 224, 254));
            _cmbHostAiDifficulty = CreateBoundCombo(224, 274, 158, new string[] {
                "host.ai_diff.0", "host.ai_diff.1", "host.ai_diff.2", "host.ai_diff.3"
            }, 1);
            _cmbHostAiDifficulty.Enabled = false;
            cardHostRules.Controls.Add(_cmbHostAiDifficulty);

            cardHostRules.Controls.Add(CreateBoundFieldLabel("host.lbl_ai_count", 390, 254));
            _numHostAiCount = CreateNumeric(390, 274, 66, 2, 60, 16);
            _numHostAiCount.Enabled = false;
            cardHostRules.Controls.Add(_numHostAiCount);

            _lblHostAiStatus = new Label();
            _lblHostAiStatus.Location = new Point(14, 310);
            _lblHostAiStatus.Size = new Size(274, 34);
            _lblHostAiStatus.Font = new Font(I18n.GetUiFontName(), 8.0f, FontStyle.Regular);
            _lblHostAiStatus.ForeColor = TextMuted;
            _lblHostAiStatus.Text = I18n.T("host.ai_status_off");
            cardHostRules.Controls.Add(_lblHostAiStatus);

            Button btnHostAiGuide = CreateStyledButton(I18n.T("host.btn_ai_guide"), AccentPurple, 294, 310, 162, 30);
            btnHostAiGuide.Font = new Font(I18n.GetUiFontName(), 8.4f, FontStyle.Bold);
            btnHostAiGuide.Click += new EventHandler(delegate(object s, EventArgs e) { ShowAiSetupGuideDialog(); });
            cardHostRules.Controls.Add(btnHostAiGuide);
            BindText(btnHostAiGuide, "host.btn_ai_guide");

            // Server Action Buttons
            _btnStartServer = CreateStyledButton(I18n.T("host.btn_start_srv"), AccentGreen, 14, 352, 152, 42);
            _btnStartServer.Click += new EventHandler(OnStartServerClick);
            cardHostRules.Controls.Add(_btnStartServer);
            BindText(_btnStartServer, "host.btn_start_srv");

            _btnStopServer = CreateStyledButton(I18n.T("host.btn_stop_srv"), AccentRed, 176, 352, 118, 42);
            _btnStopServer.Enabled = false;
            _btnStopServer.Click += new EventHandler(OnStopServerClick);
            cardHostRules.Controls.Add(_btnStopServer);
            BindText(_btnStopServer, "host.btn_stop_srv");

            _btnJoinOwnServer = CreateStyledButton(I18n.T("host.btn_join_own"), AccentBlue, 304, 352, 152, 42);
            _btnJoinOwnServer.Enabled = false;
            _btnJoinOwnServer.Click += new EventHandler(OnJoinOwnServerClick);
            cardHostRules.Controls.Add(_btnJoinOwnServer);

            page.Controls.Add(cardHostRules);

            // Right bottom: Host's own car selector + Server console
            Panel cardConsole = CreateCard(506, 436, 470, 218, "host.card_console");

            cardConsole.Controls.Add(CreateBoundFieldLabel("host.lbl_my_car", 14, 44));
            _cmbHostMyCar = CreateComboBox(166, 40, 290);
            AttachOriginComboDraw(_cmbHostMyCar);
            cardConsole.Controls.Add(_cmbHostMyCar);

            _btnCopyIp = CreateStyledButton(I18n.F("host.btn_copy_ip", GetPrimaryLocalIp()), Color.FromArgb(51, 58, 74), 14, 72, 442, 26);
            _btnCopyIp.Click += new EventHandler(delegate(object s, EventArgs e) {
                string ip = GetPrimaryLocalIp();
                Clipboard.SetText(ip);
                AppendServerLog(I18n.F("host.log_copied_ip", ip));
            });
            cardConsole.Controls.Add(_btnCopyIp);

            _rtbServerLog = new RichTextBox();
            _rtbServerLog.Location = new Point(14, 104);
            _rtbServerLog.Size = new Size(442, 102);
            _rtbServerLog.Tag = "bg_console";
            _rtbServerLog.BackColor = Color.FromArgb(12, 14, 18);
            _rtbServerLog.ForeColor = Color.FromArgb(203, 213, 225);
            _rtbServerLog.BorderStyle = BorderStyle.FixedSingle;
            _rtbServerLog.ReadOnly = true;
            _rtbServerLog.Font = new Font("Consolas", 8.8f, FontStyle.Regular);
            _rtbServerLog.Text = I18n.T("host.log_waiting");
            cardConsole.Controls.Add(_rtbServerLog);

            page.Controls.Add(cardConsole);
        }

        // ============================================================
        // PAGE 3: SETTINGS + RESTORE DEFAULTS + NETWORK DIAGNOSTICS
        // ============================================================
        private void BuildSettingsPage(Panel page)
        {
            Panel cardSet = CreateCard(16, 16, 560, 684, "set.card_main");

            cardSet.Controls.Add(CreateBoundFieldLabel("set.lbl_ac_path", 16, 54));
            _txtAcPath = CreateTextBox(16, 76, 428, _config.AcPath);
            cardSet.Controls.Add(_txtAcPath);

            Button btnBrowse = CreateStyledButton(I18n.T("set.btn_browse"), Color.FromArgb(55, 65, 81), 454, 74, 88, 28);
            btnBrowse.Click += new EventHandler(OnBrowseAcPathClick);
            cardSet.Controls.Add(btnBrowse);
            BindText(btnBrowse, "set.btn_browse");

            Button btnAutoDetect = CreateStyledButton(I18n.T("set.btn_autodetect"), AccentBlue, 16, 114, 240, 34);
            btnAutoDetect.Click += new EventHandler(OnAutoDetectClick);
            cardSet.Controls.Add(btnAutoDetect);
            BindText(btnAutoDetect, "set.btn_autodetect");

            cardSet.Controls.Add(CreateBoundFieldLabel("set.lbl_player_name", 16, 166));
            _txtPlayerName = CreateTextBox(16, 188, 316, _config.PlayerName);
            cardSet.Controls.Add(_txtPlayerName);

            cardSet.Controls.Add(CreateBoundFieldLabel("set.lbl_team_name", 16, 228));
            _txtTeamName = CreateTextBox(16, 250, 316, _config.TeamName);
            cardSet.Controls.Add(_txtTeamName);

            cardSet.Controls.Add(CreateBoundFieldLabel("set.lbl_steam_guid", 16, 290));
            _txtSteamGuid = CreateTextBox(16, 312, 316, _config.SteamGuid);
            cardSet.Controls.Add(_txtSteamGuid);

            cardSet.Controls.Add(CreateBoundFieldLabel("set.lbl_language", 348, 166));
            _cmbLanguage = CreateComboBox(348, 188, 194);
            foreach (LanguageOption langOpt in I18n.SupportedLanguages)
            {
                _cmbLanguage.Items.Add(langOpt);
            }
            _cmbLanguage.SelectedIndex = I18n.GetLanguageIndex(I18n.CurrentLanguage);
            _cmbLanguage.SelectedIndexChanged += new EventHandler(delegate(object s, EventArgs e) {
                if (_isUpdatingI18n) return;
                string newCode = I18n.GetCodeByIndex(_cmbLanguage.SelectedIndex);
                _config.Language = newCode;
                I18n.SetLanguage(newCode);
                SaveConfig();
                ApplyLanguageToUi();
            });
            cardSet.Controls.Add(_cmbLanguage);

            cardSet.Controls.Add(CreateBoundFieldLabel("set.lbl_theme", 348, 228));
            _cmbThemeMode = CreateBoundCombo(348, 250, 194, new string[] { "set.theme.0", "set.theme.1" }, _config.DarkTheme ? 0 : 1);
            _cmbThemeMode.SelectedIndexChanged += new EventHandler(delegate(object s, EventArgs e) {
                if (_isUpdatingI18n) return;
                _config.DarkTheme = (_cmbThemeMode.SelectedIndex == 0);
                ApplyThemePalette(_config.DarkTheme);
                ApplyThemeToAllControls();
                SaveConfig();
            });
            cardSet.Controls.Add(_cmbThemeMode);

            cardSet.Controls.Add(CreateBoundFieldLabel("set.lbl_port", 16, 356));
            _numSetDefaultPort = CreateNumeric(16, 378, 160, 1024, 65535, _config.DefaultPort);
            cardSet.Controls.Add(_numSetDefaultPort);

            cardSet.Controls.Add(CreateBoundFieldLabel("set.lbl_http_port", 192, 356));
            _numSetDefaultHttpPort = CreateNumeric(192, 378, 160, 1024, 65535, _config.DefaultHttpPort);
            cardSet.Controls.Add(_numSetDefaultHttpPort);

            cardSet.Controls.Add(CreateBoundFieldLabel("set.lbl_as_path", 16, 418));
            _txtAssettoServerPath = CreateTextBox(16, 438, 240, _config.AssettoServerPath ?? "");
            cardSet.Controls.Add(_txtAssettoServerPath);

            Button btnBrowseAs = CreateStyledButton(I18n.T("set.btn_browse_short"), Color.FromArgb(55, 65, 81), 262, 436, 68, 26);
            btnBrowseAs.Click += new EventHandler(delegate(object s, EventArgs e) {
                PromptSelectOrImportAssettoServer(false);
            });
            cardSet.Controls.Add(btnBrowseAs);
            BindText(btnBrowseAs, "set.btn_browse_short");

            Button btnImportAs = CreateStyledButton(I18n.T("set.btn_import_as"), AccentGreen, 336, 436, 94, 26);
            btnImportAs.Click += new EventHandler(delegate(object s, EventArgs e) {
                PromptSelectOrImportAssettoServer(true);
            });
            cardSet.Controls.Add(btnImportAs);
            BindText(btnImportAs, "set.btn_import_as");

            Button btnAiGuideSet = CreateStyledButton(I18n.T("set.btn_ai_guide"), AccentPurple, 436, 436, 106, 26);
            btnAiGuideSet.Click += new EventHandler(delegate(object s, EventArgs e) {
                ShowAiSetupGuideDialog();
            });
            cardSet.Controls.Add(btnAiGuideSet);
            BindText(btnAiGuideSet, "set.btn_ai_guide");

            _chkSetConfirmMod = new CheckBox();
            _chkSetConfirmMod.Text = I18n.T("set.chk_confirm_mod");
            _chkSetConfirmMod.Checked = _config.ConfirmBeforeInstallMod;
            _chkSetConfirmMod.Location = new Point(16, 476);
            _chkSetConfirmMod.AutoSize = true;
            cardSet.Controls.Add(_chkSetConfirmMod);
            BindText(_chkSetConfirmMod, "set.chk_confirm_mod");

            _chkSetConfirmHost = new CheckBox();
            _chkSetConfirmHost.Text = I18n.T("set.chk_confirm_host");
            _chkSetConfirmHost.Checked = _config.ConfirmBeforeHost;
            _chkSetConfirmHost.Location = new Point(16, 504);
            _chkSetConfirmHost.AutoSize = true;
            cardSet.Controls.Add(_chkSetConfirmHost);
            BindText(_chkSetConfirmHost, "set.chk_confirm_host");

            Button btnSave = CreateStyledButton(I18n.T("set.btn_save"), AccentGreen, 16, 542, 256, 42);
            btnSave.Click += new EventHandler(OnSaveSettingsClick);
            cardSet.Controls.Add(btnSave);
            BindText(btnSave, "set.btn_save");

            Button btnRestore = CreateStyledButton(I18n.T("set.btn_restore"), AccentRed, 286, 542, 256, 42);
            btnRestore.Click += new EventHandler(OnRestoreDefaultSettingsClick);
            cardSet.Controls.Add(btnRestore);
            BindText(btnRestore, "set.btn_restore");

            Button btnOpenCfgDir = CreateStyledButton(I18n.T("set.btn_open_cfg"), Color.FromArgb(51, 58, 74), 16, 598, 256, 36);
            btnOpenCfgDir.Click += new EventHandler(delegate(object s, EventArgs e) {
                OpenFolderSafe(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Assetto Corsa"));
            });
            cardSet.Controls.Add(btnOpenCfgDir);
            BindText(btnOpenCfgDir, "set.btn_open_cfg");

            Button btnOpenGameDir = CreateStyledButton(I18n.T("set.btn_open_game"), Color.FromArgb(51, 58, 74), 286, 598, 256, 36);
            btnOpenGameDir.Click += new EventHandler(delegate(object s, EventArgs e) {
                OpenFolderSafe(_config.AcPath);
            });
            cardSet.Controls.Add(btnOpenGameDir);
            BindText(btnOpenGameDir, "set.btn_open_game");

            page.Controls.Add(cardSet);

            // Right: Network & Firewall Diagnostics
            Panel cardDiag = CreateCard(592, 16, 394, 684, "set.card_diag");

            Button btnFirewall = CreateStyledButton(I18n.T("set.btn_firewall"), AccentRed, 16, 54, 362, 42);
            btnFirewall.Click += new EventHandler(OnAddFirewallRulesClick);
            cardDiag.Controls.Add(btnFirewall);
            BindText(btnFirewall, "set.btn_firewall");

            Button btnRunDiag = CreateStyledButton(I18n.T("set.btn_run_diag"), AccentBlue, 16, 108, 362, 36);
            btnRunDiag.Click += new EventHandler(delegate(object s, EventArgs e) { RefreshDiagnostics(); });
            cardDiag.Controls.Add(btnRunDiag);
            BindText(btnRunDiag, "set.btn_run_diag");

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
                I18n.T("set.restore_confirm_msg"),
                I18n.T("set.restore_confirm_title"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning);

            if (res != DialogResult.Yes) return;

            _config.ResetToDefaults();
            string detected = DetectAssettoCorsaPath();
            if (!string.IsNullOrEmpty(detected)) _config.AcPath = detected;
            string defaultAs = GetDefaultManagedAssettoServerExe();
            if (File.Exists(defaultAs)) _config.AssettoServerPath = defaultAs;
            I18n.SetLanguage(I18n.DetectSystemLanguage());
            SaveConfig();

            // Sync Settings page UI
            _isUpdatingI18n = true;
            try
            {
                _txtAcPath.Text = _config.AcPath;
                _txtPlayerName.Text = _config.PlayerName;
                _txtTeamName.Text = _config.TeamName;
                _txtSteamGuid.Text = _config.SteamGuid;
                _numSetDefaultPort.Value = _config.DefaultPort;
                _numSetDefaultHttpPort.Value = _config.DefaultHttpPort;
                _txtAssettoServerPath.Text = _config.AssettoServerPath;
                _cmbThemeMode.SelectedIndex = _config.DarkTheme ? 0 : 1;
                if (_cmbLanguage != null) _cmbLanguage.SelectedIndex = I18n.GetLanguageIndex(I18n.CurrentLanguage);
                _chkSetConfirmMod.Checked = _config.ConfirmBeforeInstallMod;
                _chkSetConfirmHost.Checked = _config.ConfirmBeforeHost;

                // Reset Single Player & Host UI controls to standard defaults
                _cmbSpMode.SelectedIndex = 1;
                _numSpPracticeMin.Value = 15; _numSpQualifyMin.Value = 10; _numSpRaceLaps.Value = 5;
                _numSpAiCount.Value = 7; _numSpAiLevel.Value = 92;
                _cmbSpAbs.SelectedIndex = 1; _cmbSpTc.SelectedIndex = 1;
                _numSpTyreWear.Value = 100; _numSpFuelRate.Value = 100; _numSpDamage.Value = 50;
                _chkSpPenalties.Checked = true; _numSpTyresOut.Value = 2;
                _chkSpStability.Checked = false; _chkSpAutoClutch.Checked = true; _chkSpAutoShifter.Checked = false; _chkSpBlankets.Checked = true;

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
            }
            finally
            {
                _isUpdatingI18n = false;
            }

            ApplyThemePalette(_config.DarkTheme);
            ApplyThemeToAllControls();
            ScanContentAndRefreshUi();
            ApplyLanguageToUi();
            MessageBox.Show(I18n.T("set.restore_done_msg"), I18n.T("set.restore_done_title"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void ApplyLanguageToUi()
        {
            _isUpdatingI18n = true;
            try
            {
                Text = I18n.F("app.title", AppVersion);

                for (int i = 0; i < _i18nControls.Count; i++)
                {
                    Control ctrl = _i18nControls[i].Key;
                    string key = _i18nControls[i].Value;
                    if (ctrl == null || ctrl.IsDisposed) continue;
                    ctrl.Text = (key == "app.sidebar_sub") ? I18n.F(key, AppVersion) : I18n.T(key);
                }

                for (int i = 0; i < _i18nArrowControls.Count; i++)
                {
                    Control ctrl = _i18nArrowControls[i].Key;
                    string key = _i18nArrowControls[i].Value;
                    if (ctrl == null || ctrl.IsDisposed) continue;
                    ctrl.Text = I18n.T(key) + "  ↗";
                }

                for (int i = 0; i < _i18nColumns.Count; i++)
                {
                    ColumnHeader col = _i18nColumns[i].Key;
                    string key = _i18nColumns[i].Value;
                    if (col != null) col.Text = I18n.T(key);
                }

                for (int i = 0; i < _i18nCombos.Count; i++)
                {
                    ComboBox cb = _i18nCombos[i].Key;
                    string[] keys = _i18nCombos[i].Value;
                    if (cb == null || cb.IsDisposed || keys == null) continue;
                    int savedIdx = cb.SelectedIndex;
                    cb.BeginUpdate();
                    cb.Items.Clear();
                    for (int k = 0; k < keys.Length; k++) cb.Items.Add(I18n.T(keys[k]));
                    if (savedIdx >= 0 && savedIdx < cb.Items.Count) cb.SelectedIndex = savedIdx;
                    else if (cb.Items.Count > 0) cb.SelectedIndex = 0;
                    cb.EndUpdate();
                }

                if (_cmbLanguage != null && !_cmbLanguage.IsDisposed)
                {
                    int targetLangIdx = I18n.GetLanguageIndex(I18n.CurrentLanguage);
                    if (_cmbLanguage.SelectedIndex != targetLangIdx) _cmbLanguage.SelectedIndex = targetLangIdx;
                }

                if (_lblIpBanner != null) _lblIpBanner.Text = I18n.F("top.ip_banner", GetPrimaryLocalIp());
                if (_btnCopyIp != null) _btnCopyIp.Text = I18n.F("host.btn_copy_ip", GetPrimaryLocalIp());

                if (_txtRoomName != null && string.Equals(_txtRoomName.Text, _lastAutoRoomName, StringComparison.Ordinal))
                {
                    _lastAutoRoomName = I18n.F("host.default_room_name", _config.PlayerName);
                    _txtRoomName.Text = _lastAutoRoomName;
                }

                if (_lblJoinRoomDetail != null && (_lvRooms == null || _lvRooms.SelectedItems.Count == 0))
                {
                    _lblJoinRoomDetail.Text = I18n.T("join.detail_default");
                }

                if (_rtbServerLog != null && _serverProcess == null)
                {
                    _rtbServerLog.Text = I18n.T("host.log_waiting");
                }

                bool validAc = !string.IsNullOrEmpty(_config.AcPath) && File.Exists(Path.Combine(_config.AcPath, "acs.exe"));
                if (_lblStatusBadge != null)
                {
                    _lblStatusBadge.Text = validAc ? I18n.T("status.detected") : I18n.T("status.not_found");
                    _lblStatusBadge.ForeColor = validAc ? AccentGreen : AccentRed;
                }

                RefreshHomeStatsLabel();
                UpdateGameRunningUi(true);
                RefreshModsListView();
                RefreshRoomListView();
                UpdateHostModWarning();
                UpdateHostAiStatusUi();
                RefreshDiagnostics();

                if (_cmbSpCar != null) _cmbSpCar.Invalidate();
                if (_cmbSpTrack != null) _cmbSpTrack.Invalidate();
                if (_cmbHostTrack != null) _cmbHostTrack.Invalidate();
                if (_cmbJoinCar != null) _cmbJoinCar.Invalidate();
                if (_cmbHostMyCar != null) _cmbHostMyCar.Invalidate();
                if (_lstHostCars != null) _lstHostCars.Invalidate();
            }
            finally
            {
                _isUpdatingI18n = false;
            }

            if (_dpiScaler != null)
            {
                _dpiScaler.UpdateFontFamily(I18n.GetUiFontName());
            }
            Invalidate(true);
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

            int textX = e.Bounds.X + ScalePx(98);
            string uiFont = I18n.GetUiFontName();
            using (SolidBrush brMain = new SolidBrush(TextPrimary))
            using (SolidBrush brSub = new SolidBrush(TextMuted))
            using (Font fMain = new Font(uiFont, 8.8f * fontScale, isChecked ? FontStyle.Bold : FontStyle.Regular))
            using (Font fSub = new Font(uiFont, 7.8f * fontScale, FontStyle.Regular))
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
                _lblHostModWarning.Text = I18n.F("host.mod_warn_has", _selectedHostCarIds.Count);
            }
            else
            {
                _lblHostModWarning.ForeColor = TextMuted;
                _lblHostModWarning.Text = I18n.F("host.mod_warn_clean", _selectedHostCarIds.Count);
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
                    if (p.ExitCode != 0) throw new Exception("7-Zip exit code: " + p.ExitCode);
                }
                else
                {
                    throw new InvalidOperationException(I18n.T("msg.7z_missing"));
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
                        I18n.T("msg.archive_unrecognized_msg"),
                        I18n.T("msg.archive_unrecognized_title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
                    MessageBox.Show(I18n.F("msg.mod_install_ok_msg", installedCount),
                        I18n.T("msg.mod_install_ok_title"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (InvalidOperationException ioe)
            {
                Cursor = Cursors.Default;
                MessageBox.Show(ioe.Message, I18n.T("msg.unsupported_archive_title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (Exception ex)
            {
                Cursor = Cursors.Default;
                MessageBox.Show(I18n.F("msg.archive_err_msg", ex.Message), I18n.T("msg.archive_err_title"), MessageBoxButtons.OK, MessageBoxIcon.Error);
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
                        return I18n.T("ai.net_embedded");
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
                    return I18n.F("ai.net_old", versions[versions.Count - 1]);
                }
            }
            catch { }
            return I18n.T("ai.net_none");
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
            if (_isUpdatingI18n) return;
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
                _lblHostAiStatus.Text = I18n.T("host.ai_status_off");
                return;
            }

            bool srvOk = IsAssettoServerConfigured();
            bool cspOk = IsCspInstalled();
            TrackInfo trk = _cmbHostTrack != null ? (_cmbHostTrack.SelectedItem as TrackInfo) : null;
            bool trkOk = (trk == null) || HasTrackAiSpline(trk);

            if (!srvOk)
            {
                _lblHostAiStatus.ForeColor = Color.FromArgb(245, 158, 11);
                _lblHostAiStatus.Text = I18n.T("host.ai_status_no_srv");
            }
            else if (!cspOk)
            {
                _lblHostAiStatus.ForeColor = Color.FromArgb(245, 158, 11);
                _lblHostAiStatus.Text = I18n.T("host.ai_status_no_csp");
            }
            else if (!trkOk)
            {
                _lblHostAiStatus.ForeColor = Color.FromArgb(245, 158, 11);
                _lblHostAiStatus.Text = I18n.T("host.ai_status_no_trk");
            }
            else
            {
                _lblHostAiStatus.ForeColor = AccentGreen;
                _lblHostAiStatus.Text = I18n.T("host.ai_status_ready");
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
                    I18n.F("ai.as_confirm_msg", sourceLabel, destDir),
                    I18n.T("ai.as_confirm_title"), MessageBoxButtons.YesNo, MessageBoxIcon.Question);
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
                I18n.F("ai.as_done_msg", destExe),
                I18n.T("ai.as_done_title"), MessageBoxButtons.OK, MessageBoxIcon.Information);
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
                MessageBox.Show(I18n.T("ai.csp_game_running"),
                    I18n.T("ai.csp_game_running_title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return true;
            }

            if (confirmFirst)
            {
                DialogResult dr = MessageBox.Show(
                    I18n.F("ai.csp_confirm_msg", sourceLabel, _config.AcPath),
                    I18n.T("ai.csp_confirm_title"), MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (dr != DialogResult.Yes) return true;
            }

            File.Copy(Path.Combine(cspRoot, "dwrite.dll"), Path.Combine(_config.AcPath, "dwrite.dll"), true);
            CopyDirectoryRecursive(Path.Combine(cspRoot, "extension"), Path.Combine(_config.AcPath, "extension"));

            UpdateHostAiStatusUi();
            RefreshDiagnostics();

            MessageBox.Show(
                I18n.T("ai.csp_done_msg"),
                I18n.T("ai.csp_done_title"), MessageBoxButtons.OK, MessageBoxIcon.Information);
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
                            I18n.F("ai.as_wrong_os_msg", Path.GetFileName(autoFound)),
                            I18n.T("ai.as_wrong_os_title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                    else
                    {
                        DialogResult ask = MessageBox.Show(
                            I18n.F("ai.as_found_msg", autoFound),
                            I18n.T("ai.as_found_title"), MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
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
                    ? I18n.T("ai.as_ofd_auto")
                    : I18n.T("ai.as_ofd_manual");
                ofd.Filter = I18n.T("ai.as_ofd_filter");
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
                        I18n.T("ai.as_conflict_msg"),
                        I18n.T("ai.as_conflict_title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                _config.AssettoServerPath = picked;
                if (_txtAssettoServerPath != null) _txtAssettoServerPath.Text = picked;
                SaveConfig();
                UpdateHostAiStatusUi();
                RefreshDiagnostics();
                MessageBox.Show(I18n.F("ai.as_bind_ok_msg", picked), I18n.T("ai.as_bind_ok_title"), MessageBoxButtons.OK, MessageBoxIcon.Information);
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
                        I18n.F("ai.csp_found_msg", autoFound),
                        I18n.T("ai.csp_found_title"), MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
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
                ofd.Title = I18n.T("ai.csp_ofd_title");
                ofd.Filter = I18n.T("ai.csp_ofd_filter");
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
                    MessageBox.Show(I18n.T("ai.csp_incomplete_msg"),
                        I18n.T("ai.csp_incomplete_title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                ProcessModArchiveInstall(picked);
            }
        }

        private void ShowAiSetupGuideDialog()
        {
            string uiFont = I18n.GetUiFontName();
            Form dlg = new Form();
            dlg.AutoScaleMode = AutoScaleMode.None;
            dlg.AutoScroll = true;
            dlg.Text = I18n.T("aiguide.title");
            dlg.ClientSize = new Size(780, 650);
            dlg.StartPosition = FormStartPosition.CenterParent;
            dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
            dlg.MaximizeBox = false;
            dlg.MinimizeBox = false;
            dlg.BackColor = BgDark;
            dlg.ForeColor = TextPrimary;
            dlg.Font = new Font(uiFont, 9f, FontStyle.Regular);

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
            lblTitle.Text = I18n.T("aiguide.banner_title");
            lblTitle.Font = new Font(uiFont, 12f, FontStyle.Bold);
            lblTitle.ForeColor = TextPrimary;
            lblTitle.Location = new Point(18, 10);
            lblTitle.AutoSize = true;
            header.Controls.Add(lblTitle);

            Label lblSub = new Label();
            lblSub.Text = I18n.T("aiguide.banner_sub");
            lblSub.Font = new Font(uiFont, 8.5f, FontStyle.Regular);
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
            lblStatHead.Text = I18n.T("aiguide.status_head");
            lblStatHead.Font = new Font(uiFont, 9.2f, FontStyle.Bold);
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
                    ? I18n.F("aiguide.chk1_ok", _config.AssettoServerPath)
                    : I18n.T("aiguide.chk1_no");

                bool netOk;
                string netMsg = DetectAspNetCoreRuntimeStatus(out netOk);
                lblChk2.ForeColor = netOk ? AccentGreen : warnColor;
                lblChk2.Text = netOk
                    ? I18n.F("aiguide.chk2_ok", netMsg)
                    : I18n.F("aiguide.chk2_no", netMsg);

                bool cspOk = IsCspInstalled();
                lblChk3.ForeColor = cspOk ? AccentGreen : warnColor;
                lblChk3.Text = cspOk
                    ? I18n.T("aiguide.chk3_ok")
                    : I18n.T("aiguide.chk3_no");

                TrackInfo trk = _cmbHostTrack != null ? (_cmbHostTrack.SelectedItem as TrackInfo) : null;
                if (trk == null)
                {
                    lblChk4.ForeColor = TextMuted;
                    lblChk4.Text = I18n.T("aiguide.chk4_none");
                }
                else
                {
                    bool trkAi = HasTrackAiSpline(trk);
                    lblChk4.ForeColor = trkAi ? AccentGreen : warnColor;
                    lblChk4.Text = trkAi
                        ? I18n.F("aiguide.chk4_ok", trk.DisplayName)
                        : I18n.F("aiguide.chk4_no", trk.DisplayName);
                }
                UpdateHostAiStatusUi();
            };

            Button btnRefreshStat = CreateStyledButton(I18n.T("aiguide.btn_refresh"), BtnNeutral, 634, 5, 104, 24);
            btnRefreshStat.Font = new Font(uiFont, 8.2f, FontStyle.Bold);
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
            s1Title.Text = I18n.T("aiguide.s1_title");
            s1Title.Font = new Font(uiFont, 9.3f, FontStyle.Bold);
            s1Title.ForeColor = AccentBlue;
            s1Title.Location = new Point(12, 7);
            s1Title.AutoSize = true;
            step1.Controls.Add(s1Title);

            Label s1Desc = new Label();
            s1Desc.Text = I18n.T("aiguide.s1_desc");
            s1Desc.Font = new Font(uiFont, 8.2f, FontStyle.Regular);
            s1Desc.ForeColor = TextPrimary;
            s1Desc.Location = new Point(12, 30);
            s1Desc.Size = new Size(728, 38);
            step1.Controls.Add(s1Desc);

            Button btnS1Dl = CreateStyledButton(I18n.T("aiguide.s1_btn_dl"), AccentBlue, 12, 72, 214, 28);
            btnS1Dl.Font = new Font(uiFont, 8.4f, FontStyle.Bold);
            btnS1Dl.Click += new EventHandler(delegate(object s, EventArgs e) {
                try { Process.Start(new ProcessStartInfo("https://github.com/compujuckel/AssettoServer/releases/latest") { UseShellExecute = true }); }
                catch { }
            });
            step1.Controls.Add(btnS1Dl);

            Button btnS1Auto = CreateStyledButton(I18n.T("aiguide.s1_btn_auto"), AccentGreen, 234, 72, 272, 28);
            btnS1Auto.Font = new Font(uiFont, 8.4f, FontStyle.Bold);
            btnS1Auto.Click += new EventHandler(delegate(object s, EventArgs e) {
                PromptSelectOrImportAssettoServer(true);
                refreshWizardChecks();
            });
            step1.Controls.Add(btnS1Auto);

            Button btnS1Pick = CreateStyledButton(I18n.T("aiguide.s1_btn_pick"), BtnNeutral, 514, 72, 110, 28);
            btnS1Pick.Font = new Font(uiFont, 8.2f, FontStyle.Bold);
            btnS1Pick.Click += new EventHandler(delegate(object s, EventArgs e) {
                PromptSelectOrImportAssettoServer(false);
                refreshWizardChecks();
            });
            step1.Controls.Add(btnS1Pick);

            Button btnS1Open = CreateStyledButton(I18n.T("aiguide.s1_btn_open"), BtnNeutral, 630, 72, 110, 28);
            btnS1Open.Font = new Font(uiFont, 8.2f, FontStyle.Bold);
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
            s2Title.Text = I18n.T("aiguide.s2_title");
            s2Title.Font = new Font(uiFont, 9.3f, FontStyle.Bold);
            s2Title.ForeColor = AccentBlue;
            s2Title.Location = new Point(12, 7);
            s2Title.AutoSize = true;
            step2.Controls.Add(s2Title);

            Label s2Desc = new Label();
            s2Desc.Text = I18n.T("aiguide.s2_desc");
            s2Desc.Font = new Font(uiFont, 8.2f, FontStyle.Regular);
            s2Desc.ForeColor = TextPrimary;
            s2Desc.Location = new Point(12, 30);
            s2Desc.Size = new Size(532, 44);
            step2.Controls.Add(s2Desc);

            Button btnS2Dl = CreateStyledButton(I18n.T("aiguide.s2_btn_dl"), AccentBlue, 552, 34, 188, 34);
            btnS2Dl.Font = new Font(uiFont, 8.6f, FontStyle.Bold);
            btnS2Dl.Click += new EventHandler(delegate(object s, EventArgs e) {
                string dotnetUrl = (I18n.CurrentLanguage == "zh-CN")
                    ? "https://dotnet.microsoft.com/zh-cn/download/dotnet/8.0"
                    : "https://dotnet.microsoft.com/download/dotnet/8.0";
                try { Process.Start(new ProcessStartInfo(dotnetUrl) { UseShellExecute = true }); }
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
            s3Title.Text = I18n.T("aiguide.s3_title");
            s3Title.Font = new Font(uiFont, 9.3f, FontStyle.Bold);
            s3Title.ForeColor = AccentPurple;
            s3Title.Location = new Point(12, 7);
            s3Title.AutoSize = true;
            step3.Controls.Add(s3Title);

            Label s3Desc = new Label();
            s3Desc.Text = I18n.T("aiguide.s3_desc");
            s3Desc.Font = new Font(uiFont, 8.2f, FontStyle.Regular);
            s3Desc.ForeColor = TextPrimary;
            s3Desc.Location = new Point(12, 30);
            s3Desc.Size = new Size(728, 38);
            step3.Controls.Add(s3Desc);

            Button btnS3Dl = CreateStyledButton(I18n.T("aiguide.s3_btn_dl"), AccentBlue, 12, 72, 214, 28);
            btnS3Dl.Font = new Font(uiFont, 8.4f, FontStyle.Bold);
            btnS3Dl.Click += new EventHandler(delegate(object s, EventArgs e) {
                try { Process.Start(new ProcessStartInfo("https://acstuff.club/patch/") { UseShellExecute = true }); }
                catch { }
            });
            step3.Controls.Add(btnS3Dl);

            Button btnS3Auto = CreateStyledButton(I18n.T("aiguide.s3_btn_auto"), AccentGreen, 234, 72, 296, 28);
            btnS3Auto.Font = new Font(uiFont, 8.4f, FontStyle.Bold);
            btnS3Auto.Click += new EventHandler(delegate(object s, EventArgs e) {
                PromptSelectOrImportCsp(true);
                refreshWizardChecks();
            });
            step3.Controls.Add(btnS3Auto);

            Button btnS3OpenAc = CreateStyledButton(I18n.T("aiguide.s3_btn_open"), BtnNeutral, 538, 72, 120, 28);
            btnS3OpenAc.Font = new Font(uiFont, 8.2f, FontStyle.Bold);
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
            s4Title.Text = I18n.T("aiguide.s4_title");
            s4Title.Font = new Font(uiFont, 9.2f, FontStyle.Bold);
            s4Title.ForeColor = AccentGreen;
            s4Title.Location = new Point(12, 6);
            s4Title.AutoSize = true;
            step4.Controls.Add(s4Title);

            Label s4Desc = new Label();
            s4Desc.Text = I18n.T("aiguide.s4_desc");
            s4Desc.Font = new Font(uiFont, 8.1f, FontStyle.Regular);
            s4Desc.ForeColor = TextPrimary;
            s4Desc.Location = new Point(12, 28);
            s4Desc.Size = new Size(728, 40);
            step4.Controls.Add(s4Desc);
            dlg.Controls.Add(step4);

            // Footer
            Label lblFootTip = new Label();
            lblFootTip.Text = I18n.T("aiguide.foot_tip");
            lblFootTip.Font = new Font(uiFont, 8.1f, FontStyle.Regular);
            lblFootTip.ForeColor = TextMuted;
            lblFootTip.Location = new Point(14, 610);
            lblFootTip.Size = new Size(462, 30);
            dlg.Controls.Add(lblFootTip);

            Button btnUseAiNow = CreateStyledButton(I18n.T("aiguide.btn_switch_ai"), AccentGreen, 486, 608, 168, 32);
            btnUseAiNow.Click += new EventHandler(delegate(object s, EventArgs e) {
                if (_cmbServerEngine != null) _cmbServerEngine.SelectedIndex = 1;
                SwitchPage(2);
                dlg.DialogResult = DialogResult.OK;
                dlg.Close();
            });
            dlg.Controls.Add(btnUseAiNow);

            Button btnClose = CreateStyledButton(I18n.T("common.close"), BtnNeutral, 662, 608, 104, 32);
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
                item.Kind = I18n.T("mods.type_car");
                item.Id = carId;
                item.Name = string.IsNullOrEmpty(brand) ? carName : (brand + " - " + carName);
                item.Author = string.IsNullOrEmpty(author) ? I18n.T("mods.author_unknown") : author;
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
                item.Kind = I18n.T("mods.type_track");
                item.Id = trackId;
                item.Name = trackName;
                item.Author = string.IsNullOrEmpty(author) ? I18n.T("mods.author_unknown") : author;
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
                    item.Kind = I18n.T("mods.type_car_patch");
                    item.Id = carId;
                    item.Name = carId;
                    item.Author = I18n.T("mods.author_patch");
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
                    item.Kind = I18n.T("mods.type_track_patch");
                    item.Id = trackId;
                    item.Name = trackId;
                    item.Author = I18n.T("mods.author_patch");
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
            string uiFont = I18n.GetUiFontName();
            Form dlg = new Form();
            dlg.AutoScaleMode = AutoScaleMode.None;
            dlg.AutoScroll = true;
            dlg.Text = I18n.T("moddlg.title");
            dlg.ClientSize = new Size(624, 405);
            dlg.StartPosition = FormStartPosition.CenterParent;
            dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
            dlg.MaximizeBox = false;
            dlg.MinimizeBox = false;
            dlg.BackColor = BgDark;
            dlg.ForeColor = TextPrimary;
            dlg.Font = new Font(uiFont, 9.5f, FontStyle.Regular);

            Label lblHead = new Label();
            lblHead.Text = I18n.F("moddlg.head", archiveName);
            lblHead.Font = new Font(uiFont, 11.5f, FontStyle.Bold);
            lblHead.ForeColor = TextPrimary;
            lblHead.Location = new Point(20, 18);
            lblHead.AutoSize = true;
            dlg.Controls.Add(lblHead);

            Label lblTarget = new Label();
            lblTarget.Text = I18n.F("moddlg.target", _config.AcPath);
            lblTarget.Font = new Font(uiFont, 8.8f, FontStyle.Regular);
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
            lv.Columns.Add(I18n.T("moddlg.col_type"), 90);
            lv.Columns.Add(I18n.T("moddlg.col_name"), 190);
            lv.Columns.Add(I18n.T("moddlg.col_id"), 120);
            lv.Columns.Add(I18n.T("moddlg.col_author"), 90);
            lv.Columns.Add(I18n.T("moddlg.col_status"), 80);

            foreach (ModInstallItem it in items)
            {
                ListViewItem lvi = new ListViewItem(it.Kind);
                lvi.SubItems.Add(it.Name);
                lvi.SubItems.Add(it.Id);
                lvi.SubItems.Add(it.Author);
                lvi.SubItems.Add(it.AlreadyExists ? I18n.T("moddlg.status_overwrite") : I18n.T("moddlg.status_new"));
                lv.Items.Add(lvi);
            }
            dlg.Controls.Add(lv);

            Button btnOk = CreateStyledButton(I18n.T("moddlg.btn_ok"), AccentGreen, 344, 348, 136, 40);
            btnOk.DialogResult = DialogResult.OK;
            dlg.Controls.Add(btnOk);

            Button btnCancel = CreateStyledButton(I18n.T("common.cancel"), Color.FromArgb(55, 65, 81), 492, 348, 112, 40);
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
        private void RefreshHomeStatsLabel()
        {
            if (_lblHomeStats == null) return;
            int baseCars = _cars.Count(delegate(CarInfo c) { return c.Origin == ContentOrigin.BaseGame; });
            int dlcCars = _cars.Count(delegate(CarInfo c) { return c.Origin == ContentOrigin.OfficialDlc; });
            int modCars = _cars.Count(delegate(CarInfo c) { return c.Origin == ContentOrigin.UserMod; });
            int baseTracks = _tracks.Count(delegate(TrackInfo t) { return t.Origin == ContentOrigin.BaseGame; });
            int dlcTracks = _tracks.Count(delegate(TrackInfo t) { return t.Origin == ContentOrigin.OfficialDlc; });
            int modTracks = _tracks.Count(delegate(TrackInfo t) { return t.Origin == ContentOrigin.UserMod; });

            string serverExe = string.IsNullOrEmpty(_config.AcPath) ? "" : Path.Combine(_config.AcPath, @"server\acServer.exe");
            bool hasServer = !string.IsNullOrEmpty(serverExe) && File.Exists(serverExe);

            _lblHomeStats.Text = I18n.F(
                "home.stats_text",
                string.IsNullOrEmpty(_config.AcPath) ? I18n.T("common.not_configured") : _config.AcPath,
                hasServer ? I18n.T("common.available") : I18n.T("common.not_found"),
                _cars.Count, baseCars, dlcCars, modCars,
                _tracks.Count, baseTracks, dlcTracks, modTracks
            );
        }

        private void ScanContentAndRefreshUi()
        {
            _cars.Clear();
            _tracks.Clear();

            bool valid = !string.IsNullOrEmpty(_config.AcPath) && File.Exists(Path.Combine(_config.AcPath, "acs.exe"));
            if (valid)
            {
                _lblStatusBadge.Text = I18n.T("status.detected");
                _lblStatusBadge.ForeColor = AccentGreen;
                ScanCars();
                ScanTracks();
            }
            else
            {
                _lblStatusBadge.Text = I18n.T("status.not_found");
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

            RefreshHomeStatsLabel();
            UpdateHostModWarning();
            RefreshDiagnostics();
        }

        private string BuildRoomContentTags(string trackId, string[] carIds)
        {
            List<string> mods = new List<string>();
            List<string> dlcs = new List<string>();
            string trackPref = I18n.T("room.tag_track_prefix");

            if (!string.IsNullOrEmpty(trackId))
            {
                TrackInfo localTrack = _tracks.FirstOrDefault(delegate(TrackInfo t) {
                    return string.Equals(t.Id, trackId, StringComparison.OrdinalIgnoreCase);
                });
                ContentOrigin tOrigin = localTrack != null ? localTrack.Origin : ContentClassifier.ClassifyTrack(trackId, "");
                string tName = localTrack != null ? localTrack.DisplayName : trackId;
                if (tOrigin == ContentOrigin.UserMod) mods.Add(trackPref + tName);
                else if (tOrigin == ContentOrigin.OfficialDlc) dlcs.Add(trackPref + tName);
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
            if (parts.Count == 0) return I18n.T("room.base_only");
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
            catch (Exception ex) { MessageBox.Show(I18n.F("msg.steam_call_err", ex.Message), I18n.T("msg.launch_fail_title"), MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private void OnLaunchOriginalClick(object sender, EventArgs e)
        {
            string exe = Path.Combine(_config.AcPath, "AssettoCorsa.exe");
            if (!File.Exists(exe))
            {
                MessageBox.Show(I18n.T("msg.no_orig_exe"), I18n.T("common.tip"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
                MessageBox.Show(I18n.T("msg.need_acs_msg"), I18n.T("msg.need_acs_title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
                        I18n.T("msg.steam_not_running_msg"),
                        I18n.T("msg.steam_not_running_title"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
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
                MessageBox.Show(I18n.F("msg.acs_launch_err", ex.Message), I18n.T("msg.launch_fail_title"), MessageBoxButtons.OK, MessageBoxIcon.Error);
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
                MessageBox.Show(I18n.F("msg.close_game_err", ex.Message), I18n.T("common.tip"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            UpdateGameRunningUi();
        }

        private void OnGameWatchTimerTick(object sender, EventArgs e)
        {
            UpdateGameRunningUi(false);
        }

        private void UpdateGameRunningUi()
        {
            UpdateGameRunningUi(false);
        }

        private void UpdateGameRunningUi(bool force)
        {
            bool running = IsGameProcessRunning();
            if (!force && running == _isGameRunning && _btnStartSp != null && _btnStartSp.Tag != null) return;
            _isGameRunning = running;

            Color activeColor = Color.FromArgb(217, 119, 6);
            if (_btnStartSp != null)
            {
                _btnStartSp.Tag = "init";
                _btnStartSp.Text = running ? I18n.T("btn.game_running_close") : I18n.T("home.btn_start");
                _btnStartSp.BackColor = running ? activeColor : AccentRed;
            }
            if (_btnJoinServer != null)
            {
                _btnJoinServer.Text = running ? I18n.T("btn.game_running_close") : I18n.T("join.btn_join");
                _btnJoinServer.BackColor = running ? activeColor : AccentRed;
            }
            if (_btnJoinOwnServer != null)
            {
                _btnJoinOwnServer.Text = running ? I18n.T("btn.game_running_short") : I18n.T("host.btn_join_own");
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
                        I18n.T("host.need_as_msg"),
                        I18n.T("host.need_as_title"), MessageBoxButtons.YesNoCancel, MessageBoxIcon.Information);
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
                    MessageBox.Show(I18n.T("host.no_acserver_msg"), I18n.T("host.no_acserver_title"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
            }

            TrackInfo track = _cmbHostTrack.SelectedItem as TrackInfo;
            if (track == null)
            {
                MessageBox.Show(I18n.T("host.select_track"), I18n.T("common.tip"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (useAssettoServer && !HasTrackAiSpline(track))
            {
                DialogResult noAiRes = MessageBox.Show(
                    I18n.F("host.no_spline_msg", track.DisplayName),
                    I18n.T("host.no_spline_title"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (noAiRes != DialogResult.Yes) return;
            }

            List<CarInfo> selectedCars = _cars.Where(delegate(CarInfo c) { return _selectedHostCarIds.Contains(c.Id); }).ToList();
            if (selectedCars.Count == 0)
            {
                MessageBox.Show(I18n.T("host.select_car"), I18n.T("common.tip"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string roomName = string.IsNullOrWhiteSpace(_txtRoomName.Text) ? "AC LAN Room" : _txtRoomName.Text.Trim();
            int maxClients = (int)_numMaxClients.Value;
            int port = (int)_numHostPort.Value;
            int httpPort = (int)_numHostHttpPort.Value;
            string pwd = _chkHostUsePassword.Checked ? _txtHostPassword.Text.Trim() : "";
            if (_chkHostUsePassword.Checked && string.IsNullOrEmpty(pwd))
            {
                MessageBox.Show(I18n.T("host.enter_pwd"), I18n.T("common.tip"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            string weather = _cmbHostWeather.SelectedItem != null ? _cmbHostWeather.SelectedItem.ToString() : "3_clear";
            int sunAngle = GetSunAngleFromIndex(_cmbHostTime.SelectedIndex);
            string baseTags = BuildRoomContentTags(track.Id, selectedCars.Select(delegate(CarInfo c) { return c.Id; }).ToArray());
            string contentTags = useAssettoServer ? (I18n.T("room.tag_ai_prefix") + baseTags) : baseTags;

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
                    AppendServerLog(I18n.F("host.log_cleaned_procs", cleaned));
                }
                AppendServerLog(I18n.F("host.log_starting", roomName, port, httpPort));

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
                            AppendServerLog(I18n.T("host.log_stopped"));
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
                AppendServerLog(I18n.F("host.log_beacon_on", _currentHostRoom.HostIp));
                AppendServerLog(I18n.F("host.log_tags", contentTags));
            }
            catch (Exception ex)
            {
                MessageBox.Show(I18n.F("host.start_err_msg", ex.Message), I18n.T("common.error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private bool ShowStartServerConfirmDialog(
            string roomName, TrackInfo track, List<CarInfo> selectedCars,
            int maxClients, int port, int httpPort, bool hasPassword,
            string weatherText, string contentTags)
        {
            string uiFont = I18n.GetUiFontName();
            Form dlg = new Form();
            dlg.AutoScaleMode = AutoScaleMode.None;
            dlg.AutoScroll = true;
            dlg.Text = I18n.T("srvdlg.title");
            dlg.ClientSize = new Size(584, 444);
            dlg.StartPosition = FormStartPosition.CenterParent;
            dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
            dlg.MaximizeBox = false;
            dlg.MinimizeBox = false;
            dlg.BackColor = BgDark;
            dlg.ForeColor = TextPrimary;
            dlg.Font = new Font(uiFont, 9.5f, FontStyle.Regular);

            Label lblHead = new Label();
            lblHead.Text = I18n.T("srvdlg.head");
            lblHead.Font = new Font(uiFont, 12f, FontStyle.Bold);
            lblHead.ForeColor = TextPrimary;
            lblHead.Location = new Point(20, 16);
            lblHead.AutoSize = true;
            dlg.Controls.Add(lblHead);

            bool aiMode = (_cmbServerEngine != null && _cmbServerEngine.SelectedIndex == 1);
            Label lblSub = new Label();
            lblSub.Text = aiMode ? I18n.T("srvdlg.sub_ai") : I18n.T("srvdlg.sub_ac");
            lblSub.Font = new Font(uiFont, 8.8f, FontStyle.Regular);
            lblSub.ForeColor = TextMuted;
            lblSub.Location = new Point(22, 46);
            lblSub.AutoSize = true;
            dlg.Controls.Add(lblSub);

            StringBuilder info = new StringBuilder();
            info.AppendLine(I18n.F("srvdlg.line_room", roomName));
            info.AppendLine(I18n.F("srvdlg.line_ip", GetPrimaryLocalIp()));
            info.AppendLine(I18n.F("srvdlg.line_track", ContentClassifier.GetOriginLabel(track.Origin), track.DisplayName));
            info.AppendLine(I18n.F("srvdlg.line_players", maxClients,
                aiMode ? I18n.F("srvdlg.line_players_ai", (int)_numHostAiCount.Value) : "",
                hasPassword ? I18n.T("srvdlg.pwd_yes") : I18n.T("srvdlg.pwd_no")));
            info.AppendLine(I18n.F("srvdlg.line_ports", port, httpPort));
            if (aiMode)
            {
                info.AppendLine(I18n.T("srvdlg.line_mode_ai"));
            }
            else
            {
                info.AppendLine(I18n.F("srvdlg.line_mode_ac",
                    _cmbHostMode.SelectedItem.ToString(), (int)_numHostPracticeMin.Value, (int)_numHostQualifyMin.Value, (int)_numHostRaceLaps.Value));
            }
            info.AppendLine(I18n.F("srvdlg.line_rules",
                (int)_numHostTyreWear.Value, (int)_numHostFuelRate.Value, (int)_numHostDamage.Value, (int)_numHostTyresOut.Value, weatherText));
            string strOn = I18n.T("common.on");
            string strOff = I18n.T("common.off");
            info.AppendLine(I18n.F("srvdlg.line_assists",
                _cmbHostAbs.SelectedItem.ToString(), _cmbHostTc.SelectedItem.ToString(),
                _chkHostStability.Checked ? strOn : strOff, _chkHostAutoClutch.Checked ? strOn : strOff,
                _chkHostAutoShifter.Checked ? strOn : strOff, _chkHostBlankets.Checked ? strOn : strOff));
            string engDesc = aiMode
                ? I18n.F("srvdlg.engine_ai", _cmbHostAiDifficulty.SelectedItem.ToString(), (int)_numHostAiCount.Value)
                : I18n.T("srvdlg.engine_ac");
            info.AppendLine(I18n.F("srvdlg.line_engine", engDesc));
            info.AppendLine(I18n.F("srvdlg.line_content", contentTags));
            info.AppendLine();
            info.AppendLine(I18n.F("srvdlg.cars_header", selectedCars.Count));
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
            txtSummary.Font = new Font(uiFont, 9f, FontStyle.Regular);
            txtSummary.Text = info.ToString();
            txtSummary.SelectionStart = 0;
            txtSummary.SelectionLength = 0;
            dlg.Controls.Add(txtSummary);

            Button btnOk = CreateStyledButton(I18n.T("srvdlg.btn_ok"), AccentGreen, 286, 386, 158, 40);
            btnOk.DialogResult = DialogResult.OK;
            dlg.Controls.Add(btnOk);

            Button btnCancel = CreateStyledButton(I18n.T("common.cancel"), Color.FromArgb(55, 65, 81), 454, 386, 110, 40);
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
                I18n.T("ai.join_need_csp_msg"),
                I18n.T("ai.join_need_csp_title"), MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning);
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
                AppendServerLog(I18n.T("host.log_hint_dotnet"));
            }
            else if (line.IndexOf("fast_lane", StringComparison.OrdinalIgnoreCase) >= 0 &&
                     (line.IndexOf("not found", StringComparison.OrdinalIgnoreCase) >= 0 || line.IndexOf("missing", StringComparison.OrdinalIgnoreCase) >= 0 || line.IndexOf("No AI", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                AppendServerLog(I18n.T("host.log_hint_spline"));
            }
            else if (line.IndexOf("bind 10048", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     line.IndexOf("Only one usage of each socket address", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                AppendServerLog(I18n.T("host.log_hint_port"));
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
                _btnRefreshRooms.Text = I18n.T("join.btn_refreshing");
            }
            if (_lblJoinRoomDetail != null)
            {
                _lblJoinRoomDetail.Text = I18n.T("join.searching_detail");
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
                    _btnRefreshRooms.Text = I18n.T("join.btn_refresh");
                }
                int count;
                lock (_discoveredRooms) { count = _discoveredRooms.Count; }
                RefreshRoomListView();
                if (_lblJoinRoomDetail != null && _lvRooms != null && _lvRooms.SelectedItems.Count == 0)
                {
                    _lblJoinRoomDetail.Text = count > 0
                        ? I18n.F("join.refresh_found", count)
                        : I18n.T("join.refresh_none");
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
                                              (room.ContentTags != null && (
                                                  room.ContentTags.IndexOf("AI车流", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                                  room.ContentTags.IndexOf("AI Traffic", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                                  room.ContentTags.IndexOf("[AI", StringComparison.OrdinalIgnoreCase) >= 0));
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
                    item.SubItems.Add(r.HasPassword ? I18n.T("common.yes") : I18n.T("common.no"));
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

            _lblJoinRoomDetail.Text = I18n.F("join.selected_fmt",
                room.Name, room.Track, room.MaxClients, contentTags);
        }

        private void OnProbeRoomClick(object sender, EventArgs e)
        {
            string ip = _txtJoinIp.Text.Trim();
            int httpPort = (int)_numJoinHttpPort.Value;
            if (string.IsNullOrEmpty(ip))
            {
                MessageBox.Show(I18n.T("join.probe_enter_ip"), I18n.T("common.tip"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
                        string name = obj.ContainsKey("name") ? obj["name"].ToString() : I18n.T("join.probe_unknown_room");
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
                        string contentTags = detectedAi ? (I18n.T("room.tag_ai_prefix") + baseTags) : baseTags;
                        _lblJoinRoomDetail.Text = I18n.F("join.probe_ok_fmt",
                            name, track, clients, maxClients, contentTags);
                    }
                }
            }
            catch (Exception ex)
            {
                _lblJoinRoomDetail.Text = I18n.F("join.probe_fail_detail", ip, httpPort);
                MessageBox.Show(I18n.F("join.probe_fail_msg", ex.Message), I18n.T("join.probe_fail_title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
            if (string.IsNullOrEmpty(ip)) { MessageBox.Show(I18n.T("join.probe_enter_ip"), I18n.T("common.tip"), MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            CarInfo car = _cmbJoinCar.SelectedItem as CarInfo;
            if (car == null) { MessageBox.Show(I18n.T("join.select_car"), I18n.T("common.tip"), MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (car.IsMissingLocally)
            {
                DialogResult dr = MessageBox.Show(I18n.F("join.missing_car_msg", car.Id), I18n.T("join.missing_car_title"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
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
                        I18n.F("join.unreachable_msg", ip, joinHttpPort),
                        I18n.T("join.unreachable_title"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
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
                fbd.Description = I18n.T("set.fbd_desc");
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
                MessageBox.Show(I18n.F("set.detect_ok_msg", detected), I18n.T("set.detect_ok_title"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else MessageBox.Show(I18n.T("set.detect_fail_msg"), I18n.T("set.detect_fail_title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
            if (_cmbLanguage != null) _config.Language = I18n.GetCodeByIndex(_cmbLanguage.SelectedIndex);
            _config.ConfirmBeforeInstallMod = _chkSetConfirmMod.Checked;
            _config.ConfirmBeforeHost = _chkSetConfirmHost.Checked;
            SaveConfig();

            _numHostPort.Value = _config.DefaultPort;
            _numHostHttpPort.Value = _config.DefaultHttpPort;
            _numJoinPort.Value = _config.DefaultPort;
            _numJoinHttpPort.Value = _config.DefaultHttpPort;

            ScanContentAndRefreshUi();
            MessageBox.Show(I18n.T("set.save_ok_msg"), I18n.T("set.save_ok_title"), MessageBoxButtons.OK, MessageBoxIcon.Information);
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
                MessageBox.Show(I18n.T("set.fw_ok_msg"), I18n.T("set.fw_ok_title"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(I18n.F("set.fw_err_msg", ex.Message), I18n.T("common.tip"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void RefreshDiagnostics()
        {
            if (_txtDiagLog == null) return;
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(I18n.T("diag.sec_net"));
            foreach (string ip in GetAllLocalIpv4Addresses()) sb.AppendLine("  * " + ip);
            sb.AppendLine();
            sb.AppendLine(I18n.T("diag.sec_dpi"));
            int dpiPct = (int)Math.Round(_currentDpi * 100f / 96f);
            sb.AppendLine(I18n.F("diag.dpi_line", (int)Math.Round(_currentDpi), dpiPct));
            sb.AppendLine();
            sb.AppendLine(I18n.T("diag.sec_files"));
            string acs = string.IsNullOrEmpty(_config.AcPath) ? "" : Path.Combine(_config.AcPath, "acs.exe");
            string srv = string.IsNullOrEmpty(_config.AcPath) ? "" : Path.Combine(_config.AcPath, @"server\acServer.exe");
            string appIdTxt = string.IsNullOrEmpty(_config.AcPath) ? "" : Path.Combine(_config.AcPath, "steam_appid.txt");
            string okText = I18n.T("common.ok_status");
            string missText = I18n.T("common.missing");
            sb.AppendLine("  acs.exe        : " + (File.Exists(acs) ? okText : missText));
            sb.AppendLine("  acServer.exe   : " + (File.Exists(srv) ? okText : missText));
            sb.AppendLine("  steam_appid.txt: " + (File.Exists(appIdTxt) ? (okText + " (244210)") : I18n.T("diag.appid_auto")));
            sb.AppendLine(I18n.F("diag.cars_count", _cars.Count));
            sb.AppendLine(I18n.F("diag.tracks_count", _tracks.Count));
            sb.AppendLine(I18n.F("diag.mods_count", _installedMods.Count));
            sb.AppendLine();
            sb.AppendLine(I18n.T("diag.sec_ai"));
            sb.AppendLine("  AssettoServer: " + (IsAssettoServerConfigured() ? I18n.T("diag.as_ok") : I18n.T("diag.as_no")));
            bool netReady;
            string netDesc = DetectAspNetCoreRuntimeStatus(out netReady);
            sb.AppendLine("  .NET Runtime  : " + (netReady ? (okText + " (" + netDesc + ")") : netDesc));
            sb.AppendLine("  CSP Patch    : " + (IsCspInstalled() ? I18n.T("diag.csp_ok") : I18n.T("diag.csp_no")));
            sb.AppendLine();
            sb.AppendLine(I18n.T("diag.sec_tips"));
            sb.AppendLine(I18n.T("diag.tip1"));
            sb.AppendLine(I18n.T("diag.tip2"));
            sb.AppendLine(I18n.T("diag.tip3"));
            sb.AppendLine(I18n.T("diag.tip4"));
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
                MessageBox.Show(I18n.F("msg.folder_missing", path), I18n.T("common.tip"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
