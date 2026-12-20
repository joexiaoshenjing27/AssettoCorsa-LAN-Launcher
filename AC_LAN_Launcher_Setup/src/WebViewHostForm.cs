using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace ACLanLauncher
{
    public static class LauncherEntry
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SetDllDirectory(string lpPathName);

        private static string _runtimeDir = "";

        [STAThread]
        public static void Main(string[] args)
        {
            DpiHelper.EnableHighDpiSupport();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            bool forceClassic = false;
            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    if (string.Equals(args[i], "--classic", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(args[i], "/classic", StringComparison.OrdinalIgnoreCase))
                    {
                        forceClassic = true;
                        break;
                    }
                }
            }

            if (forceClassic)
            {
                Application.Run(new MainForm());
                return;
            }

            try
            {
                string uiDir = PrepareEmbeddedRuntime();
                SetDllDirectory(_runtimeDir);
                AppDomain.CurrentDomain.AssemblyResolve += new ResolveEventHandler(OnAssemblyResolve);
                RunWebViewHost(uiDir);
            }
            catch
            {
                // Graceful fallback to classic WinForms UI if WebView2 runtime is missing
                Application.Run(new MainForm());
            }
        }

        private static Assembly OnAssemblyResolve(object sender, ResolveEventArgs args)
        {
            try
            {
                AssemblyName an = new AssemblyName(args.Name);
                string dllPath = Path.Combine(_runtimeDir, an.Name + ".dll");
                if (File.Exists(dllPath))
                {
                    return Assembly.LoadFrom(dllPath);
                }
            }
            catch { }
            return null;
        }

        private static string PrepareEmbeddedRuntime()
        {
            string localBase = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ACLanLauncher");
            _runtimeDir = Path.Combine(localBase, @"runtime\v" + LauncherCore.AppVersion);
            string uiDir = Path.Combine(_runtimeDir, "ui");
            Directory.CreateDirectory(_runtimeDir);
            Directory.CreateDirectory(uiDir);

            ExtractResourceIfChanged("Microsoft.Web.WebView2.Core.dll", Path.Combine(_runtimeDir, "Microsoft.Web.WebView2.Core.dll"));
            ExtractResourceIfChanged("Microsoft.Web.WebView2.WinForms.dll", Path.Combine(_runtimeDir, "Microsoft.Web.WebView2.WinForms.dll"));
            ExtractResourceIfChanged("WebView2Loader.dll", Path.Combine(_runtimeDir, "WebView2Loader.dll"));
            ExtractResourceIfChanged("ui_bundle.html", Path.Combine(uiDir, "index.html"));
            return uiDir;
        }

        private static void ExtractResourceIfChanged(string resourceName, string targetPath)
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            using (Stream s = asm.GetManifestResourceStream(resourceName))
            {
                if (s == null) throw new FileNotFoundException("Embedded resource missing: " + resourceName);
                if (File.Exists(targetPath))
                {
                    FileInfo fi = new FileInfo(targetPath);
                    if (fi.Length == s.Length) return;
                }
                using (FileStream fs = new FileStream(targetPath, FileMode.Create, FileAccess.Write, FileShare.Read))
                {
                    s.CopyTo(fs);
                }
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void RunWebViewHost(string uiDir)
        {
            // Verify Edge WebView2 Runtime is installed before opening the WebView2 form
            string ver = CoreWebView2Environment.GetAvailableBrowserVersionString();
            if (string.IsNullOrEmpty(ver))
            {
                throw new InvalidOperationException("Edge WebView2 Runtime not found.");
            }
            Application.Run(new WebViewHostForm(uiDir));
        }
    }

    public class WebViewHostForm : Form
    {
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;

        private readonly string _uiDir;
        private readonly LauncherCore _core;
        private readonly WebView2 _webView;
        private readonly JavaScriptSerializer _json;
        private readonly Timer _pollTimer;
        private bool _lastGameRunning = false;
        private bool _webViewReady = false;

        public WebViewHostForm(string uiDir)
        {
            _uiDir = uiDir;
            _core = new LauncherCore();
            _json = new JavaScriptSerializer();
            _json.MaxJsonLength = 64 * 1024 * 1024;

            Text = "AC LAN Launcher v" + LauncherCore.AppVersion;
            Size = new Size(1280, 820);
            MinimumSize = new Size(1040, 700);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = _core.Config.DarkTheme ? Color.FromArgb(20, 20, 21) : Color.FromArgb(250, 250, 250);

            try
            {
                string icoPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "app.ico");
                if (File.Exists(icoPath))
                {
                    Icon = new Icon(icoPath);
                }
                else
                {
                    Icon exeIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                    if (exeIcon != null) Icon = exeIcon;
                }
            }
            catch { }

            _webView = new WebView2();
            _webView.Dock = DockStyle.Fill;
            _webView.DefaultBackgroundColor = _core.Config.DarkTheme ? Color.FromArgb(20, 20, 21) : Color.FromArgb(250, 250, 250);
            Controls.Add(_webView);

            _core.ServerLogReceived += delegate(string line) {
                Dictionary<string, object> d = new Dictionary<string, object>();
                d["line"] = line;
                PushEvent("serverLog", d);
            };
            _core.ServerStateChanged += delegate(Dictionary<string, object> st) {
                PushEvent("serverState", st);
            };
            _core.LanRoomsChanged += delegate(List<Dictionary<string, object>> rooms) {
                PushEvent("lanRooms", rooms);
            };

            _pollTimer = new Timer();
            _pollTimer.Interval = 1500;
            _pollTimer.Tick += new EventHandler(OnPollTimerTick);
            _pollTimer.Start();

            Load += new EventHandler(OnFormLoad);
            FormClosing += new FormClosingEventHandler(OnFormClosing);
        }

        private void ApplyTitleBarTheme(bool dark)
        {
            try
            {
                int val = dark ? 1 : 0;
                DwmSetWindowAttribute(Handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref val, sizeof(int));
            }
            catch { }
        }

        private async void OnFormLoad(object sender, EventArgs e)
        {
            ApplyTitleBarTheme(_core.Config.DarkTheme);
            try
            {
                string userDataDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    @"ACLanLauncher\WebView2Data");
                Directory.CreateDirectory(userDataDir);

                CoreWebView2Environment env = await CoreWebView2Environment.CreateAsync(null, userDataDir, null);
                await _webView.EnsureCoreWebView2Async(env);

                CoreWebView2 core = _webView.CoreWebView2;
                core.Settings.AreDefaultContextMenusEnabled = false;
                core.Settings.AreDevToolsEnabled = true;
                core.Settings.IsStatusBarEnabled = false;
                core.Settings.IsZoomControlEnabled = false;

                core.SetVirtualHostNameToFolderMapping("app.local", _uiDir, CoreWebView2HostResourceAccessKind.Allow);
                UpdateContentVirtualHostMapping();

                core.NavigationStarting += new EventHandler<CoreWebView2NavigationStartingEventArgs>(OnNavigationStarting);
                core.WebMessageReceived += new EventHandler<CoreWebView2WebMessageReceivedEventArgs>(OnWebMessageReceived);

                _webViewReady = true;
                core.Navigate("https://app.local/index.html");
            }
            catch (Exception ex)
            {
                MessageBox.Show("WebView2 init error: " + ex.Message + "\r\nFalling back to classic UI.",
                    "AC LAN Launcher", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                Hide();
                using (MainForm fallback = new MainForm())
                {
                    fallback.ShowDialog();
                }
                Close();
            }
        }

        private void UpdateContentVirtualHostMapping()
        {
            if (_webView == null || _webView.CoreWebView2 == null) return;
            try
            {
                string contentDir = _core.IsAcValid() ? Path.Combine(_core.Config.AcPath, "content") : "";
                if (!string.IsNullOrEmpty(contentDir) && Directory.Exists(contentDir))
                {
                    _webView.CoreWebView2.SetVirtualHostNameToFolderMapping(
                        "ac-content.local",
                        contentDir,
                        CoreWebView2HostResourceAccessKind.Allow);
                }
            }
            catch { }
        }

        private void OnNavigationStarting(object sender, CoreWebView2NavigationStartingEventArgs e)
        {
            if (string.IsNullOrEmpty(e.Uri)) return;
            if (e.Uri.StartsWith("https://app.local/", StringComparison.OrdinalIgnoreCase)) return;
            e.Cancel = true;
            if (e.Uri.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                e.Uri.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                try { Process.Start(new ProcessStartInfo(e.Uri) { UseShellExecute = true }); }
                catch { }
            }
        }

        private void OnPollTimerTick(object sender, EventArgs e)
        {
            _core.CleanupStaleRooms();
            bool running = _core.IsGameProcessRunning();
            if (running != _lastGameRunning)
            {
                _lastGameRunning = running;
                Dictionary<string, object> d = new Dictionary<string, object>();
                d["running"] = running;
                PushEvent("gameState", d);
            }
        }

        private void PushEvent(string eventName, object data)
        {
            if (!_webViewReady || IsDisposed) return;
            if (InvokeRequired)
            {
                try { BeginInvoke(new Action(delegate() { PushEvent(eventName, data); })); }
                catch { }
                return;
            }
            try
            {
                Dictionary<string, object> envelope = new Dictionary<string, object>();
                envelope["event"] = eventName;
                envelope["data"] = data;
                _webView.CoreWebView2.PostWebMessageAsJson(_json.Serialize(envelope));
            }
            catch { }
        }

        private void SendRpcResponse(int id, bool ok, object data, string error)
        {
            if (!_webViewReady || IsDisposed) return;
            try
            {
                Dictionary<string, object> resp = new Dictionary<string, object>();
                resp["id"] = id;
                resp["ok"] = ok;
                if (ok) resp["data"] = data;
                else resp["error"] = error ?? "Unknown error";
                _webView.CoreWebView2.PostWebMessageAsJson(_json.Serialize(resp));
            }
            catch { }
        }

        private async void OnWebMessageReceived(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            Dictionary<string, object> msg = null;
            try
            {
                msg = _json.Deserialize<Dictionary<string, object>>(e.WebMessageAsJson);
            }
            catch { return; }
            if (msg == null) return;

            string action = msg.ContainsKey("action") && msg["action"] != null ? msg["action"].ToString() : "";

            // Handle native drag-and-drop files via AdditionalObjects (CoreWebView2File)
            if (action == "installDroppedFiles")
            {
                try
                {
                    if (e.AdditionalObjects != null && e.AdditionalObjects.Count > 0)
                    {
                        for (int i = 0; i < e.AdditionalObjects.Count; i++)
                        {
                            CoreWebView2File f = e.AdditionalObjects[i] as CoreWebView2File;
                            if (f != null && !string.IsNullOrEmpty(f.Path))
                            {
                                string path = f.Path;
                                Dictionary<string, object> inspected = await Task.Run(delegate() { return _core.InspectArchive(path); });
                                PushEvent("archiveInspected", inspected);
                                break;
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    Dictionary<string, object> t = new Dictionary<string, object>();
                    t["title"] = I18n.T("common.error");
                    t["message"] = ex.Message;
                    t["variant"] = "destructive";
                    PushEvent("toast", t);
                }
                return;
            }

            int reqId = 0;
            if (msg.ContainsKey("id") && msg["id"] != null)
            {
                try { reqId = Convert.ToInt32(msg["id"]); }
                catch { }
            }
            Dictionary<string, object> payload = msg.ContainsKey("payload") ? (msg["payload"] as Dictionary<string, object>) : null;

            try
            {
                object result = await DispatchActionAsync(action, payload);
                SendRpcResponse(reqId, true, result, null);
            }
            catch (Exception ex)
            {
                SendRpcResponse(reqId, false, null, ex.Message);
            }
        }

        private async Task<object> DispatchActionAsync(string action, Dictionary<string, object> p)
        {
            if (action == "getBootstrap")
            {
                _core.ScanContent();
                UpdateContentVirtualHostMapping();
                return _core.GetBootstrapPayload();
            }
            if (action == "setTheme")
            {
                bool dark = p != null && p.ContainsKey("darkTheme") && Convert.ToBoolean(p["darkTheme"]);
                Dictionary<string, object> res = _core.SetTheme(dark);
                ApplyTitleBarTheme(dark);
                BackColor = dark ? Color.FromArgb(20, 20, 21) : Color.FromArgb(250, 250, 250);
                _webView.DefaultBackgroundColor = BackColor;
                return res;
            }
            if (action == "setLanguage")
            {
                string code = p != null && p.ContainsKey("language") && p["language"] != null ? p["language"].ToString() : "en";
                Dictionary<string, object> res = _core.SetLanguage(code);
                Text = "AC LAN Launcher v" + LauncherCore.AppVersion;
                return res;
            }
            if (action == "copyText")
            {
                string txt = p != null && p.ContainsKey("text") && p["text"] != null ? p["text"].ToString() : "";
                if (!string.IsNullOrEmpty(txt)) Clipboard.SetText(txt);
                return true;
            }
            if (action == "launchSinglePlayer")
            {
                _core.LaunchSinglePlayer(p);
                return true;
            }
            if (action == "launchSteam")
            {
                _core.LaunchSteam();
                return true;
            }
            if (action == "launchOriginal")
            {
                _core.LaunchOriginalLauncher();
                return true;
            }
            if (action == "closeGame")
            {
                _core.CloseRunningGame();
                return true;
            }
            if (action == "openExternalUrl")
            {
                string url = p != null && p.ContainsKey("url") && p["url"] != null ? p["url"].ToString() : "";
                if (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                {
                    Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                }
                return true;
            }
            if (action == "openFolder")
            {
                string path = p != null && p.ContainsKey("path") && p["path"] != null ? p["path"].ToString() : "";
                if (!string.IsNullOrEmpty(path) && Directory.Exists(path))
                {
                    Process.Start(new ProcessStartInfo("explorer.exe", "\"" + path + "\"") { UseShellExecute = true });
                }
                return true;
            }
            if (action == "pickAndInspectArchive")
            {
                using (OpenFileDialog ofd = new OpenFileDialog())
                {
                    ofd.Title = I18n.T("mods.ofd_title");
                    ofd.Filter = "Archives (*.zip;*.7z;*.rar)|*.zip;*.7z;*.rar|All Files (*.*)|*.*";
                    if (ofd.ShowDialog(this) != DialogResult.OK) return null;
                    string chosen = ofd.FileName;
                    return await Task.Run(delegate() { return _core.InspectArchive(chosen); });
                }
            }
            if (action == "commitInstallArchive")
            {
                string archivePath = p != null && p.ContainsKey("archivePath") && p["archivePath"] != null ? p["archivePath"].ToString() : "";
                string kind = p != null && p.ContainsKey("detectedKind") && p["detectedKind"] != null ? p["detectedKind"].ToString() : "mods";
                string msg = await Task.Run(delegate() { return _core.CommitInstallArchive(archivePath, kind); });
                Dictionary<string, object> res = new Dictionary<string, object>();
                res["message"] = msg;
                return res;
            }
            if (action == "deleteMods")
            {
                List<string> paths = ExtractStringList(p, "folderPaths");
                await Task.Run(delegate() { _core.DeleteMods(paths); });
                return true;
            }
            if (action == "exportModsZip")
            {
                List<string> paths = ExtractStringList(p, "folderPaths");
                using (SaveFileDialog sfd = new SaveFileDialog())
                {
                    sfd.Filter = "ZIP Archive (*.zip)|*.zip";
                    sfd.FileName = "AC_Mods_Pack.zip";
                    if (sfd.ShowDialog(this) != DialogResult.OK) return new Dictionary<string, object>();
                    string savePath = sfd.FileName;
                    await Task.Run(delegate() { _core.ExportModsZip(paths, savePath); });
                    Dictionary<string, object> res = new Dictionary<string, object>();
                    res["path"] = savePath;
                    return res;
                }
            }
            if (action == "refreshRooms")
            {
                _core.RequestLanRefresh();
                return _core.GetLanRoomsPayload();
            }
            if (action == "probeRoom")
            {
                string ip = p != null && p.ContainsKey("ip") && p["ip"] != null ? p["ip"].ToString() : "127.0.0.1";
                int httpPort = p != null && p.ContainsKey("httpPort") && p["httpPort"] != null ? Convert.ToInt32(p["httpPort"]) : 8081;
                return await Task.Run(delegate() { return _core.ProbeRoom(ip, httpPort); });
            }
            if (action == "joinServer")
            {
                _core.JoinServer(p);
                return true;
            }
            if (action == "startServer")
            {
                return _core.StartServer(p);
            }
            if (action == "stopServer")
            {
                return _core.StopServer();
            }
            if (action == "joinOwnServer")
            {
                string carId = p != null && p.ContainsKey("carId") && p["carId"] != null ? p["carId"].ToString() : "";
                bool autoShifter = p != null && p.ContainsKey("autoShifter") && Convert.ToBoolean(p["autoShifter"]);
                _core.JoinOwnServer(carId, autoShifter);
                return true;
            }
            if (action == "getAiStatus")
            {
                return _core.GetAiStatusPayload();
            }
            if (action == "scanDownloadsAssettoServer")
            {
                string found = _core.FindRecentDownload(new string[] { "*AssettoServer*.zip", "*assetto-server*.zip", "*AssettoServer*.7z" });
                if (string.IsNullOrEmpty(found)) throw new FileNotFoundException("No AssettoServer archive found in Downloads.");
                string msg = await Task.Run(delegate() { return _core.ImportAssettoServerFromPath(found); });
                Dictionary<string, object> res = new Dictionary<string, object>();
                res["message"] = msg;
                res["aiStatus"] = _core.GetAiStatusPayload();
                return res;
            }
            if (action == "importAssettoServerFile")
            {
                using (OpenFileDialog ofd = new OpenFileDialog())
                {
                    ofd.Filter = "AssettoServer (*.zip;*.7z;AssettoServer.exe)|*.zip;*.7z;AssettoServer.exe|All Files (*.*)|*.*";
                    if (ofd.ShowDialog(this) != DialogResult.OK) return new Dictionary<string, object>();
                    string chosen = ofd.FileName;
                    string msg = await Task.Run(delegate() { return _core.ImportAssettoServerFromPath(chosen); });
                    Dictionary<string, object> res = new Dictionary<string, object>();
                    res["message"] = msg;
                    res["aiStatus"] = _core.GetAiStatusPayload();
                    return res;
                }
            }
            if (action == "scanDownloadsCsp")
            {
                string found = _core.FindRecentDownload(new string[] { "*lights-patch*.zip", "*csp*.zip", "*shaders-patch*.zip" });
                if (string.IsNullOrEmpty(found)) throw new FileNotFoundException("No CSP archive found in Downloads.");
                string msg = await Task.Run(delegate() { return _core.CommitInstallArchive(found, "csp"); });
                Dictionary<string, object> res = new Dictionary<string, object>();
                res["message"] = msg;
                res["aiStatus"] = _core.GetAiStatusPayload();
                return res;
            }
            if (action == "importCspFile")
            {
                using (OpenFileDialog ofd = new OpenFileDialog())
                {
                    ofd.Filter = "CSP Archive (*.zip;*.7z)|*.zip;*.7z|All Files (*.*)|*.*";
                    if (ofd.ShowDialog(this) != DialogResult.OK) return new Dictionary<string, object>();
                    string chosen = ofd.FileName;
                    string msg = await Task.Run(delegate() { return _core.CommitInstallArchive(chosen, "csp"); });
                    Dictionary<string, object> res = new Dictionary<string, object>();
                    res["message"] = msg;
                    res["aiStatus"] = _core.GetAiStatusPayload();
                    return res;
                }
            }
            if (action == "browseAcPath")
            {
                using (FolderBrowserDialog fbd = new FolderBrowserDialog())
                {
                    fbd.SelectedPath = _core.Config.AcPath ?? "";
                    Dictionary<string, object> res = new Dictionary<string, object>();
                    res["path"] = fbd.ShowDialog(this) == DialogResult.OK ? fbd.SelectedPath : null;
                    return res;
                }
            }
            if (action == "autoDetectAcPath")
            {
                string pth = _core.DetectAssettoCorsaPath();
                Dictionary<string, object> res = new Dictionary<string, object>();
                res["path"] = string.IsNullOrEmpty(pth) ? null : pth;
                return res;
            }
            if (action == "browseAssettoServerPath")
            {
                using (OpenFileDialog ofd = new OpenFileDialog())
                {
                    ofd.Filter = "AssettoServer.exe|AssettoServer.exe|Executable (*.exe)|*.exe";
                    Dictionary<string, object> res = new Dictionary<string, object>();
                    res["path"] = ofd.ShowDialog(this) == DialogResult.OK ? ofd.FileName : null;
                    return res;
                }
            }
            if (action == "saveSettings")
            {
                _core.SaveSettings(p);
                UpdateContentVirtualHostMapping();
                return true;
            }
            if (action == "restoreDefaults")
            {
                _core.RestoreDefaults();
                UpdateContentVirtualHostMapping();
                ApplyTitleBarTheme(_core.Config.DarkTheme);
                return true;
            }
            if (action == "addFirewallRules")
            {
                _core.AddFirewallRules();
                return true;
            }
            if (action == "getDiagnostics")
            {
                return _core.GetDiagnosticsText();
            }

            throw new NotSupportedException("Unknown action: " + action);
        }

        private static List<string> ExtractStringList(Dictionary<string, object> p, string key)
        {
            List<string> list = new List<string>();
            if (p == null || !p.ContainsKey(key) || p[key] == null) return list;
            object[] arr = p[key] as object[];
            if (arr != null)
            {
                for (int i = 0; i < arr.Length; i++) if (arr[i] != null) list.Add(arr[i].ToString());
                return list;
            }
            System.Collections.ArrayList al = p[key] as System.Collections.ArrayList;
            if (al != null)
            {
                for (int i = 0; i < al.Count; i++) if (al[i] != null) list.Add(al[i].ToString());
            }
            return list;
        }

        private void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            if (_pollTimer != null) _pollTimer.Stop();
            _core.Dispose();
        }
    }
}
