using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ACLanStandaloneSetup
{
    public static class SetupI18n
    {
        public static readonly string[] Codes = new string[] {
            "zh-CN", "zh-TW", "en", "ja", "ko", "es", "fr", "de", "it", "pt-BR", "ru"
        };
        public static readonly string[] Names = new string[] {
            "简体中文", "繁體中文", "English", "日本語", "한국어", "Español", "Français", "Deutsch", "Italiano", "Português", "Русский"
        };

        private static readonly Dictionary<string, Dictionary<string, string>> _tables = BuildTables();
        public static string CurrentLang = DetectSystemLanguage();

        public static string DetectSystemLanguage()
        {
            try
            {
                string n = CultureInfo.CurrentUICulture.Name;
                if (string.IsNullOrEmpty(n)) return "en";
                string l = n.ToLowerInvariant();
                if (l == "zh-tw" || l == "zh-hk" || l == "zh-mo" || l.Contains("hant")) return "zh-TW";
                if (l.StartsWith("zh")) return "zh-CN";
                if (l.StartsWith("ja")) return "ja";
                if (l.StartsWith("ko")) return "ko";
                if (l.StartsWith("es")) return "es";
                if (l.StartsWith("fr")) return "fr";
                if (l.StartsWith("de")) return "de";
                if (l.StartsWith("it")) return "it";
                if (l.StartsWith("pt")) return "pt-BR";
                if (l.StartsWith("ru")) return "ru";
            }
            catch { }
            return "en";
        }

        public static void SetLang(string code)
        {
            if (!string.IsNullOrEmpty(code) && _tables.ContainsKey(code)) CurrentLang = code;
            else CurrentLang = "en";
        }

        public static int GetIndex(string code)
        {
            for (int i = 0; i < Codes.Length; i++)
            {
                if (string.Equals(Codes[i], code, StringComparison.OrdinalIgnoreCase)) return i;
            }
            return 2;
        }

        public static string T(string key)
        {
            Dictionary<string, string> d;
            string v;
            if (_tables.TryGetValue(CurrentLang, out d) && d.TryGetValue(key, out v)) return v;
            if (_tables.TryGetValue("en", out d) && d.TryGetValue(key, out v)) return v;
            return key;
        }

        public static string F(string key, params object[] args)
        {
            string fmt = T(key);
            try { return string.Format(fmt, args); }
            catch { return fmt; }
        }

        public static bool IsChinese()
        {
            return CurrentLang == "zh-CN" || CurrentLang == "zh-TW";
        }

        private static void A(Dictionary<string, string> d, string k, string v) { d[k] = v; }

        private static Dictionary<string, Dictionary<string, string>> BuildTables()
        {
            Dictionary<string, Dictionary<string, string>> all = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

            Dictionary<string, string> zhCn = new Dictionary<string, string>(StringComparer.Ordinal);
            A(zhCn, "app_name", "神力科莎 Steam & 本地联机启动器");
            A(zhCn, "win_title", "{0} - 独立安装程序 v{1}");
            A(zhCn, "sub", "单文件独立安装包 · 自动保留用户设置 · 支持一键覆盖升级");
            A(zhCn, "mode_up", "● 检测到已安装 v{0}，点击下方按钮将自动关闭旧进程并无缝升级至 v{1}（保留全部设置）");
            A(zhCn, "mode_new", "● 全新安装：将安装到指定目录并创建快捷方式");
            A(zhCn, "lbl_dir", "安装目录：");
            A(zhCn, "browse", "浏览...");
            A(zhCn, "chk_desk", "创建/更新桌面快捷方式 (AC LAN Launcher)");
            A(zhCn, "chk_sm", "创建/更新开始菜单快捷方式并注册系统卸载项");
            A(zhCn, "chk_fw", "添加 Windows 防火墙放行规则 (端口 9600/8081/45678，需管理员确认)");
            A(zhCn, "chk_launch_up", "升级完成后立即启动新版");
            A(zhCn, "chk_launch_new", "安装完成后立即启动");
            A(zhCn, "st_ready_up", "准备就绪，点击下方按钮立即升级。");
            A(zhCn, "st_ready_new", "准备就绪，点击下方按钮开始安装。");
            A(zhCn, "btn_up", "一键升级至 v{0}");
            A(zhCn, "btn_inst", "立即安装");
            A(zhCn, "cancel", "取消");
            A(zhCn, "bad_dir", "请选择有效的安装目录。");
            A(zhCn, "tip", "提示");
            A(zhCn, "st1", "1/5 正在检查并关闭正在运行的旧版启动器...");
            A(zhCn, "st2", "2/5 正在释放新版程序文件...");
            A(zhCn, "st3", "3/5 正在创建快捷方式与卸载脚本...");
            A(zhCn, "st4", "4/5 正在添加 Windows 防火墙放行规则...");
            A(zhCn, "st5_up", "5/5 已成功升级至 v{0}！");
            A(zhCn, "st5_new", "5/5 安装完成 (v{0})！");
            A(zhCn, "msg_up", "已成功覆盖升级到 v{0}！\r\n原有配置与游戏路径已保留。\r\n\r\n安装目录：{1}");
            A(zhCn, "msg_new", "安装成功！\r\n\r\n安装目录：{0}");
            A(zhCn, "ttl_up", "升级成功");
            A(zhCn, "ttl_new", "安装成功");
            A(zhCn, "st_err", "安装过程中发生错误。");
            A(zhCn, "msg_err", "安装失败：\r\n{0}");
            A(zhCn, "err", "错误");
            A(zhCn, "lnk_name", "神力科莎 LAN 启动器");
            A(zhCn, "lnk_uninst", "卸载启动器");
            all["zh-CN"] = zhCn;

            Dictionary<string, string> zhTw = new Dictionary<string, string>(StringComparer.Ordinal);
            A(zhTw, "app_name", "神力科莎 Steam & 區域連線啟動器");
            A(zhTw, "win_title", "{0} - 獨立安裝程式 v{1}");
            A(zhTw, "sub", "單檔案獨立安裝包 · 自動保留使用者設定 · 支援一鍵覆蓋升級");
            A(zhTw, "mode_up", "● 偵測到已安裝 v{0}，點擊下方按鈕將自動關閉舊程序並升級至 v{1}（保留全部設定）");
            A(zhTw, "mode_new", "● 全新安裝：將安裝到指定目錄並建立捷徑");
            A(zhTw, "lbl_dir", "安裝目錄：");
            A(zhTw, "browse", "瀏覽...");
            A(zhTw, "chk_desk", "建立/更新桌面捷徑 (神力科莎 LAN 啟動器)");
            A(zhTw, "chk_sm", "建立/更新開始功能表捷徑並註冊系統解除安裝項");
            A(zhTw, "chk_fw", "新增 Windows 防火牆放行規則 (連接埠 9600/8081/45678，需管理員確認)");
            A(zhTw, "chk_launch_up", "升級完成後立即啟動新版");
            A(zhTw, "chk_launch_new", "安裝完成後立即啟動");
            A(zhTw, "st_ready_up", "準備就緒，點擊下方按鈕立即升級。");
            A(zhTw, "st_ready_new", "準備就緒，點擊下方按鈕開始安裝。");
            A(zhTw, "btn_up", "一鍵升級至 v{0}");
            A(zhTw, "btn_inst", "立即安裝");
            A(zhTw, "cancel", "取消");
            A(zhTw, "bad_dir", "請選擇有效的安裝目錄。");
            A(zhTw, "tip", "提示");
            A(zhTw, "st1", "1/5 正在檢查並關閉執行中的舊版啟動器...");
            A(zhTw, "st2", "2/5 正在釋放新版程式檔案...");
            A(zhTw, "st3", "3/5 正在建立捷徑與解除安裝指令碼...");
            A(zhTw, "st4", "4/5 正在新增 Windows 防火牆放行規則...");
            A(zhTw, "st5_up", "5/5 已成功升級至 v{0}！");
            A(zhTw, "st5_new", "5/5 安裝完成 (v{0})！");
            A(zhTw, "msg_up", "已成功覆蓋升級到 v{0}！\r\n原有設定與遊戲路徑已保留。\r\n\r\n安裝目錄：{1}");
            A(zhTw, "msg_new", "安裝成功！\r\n\r\n安裝目錄：{0}");
            A(zhTw, "ttl_up", "升級成功");
            A(zhTw, "ttl_new", "安裝成功");
            A(zhTw, "st_err", "安裝過程中發生錯誤。");
            A(zhTw, "msg_err", "安裝失敗：\r\n{0}");
            A(zhTw, "err", "錯誤");
            A(zhTw, "lnk_name", "神力科莎 LAN 啟動器");
            A(zhTw, "lnk_uninst", "解除安裝啟動器");
            all["zh-TW"] = zhTw;

            Dictionary<string, string> en = new Dictionary<string, string>(StringComparer.Ordinal);
            A(en, "app_name", "Assetto Corsa Steam & LAN Launcher");
            A(en, "win_title", "{0} - Standalone Installer v{1}");
            A(en, "sub", "Single-File Installer · Preserves Settings · 1-Click In-Place Upgrade");
            A(en, "mode_up", "● Found v{0}: Click below to close running process and upgrade to v{1} cleanly");
            A(en, "mode_new", "● Fresh Install: Installs to folder below and creates Windows shortcuts");
            A(en, "lbl_dir", "Install Directory:");
            A(en, "browse", "Browse...");
            A(en, "chk_desk", "Create/Update Desktop Shortcut (Assetto Corsa LAN Launcher)");
            A(en, "chk_sm", "Create/Update Start Menu Shortcuts & Windows Uninstall Entry");
            A(en, "chk_fw", "Add Windows Firewall Rules (Ports 9600/8081/45678, Admin UAC)");
            A(en, "chk_launch_up", "Launch new version after upgrade");
            A(en, "chk_launch_new", "Launch immediately after install");
            A(en, "st_ready_up", "Ready to upgrade.");
            A(en, "st_ready_new", "Ready to install.");
            A(en, "btn_up", "Upgrade to v{0}");
            A(en, "btn_inst", "Install Now");
            A(en, "cancel", "Cancel");
            A(en, "bad_dir", "Please choose a valid installation directory.");
            A(en, "tip", "Notice");
            A(en, "st1", "1/5 Closing any running launcher processes...");
            A(en, "st2", "2/5 Extracting application files...");
            A(en, "st3", "3/5 Creating shortcuts & uninstaller...");
            A(en, "st4", "4/5 Adding Windows Firewall rules...");
            A(en, "st5_up", "5/5 Upgraded to v{0}!");
            A(en, "st5_new", "5/5 Installation complete (v{0})!");
            A(en, "msg_up", "Successfully upgraded to v{0}!\r\nYour config and game path were preserved.\r\n\r\nDirectory: {1}");
            A(en, "msg_new", "Installation successful!\r\n\r\nDirectory: {0}");
            A(en, "ttl_up", "Upgrade Complete");
            A(en, "ttl_new", "Install Complete");
            A(en, "st_err", "An error occurred during installation.");
            A(en, "msg_err", "Installation failed:\r\n{0}");
            A(en, "err", "Error");
            A(en, "lnk_name", "Assetto Corsa LAN Launcher");
            A(en, "lnk_uninst", "Uninstall Launcher");
            all["en"] = en;

            Dictionary<string, string> ja = new Dictionary<string, string>(StringComparer.Ordinal);
            A(ja, "app_name", "Assetto Corsa Steam & LAN ランチャー");
            A(ja, "win_title", "{0} - インストーラー v{1}");
            A(ja, "sub", "単一ファイルインストーラー · 設定を保持 · ワンクリック更新対応");
            A(ja, "mode_up", "● v{0} を検出：下のボタンで旧版を終了し v{1} へ自動更新（設定保持）");
            A(ja, "mode_new", "● 新規インストール：指定フォルダへ導入しショートカットを作成");
            A(ja, "lbl_dir", "インストール先：");
            A(ja, "browse", "参照...");
            A(ja, "chk_desk", "デスクトップにショートカットを作成/更新");
            A(ja, "chk_sm", "スタートメニューに登録 & アンインストール項目を追加");
            A(ja, "chk_fw", "Windows ファイアウォール許可ルール追加 (9600/8081/45678)");
            A(ja, "chk_launch_up", "アップデート完了後に起動する");
            A(ja, "chk_launch_new", "インストール完了後にすぐ起動する");
            A(ja, "st_ready_up", "アップデートの準備ができました。");
            A(ja, "st_ready_new", "インストールの準備ができました。");
            A(ja, "btn_up", "v{0} へ更新");
            A(ja, "btn_inst", "インストール");
            A(ja, "cancel", "キャンセル");
            A(ja, "bad_dir", "有効なフォルダを選択してください。");
            A(ja, "tip", "お知らせ");
            A(ja, "st1", "1/5 起動中の旧ランチャーを終了中...");
            A(ja, "st2", "2/5 プログラムファイルを展開中...");
            A(ja, "st3", "3/5 ショートカットとアンインストーラーを作成中...");
            A(ja, "st4", "4/5 ファイアウォールルールを追加中...");
            A(ja, "st5_up", "5/5 v{0} へのアップデート完了！");
            A(ja, "st5_new", "5/5 インストール完了 (v{0})！");
            A(ja, "msg_up", "v{0} へアップデートしました！\r\n既存の設定はすべて保持されました。\r\n\r\n場所：{1}");
            A(ja, "msg_new", "インストールが完了しました！\r\n\r\n場所：{0}");
            A(ja, "ttl_up", "更新完了");
            A(ja, "ttl_new", "インストール完了");
            A(ja, "st_err", "インストール中にエラーが発生しました。");
            A(ja, "msg_err", "失敗：\r\n{0}");
            A(ja, "err", "エラー");
            A(ja, "lnk_name", "Assetto Corsa LAN Launcher");
            A(ja, "lnk_uninst", "アンインストール");
            all["ja"] = ja;

            Dictionary<string, string> ko = new Dictionary<string, string>(StringComparer.Ordinal);
            A(ko, "app_name", "아세토 코르사 Steam & LAN 런처");
            A(ko, "win_title", "{0} - 독립 설치 프로그램 v{1}");
            A(ko, "sub", "단일 파일 설치 · 설정 자동 보존 · 원클릭 업그레이드");
            A(ko, "mode_up", "● v{0} 감지됨: 아래 버튼을 눌러 v{1}로 안전하게 업그레이드하세요");
            A(ko, "mode_new", "● 새 설치: 지정한 폴더에 설치하고 바로가기를 생성합니다");
            A(ko, "lbl_dir", "설치 폴더:");
            A(ko, "browse", "찾아보기...");
            A(ko, "chk_desk", "바탕 화면 바로가기 만들기/업데이트");
            A(ko, "chk_sm", "시작 메뉴 바로가기 생성 및 제거 프로그램 등록");
            A(ko, "chk_fw", "Windows 방화벽 규칙 추가 (포트 9600/8081/45678, 관리자)");
            A(ko, "chk_launch_up", "업그레이드 후 즉시 실행");
            A(ko, "chk_launch_new", "설치 후 즉시 실행");
            A(ko, "st_ready_up", "업그레이드 준비 완료.");
            A(ko, "st_ready_new", "설치 준비 완료.");
            A(ko, "btn_up", "v{0}로 업그레이드");
            A(ko, "btn_inst", "지금 설치");
            A(ko, "cancel", "취소");
            A(ko, "bad_dir", "올바른 설치 경로를 선택하세요.");
            A(ko, "tip", "알림");
            A(ko, "st1", "1/5 실행 중인 이전 런처 종료 중...");
            A(ko, "st2", "2/5 새 프로그램 파일 추출 중...");
            A(ko, "st3", "3/5 바로가기 및 제거 스크립트 생성 중...");
            A(ko, "st4", "4/5 방화벽 규칙 추가 중...");
            A(ko, "st5_up", "5/5 v{0} 업그레이드 완료!");
            A(ko, "st5_new", "5/5 설치 완료 (v{0})!");
            A(ko, "msg_up", "v{0}(으)로 업그레이드했습니다!\r\n기존 설정이 유지되었습니다.\r\n\r\n폴더: {1}");
            A(ko, "msg_new", "설치 완료!\r\n\r\n폴더: {0}");
            A(ko, "ttl_up", "업그레이드 완료");
            A(ko, "ttl_new", "설치 완료");
            A(ko, "st_err", "설치 중 오류가 발생했습니다.");
            A(ko, "msg_err", "설치 실패:\r\n{0}");
            A(ko, "err", "오류");
            A(ko, "lnk_name", "Assetto Corsa LAN Launcher");
            A(ko, "lnk_uninst", "제거하기");
            all["ko"] = ko;

            Dictionary<string, string> es = new Dictionary<string, string>(StringComparer.Ordinal);
            A(es, "app_name", "Lanzador Steam y LAN Assetto Corsa");
            A(es, "win_title", "{0} - Instalador v{1}");
            A(es, "sub", "Instalador único · Conserva ajustes · Actualización en 1 clic");
            A(es, "mode_up", "● Detectado v{0}: Haz clic abajo para actualizar a v{1} conservando tus datos");
            A(es, "mode_new", "● Nueva Instalación: Instala en la carpeta y crea accesos directos");
            A(es, "lbl_dir", "Carpeta de instalación:");
            A(es, "browse", "Buscar...");
            A(es, "chk_desk", "Crear/actualizar acceso directo en el Escritorio");
            A(es, "chk_sm", "Crear accesos en Menú Inicio y registro de desinstalación");
            A(es, "chk_fw", "Añadir reglas Firewall de Windows (9600/8081/45678, Admin)");
            A(es, "chk_launch_up", "Abrir tras actualizar");
            A(es, "chk_launch_new", "Abrir tras instalar");
            A(es, "st_ready_up", "Listo para actualizar.");
            A(es, "st_ready_new", "Listo para instalar.");
            A(es, "btn_up", "Actualizar a v{0}");
            A(es, "btn_inst", "Instalar Ahora");
            A(es, "cancel", "Cancelar");
            A(es, "bad_dir", "Elige una carpeta válida.");
            A(es, "tip", "Aviso");
            A(es, "st1", "1/5 Cerrando procesos anteriores...");
            A(es, "st2", "2/5 Extrayendo archivos...");
            A(es, "st3", "3/5 Creando accesos directos...");
            A(es, "st4", "4/5 Configurando Firewall...");
            A(es, "st5_up", "5/5 ¡Actualizado a v{0}!");
            A(es, "st5_new", "5/5 ¡Instalación completada (v{0})!");
            A(es, "msg_up", "¡Actualizado a v{0} correctamente!\r\nCarpeta: {1}");
            A(es, "msg_new", "¡Instalación completada!\r\nCarpeta: {0}");
            A(es, "ttl_up", "Actualizado");
            A(es, "ttl_new", "Instalado");
            A(es, "st_err", "Error durante la instalación.");
            A(es, "msg_err", "Error:\r\n{0}");
            A(es, "err", "Error");
            A(es, "lnk_name", "Assetto Corsa LAN Launcher");
            A(es, "lnk_uninst", "Desinstalar");
            all["es"] = es;

            Dictionary<string, string> fr = new Dictionary<string, string>(StringComparer.Ordinal);
            A(fr, "app_name", "Lanceur Steam & LAN Assetto Corsa");
            A(fr, "win_title", "{0} - Installateur v{1}");
            A(fr, "sub", "Installateur autonome · Conserve la config · Mise à jour en 1 clic");
            A(fr, "mode_up", "● v{0} détectée : Cliquez ci-dessous pour passer à v{1}");
            A(fr, "mode_new", "● Nouvelle installation : Installe et crée les raccourcis Windows");
            A(fr, "lbl_dir", "Dossier d'installation :");
            A(fr, "browse", "Ouvrir...");
            A(fr, "chk_desk", "Créer/Mettre à jour le raccourci Bureau");
            A(fr, "chk_sm", "Créer les raccourcis Menu Démarrer & entrée Désinstaller");
            A(fr, "chk_fw", "Autoriser les ports Pare-feu (9600/8081/45678, Admin)");
            A(fr, "chk_launch_up", "Lancer après mise à jour");
            A(fr, "chk_launch_new", "Lancer après installation");
            A(fr, "st_ready_up", "Prêt à mettre à jour.");
            A(fr, "st_ready_new", "Prêt à installer.");
            A(fr, "btn_up", "Mettre à jour v{0}");
            A(fr, "btn_inst", "Installer");
            A(fr, "cancel", "Annuler");
            A(fr, "bad_dir", "Choisissez un dossier valide.");
            A(fr, "tip", "Info");
            A(fr, "st1", "1/5 Fermeture des processus existants...");
            A(fr, "st2", "2/5 Extraction des fichiers...");
            A(fr, "st3", "3/5 Création des raccourcis...");
            A(fr, "st4", "4/5 Règles du Pare-feu...");
            A(fr, "st5_up", "5/5 Mis à jour vers v{0} !");
            A(fr, "st5_new", "5/5 Installation terminée (v{0}) !");
            A(fr, "msg_up", "Mis à jour vers v{0} !\r\nDossier : {1}");
            A(fr, "msg_new", "Installation réussie !\r\nDossier : {0}");
            A(fr, "ttl_up", "Mise à jour réussie");
            A(fr, "ttl_new", "Installation réussie");
            A(fr, "st_err", "Erreur lors de l'installation.");
            A(fr, "msg_err", "Échec :\r\n{0}");
            A(fr, "err", "Erreur");
            A(fr, "lnk_name", "Assetto Corsa LAN Launcher");
            A(fr, "lnk_uninst", "Désinstaller");
            all["fr"] = fr;

            Dictionary<string, string> de = new Dictionary<string, string>(StringComparer.Ordinal);
            A(de, "app_name", "Assetto Corsa Steam & LAN Launcher");
            A(de, "win_title", "{0} - Setup v{1}");
            A(de, "sub", "Einzeldatei-Installer · Behält Einstellungen · 1-Klick-Upgrade");
            A(de, "mode_up", "● v{0} gefunden: Klicken für Upgrade auf v{1} (Einstellungen bleiben)");
            A(de, "mode_new", "● Neuinstallation: Installiert in Zielordner & erstellt Verknüpfungen");
            A(de, "lbl_dir", "Installationsordner:");
            A(de, "browse", "Wählen...");
            A(de, "chk_desk", "Desktop-Verknüpfung erstellen/aktualisieren");
            A(de, "chk_sm", "Startmenü-Verknüpfungen & Deinstallation registrieren");
            A(de, "chk_fw", "Windows-Firewall-Regeln hinzufügen (9600/8081/45678, Admin)");
            A(de, "chk_launch_up", "Nach Upgrade direkt starten");
            A(de, "chk_launch_new", "Nach Installation direkt starten");
            A(de, "st_ready_up", "Bereit für Upgrade.");
            A(de, "st_ready_new", "Bereit zur Installation.");
            A(de, "btn_up", "Upgrade auf v{0}");
            A(de, "btn_inst", "Jetzt Installieren");
            A(de, "cancel", "Abbrechen");
            A(de, "bad_dir", "Bitte gültigen Ordner wählen.");
            A(de, "tip", "Hinweis");
            A(de, "st1", "1/5 Beende laufenden Launcher...");
            A(de, "st2", "2/5 Entpacke Programmdateien...");
            A(de, "st3", "3/5 Erstelle Verknüpfungen...");
            A(de, "st4", "4/5 Konfiguriere Firewall...");
            A(de, "st5_up", "5/5 Upgrade auf v{0} fertig!");
            A(de, "st5_new", "5/5 Installation fertig (v{0})!");
            A(de, "msg_up", "Erfolgreich auf v{0} aktualisiert!\r\nOrdner: {1}");
            A(de, "msg_new", "Installation erfolgreich!\r\nOrdner: {0}");
            A(de, "ttl_up", "Upgrade Fertig");
            A(de, "ttl_new", "Installation Fertig");
            A(de, "st_err", "Fehler bei der Installation.");
            A(de, "msg_err", "Fehlgeschlagen:\r\n{0}");
            A(de, "err", "Fehler");
            A(de, "lnk_name", "Assetto Corsa LAN Launcher");
            A(de, "lnk_uninst", "Deinstallieren");
            all["de"] = de;

            Dictionary<string, string> it = new Dictionary<string, string>(StringComparer.Ordinal);
            A(it, "app_name", "Launcher Steam e LAN Assetto Corsa");
            A(it, "win_title", "{0} - Programma di Installazione v{1}");
            A(it, "sub", "Installer standalone · Conserva impostazioni · Aggiornamento 1-clic");
            A(it, "mode_up", "● Rilevata v{0}: Clicca sotto per aggiornare a v{1} mantenendo i dati");
            A(it, "mode_new", "● Nuova installazione: Installa nella cartella e crea collegamenti");
            A(it, "lbl_dir", "Cartella di installazione:");
            A(it, "browse", "Sfoglia...");
            A(it, "chk_desk", "Crea/aggiorna collegamento sul Desktop");
            A(it, "chk_sm", "Crea collegamenti Menu Start e voce di disinstallazione");
            A(it, "chk_fw", "Aggiungi regole Firewall Windows (9600/8081/45678, Admin)");
            A(it, "chk_launch_up", "Avvia al termine dell'aggiornamento");
            A(it, "chk_launch_new", "Avvia al termine dell'installazione");
            A(it, "st_ready_up", "Pronto per l'aggiornamento.");
            A(it, "st_ready_new", "Pronto per l'installazione.");
            A(it, "btn_up", "Aggiorna a v{0}");
            A(it, "btn_inst", "Installa Ora");
            A(it, "cancel", "Annulla");
            A(it, "bad_dir", "Seleziona una cartella valida.");
            A(it, "tip", "Avviso");
            A(it, "st1", "1/5 Chiusura processi in corso...");
            A(it, "st2", "2/5 Estrazione file...");
            A(it, "st3", "3/5 Creazione collegamenti...");
            A(it, "st4", "4/5 Configurazione Firewall...");
            A(it, "st5_up", "5/5 Aggiornato a v{0}!");
            A(it, "st5_new", "5/5 Installazione completata (v{0})!");
            A(it, "msg_up", "Aggiornato con successo a v{0}!\r\nCartella: {1}");
            A(it, "msg_new", "Installazione riuscita!\r\nCartella: {0}");
            A(it, "ttl_up", "Aggiornamento Riuscito");
            A(it, "ttl_new", "Installazione Riuscita");
            A(it, "st_err", "Errore durante l'installazione.");
            A(it, "msg_err", "Installazione fallita:\r\n{0}");
            A(it, "err", "Errore");
            A(it, "lnk_name", "Assetto Corsa LAN Launcher");
            A(it, "lnk_uninst", "Disinstalla");
            all["it"] = it;

            Dictionary<string, string> pt = new Dictionary<string, string>(StringComparer.Ordinal);
            A(pt, "app_name", "Launcher Steam e LAN Assetto Corsa");
            A(pt, "win_title", "{0} - Instalador v{1}");
            A(pt, "sub", "Instalador único · Mantém configurações · Atualização em 1 clique");
            A(pt, "mode_up", "● v{0} detectada: Clique abaixo para atualizar para v{1}");
            A(pt, "mode_new", "● Nova Instalação: Instala na pasta abaixo e cria atalhos");
            A(pt, "lbl_dir", "Pasta de instalação:");
            A(pt, "browse", "Buscar...");
            A(pt, "chk_desk", "Criar/Atualizar atalho na Área de Trabalho");
            A(pt, "chk_sm", "Criar atalhos no Menu Iniciar e registro de desinstalação");
            A(pt, "chk_fw", "Liberar portas no Firewall do Windows (9600/8081/45678, Admin)");
            A(pt, "chk_launch_up", "Abrir após atualizar");
            A(pt, "chk_launch_new", "Abrir após instalar");
            A(pt, "st_ready_up", "Pronto para atualizar.");
            A(pt, "st_ready_new", "Pronto para instalar.");
            A(pt, "btn_up", "Atualizar p/ v{0}");
            A(pt, "btn_inst", "Instalar Agora");
            A(pt, "cancel", "Cancelar");
            A(pt, "bad_dir", "Escolha uma pasta válida.");
            A(pt, "tip", "Aviso");
            A(pt, "st1", "1/5 Encerrando launcher anterior...");
            A(pt, "st2", "2/5 Extraindo arquivos...");
            A(pt, "st3", "3/5 Criando atalhos...");
            A(pt, "st4", "4/5 Configurando Firewall...");
            A(pt, "st5_up", "5/5 Atualizado para v{0}!");
            A(pt, "st5_new", "5/5 Instalação concluída (v{0})!");
            A(pt, "msg_up", "Atualizado com sucesso para v{0}!\r\nPasta: {1}");
            A(pt, "msg_new", "Instalação concluída!\r\nPasta: {0}");
            A(pt, "ttl_up", "Atualizado");
            A(pt, "ttl_new", "Instalado");
            A(pt, "st_err", "Erro durante a instalação.");
            A(pt, "msg_err", "Falha:\r\n{0}");
            A(pt, "err", "Erro");
            A(pt, "lnk_name", "Assetto Corsa LAN Launcher");
            A(pt, "lnk_uninst", "Desinstalar");
            all["pt-BR"] = pt;

            Dictionary<string, string> ru = new Dictionary<string, string>(StringComparer.Ordinal);
            A(ru, "app_name", "Лаунчер Steam и LAN для Assetto Corsa");
            A(ru, "win_title", "{0} - Установщик v{1}");
            A(ru, "sub", "Автономный установщик · Сохраняет настройки · Обновление в 1 клик");
            A(ru, "mode_up", "● Найдена v{0}: нажмите ниже для обновления до v{1} без потери настроек");
            A(ru, "mode_new", "● Новая установка: установит в папку и создаст ярлыки Windows");
            A(ru, "lbl_dir", "Папка установки:");
            A(ru, "browse", "Обзор...");
            A(ru, "chk_desk", "Создать/обновить ярлык на Рабочем столе");
            A(ru, "chk_sm", "Создать ярлыки в меню Пуск и запись удаления");
            A(ru, "chk_fw", "Добавить правила брандмауэра Windows (9600/8081/45678, Админ)");
            A(ru, "chk_launch_up", "Запустить новую версию после обновления");
            A(ru, "chk_launch_new", "Запустить сразу после установки");
            A(ru, "st_ready_up", "Готово к обновлению.");
            A(ru, "st_ready_new", "Готово к установке.");
            A(ru, "btn_up", "Обновить до v{0}");
            A(ru, "btn_inst", "Установить");
            A(ru, "cancel", "Отмена");
            A(ru, "bad_dir", "Укажите действительную папку установки.");
            A(ru, "tip", "Инфо");
            A(ru, "st1", "1/5 Завершение старых процессов...");
            A(ru, "st2", "2/5 Распаковка файлов программы...");
            A(ru, "st3", "3/5 Создание ярлыков и деинсталлятора...");
            A(ru, "st4", "4/5 Настройка правил брандмауэра...");
            A(ru, "st5_up", "5/5 Обновлено до v{0}!");
            A(ru, "st5_new", "5/5 Установка завершена (v{0})!");
            A(ru, "msg_up", "Успешно обновлено до v{0}!\r\nПапка: {1}");
            A(ru, "msg_new", "Установка завершена!\r\nПапка: {0}");
            A(ru, "ttl_up", "Обновлено");
            A(ru, "ttl_new", "Установлено");
            A(ru, "st_err", "Ошибка при установке.");
            A(ru, "msg_err", "Сбой установки:\r\n{0}");
            A(ru, "err", "Ошибка");
            A(ru, "lnk_name", "Assetto Corsa LAN Launcher");
            A(ru, "lnk_uninst", "Удалить лаунчер");
            all["ru"] = ru;

            return all;
        }
    }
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
        [DllImport("shell32.dll")]
        private static extern void SHChangeNotify(uint wEventId, uint uFlags, IntPtr dwItem1, IntPtr dwItem2);

        private static void NotifyStartMenuChanged()
        {
            try { SHChangeNotify(0x08000000, 0x0000, IntPtr.Zero, IntPtr.Zero); }
            catch { }
        }

        private const string AppBrandName = "AC LAN Launcher";

        private static void CleanupLegacyShortcuts(string programsDir, string desktopDir)
        {
            string[] legacy = new string[] { "神力科莎 LAN 启动器", "Assetto Corsa LAN Launcher" };
            for (int i = 0; i < legacy.Length; i++)
            {
                try
                {
                    string dir = Path.Combine(programsDir, legacy[i]);
                    if (Directory.Exists(dir)) Directory.Delete(dir, true);
                }
                catch { }
                try
                {
                    string smLnk = Path.Combine(programsDir, legacy[i] + ".lnk");
                    if (File.Exists(smLnk)) File.Delete(smLnk);
                }
                catch { }
                try
                {
                    string deskLnk = Path.Combine(desktopDir, legacy[i] + ".lnk");
                    if (File.Exists(deskLnk)) File.Delete(deskLnk);
                }
                catch { }
            }
        }

        private const string AppVersion = "3.0.0";
        private const string RegUninstallPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\ACLanLauncher";

        private readonly Color BgDark = Color.FromArgb(18, 20, 26);
        private readonly Color BgCard = Color.FromArgb(27, 30, 38);
        private readonly Color BgInput = Color.FromArgb(37, 41, 54);
        private readonly Color AccentRed = Color.FromArgb(225, 29, 72);
        private readonly Color AccentGreen = Color.FromArgb(16, 185, 129);
        private readonly Color TextPrimary = Color.FromArgb(241, 245, 249);
        private readonly Color TextMuted = Color.FromArgb(148, 163, 184);

        private TextBox _txtDir;
        private ComboBox _cmbLang;
        private Label _lblTitle;
        private Label _lblSub;
        private Label _lblDir;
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
        private bool _updatingLang = false;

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

            Text = SetupI18n.F("win_title", SetupI18n.T("app_name"), AppVersion);
            ClientSize = new Size(564, 430);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            BackColor = BgDark;
            ForeColor = TextPrimary;
            Font = new Font(SetupI18n.IsChinese() ? "Microsoft YaHei UI" : "Segoe UI", 9.5f, FontStyle.Regular);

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

            _lblTitle = new Label();
            _lblTitle.Text = AppBrandName + " v" + AppVersion;
            _lblTitle.Font = new Font(SetupI18n.IsChinese() ? "Microsoft YaHei UI" : "Segoe UI", 12.2f, FontStyle.Bold);
            _lblTitle.ForeColor = TextPrimary;
            _lblTitle.Location = new Point(22, 12);
            _lblTitle.AutoSize = true;
            header.Controls.Add(_lblTitle);

            _lblSub = new Label();
            _lblSub.Text = SetupI18n.T("sub");
            _lblSub.Font = new Font(SetupI18n.IsChinese() ? "Microsoft YaHei UI" : "Segoe UI", 8.4f, FontStyle.Regular);
            _lblSub.ForeColor = TextMuted;
            _lblSub.Location = new Point(24, 44);
            _lblSub.AutoSize = true;
            header.Controls.Add(_lblSub);

            _cmbLang = new ComboBox();
            _cmbLang.Location = new Point(436, 14);
            _cmbLang.Width = 114;
            _cmbLang.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbLang.BackColor = BgInput;
            _cmbLang.ForeColor = TextPrimary;
            _cmbLang.FlatStyle = FlatStyle.Flat;
            for (int i = 0; i < SetupI18n.Names.Length; i++) _cmbLang.Items.Add(SetupI18n.Names[i]);
            _cmbLang.SelectedIndex = SetupI18n.GetIndex(SetupI18n.CurrentLang);
            _cmbLang.SelectedIndexChanged += new EventHandler(delegate(object s, EventArgs e) {
                if (_updatingLang) return;
                int idx = _cmbLang.SelectedIndex;
                if (idx >= 0 && idx < SetupI18n.Codes.Length)
                {
                    SetupI18n.SetLang(SetupI18n.Codes[idx]);
                    ApplySetupLanguage();
                }
            });
            header.Controls.Add(_cmbLang);

            Controls.Add(header);

            _lblModeBanner = new Label();
            _lblModeBanner.Location = new Point(28, 90);
            _lblModeBanner.Size = new Size(516, 24);
            _lblModeBanner.Font = new Font(SetupI18n.IsChinese() ? "Microsoft YaHei UI" : "Segoe UI", 8.8f, FontStyle.Bold);
            if (_isUpgrade)
            {
                _lblModeBanner.ForeColor = AccentGreen;
                _lblModeBanner.Text = SetupI18n.F("mode_up", _oldVersion, AppVersion);
            }
            else
            {
                _lblModeBanner.ForeColor = TextMuted;
                _lblModeBanner.Text = SetupI18n.T("mode_new");
            }
            Controls.Add(_lblModeBanner);

            _lblDir = new Label();
            _lblDir.Text = SetupI18n.T("lbl_dir");
            _lblDir.Location = new Point(28, 122);
            _lblDir.AutoSize = true;
            _lblDir.ForeColor = TextMuted;
            Controls.Add(_lblDir);

            _txtDir = new TextBox();
            _txtDir.Location = new Point(28, 144);
            _txtDir.Width = 420;
            _txtDir.Text = defaultDir;
            _txtDir.BackColor = BgInput;
            _txtDir.ForeColor = TextPrimary;
            _txtDir.BorderStyle = BorderStyle.FixedSingle;
            Controls.Add(_txtDir);

            _btnBrowse = new Button();
            _btnBrowse.Text = SetupI18n.T("browse");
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
            _chkDesktop.Text = SetupI18n.T("chk_desk");
            _chkDesktop.Checked = true;
            _chkDesktop.Location = new Point(28, 186);
            _chkDesktop.AutoSize = true;
            Controls.Add(_chkDesktop);

            _chkStartMenu = new CheckBox();
            _chkStartMenu.Text = SetupI18n.T("chk_sm");
            _chkStartMenu.Checked = true;
            _chkStartMenu.Location = new Point(28, 216);
            _chkStartMenu.AutoSize = true;
            Controls.Add(_chkStartMenu);

            _chkFirewall = new CheckBox();
            _chkFirewall.Text = SetupI18n.T("chk_fw");
            _chkFirewall.Checked = false;
            _chkFirewall.Location = new Point(28, 246);
            _chkFirewall.AutoSize = true;
            Controls.Add(_chkFirewall);

            _chkLaunch = new CheckBox();
            _chkLaunch.Text = _isUpgrade ? SetupI18n.T("chk_launch_up") : SetupI18n.T("chk_launch_new");
            _chkLaunch.Checked = true;
            _chkLaunch.Location = new Point(28, 276);
            _chkLaunch.AutoSize = true;
            Controls.Add(_chkLaunch);

            _lblStatus = new Label();
            _lblStatus.Text = _isUpgrade ? SetupI18n.T("st_ready_up") : SetupI18n.T("st_ready_new");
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
            _btnInstall.Text = _isUpgrade ? SetupI18n.F("btn_up", AppVersion) : SetupI18n.T("btn_inst");
            _btnInstall.Location = new Point(290, 378);
            _btnInstall.Size = new Size(154, 38);
            _btnInstall.FlatStyle = FlatStyle.Flat;
            _btnInstall.FlatAppearance.BorderSize = 0;
            _btnInstall.BackColor = _isUpgrade ? AccentGreen : AccentRed;
            _btnInstall.ForeColor = Color.White;
            _btnInstall.Font = new Font(SetupI18n.IsChinese() ? "Microsoft YaHei UI" : "Segoe UI", 9.5f, FontStyle.Bold);
            _btnInstall.Cursor = Cursors.Hand;
            _btnInstall.Click += new EventHandler(OnInstallClick);
            Controls.Add(_btnInstall);

            _btnCancel = new Button();
            _btnCancel.Text = SetupI18n.T("cancel");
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

        private void ApplySetupLanguage()
        {
            _updatingLang = true;
            try
            {
                Text = SetupI18n.F("win_title", AppBrandName, AppVersion);
                _lblTitle.Text = AppBrandName + " v" + AppVersion;
                _lblSub.Text = SetupI18n.T("sub");
                _lblModeBanner.Text = _isUpgrade ? SetupI18n.F("mode_up", _oldVersion, AppVersion) : SetupI18n.T("mode_new");
                _lblDir.Text = SetupI18n.T("lbl_dir");
                _btnBrowse.Text = SetupI18n.T("browse");
                _chkDesktop.Text = SetupI18n.T("chk_desk");
                _chkStartMenu.Text = SetupI18n.T("chk_sm");
                _chkFirewall.Text = SetupI18n.T("chk_fw");
                _chkLaunch.Text = _isUpgrade ? SetupI18n.T("chk_launch_up") : SetupI18n.T("chk_launch_new");
                _lblStatus.Text = _isUpgrade ? SetupI18n.T("st_ready_up") : SetupI18n.T("st_ready_new");
                _btnInstall.Text = _isUpgrade ? SetupI18n.F("btn_up", AppVersion) : SetupI18n.T("btn_inst");
                _btnCancel.Text = SetupI18n.T("cancel");
            }
            finally
            {
                _updatingLang = false;
            }
        }

        private static string GetShortcutBaseName(bool isUpgrade)
        {
            return AppBrandName;
        }

        private static void SeedInitialLanguageIfNoConfig(string langCode)
        {
            try
            {
                string cfgDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ACLanLauncher");
                string cfgPath = Path.Combine(cfgDir, "config.ini");
                if (!File.Exists(cfgPath))
                {
                    if (!Directory.Exists(cfgDir)) Directory.CreateDirectory(cfgDir);
                    File.WriteAllText(cfgPath, "Language=" + langCode + "\r\n", Encoding.UTF8);
                }
            }
            catch { }
        }

        private void OnInstallClick(object sender, EventArgs e)
        {
            string targetDir = _txtDir.Text.Trim();
            if (string.IsNullOrWhiteSpace(targetDir))
            {
                MessageBox.Show(SetupI18n.T("bad_dir"), SetupI18n.T("tip"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            _btnInstall.Enabled = false;
            _btnBrowse.Enabled = false;
            _txtDir.Enabled = false;
            if (_cmbLang != null) _cmbLang.Enabled = false;

            try
            {
                _lblStatus.Text = SetupI18n.T("st1");
                _progress.Value = 15;
                Application.DoEvents();
                StopRunningLauncher();

                _lblStatus.Text = SetupI18n.T("st2");
                _progress.Value = 40;
                Application.DoEvents();

                if (!Directory.Exists(targetDir)) Directory.CreateDirectory(targetDir);
                string exePath = Path.Combine(targetDir, "ACLanLauncher.exe");
                string icoPath = Path.Combine(targetDir, "app.ico");

                ExtractEmbeddedResource("ACLanLauncher.exe", exePath);
                ExtractEmbeddedResource("app.ico", icoPath);
                SeedInitialLanguageIfNoConfig(SetupI18n.CurrentLang);

                _lblStatus.Text = SetupI18n.T("st3");
                _progress.Value = 70;
                Application.DoEvents();

                string uninstBat = Path.Combine(targetDir, "Uninstall_ACLanLauncher.bat");
                WriteUninstallerBat(uninstBat, targetDir);

                string lnkBase = GetShortcutBaseName(_isUpgrade);
                string desktopDir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                string programsDir = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
                CleanupLegacyShortcuts(programsDir, desktopDir);

                if (_chkDesktop.Checked)
                {
                    string desktopLnk = Path.Combine(desktopDir, lnkBase + ".lnk");
                    CreateShortcut(desktopLnk, exePath, targetDir, exePath + ",0");
                }

                if (_chkStartMenu.Checked)
                {
                    CreateShortcut(Path.Combine(programsDir, lnkBase + ".lnk"), exePath, targetDir, exePath + ",0");
                    NotifyStartMenuChanged();

                    using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RegUninstallPath))
                    {
                        if (key != null)
                        {
                            key.SetValue("DisplayName", AppBrandName);
                            key.SetValue("DisplayVersion", AppVersion);
                            key.SetValue("Publisher", AppBrandName);
                            key.SetValue("InstallLocation", targetDir);
                            key.SetValue("DisplayIcon", exePath + ",0");
                            key.SetValue("UninstallString", "\"" + uninstBat + "\"");
                        }
                    }
                }

                if (_chkFirewall.Checked)
                {
                    _lblStatus.Text = SetupI18n.T("st4");
                    _progress.Value = 85;
                    Application.DoEvents();
                    AddFirewallRules();
                }

                _lblStatus.Text = _isUpgrade ? SetupI18n.F("st5_up", AppVersion) : SetupI18n.F("st5_new", AppVersion);
                _lblStatus.ForeColor = AccentGreen;
                _progress.Value = 100;
                Application.DoEvents();

                MessageBox.Show(
                    _isUpgrade ? SetupI18n.F("msg_up", AppVersion, targetDir) : SetupI18n.F("msg_new", targetDir),
                    _isUpgrade ? SetupI18n.T("ttl_up") : SetupI18n.T("ttl_new"), MessageBoxButtons.OK, MessageBoxIcon.Information);

                if (_chkLaunch.Checked)
                {
                    Process.Start(new ProcessStartInfo(exePath) { WorkingDirectory = targetDir, UseShellExecute = true });
                }
                Close();
            }
            catch (Exception ex)
            {
                _lblStatus.Text = SetupI18n.T("st_err");
                _lblStatus.ForeColor = AccentRed;
                MessageBox.Show(SetupI18n.F("msg_err", ex.Message), SetupI18n.T("err"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                _btnInstall.Enabled = true;
                _btnBrowse.Enabled = true;
                _txtDir.Enabled = true;
                if (_cmbLang != null) _cmbLang.Enabled = true;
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
            if (!string.IsNullOrEmpty(iconPath))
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
            sb.AppendLine("del /f /q \"%USERPROFILE%\\Desktop\\AC LAN Launcher.lnk\" >nul 2>&1");
            sb.AppendLine("del /f /q \"%USERPROFILE%\\Desktop\\神力科莎 LAN 启动器.lnk\" >nul 2>&1");
            sb.AppendLine("del /f /q \"%USERPROFILE%\\Desktop\\Assetto Corsa LAN Launcher.lnk\" >nul 2>&1");
            sb.AppendLine("del /f /q \"%APPDATA%\\Microsoft\\Windows\\Start Menu\\Programs\\AC LAN Launcher.lnk\" >nul 2>&1");
            sb.AppendLine("del /f /q \"%APPDATA%\\Microsoft\\Windows\\Start Menu\\Programs\\神力科莎 LAN 启动器.lnk\" >nul 2>&1");
            sb.AppendLine("del /f /q \"%APPDATA%\\Microsoft\\Windows\\Start Menu\\Programs\\Assetto Corsa LAN Launcher.lnk\" >nul 2>&1");
            sb.AppendLine("rmdir /s /q \"%APPDATA%\\Microsoft\\Windows\\Start Menu\\Programs\\神力科莎 LAN 启动器\" >nul 2>&1");
            sb.AppendLine("rmdir /s /q \"%APPDATA%\\Microsoft\\Windows\\Start Menu\\Programs\\Assetto Corsa LAN Launcher\" >nul 2>&1");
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
                SeedInitialLanguageIfNoConfig(SetupI18n.CurrentLang);

                string uninstBat = Path.Combine(targetDir, "Uninstall_ACLanLauncher.bat");
                helper.WriteUninstallerBat(uninstBat, targetDir);

                string lnkBase = GetShortcutBaseName(helper._isUpgrade);
                string desktopDir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                string programsDir = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
                CleanupLegacyShortcuts(programsDir, desktopDir);

                string desktopLnk = Path.Combine(desktopDir, lnkBase + ".lnk");
                helper.CreateShortcut(desktopLnk, exePath, targetDir, exePath + ",0");

                helper.CreateShortcut(Path.Combine(programsDir, lnkBase + ".lnk"), exePath, targetDir, exePath + ",0");
                NotifyStartMenuChanged();

                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RegUninstallPath))
                {
                    if (key != null)
                    {
                        key.SetValue("DisplayName", AppBrandName);
                        key.SetValue("DisplayVersion", AppVersion);
                        key.SetValue("Publisher", AppBrandName);
                        key.SetValue("InstallLocation", targetDir);
                        key.SetValue("DisplayIcon", exePath + ",0");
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
