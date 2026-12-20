using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace ACLanLauncher
{
    public class LauncherCore : IDisposable
    {
        public const string AppVersion = "3.0.0";
        private const int DiscoveryPort = 45678;

        private readonly AppConfig _config = new AppConfig();
        private readonly List<CarInfo> _cars = new List<CarInfo>();
        private readonly List<TrackInfo> _tracks = new List<TrackInfo>();
        private readonly List<InstalledModEntry> _mods = new List<InstalledModEntry>();
        private readonly Dictionary<string, LanRoomInfo> _rooms = new Dictionary<string, LanRoomInfo>(StringComparer.OrdinalIgnoreCase);
        private readonly object _roomsLock = new object();

        private Process _serverProcess = null;
        private LanRoomInfo _currentHostRoom = null;
        private string _currentHostPassword = "";
        private string[] _currentHostCars = new string[0];

        private UdpClient _listenerUdp = null;
        private Thread _listenerThread = null;
        private System.Threading.Timer _beaconTimer = null;
        private volatile bool _disposed = false;

        public event Action<string> ServerLogReceived;
        public event Action<Dictionary<string, object>> ServerStateChanged;
        public event Action<List<Dictionary<string, object>>> LanRoomsChanged;

        public AppConfig Config { get { return _config; } }

        public LauncherCore()
        {
            LoadConfig();
            I18n.SetLanguage(string.IsNullOrEmpty(_config.Language) ? I18n.DetectSystemLanguage() : _config.Language);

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
                string managed = GetDefaultManagedAssettoServerExe();
                if (File.Exists(managed))
                {
                    _config.AssettoServerPath = managed;
                    SaveConfig();
                }
            }

            ScanContent();
            StartLanListener();
        }

        // ============================================================
        // Configuration (compatible with v2.4.0 config.ini)
        // ============================================================
        private string GetConfigFilePath()
        {
            string localDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ACLanLauncher");
            string localCfg = Path.Combine(localDir, "config.ini");
            string appCfg = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "config.ini");
            if (File.Exists(appCfg) && !File.Exists(localCfg)) return appCfg;
            try { if (!Directory.Exists(localDir)) Directory.CreateDirectory(localDir); }
            catch { }
            return localCfg;
        }

        public void LoadConfig()
        {
            _config.ResetToDefaults();
            string path = GetConfigFilePath();
            if (!File.Exists(path)) return;
            try
            {
                string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].Trim();
                    if (string.IsNullOrEmpty(line) || line.StartsWith("#") || line.StartsWith(";")) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = line.Substring(0, eq).Trim();
                    string v = line.Substring(eq + 1).Trim();
                    int n;
                    if (k == "AcPath") _config.AcPath = v;
                    else if (k == "PlayerName") _config.PlayerName = v;
                    else if (k == "TeamName") _config.TeamName = v;
                    else if (k == "SteamGuid") _config.SteamGuid = v;
                    else if (k == "DefaultPort" && int.TryParse(v, out n)) _config.DefaultPort = n;
                    else if (k == "DefaultHttpPort" && int.TryParse(v, out n)) _config.DefaultHttpPort = n;
                    else if (k == "AssettoServerPath") _config.AssettoServerPath = v;
                    else if (k == "ConfirmBeforeHost") _config.ConfirmBeforeHost = (v == "1" || string.Equals(v, "true", StringComparison.OrdinalIgnoreCase));
                    else if (k == "ConfirmBeforeInstallMod") _config.ConfirmBeforeInstallMod = (v == "1" || string.Equals(v, "true", StringComparison.OrdinalIgnoreCase));
                    else if (k == "DarkTheme") _config.DarkTheme = (v == "1" || string.Equals(v, "true", StringComparison.OrdinalIgnoreCase));
                    else if (k == "Language") _config.Language = v;
                }
            }
            catch { }
        }

        public void SaveConfig()
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("AcPath=" + (_config.AcPath ?? ""));
                sb.AppendLine("PlayerName=" + (_config.PlayerName ?? Environment.UserName));
                sb.AppendLine("TeamName=" + (_config.TeamName ?? "LAN Racing"));
                sb.AppendLine("SteamGuid=" + (_config.SteamGuid ?? ""));
                sb.AppendLine("DefaultPort=" + _config.DefaultPort);
                sb.AppendLine("DefaultHttpPort=" + _config.DefaultHttpPort);
                sb.AppendLine("AssettoServerPath=" + (_config.AssettoServerPath ?? ""));
                sb.AppendLine("ConfirmBeforeHost=" + (_config.ConfirmBeforeHost ? "1" : "0"));
                sb.AppendLine("ConfirmBeforeInstallMod=" + (_config.ConfirmBeforeInstallMod ? "1" : "0"));
                sb.AppendLine("DarkTheme=" + (_config.DarkTheme ? "1" : "0"));
                sb.AppendLine("Language=" + (_config.Language ?? ""));
                File.WriteAllText(GetConfigFilePath(), sb.ToString(), new UTF8Encoding(false));
            }
            catch { }
        }

        public bool IsAcValid()
        {
            return !string.IsNullOrEmpty(_config.AcPath) && File.Exists(Path.Combine(_config.AcPath, "acs.exe"));
        }

        public string DetectAssettoCorsaPath()
        {
            List<string> candidates = new List<string>();
            try
            {
                string[] regPaths = new string[] {
                    @"SOFTWARE\Valve\Steam",
                    @"SOFTWARE\WOW6432Node\Valve\Steam"
                };
                for (int i = 0; i < regPaths.Length; i++)
                {
                    using (RegistryKey rk = Registry.LocalMachine.OpenSubKey(regPaths[i]))
                    {
                        if (rk != null)
                        {
                            object val = rk.GetValue("InstallPath");
                            if (val != null) candidates.Add(val.ToString());
                        }
                    }
                    using (RegistryKey rk = Registry.CurrentUser.OpenSubKey(regPaths[i]))
                    {
                        if (rk != null)
                        {
                            object val = rk.GetValue("SteamPath");
                            if (val != null) candidates.Add(val.ToString().Replace('/', '\\'));
                        }
                    }
                }
            }
            catch { }

            string[] commonSteam = new string[] {
                @"C:\Program Files (x86)\Steam",
                @"C:\Program Files\Steam",
                @"D:\Steam",
                @"D:\SteamLibrary",
                @"E:\Steam",
                @"E:\SteamLibrary",
                @"F:\SteamLibrary"
            };
            for (int i = 0; i < commonSteam.Length; i++) candidates.Add(commonSteam[i]);

            List<string> steamLibs = new List<string>();
            for (int i = 0; i < candidates.Count; i++)
            {
                string root = candidates[i];
                if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) continue;
                steamLibs.Add(root);
                string vdf = Path.Combine(root, @"steamapps\libraryfolders.vdf");
                if (File.Exists(vdf))
                {
                    try
                    {
                        string content = File.ReadAllText(vdf, Encoding.UTF8);
                        MatchCollection mc = Regex.Matches(content, "\"path\"\\s+\"([^\"]+)\"", RegexOptions.IgnoreCase);
                        for (int m = 0; m < mc.Count; m++)
                        {
                            string libPath = mc[m].Groups[1].Value.Replace("\\\\", "\\");
                            if (Directory.Exists(libPath)) steamLibs.Add(libPath);
                        }
                    }
                    catch { }
                }
            }

            for (int i = 0; i < steamLibs.Count; i++)
            {
                string acDir = Path.Combine(steamLibs[i], @"steamapps\common\assettocorsa");
                if (File.Exists(Path.Combine(acDir, "acs.exe"))) return acDir;
            }
            return "";
        }

        private string DetectOrGenerateSteamGuid()
        {
            try
            {
                using (RegistryKey rk = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam\ActiveProcess"))
                {
                    if (rk != null)
                    {
                        object v = rk.GetValue("ActiveUser");
                        if (v != null)
                        {
                            long activeId = Convert.ToInt64(v);
                            if (activeId > 0) return (76561197960265728L + activeId).ToString(CultureInfo.InvariantCulture);
                        }
                    }
                }
            }
            catch { }
            int hash = Math.Abs((Environment.MachineName + "_" + Environment.UserName).GetHashCode());
            return (76561198000000000L + (long)hash).ToString(CultureInfo.InvariantCulture);
        }

        // ============================================================
        // Content Scanning (Cars, Tracks, Skins, Preview URLs, MODs)
        // ============================================================
        public void ScanContent()
        {
            _cars.Clear();
            _tracks.Clear();
            _mods.Clear();

            if (!IsAcValid()) return;
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = 32 * 1024 * 1024;

            ScanCars(serializer);
            ScanTracks(serializer);
            RebuildModsList();
        }

        private void ScanCars(JavaScriptSerializer serializer)
        {
            string carsRoot = Path.Combine(_config.AcPath, @"content\cars");
            if (!Directory.Exists(carsRoot)) return;

            string[] dirs = Directory.GetDirectories(carsRoot);
            for (int i = 0; i < dirs.Length; i++)
            {
                string dir = dirs[i];
                string id = Path.GetFileName(dir);
                CarInfo car = new CarInfo();
                car.Id = id;
                car.FolderPath = dir;

                string uiJson = Path.Combine(dir, @"ui\ui_car.json");
                if (File.Exists(uiJson))
                {
                    try
                    {
                        string raw = File.ReadAllText(uiJson, Encoding.UTF8);
                        Dictionary<string, object> obj = serializer.Deserialize<Dictionary<string, object>>(raw);
                        if (obj != null)
                        {
                            if (obj.ContainsKey("name") && obj["name"] != null) car.Name = obj["name"].ToString().Trim();
                            if (obj.ContainsKey("brand") && obj["brand"] != null) car.Brand = obj["brand"].ToString().Trim();
                            if (obj.ContainsKey("author") && obj["author"] != null) car.Author = obj["author"].ToString().Trim();
                        }
                    }
                    catch { }
                }
                if (string.IsNullOrEmpty(car.Name)) car.Name = id;
                car.Origin = ContentClassifier.ClassifyCar(car.Id, car.Author);

                string skinsDir = Path.Combine(dir, "skins");
                if (Directory.Exists(skinsDir))
                {
                    try
                    {
                        string[] sDirs = Directory.GetDirectories(skinsDir);
                        Array.Sort(sDirs, StringComparer.OrdinalIgnoreCase);
                        for (int s = 0; s < sDirs.Length; s++)
                        {
                            car.Skins.Add(Path.GetFileName(sDirs[s]));
                        }
                    }
                    catch { }
                }
                _cars.Add(car);
            }
            _cars.Sort(delegate(CarInfo a, CarInfo b) { return string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase); });
        }

        private void ScanTracks(JavaScriptSerializer serializer)
        {
            string tracksRoot = Path.Combine(_config.AcPath, @"content\tracks");
            if (!Directory.Exists(tracksRoot)) return;

            string[] dirs = Directory.GetDirectories(tracksRoot);
            for (int i = 0; i < dirs.Length; i++)
            {
                string dir = dirs[i];
                string id = Path.GetFileName(dir);
                string uiDir = Path.Combine(dir, "ui");
                bool foundSub = false;

                if (Directory.Exists(uiDir))
                {
                    string[] subDirs = Directory.GetDirectories(uiDir);
                    for (int s = 0; s < subDirs.Length; s++)
                    {
                        string subUiJson = Path.Combine(subDirs[s], "ui_track.json");
                        if (File.Exists(subUiJson))
                        {
                            foundSub = true;
                            string cfgName = Path.GetFileName(subDirs[s]);
                            string author;
                            string name = ReadTrackMeta(subUiJson, id + " - " + cfgName, serializer, out author);
                            TrackInfo t = new TrackInfo();
                            t.Id = id;
                            t.Config = cfgName;
                            t.Name = name;
                            t.Author = author;
                            t.FolderPath = dir;
                            t.Origin = ContentClassifier.ClassifyTrack(id, author);
                            _tracks.Add(t);
                        }
                    }
                }

                if (!foundSub)
                {
                    string rootUiJson = Path.Combine(uiDir, "ui_track.json");
                    string author;
                    string name = ReadTrackMeta(rootUiJson, id, serializer, out author);
                    TrackInfo t = new TrackInfo();
                    t.Id = id;
                    t.Config = "";
                    t.Name = name;
                    t.Author = author;
                    t.FolderPath = dir;
                    t.Origin = ContentClassifier.ClassifyTrack(id, author);
                    _tracks.Add(t);
                }
            }
            _tracks.Sort(delegate(TrackInfo a, TrackInfo b) { return string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase); });
        }

        private string ReadTrackMeta(string jsonPath, string fallback, JavaScriptSerializer serializer, out string author)
        {
            author = "";
            if (!File.Exists(jsonPath)) return fallback;
            try
            {
                string raw = File.ReadAllText(jsonPath, Encoding.UTF8);
                Dictionary<string, object> obj = serializer.Deserialize<Dictionary<string, object>>(raw);
                if (obj != null)
                {
                    if (obj.ContainsKey("author") && obj["author"] != null) author = obj["author"].ToString().Trim();
                    if (obj.ContainsKey("name") && obj["name"] != null && !string.IsNullOrWhiteSpace(obj["name"].ToString()))
                    {
                        return obj["name"].ToString().Trim();
                    }
                }
            }
            catch { }
            return fallback;
        }

        private void RebuildModsList()
        {
            _mods.Clear();
            string carLbl = I18n.T("mods.type_car");
            string trackLbl = I18n.T("mods.type_track");
            string unknownLbl = I18n.T("common.unknown");

            for (int i = 0; i < _cars.Count; i++)
            {
                CarInfo c = _cars[i];
                if (c.Origin == ContentOrigin.UserMod)
                {
                    InstalledModEntry e = new InstalledModEntry();
                    e.IsCar = true;
                    e.Kind = carLbl;
                    e.Id = c.Id;
                    e.Name = c.DisplayName;
                    e.Author = string.IsNullOrEmpty(c.Author) ? unknownLbl : c.Author;
                    e.FolderPath = c.FolderPath;
                    _mods.Add(e);
                }
            }

            HashSet<string> seenTracks = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < _tracks.Count; i++)
            {
                TrackInfo tr = _tracks[i];
                if (tr.Origin == ContentOrigin.UserMod && !seenTracks.Contains(tr.Id))
                {
                    seenTracks.Add(tr.Id);
                    InstalledModEntry e = new InstalledModEntry();
                    e.IsCar = false;
                    e.Kind = trackLbl;
                    e.Id = tr.Id;
                    e.Name = tr.DisplayName;
                    e.Author = string.IsNullOrEmpty(tr.Author) ? unknownLbl : tr.Author;
                    e.FolderPath = tr.FolderPath;
                    _mods.Add(e);
                }
            }
        }

        private string ResolveCarPreviewRelUrl(CarInfo car)
        {
            if (car.Skins.Count > 0)
            {
                string p = Path.Combine(car.FolderPath, @"skins\" + car.Skins[0] + @"\preview.jpg");
                if (File.Exists(p)) return "cars/" + car.Id + "/skins/" + car.Skins[0] + "/preview.jpg";
            }
            return "";
        }

        private string ResolveTrackPreviewRelUrl(TrackInfo tr)
        {
            if (!string.IsNullOrEmpty(tr.Config))
            {
                string sub = Path.Combine(tr.FolderPath, @"ui\" + tr.Config + @"\preview.png");
                if (File.Exists(sub)) return "tracks/" + tr.Id + "/ui/" + tr.Config + "/preview.png";
            }
            string root = Path.Combine(tr.FolderPath, @"ui\preview.png");
            if (File.Exists(root)) return "tracks/" + tr.Id + "/ui/preview.png";
            return "";
        }

        public bool HasTrackAiSpline(TrackInfo track)
        {
            if (track == null || string.IsNullOrEmpty(track.FolderPath)) return false;
            if (!string.IsNullOrEmpty(track.Config))
            {
                string cfgAi = Path.Combine(track.FolderPath, Path.Combine(track.Config, @"ai\fast_lane.ai"));
                if (File.Exists(cfgAi)) return true;
            }
            return File.Exists(Path.Combine(track.FolderPath, @"ai\fast_lane.ai"));
        }

        // ============================================================
        // Bootstrap Payload Serialization
        // ============================================================
        public Dictionary<string, object> GetBootstrapPayload()
        {
            Dictionary<string, object> root = new Dictionary<string, object>();
            root["version"] = AppVersion;
            root["acValid"] = IsAcValid();
            root["localIp"] = GetPrimaryLocalIp();
            root["gameRunning"] = IsGameProcessRunning();
            root["config"] = SerializeConfig();
            root["serverState"] = GetServerStatePayload();
            root["aiStatus"] = GetAiStatusPayload();
            root["currentLanguage"] = I18n.CurrentLanguage;
            root["i18n"] = BuildMergedI18nTable(I18n.CurrentLanguage);

            List<Dictionary<string, object>> langs = new List<Dictionary<string, object>>();
            IList<LanguageOption> supported = I18n.SupportedLanguages;
            for (int i = 0; i < supported.Count; i++)
            {
                Dictionary<string, object> lo = new Dictionary<string, object>();
                lo["code"] = supported[i].Code;
                lo["nativeName"] = supported[i].NativeName;
                lo["uiFontName"] = supported[i].UiFontName;
                langs.Add(lo);
            }
            root["languages"] = langs;

            List<Dictionary<string, object>> carList = new List<Dictionary<string, object>>();
            for (int i = 0; i < _cars.Count; i++)
            {
                CarInfo c = _cars[i];
                Dictionary<string, object> item = new Dictionary<string, object>();
                item["id"] = c.Id;
                item["name"] = c.Name;
                item["displayName"] = c.DisplayName;
                item["brand"] = c.Brand ?? "";
                item["author"] = c.Author ?? "";
                item["origin"] = (int)c.Origin;
                item["skins"] = c.Skins;
                item["folderPath"] = c.FolderPath;
                item["previewRelUrl"] = ResolveCarPreviewRelUrl(c);
                carList.Add(item);
            }
            root["cars"] = carList;

            List<Dictionary<string, object>> trackList = new List<Dictionary<string, object>>();
            for (int i = 0; i < _tracks.Count; i++)
            {
                TrackInfo tr = _tracks[i];
                Dictionary<string, object> item = new Dictionary<string, object>();
                item["id"] = tr.Id;
                item["config"] = tr.Config ?? "";
                item["fullKey"] = tr.FullKey;
                item["name"] = tr.Name;
                item["displayName"] = tr.DisplayName;
                item["author"] = tr.Author ?? "";
                item["origin"] = (int)tr.Origin;
                item["hasAiSpline"] = HasTrackAiSpline(tr);
                item["folderPath"] = tr.FolderPath;
                item["previewRelUrl"] = ResolveTrackPreviewRelUrl(tr);
                trackList.Add(item);
            }
            root["tracks"] = trackList;

            List<Dictionary<string, object>> modList = new List<Dictionary<string, object>>();
            for (int i = 0; i < _mods.Count; i++)
            {
                InstalledModEntry m = _mods[i];
                Dictionary<string, object> item = new Dictionary<string, object>();
                item["isCar"] = m.IsCar;
                item["kind"] = m.Kind;
                item["id"] = m.Id;
                item["name"] = m.Name;
                item["author"] = m.Author;
                item["folderPath"] = m.FolderPath;
                modList.Add(item);
            }
            root["mods"] = modList;
            root["rooms"] = GetLanRoomsPayload();
            return root;
        }

        private Dictionary<string, object> SerializeConfig()
        {
            Dictionary<string, object> c = new Dictionary<string, object>();
            c["acPath"] = _config.AcPath ?? "";
            c["playerName"] = _config.PlayerName ?? Environment.UserName;
            c["teamName"] = _config.TeamName ?? "LAN Racing";
            c["steamGuid"] = _config.SteamGuid ?? "";
            c["defaultPort"] = _config.DefaultPort;
            c["defaultHttpPort"] = _config.DefaultHttpPort;
            c["assettoServerPath"] = _config.AssettoServerPath ?? "";
            c["confirmBeforeHost"] = _config.ConfirmBeforeHost;
            c["confirmBeforeInstallMod"] = _config.ConfirmBeforeInstallMod;
            c["darkTheme"] = _config.DarkTheme;
            c["language"] = I18n.CurrentLanguage;
            return c;
        }

        public Dictionary<string, string> BuildMergedI18nTable(string langCode)
        {
            Dictionary<string, string> merged = new Dictionary<string, string>(StringComparer.Ordinal);
            Dictionary<string, string> enTbl = I18n.GetTable("en");
            if (enTbl != null)
            {
                foreach (KeyValuePair<string, string> kv in enTbl) merged[kv.Key] = kv.Value;
            }
            Dictionary<string, string> target = I18n.GetTable(langCode);
            if (target != null)
            {
                foreach (KeyValuePair<string, string> kv in target) merged[kv.Key] = kv.Value;
            }
            return merged;
        }

        public Dictionary<string, object> SetTheme(bool darkTheme)
        {
            _config.DarkTheme = darkTheme;
            SaveConfig();
            Dictionary<string, object> res = new Dictionary<string, object>();
            res["darkTheme"] = _config.DarkTheme;
            return res;
        }

        public Dictionary<string, object> SetLanguage(string code)
        {
            I18n.SetLanguage(code);
            _config.Language = I18n.CurrentLanguage;
            SaveConfig();
            RebuildModsList();
            Dictionary<string, object> res = new Dictionary<string, object>();
            res["currentLanguage"] = I18n.CurrentLanguage;
            res["i18n"] = BuildMergedI18nTable(I18n.CurrentLanguage);
            return res;
        }

        public void SaveSettings(Dictionary<string, object> payload)
        {
            if (payload == null) return;
            _config.AcPath = GetStr(payload, "acPath", _config.AcPath).Trim();
            _config.AssettoServerPath = GetStr(payload, "assettoServerPath", _config.AssettoServerPath).Trim();
            _config.PlayerName = GetStr(payload, "playerName", _config.PlayerName).Trim();
            if (string.IsNullOrEmpty(_config.PlayerName)) _config.PlayerName = Environment.UserName;
            _config.TeamName = GetStr(payload, "teamName", _config.TeamName).Trim();
            _config.SteamGuid = GetStr(payload, "steamGuid", _config.SteamGuid).Trim();
            if (string.IsNullOrEmpty(_config.SteamGuid)) _config.SteamGuid = DetectOrGenerateSteamGuid();
            _config.DefaultPort = GetInt(payload, "defaultPort", _config.DefaultPort);
            _config.DefaultHttpPort = GetInt(payload, "defaultHttpPort", _config.DefaultHttpPort);
            _config.ConfirmBeforeHost = GetBool(payload, "confirmBeforeHost", _config.ConfirmBeforeHost);
            _config.ConfirmBeforeInstallMod = GetBool(payload, "confirmBeforeInstallMod", _config.ConfirmBeforeInstallMod);
            SaveConfig();
            ScanContent();
        }

        public void RestoreDefaults()
        {
            _config.ResetToDefaults();
            _config.AcPath = DetectAssettoCorsaPath();
            _config.SteamGuid = DetectOrGenerateSteamGuid();
            string managed = GetDefaultManagedAssettoServerExe();
            if (File.Exists(managed)) _config.AssettoServerPath = managed;
            I18n.SetLanguage(I18n.DetectSystemLanguage());
            _config.Language = I18n.CurrentLanguage;
            SaveConfig();
            ScanContent();
        }

        // ============================================================
        // Single-Player Launch & Game Process Control
        // ============================================================
        public void LaunchSinglePlayer(Dictionary<string, object> p)
        {
            if (!IsAcValid()) throw new InvalidOperationException(I18n.T("status.not_found"));

            string carId = GetStr(p, "carId", "");
            string skin = GetStr(p, "skin", "");
            string trackId = GetStr(p, "trackId", "");
            string trackConfig = GetStr(p, "trackConfig", "");
            CarInfo car = _cars.FirstOrDefault(delegate(CarInfo c) { return string.Equals(c.Id, carId, StringComparison.OrdinalIgnoreCase); });
            if (car == null) throw new InvalidOperationException("Selected car not found.");

            int mode = GetInt(p, "mode", 1);
            int practiceMin = GetInt(p, "practiceMin", 15);
            int qualifyMin = GetInt(p, "qualifyMin", 10);
            int laps = GetInt(p, "raceLaps", 5);
            int aiCount = GetInt(p, "aiCount", 7);
            int aiLevel = GetInt(p, "aiLevel", 92);
            string weather = GetStr(p, "weather", "3_clear");
            int sunAngle = GetSunAngleFromIndex(GetInt(p, "timeIndex", 2));

            int absIdx = GetInt(p, "absIndex", 1);
            int tcIdx = GetInt(p, "tcIndex", 1);
            double tyreWear = GetInt(p, "tyreWear", 100) / 100.0;
            double fuelRate = GetInt(p, "fuelRate", 100) / 100.0;
            int damage = GetInt(p, "damage", 50);
            bool penalties = GetBool(p, "penalties", true);
            int tyresOut = GetInt(p, "tyresOut", 2);
            bool stability = GetBool(p, "stability", false);
            bool autoClutch = GetBool(p, "autoClutch", true);
            bool autoShifter = GetBool(p, "autoShifter", false);
            bool blankets = GetBool(p, "blankets", true);

            string cfgDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), @"Assetto Corsa\cfg");
            if (!Directory.Exists(cfgDir)) Directory.CreateDirectory(cfgDir);

            // assists.ini
            StringBuilder asb = new StringBuilder();
            asb.AppendLine("[ASSISTS]");
            asb.AppendLine("IDEAL_LINE=0");
            asb.AppendLine("AUTO_BLIP=1");
            asb.AppendLine("STABILITY_CONTROL=" + (stability ? "50" : "0"));
            asb.AppendLine("AUTO_BRAKE=0");
            asb.AppendLine("AUTO_SHIFTER=" + (autoShifter ? "1" : "0"));
            asb.AppendLine("ABS=" + absIdx);
            asb.AppendLine("TRACTION_CONTROL=" + tcIdx);
            asb.AppendLine("AUTO_CLUTCH=" + (autoClutch ? "1" : "0"));
            asb.AppendLine("VISUALDAMAGE=1");
            asb.AppendLine("DAMAGE=" + damage);
            asb.AppendLine("FUEL_RATE=" + fuelRate.ToString("0.00", CultureInfo.InvariantCulture));
            asb.AppendLine("TYRE_WEAR=" + tyreWear.ToString("0.00", CultureInfo.InvariantCulture));
            asb.AppendLine("TYRE_BLANKETS=" + (blankets ? "1" : "0"));
            asb.AppendLine("SLIPSTREAM=1");
            File.WriteAllText(Path.Combine(cfgDir, "assists.ini"), asb.ToString(), new UTF8Encoding(false));

            // race.ini
            bool hasAi = (mode == 2 || mode == 3 || mode == 4);
            int totalCars = hasAi ? (1 + aiCount) : 1;

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("[RACE]");
            sb.AppendLine("TRACK=" + trackId);
            sb.AppendLine("CONFIG_TRACK=" + trackConfig);
            sb.AppendLine("MODEL=" + car.Id);
            sb.AppendLine("CARS=" + totalCars);
            sb.AppendLine("AI_LEVEL=" + aiLevel);
            sb.AppendLine("FIXED_SETUP=0");
            sb.AppendLine("PENALTIES=" + (penalties ? "1" : "0"));
            sb.AppendLine("ALLOWED_TYRES_OUT=" + tyresOut);
            sb.AppendLine("DRIFT_MODE=0");
            sb.AppendLine("RACE_LAPS=" + laps);
            sb.AppendLine("JUMP_START_PENALTY=1");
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

            for (int i = 1; i < totalCars; i++)
            {
                string aiSkin = car.Skins.Count > 0 ? car.Skins[i % car.Skins.Count] : "";
                sb.AppendLine("[CAR_" + i + "]");
                sb.AppendLine("MODEL=" + car.Id);
                sb.AppendLine("SKIN=" + aiSkin);
                sb.AppendLine("DRIVER_NAME=AI Driver " + i);
                sb.AppendLine("AI_LEVEL=" + aiLevel);
                sb.AppendLine("AI_AGGRESSION=40");
                sb.AppendLine("NATIONALITY=ITA");
                sb.AppendLine("NATION_CODE=ITA");
                sb.AppendLine();
            }

            if (mode == 0)
            {
                sb.AppendLine("[SESSION_0]");
                sb.AppendLine("NAME=Hotlap");
                sb.AppendLine("DURATION_MINUTES=0");
                sb.AppendLine("SPAWN_SET=HOTLAP_START");
                sb.AppendLine("TYPE=4");
                sb.AppendLine("LAPS=0");
                sb.AppendLine("STARTING_POSITION=1");
            }
            else if (mode == 1)
            {
                sb.AppendLine("[SESSION_0]");
                sb.AppendLine("NAME=Practice");
                sb.AppendLine("DURATION_MINUTES=" + practiceMin);
                sb.AppendLine("SPAWN_SET=PIT");
                sb.AppendLine("TYPE=1");
                sb.AppendLine("LAPS=0");
                sb.AppendLine("STARTING_POSITION=1");
            }
            else if (mode == 2 || mode == 3)
            {
                sb.AppendLine("[SESSION_0]");
                sb.AppendLine("NAME=" + (mode == 2 ? "Sprint Race" : "Race"));
                sb.AppendLine("DURATION_MINUTES=0");
                sb.AppendLine("SPAWN_SET=START");
                sb.AppendLine("TYPE=3");
                sb.AppendLine("LAPS=" + laps);
                sb.AppendLine("STARTING_POSITION=" + totalCars);
            }
            else
            {
                int sessIdx = 0;
                if (practiceMin > 0)
                {
                    sb.AppendLine("[SESSION_" + sessIdx + "]");
                    sb.AppendLine("NAME=Practice");
                    sb.AppendLine("DURATION_MINUTES=" + practiceMin);
                    sb.AppendLine("SPAWN_SET=PIT");
                    sb.AppendLine("TYPE=1");
                    sb.AppendLine("LAPS=0");
                    sb.AppendLine();
                    sessIdx++;
                }
                if (qualifyMin > 0)
                {
                    sb.AppendLine("[SESSION_" + sessIdx + "]");
                    sb.AppendLine("NAME=Qualifying");
                    sb.AppendLine("DURATION_MINUTES=" + qualifyMin);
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

            File.WriteAllText(Path.Combine(cfgDir, "race.ini"), sb.ToString(), new UTF8Encoding(false));
            LaunchAcsExe();
        }

        public void LaunchSteam()
        {
            Process.Start(new ProcessStartInfo("steam://rungameid/244210") { UseShellExecute = true });
        }

        public void LaunchOriginalLauncher()
        {
            if (!IsAcValid()) throw new InvalidOperationException(I18n.T("status.not_found"));
            string orig = Path.Combine(_config.AcPath, "AssettoCorsa.exe");
            if (!File.Exists(orig)) throw new FileNotFoundException("AssettoCorsa.exe not found.");
            Process.Start(new ProcessStartInfo(orig) { WorkingDirectory = _config.AcPath, UseShellExecute = true });
        }

        private void EnsureSteamAppIdFile()
        {
            try
            {
                string appIdFile = Path.Combine(_config.AcPath, "steam_appid.txt");
                if (!File.Exists(appIdFile)) File.WriteAllText(appIdFile, "244210", Encoding.ASCII);
            }
            catch { }
        }

        private void LaunchAcsExe()
        {
            EnsureSteamAppIdFile();
            string acs = Path.Combine(_config.AcPath, "acs.exe");
            if (!File.Exists(acs)) throw new FileNotFoundException("acs.exe not found.");
            ProcessStartInfo psi = new ProcessStartInfo(acs);
            psi.WorkingDirectory = _config.AcPath;
            psi.UseShellExecute = true;
            Process.Start(psi);
        }

        public bool IsGameProcessRunning()
        {
            try { return Process.GetProcessesByName("acs").Length > 0; }
            catch { return false; }
        }

        public void CloseRunningGame()
        {
            try
            {
                Process[] procs = Process.GetProcessesByName("acs");
                for (int i = 0; i < procs.Length; i++)
                {
                    try { procs[i].Kill(); }
                    catch { }
                }
            }
            catch { }
        }

        // ============================================================
        // MOD / AssettoServer / CSP Archive Inspection & Installation
        // ============================================================
        public Dictionary<string, object> InspectArchive(string archivePath)
        {
            if (string.IsNullOrEmpty(archivePath) || !File.Exists(archivePath))
                throw new FileNotFoundException("Archive file not found.");

            string tempRoot = Path.Combine(Path.GetTempPath(), "ACInspect_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempRoot);
            try
            {
                ExtractArchiveToDirectory(archivePath, tempRoot);
                Dictionary<string, object> res = new Dictionary<string, object>();
                res["archivePath"] = archivePath;
                res["archiveName"] = Path.GetFileName(archivePath);
                List<Dictionary<string, object>> items = new List<Dictionary<string, object>>();

                if (!string.IsNullOrEmpty(FindFileRecursive(tempRoot, "AssettoServer.exe")))
                {
                    res["detectedKind"] = "assettoserver";
                    res["items"] = items;
                    return res;
                }
                if (!string.IsNullOrEmpty(FindFileRecursive(tempRoot, "dwrite.dll")))
                {
                    res["detectedKind"] = "csp";
                    res["items"] = items;
                    return res;
                }

                List<ModInstallItem> detected = DetectModItems(tempRoot);
                if (detected.Count > 0)
                {
                    res["detectedKind"] = "mods";
                    for (int i = 0; i < detected.Count; i++)
                    {
                        ModInstallItem it = detected[i];
                        Dictionary<string, object> d = new Dictionary<string, object>();
                        d["kind"] = it.Kind;
                        d["id"] = it.Id;
                        d["name"] = it.Name;
                        d["author"] = it.Author;
                        d["targetRelPath"] = it.TargetRelPath;
                        d["alreadyExists"] = it.AlreadyExists;
                        items.Add(d);
                    }
                    res["items"] = items;
                    return res;
                }

                res["detectedKind"] = "unknown";
                res["items"] = items;
                res["message"] = I18n.T("msg.archive_unrecognized_msg");
                return res;
            }
            finally
            {
                try { if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true); }
                catch { }
            }
        }

        public string CommitInstallArchive(string archivePath, string detectedKind)
        {
            if (string.IsNullOrEmpty(archivePath) || !File.Exists(archivePath))
                throw new FileNotFoundException("Archive file not found.");

            string tempRoot = Path.Combine(Path.GetTempPath(), "ACCommit_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempRoot);
            try
            {
                ExtractArchiveToDirectory(archivePath, tempRoot);

                if (detectedKind == "assettoserver")
                {
                    string exeFound = FindFileRecursive(tempRoot, "AssettoServer.exe");
                    if (string.IsNullOrEmpty(exeFound)) throw new InvalidOperationException("AssettoServer.exe not found in archive.");
                    string srcDir = Path.GetDirectoryName(exeFound);
                    string destDir = GetDefaultManagedAssettoServerDir();
                    CopyDirectoryRecursive(srcDir, destDir);
                    _config.AssettoServerPath = Path.Combine(destDir, "AssettoServer.exe");
                    SaveConfig();
                    return "AssettoServer installed to " + _config.AssettoServerPath;
                }

                if (!IsAcValid()) throw new InvalidOperationException(I18n.T("status.not_found"));

                if (detectedKind == "csp")
                {
                    string dwrite = FindFileRecursive(tempRoot, "dwrite.dll");
                    if (string.IsNullOrEmpty(dwrite)) throw new InvalidOperationException("dwrite.dll not found in archive.");
                    string srcDir = Path.GetDirectoryName(dwrite);
                    CopyDirectoryRecursive(srcDir, _config.AcPath);
                    return "Custom Shaders Patch (CSP) installed to Assetto Corsa directory.";
                }

                List<ModInstallItem> items = DetectModItems(tempRoot);
                if (items.Count == 0) throw new InvalidOperationException(I18n.T("msg.archive_unrecognized_msg"));
                for (int i = 0; i < items.Count; i++)
                {
                    string dest = Path.Combine(_config.AcPath, items[i].TargetRelPath);
                    CopyDirectoryRecursive(items[i].SourcePath, dest);
                }
                ScanContent();
                return I18n.F("msg.mod_install_ok_msg", items.Count);
            }
            finally
            {
                try { if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true); }
                catch { }
            }
        }

        public void DeleteMods(List<string> folderPaths)
        {
            if (folderPaths == null) return;
            for (int i = 0; i < folderPaths.Count; i++)
            {
                string dir = folderPaths[i];
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                {
                    Directory.Delete(dir, true);
                }
            }
            ScanContent();
        }

        public void ExportModsZip(List<string> folderPaths, string saveZipPath)
        {
            if (folderPaths == null || folderPaths.Count == 0) return;
            if (File.Exists(saveZipPath)) File.Delete(saveZipPath);

            using (ZipArchive zip = ZipFile.Open(saveZipPath, ZipArchiveMode.Create))
            {
                for (int i = 0; i < folderPaths.Count; i++)
                {
                    string dir = folderPaths[i];
                    if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) continue;
                    bool isCar = dir.IndexOf(@"\content\cars\", StringComparison.OrdinalIgnoreCase) >= 0;
                    string id = Path.GetFileName(dir);
                    string prefix = (isCar ? "content/cars/" : "content/tracks/") + id + "/";
                    string[] files = Directory.GetFiles(dir, "*", SearchOption.AllDirectories);
                    for (int f = 0; f < files.Length; f++)
                    {
                        string rel = files[f].Substring(dir.Length).TrimStart('\\', '/').Replace('\\', '/');
                        zip.CreateEntryFromFile(files[f], prefix + rel, CompressionLevel.Optimal);
                    }
                }
            }
        }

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
                if (string.IsNullOrEmpty(sevenZip)) throw new InvalidOperationException(I18n.T("msg.7z_missing"));
                ProcessStartInfo psi = new ProcessStartInfo(sevenZip, string.Format("x \"{0}\" -o\"{1}\" -y", archivePath, destDir));
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                Process p = Process.Start(psi);
                p.WaitForExit();
                if (p.ExitCode != 0) throw new Exception("7-Zip exit code: " + p.ExitCode);
            }
        }

        private string Find7ZipExecutable()
        {
            string[] candidates = new string[] {
                @"C:\Program Files\7-Zip\7z.exe",
                @"C:\Program Files (x86)\7-Zip\7z.exe"
            };
            for (int i = 0; i < candidates.Length; i++)
            {
                if (File.Exists(candidates[i])) return candidates[i];
            }
            return "";
        }

        private string FindFileRecursive(string root, string fileName)
        {
            try
            {
                string[] found = Directory.GetFiles(root, fileName, SearchOption.AllDirectories);
                if (found.Length > 0) return found[0];
            }
            catch { }
            return "";
        }

        private List<ModInstallItem> DetectModItems(string stagingRoot)
        {
            List<ModInstallItem> results = new List<ModInstallItem>();
            HashSet<string> added = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string carKind = I18n.T("mods.type_car");
            string trackKind = I18n.T("mods.type_track");

            string[] carJsons = Directory.GetFiles(stagingRoot, "ui_car.json", SearchOption.AllDirectories);
            for (int i = 0; i < carJsons.Length; i++)
            {
                string uiDir = Path.GetDirectoryName(carJsons[i]);
                if (!string.Equals(Path.GetFileName(uiDir), "ui", StringComparison.OrdinalIgnoreCase)) continue;
                string carDir = Path.GetDirectoryName(uiDir);
                string id = Path.GetFileName(carDir);
                string rel = @"content\cars\" + id;
                if (added.Contains(rel)) continue;
                added.Add(rel);

                ModInstallItem it = new ModInstallItem();
                it.Kind = carKind;
                it.Id = id;
                it.Name = id;
                it.Author = "";
                it.SourcePath = carDir;
                it.TargetRelPath = rel;
                it.AlreadyExists = IsAcValid() && Directory.Exists(Path.Combine(_config.AcPath, rel));
                results.Add(it);
            }

            string[] trackJsons = Directory.GetFiles(stagingRoot, "ui_track.json", SearchOption.AllDirectories);
            for (int i = 0; i < trackJsons.Length; i++)
            {
                string p1 = Path.GetDirectoryName(trackJsons[i]);
                string trackDir;
                if (string.Equals(Path.GetFileName(p1), "ui", StringComparison.OrdinalIgnoreCase))
                {
                    trackDir = Path.GetDirectoryName(p1);
                }
                else
                {
                    string p2 = Path.GetDirectoryName(p1);
                    if (p2 != null && string.Equals(Path.GetFileName(p2), "ui", StringComparison.OrdinalIgnoreCase))
                        trackDir = Path.GetDirectoryName(p2);
                    else
                        continue;
                }
                string id = Path.GetFileName(trackDir);
                string rel = @"content\tracks\" + id;
                if (added.Contains(rel)) continue;
                added.Add(rel);

                ModInstallItem it = new ModInstallItem();
                it.Kind = trackKind;
                it.Id = id;
                it.Name = id;
                it.Author = "";
                it.SourcePath = trackDir;
                it.TargetRelPath = rel;
                it.AlreadyExists = IsAcValid() && Directory.Exists(Path.Combine(_config.AcPath, rel));
                results.Add(it);
            }

            return results;
        }

        private void CopyDirectoryRecursive(string sourceDir, string targetDir)
        {
            if (!Directory.Exists(targetDir)) Directory.CreateDirectory(targetDir);
            string[] files = Directory.GetFiles(sourceDir);
            for (int i = 0; i < files.Length; i++)
            {
                string dest = Path.Combine(targetDir, Path.GetFileName(files[i]));
                File.Copy(files[i], dest, true);
            }
            string[] dirs = Directory.GetDirectories(sourceDir);
            for (int i = 0; i < dirs.Length; i++)
            {
                CopyDirectoryRecursive(dirs[i], Path.Combine(targetDir, Path.GetFileName(dirs[i])));
            }
        }

        // ============================================================
        // AI Setup Helpers (AssettoServer, CSP, .NET Runtime)
        // ============================================================
        public string GetDefaultManagedAssettoServerDir()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"ACLanLauncher\AssettoServer");
        }

        public string GetDefaultManagedAssettoServerExe()
        {
            return Path.Combine(GetDefaultManagedAssettoServerDir(), "AssettoServer.exe");
        }

        public bool IsAssettoServerConfigured()
        {
            return !string.IsNullOrWhiteSpace(_config.AssettoServerPath) && File.Exists(_config.AssettoServerPath);
        }

        public bool IsCspInstalled()
        {
            return IsAcValid() && File.Exists(Path.Combine(_config.AcPath, "dwrite.dll"));
        }

        public Dictionary<string, object> GetAiStatusPayload()
        {
            bool dotnetReady;
            string dotnetMsg = DetectAspNetCoreRuntimeStatus(out dotnetReady);
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["assettoServerConfigured"] = IsAssettoServerConfigured();
            d["assettoServerPath"] = _config.AssettoServerPath ?? "";
            d["cspInstalled"] = IsCspInstalled();
            d["dotnetReady"] = dotnetReady;
            d["dotnetMessage"] = dotnetMsg;
            return d;
        }

        private string DetectAspNetCoreRuntimeStatus(out bool isReady)
        {
            isReady = false;
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("dotnet", "--list-runtimes");
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
                psi.CreateNoWindow = true;
                using (Process p = Process.Start(psi))
                {
                    string output = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(3000);
                    if (output.IndexOf("Microsoft.AspNetCore.App 8.", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        output.IndexOf("Microsoft.AspNetCore.App 9.", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        isReady = true;
                        return "ASP.NET Core 8/9 Runtime Ready";
                    }
                }
            }
            catch { }
            return "ASP.NET Core 8.0 Runtime not detected (required if AssettoServer is framework-dependent).";
        }

        public string FindRecentDownload(string[] patterns)
        {
            string dlDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            if (!Directory.Exists(dlDir)) return "";
            string best = "";
            DateTime bestTime = DateTime.MinValue;
            for (int i = 0; i < patterns.Length; i++)
            {
                try
                {
                    string[] files = Directory.GetFiles(dlDir, patterns[i]);
                    for (int f = 0; f < files.Length; f++)
                    {
                        DateTime wt = File.GetLastWriteTimeUtc(files[f]);
                        if (wt > bestTime) { bestTime = wt; best = files[f]; }
                    }
                }
                catch { }
            }
            return best;
        }

        public string ImportAssettoServerFromPath(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) throw new FileNotFoundException("File not found.");
            if (string.Equals(Path.GetExtension(path), ".exe", StringComparison.OrdinalIgnoreCase))
            {
                _config.AssettoServerPath = path;
                SaveConfig();
                return "Configured AssettoServer.exe: " + path;
            }
            return CommitInstallArchive(path, "assettoserver");
        }

        // ============================================================
        // Multiplayer Host Server & AssettoServer AI Traffic
        // ============================================================
        public Dictionary<string, object> GetServerStatePayload()
        {
            bool running = (_serverProcess != null && !_serverProcess.HasExited);
            Dictionary<string, object> st = new Dictionary<string, object>();
            st["running"] = running;
            st["isAiServer"] = (_currentHostRoom != null && _currentHostRoom.IsAiServer);
            st["roomName"] = _currentHostRoom != null ? _currentHostRoom.Name : "";
            st["hostIp"] = GetPrimaryLocalIp();
            st["port"] = _currentHostRoom != null ? _currentHostRoom.Port : _config.DefaultPort;
            st["httpPort"] = _currentHostRoom != null ? _currentHostRoom.HttpPort : _config.DefaultHttpPort;
            st["track"] = _currentHostRoom != null ? _currentHostRoom.Track : "";
            st["trackConfig"] = _currentHostRoom != null ? _currentHostRoom.TrackConfig : "";
            st["cars"] = _currentHostCars;
            st["password"] = _currentHostPassword;
            return st;
        }

        public Dictionary<string, object> StartServer(Dictionary<string, object> p)
        {
            if (!IsAcValid()) throw new InvalidOperationException(I18n.T("status.not_found"));
            StopServer();
            CleanupResidualServerProcesses();

            bool useAi = GetBool(p, "useAssettoServer", false);
            string serverDir;
            string serverExe;
            if (useAi)
            {
                if (!IsAssettoServerConfigured())
                    throw new InvalidOperationException("AssettoServer.exe is not configured. Open AI Setup Guide first.");
                serverExe = _config.AssettoServerPath;
                serverDir = Path.GetDirectoryName(serverExe);
            }
            else
            {
                serverDir = Path.Combine(_config.AcPath, "server");
                serverExe = Path.Combine(serverDir, "acServer.exe");
                if (!File.Exists(serverExe)) throw new FileNotFoundException("acServer.exe not found in Assetto Corsa/server.");
            }

            string trackId = GetStr(p, "trackId", "");
            string trackConfig = GetStr(p, "trackConfig", "");
            TrackInfo track = _tracks.FirstOrDefault(delegate(TrackInfo tr) {
                return string.Equals(tr.Id, trackId, StringComparison.OrdinalIgnoreCase) &&
                       string.Equals(tr.Config ?? "", trackConfig, StringComparison.OrdinalIgnoreCase);
            });
            if (track == null) throw new InvalidOperationException("Selected track not found.");

            List<string> carIds = GetStringList(p, "carIds");
            List<CarInfo> selectedCars = _cars.Where(delegate(CarInfo c) {
                return carIds.Any(delegate(string id) { return string.Equals(id, c.Id, StringComparison.OrdinalIgnoreCase); });
            }).ToList();
            if (selectedCars.Count == 0) throw new InvalidOperationException("Select at least one car.");

            string roomName = GetStr(p, "roomName", "AC LAN Room").Trim();
            if (string.IsNullOrEmpty(roomName)) roomName = "AC LAN Room";
            int maxClients = Math.Max(2, GetInt(p, "maxClients", 12));
            int port = GetInt(p, "port", 9600);
            int httpPort = GetInt(p, "httpPort", 8081);
            bool usePwd = GetBool(p, "usePassword", false);
            string pwd = usePwd ? GetStr(p, "password", "").Trim() : "";
            string weather = GetStr(p, "weather", "3_clear");
            int sunAngle = GetSunAngleFromIndex(GetInt(p, "timeIndex", 2));
            int hostMode = useAi ? 0 : GetInt(p, "mode", 3);
            int practiceMin = GetInt(p, "practiceMin", 15);
            int qualifyMin = GetInt(p, "qualifyMin", 10);
            int laps = GetInt(p, "raceLaps", 5);
            int aiDiff = GetInt(p, "aiDifficultyIndex", 1);
            int aiCount = Math.Max(1, GetInt(p, "aiCount", 12));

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
            sc.AppendLine("FUEL_RATE=" + GetInt(p, "fuelRate", 100));
            sc.AppendLine("DAMAGE_MULTIPLIER=" + GetInt(p, "damage", 50));
            sc.AppendLine("TYRE_WEAR_RATE=" + GetInt(p, "tyreWear", 100));
            sc.AppendLine("ALLOWED_TYRES_OUT=" + GetInt(p, "tyresOut", 2));
            sc.AppendLine("ABS_ALLOWED=" + GetInt(p, "absIndex", 1));
            sc.AppendLine("TC_ALLOWED=" + GetInt(p, "tcIndex", 1));
            sc.AppendLine("STABILITY_ALLOWED=" + (GetBool(p, "stability", false) ? "1" : "0"));
            sc.AppendLine("AUTOCLUTCH_ALLOWED=" + (GetBool(p, "autoClutch", true) ? "1" : "0"));
            sc.AppendLine("TYRE_BLANKETS_ALLOWED=" + (GetBool(p, "blankets", true) ? "1" : "0"));
            sc.AppendLine("FORCE_VIRTUAL_MIRROR=1");
            sc.AppendLine("REGISTER_TO_LOBBY=0");
            sc.AppendLine("MAX_CLIENTS=" + (useAi ? (maxClients + aiCount) : maxClients));
            sc.AppendLine("UDP_PLUGIN_LOCAL_PORT=0");
            sc.AppendLine("UDP_PLUGIN_ADDRESS=");
            sc.AppendLine("AUTH_PLUGIN_ADDRESS=");
            sc.AppendLine("LEGAL_TYRES=");
            sc.AppendLine();

            if (useAi)
            {
                sc.AppendLine("[PRACTICE]");
                sc.AppendLine("NAME=AI Freeroam Practice");
                sc.AppendLine("TIME=" + Math.Max(60, practiceMin));
                sc.AppendLine("IS_OPEN=1");
                sc.AppendLine();
            }
            else
            {
                if (hostMode == 0 || hostMode == 2 || hostMode == 3)
                {
                    sc.AppendLine("[PRACTICE]");
                    sc.AppendLine("NAME=Practice");
                    sc.AppendLine("TIME=" + Math.Max(1, practiceMin));
                    sc.AppendLine("IS_OPEN=1");
                    sc.AppendLine();
                }
                if (hostMode == 3)
                {
                    sc.AppendLine("[QUALIFY]");
                    sc.AppendLine("NAME=Qualify");
                    sc.AppendLine("TIME=" + Math.Max(1, qualifyMin));
                    sc.AppendLine("IS_OPEN=1");
                    sc.AppendLine();
                }
                if (hostMode == 1 || hostMode == 2 || hostMode == 3)
                {
                    sc.AppendLine("[RACE]");
                    sc.AppendLine("NAME=Race");
                    sc.AppendLine("LAPS=" + Math.Max(1, laps));
                    sc.AppendLine("WAIT_TIME=60");
                    sc.AppendLine("IS_OPEN=1");
                    sc.AppendLine();
                }
            }

            sc.AppendLine("[WEATHER_0]");
            sc.AppendLine("GRAPHICS=" + weather);
            sc.AppendLine("BASE_TEMPERATURE_AMBIENT=24");
            sc.AppendLine("BASE_TEMPERATURE_ROAD=32");
            sc.AppendLine("VARIATION_AMBIENT=2");
            sc.AppendLine("VARIATION_ROAD=2");
            sc.AppendLine();
            sc.AppendLine("[DYNAMIC_TRACK]");
            sc.AppendLine("SESSION_START=98");
            sc.AppendLine("RANDOMNESS=1");
            sc.AppendLine("SESSION_TRANSFER=90");
            sc.AppendLine("LAP_GAIN=10");

            File.WriteAllText(Path.Combine(cfgDir, "server_cfg.ini"), sc.ToString(), new UTF8Encoding(false));

            // entry_list.ini
            StringBuilder el = new StringBuilder();
            for (int i = 0; i < maxClients; i++)
            {
                CarInfo c = selectedCars[i % selectedCars.Count];
                string skin = c.Skins.Count > 0 ? c.Skins[i % c.Skins.Count] : "";
                el.AppendLine("[CAR_" + i + "]");
                el.AppendLine("MODEL=" + c.Id);
                el.AppendLine("SKIN=" + skin);
                el.AppendLine("SPECTATOR_MODE=0");
                el.AppendLine("DRIVERNAME=");
                el.AppendLine("TEAM=");
                el.AppendLine("GUID=");
                el.AppendLine("BALLAST=0");
                el.AppendLine("RESTRICTOR=0");
                el.AppendLine();
            }
            if (useAi)
            {
                for (int j = 0; j < aiCount; j++)
                {
                    int slotIdx = maxClients + j;
                    CarInfo c = selectedCars[j % selectedCars.Count];
                    string skin = c.Skins.Count > 0 ? c.Skins[j % c.Skins.Count] : "";
                    el.AppendLine("[CAR_" + slotIdx + "]");
                    el.AppendLine("MODEL=" + c.Id);
                    el.AppendLine("SKIN=" + skin);
                    el.AppendLine("SPECTATOR_MODE=0");
                    el.AppendLine("DRIVERNAME=AI Traffic " + (j + 1));
                    el.AppendLine("TEAM=AI");
                    el.AppendLine("GUID=");
                    el.AppendLine("BALLAST=0");
                    el.AppendLine("RESTRICTOR=0");
                    el.AppendLine("AI=fixed");
                    el.AppendLine();
                }
            }
            File.WriteAllText(Path.Combine(cfgDir, "entry_list.ini"), el.ToString(), new UTF8Encoding(false));

            if (useAi)
            {
                WriteAssettoServerExtraCfg(cfgDir, aiDiff, aiCount);
                SyncAssettoServerContent(serverDir, track, selectedCars);
            }

            ProcessStartInfo psi = new ProcessStartInfo(serverExe);
            psi.WorkingDirectory = serverDir;
            psi.UseShellExecute = false;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.CreateNoWindow = true;

            _serverProcess = new Process();
            _serverProcess.StartInfo = psi;
            _serverProcess.EnableRaisingEvents = true;
            _serverProcess.OutputDataReceived += delegate(object s, DataReceivedEventArgs ev) {
                if (!string.IsNullOrEmpty(ev.Data)) EmitLog(ev.Data);
            };
            _serverProcess.ErrorDataReceived += delegate(object s, DataReceivedEventArgs ev) {
                if (!string.IsNullOrEmpty(ev.Data)) EmitLog("[ERR] " + ev.Data);
            };
            _serverProcess.Exited += delegate(object s, EventArgs ev) {
                EmitLog("[Launcher] Server process exited.");
                StopBeacon();
                _currentHostRoom = null;
                EmitServerState();
            };

            _serverProcess.Start();
            _serverProcess.BeginOutputReadLine();
            _serverProcess.BeginErrorReadLine();

            LanRoomInfo room = new LanRoomInfo();
            room.Name = roomName;
            room.HostIp = GetPrimaryLocalIp();
            room.Port = port;
            room.HttpPort = httpPort;
            room.Track = track.Id;
            room.TrackConfig = track.Config ?? "";
            room.Cars = carIdsJoined;
            room.MaxClients = maxClients;
            room.HasPassword = !string.IsNullOrEmpty(pwd);
            room.IsAiServer = useAi;
            room.ContentTags = useAi ? "AI Traffic" : (track.Origin == ContentOrigin.UserMod ? "MOD" : "Standard");
            _currentHostRoom = room;
            _currentHostPassword = pwd;
            _currentHostCars = selectedCars.Select(delegate(CarInfo c) { return c.Id; }).ToArray();

            StartBeacon();
            EmitLog("[Launcher] Started " + Path.GetFileName(serverExe) + " on UDP/TCP " + port + ", HTTP " + httpPort);
            EmitServerState();
            return GetServerStatePayload();
        }

        private void WriteAssettoServerExtraCfg(string cfgDir, int difficultyIdx, int aiCount)
        {
            double maxSpeed = 120;
            double laneWidth = 3.5;
            if (difficultyIdx == 0) maxSpeed = 85;
            else if (difficultyIdx == 1) maxSpeed = 115;
            else if (difficultyIdx == 2) maxSpeed = 145;
            else maxSpeed = 175;

            StringBuilder yml = new StringBuilder();
            yml.AppendLine("EnableAi: true");
            yml.AppendLine("AiParams:");
            yml.AppendLine("  MaxSpeedKph: " + maxSpeed.ToString("0", CultureInfo.InvariantCulture));
            yml.AppendLine("  MinSpeedKph: " + Math.Max(40, maxSpeed - 35).ToString("0", CultureInfo.InvariantCulture));
            yml.AppendLine("  LaneWidth: " + laneWidth.ToString("0.0", CultureInfo.InvariantCulture));
            yml.AppendLine("  MaxAiSafetyRangeMeters: 70");
            yml.AppendLine("  MinAiSafetyRangeMeters: 25");
            yml.AppendLine("  TrafficDensity: " + aiCount);
            File.WriteAllText(Path.Combine(cfgDir, "extra_cfg.yml"), yml.ToString(), new UTF8Encoding(false));
        }

        private void SyncAssettoServerContent(string serverDir, TrackInfo track, List<CarInfo> selectedCars)
        {
            try
            {
                string targetTrack = Path.Combine(serverDir, @"content\tracks\" + track.Id);
                if (!Directory.Exists(targetTrack) && Directory.Exists(track.FolderPath))
                {
                    string aiDir = Path.Combine(track.FolderPath, "ai");
                    if (Directory.Exists(aiDir)) CopyDirectoryRecursive(aiDir, Path.Combine(targetTrack, "ai"));
                    if (!string.IsNullOrEmpty(track.Config))
                    {
                        string subAi = Path.Combine(track.FolderPath, Path.Combine(track.Config, "ai"));
                        if (Directory.Exists(subAi)) CopyDirectoryRecursive(subAi, Path.Combine(targetTrack, Path.Combine(track.Config, "ai")));
                    }
                    string dataDir = Path.Combine(track.FolderPath, "data");
                    if (Directory.Exists(dataDir)) CopyDirectoryRecursive(dataDir, Path.Combine(targetTrack, "data"));
                }
            }
            catch { }
        }

        public Dictionary<string, object> StopServer()
        {
            StopBeacon();
            if (_serverProcess != null)
            {
                try
                {
                    if (!_serverProcess.HasExited) _serverProcess.Kill();
                    _serverProcess.Dispose();
                }
                catch { }
                _serverProcess = null;
            }
            _currentHostRoom = null;
            _currentHostPassword = "";
            EmitServerState();
            return GetServerStatePayload();
        }

        private void CleanupResidualServerProcesses()
        {
            string[] names = new string[] { "acServer", "AssettoServer" };
            for (int n = 0; n < names.Length; n++)
            {
                try
                {
                    Process[] ps = Process.GetProcessesByName(names[n]);
                    for (int i = 0; i < ps.Length; i++)
                    {
                        try { ps[i].Kill(); }
                        catch { }
                    }
                }
                catch { }
            }
        }

        public void JoinOwnServer(string carId, bool autoShifter)
        {
            if (_currentHostRoom == null) throw new InvalidOperationException("No local server is running.");
            Dictionary<string, object> req = new Dictionary<string, object>();
            req["ip"] = "127.0.0.1";
            req["port"] = _currentHostRoom.Port;
            req["httpPort"] = _currentHostRoom.HttpPort;
            req["carId"] = carId;
            req["trackId"] = _currentHostRoom.Track;
            req["trackConfig"] = _currentHostRoom.TrackConfig;
            req["password"] = _currentHostPassword;
            req["roomName"] = _currentHostRoom.Name;
            req["autoShifter"] = autoShifter;
            req["isAiRoom"] = _currentHostRoom.IsAiServer;
            JoinServer(req);
        }

        // ============================================================
        // Join Server & HTTP Room Probe
        // ============================================================
        public Dictionary<string, object> ProbeRoom(string ip, int httpPort)
        {
            string url = string.Format("http://{0}:{1}/INFO", ip, httpPort);
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Timeout = 3500;
            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
            {
                string json = sr.ReadToEnd();
                JavaScriptSerializer ser = new JavaScriptSerializer();
                Dictionary<string, object> obj = ser.Deserialize<Dictionary<string, object>>(json);
                Dictionary<string, object> res = new Dictionary<string, object>();
                res["name"] = GetStr(obj, "name", "AC LAN Room");
                string rawTrack = GetStr(obj, "track", "");
                string tId = rawTrack;
                string tCfg = "";
                int dash = rawTrack.IndexOf('-');
                if (dash > 0)
                {
                    string candId = rawTrack.Substring(0, dash);
                    string candCfg = rawTrack.Substring(dash + 1);
                    if (_tracks.Any(delegate(TrackInfo tr) { return string.Equals(tr.Id, candId, StringComparison.OrdinalIgnoreCase) && string.Equals(tr.Config, candCfg, StringComparison.OrdinalIgnoreCase); }))
                    {
                        tId = candId;
                        tCfg = candCfg;
                    }
                }
                res["track"] = tId;
                res["trackConfig"] = tCfg;
                res["cars"] = GetStringList(obj, "cars");
                res["maxClients"] = GetInt(obj, "maxclients", 16);
                res["clients"] = GetInt(obj, "clients", 0);
                res["hasPassword"] = GetBool(obj, "pass", false);
                return res;
            }
        }

        public void JoinServer(Dictionary<string, object> p)
        {
            if (!IsAcValid()) throw new InvalidOperationException(I18n.T("status.not_found"));

            string ip = GetStr(p, "ip", "127.0.0.1").Trim();
            int port = GetInt(p, "port", 9600);
            int httpPort = GetInt(p, "httpPort", 8081);
            string carId = GetStr(p, "carId", "");
            string trackId = GetStr(p, "trackId", "");
            string trackConfig = GetStr(p, "trackConfig", "");
            string pwd = GetStr(p, "password", "");
            string roomName = GetStr(p, "roomName", "AC LAN Room");
            bool autoShifter = GetBool(p, "autoShifter", false);

            string cfgDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), @"Assetto Corsa\cfg");
            if (!Directory.Exists(cfgDir)) Directory.CreateDirectory(cfgDir);

            // Update AUTO_SHIFTER in assists.ini
            string assistsPath = Path.Combine(cfgDir, "assists.ini");
            if (File.Exists(assistsPath))
            {
                try
                {
                    string txt = File.ReadAllText(assistsPath, Encoding.UTF8);
                    txt = Regex.Replace(txt, @"AUTO_SHIFTER=\d+", "AUTO_SHIFTER=" + (autoShifter ? "1" : "0"));
                    File.WriteAllText(assistsPath, txt, new UTF8Encoding(false));
                }
                catch { }
            }

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("[RACE]");
            sb.AppendLine("TRACK=" + trackId);
            sb.AppendLine("CONFIG_TRACK=" + trackConfig);
            sb.AppendLine("MODEL=" + carId);
            sb.AppendLine("CARS=1");
            sb.AppendLine("AI_LEVEL=100");
            sb.AppendLine("FIXED_SETUP=0");
            sb.AppendLine("PENALTIES=1");
            sb.AppendLine();
            sb.AppendLine("[CAR_0]");
            sb.AppendLine("SETUP=");
            sb.AppendLine("SKIN=");
            sb.AppendLine("MODEL=-");
            sb.AppendLine("MODEL_CONFIG=");
            sb.AppendLine("BALLAST=0");
            sb.AppendLine("RESTRICTOR=0");
            sb.AppendLine("DRIVER_NAME=" + _config.PlayerName);
            sb.AppendLine("NATIONALITY=CHN");
            sb.AppendLine("NATION_CODE=CHN");
            sb.AppendLine();
            sb.AppendLine("[REMOTE]");
            sb.AppendLine("ACTIVE=1");
            sb.AppendLine("SERVER_IP=" + ip);
            sb.AppendLine("SERVER_PORT=" + port);
            sb.AppendLine("SERVER_HTTP_PORT=" + httpPort);
            sb.AppendLine("SERVER_NAME=" + roomName);
            sb.AppendLine("NAME=" + _config.PlayerName);
            sb.AppendLine("TEAM=" + _config.TeamName);
            sb.AppendLine("GUID=" + _config.SteamGuid);
            sb.AppendLine("REQUESTED_CAR=" + carId);
            sb.AppendLine("PASSWORD=" + pwd);

            File.WriteAllText(Path.Combine(cfgDir, "race.ini"), sb.ToString(), new UTF8Encoding(false));
            LaunchAcsExe();
        }

        // ============================================================
        // LAN UDP Discovery (Port 45678)
        // ============================================================
        private void StartBeacon()
        {
            StopBeacon();
            _beaconTimer = new System.Threading.Timer(delegate(object state) {
                SendLanBeacon();
            }, null, 0, 2500);
        }

        private void StopBeacon()
        {
            if (_beaconTimer != null)
            {
                try { _beaconTimer.Dispose(); }
                catch { }
                _beaconTimer = null;
            }
        }

        private void SendLanBeacon()
        {
            LanRoomInfo r = _currentHostRoom;
            if (r == null) return;
            string payload = string.Format("ACLAN|{0}|{1}|{2}|{3}|{4}|{5}|{6}|{7}|{8}|{9}",
                r.Name.Replace("|", " "),
                r.HostIp,
                r.Port,
                r.HttpPort,
                r.Track,
                r.TrackConfig ?? "",
                r.Cars ?? "",
                r.MaxClients,
                r.HasPassword ? "1" : "0",
                (r.ContentTags ?? "").Replace("|", " "));
            BroadcastUdp(Encoding.UTF8.GetBytes(payload));
        }

        public void RequestLanRefresh()
        {
            BroadcastUdp(Encoding.UTF8.GetBytes("ACLAN_PING"));
            CleanupStaleRooms();
        }

        private void BroadcastUdp(byte[] bytes)
        {
            try
            {
                using (UdpClient client = new UdpClient())
                {
                    client.EnableBroadcast = true;
                    client.Send(bytes, bytes.Length, new IPEndPoint(IPAddress.Broadcast, DiscoveryPort));
                }
            }
            catch { }
        }

        private void StartLanListener()
        {
            _listenerThread = new Thread(delegate() {
                try
                {
                    _listenerUdp = new UdpClient();
                    _listenerUdp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                    _listenerUdp.Client.Bind(new IPEndPoint(IPAddress.Any, DiscoveryPort));
                    while (!_disposed)
                    {
                        IPEndPoint ep = new IPEndPoint(IPAddress.Any, 0);
                        byte[] data = _listenerUdp.Receive(ref ep);
                        string msg = Encoding.UTF8.GetString(data);
                        if (msg == "ACLAN_PING")
                        {
                            if (_currentHostRoom != null) SendLanBeacon();
                            continue;
                        }
                        if (!msg.StartsWith("ACLAN|")) continue;
                        string[] parts = msg.Split('|');
                        if (parts.Length < 9) continue;

                        LanRoomInfo rm = new LanRoomInfo();
                        rm.Name = parts[1];
                        rm.HostIp = string.IsNullOrWhiteSpace(parts[2]) ? ep.Address.ToString() : parts[2];
                        int portVal, httpVal, maxVal;
                        rm.Port = int.TryParse(parts[3], out portVal) ? portVal : 9600;
                        rm.HttpPort = int.TryParse(parts[4], out httpVal) ? httpVal : 8081;
                        rm.Track = parts[5];
                        rm.TrackConfig = parts[6];
                        rm.Cars = parts[7];
                        rm.MaxClients = int.TryParse(parts[8], out maxVal) ? maxVal : 12;
                        rm.HasPassword = (parts.Length > 9 && parts[9] == "1");
                        rm.ContentTags = parts.Length > 10 ? parts[10] : "";
                        rm.IsAiServer = rm.ContentTags.IndexOf("AI", StringComparison.OrdinalIgnoreCase) >= 0;
                        rm.LastSeen = DateTime.UtcNow;

                        string key = rm.HostIp + ":" + rm.Port;
                        lock (_roomsLock) { _rooms[key] = rm; }
                        EmitRooms();
                    }
                }
                catch { }
            });
            _listenerThread.IsBackground = true;
            _listenerThread.Start();
        }

        public void CleanupStaleRooms()
        {
            bool changed = false;
            lock (_roomsLock)
            {
                List<string> stale = new List<string>();
                foreach (KeyValuePair<string, LanRoomInfo> kv in _rooms)
                {
                    if ((DateTime.UtcNow - kv.Value.LastSeen).TotalSeconds > 10) stale.Add(kv.Key);
                }
                for (int i = 0; i < stale.Count; i++)
                {
                    _rooms.Remove(stale[i]);
                    changed = true;
                }
            }
            if (changed) EmitRooms();
        }

        public List<Dictionary<string, object>> GetLanRoomsPayload()
        {
            List<Dictionary<string, object>> list = new List<Dictionary<string, object>>();
            lock (_roomsLock)
            {
                foreach (KeyValuePair<string, LanRoomInfo> kv in _rooms)
                {
                    LanRoomInfo rm = kv.Value;
                    Dictionary<string, object> d = new Dictionary<string, object>();
                    d["key"] = kv.Key;
                    d["name"] = rm.Name;
                    d["hostIp"] = rm.HostIp;
                    d["port"] = rm.Port;
                    d["httpPort"] = rm.HttpPort;
                    d["track"] = rm.Track;
                    d["trackConfig"] = rm.TrackConfig ?? "";
                    d["cars"] = rm.Cars ?? "";
                    d["maxClients"] = rm.MaxClients;
                    d["hasPassword"] = rm.HasPassword;
                    d["contentTags"] = rm.ContentTags ?? "";
                    d["isAiServer"] = rm.IsAiServer;
                    list.Add(d);
                }
            }
            return list;
        }

        // ============================================================
        // System Utilities & Diagnostics
        // ============================================================
        public void AddFirewallRules()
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
            Process.Start(psi);
        }

        public string GetDiagnosticsText()
        {
            bool dotnetReady;
            string dotnetMsg = DetectAspNetCoreRuntimeStatus(out dotnetReady);
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Assetto Corsa LAN Launcher v" + AppVersion + " (WebView2 + React + shadcn/ui)");
            sb.AppendLine("OS: " + Environment.OSVersion + " (64-bit process: " + Environment.Is64BitProcess + ")");
            sb.AppendLine("Language: " + I18n.CurrentLanguage);
            sb.AppendLine("Local LAN IP: " + GetPrimaryLocalIp());
            sb.AppendLine("AC Path: " + (_config.AcPath ?? "(empty)"));
            sb.AppendLine("acs.exe: " + (IsAcValid() ? "FOUND" : "MISSING"));
            sb.AppendLine("acServer.exe: " + (IsAcValid() && File.Exists(Path.Combine(_config.AcPath, @"server\acServer.exe")) ? "FOUND" : "MISSING"));
            sb.AppendLine("AssettoServer.exe: " + (IsAssettoServerConfigured() ? _config.AssettoServerPath : "NOT CONFIGURED"));
            sb.AppendLine("CSP (dwrite.dll): " + (IsCspInstalled() ? "INSTALLED" : "NOT DETECTED"));
            sb.AppendLine("ASP.NET Core Runtime: " + dotnetMsg);
            sb.AppendLine("Content Scanned: " + _cars.Count + " cars, " + _tracks.Count + " tracks, " + _mods.Count + " MODs");
            sb.AppendLine("Config File: " + GetConfigFilePath());
            return sb.ToString();
        }

        public string GetPrimaryLocalIp()
        {
            try
            {
                NetworkInterface[] nics = NetworkInterface.GetAllNetworkInterfaces();
                for (int i = 0; i < nics.Length; i++)
                {
                    NetworkInterface nic = nics[i];
                    if (nic.OperationalStatus != OperationalStatus.Up) continue;
                    if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    IPInterfaceProperties props = nic.GetIPProperties();
                    for (int j = 0; j < props.UnicastAddresses.Count; j++)
                    {
                        IPAddress addr = props.UnicastAddresses[j].Address;
                        if (addr.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(addr))
                        {
                            string s = addr.ToString();
                            if (!s.StartsWith("169.254.")) return s;
                        }
                    }
                }
            }
            catch { }
            return "127.0.0.1";
        }

        private int GetSunAngleFromIndex(int idx)
        {
            int[] angles = new int[] { -48, -24, 0, 28, 52 };
            if (idx >= 0 && idx < angles.Length) return angles[idx];
            return 0;
        }

        private void EmitLog(string line)
        {
            Action<string> h = ServerLogReceived;
            if (h != null) h(line);
        }

        private void EmitServerState()
        {
            Action<Dictionary<string, object>> h = ServerStateChanged;
            if (h != null) h(GetServerStatePayload());
        }

        private void EmitRooms()
        {
            Action<List<Dictionary<string, object>>> h = LanRoomsChanged;
            if (h != null) h(GetLanRoomsPayload());
        }

        private static string GetStr(Dictionary<string, object> d, string key, string defVal)
        {
            if (d != null && d.ContainsKey(key) && d[key] != null) return d[key].ToString();
            return defVal;
        }

        private static int GetInt(Dictionary<string, object> d, string key, int defVal)
        {
            if (d == null || !d.ContainsKey(key) || d[key] == null) return defVal;
            try { return Convert.ToInt32(d[key]); }
            catch { return defVal; }
        }

        private static bool GetBool(Dictionary<string, object> d, string key, bool defVal)
        {
            if (d == null || !d.ContainsKey(key) || d[key] == null) return defVal;
            try { return Convert.ToBoolean(d[key]); }
            catch { return defVal; }
        }

        private static List<string> GetStringList(Dictionary<string, object> d, string key)
        {
            List<string> list = new List<string>();
            if (d == null || !d.ContainsKey(key) || d[key] == null) return list;
            object[] arr = d[key] as object[];
            if (arr != null)
            {
                for (int i = 0; i < arr.Length; i++)
                {
                    if (arr[i] != null) list.Add(arr[i].ToString());
                }
                return list;
            }
            System.Collections.ArrayList al = d[key] as System.Collections.ArrayList;
            if (al != null)
            {
                for (int i = 0; i < al.Count; i++)
                {
                    if (al[i] != null) list.Add(al[i].ToString());
                }
            }
            return list;
        }

        public void Dispose()
        {
            _disposed = true;
            StopServer();
            try { if (_listenerUdp != null) _listenerUdp.Close(); }
            catch { }
        }
    }
}
