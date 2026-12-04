using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ACLanStandaloneSetup
{
    public static class SetupDpiHelper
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

    public class SetupForm : Form
    {
        private const string AppVersion = "2.3.10";
        private const string AppDisplayName = "神力科莎 Steam & 本地联机启动器";
        private const string RegUninstallPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\ACLanLauncher";

        private readonly Color BgDark = Color.FromArgb(18, 20, 26);
        private readonly Color BgCard = Color.FromArgb(27, 30, 38);
        private readonly Color BgInput = Color.FromArgb(37, 41, 54);
        private readonly Color AccentRed = Color.FromArgb(225, 29, 72);
        private readonly Color AccentGreen = Color.FromArgb(16, 185, 129);
        private readonly Color TextPrimary = Color.FromArgb(241, 245, 249);
        private readonly Color TextMuted = Color.FromArgb(148, 163, 184);

        private TextBox _txtDir;
        private CheckBox _chkDesktop;
        private CheckBox _chkStartMenu;
        private CheckBox _chkFirewall;
        private CheckBox _chkLaunch;
        private Label _lblModeBanner;
        private Label _lblStatus;
        private ProgressBar _progress;
        private Button _btnInstall;
        private Button _btnBrowse;
        private Button _btnCancel;

        private bool _isUpgrade = false;
        private string _oldVersion = "";

        private class CtrlSnap
        {
            public Control Ctrl;
            public Rectangle BaseBounds;
            public bool BaseAutoSize;
            public DockStyle BaseDock;
            public Font BaseFont;
            public bool HasOwnFont;
        }

        private readonly List<CtrlSnap> _snaps = new List<CtrlSnap>();
        private readonly List<Font> _scaledFonts = new List<Font>();
        private float _primaryDpi = 96f;
        private float _appliedDpi = 96f;
        private bool _handlingDpi = false;

        public SetupForm()
        {
            AutoScaleMode = AutoScaleMode.None;
            _primaryDpi = SetupDpiHelper.GetPrimaryScreenDpi();

            Text = AppDisplayName + " - 独立安装程序 v" + AppVersion;
            ClientSize = new Size(564, 430);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            BackColor = BgDark;
            ForeColor = TextPrimary;
            Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Regular);

            try
            {
                using (Stream icoStream = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico"))
                {
                    if (icoStream != null) Icon = new Icon(icoStream);
                }
            }
            catch { }

            string defaultDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ACLanLauncher");
            DetectExistingInstallation(ref defaultDir);

            InitializeUi(defaultDir);
            CaptureLayout(this, null);
            ApplyDpi(SetupDpiHelper.GetWindowDpi(this.Handle), false, null);
        }

        private void CaptureLayout(Control c, Font parentFont)
        {
            CtrlSnap s = new CtrlSnap();
            s.Ctrl = c;
            s.BaseBounds = new Rectangle(c.Location, c.Size);
            s.BaseAutoSize = c.AutoSize;
            s.BaseDock = c.Dock;
            s.BaseFont = c.Font;
            s.HasOwnFont = (parentFont == null) || !object.ReferenceEquals(c.Font, parentFont);
            _snaps.Add(s);
            foreach (Control child in c.Controls)
            {
                CaptureLayout(child, c.Font);
            }
        }

        private void ApplyDpi(float targetDpi, bool fromWmDpiChanged, Rectangle? suggested)
        {
            if (targetDpi < 72f || targetDpi > 480f) targetDpi = 96f;
            float geomScale = targetDpi / 96f;
            float fontScale = targetDpi / _primaryDpi;
            if (!fromWmDpiChanged && Math.Abs(targetDpi - _appliedDpi) < 0.5f && Math.Abs(fontScale - 1.0f) < 0.005f) return;

            List<Font> oldFonts = new List<Font>(_scaledFonts);
            _scaledFonts.Clear();
            SuspendLayout();
            try
            {
                bool needFontScale = Math.Abs(fontScale - 1.0f) > 0.005f;
                for (int i = 0; i < _snaps.Count; i++)
                {
                    CtrlSnap s = _snaps[i];
                    if (s.Ctrl.IsDisposed || !s.HasOwnFont || s.BaseFont == null) continue;
                    if (needFontScale)
                    {
                        Font nf = new Font(s.BaseFont.FontFamily, s.BaseFont.Size * fontScale, s.BaseFont.Style, s.BaseFont.Unit);
                        _scaledFonts.Add(nf);
                        s.Ctrl.Font = nf;
                    }
                    else
                    {
                        s.Ctrl.Font = s.BaseFont;
                    }
                }

                if (fromWmDpiChanged && suggested.HasValue)
                {
                    Bounds = suggested.Value;
                }
                else
                {
                    ClientSize = new Size((int)Math.Round(564 * geomScale), (int)Math.Round(430 * geomScale));
                }

                for (int i = 1; i < _snaps.Count; i++)
                {
                    CtrlSnap s = _snaps[i];
                    Control c = s.Ctrl;
                    if (c.IsDisposed) continue;
                    if (s.BaseDock == DockStyle.Left || s.BaseDock == DockStyle.Right)
                    {
                        c.Width = Math.Max(1, (int)Math.Round(s.BaseBounds.Width * geomScale));
                    }
                    else if (s.BaseDock == DockStyle.Top || s.BaseDock == DockStyle.Bottom)
                    {
                        c.Height = Math.Max(1, (int)Math.Round(s.BaseBounds.Height * geomScale));
                    }
                    else if (s.BaseDock == DockStyle.None)
                    {
                        c.Location = new Point((int)Math.Round(s.BaseBounds.X * geomScale), (int)Math.Round(s.BaseBounds.Y * geomScale));
                        if (!s.BaseAutoSize)
                        {
                            if (c is TextBox && !((TextBox)c).Multiline)
                            {
                                c.Width = Math.Max(16, (int)Math.Round(s.BaseBounds.Width * geomScale));
                            }
                            else
                            {
                                c.Size = new Size(
                                    Math.Max(1, (int)Math.Round(s.BaseBounds.Width * geomScale)),
                                    Math.Max(1, (int)Math.Round(s.BaseBounds.Height * geomScale)));
                            }
                        }
                    }
                }
                _appliedDpi = targetDpi;
            }
            finally
            {
                ResumeLayout(true);
            }
            foreach (Font f in oldFonts)
            {
                try { f.Dispose(); }
                catch { }
            }
            Invalidate(true);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == SetupDpiHelper.WM_DPICHANGED && !_handlingDpi && _snaps.Count > 0)
            {
                _handlingDpi = true;
                try
                {
                    int newDpi = m.WParam.ToInt32() & 0xFFFF;
                    if (newDpi >= 72 && newDpi <= 480)
                    {
                        SetupDpiHelper.NativeRect rc = (SetupDpiHelper.NativeRect)Marshal.PtrToStructure(m.LParam, typeof(SetupDpiHelper.NativeRect));
                        ApplyDpi((float)newDpi, true, Rectangle.FromLTRB(rc.Left, rc.Top, rc.Right, rc.Bottom));
                    }
                    m.Result = IntPtr.Zero;
                    return;
                }
                catch { }
                finally
                {
                    _handlingDpi = false;
                }
            }
            base.WndProc(ref m);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                foreach (Font f in _scaledFonts)
                {
                    try { f.Dispose(); }
                    catch { }
                }
                _scaledFonts.Clear();
            }
            base.Dispose(disposing);
        }

        private void DetectExistingInstallation(ref string installDir)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RegUninstallPath))
                {
                    if (key != null)
                    {
                        object loc = key.GetValue("InstallLocation");
                        object ver = key.GetValue("DisplayVersion");
                        if (loc != null && !string.IsNullOrWhiteSpace(loc.ToString()))
                        {
                            installDir = loc.ToString();
                            _isUpgrade = true;
                            _oldVersion = ver != null ? ver.ToString() : "旧版本";
                        }
                    }
                }
            }
            catch { }
        }

        private void InitializeUi(string defaultDir)
        {
            Panel header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = 76;
            header.BackColor = BgCard;

            Panel bar = new Panel();
            bar.Dock = DockStyle.Left;
            bar.Width = 5;
            bar.BackColor = AccentRed;
            header.Controls.Add(bar);

            Label lblTitle = new Label();
            lblTitle.Text = AppDisplayName + " v" + AppVersion;
            lblTitle.Font = new Font("Microsoft YaHei UI", 13f, FontStyle.Bold);
            lblTitle.ForeColor = TextPrimary;
            lblTitle.Location = new Point(22, 12);
            lblTitle.AutoSize = true;
            header.Controls.Add(lblTitle);

            Label lblSub = new Label();
            lblSub.Text = "单文件独立安装包 · 自动保留用户设置 · 支持一键覆盖升级";
            lblSub.Font = new Font("Microsoft YaHei UI", 8.6f, FontStyle.Regular);
            lblSub.ForeColor = TextMuted;
            lblSub.Location = new Point(24, 44);
            lblSub.AutoSize = true;
            header.Controls.Add(lblSub);

            Controls.Add(header);

            _lblModeBanner = new Label();
            _lblModeBanner.Location = new Point(28, 90);
            _lblModeBanner.Size = new Size(516, 24);
            _lblModeBanner.Font = new Font("Microsoft YaHei UI", 9.2f, FontStyle.Bold);
            if (_isUpgrade)
            {
                _lblModeBanner.ForeColor = AccentGreen;
                _lblModeBanner.Text = string.Format("● 检测到已安装 v{0}，点击下方按钮将自动关闭旧进程并无缝升级至 v{1}（保留全部设置）", _oldVersion, AppVersion);
            }
            else
            {
                _lblModeBanner.ForeColor = TextMuted;
                _lblModeBanner.Text = "● 全新安装：将安装到指定目录并创建快捷方式";
            }
            Controls.Add(_lblModeBanner);

            Label lblDir = new Label();
            lblDir.Text = "安装目录：";
            lblDir.Location = new Point(28, 122);
            lblDir.AutoSize = true;
            lblDir.ForeColor = TextMuted;
            Controls.Add(lblDir);

            _txtDir = new TextBox();
            _txtDir.Location = new Point(28, 144);
            _txtDir.Width = 420;
            _txtDir.Text = defaultDir;
            _txtDir.BackColor = BgInput;
            _txtDir.ForeColor = TextPrimary;
            _txtDir.BorderStyle = BorderStyle.FixedSingle;
            Controls.Add(_txtDir);

            _btnBrowse = new Button();
            _btnBrowse.Text = "浏览...";
            _btnBrowse.Location = new Point(458, 142);
            _btnBrowse.Size = new Size(86, 28);
            _btnBrowse.FlatStyle = FlatStyle.Flat;
            _btnBrowse.FlatAppearance.BorderSize = 0;
            _btnBrowse.BackColor = Color.FromArgb(55, 65, 81);
            _btnBrowse.ForeColor = Color.White;
            _btnBrowse.Cursor = Cursors.Hand;
            _btnBrowse.Click += new EventHandler(delegate(object s, EventArgs e) {
                using (FolderBrowserDialog fbd = new FolderBrowserDialog())
                {
                    fbd.SelectedPath = _txtDir.Text;
                    if (fbd.ShowDialog(this) == DialogResult.OK)
                    {
                        _txtDir.Text = Path.Combine(fbd.SelectedPath, "ACLanLauncher");
                    }
                }
            });
            Controls.Add(_btnBrowse);

            _chkDesktop = new CheckBox();
            _chkDesktop.Text = "创建/更新桌面快捷方式 (神力科莎 LAN 启动器)";
            _chkDesktop.Checked = true;
            _chkDesktop.Location = new Point(28, 186);
            _chkDesktop.AutoSize = true;
            Controls.Add(_chkDesktop);

            _chkStartMenu = new CheckBox();
            _chkStartMenu.Text = "创建/更新开始菜单快捷方式并注册系统卸载项";
            _chkStartMenu.Checked = true;
            _chkStartMenu.Location = new Point(28, 216);
            _chkStartMenu.AutoSize = true;
            Controls.Add(_chkStartMenu);

            _chkFirewall = new CheckBox();
            _chkFirewall.Text = "添加 Windows 防火墙放行规则 (端口 9600/8081/45678，需管理员确认)";
            _chkFirewall.Checked = false;
            _chkFirewall.Location = new Point(28, 246);
            _chkFirewall.AutoSize = true;
            Controls.Add(_chkFirewall);

            _chkLaunch = new CheckBox();
            _chkLaunch.Text = _isUpgrade ? "升级完成后立即启动新版" : "安装完成后立即启动";
            _chkLaunch.Checked = true;
            _chkLaunch.Location = new Point(28, 276);
            _chkLaunch.AutoSize = true;
            Controls.Add(_chkLaunch);

            _lblStatus = new Label();
            _lblStatus.Text = _isUpgrade ? "准备就绪，点击下方按钮立即升级。" : "准备就绪，点击下方按钮开始安装。";
            _lblStatus.Location = new Point(28, 318);
            _lblStatus.Size = new Size(516, 22);
            _lblStatus.ForeColor = TextMuted;
            Controls.Add(_lblStatus);

            _progress = new ProgressBar();
            _progress.Location = new Point(28, 344);
            _progress.Size = new Size(516, 16);
            _progress.Minimum = 0;
            _progress.Maximum = 100;
            Controls.Add(_progress);

            _btnInstall = new Button();
            _btnInstall.Text = _isUpgrade ? ("一键升级至 v" + AppVersion) : "立即安装";
            _btnInstall.Location = new Point(304, 378);
            _btnInstall.Size = new Size(140, 38);
            _btnInstall.FlatStyle = FlatStyle.Flat;
            _btnInstall.FlatAppearance.BorderSize = 0;
            _btnInstall.BackColor = _isUpgrade ? AccentGreen : AccentRed;
            _btnInstall.ForeColor = Color.White;
            _btnInstall.Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold);
            _btnInstall.Cursor = Cursors.Hand;
            _btnInstall.Click += new EventHandler(OnInstallClick);
            Controls.Add(_btnInstall);

            _btnCancel = new Button();
            _btnCancel.Text = "取消";
            _btnCancel.Location = new Point(454, 378);
            _btnCancel.Size = new Size(90, 38);
            _btnCancel.FlatStyle = FlatStyle.Flat;
            _btnCancel.FlatAppearance.BorderSize = 0;
            _btnCancel.BackColor = Color.FromArgb(55, 65, 81);
            _btnCancel.ForeColor = Color.White;
            _btnCancel.Cursor = Cursors.Hand;
            _btnCancel.Click += new EventHandler(delegate(object s, EventArgs e) { Close(); });
            Controls.Add(_btnCancel);
        }

        private void OnInstallClick(object sender, EventArgs e)
        {
            string targetDir = _txtDir.Text.Trim();
            if (string.IsNullOrWhiteSpace(targetDir))
            {
                MessageBox.Show("请选择有效的安装目录。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            _btnInstall.Enabled = false;
            _btnBrowse.Enabled = false;
            _txtDir.Enabled = false;

            try
            {
                _lblStatus.Text = "1/5 正在检查并关闭正在运行的旧版启动器...";
                _progress.Value = 15;
                Application.DoEvents();
                StopRunningLauncher();

                _lblStatus.Text = "2/5 正在释放新版程序文件...";
                _progress.Value = 40;
                Application.DoEvents();

                if (!Directory.Exists(targetDir)) Directory.CreateDirectory(targetDir);
                string exePath = Path.Combine(targetDir, "ACLanLauncher.exe");
                string icoPath = Path.Combine(targetDir, "app.ico");

                ExtractEmbeddedResource("ACLanLauncher.exe", exePath);
                ExtractEmbeddedResource("app.ico", icoPath);

                _lblStatus.Text = "3/5 正在创建快捷方式与卸载脚本...";
                _progress.Value = 70;
                Application.DoEvents();

                string uninstBat = Path.Combine(targetDir, "卸载_神力科莎启动器.bat");
                WriteUninstallerBat(uninstBat, targetDir);

                if (_chkDesktop.Checked)
                {
                    string desktopLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "神力科莎 LAN 启动器.lnk");
                    CreateShortcut(desktopLnk, exePath, targetDir, icoPath);
                }

                if (_chkStartMenu.Checked)
                {
                    string smDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "神力科莎 LAN 启动器");
                    if (!Directory.Exists(smDir)) Directory.CreateDirectory(smDir);
                    CreateShortcut(Path.Combine(smDir, "神力科莎 LAN 启动器.lnk"), exePath, targetDir, icoPath);
                    CreateShortcut(Path.Combine(smDir, "卸载启动器.lnk"), uninstBat, targetDir, icoPath);

                    using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RegUninstallPath))
                    {
                        if (key != null)
                        {
                            key.SetValue("DisplayName", AppDisplayName);
                            key.SetValue("DisplayVersion", AppVersion);
                            key.SetValue("Publisher", "AC LAN Launcher");
                            key.SetValue("InstallLocation", targetDir);
                            key.SetValue("DisplayIcon", exePath);
                            key.SetValue("UninstallString", "\"" + uninstBat + "\"");
                        }
                    }
                }

                if (_chkFirewall.Checked)
                {
                    _lblStatus.Text = "4/5 正在添加 Windows 防火墙放行规则...";
                    _progress.Value = 85;
                    Application.DoEvents();
                    AddFirewallRules();
                }

                _lblStatus.Text = _isUpgrade ? ("5/5 已成功升级至 v" + AppVersion + "！") : ("5/5 安装完成 (v" + AppVersion + ")！");
                _lblStatus.ForeColor = AccentGreen;
                _progress.Value = 100;
                Application.DoEvents();

                MessageBox.Show(
                    (_isUpgrade ? "已成功覆盖升级到 v" + AppVersion + "！\r\n原有配置与游戏路径已保留。\r\n\r\n安装目录：" : "安装成功！\r\n\r\n安装目录：") + targetDir,
                    _isUpgrade ? "升级成功" : "安装成功", MessageBoxButtons.OK, MessageBoxIcon.Information);

                if (_chkLaunch.Checked)
                {
                    Process.Start(new ProcessStartInfo(exePath) { WorkingDirectory = targetDir, UseShellExecute = true });
                }
                Close();
            }
            catch (Exception ex)
            {
                _lblStatus.Text = "安装过程中发生错误。";
                _lblStatus.ForeColor = AccentRed;
                MessageBox.Show("安装失败：\r\n" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                _btnInstall.Enabled = true;
                _btnBrowse.Enabled = true;
                _txtDir.Enabled = true;
            }
        }

        private void StopRunningLauncher()
        {
            string[] names = new string[] { "ACLanLauncher", "acServer", "AssettoServer" };
            bool anyStopped = false;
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
                                if (procName == "ACLanLauncher")
                                {
                                    p.CloseMainWindow();
                                    if (!p.WaitForExit(1500)) p.Kill();
                                }
                                else
                                {
                                    p.Kill();
                                    p.WaitForExit(1500);
                                }
                                anyStopped = true;
                            }
                        }
                        catch { }
                    }
                }
                catch { }
            }
            if (anyStopped) Thread.Sleep(400);
        }

        private void ExtractEmbeddedResource(string resourceName, string outputPath)
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName))
            {
                if (s == null) throw new Exception("安装包内缺少嵌入资源：" + resourceName);
                using (FileStream fs = new FileStream(outputPath, FileMode.Create, FileAccess.Write))
                {
                    s.CopyTo(fs);
                }
            }
        }

        private void CreateShortcut(string linkPath, string targetPath, string workingDir, string iconPath)
        {
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            object shell = Activator.CreateInstance(shellType);
            object sc = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { linkPath });
            Type scType = sc.GetType();
            scType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { targetPath });
            scType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { workingDir });
            if (File.Exists(iconPath))
            {
                scType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, sc, new object[] { iconPath });
            }
            scType.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
        }

        private void WriteUninstallerBat(string batPath, string installDir)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("@echo off");
            sb.AppendLine("chcp 65001 >nul");
            sb.AppendLine("title Uninstall AC LAN Launcher");
            sb.AppendLine("taskkill /f /im ACLanLauncher.exe >nul 2>&1");
            sb.AppendLine("del /f /q \"%USERPROFILE%\\Desktop\\神力科莎 LAN 启动器.lnk\" >nul 2>&1");
            sb.AppendLine("rmdir /s /q \"%APPDATA%\\Microsoft\\Windows\\Start Menu\\Programs\\神力科莎 LAN 启动器\" >nul 2>&1");
            sb.AppendLine("reg delete \"HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\ACLanLauncher\" /f >nul 2>&1");
            sb.AppendLine("echo Uninstalled shortcuts and registry entries.");
            sb.AppendLine("start \"\" /b cmd /c \"timeout /t 2 >nul & rmdir /s /q \\\"" + installDir + "\\\"\"");
            File.WriteAllText(batPath, sb.ToString(), new UTF8Encoding(false));
        }

        private void AddFirewallRules()
        {
            string cmd = "/c " +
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
        }

        public static int RunSilentInstall(bool launchAfter)
        {
            try
            {
                string targetDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ACLanLauncher");
                SetupForm helper = new SetupForm();
                helper.DetectExistingInstallation(ref targetDir);
                helper.StopRunningLauncher();

                if (!Directory.Exists(targetDir)) Directory.CreateDirectory(targetDir);
                string exePath = Path.Combine(targetDir, "ACLanLauncher.exe");
                string icoPath = Path.Combine(targetDir, "app.ico");

                helper.ExtractEmbeddedResource("ACLanLauncher.exe", exePath);
                helper.ExtractEmbeddedResource("app.ico", icoPath);

                string uninstBat = Path.Combine(targetDir, "卸载_神力科莎启动器.bat");
                helper.WriteUninstallerBat(uninstBat, targetDir);

                string desktopLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "神力科莎 LAN 启动器.lnk");
                helper.CreateShortcut(desktopLnk, exePath, targetDir, icoPath);

                string smDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "神力科莎 LAN 启动器");
                if (!Directory.Exists(smDir)) Directory.CreateDirectory(smDir);
                helper.CreateShortcut(Path.Combine(smDir, "神力科莎 LAN 启动器.lnk"), exePath, targetDir, icoPath);
                helper.CreateShortcut(Path.Combine(smDir, "卸载启动器.lnk"), uninstBat, targetDir, icoPath);

                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RegUninstallPath))
                {
                    if (key != null)
                    {
                        key.SetValue("DisplayName", AppDisplayName);
                        key.SetValue("DisplayVersion", AppVersion);
                        key.SetValue("Publisher", "AC LAN Launcher");
                        key.SetValue("InstallLocation", targetDir);
                        key.SetValue("DisplayIcon", exePath);
                        key.SetValue("UninstallString", "\"" + uninstBat + "\"");
                    }
                }

                if (launchAfter)
                {
                    Process.Start(new ProcessStartInfo(exePath) { WorkingDirectory = targetDir, UseShellExecute = true });
                }
                helper.Dispose();
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("Silent install failed: " + ex.Message);
                return 1;
            }
        }

        [STAThread]
        public static int Main(string[] args)
        {
            SetupDpiHelper.EnableHighDpiSupport();
            if (args != null && args.Length > 0)
            {
                bool silent = false;
                bool launch = false;
                foreach (string a in args)
                {
                    if (string.Equals(a, "/silent", StringComparison.OrdinalIgnoreCase) || string.Equals(a, "-silent", StringComparison.OrdinalIgnoreCase)) silent = true;
                    if (string.Equals(a, "/launch", StringComparison.OrdinalIgnoreCase) || string.Equals(a, "-launch", StringComparison.OrdinalIgnoreCase)) launch = true;
                }
                if (silent) return RunSilentInstall(launch);
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new SetupForm());
            return 0;
        }
    }
}
