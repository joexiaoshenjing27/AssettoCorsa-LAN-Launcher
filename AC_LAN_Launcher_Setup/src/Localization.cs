using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Text;
using System.Globalization;

namespace ACLanLauncher
{
    public class LanguageOption
    {
        public string Code { get; set; }
        public string NativeName { get; set; }
        public string UiFontName { get; set; }

        public LanguageOption(string code, string nativeName, string uiFontName)
        {
            Code = code;
            NativeName = nativeName;
            UiFontName = uiFontName;
        }

        public override string ToString()
        {
            return NativeName;
        }
    }

    public static class I18n
    {
        private static readonly List<LanguageOption> _languages = new List<LanguageOption>
        {
            new LanguageOption("zh-CN", "简体中文 (Chinese Simplified)", "Microsoft YaHei UI"),
            new LanguageOption("zh-TW", "繁體中文 (Chinese Traditional)", "Microsoft JhengHei UI"),
            new LanguageOption("en", "English", "Segoe UI"),
            new LanguageOption("ja", "日本語 (Japanese)", "Yu Gothic UI"),
            new LanguageOption("ko", "한국어 (Korean)", "Malgun Gothic"),
            new LanguageOption("es", "Español (Spanish)", "Segoe UI"),
            new LanguageOption("fr", "Français (French)", "Segoe UI"),
            new LanguageOption("de", "Deutsch (German)", "Segoe UI"),
            new LanguageOption("it", "Italiano (Italian)", "Segoe UI"),
            new LanguageOption("pt-BR", "Português (Brasil)", "Segoe UI"),
            new LanguageOption("ru", "Русский (Russian)", "Segoe UI")
        };

        private static readonly Dictionary<string, Dictionary<string, string>> _tables = InitAllTables();
        private static HashSet<string> _installedFontNames = null;
        private static string _currentLang = "zh-CN";

        public static IList<LanguageOption> SupportedLanguages
        {
            get { return _languages.AsReadOnly(); }
        }

        public static string CurrentLanguage
        {
            get { return _currentLang; }
        }

        public static string DetectSystemLanguage()
        {
            try
            {
                string name = CultureInfo.CurrentUICulture.Name;
                if (string.IsNullOrEmpty(name)) return "en";
                string lower = name.ToLowerInvariant();
                if (lower == "zh-tw" || lower == "zh-hk" || lower == "zh-mo" || lower.Contains("hant")) return "zh-TW";
                if (lower.StartsWith("zh")) return "zh-CN";
                if (lower.StartsWith("ja")) return "ja";
                if (lower.StartsWith("ko")) return "ko";
                if (lower.StartsWith("es")) return "es";
                if (lower.StartsWith("fr")) return "fr";
                if (lower.StartsWith("de")) return "de";
                if (lower.StartsWith("it")) return "it";
                if (lower.StartsWith("pt")) return "pt-BR";
                if (lower.StartsWith("ru")) return "ru";
            }
            catch { }
            return "en";
        }

        public static void SetLanguage(string code)
        {
            if (string.IsNullOrEmpty(code) || !_tables.ContainsKey(code))
            {
                _currentLang = DetectSystemLanguage();
            }
            else
            {
                _currentLang = code;
            }
        }

        public static int GetLanguageIndex(string code)
        {
            for (int i = 0; i < _languages.Count; i++)
            {
                if (string.Equals(_languages[i].Code, code, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }
            return 0;
        }

        public static string GetCodeByIndex(int index)
        {
            if (index >= 0 && index < _languages.Count)
            {
                return _languages[index].Code;
            }
            return "zh-CN";
        }

        public static string[] GetAllLanguageCodes()
        {
            string[] codes = new string[_languages.Count];
            for (int i = 0; i < _languages.Count; i++) codes[i] = _languages[i].Code;
            return codes;
        }

        public static Dictionary<string, string> GetTable(string code)
        {
            if (!string.IsNullOrEmpty(code) && _tables.ContainsKey(code))
            {
                return _tables[code];
            }
            return null;
        }

        public static bool IsCJK()
        {
            return _currentLang == "zh-CN" || _currentLang == "zh-TW" || _currentLang == "ja" || _currentLang == "ko";
        }

        public static string GetUiFontName()
        {
            if (_installedFontNames == null)
            {
                HashSet<string> set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    using (InstalledFontCollection ifc = new InstalledFontCollection())
                    {
                        foreach (FontFamily ff in ifc.Families)
                        {
                            set.Add(ff.Name);
                        }
                    }
                }
                catch { }
                _installedFontNames = set;
            }

            string preferred = "Segoe UI";
            for (int i = 0; i < _languages.Count; i++)
            {
                if (_languages[i].Code == _currentLang)
                {
                    preferred = _languages[i].UiFontName;
                    break;
                }
            }

            if (_installedFontNames.Contains(preferred)) return preferred;
            if (_installedFontNames.Contains("Segoe UI")) return "Segoe UI";
            if (_installedFontNames.Contains("Microsoft YaHei UI")) return "Microsoft YaHei UI";
            return SystemFonts.DefaultFont.Name;
        }

        public static string T(string key)
        {
            if (string.IsNullOrEmpty(key)) return "";
            Dictionary<string, string> tbl;
            string val;
            if (_tables.TryGetValue(_currentLang, out tbl) && tbl.TryGetValue(key, out val)) return val;
            if (_tables.TryGetValue("en", out tbl) && tbl.TryGetValue(key, out val)) return val;
            if (_tables.TryGetValue("zh-CN", out tbl) && tbl.TryGetValue(key, out val)) return val;
            return key;
        }

        public static string F(string key, params object[] args)
        {
            string fmt = T(key);
            if (args == null || args.Length == 0) return fmt;
            try { return string.Format(fmt, args); }
            catch { return fmt; }
        }

        private static void A(Dictionary<string, string> d, string k, string v)
        {
            d[k] = v;
        }

        private static Dictionary<string, Dictionary<string, string>> InitAllTables()
        {
            Dictionary<string, Dictionary<string, string>> all = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            all["zh-CN"] = BuildZhCn();
            all["zh-TW"] = BuildZhTw();
            all["en"] = BuildEn();
            all["ja"] = BuildJa();
            all["ko"] = BuildKo();
            all["es"] = BuildEs();
            all["fr"] = BuildFr();
            all["de"] = BuildDe();
            all["it"] = BuildIt();
            all["pt-BR"] = BuildPtBr();
            all["ru"] = BuildRu();
            ApplyV3Keys(all);
            return all;
        }

        private static void ApplyV3Keys(Dictionary<string, Dictionary<string, string>> all)
        {
            string[][] rows = new string[][]
            {
                new string[] {
                    "zh-CN", "多人联机",
                    "AI 车流仅支持自由跑（练习）模式",
                    "神力科莎联机不支持正赛/排位赛 AI 竞速；若想在排位赛和正赛中与 AI 对手比赛，请使用单机「比赛周末」模式。",
                    "前往单机 AI 比赛周末",
                    "拖放 .zip / .7z / .rar 自动安装",
                    "搜索车辆", "搜索赛道", "暂无预览图", "清空日志", "复制诊断", "已复制",
                    "全部", "{0} / {1}", "确定要删除选中的 {0} 个 MOD 吗？此操作不可撤销。",
                    "加入房间", "创建房间", "关闭游戏", "原版启动器", "重新扫描",
                    "外观与语言", "路径、车手信息与端口", "系统诊断信息",
                    "加入服务器", "探测房间信息", "服务器控制台", "启动服务器", "停止服务器", "进入自建房间",
                    "单人驾驶", "MOD 管理", "设置", "已就绪", "未找到",
                    "{0} 辆车 · {1} 条赛道", "游戏运行中", "运行中",
                    "支持 AI", "无 AI 路线", "{0} 辆 AI · {1}%",
                    "默认涂装", "无匹配项", "搜索 MOD", "暂未安装用户 MOD", "自动检测"
                },
                new string[] {
                    "zh-TW", "多人連線",
                    "AI 車流僅支援自由跑（練習）模式",
                    "神力科莎連線不支援正賽/排位賽 AI 競速；若想在排位賽與正賽中和 AI 對手比賽，請使用單機「比賽週末」模式。",
                    "前往單機 AI 比賽週末",
                    "拖放 .zip / .7z / .rar 自動安裝",
                    "搜尋車輛", "搜尋賽道", "尚無預覽圖", "清空日誌", "複製診斷", "已複製",
                    "全部", "{0} / {1}", "確定要刪除選取的 {0} 個 MOD 嗎？此操作無法復原。",
                    "加入房間", "建立房間", "關閉遊戲", "原版啟動器", "重新掃描",
                    "外觀與語言", "路徑、車手資訊與連接埠", "系統診斷資訊",
                    "加入伺服器", "探測房間資訊", "伺服器主控台", "啟動伺服器", "停止伺服器", "進入自建房間",
                    "單人駕駛", "MOD 管理", "設定", "已就緒", "未找到",
                    "{0} 輛車 · {1} 條賽道", "遊戲執行中", "執行中",
                    "支援 AI", "無 AI 路線", "{0} 輛 AI · {1}%",
                    "預設塗裝", "無符合項目", "搜尋 MOD", "尚未安裝使用者 MOD", "自動偵測"
                },
                new string[] {
                    "en", "Multiplayer",
                    "AI Traffic runs in Practice / Freeroam only",
                    "Assetto Corsa multiplayer does not support racing AI in Qualifying or Race sessions. Use Single-Player Race Weekend for AI opponents in Qualifying and Race.",
                    "Switch to Single-Player AI Weekend",
                    "Drop .zip / .7z / .rar to install",
                    "Search vehicles", "Search circuits", "No preview", "Clear log", "Copy diagnostics", "Copied",
                    "All", "{0} / {1}", "Delete {0} selected MOD(s)? This cannot be undone.",
                    "Join Room", "Host Server", "Close Game", "Original", "Rescan",
                    "Appearance & Language", "Paths, Driver Profile & Ports", "System Diagnostics",
                    "Join Server", "Probe Room Info (HTTP)", "Server Console", "Start Server", "Stop Server", "Join Own Server",
                    "Drive", "MOD Manager", "Settings", "Ready", "Missing",
                    "{0} cars · {1} tracks", "Game active", "Live",
                    "AI spline", "No AI spline", "{0} AI · {1}%",
                    "Default", "No matching items", "Search MODs", "No user MODs installed", "Auto"
                },
                new string[] {
                    "ja", "マルチプレイ",
                    "AI交通はプラクティス（フリーラン）専用です",
                    "Assetto Corsaのマルチプレイは予選・決勝のAIレースに非対応です。AIと予選・決勝で競うにはシングルプレイ「レース週末」をご利用ください。",
                    "シングルAIレース週末へ",
                    ".zip / .7z / .rar をドロップしてインストール",
                    "車両を検索", "コースを検索", "プレビューなし", "ログ消去", "診断をコピー", "コピーしました",
                    "すべて", "{0} / {1}", "選択した {0} 件のMODを削除しますか？元に戻せません。",
                    "ルーム参加", "サーバー作成", "ゲーム終了", "公式ランチャー", "再スキャン",
                    "外観と言語", "パス・ドライバー・ポート設定", "システム診断",
                    "サーバーに参加", "ルーム情報を取得", "サーバー制御とログ", "サーバー起動", "サーバー停止", "自分のサーバーに参加",
                    "ドライブ", "MOD管理", "設定", "準備完了", "未検出",
                    "{0} 台 · {1} コース", "ゲーム起動中", "稼働中",
                    "AI対応", "AI未対応", "AI {0}台 · {1}%",
                    "標準", "一致する項目なし", "MODを検索", "インストール済みMODはありません", "自動検出"
                },
                new string[] {
                    "ko", "멀티플레이",
                    "AI 트래픽은 연습(자유 주행) 모드 전용입니다",
                    "아세토 코르사 멀티플레이는 예선/결승 AI 레이스를 지원하지 않습니다. AI와 예선 및 레이스를 하려면 싱글플레이 '레이스 주말' 모드를 이용하세요.",
                    "싱글 AI 레이스 주말로 이동",
                    ".zip / .7z / .rar 파일을 놓아 설치",
                    "차량 검색", "트랙 검색", "미리보기 없음", "로그 지우기", "진단 복사", "복사됨",
                    "전체", "{0} / {1}", "선택한 {0}개 MOD를 삭제하시겠습니까? 되돌릴 수 없습니다.",
                    "방 참가", "서버 호스트", "게임 종료", "원본 런처", "다시 스캔",
                    "테마 및 언어", "경로, 드라이버 및 포트", "시스템 진단",
                    "서버 참가", "방 정보 조회", "서버 제어 및 콘솔", "서버 시작", "서버 중지", "내 서버 참가",
                    "주행", "MOD 관리", "설정", "준비됨", "없음",
                    "차량 {0} · 트랙 {1}", "게임 실행 중", "실행 중",
                    "AI 지원", "AI 없음", "AI {0}대 · {1}%",
                    "기본", "일치하는 항목 없음", "MOD 검색", "설치된 MOD가 없습니다", "자동 감지"
                },
                new string[] {
                    "es", "Multijugador",
                    "El tráfico IA solo funciona en Práctica / Libre",
                    "El multijugador de Assetto Corsa no admite IA de carrera en Clasificación ni Carrera. Para correr contra IA, usa el modo Fin de Semana en Un Jugador.",
                    "Ir a Fin de Semana IA",
                    "Suelta .zip / .7z / .rar para instalar",
                    "Buscar coches", "Buscar circuitos", "Sin vista previa", "Limpiar log", "Copiar diagnóstico", "Copiado",
                    "Todos", "{0} / {1}", "¿Eliminar {0} MOD(s) seleccionados? Esta acción no se puede deshacer.",
                    "Unirse", "Crear Servidor", "Cerrar Juego", "Original", "Reescanear",
                    "Apariencia e Idioma", "Rutas, Piloto y Puertos", "Diagnóstico del Sistema",
                    "Unirse al Servidor", "Consultar Sala (HTTP)", "Consola del Servidor", "Iniciar Servidor", "Detener Servidor", "Unirse a mi Servidor",
                    "Conducir", "Gestor MOD", "Ajustes", "Listo", "Falta",
                    "{0} coches · {1} circuitos", "Juego activo", "En línea",
                    "Ruta IA", "Sin ruta IA", "{0} IA · {1}%",
                    "Predeterminado", "Sin coincidencias", "Buscar MODs", "No hay MODs instalados", "Auto"
                },
                new string[] {
                    "fr", "Multijoueur",
                    "Le trafic IA fonctionne uniquement en Essais libres",
                    "Le multijoueur d'Assetto Corsa ne gère pas l'IA en Qualifications ni en Course. Pour courir contre l'IA, utilisez le mode Week-end Solo.",
                    "Aller au Week-end IA Solo",
                    "Déposez .zip / .7z / .rar pour installer",
                    "Rechercher voitures", "Rechercher circuits", "Aucun aperçu", "Effacer", "Copier le diagnostic", "Copié",
                    "Tous", "{0} / {1}", "Supprimer {0} MOD(s) sélectionné(s) ? Action irréversible.",
                    "Rejoindre", "Héberger", "Fermer le jeu", "Original", "Rescanner",
                    "Apparence et Langue", "Chemins, Pilote et Ports", "Diagnostic Système",
                    "Rejoindre le Serveur", "Sonder le Salon (HTTP)", "Console Serveur", "Démarrer Serveur", "Arrêter Serveur", "Rejoindre mon Serveur",
                    "Piloter", "Gestion MOD", "Paramètres", "Prêt", "Absent",
                    "{0} voitures · {1} circuits", "Jeu actif", "Actif",
                    "Ligne IA", "Sans IA", "{0} IA · {1}%",
                    "Par défaut", "Aucun résultat", "Rechercher MODs", "Aucun MOD installé", "Auto"
                },
                new string[] {
                    "de", "Mehrspieler",
                    "KI-Verkehr läuft nur im Training / Freeroam",
                    "Assetto Corsa Multiplayer unterstützt keine Renn-KI in Qualifying oder Rennen. Für KI-Gegner im Rennen nutze den Einzelspieler-Rennwochenende-Modus.",
                    "Zum Einzelspieler-KI-Wochenende",
                    ".zip / .7z / .rar zum Installieren ablegen",
                    "Fahrzeuge suchen", "Strecken suchen", "Keine Vorschau", "Log leeren", "Diagnose kopieren", "Kopiert",
                    "Alle", "{0} / {1}", "{0} ausgewählte MOD(s) löschen? Dies kann nicht rückgängig gemacht werden.",
                    "Beitreten", "Server hosten", "Spiel schließen", "Original", "Neu scannen",
                    "Design & Sprache", "Pfade, Fahrerprofil & Ports", "Systemdiagnose",
                    "Server beitreten", "Raum prüfen (HTTP)", "Serverkonsole", "Server starten", "Server stoppen", "Eigenem Server beitreten",
                    "Fahren", "MOD-Manager", "Einstellungen", "Bereit", "Fehlt",
                    "{0} Autos · {1} Strecken", "Spiel aktiv", "Aktiv",
                    "KI-Linie", "Keine KI", "{0} KI · {1}%",
                    "Standard", "Keine Treffer", "MODs suchen", "Keine MODs installiert", "Auto"
                },
                new string[] {
                    "it", "Multigiocatore",
                    "Il traffico IA funziona solo in Prove / Freeroam",
                    "Il multigiocatore di Assetto Corsa non supporta l'IA da gara in Qualifica o Gara. Per sfidare l'IA, usa il Weekend di Gara in Giocatore Singolo.",
                    "Vai al Weekend IA Singolo",
                    "Trascina .zip / .7z / .rar per installare",
                    "Cerca auto", "Cerca circuiti", "Nessuna anteprima", "Pulisci log", "Copia diagnostica", "Copiato",
                    "Tutti", "{0} / {1}", "Eliminare {0} MOD selezionate? Operazione irreversibile.",
                    "Unisciti", "Crea Server", "Chiudi Gioco", "Originale", "Scansiona",
                    "Aspetto e Lingua", "Percorsi, Pilota e Porte", "Diagnostica di Sistema",
                    "Entra nel Server", "Verifica Stanza (HTTP)", "Console Server", "Avvia Server", "Ferma Server", "Entra nel tuo Server",
                    "Guida", "Gestione MOD", "Impostazioni", "Pronto", "Mancante",
                    "{0} auto · {1} circuiti", "Gioco attivo", "Attivo",
                    "Linea IA", "Senza IA", "{0} IA · {1}%",
                    "Predefinita", "Nessun risultato", "Cerca MOD", "Nessuna MOD installata", "Auto"
                },
                new string[] {
                    "pt-BR", "Multijogador",
                    "Tráfego IA funciona apenas em Treino / Livre",
                    "O multijogador do Assetto Corsa não suporta IA de corrida em Classificação ou Corrida. Para correr contra IA, use o modo Fim de Semana Um Jogador.",
                    "Ir para Fim de Semana IA",
                    "Solte .zip / .7z / .rar para instalar",
                    "Buscar carros", "Buscar pistas", "Sem prévia", "Limpar log", "Copiar diagnóstico", "Copiado",
                    "Todos", "{0} / {1}", "Excluir {0} MOD(s) selecionado(s)? Ação irreversível.",
                    "Entrar", "Criar Servidor", "Fechar Jogo", "Original", "Reescanear",
                    "Aparência e Idioma", "Caminhos, Piloto e Portas", "Diagnóstico do Sistema",
                    "Entrar no Servidor", "Consultar Sala (HTTP)", "Console do Servidor", "Iniciar Servidor", "Parar Servidor", "Entrar no Meu Servidor",
                    "Pilotar", "Gerenciar MODs", "Configurações", "Pronto", "Ausente",
                    "{0} carros · {1} pistas", "Jogo ativo", "Ativo",
                    "Linha IA", "Sem IA", "{0} IA · {1}%",
                    "Padrão", "Sem resultados", "Buscar MODs", "Nenhum MOD instalado", "Auto"
                },
                new string[] {
                    "ru", "Сетевая игра",
                    "ИИ-трафик работает только в режиме Практики",
                    "Мультиплеер Assetto Corsa не поддерживает гоночный ИИ в квалификации и гонке. Для гонок с ИИ используйте одиночный режим «Гоночный уик-энд».",
                    "Перейти к одиночному уик-энду с ИИ",
                    "Перетащите .zip / .7z / .rar для установки",
                    "Поиск авто", "Поиск трасс", "Нет превью", "Очистить", "Копировать диагностику", "Скопировано",
                    "Все", "{0} / {1}", "Удалить выбранные ({0}) моды? Это действие необратимо.",
                    "Войти", "Создать сервер", "Закрыть игру", "Оригинал", "Сканировать",
                    "Внешний вид и язык", "Пути, профиль и порты", "Диагностика системы",
                    "Подключиться", "Проверить комнату (HTTP)", "Консоль сервера", "Запустить сервер", "Остановить сервер", "Войти на свой сервер",
                    "Заезд", "Менеджер MOD", "Настройки", "Готово", "Нет",
                    "{0} авто · {1} трасс", "Игра активна", "В сети",
                    "Путь ИИ", "Без ИИ", "{0} ИИ · {1}%",
                    "По умолчанию", "Ничего не найдено", "Поиск MOD", "Нет установленных MOD", "Авто"
                }
            };

            string[] keys = new string[] {
                "nav.multiplayer",
                "host.ai_freeroam_only_title",
                "host.ai_freeroam_only_desc",
                "host.btn_go_sp_weekend",
                "ui.drop_overlay",
                "ui.search_cars",
                "ui.search_tracks",
                "ui.no_preview",
                "ui.clear_log",
                "ui.copy_diag",
                "ui.copied",
                "filter.all",
                "ui.mods_count",
                "mods.delete_confirm_msg",
                "mp.tab_join",
                "mp.tab_host",
                "top.btn_close_game",
                "top.btn_original",
                "top.btn_rescan",
                "set.card_appearance",
                "set.card_paths",
                "set.card_diag",
                "join.btn_join",
                "join.btn_probe",
                "host.card_console",
                "host.btn_start",
                "host.btn_stop",
                "host.btn_join_own",
                "ui.nav_drive",
                "ui.nav_mods",
                "ui.nav_settings",
                "ui.status_ready",
                "ui.status_missing",
                "ui.library_summary",
                "ui.game_running_tag",
                "ui.server_live",
                "ui.ai_spline_ok",
                "ui.ai_spline_none",
                "ui.ai_grid_summary",
                "ui.default_skin",
                "ui.no_matches",
                "ui.search_mods",
                "ui.no_mods",
                "ui.btn_auto"
            };

            for (int r = 0; r < rows.Length; r++)
            {
                string code = rows[r][0];
                Dictionary<string, string> tbl;
                if (!all.TryGetValue(code, out tbl)) continue;
                for (int k = 0; k < keys.Length && (k + 1) < rows[r].Length; k++)
                {
                    if (!tbl.ContainsKey(keys[k]))
                    {
                        tbl[keys[k]] = rows[r][k + 1];
                    }
                }
            }
        }

        private static Dictionary<string, string> BuildZhCn()
        {
            Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.Ordinal);
            A(d, "app.title", "神力科莎 Steam & 本地联机启动器 v{0}");
            A(d, "app.sidebar_sub", "神力科莎启动器 v{0}");
            A(d, "nav.home", "  主页 · 单人游戏");
            A(d, "nav.mods", "  MOD 浏览与管理");
            A(d, "nav.lan", "  本地联机 (加入/主持)");
            A(d, "nav.settings", "  启动器设置");
            A(d, "side.launch_steam", "通过 Steam 启动原版");
            A(d, "side.launch_orig", "打开原版启动器");
            A(d, "side.drag_hint", "支持直接拖入 MOD / AI 补丁包");
            A(d, "status.detecting", "正在检测游戏...");
            A(d, "status.detected", "● 已检测到神力科莎 (Steam)");
            A(d, "status.not_found", "● 未检测到游戏目录，请在“启动器设置”中指定");
            A(d, "top.ip_banner", "本机局域网 IP: {0}");

            A(d, "origin.base", "自带");
            A(d, "origin.dlc", "DLC");
            A(d, "origin.mod", "MOD");
            A(d, "origin.filter_all", "全部来源");
            A(d, "origin.filter_base", "仅游戏自带");
            A(d, "origin.filter_dlc", "仅官方 DLC");
            A(d, "origin.filter_mod", "仅用户 MOD");
            A(d, "legend.prefix", "图例：");
            A(d, "legend.base", "自带");
            A(d, "legend.dlc", "官方DLC");
            A(d, "legend.mod", "用户MOD");
            A(d, "car.missing_local", "{0} (本机未安装)");

            A(d, "common.not_configured", "未配置");
            A(d, "common.available", "可用");
            A(d, "common.not_found", "未找到");
            A(d, "common.tip", "提示");
            A(d, "common.error", "错误");
            A(d, "common.warning", "警告");
            A(d, "common.cancel", "取消");
            A(d, "common.close", "关闭");
            A(d, "common.unknown", "未知");
            A(d, "common.yes", "有");
            A(d, "common.no", "无");
            A(d, "common.on", "开");
            A(d, "common.off", "关");
            A(d, "common.ok_status", "OK");
            A(d, "common.missing", "缺失");

            A(d, "btn.game_running_close", "游戏已启动（点击关闭游戏）");
            A(d, "btn.game_running_short", "游戏已启动（点击关闭）");

            A(d, "home.card_drive", "车辆、赛道与比赛阶段");
            A(d, "home.lbl_car", "选择车辆");
            A(d, "home.lbl_skin", "涂装 (Skin)");
            A(d, "home.lbl_track", "选择地图 / 赛道布局");
            A(d, "home.lbl_mode", "比赛阶段 / 模式");
            A(d, "home.mode.0", "最快圈速 (Hotlap)");
            A(d, "home.mode.1", "练习赛 (Practice)");
            A(d, "home.mode.2", "冲刺赛 (Sprint Race)");
            A(d, "home.mode.3", "正赛 (Race)");
            A(d, "home.mode.4", "完整比赛周末 (练习 + 排位 + 正赛)");
            A(d, "home.lbl_practice_min", "练习时长(分)");
            A(d, "home.lbl_qualify_min", "排位时长(分)");
            A(d, "home.lbl_race_laps", "正赛/冲刺圈数");
            A(d, "home.lbl_ai_count", "AI 对手数量");
            A(d, "home.lbl_ai_level", "AI 难度 (%)");
            A(d, "home.lbl_weather", "天气");
            A(d, "home.weather.0", "3_clear (晴朗)");
            A(d, "home.weather.1", "4_mid_clear (少云)");
            A(d, "home.weather.2", "5_light_clouds (微云)");
            A(d, "home.weather.3", "6_mid_clouds (多云)");
            A(d, "home.weather.4", "7_heavy_clouds (阴天)");
            A(d, "home.lbl_time", "时间段");
            A(d, "home.time.0", "09:30 (早晨)");
            A(d, "home.time.1", "13:00 (正午)");
            A(d, "home.time.2", "16:30 (午后)");
            A(d, "home.time.3", "17:45 (黄昏)");
            A(d, "home.btn_start", "开始本地单人游戏 (acs.exe)");
            A(d, "home.card_rules", "难度、辅助与真实系统设置");
            A(d, "home.lbl_abs", "ABS 防抱死系统");
            A(d, "home.lbl_tc", "牵引力控制 (TC)");
            A(d, "home.assist.0", "关闭 (Off)");
            A(d, "home.assist.1", "原厂设定 (Factory)");
            A(d, "home.assist.2", "强制开启 (On)");
            A(d, "home.lbl_tyre_wear", "轮胎磨损倍率 (%) [0=关闭]");
            A(d, "home.lbl_fuel_rate", "油量消耗倍率 (%) [0=关闭]");
            A(d, "home.lbl_damage", "碰撞与车损倍率 (%) [0=无损]");
            A(d, "home.lbl_tyres_out", "超出赛道允许出界轮胎数");
            A(d, "home.chk_penalties", "启用超出赛道限制惩罚 (切弯/出界判罚)");
            A(d, "home.chk_stability", "启用车身稳定控制 (Stability Control)");
            A(d, "home.chk_autoclutch", "启用自动离合 (Auto Clutch)");
            A(d, "home.chk_autoshifter", "启用自动换挡 (Auto Shifter)");
            A(d, "home.chk_blankets", "启用暖胎毯 (出站即达工作胎温)");
            A(d, "home.lbl_presets", "快捷难度预设：");
            A(d, "home.btn_preset_gamer", "新手友好");
            A(d, "home.btn_preset_balanced", "标准拟真");
            A(d, "home.btn_preset_pro", "硬核 Pro");
            A(d, "home.btn_rescan", "重新扫描车辆与赛道库");
            A(d, "home.rescan_done_msg", "扫描完成：共 {0} 辆车、{1} 条赛道布局。");
            A(d, "home.rescan_done_title", "扫描完成");
            A(d, "home.card_stats", "游戏内容统计");
            A(d, "home.stats_text", "游戏路径：{0}    |    联机服务端 (acServer.exe)：{1}\r\n车辆库：共 {2} 辆（自带 {3} / 官方DLC {4} / 用户MOD {5}）    |    赛道库：共 {6} 条布局（自带 {7} / 官方DLC {8} / 用户MOD {9}）");

            A(d, "mods.card_list", "已安装的用户 MOD 管理（支持安装与删除）");
            A(d, "mods.drop_banner", "将 MOD / AssettoServer / CSP 压缩包 (.zip/.7z/.rar) 拖入窗口或点击此处自动识别安装");
            A(d, "mods.filter.0", "全部 MOD");
            A(d, "mods.filter.1", "仅车辆 MOD");
            A(d, "mods.filter.2", "仅赛道 MOD");
            A(d, "mods.btn_export", "导出为 ZIP");
            A(d, "mods.btn_open_folder", "打开目录");
            A(d, "mods.btn_delete", "删除 MOD");
            A(d, "mods.col_type", "类型");
            A(d, "mods.col_name", "MOD 名称");
            A(d, "mods.col_id", "文件夹 ID");
            A(d, "mods.col_author", "作者");
            A(d, "mods.type_car", "车辆 MOD");
            A(d, "mods.type_track", "赛道 MOD");
            A(d, "mods.type_car_patch", "车辆补丁/涂装");
            A(d, "mods.type_track_patch", "赛道补丁");
            A(d, "mods.author_patch", "补丁包");
            A(d, "mods.author_unknown", "未知作者");
            A(d, "mods.count_initial", "共扫描到 0 个用户 MOD（安全保护：列表仅显示用户 MOD，不会误删游戏自带和官方 DLC）");
            A(d, "mods.count_fmt", "共 {0} 个用户 MOD（当前显示 {1} 个）| 支持按住 Ctrl/Shift 多选后一键导出为 ZIP 分享给好友");
            A(d, "mods.card_sites", "神力科莎热门 MOD 网站");
            A(d, "mods.site.0.title", "Overtake.gg (原 RaceDepartment)");
            A(d, "mods.site.0.desc", "全球最大神力科莎综合 MOD 社区，车辆/赛道/涂装/插件最全");
            A(d, "mods.site.1.title", "Assetto World");
            A(d, "mods.site.1.desc", "界面清爽、免注册高速下载的海量车辆与赛道 MOD 库");
            A(d, "mods.site.2.title", "Vosán (漂移专精)");
            A(d, "mods.site.2.desc", "漂移车包、山道与漂移赛道最全的热门 MOD 站");
            A(d, "mods.site.3.title", "Shutoko Revival Project (首都高)");
            A(d, "mods.site.3.desc", "神力科莎最火的东京首都高联机高速巡航地图");
            A(d, "mods.site.4.title", "Race Sim Studio (RSS)");
            A(d, "mods.site.4.desc", "顶级 F1 / GT3 / 方程式高精度赛车 MOD 团队");
            A(d, "mods.site.5.title", "VRC Modding Team");
            A(d, "mods.site.5.desc", "高品质耐力赛、原型车与经典方程式 MOD");
            A(d, "mods.site.6.title", "Assetto Corsa Club");
            A(d, "mods.site.6.desc", "经典老牌免费车辆与赛道 MOD 精选集合");
            A(d, "mods.open_browser_err", "无法打开浏览器：\r\n{0}");
            A(d, "mods.ofd_title", "选择神力科莎 MOD 压缩包");
            A(d, "mods.ofd_filter", "MOD 压缩包 (*.zip;*.7z;*.rar)|*.zip;*.7z;*.rar|ZIP 压缩包 (*.zip)|*.zip");
            A(d, "mods.export_none", "请先在列表中选中 1 个或多个要导出的 MOD（按住 Ctrl 或 Shift 可多选）。");
            A(d, "mods.export_dir_missing", "所选 MOD 目录不存在，请刷新列表后重试。");
            A(d, "mods.export_sfd_title", "导出 MOD 压缩包（可直接分享给好友拖入启动器安装）");
            A(d, "mods.export_sfd_filter", "ZIP 压缩包 (*.zip)|*.zip");
            A(d, "mods.export_ok_msg", "成功导出 {0} 个 MOD 到压缩包：\r\n{1}\r\n\r\n好友收到此 ZIP 后，直接拖入本启动器窗口即可一键安装！\r\n是否立即打开导出文件所在文件夹？");
            A(d, "mods.export_ok_title", "导出成功");
            A(d, "mods.export_err_msg", "导出 MOD 压缩包失败：\r\n{0}");
            A(d, "mods.export_err_title", "导出失败");
            A(d, "mods.open_none", "请先在列表中选中一个 MOD。");
            A(d, "mods.del_none", "请先在列表中选中要删除的 MOD。");
            A(d, "mods.del_confirm_msg", "确定要永久删除以下 MOD 吗？\r\n\r\n类型：{0}\r\n名称：{1}\r\n目录：{2}");
            A(d, "mods.del_confirm_title", "确认删除 MOD");
            A(d, "mods.del_done_msg", "已成功删除 MOD：{0}");
            A(d, "mods.del_done_title", "删除完成");
            A(d, "mods.del_err_msg", "删除 MOD 失败（请确认游戏未在运行中）：\r\n{0}");
            A(d, "mods.del_err_title", "删除失败");

            A(d, "lan.tab_join", "  加入局域网房间  ");
            A(d, "lan.tab_host", "  主持局域网房间 (主机设置)  ");
            A(d, "join.card_list", "自动发现的局域网房间（显示每个服务器使用的 MOD / DLC 名称）");
            A(d, "join.btn_refresh", "刷新房间列表");
            A(d, "join.btn_refreshing", "正在搜索...");
            A(d, "join.col_room", "房间名称");
            A(d, "join.col_ip", "房主 IP");
            A(d, "join.col_port", "端口");
            A(d, "join.col_track", "赛道");
            A(d, "join.col_tags", "使用的 MOD / DLC 名称");
            A(d, "join.col_cars", "允许车辆 ID");
            A(d, "join.col_pwd", "密码");
            A(d, "join.card_direct", "加入房间 / 直连设置 (局域网 / Radmin VPN / ZeroTier)");
            A(d, "join.chk_autoshifter", "进房时启用自动换挡 (Auto Shifter)");
            A(d, "join.lbl_ip", "房主 IP 地址");
            A(d, "join.lbl_port", "游戏端口");
            A(d, "join.lbl_http_port", "HTTP 端口");
            A(d, "join.btn_probe", "探测房间信息 (HTTP)");
            A(d, "join.lbl_pwd", "房间密码 (如无留空)");
            A(d, "join.lbl_car", "选择出战车辆（含 自带 / DLC / MOD 图标标注）");
            A(d, "join.btn_join", "立即直连加入比赛 (acs.exe)");
            A(d, "join.detail_default", "提示：点击上方自动发现的房间，或输入房主 IP 后点击“探测房间信息”，即可查看所需 MOD/DLC 并一键进房。\r\n若房主开启了【AI 车流模式】，进房玩家无需装服务端，只需点击右侧按钮装好 CSP 补丁即可！");
            A(d, "join.btn_ai_guide", "进 AI 房必看：CSP 安装向导");
            A(d, "join.searching_detail", "正在向局域网发送房间搜索请求，请稍候...");
            A(d, "join.refresh_found", "刷新完成！共发现 {0} 个局域网房间，点击上方列表中的房间即可选中并一键加入。");
            A(d, "join.refresh_none", "刷新完成：暂未自动发现局域网房间（如房主已开服，请确认同网段/放行防火墙，或在下方输入房主 IP 点“探测房间信息”）。");
            A(d, "join.selected_fmt", "已选中房间：{0} | 赛道：{1} | 最大人数：{2}\r\n所需内容：{3}");
            A(d, "join.probe_enter_ip", "请输入房主 IP 地址。");
            A(d, "join.probe_unknown_room", "未知房间");
            A(d, "join.probe_ok_fmt", "探测成功！房间：{0} | 赛道：{1} | 在线人数：{2}/{3}\r\n所需内容：{4}");
            A(d, "join.probe_fail_detail", "探测失败：无法连接到 {0}:{1}");
            A(d, "join.probe_fail_msg", "无法探测到房间信息：\r\n{0}");
            A(d, "join.probe_fail_title", "探测失败");
            A(d, "join.select_car", "请选择一辆出战车辆。");
            A(d, "join.missing_car_msg", "本机未安装车辆：{0}，继续直连可能会报错，是否继续？");
            A(d, "join.missing_car_title", "缺少车辆");
            A(d, "join.unreachable_msg", "无法连接到服务器 http://{0}:{1}/INFO。\r\n请确认：\r\n1. 房主已成功开启服务器\r\n2. 房主已在“启动器设置”点击一键放行防火墙端口\r\n3. 房主 IP 地址填写正确\r\n\r\n是否仍要强行尝试连接？");
            A(d, "join.unreachable_title", "服务器未响应");
            A(d, "room.base_only", "仅游戏自带 (无额外DLC/MOD)");
            A(d, "room.tag_track_prefix", "赛道:");
            A(d, "room.tag_ai_prefix", "[AI车流·需CSP] ");

            A(d, "host.card_room", "房间基础信息、赛道与允许车辆");
            A(d, "host.lbl_room_name", "房间名称");
            A(d, "host.default_room_name", "{0} 的神力科莎联机房");
            A(d, "host.lbl_max_clients", "玩家人数");
            A(d, "host.chk_use_pwd", "设置服务器密码");
            A(d, "host.chk_show_pwd", "显示密码");
            A(d, "host.lbl_track", "选择地图 / 赛道布局（含图标标注）");
            A(d, "host.lbl_port", "UDP/TCP 端口");
            A(d, "host.lbl_http_port", "HTTP 端口");
            A(d, "host.lbl_weather", "天气");
            A(d, "host.lbl_time", "时间段");
            A(d, "host.lbl_cars", "允许车辆（点击行勾选/取消，支持搜索与来源筛选）");
            A(d, "host.mod_warn_has", "已选车辆：{0} 辆 | ⚠ 包含用户 MOD，好友必须安装相同 MOD 才能进房");
            A(d, "host.mod_warn_clean", "已选车辆：{0} 辆 | 所选内容均为官方自带 / DLC");
            A(d, "host.card_rules", "联机比赛阶段、AI 车流与物理规则");
            A(d, "host.lbl_mode", "比赛阶段模式");
            A(d, "host.mode.0", "自由练习赛 (仅练习)");
            A(d, "host.mode.1", "冲刺赛 (短圈数正赛)");
            A(d, "host.mode.2", "标准正赛 (练习 + 正赛)");
            A(d, "host.mode.3", "完整比赛周末 (练习 + 排位 + 正赛)");
            A(d, "host.lbl_practice", "练习(分)");
            A(d, "host.lbl_qualify", "排位(分)");
            A(d, "host.lbl_laps", "正赛圈");
            A(d, "host.lbl_abs", "ABS 允许规则");
            A(d, "host.lbl_tc", "TC 牵引力控制规则");
            A(d, "host.assist.0", "禁用 (0)");
            A(d, "host.assist.1", "原厂允许 (1)");
            A(d, "host.assist.2", "强制开启 (2)");
            A(d, "host.lbl_tyre_wear", "轮胎磨损(%)");
            A(d, "host.lbl_fuel_rate", "油量消耗(%)");
            A(d, "host.lbl_damage", "碰撞车损(%)");
            A(d, "host.lbl_tyres_out", "出界允许胎数");
            A(d, "host.chk_stability", "稳定控制");
            A(d, "host.chk_autoclutch", "自动离合");
            A(d, "host.chk_autoshifter", "自动换挡");
            A(d, "host.chk_blankets", "暖胎毯");
            A(d, "host.lbl_engine", "联机服务端引擎");
            A(d, "host.engine.0", "官方服务端 (acServer - 纯真人)");
            A(d, "host.engine.1", "AssettoServer (AI 车流，需 CSP)");
            A(d, "host.lbl_ai_diff", "AI 难度(按玩家水平)");
            A(d, "host.ai_diff.0", "新手轻松 (65 km/h)");
            A(d, "host.ai_diff.1", "普通标准 (95 km/h)");
            A(d, "host.ai_diff.2", "进阶熟练 (125 km/h)");
            A(d, "host.ai_diff.3", "硬核穿梭 (155 km/h)");
            A(d, "host.lbl_ai_count", "AI 数量");
            A(d, "host.ai_status_off", "当前：纯真人联机。想加 AI 人机车流？点右侧【AI 人机安装教程】一键部署 →");
            A(d, "host.ai_status_no_srv", "⚠ 尚未绑定 AssettoServer！下载后点右侧【AI 人机安装教程】一键自动安装 →");
            A(d, "host.ai_status_no_csp", "⚠ 服务端已就绪，但本机尚未安装 CSP 补丁！请点右侧按钮一键安装 CSP →");
            A(d, "host.ai_status_no_trk", "⚠ 当前赛道缺少 AI 路线 (fast_lane.ai)，请更换自带/DLC 赛道或首都高 SRP 含 AI 图");
            A(d, "host.ai_status_ready", "✔ AI 车流环境已就绪（服务端 + CSP + 赛道 AI 路线齐全，赛程已锁定为无限练习）");
            A(d, "host.btn_ai_guide", "AI 人机安装教程 / 一键导入");
            A(d, "host.btn_start_srv", "启动本地联机房");
            A(d, "host.btn_stop_srv", "停止房间");
            A(d, "host.btn_join_own", "本机一键加入");
            A(d, "host.card_console", "房主出战车辆与服务器日志");
            A(d, "host.lbl_my_car", "本机加入时驾驶的车辆：");
            A(d, "host.btn_copy_ip", "复制我的局域网 IP ({0})");
            A(d, "host.log_copied_ip", "[提示] 已复制本机局域网 IP: {0}");
            A(d, "host.log_waiting", "等待启动本地联机服务器...\r\n提示：点击“启动本地联机房”将弹出确认框，确认后启动 acServer.exe 并开启局域网广播。\r\n");
            A(d, "host.log_cleaned_procs", "[系统] 已自动清理 {0} 个后台残留的旧服务端进程，释放联机端口。");
            A(d, "host.log_starting", "[系统] 正在启动本地联机房：{0} (端口 {1}/{2})");
            A(d, "host.log_stopped", "[系统] 联机服务器已停止。");
            A(d, "host.log_beacon_on", "[系统] 局域网广播已开启，本机 IP: {0}");
            A(d, "host.log_tags", "[系统] 房间内容标注: {0}");
            A(d, "host.log_hint_dotnet", "[排障提示] 检测到本机缺少微软 ASP.NET Core Runtime 8.0 运行库！请点击上方【AI 人机安装教程 / 一键导入】按【步骤 2】下载安装。");
            A(d, "host.log_hint_spline", "[排障提示] 当前赛道缺少 AI 行驶路线 (ai\\fast_lane.ai)，请更换原版/DLC 赛道或首都高 SRP 含 AI 版地图！");
            A(d, "host.log_hint_port", "[排障提示] 端口被其他程序占用 (10048)，可尝试重新点击启动或在左侧更改 UDP/TCP 与 HTTP 端口号。");

            A(d, "set.card_main", "启动器全局设置");
            A(d, "set.lbl_ac_path", "神力科莎安装目录 (包含 acs.exe)");
            A(d, "set.btn_browse", "浏览...");
            A(d, "set.btn_autodetect", "自动检测 Steam 游戏路径");
            A(d, "set.lbl_player_name", "车手昵称 (Driver Name)");
            A(d, "set.lbl_team_name", "车队名称 (Team)");
            A(d, "set.lbl_steam_guid", "Steam64 ID / GUID (可选)");
            A(d, "set.lbl_language", "界面语言 / Language");
            A(d, "set.lbl_theme", "界面主题模式（即时切换）");
            A(d, "set.theme.0", "深色模式 (Dark)");
            A(d, "set.theme.1", "浅色模式 (Light)");
            A(d, "set.lbl_port", "默认联机 UDP/TCP 端口");
            A(d, "set.lbl_http_port", "默认联机 HTTP 查询端口");
            A(d, "set.lbl_as_path", "AssettoServer.exe 路径（联机 AI 车流模式，支持下载压缩包后一键导入）");
            A(d, "set.btn_browse_short", "浏览...");
            A(d, "set.btn_import_as", "一键导入包");
            A(d, "set.btn_ai_guide", "AI 安装教程");
            A(d, "set.chk_confirm_mod", "拖入/安装 MOD 压缩包前弹出确认窗口");
            A(d, "set.chk_confirm_host", "开启本地联机服务器前弹出确认窗口");
            A(d, "set.btn_save", "保存全部设置");
            A(d, "set.btn_restore", "还原原定默认设置");
            A(d, "set.btn_open_cfg", "打开游戏配置目录");
            A(d, "set.btn_open_game", "打开游戏根目录");
            A(d, "set.card_diag", "联机网络诊断与防火墙");
            A(d, "set.btn_firewall", "一键放行联机防火墙端口 (管理员)");
            A(d, "set.btn_run_diag", "刷新本机网络与文件自检");
            A(d, "set.restore_confirm_msg", "确定要将启动器的所有设置还原为原定默认值吗？\r\n（包含默认端口、单人/联机物理规则、确认弹窗开关、语言与主题，并自动重新检测 Steam 游戏路径；不会删除任何游戏或 MOD 文件）");
            A(d, "set.restore_confirm_title", "确认还原默认设置");
            A(d, "set.restore_done_msg", "已还原为原定默认设置！");
            A(d, "set.restore_done_title", "还原完成");
            A(d, "set.fbd_desc", "请选择神力科莎安装目录 (包含 acs.exe)");
            A(d, "set.detect_ok_msg", "已自动找到神力科莎路径：\r\n{0}");
            A(d, "set.detect_ok_title", "检测成功");
            A(d, "set.detect_fail_msg", "未能自动检测到 Steam 中的神力科莎，请手动选择目录。");
            A(d, "set.detect_fail_title", "未找到");
            A(d, "set.save_ok_msg", "全部设置已保存！");
            A(d, "set.save_ok_title", "已保存");
            A(d, "set.fw_ok_msg", "已添加 Windows 防火墙入站放行规则 (9600 / 8081 / 45678)！");
            A(d, "set.fw_ok_title", "完成");
            A(d, "set.fw_err_msg", "未能添加防火墙规则：\r\n{0}");

            A(d, "diag.sec_net", "=== 本机网络接口 (IPv4) ===");
            A(d, "diag.sec_dpi", "=== 屏幕显示与高清缩放 (DPI) ===");
            A(d, "diag.dpi_line", "  当前窗口 DPI  : {0} DPI ({1}% 缩放 · Per-Monitor V2 高清矢量渲染)");
            A(d, "diag.sec_files", "=== 游戏核心文件自检 ===");
            A(d, "diag.appid_auto", "启动游戏时将自动创建");
            A(d, "diag.cars_count", "  已扫描车辆   : {0}");
            A(d, "diag.tracks_count", "  已扫描赛道   : {0}");
            A(d, "diag.mods_count", "  用户 MOD 数  : {0}");
            A(d, "diag.sec_ai", "=== 联机 AI 车流环境自检 ===");
            A(d, "diag.as_ok", "OK (已绑定)");
            A(d, "diag.as_no", "未安装/未绑定");
            A(d, "diag.csp_ok", "OK (dwrite.dll 已安装)");
            A(d, "diag.csp_no", "未安装 (进 AI 房必装)");
            A(d, "diag.sec_tips", "=== 远程联机提示 ===");
            A(d, "diag.tip1", "1. 同局域网/Wi-Fi：直接建房，好友在联机页自动发现房间。");
            A(d, "diag.tip2", "2. 异地联机：推荐双方安装 Radmin VPN 或 ZeroTier，输入虚拟 IP 探测并直连。");
            A(d, "diag.tip3", "3. 好友无法连接时，房主点击上方“一键放行联机防火墙端口”。");
            A(d, "diag.tip4", "4. 联机加 AI 人机：点击联机页或设置页的【AI 安装教程】一键导入部署。");

            A(d, "msg.select_car_track", "请先选择车辆和赛道。");
            A(d, "msg.need_acs_msg", "未找到 acs.exe，请先在“启动器设置”中设置正确的神力科莎安装目录。");
            A(d, "msg.need_acs_title", "未找到游戏");
            A(d, "msg.steam_call_err", "无法调用 Steam 启动：\r\n{0}");
            A(d, "msg.launch_fail_title", "启动失败");
            A(d, "msg.no_orig_exe", "未找到 AssettoCorsa.exe，请在“启动器设置”中检查游戏目录。");
            A(d, "msg.steam_not_running_msg", "检测到 Steam 客户端当前未在运行！\r\n神力科莎需要保持 Steam 登录运行才能直接进入比赛/联机房。\r\n\r\n点击【是】仍尝试直接启动游戏；点击【否】先去打开 Steam。");
            A(d, "msg.steam_not_running_title", "Steam 未运行提醒");
            A(d, "msg.acs_launch_err", "启动 acs.exe 失败：\r\n{0}");
            A(d, "msg.close_game_err", "关闭游戏时出错：\r\n{0}");
            A(d, "msg.folder_missing", "目录不存在：{0}");
            A(d, "msg.7z_missing", "当前系统未检测到 7-Zip，暂仅原生支持 .zip 格式压缩包。\r\n请下载 .zip 格式版本，或安装 7-Zip 后再导入。");
            A(d, "msg.archive_unrecognized_msg", "未能在此压缩包中识别出神力科莎的【车辆/赛道 MOD】、【AssettoServer 服务端】或【CSP 补丁 (dwrite.dll)】。\r\n\r\n提示：若你下载的是 Linux/macOS 版服务端，请改下 assetto-server-win-x64.zip。");
            A(d, "msg.archive_unrecognized_title", "未识别的压缩包内容");
            A(d, "msg.mod_install_ok_msg", "MOD 安装成功！共安装/更新 {0} 项内容，已刷新所有列表。");
            A(d, "msg.mod_install_ok_title", "安装完成");
            A(d, "msg.unsupported_archive_title", "不支持的压缩格式");
            A(d, "msg.archive_err_msg", "解析或安装压缩包时出错：\r\n{0}");
            A(d, "msg.archive_err_title", "安装失败");

            A(d, "ai.net_embedded", "服务端自带独立运行库 (Self-Contained)");
            A(d, "ai.net_old", "仅检测到旧版 ({0})，建议安装 .NET 8.0");
            A(d, "ai.net_none", "未检测到 Microsoft.AspNetCore.App 8.0");
            A(d, "ai.as_confirm_msg", "检测到【AssettoServer 联机 AI 服务端】安装包：\r\n{0}\r\n\r\n是否自动解压安装到独立安全目录（避免污染神力科莎根目录）：\r\n{1}\r\n并自动绑定到启动器？");
            A(d, "ai.as_confirm_title", "识别到 AssettoServer 服务端");
            A(d, "ai.as_done_msg", "AssettoServer 服务端已自动解压安装并完成绑定！\r\n\r\n安装位置：{0}\r\n\r\n下一步提醒：\r\n1. 确保房主与进房好友均已安装【CSP 补丁 (dwrite.dll)】；\r\n2. 若开服秒退，请在《AI 安装教程》第 2 步安装微软 .NET 8 运行库。");
            A(d, "ai.as_done_title", "AssettoServer 一键部署完成");
            A(d, "ai.csp_game_running", "检测到神力科莎 (acs.exe) 正在运行，文件被占用。\r\n请先关闭游戏后再安装 CSP 补丁！");
            A(d, "ai.csp_game_running_title", "请先关闭游戏");
            A(d, "ai.csp_confirm_msg", "检测到【CSP 补丁 (Custom Shaders Patch)】安装包：\r\n{0}\r\n\r\n是否将 dwrite.dll 与 extension 文件夹自动安装到神力科莎根目录：\r\n{1} ？\r\n（这是开启与加入 AI 车流联机房的全员必备补丁）");
            A(d, "ai.csp_confirm_title", "识别到 CSP 补丁包");
            A(d, "ai.csp_done_msg", "CSP 补丁 (Custom Shaders Patch) 已成功安装到神力科莎根目录！\r\n\r\n提示：如果好友也要进你的 AI 人机房，把这个压缩包发给好友，让好友直接拖进启动器即可一键安装！");
            A(d, "ai.csp_done_title", "CSP 补丁安装成功");
            A(d, "ai.as_wrong_os_msg", "在你的下载目录中发现了：\r\n{0}\r\n\r\n注意：这是 Linux / macOS 版本的服务端，无法在 Windows 运行！\r\n请重新下载文件名包含 win-x64 的【assetto-server-win-x64.zip】。");
            A(d, "ai.as_wrong_os_title", "下错系统版本啦");
            A(d, "ai.as_found_msg", "自动在你的【下载 / 桌面】文件夹中找到了安装包：\r\n{0}\r\n\r\n点击【是】立即自动解压到安全目录并完成绑定（推荐）；\r\n点击【否】手动浏览选择其他位置的文件；\r\n点击【取消】返回。");
            A(d, "ai.as_found_title", "发现已下载的 AssettoServer 压缩包");
            A(d, "ai.as_ofd_auto", "请选择下载好的 assetto-server-win-x64.zip 压缩包（或已解压的 AssettoServer.exe）");
            A(d, "ai.as_ofd_manual", "选择 AssettoServer.exe 或其压缩包 (.zip/.7z/.rar)");
            A(d, "ai.as_ofd_filter", "AssettoServer 压缩包或程序 (*.zip;*.7z;*.rar;AssettoServer.exe)|*.zip;*.7z;*.rar;AssettoServer.exe|可执行文件 (*.exe)|*.exe|所有文件 (*.*)|*.*");
            A(d, "ai.as_conflict_msg", "⚠ 警告：检测到你把 AssettoServer 解压到了《神力科莎》游戏根目录！\r\n\r\n官方明确禁止将 AssettoServer 直接混入游戏根目录（其自带的 steam_api64.dll 会与游戏本体冲突）。\r\n请将 assetto-server-win-x64.zip 重新导入（直接拖进本启动器即可自动装到独立目录），并在 Steam 验证一次游戏完整性。");
            A(d, "ai.as_conflict_title", "目录冲突风险提示");
            A(d, "ai.as_bind_ok_msg", "已成功绑定 AssettoServer 路径：\r\n{0}");
            A(d, "ai.as_bind_ok_title", "绑定成功");
            A(d, "ai.csp_found_msg", "自动在你的【下载 / 桌面】文件夹中找到了 CSP 补丁压缩包：\r\n{0}\r\n\r\n点击【是】立即自动将 dwrite.dll 与 extension 安装到神力科莎根目录；\r\n点击【否】手动浏览选择其他位置的文件；\r\n点击【取消】返回。");
            A(d, "ai.csp_found_title", "发现已下载的 CSP 补丁包");
            A(d, "ai.csp_ofd_title", "请选择下载好的 CSP 补丁压缩包 (如 lights-patch-v0.2.xx.zip) 或解压出的 dwrite.dll");
            A(d, "ai.csp_ofd_filter", "CSP 补丁压缩包或 dwrite.dll (*.zip;*.7z;*.rar;dwrite.dll)|*.zip;*.7z;*.rar;dwrite.dll|所有文件 (*.*)|*.*");
            A(d, "ai.csp_incomplete_msg", "所选 dwrite.dll 同级目录下未找到 extension 文件夹，请直接选择完整的 CSP .zip 压缩包导入！");
            A(d, "ai.csp_incomplete_title", "文件不完整");
            A(d, "ai.join_need_csp_msg", "当前要进入的房间开启了【AssettoServer AI 人机车流模式】，但检测到本机尚未安装 CSP 补丁 (dwrite.dll)！\r\n\r\n未安装 CSP 直接启动原版游戏会导致无法进房、秒退或看不见路上的 AI 车流。\r\n\r\n点击【是】立即打开《AI / CSP 一键安装向导》（推荐）；\r\n点击【否】仍尝试强行启动进房；\r\n点击【取消】返回。");
            A(d, "ai.join_need_csp_title", "缺少联机 AI 必备的 CSP 补丁");

            A(d, "host.need_as_msg", "你选择了【AssettoServer (AI 车流模式)】，但尚未绑定 AssettoServer.exe！\r\n\r\n如果你已经下载了压缩包但不知道怎么装（或还没下载），请点击【是】打开《联机 AI 人机保姆级安装与一键导入向导》！\r\n（点击【否】可直接手动浏览已有的 AssettoServer.exe）");
            A(d, "host.need_as_title", "尚未完成 AI 服务端部署");
            A(d, "host.no_acserver_msg", "未找到 server\\acServer.exe，请在 Steam 中验证游戏完整性。");
            A(d, "host.no_acserver_title", "缺少服务端");
            A(d, "host.select_track", "请选择一条赛道。");
            A(d, "host.no_spline_msg", "当前所选赛道【{0}】不包含 AI 行驶路线文件 (ai\\fast_lane.ai)！\r\n\r\nAssettoServer 开启 AI 人机车流时，赛道必须带有 AI 路线（所有游戏自带/官方 DLC 赛道，以及首都高 SRP 含 AI 版均自带该文件），否则服务端可能直接报错停止或刷不出 AI。\r\n\r\n建议点【否】返回更换赛道；是否仍要强行尝试启动？");
            A(d, "host.no_spline_title", "当前赛道缺少 AI 路线");
            A(d, "host.select_car", "请至少勾选 1 辆允许进入房间的车辆。");
            A(d, "host.enter_pwd", "你已勾选“设置服务器密码”，请输入密码或取消勾选。");
            A(d, "host.start_err_msg", "启动联机服务器失败：\r\n{0}");

            A(d, "aiguide.title", "联机 AI 人机 (AssettoServer 车流模式) 保姆级安装教程与一键部署");
            A(d, "aiguide.banner_title", "联机 AI 人机 (AssettoServer 车流模式) 保姆级安装与一键部署");
            A(d, "aiguide.banner_sub", "下载完压缩包不知道干什么？按下面 3 步点【自动扫描下载夹 / 一键安装】，启动器全自动帮你解压并配置！");
            A(d, "aiguide.status_head", "本机 AI 联机环境实时自检（全绿即可直接开服）：");
            A(d, "aiguide.btn_refresh", "刷新检测");
            A(d, "aiguide.chk1_ok", "✔ [房主必装] 1. AssettoServer 服务端：已就绪 ({0})");
            A(d, "aiguide.chk1_no", "✖ [房主必装] 1. AssettoServer 服务端：未安装（下载 win-x64.zip 后点下方【步骤 1 一键安装】自动搞定）");
            A(d, "aiguide.chk2_ok", "✔ [房主必装] 2. 微软 .NET 8 服务端运行库：已就绪 ({0})");
            A(d, "aiguide.chk2_no", "⚠ [房主必装] 2. 微软 .NET 8 服务端运行库：{0}（若开服秒退请按【步骤 2】安装）");
            A(d, "aiguide.chk3_ok", "✔ [全员必装] 3. CSP 补丁 (dwrite.dll + extension)：本机已安装（提醒：进房好友也必须装 CSP）");
            A(d, "aiguide.chk3_no", "✖ [全员必装] 3. CSP 补丁 (Custom Shaders Patch)：本机未安装（下载后点下方【步骤 3 一键安装】）");
            A(d, "aiguide.chk4_none", "• [当前赛道] 4. 赛道 AI 路线检测：尚未在联机主持页选择赛道");
            A(d, "aiguide.chk4_ok", "✔ [当前赛道] 4. 赛道 AI 路线 (fast_lane.ai)：【{0}】支持 AI 车流");
            A(d, "aiguide.chk4_no", "⚠ [当前赛道] 4. 赛道 AI 路线：【{0}】无 AI 路线文件，开服前请换自带/DLC/SRP 等地图");
            A(d, "aiguide.s1_title", "【步骤 1 · 仅房主需要】下载并一键安装 AssettoServer 服务端（进房好友不用装）");
            A(d, "aiguide.s1_desc", "① 点【1. 打开下载页】，在网页下方 Assets 里下载 assetto-server-win-x64.zip（认准 win-x64，不要下 linux/osx，也别手动放进游戏目录）。\r\n② 下载完不知道干什么？不用自己解压！直接点【2. 自动扫描下载夹 / 一键导入安装】，自动解压到独立安全目录并绑定好路径！");
            A(d, "aiguide.s1_btn_dl", "1. 打开下载页 (win-x64.zip) ↗");
            A(d, "aiguide.s1_btn_auto", "2. 自动扫描“下载”夹 / 一键安装");
            A(d, "aiguide.s1_btn_pick", "手动选已有 exe");
            A(d, "aiguide.s1_btn_open", "打开服务端目录");
            A(d, "aiguide.s2_title", "【步骤 2 · 仅房主需要】检查微软 ASP.NET Core Runtime 8.0 运行库（进房好友不用装）");
            A(d, "aiguide.s2_desc", "AssettoServer 需要微软 .NET 8 运行环境才能启动。如果上方第 2 项显示“未检测到”或开服后秒退，请点右侧按钮打开微软官网，\r\n在【ASP.NET Core Runtime 8.0】下点击下载 Windows【Hosting Bundle】或【x64】安装包，双击装完后点上方“刷新检测”。");
            A(d, "aiguide.s2_btn_dl", "打开微软 .NET 8 下载页 ↗");
            A(d, "aiguide.s3_title", "【步骤 3 · 房主 + 所有进房好友必装】安装 CSP 补丁 (Custom Shaders Patch)");
            A(d, "aiguide.s3_desc", "① 原版客户端无法同步 AI 车流，房主和每位进房好友都必须装 CSP！点【1. 打开 CSP 官网】下载最新包 (lights-patch-v0.2.xx.zip)。\r\n② 下载完同样不用手动解压找目录！点【2. 自动扫描下载夹 / 一键安装 CSP】，自动把 dwrite.dll 与 extension 装入游戏根目录！");
            A(d, "aiguide.s3_btn_dl", "1. 打开 CSP 官网下载补丁 ↗");
            A(d, "aiguide.s3_btn_auto", "2. 自动扫描“下载”夹 / 一键安装 CSP");
            A(d, "aiguide.s3_btn_open", "打开游戏根目录");
            A(d, "aiguide.s4_title", "【步骤 4 · 正式开服与好友进房流程】");
            A(d, "aiguide.s4_desc", "1) 房主点下方【切换到 AI 车流模式】，选一条带 AI 路线的赛道（原版/DLC 赛道或首都高 SRP 含 AI 版）并勾选车辆（同时作为玩家车与 AI 车流）；\r\n2) 设好 AI 难度与数量 → 点【启动本地联机房】→ 房主点【本机一键加入】；好友装好 CSP 与相同车辆/地图 MOD 后在【加入房间】直接进房即可！");
            A(d, "aiguide.foot_tip", "小贴士：以后下载的任何 MOD / AssettoServer / CSP 压缩包，直接拖入主窗口也能自动识别安装！");
            A(d, "aiguide.btn_switch_ai", "切换到 AI 车流模式");

            A(d, "moddlg.title", "检测到 MOD 压缩包 - 确认安装");
            A(d, "moddlg.head", "是否安装压缩包：{0} ？");
            A(d, "moddlg.target", "安装目录：{0}");
            A(d, "moddlg.col_type", "类型");
            A(d, "moddlg.col_name", "名称");
            A(d, "moddlg.col_id", "文件夹 ID");
            A(d, "moddlg.col_author", "作者");
            A(d, "moddlg.col_status", "状态");
            A(d, "moddlg.status_overwrite", "覆盖更新");
            A(d, "moddlg.status_new", "全新安装");
            A(d, "moddlg.btn_ok", "确认安装 MOD");

            A(d, "srvdlg.title", "确认开启本地联机服务器");
            A(d, "srvdlg.head", "确认开启本地局域网服务器吗？");
            A(d, "srvdlg.sub_ai", "开启后将启动 AssettoServer (AI 车流模式) 并向局域网广播房间信息：");
            A(d, "srvdlg.sub_ac", "开启后将启动官方 acServer.exe 并向局域网广播房间信息：");
            A(d, "srvdlg.line_room", "房间名称：{0}");
            A(d, "srvdlg.line_ip", "本机 IP ：{0}");
            A(d, "srvdlg.line_track", "赛道    ：[{0}] {1}");
            A(d, "srvdlg.line_players", "人数/密码：最多 {0} 名真人{1} | {2}");
            A(d, "srvdlg.line_players_ai", " + {0} 辆 AI 车流");
            A(d, "srvdlg.pwd_yes", "已设密码");
            A(d, "srvdlg.pwd_no", "无密码");
            A(d, "srvdlg.line_ports", "端口    ：UDP/TCP {0} | HTTP {1}");
            A(d, "srvdlg.line_mode_ai", "赛程模式：AI 无限自由练习巡航 (AssettoServer AI 专用模式)");
            A(d, "srvdlg.line_mode_ac", "赛程模式：{0} (练习{1}分 / 排位{2}分 / 正赛{3}圈)");
            A(d, "srvdlg.line_rules", "物理规则：胎耗 {0}% | 油耗 {1}% | 车损 {2}% | 出界限 {3} 胎 | 天气 {4}");
            A(d, "srvdlg.line_assists", "电子辅助：ABS({0}) / TC({1}) / 稳定({2}) / 自动离合({3}) / 自动换挡({4}) / 暖胎毯({5})");
            A(d, "srvdlg.line_engine", "服务端  ：{0}");
            A(d, "srvdlg.engine_ai", "AssettoServer AI 车流模式（{0}，{1} 辆 AI，需全员安装 CSP）");
            A(d, "srvdlg.engine_ac", "官方 acServer.exe（纯真人联机）");
            A(d, "srvdlg.line_content", "所需内容：{0}");
            A(d, "srvdlg.cars_header", "允许出战车辆（共 {0} 辆）：");
            A(d, "srvdlg.btn_ok", "确认开启服务器");

            return d;
        }

        private static Dictionary<string, string> BuildZhTw()
        {
            Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.Ordinal);
            A(d, "app.title", "神力科莎 Steam & 區域連線啟動器 v{0}");
            A(d, "app.sidebar_sub", "神力科莎啟動器 v{0}");
            A(d, "nav.home", "  主頁 · 單人遊戲");
            A(d, "nav.mods", "  MOD 瀏覽與管理");
            A(d, "nav.lan", "  區域連線 (加入/主持)");
            A(d, "nav.settings", "  啟動器設定");
            A(d, "side.launch_steam", "透過 Steam 啟動原版");
            A(d, "side.launch_orig", "開啟原版啟動器");
            A(d, "side.drag_hint", "支援直接拖入 MOD / AI 補丁包");
            A(d, "status.detecting", "正在偵測遊戲...");
            A(d, "status.detected", "● 已偵測到神力科莎 (Steam)");
            A(d, "status.not_found", "● 未偵測到遊戲目錄，請在「啟動器設定」中指定");
            A(d, "top.ip_banner", "本機區域網路 IP: {0}");

            A(d, "origin.base", "內建");
            A(d, "origin.dlc", "DLC");
            A(d, "origin.mod", "MOD");
            A(d, "origin.filter_all", "全部來源");
            A(d, "origin.filter_base", "僅遊戲內建");
            A(d, "origin.filter_dlc", "僅官方 DLC");
            A(d, "origin.filter_mod", "僅使用者 MOD");
            A(d, "legend.prefix", "圖例：");
            A(d, "legend.base", "內建");
            A(d, "legend.dlc", "官方DLC");
            A(d, "legend.mod", "使用者MOD");
            A(d, "car.missing_local", "{0} (本機未安裝)");

            A(d, "common.not_configured", "未設定");
            A(d, "common.available", "可用");
            A(d, "common.not_found", "未找到");
            A(d, "common.tip", "提示");
            A(d, "common.error", "錯誤");
            A(d, "common.warning", "警告");
            A(d, "common.cancel", "取消");
            A(d, "common.close", "關閉");
            A(d, "common.unknown", "未知");
            A(d, "common.yes", "有");
            A(d, "common.no", "無");
            A(d, "common.on", "開");
            A(d, "common.off", "關");
            A(d, "common.ok_status", "OK");
            A(d, "common.missing", "缺失");

            A(d, "btn.game_running_close", "遊戲已啟動（點擊關閉遊戲）");
            A(d, "btn.game_running_short", "遊戲已啟動（點擊關閉）");

            A(d, "home.card_drive", "車輛、賽道與比賽階段");
            A(d, "home.lbl_car", "選擇車輛");
            A(d, "home.lbl_skin", "塗裝 (Skin)");
            A(d, "home.lbl_track", "選擇地圖 / 賽道佈局");
            A(d, "home.lbl_mode", "比賽階段 / 模式");
            A(d, "home.mode.0", "最快單圈 (Hotlap)");
            A(d, "home.mode.1", "練習賽 (Practice)");
            A(d, "home.mode.2", "衝刺賽 (Sprint Race)");
            A(d, "home.mode.3", "正賽 (Race)");
            A(d, "home.mode.4", "完整比賽週末 (練習 + 排位 + 正賽)");
            A(d, "home.lbl_practice_min", "練習時長(分)");
            A(d, "home.lbl_qualify_min", "排位時長(分)");
            A(d, "home.lbl_race_laps", "正賽/衝刺圈數");
            A(d, "home.lbl_ai_count", "AI 對手數量");
            A(d, "home.lbl_ai_level", "AI 難度 (%)");
            A(d, "home.lbl_weather", "天氣");
            A(d, "home.weather.0", "3_clear (晴朗)");
            A(d, "home.weather.1", "4_mid_clear (少雲)");
            A(d, "home.weather.2", "5_light_clouds (微雲)");
            A(d, "home.weather.3", "6_mid_clouds (多雲)");
            A(d, "home.weather.4", "7_heavy_clouds (陰天)");
            A(d, "home.lbl_time", "時間段");
            A(d, "home.time.0", "09:30 (早晨)");
            A(d, "home.time.1", "13:00 (正午)");
            A(d, "home.time.2", "16:30 (午後)");
            A(d, "home.time.3", "17:45 (黃昏)");
            A(d, "home.btn_start", "開始本機單人遊戲 (acs.exe)");
            A(d, "home.card_rules", "難度、輔助與真實系統設定");
            A(d, "home.lbl_abs", "ABS 防鎖死煞車");
            A(d, "home.lbl_tc", "循跡防滑控制 (TC)");
            A(d, "home.assist.0", "關閉 (Off)");
            A(d, "home.assist.1", "原廠設定 (Factory)");
            A(d, "home.assist.2", "強制開啟 (On)");
            A(d, "home.lbl_tyre_wear", "輪胎磨損倍率 (%) [0=關閉]");
            A(d, "home.lbl_fuel_rate", "油料消耗倍率 (%) [0=關閉]");
            A(d, "home.lbl_damage", "碰撞與車損倍率 (%) [0=無損]");
            A(d, "home.lbl_tyres_out", "超出賽道允許出界輪胎數");
            A(d, "home.chk_penalties", "啟用超出賽道限制懲罰 (切彎/出界判罰)");
            A(d, "home.chk_stability", "啟用車身穩定控制 (Stability Control)");
            A(d, "home.chk_autoclutch", "啟用自動離合 (Auto Clutch)");
            A(d, "home.chk_autoshifter", "啟用自動換檔 (Auto Shifter)");
            A(d, "home.chk_blankets", "啟用暖胎毯 (出站即達工作胎溫)");
            A(d, "home.lbl_presets", "快捷難度預設：");
            A(d, "home.btn_preset_gamer", "新手友善");
            A(d, "home.btn_preset_balanced", "標準擬真");
            A(d, "home.btn_preset_pro", "硬核 Pro");
            A(d, "home.btn_rescan", "重新掃描車輛與賽道庫");
            A(d, "home.rescan_done_msg", "掃描完成：共 {0} 輛車、{1} 條賽道佈局。");
            A(d, "home.rescan_done_title", "掃描完成");
            A(d, "home.card_stats", "遊戲內容統計");
            A(d, "home.stats_text", "遊戲路徑：{0}    |    連線伺服端 (acServer.exe)：{1}\r\n車輛庫：共 {2} 輛（內建 {3} / 官方DLC {4} / 使用者MOD {5}）    |    賽道庫：共 {6} 條佈局（內建 {7} / 官方DLC {8} / 使用者MOD {9}）");

            A(d, "mods.card_list", "已安裝的使用者 MOD 管理（支援安裝與刪除）");
            A(d, "mods.drop_banner", "將 MOD / AssettoServer / CSP 壓縮檔 (.zip/.7z/.rar) 拖入視窗或點擊此處自動識別安裝");
            A(d, "mods.filter.0", "全部 MOD");
            A(d, "mods.filter.1", "僅車輛 MOD");
            A(d, "mods.filter.2", "僅賽道 MOD");
            A(d, "mods.btn_export", "匯出為 ZIP");
            A(d, "mods.btn_open_folder", "開啟目錄");
            A(d, "mods.btn_delete", "刪除 MOD");
            A(d, "mods.col_type", "類型");
            A(d, "mods.col_name", "MOD 名稱");
            A(d, "mods.col_id", "資料夾 ID");
            A(d, "mods.col_author", "作者");
            A(d, "mods.type_car", "車輛 MOD");
            A(d, "mods.type_track", "賽道 MOD");
            A(d, "mods.type_car_patch", "車輛補丁/塗裝");
            A(d, "mods.type_track_patch", "賽道補丁");
            A(d, "mods.author_patch", "補丁包");
            A(d, "mods.author_unknown", "未知作者");
            A(d, "mods.count_initial", "共掃描到 0 個使用者 MOD（安全保護：列表僅顯示使用者 MOD，不會誤刪遊戲內建與官方 DLC）");
            A(d, "mods.count_fmt", "共 {0} 個使用者 MOD（目前顯示 {1} 個）| 支援按住 Ctrl/Shift 多選後一鍵匯出為 ZIP 分享給好友");
            A(d, "mods.card_sites", "神力科莎熱門 MOD 網站");
            A(d, "mods.site.0.title", "Overtake.gg (原 RaceDepartment)");
            A(d, "mods.site.0.desc", "全球最大神力科莎綜合 MOD 社群，車輛/賽道/塗裝/外掛最全");
            A(d, "mods.site.1.title", "Assetto World");
            A(d, "mods.site.1.desc", "介面清爽、免註冊高速下載的海量車輛與賽道 MOD 庫");
            A(d, "mods.site.2.title", "Vosán (甩尾專精)");
            A(d, "mods.site.2.desc", "甩尾車包、山道與甩尾賽道最全的熱門 MOD 站");
            A(d, "mods.site.3.title", "Shutoko Revival Project (首都高)");
            A(d, "mods.site.3.desc", "神力科莎最火的東京首都高連線高速巡航地圖");
            A(d, "mods.site.4.title", "Race Sim Studio (RSS)");
            A(d, "mods.site.4.desc", "頂級 F1 / GT3 / 方程式高精度賽車 MOD 團隊");
            A(d, "mods.site.5.title", "VRC Modding Team");
            A(d, "mods.site.5.desc", "高品質耐力賽、原型車與經典方程式 MOD");
            A(d, "mods.site.6.title", "Assetto Corsa Club");
            A(d, "mods.site.6.desc", "經典老牌免費車輛與賽道 MOD 精選集合");
            A(d, "mods.open_browser_err", "無法開啟瀏覽器：\r\n{0}");
            A(d, "mods.ofd_title", "選擇神力科莎 MOD 壓縮檔");
            A(d, "mods.ofd_filter", "MOD 壓縮檔 (*.zip;*.7z;*.rar)|*.zip;*.7z;*.rar|ZIP 壓縮檔 (*.zip)|*.zip");
            A(d, "mods.export_none", "請先在列表中選取 1 個或多個要匯出的 MOD（按住 Ctrl 或 Shift 可多選）。");
            A(d, "mods.export_dir_missing", "所選 MOD 目錄不存在，請重新整理列表後重試。");
            A(d, "mods.export_sfd_title", "匯出 MOD 壓縮檔（可直接分享給好友拖入啟動器安裝）");
            A(d, "mods.export_sfd_filter", "ZIP 壓縮檔 (*.zip)|*.zip");
            A(d, "mods.export_ok_msg", "成功匯出 {0} 個 MOD 到壓縮檔：\r\n{1}\r\n\r\n好友收到此 ZIP 後，直接拖入本啟動器視窗即可一鍵安裝！\r\n是否立即開啟匯出檔案所在資料夾？");
            A(d, "mods.export_ok_title", "匯出成功");
            A(d, "mods.export_err_msg", "匯出 MOD 壓縮檔失敗：\r\n{0}");
            A(d, "mods.export_err_title", "匯出失敗");
            A(d, "mods.open_none", "請先在列表中選取一個 MOD。");
            A(d, "mods.del_none", "請先在列表中選取要刪除的 MOD。");
            A(d, "mods.del_confirm_msg", "確定要永久刪除以下 MOD 嗎？\r\n\r\n類型：{0}\r\n名稱：{1}\r\n目錄：{2}");
            A(d, "mods.del_confirm_title", "確認刪除 MOD");
            A(d, "mods.del_done_msg", "已成功刪除 MOD：{0}");
            A(d, "mods.del_done_title", "刪除完成");
            A(d, "mods.del_err_msg", "刪除 MOD 失敗（請確認遊戲未在執行中）：\r\n{0}");
            A(d, "mods.del_err_title", "刪除失敗");

            A(d, "lan.tab_join", "  加入區域網路房間  ");
            A(d, "lan.tab_host", "  主持區域網路房間 (主機設定)  ");
            A(d, "join.card_list", "自動發現的區域網路房間（顯示每個伺服器使用的 MOD / DLC 名稱）");
            A(d, "join.btn_refresh", "重新整理房間");
            A(d, "join.btn_refreshing", "正在搜尋...");
            A(d, "join.col_room", "房間名稱");
            A(d, "join.col_ip", "房主 IP");
            A(d, "join.col_port", "連接埠");
            A(d, "join.col_track", "賽道");
            A(d, "join.col_tags", "使用的 MOD / DLC 名稱");
            A(d, "join.col_cars", "允許車輛 ID");
            A(d, "join.col_pwd", "密碼");
            A(d, "join.card_direct", "加入房間 / 直連設定 (區域網路 / Radmin VPN / ZeroTier)");
            A(d, "join.chk_autoshifter", "進房時啟用自動換檔 (Auto Shifter)");
            A(d, "join.lbl_ip", "房主 IP 位址");
            A(d, "join.lbl_port", "遊戲連接埠");
            A(d, "join.lbl_http_port", "HTTP 連接埠");
            A(d, "join.btn_probe", "探測房間資訊 (HTTP)");
            A(d, "join.lbl_pwd", "房間密碼 (如無留空)");
            A(d, "join.lbl_car", "選擇出戰車輛（含 內建 / DLC / MOD 圖示標註）");
            A(d, "join.btn_join", "立即直連加入比賽 (acs.exe)");
            A(d, "join.detail_default", "提示：點擊上方自動發現的房間，或輸入房主 IP 後點擊「探測房間資訊」，即可查看所需 MOD/DLC 並一鍵進房。\r\n若房主開啟了【AI 車流模式】，進房玩家無需安裝伺服端，只需點擊右側按鈕裝好 CSP 補丁即可！");
            A(d, "join.btn_ai_guide", "進 AI 房必看：CSP 安裝精靈");
            A(d, "join.searching_detail", "正在向區域網路發送房間搜尋請求，請稍候...");
            A(d, "join.refresh_found", "重新整理完成！共發現 {0} 個區域網路房間，點擊上方列表中的房間即可選取並一鍵加入。");
            A(d, "join.refresh_none", "重新整理完成：暫未自動發現區域網路房間（如房主已開服，請確認同網段/放行防火牆，或在下方輸入房主 IP 點「探測房間資訊」）。");
            A(d, "join.selected_fmt", "已選取房間：{0} | 賽道：{1} | 最大人數：{2}\r\n所需內容：{3}");
            A(d, "join.probe_enter_ip", "請輸入房主 IP 位址。");
            A(d, "join.probe_unknown_room", "未知房間");
            A(d, "join.probe_ok_fmt", "探測成功！房間：{0} | 賽道：{1} | 線上人數：{2}/{3}\r\n所需內容：{4}");
            A(d, "join.probe_fail_detail", "探測失敗：無法連線到 {0}:{1}");
            A(d, "join.probe_fail_msg", "無法探測到房間資訊：\r\n{0}");
            A(d, "join.probe_fail_title", "探測失敗");
            A(d, "join.select_car", "請選擇一輛出戰車輛。");
            A(d, "join.missing_car_msg", "本機未安裝車輛：{0}，繼續直連可能會報錯，是否繼續？");
            A(d, "join.missing_car_title", "缺少車輛");
            A(d, "join.unreachable_msg", "無法連線到伺服器 http://{0}:{1}/INFO。\r\n請確認：\r\n1. 房主已成功開啟伺服器\r\n2. 房主已在「啟動器設定」點擊一鍵放行防火牆連接埠\r\n3. 房主 IP 位址填寫正確\r\n\r\n是否仍要強行嘗試連線？");
            A(d, "join.unreachable_title", "伺服器未回應");
            A(d, "room.base_only", "僅遊戲內建 (無額外DLC/MOD)");
            A(d, "room.tag_track_prefix", "賽道:");
            A(d, "room.tag_ai_prefix", "[AI車流·需CSP] ");

            A(d, "host.card_room", "房間基礎資訊、賽道與允許車輛");
            A(d, "host.lbl_room_name", "房間名稱");
            A(d, "host.default_room_name", "{0} 的神力科莎連線房");
            A(d, "host.lbl_max_clients", "玩家人數");
            A(d, "host.chk_use_pwd", "設定伺服器密碼");
            A(d, "host.chk_show_pwd", "顯示密碼");
            A(d, "host.lbl_track", "選擇地圖 / 賽道佈局（含圖示標註）");
            A(d, "host.lbl_port", "UDP/TCP 連接埠");
            A(d, "host.lbl_http_port", "HTTP 連接埠");
            A(d, "host.lbl_weather", "天氣");
            A(d, "host.lbl_time", "時間段");
            A(d, "host.lbl_cars", "允許車輛（點擊列勾選/取消，支援搜尋與來源篩選）");
            A(d, "host.mod_warn_has", "已選車輛：{0} 輛 | ⚠ 包含使用者 MOD，好友必須安裝相同 MOD 才能進房");
            A(d, "host.mod_warn_clean", "已選車輛：{0} 輛 | 所選內容均為官方內建 / DLC");
            A(d, "host.card_rules", "連線比賽階段、AI 車流與物理規則");
            A(d, "host.lbl_mode", "比賽階段模式");
            A(d, "host.mode.0", "自由練習賽 (僅練習)");
            A(d, "host.mode.1", "衝刺賽 (短圈數正賽)");
            A(d, "host.mode.2", "標準正賽 (練習 + 正賽)");
            A(d, "host.mode.3", "完整比賽週末 (練習 + 排位 + 正賽)");
            A(d, "host.lbl_practice", "練習(分)");
            A(d, "host.lbl_qualify", "排位(分)");
            A(d, "host.lbl_laps", "正賽圈");
            A(d, "host.lbl_abs", "ABS 允許規則");
            A(d, "host.lbl_tc", "TC 循跡控制規則");
            A(d, "host.assist.0", "禁用 (0)");
            A(d, "host.assist.1", "原廠允許 (1)");
            A(d, "host.assist.2", "強制開啟 (2)");
            A(d, "host.lbl_tyre_wear", "輪胎磨損(%)");
            A(d, "host.lbl_fuel_rate", "油料消耗(%)");
            A(d, "host.lbl_damage", "碰撞車損(%)");
            A(d, "host.lbl_tyres_out", "出界允許胎數");
            A(d, "host.chk_stability", "穩定控制");
            A(d, "host.chk_autoclutch", "自動離合");
            A(d, "host.chk_autoshifter", "自動換檔");
            A(d, "host.chk_blankets", "暖胎毯");
            A(d, "host.lbl_engine", "連線伺服端引擎");
            A(d, "host.engine.0", "官方伺服端 (acServer - 純真人)");
            A(d, "host.engine.1", "AssettoServer (AI 車流，需 CSP)");
            A(d, "host.lbl_ai_diff", "AI 難度(依玩家水平)");
            A(d, "host.ai_diff.0", "新手輕鬆 (65 km/h)");
            A(d, "host.ai_diff.1", "普通標準 (95 km/h)");
            A(d, "host.ai_diff.2", "進階熟練 (125 km/h)");
            A(d, "host.ai_diff.3", "硬核穿梭 (155 km/h)");
            A(d, "host.lbl_ai_count", "AI 數量");
            A(d, "host.ai_status_off", "目前：純真人連線。想加 AI 人機車流？點右側【AI 人機安裝教學】一鍵部署 →");
            A(d, "host.ai_status_no_srv", "⚠ 尚未綁定 AssettoServer！下載後點右側【AI 人機安裝教學】一鍵自動安裝 →");
            A(d, "host.ai_status_no_csp", "⚠ 伺服端已就緒，但本機尚未安裝 CSP 補丁！請點右側按鈕一鍵安裝 CSP →");
            A(d, "host.ai_status_no_trk", "⚠ 目前賽道缺少 AI 路線 (fast_lane.ai)，請更換內建/DLC 賽道或首都高 SRP 含 AI 圖");
            A(d, "host.ai_status_ready", "✔ AI 車流環境已就緒（伺服端 + CSP + 賽道 AI 路線齊全，賽程已鎖定為無限練習）");
            A(d, "host.btn_ai_guide", "AI 人機安裝教學 / 一鍵匯入");
            A(d, "host.btn_start_srv", "啟動本機連線房");
            A(d, "host.btn_stop_srv", "停止房間");
            A(d, "host.btn_join_own", "本機一鍵加入");
            A(d, "host.card_console", "房主出戰車輛與伺服器日誌");
            A(d, "host.lbl_my_car", "本機加入時駕駛的車輛：");
            A(d, "host.btn_copy_ip", "複製我的區域網路 IP ({0})");
            A(d, "host.log_copied_ip", "[提示] 已複製本機區域網路 IP: {0}");
            A(d, "host.log_waiting", "等待啟動本機連線伺服器...\r\n提示：點擊「啟動本機連線房」將彈出確認框，確認後啟動 acServer.exe 並開啟區域網路廣播。\r\n");
            A(d, "host.log_cleaned_procs", "[系統] 已自動清理 {0} 個背景殘留的舊伺服端處理程序，釋放連線連接埠。");
            A(d, "host.log_starting", "[系統] 正在啟動本機連線房：{0} (連接埠 {1}/{2})");
            A(d, "host.log_stopped", "[系統] 連線伺服器已停止。");
            A(d, "host.log_beacon_on", "[系統] 區域網路廣播已開啟，本機 IP: {0}");
            A(d, "host.log_tags", "[系統] 房間內容標註: {0}");
            A(d, "host.log_hint_dotnet", "[排障提示] 偵測到本機缺少微軟 ASP.NET Core Runtime 8.0 執行環境！請點擊上方【AI 人機安裝教學 / 一鍵匯入】依【步驟 2】下載安裝。");
            A(d, "host.log_hint_spline", "[排障提示] 目前賽道缺少 AI 行駛路線 (ai\\fast_lane.ai)，請更換原版/DLC 賽道或首都高 SRP 含 AI 版地圖！");
            A(d, "host.log_hint_port", "[排障提示] 連接埠被其他程式佔用 (10048)，可嘗試重新點擊啟動或在左側更改 UDP/TCP 與 HTTP 連接埠號。");

            A(d, "set.card_main", "啟動器全域設定");
            A(d, "set.lbl_ac_path", "神力科莎安裝目錄 (包含 acs.exe)");
            A(d, "set.btn_browse", "瀏覽...");
            A(d, "set.btn_autodetect", "自動偵測 Steam 遊戲路徑");
            A(d, "set.lbl_player_name", "車手暱稱 (Driver Name)");
            A(d, "set.lbl_team_name", "車隊名稱 (Team)");
            A(d, "set.lbl_steam_guid", "Steam64 ID / GUID (選填)");
            A(d, "set.lbl_language", "介面語言 / Language");
            A(d, "set.lbl_theme", "介面主題模式（即時切換）");
            A(d, "set.theme.0", "深色模式 (Dark)");
            A(d, "set.theme.1", "淺色模式 (Light)");
            A(d, "set.lbl_port", "預設連線 UDP/TCP 連接埠");
            A(d, "set.lbl_http_port", "預設連線 HTTP 查詢連接埠");
            A(d, "set.lbl_as_path", "AssettoServer.exe 路徑（連線 AI 車流模式，支援下載壓縮檔後一鍵匯入）");
            A(d, "set.btn_browse_short", "瀏覽...");
            A(d, "set.btn_import_as", "一鍵匯入包");
            A(d, "set.btn_ai_guide", "AI 安裝教學");
            A(d, "set.chk_confirm_mod", "拖入/安裝 MOD 壓縮檔前彈出確認視窗");
            A(d, "set.chk_confirm_host", "開啟本機連線伺服器前彈出確認視窗");
            A(d, "set.btn_save", "儲存全部設定");
            A(d, "set.btn_restore", "還原原定預設設定");
            A(d, "set.btn_open_cfg", "開啟遊戲設定目錄");
            A(d, "set.btn_open_game", "開啟遊戲根目錄");
            A(d, "set.card_diag", "連線網路診斷與防火牆");
            A(d, "set.btn_firewall", "一鍵放行連線防火牆連接埠 (系統管理員)");
            A(d, "set.btn_run_diag", "重新整理本機網路與檔案自檢");
            A(d, "set.restore_confirm_msg", "確定要將啟動器的所有設定還原為原定預設值嗎？\r\n（包含預設連接埠、單人/連線物理規則、確認彈窗開關、語言與主題，並自動重新偵測 Steam 遊戲路徑；不會刪除任何遊戲或 MOD 檔案）");
            A(d, "set.restore_confirm_title", "確認還原預設設定");
            A(d, "set.restore_done_msg", "已還原為原定預設設定！");
            A(d, "set.restore_done_title", "還原完成");
            A(d, "set.fbd_desc", "請選擇神力科莎安裝目錄 (包含 acs.exe)");
            A(d, "set.detect_ok_msg", "已自動找到神力科莎路徑：\r\n{0}");
            A(d, "set.detect_ok_title", "偵測成功");
            A(d, "set.detect_fail_msg", "未能自動偵測到 Steam 中的神力科莎，請手動選擇目錄。");
            A(d, "set.detect_fail_title", "未找到");
            A(d, "set.save_ok_msg", "全部設定已儲存！");
            A(d, "set.save_ok_title", "已儲存");
            A(d, "set.fw_ok_msg", "已新增 Windows 防火牆連入放行規則 (9600 / 8081 / 45678)！");
            A(d, "set.fw_ok_title", "完成");
            A(d, "set.fw_err_msg", "未能新增防火牆規則：\r\n{0}");

            A(d, "diag.sec_net", "=== 本機網路介面 (IPv4) ===");
            A(d, "diag.sec_dpi", "=== 螢幕顯示與高解析縮放 (DPI) ===");
            A(d, "diag.dpi_line", "  目前視窗 DPI  : {0} DPI ({1}% 縮放 · Per-Monitor V2 高畫質向量渲染)");
            A(d, "diag.sec_files", "=== 遊戲核心檔案自檢 ===");
            A(d, "diag.appid_auto", "啟動遊戲時將自動建立");
            A(d, "diag.cars_count", "  已掃描車輛   : {0}");
            A(d, "diag.tracks_count", "  已掃描賽道   : {0}");
            A(d, "diag.mods_count", "  使用者 MOD 數: {0}");
            A(d, "diag.sec_ai", "=== 連線 AI 車流環境自檢 ===");
            A(d, "diag.as_ok", "OK (已綁定)");
            A(d, "diag.as_no", "未安裝/未綁定");
            A(d, "diag.csp_ok", "OK (dwrite.dll 已安裝)");
            A(d, "diag.csp_no", "未安裝 (進 AI 房必裝)");
            A(d, "diag.sec_tips", "=== 遠端連線提示 ===");
            A(d, "diag.tip1", "1. 同區網/Wi-Fi：直接建房，好友在連線頁自動發現房間。");
            A(d, "diag.tip2", "2. 異地連線：推薦雙方安裝 Radmin VPN 或 ZeroTier，輸入虛擬 IP 探測並直連。");
            A(d, "diag.tip3", "3. 好友無法連線時，房主點擊上方「一鍵放行連線防火牆連接埠」。");
            A(d, "diag.tip4", "4. 連線加 AI 人機：點擊連線頁或設定頁的【AI 安裝教學】一鍵匯入部署。");

            A(d, "msg.select_car_track", "請先選擇車輛與賽道。");
            A(d, "msg.need_acs_msg", "未找到 acs.exe，請先在「啟動器設定」中設定正確的神力科莎安裝目錄。");
            A(d, "msg.need_acs_title", "未找到遊戲");
            A(d, "msg.steam_call_err", "無法呼叫 Steam 啟動：\r\n{0}");
            A(d, "msg.launch_fail_title", "啟動失敗");
            A(d, "msg.no_orig_exe", "未找到 AssettoCorsa.exe，請在「啟動器設定」中檢查遊戲目錄。");
            A(d, "msg.steam_not_running_msg", "偵測到 Steam 用戶端目前未在執行！\r\n神力科莎需要保持 Steam 登入執行才能直接進入比賽/連線房。\r\n\r\n點擊【是】仍嘗試直接啟動遊戲；點擊【否】先去開啟 Steam。");
            A(d, "msg.steam_not_running_title", "Steam 未執行提醒");
            A(d, "msg.acs_launch_err", "啟動 acs.exe 失敗：\r\n{0}");
            A(d, "msg.close_game_err", "關閉遊戲時出錯：\r\n{0}");
            A(d, "msg.folder_missing", "目錄不存在：{0}");
            A(d, "msg.7z_missing", "目前系統未偵測到 7-Zip，暫僅原生支援 .zip 格式壓縮檔。\r\n請下載 .zip 格式版本，或安裝 7-Zip 後再匯入。");
            A(d, "msg.archive_unrecognized_msg", "未能在此壓縮檔中識別出神力科莎的【車輛/賽道 MOD】、【AssettoServer 伺服端】或【CSP 補丁 (dwrite.dll)】。\r\n\r\n提示：若您下載的是 Linux/macOS 版伺服端，請改下載 assetto-server-win-x64.zip。");
            A(d, "msg.archive_unrecognized_title", "未識別的壓縮檔內容");
            A(d, "msg.mod_install_ok_msg", "MOD 安裝成功！共安裝/更新 {0} 項內容，已重新整理所有列表。");
            A(d, "msg.mod_install_ok_title", "安裝完成");
            A(d, "msg.unsupported_archive_title", "不支援的壓縮格式");
            A(d, "msg.archive_err_msg", "解析或安裝壓縮檔時出錯：\r\n{0}");
            A(d, "msg.archive_err_title", "安裝失敗");

            A(d, "ai.net_embedded", "伺服端自帶獨立執行庫 (Self-Contained)");
            A(d, "ai.net_old", "僅偵測到舊版 ({0})，建議安裝 .NET 8.0");
            A(d, "ai.net_none", "未偵測到 Microsoft.AspNetCore.App 8.0");
            A(d, "ai.as_confirm_msg", "偵測到【AssettoServer 連線 AI 伺服端】安裝包：\r\n{0}\r\n\r\n是否自動解壓安裝到獨立安全目錄（避免污染神力科莎根目錄）：\r\n{1}\r\n並自動綁定到啟動器？");
            A(d, "ai.as_confirm_title", "識別到 AssettoServer 伺服端");
            A(d, "ai.as_done_msg", "AssettoServer 伺服端已自動解壓安裝並完成綁定！\r\n\r\n安裝位置：{0}\r\n\r\n下一步提醒：\r\n1. 確保房主與進房好友均已安裝【CSP 補丁 (dwrite.dll)】；\r\n2. 若開服秒退，請在《AI 安裝教學》第 2 步安裝微軟 .NET 8 執行庫。");
            A(d, "ai.as_done_title", "AssettoServer 一鍵部署完成");
            A(d, "ai.csp_game_running", "偵測到神力科莎 (acs.exe) 正在執行，檔案被佔用。\r\n請先關閉遊戲後再安裝 CSP 補丁！");
            A(d, "ai.csp_game_running_title", "請先關閉遊戲");
            A(d, "ai.csp_confirm_msg", "偵測到【CSP 補丁 (Custom Shaders Patch)】安裝包：\r\n{0}\r\n\r\n是否將 dwrite.dll 與 extension 資料夾自動安裝到神力科莎根目錄：\r\n{1} ？\r\n（這是開啟與加入 AI 車流連線房的全員必備補丁）");
            A(d, "ai.csp_confirm_title", "識別到 CSP 補丁包");
            A(d, "ai.csp_done_msg", "CSP 補丁 (Custom Shaders Patch) 已成功安裝到神力科莎根目錄！\r\n\r\n提示：如果好友也要進您的 AI 人機房，把這個壓縮檔傳給好友，讓好友直接拖進啟動器即可一鍵安裝！");
            A(d, "ai.csp_done_title", "CSP 補丁安裝成功");
            A(d, "ai.as_wrong_os_msg", "在您的下載目錄中發現了：\r\n{0}\r\n\r\n注意：這是 Linux / macOS 版本的伺服端，無法在 Windows 執行！\r\n請重新下載檔名包含 win-x64 的【assetto-server-win-x64.zip】。");
            A(d, "ai.as_wrong_os_title", "下載錯系統版本啦");
            A(d, "ai.as_found_msg", "自動在您的【下載 / 桌面】資料夾中找到了安裝包：\r\n{0}\r\n\r\n點擊【是】立即自動解壓到安全目錄並完成綁定（推薦）；\r\n點擊【否】手動瀏覽選擇其他位置的檔案；\r\n點擊【取消】返回。");
            A(d, "ai.as_found_title", "發現已下載的 AssettoServer 壓縮檔");
            A(d, "ai.as_ofd_auto", "請選擇下載好的 assetto-server-win-x64.zip 壓縮檔（或已解壓的 AssettoServer.exe）");
            A(d, "ai.as_ofd_manual", "選擇 AssettoServer.exe 或其壓縮檔 (.zip/.7z/.rar)");
            A(d, "ai.as_ofd_filter", "AssettoServer 壓縮檔或程式 (*.zip;*.7z;*.rar;AssettoServer.exe)|*.zip;*.7z;*.rar;AssettoServer.exe|執行檔 (*.exe)|*.exe|所有檔案 (*.*)|*.*");
            A(d, "ai.as_conflict_msg", "⚠ 警告：偵測到您把 AssettoServer 解壓到了《神力科莎》遊戲根目錄！\r\n\r\n官方明確禁止將 AssettoServer 直接混入遊戲根目錄（其自帶的 steam_api64.dll 會與遊戲本體衝突）。\r\n請將 assetto-server-win-x64.zip 重新匯入（直接拖進本啟動器即可自動裝到獨立目錄），並在 Steam 驗證一次遊戲完整性。");
            A(d, "ai.as_conflict_title", "目錄衝突風險提示");
            A(d, "ai.as_bind_ok_msg", "已成功綁定 AssettoServer 路徑：\r\n{0}");
            A(d, "ai.as_bind_ok_title", "綁定成功");
            A(d, "ai.csp_found_msg", "自動在您的【下載 / 桌面】資料夾中找到了 CSP 補丁壓縮檔：\r\n{0}\r\n\r\n點擊【是】立即自動將 dwrite.dll 與 extension 安裝到神力科莎根目錄；\r\n點擊【否】手動瀏覽選擇其他位置的檔案；\r\n點擊【取消】返回。");
            A(d, "ai.csp_found_title", "發現已下載的 CSP 補丁包");
            A(d, "ai.csp_ofd_title", "請選擇下載好的 CSP 補丁壓縮檔 (如 lights-patch-v0.2.xx.zip) 或解壓出的 dwrite.dll");
            A(d, "ai.csp_ofd_filter", "CSP 補丁壓縮檔或 dwrite.dll (*.zip;*.7z;*.rar;dwrite.dll)|*.zip;*.7z;*.rar;dwrite.dll|所有檔案 (*.*)|*.*");
            A(d, "ai.csp_incomplete_msg", "所選 dwrite.dll 同級目錄下未找到 extension 資料夾，請直接選擇完整的 CSP .zip 壓縮檔匯入！");
            A(d, "ai.csp_incomplete_title", "檔案不完整");
            A(d, "ai.join_need_csp_msg", "目前要進入的房間開啟了【AssettoServer AI 人機車流模式】，但偵測到本機尚未安裝 CSP 補丁 (dwrite.dll)！\r\n\r\n未安裝 CSP 直接啟動原版遊戲會導致無法進房、秒退或看不見路上的 AI 車流。\r\n\r\n點擊【是】立即開啟《AI / CSP 一鍵安裝精靈》（推薦）；\r\n點擊【否】仍嘗試強行啟動進房；\r\n點擊【取消】返回。");
            A(d, "ai.join_need_csp_title", "缺少連線 AI 必備的 CSP 補丁");

            A(d, "host.need_as_msg", "您選擇了【AssettoServer (AI 車流模式)】，但尚未綁定 AssettoServer.exe！\r\n\r\n如果您已經下載了壓縮檔但不知道怎麼裝（或還沒下載），請點擊【是】開啟《連線 AI 人機保姆級安裝與一鍵匯入精靈》！\r\n（點擊【否】可直接手動瀏覽已有的 AssettoServer.exe）");
            A(d, "host.need_as_title", "尚未完成 AI 伺服端部署");
            A(d, "host.no_acserver_msg", "未找到 server\\acServer.exe，請在 Steam 中驗證遊戲完整性。");
            A(d, "host.no_acserver_title", "缺少伺服端");
            A(d, "host.select_track", "請選擇一條賽道。");
            A(d, "host.no_spline_msg", "目前所選賽道【{0}】不包含 AI 行駛路線檔案 (ai\\fast_lane.ai)！\r\n\r\nAssettoServer 開啟 AI 人機車流時，賽道必須帶有 AI 路線（所有遊戲內建/官方 DLC 賽道，以及首都高 SRP 含 AI 版均自帶該檔案），否則伺服端可能直接報錯停止或刷不出 AI。\r\n\r\n建議點【否】返回更換賽道；是否仍要強行嘗試啟動？");
            A(d, "host.no_spline_title", "目前賽道缺少 AI 路線");
            A(d, "host.select_car", "請至少勾選 1 輛允許進入房間的車輛。");
            A(d, "host.enter_pwd", "您已勾選「設定伺服器密碼」，請輸入密碼或取消勾選。");
            A(d, "host.start_err_msg", "啟動連線伺服器失敗：\r\n{0}");

            A(d, "aiguide.title", "連線 AI 人機 (AssettoServer 車流模式) 保姆級安裝教學與一鍵部署");
            A(d, "aiguide.banner_title", "連線 AI 人機 (AssettoServer 車流模式) 保姆級安裝與一鍵部署");
            A(d, "aiguide.banner_sub", "下載完壓縮檔不知道幹嘛？按下面 3 步點【自動掃描下載夾 / 一鍵安裝】，啟動器全自動幫您解壓並設定！");
            A(d, "aiguide.status_head", "本機 AI 連線環境即時自檢（全綠即可直接開服）：");
            A(d, "aiguide.btn_refresh", "重新整理");
            A(d, "aiguide.chk1_ok", "✔ [房主必裝] 1. AssettoServer 伺服端：已就緒 ({0})");
            A(d, "aiguide.chk1_no", "✖ [房主必裝] 1. AssettoServer 伺服端：未安裝（下載 win-x64.zip 後點下方【步驟 1 一鍵安裝】自動搞定）");
            A(d, "aiguide.chk2_ok", "✔ [房主必裝] 2. 微軟 .NET 8 伺服端執行庫：已就緒 ({0})");
            A(d, "aiguide.chk2_no", "⚠ [房主必裝] 2. 微軟 .NET 8 伺服端執行庫：{0}（若開服秒退請按【步驟 2】安裝）");
            A(d, "aiguide.chk3_ok", "✔ [全員必裝] 3. CSP 補丁 (dwrite.dll + extension)：本機已安裝（提醒：進房好友也必須裝 CSP）");
            A(d, "aiguide.chk3_no", "✖ [全員必裝] 3. CSP 補丁 (Custom Shaders Patch)：本機未安裝（下載後點下方【步驟 3 一鍵安裝】）");
            A(d, "aiguide.chk4_none", "• [目前賽道] 4. 賽道 AI 路線偵測：尚未在連線主持頁選擇賽道");
            A(d, "aiguide.chk4_ok", "✔ [目前賽道] 4. 賽道 AI 路線 (fast_lane.ai)：【{0}】支援 AI 車流");
            A(d, "aiguide.chk4_no", "⚠ [目前賽道] 4. 賽道 AI 路線：【{0}】無 AI 路線檔案，開服前請換內建/DLC/SRP 等地圖");
            A(d, "aiguide.s1_title", "【步驟 1 · 僅房主需要】下載並一鍵安裝 AssettoServer 伺服端（進房好友不用裝）");
            A(d, "aiguide.s1_desc", "① 點【1. 開啟下載頁】，在網頁下方 Assets 裡下載 assetto-server-win-x64.zip（認準 win-x64，不要下 linux/osx，也別手動放進遊戲目錄）。\r\n② 下載完不知道幹嘛？不用自己解壓！直接點【2. 自動掃描下載夾 / 一鍵匯入安裝】，自動解壓到獨立安全目錄並綁定好路徑！");
            A(d, "aiguide.s1_btn_dl", "1. 開啟下載頁 (win-x64.zip) ↗");
            A(d, "aiguide.s1_btn_auto", "2. 自動掃描「下載」夾 / 一鍵安裝");
            A(d, "aiguide.s1_btn_pick", "手動選已有 exe");
            A(d, "aiguide.s1_btn_open", "開啟伺服端目錄");
            A(d, "aiguide.s2_title", "【步驟 2 · 僅房主需要】檢查微軟 ASP.NET Core Runtime 8.0 執行庫（進房好友不用裝）");
            A(d, "aiguide.s2_desc", "AssettoServer 需要微軟 .NET 8 執行環境才能啟動。如果上方第 2 項顯示「未偵測到」或開服後秒退，請點右側按鈕開啟微軟官網，\r\n在【ASP.NET Core Runtime 8.0】下點擊下載 Windows【Hosting Bundle】或【x64】安裝包，雙擊裝完後點上方「重新整理」。");
            A(d, "aiguide.s2_btn_dl", "開啟微軟 .NET 8 下載頁 ↗");
            A(d, "aiguide.s3_title", "【步驟 3 · 房主 + 所有進房好友必裝】安裝 CSP 補丁 (Custom Shaders Patch)");
            A(d, "aiguide.s3_desc", "① 原版用戶端無法同步 AI 車流，房主和每位進房好友都必須裝 CSP！點【1. 開啟 CSP 官網】下載最新包 (lights-patch-v0.2.xx.zip)。\r\n② 下載完同樣不用手動解壓找目錄！點【2. 自動掃描下載夾 / 一鍵安裝 CSP】，自動把 dwrite.dll 與 extension 裝入遊戲根目錄！");
            A(d, "aiguide.s3_btn_dl", "1. 開啟 CSP 官網下載補丁 ↗");
            A(d, "aiguide.s3_btn_auto", "2. 自動掃描「下載」夾 / 一鍵安裝 CSP");
            A(d, "aiguide.s3_btn_open", "開啟遊戲根目錄");
            A(d, "aiguide.s4_title", "【步驟 4 · 正式開服與好友進房流程】");
            A(d, "aiguide.s4_desc", "1) 房主點下方【切換到 AI 車流模式】，選一條帶 AI 路線的賽道（原版/DLC 賽道或首都高 SRP 含 AI 版）並勾選車輛（同時作為玩家車與 AI 車流）；\r\n2) 設好 AI 難度與數量 → 點【啟動本機連線房】→ 房主點【本機一鍵加入】；好友裝好 CSP 與相同車輛/地圖 MOD 後在【加入房間】直接進房即可！");
            A(d, "aiguide.foot_tip", "小提醒：以後下載的任何 MOD / AssettoServer / CSP 壓縮檔，直接拖入主視窗也能自動識別安裝！");
            A(d, "aiguide.btn_switch_ai", "切換到 AI 車流模式");

            A(d, "moddlg.title", "偵測到 MOD 壓縮檔 - 確認安裝");
            A(d, "moddlg.head", "是否安裝壓縮檔：{0} ？");
            A(d, "moddlg.target", "安裝目錄：{0}");
            A(d, "moddlg.col_type", "類型");
            A(d, "moddlg.col_name", "名稱");
            A(d, "moddlg.col_id", "資料夾 ID");
            A(d, "moddlg.col_author", "作者");
            A(d, "moddlg.col_status", "狀態");
            A(d, "moddlg.status_overwrite", "覆蓋更新");
            A(d, "moddlg.status_new", "全新安裝");
            A(d, "moddlg.btn_ok", "確認安裝 MOD");

            A(d, "srvdlg.title", "確認開啟本機連線伺服器");
            A(d, "srvdlg.head", "確認開啟本機區域網路伺服器嗎？");
            A(d, "srvdlg.sub_ai", "開啟後將啟動 AssettoServer (AI 車流模式) 並向區域網路廣播房間資訊：");
            A(d, "srvdlg.sub_ac", "開啟後將啟動官方 acServer.exe 並向區域網路廣播房間資訊：");
            A(d, "srvdlg.line_room", "房間名稱：{0}");
            A(d, "srvdlg.line_ip", "本機 IP ：{0}");
            A(d, "srvdlg.line_track", "賽道    ：[{0}] {1}");
            A(d, "srvdlg.line_players", "人數/密碼：最多 {0} 名真人{1} | {2}");
            A(d, "srvdlg.line_players_ai", " + {0} 輛 AI 車流");
            A(d, "srvdlg.pwd_yes", "已設密碼");
            A(d, "srvdlg.pwd_no", "無密碼");
            A(d, "srvdlg.line_ports", "連接埠  ：UDP/TCP {0} | HTTP {1}");
            A(d, "srvdlg.line_mode_ai", "賽程模式：AI 無限自由練習巡航 (AssettoServer AI 專用模式)");
            A(d, "srvdlg.line_mode_ac", "賽程模式：{0} (練習{1}分 / 排位{2}分 / 正賽{3}圈)");
            A(d, "srvdlg.line_rules", "物理規則：胎耗 {0}% | 油耗 {1}% | 車損 {2}% | 出界限 {3} 胎 | 天氣 {4}");
            A(d, "srvdlg.line_assists", "電子輔助：ABS({0}) / TC({1}) / 穩定({2}) / 自動離合({3}) / 自動換檔({4}) / 暖胎毯({5})");
            A(d, "srvdlg.line_engine", "伺服端  ：{0}");
            A(d, "srvdlg.engine_ai", "AssettoServer AI 車流模式（{0}，{1} 輛 AI，需全員安裝 CSP）");
            A(d, "srvdlg.engine_ac", "官方 acServer.exe（純真人連線）");
            A(d, "srvdlg.line_content", "所需內容：{0}");
            A(d, "srvdlg.cars_header", "允許出戰車輛（共 {0} 輛）：");
            A(d, "srvdlg.btn_ok", "確認開啟伺服器");

            return d;
        }

        private static Dictionary<string, string> BuildEn()
        {
            Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.Ordinal);
            A(d, "app.title", "Assetto Corsa Steam & LAN Launcher v{0}");
            A(d, "app.sidebar_sub", "AC LAN Launcher v{0}");
            A(d, "nav.home", "  Home · Single Player");
            A(d, "nav.mods", "  MOD Browser & Manager");
            A(d, "nav.lan", "  Multiplayer (Join / Host)");
            A(d, "nav.settings", "  Launcher Settings");
            A(d, "side.launch_steam", "Launch via Steam");
            A(d, "side.launch_orig", "Original AC Launcher");
            A(d, "side.drag_hint", "Drop MOD / AI / CSP archives anywhere");
            A(d, "status.detecting", "Detecting game...");
            A(d, "status.detected", "● Assetto Corsa Detected (Steam)");
            A(d, "status.not_found", "● Game folder not found. Set it in Launcher Settings.");
            A(d, "top.ip_banner", "Local LAN IP: {0}");

            A(d, "origin.base", "Base");
            A(d, "origin.dlc", "DLC");
            A(d, "origin.mod", "MOD");
            A(d, "origin.filter_all", "All Origins");
            A(d, "origin.filter_base", "Base Game Only");
            A(d, "origin.filter_dlc", "Official DLC Only");
            A(d, "origin.filter_mod", "User MODs Only");
            A(d, "legend.prefix", "Legend:");
            A(d, "legend.base", "Base");
            A(d, "legend.dlc", "Official DLC");
            A(d, "legend.mod", "User MOD");
            A(d, "car.missing_local", "{0} (Not Installed)");

            A(d, "common.not_configured", "Not Set");
            A(d, "common.available", "Available");
            A(d, "common.not_found", "Not Found");
            A(d, "common.tip", "Notice");
            A(d, "common.error", "Error");
            A(d, "common.warning", "Warning");
            A(d, "common.cancel", "Cancel");
            A(d, "common.close", "Close");
            A(d, "common.unknown", "Unknown");
            A(d, "common.yes", "Yes");
            A(d, "common.no", "No");
            A(d, "common.on", "On");
            A(d, "common.off", "Off");
            A(d, "common.ok_status", "OK");
            A(d, "common.missing", "Missing");

            A(d, "btn.game_running_close", "Game Running (Click to Stop)");
            A(d, "btn.game_running_short", "Running (Click to Stop)");

            A(d, "home.card_drive", "Car, Track & Race Session");
            A(d, "home.lbl_car", "Select Car");
            A(d, "home.lbl_skin", "Livery (Skin)");
            A(d, "home.lbl_track", "Select Track / Layout");
            A(d, "home.lbl_mode", "Session Mode");
            A(d, "home.mode.0", "Hotlap");
            A(d, "home.mode.1", "Practice");
            A(d, "home.mode.2", "Sprint Race");
            A(d, "home.mode.3", "Race");
            A(d, "home.mode.4", "Full Race Weekend (Practice + Qualify + Race)");
            A(d, "home.lbl_practice_min", "Practice (min)");
            A(d, "home.lbl_qualify_min", "Qualify (min)");
            A(d, "home.lbl_race_laps", "Race Laps");
            A(d, "home.lbl_ai_count", "AI Opponents");
            A(d, "home.lbl_ai_level", "AI Level (%)");
            A(d, "home.lbl_weather", "Weather");
            A(d, "home.weather.0", "3_clear (Clear)");
            A(d, "home.weather.1", "4_mid_clear (Mid Clear)");
            A(d, "home.weather.2", "5_light_clouds (Light Clouds)");
            A(d, "home.weather.3", "6_mid_clouds (Mid Clouds)");
            A(d, "home.weather.4", "7_heavy_clouds (Overcast)");
            A(d, "home.lbl_time", "Time of Day");
            A(d, "home.time.0", "09:30 (Morning)");
            A(d, "home.time.1", "13:00 (Noon)");
            A(d, "home.time.2", "16:30 (Afternoon)");
            A(d, "home.time.3", "17:45 (Sunset)");
            A(d, "home.btn_start", "Start Single Player (acs.exe)");
            A(d, "home.card_rules", "Difficulty, Assists & Realism");
            A(d, "home.lbl_abs", "ABS Braking");
            A(d, "home.lbl_tc", "Traction Control (TC)");
            A(d, "home.assist.0", "Off");
            A(d, "home.assist.1", "Factory");
            A(d, "home.assist.2", "Forced On");
            A(d, "home.lbl_tyre_wear", "Tyre Wear Rate (%) [0=Off]");
            A(d, "home.lbl_fuel_rate", "Fuel Rate (%) [0=Off]");
            A(d, "home.lbl_damage", "Damage Multiplier (%) [0=Off]");
            A(d, "home.lbl_tyres_out", "Allowed Tyres Out");
            A(d, "home.chk_penalties", "Enable Track Limits Penalties (Cut Detection)");
            A(d, "home.chk_stability", "Enable Stability Control");
            A(d, "home.chk_autoclutch", "Enable Auto Clutch");
            A(d, "home.chk_autoshifter", "Enable Auto Shifter");
            A(d, "home.chk_blankets", "Enable Tyre Blankets (Pre-heated Tyres)");
            A(d, "home.lbl_presets", "Quick Realism Presets:");
            A(d, "home.btn_preset_gamer", "Beginner");
            A(d, "home.btn_preset_balanced", "Standard");
            A(d, "home.btn_preset_pro", "Hardcore Pro");
            A(d, "home.btn_rescan", "Rescan Cars & Tracks Library");
            A(d, "home.rescan_done_msg", "Scan complete: {0} cars and {1} track layouts found.");
            A(d, "home.rescan_done_title", "Scan Complete");
            A(d, "home.card_stats", "Content Library Statistics");
            A(d, "home.stats_text", "Game Path: {0}    |    Server (acServer.exe): {1}\r\nCars: {2} total (Base {3} / DLC {4} / MOD {5})    |    Tracks: {6} layouts (Base {7} / DLC {8} / MOD {9})");

            A(d, "mods.card_list", "Installed User MODs (Install, Export & Remove)");
            A(d, "mods.drop_banner", "Drag & drop MOD / AssettoServer / CSP archives (.zip/.7z/.rar) here or click to install");
            A(d, "mods.filter.0", "All MODs");
            A(d, "mods.filter.1", "Cars Only");
            A(d, "mods.filter.2", "Tracks Only");
            A(d, "mods.btn_export", "Export ZIP");
            A(d, "mods.btn_open_folder", "Open Folder");
            A(d, "mods.btn_delete", "Delete MOD");
            A(d, "mods.col_type", "Type");
            A(d, "mods.col_name", "MOD Name");
            A(d, "mods.col_id", "Folder ID");
            A(d, "mods.col_author", "Author");
            A(d, "mods.type_car", "Car MOD");
            A(d, "mods.type_track", "Track MOD");
            A(d, "mods.type_car_patch", "Car Patch/Skin");
            A(d, "mods.type_track_patch", "Track Patch");
            A(d, "mods.author_patch", "Patch Pack");
            A(d, "mods.author_unknown", "Unknown");
            A(d, "mods.count_initial", "0 user MODs found (Safe Mode: Base Game & Official DLC are hidden and protected)");
            A(d, "mods.count_fmt", "{0} user MODs ({1} shown) | Ctrl/Shift-select multiple MODs and export as ZIP to share");
            A(d, "mods.card_sites", "Popular Assetto Corsa MOD Sites");
            A(d, "mods.site.0.title", "Overtake.gg (RaceDepartment)");
            A(d, "mods.site.0.desc", "World's largest AC MOD community: cars, tracks, skins & apps");
            A(d, "mods.site.1.title", "Assetto World");
            A(d, "mods.site.1.desc", "Clean interface with fast, no-signup car and track MOD downloads");
            A(d, "mods.site.2.title", "Vosán (Drift)");
            A(d, "mods.site.2.desc", "Dedicated hub for drift car packs, touge & drift tracks");
            A(d, "mods.site.3.title", "Shutoko Revival Project (SRP)");
            A(d, "mods.site.3.desc", "Iconic Tokyo Shutoko highway freeroam & traffic multiplayer map");
            A(d, "mods.site.4.title", "Race Sim Studio (RSS)");
            A(d, "mods.site.4.desc", "Studio-grade F1, GT3 & formula racing car MODs");
            A(d, "mods.site.5.title", "VRC Modding Team");
            A(d, "mods.site.5.desc", "High-precision endurance, prototype & classic formula MODs");
            A(d, "mods.site.6.title", "Assetto Corsa Club");
            A(d, "mods.site.6.desc", "Curated collection of classic free car and track MODs");
            A(d, "mods.open_browser_err", "Unable to open browser:\r\n{0}");
            A(d, "mods.ofd_title", "Select Assetto Corsa MOD Archive");
            A(d, "mods.ofd_filter", "MOD Archives (*.zip;*.7z;*.rar)|*.zip;*.7z;*.rar|ZIP Archives (*.zip)|*.zip");
            A(d, "mods.export_none", "Please select 1 or more MODs to export (hold Ctrl or Shift for multi-select).");
            A(d, "mods.export_dir_missing", "Selected MOD directory no longer exists. Please rescan and try again.");
            A(d, "mods.export_sfd_title", "Export MOD Archive (Friends can drop it straight into this launcher)");
            A(d, "mods.export_sfd_filter", "ZIP Archive (*.zip)|*.zip");
            A(d, "mods.export_ok_msg", "Exported {0} MOD(s) to:\r\n{1}\r\n\r\nFriends can drag this ZIP straight into the launcher to install!\r\nOpen the output folder now?");
            A(d, "mods.export_ok_title", "Export Successful");
            A(d, "mods.export_err_msg", "Failed to export MOD archive:\r\n{0}");
            A(d, "mods.export_err_title", "Export Failed");
            A(d, "mods.open_none", "Please select a MOD from the list first.");
            A(d, "mods.del_none", "Please select a MOD to delete.");
            A(d, "mods.del_confirm_msg", "Permanently delete this MOD?\r\n\r\nType: {0}\r\nName: {1}\r\nPath: {2}");
            A(d, "mods.del_confirm_title", "Confirm Delete MOD");
            A(d, "mods.del_done_msg", "Deleted MOD: {0}");
            A(d, "mods.del_done_title", "Deleted");
            A(d, "mods.del_err_msg", "Failed to delete MOD (make sure the game is closed):\r\n{0}");
            A(d, "mods.del_err_title", "Delete Failed");

            A(d, "lan.tab_join", "  Join LAN Room  ");
            A(d, "lan.tab_host", "  Host LAN Room (Server)  ");
            A(d, "join.card_list", "Discovered LAN Rooms (Showing Required MOD / DLC Names)");
            A(d, "join.btn_refresh", "Refresh Rooms");
            A(d, "join.btn_refreshing", "Searching...");
            A(d, "join.col_room", "Room Name");
            A(d, "join.col_ip", "Host IP");
            A(d, "join.col_port", "Port");
            A(d, "join.col_track", "Track");
            A(d, "join.col_tags", "Required MOD / DLC");
            A(d, "join.col_cars", "Allowed Car IDs");
            A(d, "join.col_pwd", "Pwd");
            A(d, "join.card_direct", "Join Room / Direct Connect (LAN / Radmin VPN / ZeroTier)");
            A(d, "join.chk_autoshifter", "Enable Auto Shifter on Join");
            A(d, "join.lbl_ip", "Host IP Address");
            A(d, "join.lbl_port", "Game Port");
            A(d, "join.lbl_http_port", "HTTP Port");
            A(d, "join.btn_probe", "Probe Room (HTTP)");
            A(d, "join.lbl_pwd", "Password (if any)");
            A(d, "join.lbl_car", "Select Your Car (with Base / DLC / MOD badges)");
            A(d, "join.btn_join", "Direct Join Race (acs.exe)");
            A(d, "join.detail_default", "Tip: Click a discovered room above, or enter Host IP and click 'Probe Room (HTTP)' to check required MODs/DLCs and join.\r\nFor [AI Traffic] servers, joining players don't need server files — just install CSP via the button on the right!");
            A(d, "join.btn_ai_guide", "AI Room Guide: Install CSP");
            A(d, "join.searching_detail", "Broadcasting LAN discovery query, please wait...");
            A(d, "join.refresh_found", "Refresh done! Found {0} LAN room(s). Select one above and click Direct Join.");
            A(d, "join.refresh_none", "Refresh done: No LAN rooms auto-discovered. Check subnet/firewall or enter Host IP and click 'Probe Room'.");
            A(d, "join.selected_fmt", "Selected: {0} | Track: {1} | Max Clients: {2}\r\nRequired Content: {3}");
            A(d, "join.probe_enter_ip", "Please enter the Host IP address.");
            A(d, "join.probe_unknown_room", "Unknown Room");
            A(d, "join.probe_ok_fmt", "Probe OK! Room: {0} | Track: {1} | Players: {2}/{3}\r\nRequired Content: {4}");
            A(d, "join.probe_fail_detail", "Probe failed: Unable to reach {0}:{1}");
            A(d, "join.probe_fail_msg", "Failed to probe room info:\r\n{0}");
            A(d, "join.probe_fail_title", "Probe Failed");
            A(d, "join.select_car", "Please select a car to drive.");
            A(d, "join.missing_car_msg", "Car '{0}' is not installed locally and may fail to load. Continue anyway?");
            A(d, "join.missing_car_title", "Missing Car");
            A(d, "join.unreachable_msg", "Cannot connect to http://{0}:{1}/INFO.\r\nPlease verify:\r\n1. Host server is running\r\n2. Host allowed firewall ports in Settings\r\n3. Host IP address is correct\r\n\r\nTry connecting anyway?");
            A(d, "join.unreachable_title", "Server Unreachable");
            A(d, "room.base_only", "Base Game Only (No Extra DLC/MOD)");
            A(d, "room.tag_track_prefix", "Track:");
            A(d, "room.tag_ai_prefix", "[AI Traffic·CSP] ");

            A(d, "host.card_room", "Room Info, Track & Allowed Cars");
            A(d, "host.lbl_room_name", "Room Name");
            A(d, "host.default_room_name", "{0}'s AC LAN Room");
            A(d, "host.lbl_max_clients", "Max Players");
            A(d, "host.chk_use_pwd", "Server Password");
            A(d, "host.chk_show_pwd", "Show Pwd");
            A(d, "host.lbl_track", "Select Track / Layout (with Badges)");
            A(d, "host.lbl_port", "UDP/TCP Port");
            A(d, "host.lbl_http_port", "HTTP Port");
            A(d, "host.lbl_weather", "Weather");
            A(d, "host.lbl_time", "Time of Day");
            A(d, "host.lbl_cars", "Allowed Cars (click row to toggle, search & filter)");
            A(d, "host.mod_warn_has", "Selected: {0} car(s) | ⚠ Includes User MODs — friends must install them");
            A(d, "host.mod_warn_clean", "Selected: {0} car(s) | All Base Game / Official DLC");
            A(d, "host.card_rules", "Sessions, AI Traffic & Physics Rules");
            A(d, "host.lbl_mode", "Session Mode");
            A(d, "host.mode.0", "Free Practice Only");
            A(d, "host.mode.1", "Sprint Race");
            A(d, "host.mode.2", "Practice + Race");
            A(d, "host.mode.3", "Full Weekend (Practice + Qualify + Race)");
            A(d, "host.lbl_practice", "Prac(m)");
            A(d, "host.lbl_qualify", "Qual(m)");
            A(d, "host.lbl_laps", "Laps");
            A(d, "host.lbl_abs", "ABS Rule");
            A(d, "host.lbl_tc", "Traction Control Rule");
            A(d, "host.assist.0", "Disabled (0)");
            A(d, "host.assist.1", "Factory (1)");
            A(d, "host.assist.2", "Forced On (2)");
            A(d, "host.lbl_tyre_wear", "Tyre Wear(%)");
            A(d, "host.lbl_fuel_rate", "Fuel Rate(%)");
            A(d, "host.lbl_damage", "Damage(%)");
            A(d, "host.lbl_tyres_out", "Tyres Out");
            A(d, "host.chk_stability", "Stability");
            A(d, "host.chk_autoclutch", "Auto Clutch");
            A(d, "host.chk_autoshifter", "Auto Shift");
            A(d, "host.chk_blankets", "Blankets");
            A(d, "host.lbl_engine", "Server Engine");
            A(d, "host.engine.0", "Official acServer (Human Only)");
            A(d, "host.engine.1", "AssettoServer (AI Traffic + CSP)");
            A(d, "host.lbl_ai_diff", "AI Tier (Skill)");
            A(d, "host.ai_diff.0", "Beginner (65 km/h)");
            A(d, "host.ai_diff.1", "Standard (95 km/h)");
            A(d, "host.ai_diff.2", "Advanced (125 km/h)");
            A(d, "host.ai_diff.3", "Hardcore (155 km/h)");
            A(d, "host.lbl_ai_count", "AI Count");
            A(d, "host.ai_status_off", "Current: Human multiplayer only. Want AI traffic? Click 'AI Setup Guide' →");
            A(d, "host.ai_status_no_srv", "⚠ AssettoServer not bound! Click 'AI Setup Guide' for 1-click install →");
            A(d, "host.ai_status_no_csp", "⚠ Server ready, but CSP is missing locally! Click button on right →");
            A(d, "host.ai_status_no_trk", "⚠ Track lacks AI spline (fast_lane.ai). Pick a base/DLC/SRP-AI track");
            A(d, "host.ai_status_ready", "✔ AI Traffic ready (Server + CSP + AI Spline OK; infinite Practice locked)");
            A(d, "host.btn_ai_guide", "AI Setup Guide / 1-Click Import");
            A(d, "host.btn_start_srv", "Start LAN Server");
            A(d, "host.btn_stop_srv", "Stop Server");
            A(d, "host.btn_join_own", "Join Own Server");
            A(d, "host.card_console", "Host Car & Server Console");
            A(d, "host.lbl_my_car", "My Car When Joining:");
            A(d, "host.btn_copy_ip", "Copy My LAN IP ({0})");
            A(d, "host.log_copied_ip", "[Tip] Copied local LAN IP: {0}");
            A(d, "host.log_waiting", "Waiting to start local LAN server...\r\nTip: Click 'Start LAN Server' to review settings, start server & broadcast on LAN.\r\n");
            A(d, "host.log_cleaned_procs", "[System] Cleaned {0} leftover server process(es) to free multiplayer ports.");
            A(d, "host.log_starting", "[System] Starting LAN room: {0} (Ports {1}/{2})");
            A(d, "host.log_stopped", "[System] LAN server stopped.");
            A(d, "host.log_beacon_on", "[System] LAN broadcast started. Local IP: {0}");
            A(d, "host.log_tags", "[System] Room Content Tags: {0}");
            A(d, "host.log_hint_dotnet", "[Troubleshoot] Missing Microsoft ASP.NET Core Runtime 8.0! Open 'AI Setup Guide' Step 2 to install.");
            A(d, "host.log_hint_spline", "[Troubleshoot] Track lacks AI spline (ai\\fast_lane.ai). Switch to a base/DLC track or SRP AI layout!");
            A(d, "host.log_hint_port", "[Troubleshoot] Port in use (10048). Retry Start or change UDP/TCP & HTTP ports.");

            A(d, "set.card_main", "Global Launcher Settings");
            A(d, "set.lbl_ac_path", "Assetto Corsa Install Folder (contains acs.exe)");
            A(d, "set.btn_browse", "Browse...");
            A(d, "set.btn_autodetect", "Auto-Detect Steam Game Path");
            A(d, "set.lbl_player_name", "Driver Name");
            A(d, "set.lbl_team_name", "Team Name");
            A(d, "set.lbl_steam_guid", "Steam64 ID / GUID (Optional)");
            A(d, "set.lbl_language", "Language / 界面语言");
            A(d, "set.lbl_theme", "UI Theme (Instant Switch)");
            A(d, "set.theme.0", "Dark Mode");
            A(d, "set.theme.1", "Light Mode");
            A(d, "set.lbl_port", "Default UDP/TCP Port");
            A(d, "set.lbl_http_port", "Default HTTP Query Port");
            A(d, "set.lbl_as_path", "AssettoServer.exe Path (AI Traffic mode; supports 1-click ZIP import)");
            A(d, "set.btn_browse_short", "Browse");
            A(d, "set.btn_import_as", "Import ZIP");
            A(d, "set.btn_ai_guide", "AI Guide");
            A(d, "set.chk_confirm_mod", "Show confirmation dialog before installing MOD archives");
            A(d, "set.chk_confirm_host", "Show confirmation dialog before starting LAN server");
            A(d, "set.btn_save", "Save All Settings");
            A(d, "set.btn_restore", "Restore Default Settings");
            A(d, "set.btn_open_cfg", "Open Game Config Folder");
            A(d, "set.btn_open_game", "Open Game Root Folder");
            A(d, "set.card_diag", "Network Diagnostics & Firewall");
            A(d, "set.btn_firewall", "Allow LAN Ports in Firewall (Admin)");
            A(d, "set.btn_run_diag", "Refresh Network & File Check");
            A(d, "set.restore_confirm_msg", "Restore all launcher settings to defaults?\r\n(Resets ports, rules, prompts, theme & system language, and re-detects Steam path. No game/MOD files are deleted.)");
            A(d, "set.restore_confirm_title", "Confirm Restore Defaults");
            A(d, "set.restore_done_msg", "Default settings restored!");
            A(d, "set.restore_done_title", "Restored");
            A(d, "set.fbd_desc", "Select Assetto Corsa install folder (containing acs.exe)");
            A(d, "set.detect_ok_msg", "Assetto Corsa path detected:\r\n{0}");
            A(d, "set.detect_ok_title", "Detected");
            A(d, "set.detect_fail_msg", "Could not auto-detect Assetto Corsa in Steam. Please select manually.");
            A(d, "set.detect_fail_title", "Not Found");
            A(d, "set.save_ok_msg", "All settings saved!");
            A(d, "set.save_ok_title", "Saved");
            A(d, "set.fw_ok_msg", "Added Windows Firewall inbound rules (9600 / 8081 / 45678)!");
            A(d, "set.fw_ok_title", "Done");
            A(d, "set.fw_err_msg", "Failed to add firewall rules:\r\n{0}");

            A(d, "diag.sec_net", "=== Local Network Interfaces (IPv4) ===");
            A(d, "diag.sec_dpi", "=== Display & High-DPI Scaling ===");
            A(d, "diag.dpi_line", "  Window DPI     : {0} DPI ({1}% · Per-Monitor V2 Crisp Vector)");
            A(d, "diag.sec_files", "=== Core Game Files Check ===");
            A(d, "diag.appid_auto", "Auto-created on launch");
            A(d, "diag.cars_count", "  Scanned Cars   : {0}");
            A(d, "diag.tracks_count", "  Scanned Tracks : {0}");
            A(d, "diag.mods_count", "  User MODs      : {0}");
            A(d, "diag.sec_ai", "=== AI Traffic Environment Check ===");
            A(d, "diag.as_ok", "OK (Configured)");
            A(d, "diag.as_no", "Not installed / not set");
            A(d, "diag.csp_ok", "OK (dwrite.dll found)");
            A(d, "diag.csp_no", "Missing (Required for AI)");
            A(d, "diag.sec_tips", "=== Multiplayer Tips ===");
            A(d, "diag.tip1", "1. Same LAN / Wi-Fi: Host a room and friends will see it automatically.");
            A(d, "diag.tip2", "2. Remote VPN: Use Radmin VPN or ZeroTier, enter Host IP & Probe.");
            A(d, "diag.tip3", "3. Connection issues? Click 'Allow LAN Ports in Firewall' above.");
            A(d, "diag.tip4", "4. For AI traffic: Click 'AI Guide' for step-by-step 1-click setup.");

            A(d, "msg.select_car_track", "Please select a car and track first.");
            A(d, "msg.need_acs_msg", "acs.exe not found. Please set the Assetto Corsa path in Launcher Settings.");
            A(d, "msg.need_acs_title", "Game Not Found");
            A(d, "msg.steam_call_err", "Failed to launch via Steam:\r\n{0}");
            A(d, "msg.launch_fail_title", "Launch Failed");
            A(d, "msg.no_orig_exe", "AssettoCorsa.exe not found. Check your game path in Settings.");
            A(d, "msg.steam_not_running_msg", "Steam client is not running!\r\nAssetto Corsa requires Steam running in the background to enter races.\r\n\r\nClick [Yes] to try launching anyway, or [No] to open Steam first.");
            A(d, "msg.steam_not_running_title", "Steam Not Running");
            A(d, "msg.acs_launch_err", "Failed to launch acs.exe:\r\n{0}");
            A(d, "msg.close_game_err", "Failed to close game:\r\n{0}");
            A(d, "msg.folder_missing", "Folder does not exist: {0}");
            A(d, "msg.7z_missing", "7-Zip not detected. Only .zip archives are supported natively.\r\nPlease use a .zip archive or install 7-Zip.");
            A(d, "msg.archive_unrecognized_msg", "No Assetto Corsa [Car/Track MOD], [AssettoServer], or [CSP Patch (dwrite.dll)] detected.\r\n\r\nTip: Download assetto-server-win-x64.zip for Windows (not Linux/macOS).");
            A(d, "msg.archive_unrecognized_title", "Unrecognized Archive");
            A(d, "msg.mod_install_ok_msg", "MOD installation complete! {0} item(s) installed/updated.");
            A(d, "msg.mod_install_ok_title", "Install Complete");
            A(d, "msg.unsupported_archive_title", "Unsupported Format");
            A(d, "msg.archive_err_msg", "Failed to extract or install archive:\r\n{0}");
            A(d, "msg.archive_err_title", "Install Failed");

            A(d, "ai.net_embedded", "Bundled Self-Contained Runtime");
            A(d, "ai.net_old", "Older runtime only ({0}); .NET 8.0 recommended");
            A(d, "ai.net_none", "Microsoft.AspNetCore.App 8.0 not found");
            A(d, "ai.as_confirm_msg", "Detected [AssettoServer AI Server] package:\r\n{0}\r\n\r\nExtract to isolated folder (keeps AC root clean):\r\n{1}\r\nand bind automatically?");
            A(d, "ai.as_confirm_title", "AssettoServer Detected");
            A(d, "ai.as_done_msg", "AssettoServer installed and configured!\r\n\r\nLocation: {0}\r\n\r\nNext steps:\r\n1. Ensure Host and friends have [CSP (dwrite.dll)] installed;\r\n2. If server exits immediately, install .NET 8 Runtime in Guide Step 2.");
            A(d, "ai.as_done_title", "AssettoServer Ready");
            A(d, "ai.csp_game_running", "acs.exe is currently running. Please close the game before installing CSP!");
            A(d, "ai.csp_game_running_title", "Close Game First");
            A(d, "ai.csp_confirm_msg", "Detected [CSP (Custom Shaders Patch)] package:\r\n{0}\r\n\r\nInstall dwrite.dll and extension/ to AC root:\r\n{1}?\r\n(Required by Host and all friends for AI Traffic rooms)");
            A(d, "ai.csp_confirm_title", "CSP Patch Detected");
            A(d, "ai.csp_done_msg", "CSP (Custom Shaders Patch) installed to AC root!\r\n\r\nTip: Send this ZIP to friends so they can drag & drop it here too!");
            A(d, "ai.csp_done_title", "CSP Installed");
            A(d, "ai.as_wrong_os_msg", "Found in Downloads:\r\n{0}\r\n\r\nThis is a Linux/macOS build and cannot run on Windows!\r\nPlease download [assetto-server-win-x64.zip].");
            A(d, "ai.as_wrong_os_title", "Wrong OS Package");
            A(d, "ai.as_found_msg", "Found package in Downloads/Desktop:\r\n{0}\r\n\r\n[Yes] Auto-extract & bind (Recommended);\r\n[No] Browse manually;\r\n[Cancel] Return.");
            A(d, "ai.as_found_title", "AssettoServer Package Found");
            A(d, "ai.as_ofd_auto", "Select assetto-server-win-x64.zip (or extracted AssettoServer.exe)");
            A(d, "ai.as_ofd_manual", "Select AssettoServer.exe or archive (.zip/.7z/.rar)");
            A(d, "ai.as_ofd_filter", "AssettoServer Archive or EXE (*.zip;*.7z;*.rar;AssettoServer.exe)|*.zip;*.7z;*.rar;AssettoServer.exe|Executable (*.exe)|*.exe|All Files (*.*)|*.*");
            A(d, "ai.as_conflict_msg", "⚠ Warning: AssettoServer is inside your AC root folder!\r\n\r\nDo NOT mix AssettoServer into AC root (its steam_api64.dll conflicts with acs.exe).\r\nDrop assetto-server-win-x64.zip here to install cleanly in an isolated folder.");
            A(d, "ai.as_conflict_title", "Folder Conflict Warning");
            A(d, "ai.as_bind_ok_msg", "Bound AssettoServer path:\r\n{0}");
            A(d, "ai.as_bind_ok_title", "Configured");
            A(d, "ai.csp_found_msg", "Found CSP package in Downloads/Desktop:\r\n{0}\r\n\r\n[Yes] Auto-install dwrite.dll + extension to AC root;\r\n[No] Browse manually;\r\n[Cancel] Return.");
            A(d, "ai.csp_found_title", "CSP Package Found");
            A(d, "ai.csp_ofd_title", "Select CSP archive (lights-patch-*.zip) or dwrite.dll");
            A(d, "ai.csp_ofd_filter", "CSP Archive or dwrite.dll (*.zip;*.7z;*.rar;dwrite.dll)|*.zip;*.7z;*.rar;dwrite.dll|All Files (*.*)|*.*");
            A(d, "ai.csp_incomplete_msg", "No 'extension' folder found beside dwrite.dll. Please select the full CSP .zip archive!");
            A(d, "ai.csp_incomplete_title", "Incomplete CSP Files");
            A(d, "ai.join_need_csp_msg", "This room runs [AssettoServer AI Traffic], but CSP (dwrite.dll) is not installed locally!\r\n\r\nWithout CSP you may fail to join or see no AI traffic.\r\n\r\n[Yes] Open AI/CSP Setup Wizard (Recommended);\r\n[No] Join anyway;\r\n[Cancel] Return.");
            A(d, "ai.join_need_csp_title", "CSP Required for AI Room");

            A(d, "host.need_as_msg", "You selected [AssettoServer (AI Traffic)], but AssettoServer.exe is not configured!\r\n\r\n[Yes] Open Step-by-Step AI Setup & 1-Click Import Wizard;\r\n[No] Browse for existing AssettoServer.exe.");
            A(d, "host.need_as_title", "AI Server Not Configured");
            A(d, "host.no_acserver_msg", "server\\acServer.exe not found. Please verify game files in Steam.");
            A(d, "host.no_acserver_title", "Server Missing");
            A(d, "host.select_track", "Please select a track.");
            A(d, "host.no_spline_msg", "Track [{0}] has no AI spline (ai\\fast_lane.ai)!\r\n\r\nAssettoServer requires an AI spline on the track (included in Base/DLC tracks and SRP AI layouts).\r\n\r\nClick [No] to pick another track, or [Yes] to try starting anyway.");
            A(d, "host.no_spline_title", "Track Missing AI Spline");
            A(d, "host.select_car", "Please check at least 1 allowed car.");
            A(d, "host.enter_pwd", "Password is enabled — please enter a password or uncheck the box.");
            A(d, "host.start_err_msg", "Failed to start LAN server:\r\n{0}");

            A(d, "aiguide.title", "Multiplayer AI Traffic (AssettoServer) Setup Wizard & 1-Click Installer");
            A(d, "aiguide.banner_title", "Multiplayer AI Traffic (AssettoServer) Setup Wizard");
            A(d, "aiguide.banner_sub", "Follow the 3 steps below using [Scan Downloads / 1-Click Install] — automatic extraction & setup!");
            A(d, "aiguide.status_head", "Live Local AI Environment Check (All Green = Ready to Host):");
            A(d, "aiguide.btn_refresh", "Re-Check");
            A(d, "aiguide.chk1_ok", "✔ [Host] 1. AssettoServer: Ready ({0})");
            A(d, "aiguide.chk1_no", "✖ [Host] 1. AssettoServer: Not installed (Download win-x64.zip, then click Step 1 button below)");
            A(d, "aiguide.chk2_ok", "✔ [Host] 2. Microsoft .NET 8 Runtime: Ready ({0})");
            A(d, "aiguide.chk2_no", "⚠ [Host] 2. Microsoft .NET 8 Runtime: {0} (Install in Step 2 if server crashes on start)");
            A(d, "aiguide.chk3_ok", "✔ [All Players] 3. CSP (dwrite.dll + extension): Installed (Friends must install CSP too)");
            A(d, "aiguide.chk3_no", "✖ [All Players] 3. CSP (Custom Shaders Patch): Missing (Download & click Step 3 install)");
            A(d, "aiguide.chk4_none", "• [Track] 4. Track AI Spline Check: No track selected in Host tab yet");
            A(d, "aiguide.chk4_ok", "✔ [Track] 4. Track AI Spline (fast_lane.ai): [{0}] supports AI traffic");
            A(d, "aiguide.chk4_no", "⚠ [Track] 4. Track AI Spline: [{0}] lacks AI spline — switch to a Base/DLC/SRP-AI track");
            A(d, "aiguide.s1_title", "[Step 1 · Host Only] Download & 1-Click Install AssettoServer (Joiners skip this)");
            A(d, "aiguide.s1_desc", "1) Open Downloads and grab assetto-server-win-x64.zip under Assets (Windows x64 only, do NOT put in AC root).\r\n2) Click [2. Scan Downloads / 1-Click Install] — extracts to a clean isolated folder and binds automatically!");
            A(d, "aiguide.s1_btn_dl", "1. Download Page (win-x64.zip) ↗");
            A(d, "aiguide.s1_btn_auto", "2. Scan Downloads / 1-Click Install");
            A(d, "aiguide.s1_btn_pick", "Browse exe");
            A(d, "aiguide.s1_btn_open", "Server Folder");
            A(d, "aiguide.s2_title", "[Step 2 · Host Only] Check ASP.NET Core Runtime 8.0 (Joiners skip this)");
            A(d, "aiguide.s2_desc", "AssettoServer requires .NET 8. If item 2 above is yellow or the server exits immediately, open the Microsoft page\r\nand install Windows [Hosting Bundle] or [x64] under ASP.NET Core Runtime 8.0, then click Re-Check.");
            A(d, "aiguide.s2_btn_dl", "Open .NET 8 Download ↗");
            A(d, "aiguide.s3_title", "[Step 3 · Host + All Joiners] Install Custom Shaders Patch (CSP)");
            A(d, "aiguide.s3_desc", "1) Both Host and Friends need CSP to sync AI traffic! Open CSP site and download lights-patch-*.zip.\r\n2) Click [2. Scan Downloads / 1-Click Install CSP] — installs dwrite.dll + extension into your AC root!");
            A(d, "aiguide.s3_btn_dl", "1. Open CSP Website ↗");
            A(d, "aiguide.s3_btn_auto", "2. Scan Downloads / 1-Click Install CSP");
            A(d, "aiguide.s3_btn_open", "Open AC Root");
            A(d, "aiguide.s4_title", "[Step 4 · Hosting & Joining Flow]");
            A(d, "aiguide.s4_desc", "1) Click [Switch to AI Mode] below, pick a track with AI spline & check allowed cars (shared by players & AI);\r\n2) Set AI tier/count → [Start LAN Server] → [Join Own Server]; friends install CSP + same MODs and join from LAN tab!");
            A(d, "aiguide.foot_tip", "Tip: You can also drop any MOD / AssettoServer / CSP .zip straight onto the main window!");
            A(d, "aiguide.btn_switch_ai", "Switch to AI Mode");

            A(d, "moddlg.title", "MOD Archive Detected - Confirm Install");
            A(d, "moddlg.head", "Install archive: {0}?");
            A(d, "moddlg.target", "Target Folder: {0}");
            A(d, "moddlg.col_type", "Type");
            A(d, "moddlg.col_name", "Name");
            A(d, "moddlg.col_id", "Folder ID");
            A(d, "moddlg.col_author", "Author");
            A(d, "moddlg.col_status", "Status");
            A(d, "moddlg.status_overwrite", "Overwrite");
            A(d, "moddlg.status_new", "New Install");
            A(d, "moddlg.btn_ok", "Install MOD");

            A(d, "srvdlg.title", "Confirm Start LAN Server");
            A(d, "srvdlg.head", "Start the local LAN server now?");
            A(d, "srvdlg.sub_ai", "Will start AssettoServer (AI Traffic) and broadcast room info on LAN:");
            A(d, "srvdlg.sub_ac", "Will start official acServer.exe and broadcast room info on LAN:");
            A(d, "srvdlg.line_room", "Room Name : {0}");
            A(d, "srvdlg.line_ip", "Local IP  : {0}");
            A(d, "srvdlg.line_track", "Track     : [{0}] {1}");
            A(d, "srvdlg.line_players", "Slots/Pwd : Max {0} human(s){1} | {2}");
            A(d, "srvdlg.line_players_ai", " + {0} AI traffic");
            A(d, "srvdlg.pwd_yes", "Password Set");
            A(d, "srvdlg.pwd_no", "No Password");
            A(d, "srvdlg.line_ports", "Ports     : UDP/TCP {0} | HTTP {1}");
            A(d, "srvdlg.line_mode_ai", "Session   : Infinite AI Freeroam Practice (AssettoServer AI)");
            A(d, "srvdlg.line_mode_ac", "Session   : {0} (Prac {1}m / Qual {2}m / Race {3} laps)");
            A(d, "srvdlg.line_rules", "Physics   : Tyre {0}% | Fuel {1}% | Dmg {2}% | Tyres Out {3} | Weather {4}");
            A(d, "srvdlg.line_assists", "Assists   : ABS({0}) / TC({1}) / Stab({2}) / Clutch({3}) / Shift({4}) / Blankets({5})");
            A(d, "srvdlg.line_engine", "Engine    : {0}");
            A(d, "srvdlg.engine_ai", "AssettoServer AI Traffic ({0}, {1} AI, CSP required)");
            A(d, "srvdlg.engine_ac", "Official acServer.exe (Human Only)");
            A(d, "srvdlg.line_content", "Required  : {0}");
            A(d, "srvdlg.cars_header", "Allowed Cars ({0} total):");
            A(d, "srvdlg.btn_ok", "Start Server");

            return d;
        }

        private static Dictionary<string, string> BuildJa()
        {
            Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.Ordinal);
            A(d, "app.title", "Assetto Corsa Steam & LAN ランチャー v{0}");
            A(d, "app.sidebar_sub", "AC LAN ランチャー v{0}");
            A(d, "nav.home", "  ホーム · シングルプレイ");
            A(d, "nav.mods", "  MOD 管理とダウンロード");
            A(d, "nav.lan", "  LAN マルチ (参加 / ホスト)");
            A(d, "nav.settings", "  ランチャー設定");
            A(d, "side.launch_steam", "Steam 経由で起動");
            A(d, "side.launch_orig", "純正ランチャーを開く");
            A(d, "side.drag_hint", "MOD / AI / CSP 圧縮ファイルをドロップ可");
            A(d, "status.detecting", "ゲームを検出中...");
            A(d, "status.detected", "● Assetto Corsa を検出しました (Steam)");
            A(d, "status.not_found", "● ゲームフォルダ未検出。「ランチャー設定」で指定してください");
            A(d, "top.ip_banner", "ローカル LAN IP: {0}");

            A(d, "origin.base", "標準");
            A(d, "origin.dlc", "DLC");
            A(d, "origin.mod", "MOD");
            A(d, "origin.filter_all", "すべて");
            A(d, "origin.filter_base", "収録コンテンツ");
            A(d, "origin.filter_dlc", "公式 DLC");
            A(d, "origin.filter_mod", "ユーザー MOD");
            A(d, "legend.prefix", "凡例:");
            A(d, "legend.base", "標準");
            A(d, "legend.dlc", "公式DLC");
            A(d, "legend.mod", "ユーザーMOD");
            A(d, "car.missing_local", "{0} (未インストール)");

            A(d, "common.not_configured", "未設定");
            A(d, "common.available", "利用可能");
            A(d, "common.not_found", "未検出");
            A(d, "common.tip", "お知らせ");
            A(d, "common.error", "エラー");
            A(d, "common.warning", "警告");
            A(d, "common.cancel", "キャンセル");
            A(d, "common.close", "閉じる");
            A(d, "common.unknown", "不明");
            A(d, "common.yes", "あり");
            A(d, "common.no", "なし");
            A(d, "common.on", "オン");
            A(d, "common.off", "オフ");
            A(d, "common.ok_status", "OK");
            A(d, "common.missing", "不足");

            A(d, "btn.game_running_close", "ゲーム実行中（クリックで終了）");
            A(d, "btn.game_running_short", "実行中（クリックで終了）");

            A(d, "home.card_drive", "車両・コース・セッション設定");
            A(d, "home.lbl_car", "車両を選択");
            A(d, "home.lbl_skin", "カラーリング (Skin)");
            A(d, "home.lbl_track", "コース / レイアウトを選択");
            A(d, "home.lbl_mode", "セッションモード");
            A(d, "home.mode.0", "ホットラップ (Hotlap)");
            A(d, "home.mode.1", "プラクティス (Practice)");
            A(d, "home.mode.2", "スプリントレース (Sprint)");
            A(d, "home.mode.3", "レース (Race)");
            A(d, "home.mode.4", "レースウィークエンド (練習 + 予選 + 決勝)");
            A(d, "home.lbl_practice_min", "練習時間(分)");
            A(d, "home.lbl_qualify_min", "予選時間(分)");
            A(d, "home.lbl_race_laps", "レース周回数");
            A(d, "home.lbl_ai_count", "AI ライバル数");
            A(d, "home.lbl_ai_level", "AI 強さ (%)");
            A(d, "home.lbl_weather", "天候");
            A(d, "home.weather.0", "3_clear (快晴)");
            A(d, "home.weather.1", "4_mid_clear (晴れ)");
            A(d, "home.weather.2", "5_light_clouds (薄曇り)");
            A(d, "home.weather.3", "6_mid_clouds (曇り)");
            A(d, "home.weather.4", "7_heavy_clouds (厚い雲)");
            A(d, "home.lbl_time", "時間帯");
            A(d, "home.time.0", "09:30 (朝)");
            A(d, "home.time.1", "13:00 (昼)");
            A(d, "home.time.2", "16:30 (午後)");
            A(d, "home.time.3", "17:45 (夕方)");
            A(d, "home.btn_start", "シングルプレイ開始 (acs.exe)");
            A(d, "home.card_rules", "難易度・アシスト・リアリティ設定");
            A(d, "home.lbl_abs", "ABS (アンチロックブレーキ)");
            A(d, "home.lbl_tc", "TC (トラクションコントロール)");
            A(d, "home.assist.0", "オフ (Off)");
            A(d, "home.assist.1", "実車準拠 (Factory)");
            A(d, "home.assist.2", "強制オン (On)");
            A(d, "home.lbl_tyre_wear", "タイヤ摩耗率 (%) [0=オフ]");
            A(d, "home.lbl_fuel_rate", "燃料消費率 (%) [0=オフ]");
            A(d, "home.lbl_damage", "マシンダメージ (%) [0=なし]");
            A(d, "home.lbl_tyres_out", "コース外許容タイヤ数");
            A(d, "home.chk_penalties", "コースアウトペナルティを有効化");
            A(d, "home.chk_stability", "スタビリティコントロールを有効化");
            A(d, "home.chk_autoclutch", "オートクラッチを有効化");
            A(d, "home.chk_autoshifter", "オートシフト (AT) を有効化");
            A(d, "home.chk_blankets", "タイヤウォーマーを有効化");
            A(d, "home.lbl_presets", "クイックプリセット:");
            A(d, "home.btn_preset_gamer", "初心者向け");
            A(d, "home.btn_preset_balanced", "標準シミュ");
            A(d, "home.btn_preset_pro", "プロ仕様");
            A(d, "home.btn_rescan", "車両とコースを再スキャン");
            A(d, "home.rescan_done_msg", "スキャン完了：車両 {0} 台、コースレイアウト {1} 件を検出しました。");
            A(d, "home.rescan_done_title", "スキャン完了");
            A(d, "home.card_stats", "コンテンツライブラリ統計");
            A(d, "home.stats_text", "ゲームパス: {0}    |    サーバー (acServer.exe): {1}\r\n車両: 計 {2} 台 (標準 {3} / DLC {4} / MOD {5})    |    コース: 計 {6} 件 (標準 {7} / DLC {8} / MOD {9})");

            A(d, "mods.card_list", "インストール済みユーザー MOD 管理");
            A(d, "mods.drop_banner", "MOD / AssettoServer / CSP (.zip/.7z/.rar) をここへドロップまたはクリックして導入");
            A(d, "mods.filter.0", "すべて表示");
            A(d, "mods.filter.1", "車両 MOD");
            A(d, "mods.filter.2", "コース MOD");
            A(d, "mods.btn_export", "ZIP 出力");
            A(d, "mods.btn_open_folder", "フォルダ開く");
            A(d, "mods.btn_delete", "MOD 削除");
            A(d, "mods.col_type", "種類");
            A(d, "mods.col_name", "MOD 名");
            A(d, "mods.col_id", "フォルダ ID");
            A(d, "mods.col_author", "制作者");
            A(d, "mods.type_car", "車両 MOD");
            A(d, "mods.type_track", "コース MOD");
            A(d, "mods.type_car_patch", "車両パッチ/スキン");
            A(d, "mods.type_track_patch", "コースパッチ");
            A(d, "mods.author_patch", "パッチ");
            A(d, "mods.author_unknown", "不明");
            A(d, "mods.count_initial", "ユーザー MOD 0 件（安全保護：標準コンテンツと公式 DLC は誤削除防止のため非表示）");
            A(d, "mods.count_fmt", "ユーザー MOD {0} 件（表示中 {1} 件）| Ctrl/Shift で複数選択して共有用 ZIP に出力可能");
            A(d, "mods.card_sites", "人気の Assetto Corsa MOD サイト");
            A(d, "mods.site.0.title", "Overtake.gg (旧 RaceDepartment)");
            A(d, "mods.site.0.desc", "世界最大の AC MOD コミュニティ。車両・コース・アプリが充実");
            A(d, "mods.site.1.title", "Assetto World");
            A(d, "mods.site.1.desc", "登録不要・高速ダウンロード可能な車両＆コース MOD ライブラリ");
            A(d, "mods.site.2.title", "Vosán (ドリフト特化)");
            A(d, "mods.site.2.desc", "ドリフト車両パック・峠・ドリフトコースが集まる人気サイト");
            A(d, "mods.site.3.title", "Shutoko Revival Project (首都高)");
            A(d, "mods.site.3.desc", "東京首都高を再現した超人気のマルチプレイ＆交通 AI マップ");
            A(d, "mods.site.4.title", "Race Sim Studio (RSS)");
            A(d, "mods.site.4.desc", "F1・GT3・フォーミュラの高品質レーシング MOD 開発チーム");
            A(d, "mods.site.5.title", "VRC Modding Team");
            A(d, "mods.site.5.desc", "精密な耐久レース・プロトタイプ・クラシック F1 MOD");
            A(d, "mods.site.6.title", "Assetto Corsa Club");
            A(d, "mods.site.6.desc", "定番の無料車両＆コース MOD セレクション");
            A(d, "mods.open_browser_err", "ブラウザを開けませんでした:\r\n{0}");
            A(d, "mods.ofd_title", "Assetto Corsa MOD ファイルを選択");
            A(d, "mods.ofd_filter", "MOD 圧縮ファイル (*.zip;*.7z;*.rar)|*.zip;*.7z;*.rar|ZIP ファイル (*.zip)|*.zip");
            A(d, "mods.export_none", "エクスポートする MOD を 1 つ以上選択してください（Ctrl / Shift で複数選択可）。");
            A(d, "mods.export_dir_missing", "選択された MOD フォルダが存在しません。再スキャンしてください。");
            A(d, "mods.export_sfd_title", "共有用 MOD ZIP を書き出す（フレンドはドロップだけで導入可能）");
            A(d, "mods.export_sfd_filter", "ZIP ファイル (*.zip)|*.zip");
            A(d, "mods.export_ok_msg", "{0} 件の MOD を書き出しました:\r\n{1}\r\n\r\nこの ZIP をランチャーへドロップするだけで導入できます！\r\n出力フォルダを開きますか？");
            A(d, "mods.export_ok_title", "エクスポート完了");
            A(d, "mods.export_err_msg", "MOD の書き出しに失敗しました:\r\n{0}");
            A(d, "mods.export_err_title", "書き出し失敗");
            A(d, "mods.open_none", "一覧から MOD を選択してください。");
            A(d, "mods.del_none", "削除する MOD を選択してください。");
            A(d, "mods.del_confirm_msg", "以下の MOD を完全に削除しますか？\r\n\r\n種類：{0}\r\n名称：{1}\r\nパス：{2}");
            A(d, "mods.del_confirm_title", "MOD 削除の確認");
            A(d, "mods.del_done_msg", "MOD を削除しました：{0}");
            A(d, "mods.del_done_title", "削除完了");
            A(d, "mods.del_err_msg", "MOD の削除に失敗しました（ゲームを終了してから再試行してください）：\r\n{0}");
            A(d, "mods.del_err_title", "削除失敗");

            A(d, "lan.tab_join", "  LAN ルームに参加  ");
            A(d, "lan.tab_host", "  LAN ルームをホスト (サーバー)  ");
            A(d, "join.card_list", "自動検出された LAN ルーム（必要な MOD / DLC を表示）");
            A(d, "join.btn_refresh", "ルーム更新");
            A(d, "join.btn_refreshing", "検索中...");
            A(d, "join.col_room", "ルーム名");
            A(d, "join.col_ip", "ホスト IP");
            A(d, "join.col_port", "ポート");
            A(d, "join.col_track", "コース");
            A(d, "join.col_tags", "必要な MOD / DLC");
            A(d, "join.col_cars", "許可車両 ID");
            A(d, "join.col_pwd", "鍵");
            A(d, "join.card_direct", "ルーム参加 / 直接接続 (LAN / Radmin VPN / ZeroTier)");
            A(d, "join.chk_autoshifter", "参加時にオートシフトを有効にする");
            A(d, "join.lbl_ip", "ホスト IP アドレス");
            A(d, "join.lbl_port", "ゲームポート");
            A(d, "join.lbl_http_port", "HTTP ポート");
            A(d, "join.btn_probe", "ルーム情報取得 (HTTP)");
            A(d, "join.lbl_pwd", "パスワード (なければ空欄)");
            A(d, "join.lbl_car", "使用車両を選択（標準 / DLC / MOD アイコン付き）");
            A(d, "join.btn_join", "ダイレクト参加 (acs.exe)");
            A(d, "join.detail_default", "ヒント：上のルームをクリックするか、ホスト IP を入力して「ルーム情報取得」を押すと必要な MOD/DLC を確認して参加できます。\r\n【AI 交通モード】の部屋に入る場合、参加者は右のボタンから CSP を入れるだけで参加できます！");
            A(d, "join.btn_ai_guide", "AI 部屋ガイド：CSP 導入");
            A(d, "join.searching_detail", "LAN 上のルームを検索しています。お待ちください...");
            A(d, "join.refresh_found", "更新完了！{0} 件の LAN ルームが見つかりました。選択して参加してください。");
            A(d, "join.refresh_none", "更新完了：ルームが見つかりませんでした。ファイアウォールや IP 入力・HTTP 取得をご確認ください。");
            A(d, "join.selected_fmt", "選択中：{0} | コース：{1} | 最大人数：{2}\r\n必要コンテンツ：{3}");
            A(d, "join.probe_enter_ip", "ホスト IP アドレスを入力してください。");
            A(d, "join.probe_unknown_room", "不明なルーム");
            A(d, "join.probe_ok_fmt", "取得成功！ルーム：{0} | コース：{1} | 参加中：{2}/{3}\r\n必要コンテンツ：{4}");
            A(d, "join.probe_fail_detail", "取得失敗：{0}:{1} に接続できません");
            A(d, "join.probe_fail_msg", "ルーム情報を取得できませんでした：\r\n{0}");
            A(d, "join.probe_fail_title", "取得失敗");
            A(d, "join.select_car", "車両を選択してください。");
            A(d, "join.missing_car_msg", "車両 {0} が未導入のためエラーになる可能性があります。続行しますか？");
            A(d, "join.missing_car_title", "車両不足");
            A(d, "join.unreachable_msg", "http://{0}:{1}/INFO に接続できません。\r\n1. ホストが起動しているか\r\n2. ホスト側でファイアウォールが許可されているか\r\n3. IP が正しいか確認してください。\r\n\r\n強行して接続を試みますか？");
            A(d, "join.unreachable_title", "サーバー応答なし");
            A(d, "room.base_only", "ゲーム標準のみ (追加 DLC/MOD なし)");
            A(d, "room.tag_track_prefix", "コース:");
            A(d, "room.tag_ai_prefix", "[AI交通·要CSP] ");

            A(d, "host.card_room", "ルーム情報・コース・許可車両");
            A(d, "host.lbl_room_name", "ルーム名");
            A(d, "host.default_room_name", "{0} の AC LAN ルーム");
            A(d, "host.lbl_max_clients", "最大人数");
            A(d, "host.chk_use_pwd", "パスワード設定");
            A(d, "host.chk_show_pwd", "表示");
            A(d, "host.lbl_track", "コース / レイアウトを選択");
            A(d, "host.lbl_port", "UDP/TCP ポート");
            A(d, "host.lbl_http_port", "HTTP ポート");
            A(d, "host.lbl_weather", "天候");
            A(d, "host.lbl_time", "時間帯");
            A(d, "host.lbl_cars", "許可車両（クリックで切替、検索・フィルタ対応）");
            A(d, "host.mod_warn_has", "選択済み：{0} 台 | ⚠ ユーザー MOD を含むため参加者も導入が必要です");
            A(d, "host.mod_warn_clean", "選択済み：{0} 台 | すべて標準 / 公式 DLC です");
            A(d, "host.card_rules", "セッション・AI 交通・物理ルール");
            A(d, "host.lbl_mode", "セッションモード");
            A(d, "host.mode.0", "フリープラクティス (練習のみ)");
            A(d, "host.mode.1", "スプリントレース");
            A(d, "host.mode.2", "プラクティス + レース");
            A(d, "host.mode.3", "レースウィークエンド (練習+予選+決勝)");
            A(d, "host.lbl_practice", "練習(分)");
            A(d, "host.lbl_qualify", "予選(分)");
            A(d, "host.lbl_laps", "決勝周回");
            A(d, "host.lbl_abs", "ABS ルール");
            A(d, "host.lbl_tc", "TC ルール");
            A(d, "host.assist.0", "禁止 (0)");
            A(d, "host.assist.1", "実車準拠 (1)");
            A(d, "host.assist.2", "強制 (2)");
            A(d, "host.lbl_tyre_wear", "タイヤ摩耗(%)");
            A(d, "host.lbl_fuel_rate", "燃料消費(%)");
            A(d, "host.lbl_damage", "ダメージ(%)");
            A(d, "host.lbl_tyres_out", "コース外胎数");
            A(d, "host.chk_stability", "スタビリティ");
            A(d, "host.chk_autoclutch", "オートクラッチ");
            A(d, "host.chk_autoshifter", "オートシフト");
            A(d, "host.chk_blankets", "ウォーマー");
            A(d, "host.lbl_engine", "サーバーエンジン");
            A(d, "host.engine.0", "公式 acServer (対人のみ)");
            A(d, "host.engine.1", "AssettoServer (AI 交通·要 CSP)");
            A(d, "host.lbl_ai_diff", "AI 交通レベル");
            A(d, "host.ai_diff.0", "初級 (65 km/h)");
            A(d, "host.ai_diff.1", "標準 (95 km/h)");
            A(d, "host.ai_diff.2", "上級 (125 km/h)");
            A(d, "host.ai_diff.3", "ハードコア (155 km/h)");
            A(d, "host.lbl_ai_count", "AI 台数");
            A(d, "host.ai_status_off", "現在：対人マルチのみ。AI 交通を入れるには右の【AI 導入ガイド】へ →");
            A(d, "host.ai_status_no_srv", "⚠ AssettoServer 未設定！右の【AI 導入ガイド】で簡単インストール →");
            A(d, "host.ai_status_no_csp", "⚠ サーバー準備完了・本機の CSP 未導入！右ボタンから導入 →");
            A(d, "host.ai_status_no_trk", "⚠ 選択コースに AI ライン (fast_lane.ai) がありません。標準/DLC/SRP 等を選択");
            A(d, "host.ai_status_ready", "✔ AI 交通環境準備完了 (無制限プラクティスに自動設定)");
            A(d, "host.btn_ai_guide", "AI 導入ガイド / 一括インポート");
            A(d, "host.btn_start_srv", "LAN サーバー起動");
            A(d, "host.btn_stop_srv", "サーバー停止");
            A(d, "host.btn_join_own", "ホスト本人が参加");
            A(d, "host.card_console", "ホスト車両選択とサーバーログ");
            A(d, "host.lbl_my_car", "参加時に運転する車両：");
            A(d, "host.btn_copy_ip", "ローカル IP をコピー ({0})");
            A(d, "host.log_copied_ip", "[ヒント] LAN IP をコピーしました: {0}");
            A(d, "host.log_waiting", "LAN サーバー起動待機中...\r\nヒント：「LAN サーバー起動」を押して確認後にサーバーを開始します。\r\n");
            A(d, "host.log_cleaned_procs", "[システム] ポート解放のため古いサーバープロセス {0} 件を終了しました。");
            A(d, "host.log_starting", "[システム] LAN ルーム起動中：{0} (ポート {1}/{2})");
            A(d, "host.log_stopped", "[システム] サーバーが停止しました。");
            A(d, "host.log_beacon_on", "[システム] LAN ブロードキャスト開始 IP: {0}");
            A(d, "host.log_tags", "[システム] コンテンツタグ: {0}");
            A(d, "host.log_hint_dotnet", "[トラブルシュート] Microsoft ASP.NET Core Runtime 8.0 が不足しています！【AI 導入ガイド】の手順 2 から導入してください。");
            A(d, "host.log_hint_spline", "[トラブルシュート] コースに AI ライン (ai\\fast_lane.ai) がありません。対応コースへ変更してください！");
            A(d, "host.log_hint_port", "[トラブルシュート] ポートが使用中 (10048) です。再起動するかポート番号を変更してください。");

            A(d, "set.card_main", "ランチャー全体設定");
            A(d, "set.lbl_ac_path", "Assetto Corsa インストールフォルダ (acs.exe がある場所)");
            A(d, "set.btn_browse", "参照...");
            A(d, "set.btn_autodetect", "Steam パスを自動検出");
            A(d, "set.lbl_player_name", "ドライバー名 (Driver Name)");
            A(d, "set.lbl_team_name", "チーム名 (Team)");
            A(d, "set.lbl_steam_guid", "Steam64 ID / GUID (任意)");
            A(d, "set.lbl_language", "表示言語 / Language");
            A(d, "set.lbl_theme", "UI テーマ (即時切替)");
            A(d, "set.theme.0", "ダークモード (Dark)");
            A(d, "set.theme.1", "ライトモード (Light)");
            A(d, "set.lbl_port", "既定 UDP/TCP ポート");
            A(d, "set.lbl_http_port", "既定 HTTP ポート");
            A(d, "set.lbl_as_path", "AssettoServer.exe パス（AI 交通モード用・ZIP 一括導入対応）");
            A(d, "set.btn_browse_short", "参照");
            A(d, "set.btn_import_as", "ZIP 導入");
            A(d, "set.btn_ai_guide", "AI ガイド");
            A(d, "set.chk_confirm_mod", "MOD インストール前に確認ダイアログを表示");
            A(d, "set.chk_confirm_host", "LAN サーバー起動前に確認ダイアログを表示");
            A(d, "set.btn_save", "すべての設定を保存");
            A(d, "set.btn_restore", "初期設定に戻す");
            A(d, "set.btn_open_cfg", "ゲーム設定フォルダを開く");
            A(d, "set.btn_open_game", "ゲーム本体フォルダを開く");
            A(d, "set.card_diag", "ネットワーク診断とファイアウォール");
            A(d, "set.btn_firewall", "LAN ポートをファイアウォールで許可 (管理者)");
            A(d, "set.btn_run_diag", "ネットワーク・ファイル診断を更新");
            A(d, "set.restore_confirm_msg", "すべての設定を初期値に戻しますか？\r\n（ポート・アシスト設定・確認ダイアログ・テーマ・言語をリセットし Steam パスを再検出します。ゲームや MOD は削除されません）");
            A(d, "set.restore_confirm_title", "設定初期化の確認");
            A(d, "set.restore_done_msg", "初期設定に戻しました！");
            A(d, "set.restore_done_title", "完了");
            A(d, "set.fbd_desc", "Assetto Corsa フォルダを選択 (acs.exe を含むディレクトリ)");
            A(d, "set.detect_ok_msg", "Assetto Corsa のパスを検出しました：\r\n{0}");
            A(d, "set.detect_ok_title", "検出成功");
            A(d, "set.detect_fail_msg", "Steam から自動検出できませんでした。手動でフォルダを選択してください。");
            A(d, "set.detect_fail_title", "未検出");
            A(d, "set.save_ok_msg", "設定を保存しました！");
            A(d, "set.save_ok_title", "保存完了");
            A(d, "set.fw_ok_msg", "Windows ファイアウォールの受信許可ルール (9600 / 8081 / 45678) を追加しました！");
            A(d, "set.fw_ok_title", "完了");
            A(d, "set.fw_err_msg", "ファイアウォール設定に失敗しました：\r\n{0}");

            A(d, "diag.sec_net", "=== ローカルネットワーク (IPv4) ===");
            A(d, "diag.sec_dpi", "=== ディスプレイと高 DPI スケーリング ===");
            A(d, "diag.dpi_line", "  ウィンドウ DPI : {0} DPI ({1}% · Per-Monitor V2 ベクター描画)");
            A(d, "diag.sec_files", "=== ゲームコアファイル確認 ===");
            A(d, "diag.appid_auto", "起動時に自動作成");
            A(d, "diag.cars_count", "  検出車両数     : {0}");
            A(d, "diag.tracks_count", "  検出コース数   : {0}");
            A(d, "diag.mods_count", "  ユーザー MOD 数: {0}");
            A(d, "diag.sec_ai", "=== AI 交通モード環境チェック ===");
            A(d, "diag.as_ok", "OK (設定済み)");
            A(d, "diag.as_no", "未導入/未設定");
            A(d, "diag.csp_ok", "OK (dwrite.dll 導入済み)");
            A(d, "diag.csp_no", "未導入 (AI 部屋参加に必須)");
            A(d, "diag.sec_tips", "=== マルチプレイのヒント ===");
            A(d, "diag.tip1", "1. 同一 LAN / Wi-Fi：そのままルームを立てると自動で検出されます。");
            A(d, "diag.tip2", "2. 遠隔フレンド：Radmin VPN や ZeroTier の IP を入力して取得・接続。");
            A(d, "diag.tip3", "3. 接続できない場合は上の「LAN ポートをファイアウォールで許可」を実行。");
            A(d, "diag.tip4", "4. AI 交通の追加は「AI ガイド」からワンクリックで設定できます。");

            A(d, "msg.select_car_track", "車両とコースを選択してください。");
            A(d, "msg.need_acs_msg", "acs.exe が見つかりません。「ランチャー設定」でゲームパスを設定してください。");
            A(d, "msg.need_acs_title", "ゲーム未検出");
            A(d, "msg.steam_call_err", "Steam 起動に失敗しました：\r\n{0}");
            A(d, "msg.launch_fail_title", "起動失敗");
            A(d, "msg.no_orig_exe", "AssettoCorsa.exe が見つかりません。ゲームフォルダをご確認ください。");
            A(d, "msg.steam_not_running_msg", "Steam クライアントが起動していません！\r\nゲームやマルチに参加するには Steam の起動が必要です。\r\n\r\n[はい] でこのまま起動を試行 / [いいえ] で先に Steam を開く");
            A(d, "msg.steam_not_running_title", "Steam 未起動");
            A(d, "msg.acs_launch_err", "acs.exe の起動に失敗：\r\n{0}");
            A(d, "msg.close_game_err", "ゲーム終了中にエラー：\r\n{0}");
            A(d, "msg.folder_missing", "フォルダが存在しません：{0}");
            A(d, "msg.7z_missing", "7-Zip が見つからないため、現在 .zip 形式のみ標準対応しています。\r\n.zip 版をご利用いただくか、7-Zip をインストールしてください。");
            A(d, "msg.archive_unrecognized_msg", "【車両/コース MOD】【AssettoServer】【CSP (dwrite.dll)】のいずれも検出されませんでした。\r\n\r\nヒント：サーバーは Windows 用の assetto-server-win-x64.zip を選択してください。");
            A(d, "msg.archive_unrecognized_title", "未対応のアーカイブ");
            A(d, "msg.mod_install_ok_msg", "MOD のインストールが完了しました！（計 {0} 件）リストを更新しました。");
            A(d, "msg.mod_install_ok_title", "インストール完了");
            A(d, "msg.unsupported_archive_title", "非対応の圧縮形式");
            A(d, "msg.archive_err_msg", "展開またはインストールエラー：\r\n{0}");
            A(d, "msg.archive_err_title", "失敗");

            A(d, "ai.net_embedded", "内蔵ランタイム (Self-Contained)");
            A(d, "ai.net_old", "旧版のみ検出 ({0})。.NET 8.0 推奨");
            A(d, "ai.net_none", "Microsoft.AspNetCore.App 8.0 未検出");
            A(d, "ai.as_confirm_msg", "【AssettoServer AI サーバー】を検出しました：\r\n{0}\r\n\r\nゲームフォルダを汚さない独立フォルダへ自動展開・設定しますか？\r\n{1}");
            A(d, "ai.as_confirm_title", "AssettoServer を検出");
            A(d, "ai.as_done_msg", "AssettoServer の導入と設定が完了しました！\r\n\r\n配置先：{0}\r\n\r\n1. ホスト・参加者ともに【CSP (dwrite.dll)】を導入してください。\r\n2. 起動直後に終了する場合はガイド手順 2 で .NET 8 を導入してください。");
            A(d, "ai.as_done_title", "AssettoServer 設定完了");
            A(d, "ai.csp_game_running", "acs.exe が実行中のため書き込めません。ゲームを終了してから再試行してください！");
            A(d, "ai.csp_game_running_title", "ゲームを終了してください");
            A(d, "ai.csp_confirm_msg", "【CSP (Custom Shaders Patch)】を検出しました：\r\n{0}\r\n\r\ndwrite.dll と extension を AC ルートへ導入しますか？\r\n{1}");
            A(d, "ai.csp_confirm_title", "CSP パッチ検出");
            A(d, "ai.csp_done_msg", "CSP のインストールが完了しました！\r\nAI 部屋に参加するフレンドにもこの ZIP を共有してください。");
            A(d, "ai.csp_done_title", "CSP 導入完了");
            A(d, "ai.as_wrong_os_msg", "ダウンロード内で見つかったファイル：\r\n{0}\r\n\r\nこれは Linux / macOS 版のため Windows では動きません！\r\n[assetto-server-win-x64.zip] をダウンロードしてください。");
            A(d, "ai.as_wrong_os_title", "OS バージョン違い");
            A(d, "ai.as_found_msg", "ダウンロード / デスクトップでパッケージを発見：\r\n{0}\r\n\r\n[はい] 自動展開・設定（推奨）\r\n[いいえ] 手動でファイル選択\r\n[キャンセル] 戻る");
            A(d, "ai.as_found_title", "AssettoServer 圧縮ファイル発見");
            A(d, "ai.as_ofd_auto", "assetto-server-win-x64.zip（または AssettoServer.exe）を選択");
            A(d, "ai.as_ofd_manual", "AssettoServer.exe または圧縮ファイルを選択");
            A(d, "ai.as_ofd_filter", "AssettoServer (*.zip;*.7z;*.rar;AssettoServer.exe)|*.zip;*.7z;*.rar;AssettoServer.exe|EXE (*.exe)|*.exe|すべて (*.*)|*.*");
            A(d, "ai.as_conflict_msg", "⚠ 警告：AssettoServer をゲームルートに直接解凍すると steam_api64.dll が競合します！\r\nZIP をそのまま本ランチャーへドロップして専用フォルダに分離導入してください。");
            A(d, "ai.as_conflict_title", "フォルダ競合警告");
            A(d, "ai.as_bind_ok_msg", "AssettoServer パスを設定しました：\r\n{0}");
            A(d, "ai.as_bind_ok_title", "設定完了");
            A(d, "ai.csp_found_msg", "ダウンロード / デスクトップで CSP を発見：\r\n{0}\r\n\r\n[はい] 自動で AC ルートへ導入\r\n[いいえ] 手動選択\r\n[キャンセル] 戻る");
            A(d, "ai.csp_found_title", "CSP パッチ発見");
            A(d, "ai.csp_ofd_title", "CSP 圧縮ファイル (lights-patch-*.zip) または dwrite.dll を選択");
            A(d, "ai.csp_ofd_filter", "CSP または dwrite.dll (*.zip;*.7z;*.rar;dwrite.dll)|*.zip;*.7z;*.rar;dwrite.dll|すべて (*.*)|*.*");
            A(d, "ai.csp_incomplete_msg", "dwrite.dll と同じ場所に extension フォルダがありません。CSP の .zip を選択してください！");
            A(d, "ai.csp_incomplete_title", "ファイル不完全");
            A(d, "ai.join_need_csp_msg", "この部屋は【AssettoServer AI 交通モード】ですが、CSP (dwrite.dll) が未導入です！\r\n\r\n[はい] CSP 導入ウィザードを開く（推奨）\r\n[いいえ] このまま参加\r\n[キャンセル] 戻る");
            A(d, "ai.join_need_csp_title", "AI 部屋には CSP が必要");

            A(d, "host.need_as_msg", "【AssettoServer (AI 交通)】が選択されていますが、未設定です。\r\n\r\n[はい] 導入ウィザードを開く\r\n[いいえ] 既存の AssettoServer.exe を参照");
            A(d, "host.need_as_title", "AI サーバー未設定");
            A(d, "host.no_acserver_msg", "server\\acServer.exe が見つかりません。Steam で整合性を確認してください。");
            A(d, "host.no_acserver_title", "サーバー不足");
            A(d, "host.select_track", "コースを選択してください。");
            A(d, "host.no_spline_msg", "コース【{0}】に AI ライン (ai\\fast_lane.ai) が含まれていません！\r\n[いいえ] でコース変更、[はい] でこのまま起動試行します。");
            A(d, "host.no_spline_title", "AI ライン不足");
            A(d, "host.select_car", "許可車両を 1 台以上チェックしてください。");
            A(d, "host.enter_pwd", "パスワードが有効です。入力するかチェックを外してください。");
            A(d, "host.start_err_msg", "サーバー起動に失敗：\r\n{0}");

            A(d, "aiguide.title", "AI 交通マルチ (AssettoServer) かんたん導入ガイド");
            A(d, "aiguide.banner_title", "AI 交通マルチ (AssettoServer) かんたん導入ガイド");
            A(d, "aiguide.banner_sub", "下の 3 ステップの【ダウンロード自動検索 / ワンクリック導入】を押すだけで自動展開・設定されます！");
            A(d, "aiguide.status_head", "現在の AI マルチ環境チェック（すべて緑で準備完了）：");
            A(d, "aiguide.btn_refresh", "再チェック");
            A(d, "aiguide.chk1_ok", "✔ [ホスト] 1. AssettoServer：準備完了 ({0})");
            A(d, "aiguide.chk1_no", "✖ [ホスト] 1. AssettoServer：未導入（win-x64.zip 取得後、手順 1 で導入）");
            A(d, "aiguide.chk2_ok", "✔ [ホスト] 2. Microsoft .NET 8 ランタイム：準備完了 ({0})");
            A(d, "aiguide.chk2_no", "⚠ [ホスト] 2. Microsoft .NET 8：{0}（起動後すぐ落ちる場合は手順 2 で導入）");
            A(d, "aiguide.chk3_ok", "✔ [全員必須] 3. CSP (dwrite.dll + extension)：導入済み（参加者も必須）");
            A(d, "aiguide.chk3_no", "✖ [全員必須] 3. CSP (Custom Shaders Patch)：未導入（手順 3 から導入）");
            A(d, "aiguide.chk4_none", "• [コース] 4. AI ライン確認：ホストタブでコース未選択");
            A(d, "aiguide.chk4_ok", "✔ [コース] 4. AI ライン (fast_lane.ai)：【{0}】は AI 交通対応");
            A(d, "aiguide.chk4_no", "⚠ [コース] 4. AI ライン：【{0}】は非対応。標準/DLC/SRP-AI に変更");
            A(d, "aiguide.s1_title", "【手順 1 · ホストのみ】AssettoServer を取得してワンクリック導入");
            A(d, "aiguide.s1_desc", "① ダウンロードページから assetto-server-win-x64.zip を保存。\r\n② 【2. ダウンロード自動検出 / 導入】を押すと安全フォルダへ自動展開＆設定されます！");
            A(d, "aiguide.s1_btn_dl", "1. DL ページ (win-x64.zip) ↗");
            A(d, "aiguide.s1_btn_auto", "2. ダウンロード検出 / ワンクリック導入");
            A(d, "aiguide.s1_btn_pick", "exe 手動選択");
            A(d, "aiguide.s1_btn_open", "サーバーフォルダ");
            A(d, "aiguide.s2_title", "【手順 2 · ホストのみ】ASP.NET Core Runtime 8.0 の確認");
            A(d, "aiguide.s2_desc", "項目 2 が黄色または起動即終了する場合は右ボタンから Microsoft 公式へ進み、\r\nASP.NET Core Runtime 8.0 の Windows [Hosting Bundle] または [x64] を導入してください。");
            A(d, "aiguide.s2_btn_dl", ".NET 8 DL ページを開く ↗");
            A(d, "aiguide.s3_title", "【手順 3 · 全員必須】CSP (Custom Shaders Patch) を導入");
            A(d, "aiguide.s3_desc", "① ホスト・参加者ともに AI 同期のため CSP が必須です。CSP 公式から lights-patch-*.zip を保存。\r\n② 【2. ダウンロード検出 / CSP 導入】で AC ルートへ自動配置されます！");
            A(d, "aiguide.s3_btn_dl", "1. CSP 公式サイト ↗");
            A(d, "aiguide.s3_btn_auto", "2. ダウンロード検出 / CSP 導入");
            A(d, "aiguide.s3_btn_open", "ゲームフォルダ");
            A(d, "aiguide.s4_title", "【手順 4 · 開設と参加の流れ】");
            A(d, "aiguide.s4_desc", "1) 【AI 交通モードへ切替】を押し、AI ライン付きコースと車両を選択；\r\n2) 【LAN サーバー起動】→【ホスト本人が参加】。フレンドも CSP と同 MOD を入れて参加できます！");
            A(d, "aiguide.foot_tip", "ヒント：どの圧縮ファイルもメイン画面へドラッグ＆ドロップするだけで自動導入できます！");
            A(d, "aiguide.btn_switch_ai", "AI 交通モードへ切替");

            A(d, "moddlg.title", "MOD アーカイブ検出 - 確認");
            A(d, "moddlg.head", "次のファイルを導入しますか：{0} ？");
            A(d, "moddlg.target", "導入先：{0}");
            A(d, "moddlg.col_type", "種類");
            A(d, "moddlg.col_name", "名称");
            A(d, "moddlg.col_id", "フォルダ ID");
            A(d, "moddlg.col_author", "制作者");
            A(d, "moddlg.col_status", "状態");
            A(d, "moddlg.status_overwrite", "上書き更新");
            A(d, "moddlg.status_new", "新規導入");
            A(d, "moddlg.btn_ok", "MOD を導入する");

            A(d, "srvdlg.title", "LAN サーバー起動の確認");
            A(d, "srvdlg.head", "ローカル LAN サーバーを起動しますか？");
            A(d, "srvdlg.sub_ai", "AssettoServer (AI 交通) を起動し LAN に公開します：");
            A(d, "srvdlg.sub_ac", "公式 acServer.exe を起動し LAN に公開します：");
            A(d, "srvdlg.line_room", "ルーム名  ：{0}");
            A(d, "srvdlg.line_ip", "ローカルIP：{0}");
            A(d, "srvdlg.line_track", "コース    ：[{0}] {1}");
            A(d, "srvdlg.line_players", "定員/鍵   ：最大 {0} 名{1} | {2}");
            A(d, "srvdlg.line_players_ai", " + AI {0} 台");
            A(d, "srvdlg.pwd_yes", "パスワードあり");
            A(d, "srvdlg.pwd_no", "パスワードなし");
            A(d, "srvdlg.line_ports", "ポート    ：UDP/TCP {0} | HTTP {1}");
            A(d, "srvdlg.line_mode_ai", "セッション：AI 無制限フリープラクティス");
            A(d, "srvdlg.line_mode_ac", "セッション：{0} (練習{1}分 / 予選{2}分 / 決勝{3}周)");
            A(d, "srvdlg.line_rules", "物理ルール：タイヤ {0}% | 燃料 {1}% | 破損 {2}% | コース外 {3} | 天候 {4}");
            A(d, "srvdlg.line_assists", "アシスト  ：ABS({0}) / TC({1}) / 安定({2}) / クラッチ({3}) / AT({4}) / ウォーマー({5})");
            A(d, "srvdlg.line_engine", "エンジン  ：{0}");
            A(d, "srvdlg.engine_ai", "AssettoServer AI 交通（{0}、AI {1} 台、CSP 必須）");
            A(d, "srvdlg.engine_ac", "公式 acServer.exe（対人のみ）");
            A(d, "srvdlg.line_content", "必要MOD等 ：{0}");
            A(d, "srvdlg.cars_header", "許可車両（計 {0} 台）：");
            A(d, "srvdlg.btn_ok", "サーバーを起動");

            return d;
        }

        private static Dictionary<string, string> BuildKo()
        {
            Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.Ordinal);
            A(d, "app.title", "아세토 코르사 Steam & LAN 런처 v{0}");
            A(d, "app.sidebar_sub", "AC LAN 런처 v{0}");
            A(d, "nav.home", "  홈 · 싱글 플레이");
            A(d, "nav.mods", "  MOD 브라우저 및 관리");
            A(d, "nav.lan", "  LAN 멀티플레이 (참가/호스트)");
            A(d, "nav.settings", "  런처 설정");
            A(d, "side.launch_steam", "Steam으로 실행");
            A(d, "side.launch_orig", "기본 런처 열기");
            A(d, "side.drag_hint", "MOD / AI / CSP 압축 파일 드래그 지원");
            A(d, "status.detecting", "게임 감지 중...");
            A(d, "status.detected", "● 아세토 코르사 감지됨 (Steam)");
            A(d, "status.not_found", "● 게임 폴더를 찾을 수 없습니다. 설정에서 지정해 주세요");
            A(d, "top.ip_banner", "로컬 LAN IP: {0}");

            A(d, "origin.base", "기본");
            A(d, "origin.dlc", "DLC");
            A(d, "origin.mod", "MOD");
            A(d, "origin.filter_all", "전체 출처");
            A(d, "origin.filter_base", "기본 게임만");
            A(d, "origin.filter_dlc", "공식 DLC만");
            A(d, "origin.filter_mod", "사용자 MOD만");
            A(d, "legend.prefix", "범례:");
            A(d, "legend.base", "기본");
            A(d, "legend.dlc", "공식DLC");
            A(d, "legend.mod", "사용자MOD");
            A(d, "car.missing_local", "{0} (미설치)");

            A(d, "common.not_configured", "미설정");
            A(d, "common.available", "사용 가능");
            A(d, "common.not_found", "찾을 수 없음");
            A(d, "common.tip", "알림");
            A(d, "common.error", "오류");
            A(d, "common.warning", "경고");
            A(d, "common.cancel", "취소");
            A(d, "common.close", "닫기");
            A(d, "common.unknown", "알 수 없음");
            A(d, "common.yes", "있음");
            A(d, "common.no", "없음");
            A(d, "common.on", "켜짐");
            A(d, "common.off", "꺼짐");
            A(d, "common.ok_status", "OK");
            A(d, "common.missing", "없음");

            A(d, "btn.game_running_close", "게임 실행 중 (클릭하여 종료)");
            A(d, "btn.game_running_short", "실행 중 (클릭하여 종료)");

            A(d, "home.card_drive", "차량, 트랙 및 세션 설정");
            A(d, "home.lbl_car", "차량 선택");
            A(d, "home.lbl_skin", "도색 (Skin)");
            A(d, "home.lbl_track", "트랙 / 레이아웃 선택");
            A(d, "home.lbl_mode", "세션 모드");
            A(d, "home.mode.0", "핫랩 (Hotlap)");
            A(d, "home.mode.1", "연습 주행 (Practice)");
            A(d, "home.mode.2", "스프린트 레이스 (Sprint)");
            A(d, "home.mode.3", "정규 레이스 (Race)");
            A(d, "home.mode.4", "풀 레이스 주말 (연습 + 예선 + 결승)");
            A(d, "home.lbl_practice_min", "연습 시간(분)");
            A(d, "home.lbl_qualify_min", "예선 시간(분)");
            A(d, "home.lbl_race_laps", "결승 랩 수");
            A(d, "home.lbl_ai_count", "AI 상대 수");
            A(d, "home.lbl_ai_level", "AI 난이도 (%)");
            A(d, "home.lbl_weather", "날씨");
            A(d, "home.weather.0", "3_clear (맑음)");
            A(d, "home.weather.1", "4_mid_clear (구름 조금)");
            A(d, "home.weather.2", "5_light_clouds (약간 흐림)");
            A(d, "home.weather.3", "6_mid_clouds (구름 많음)");
            A(d, "home.weather.4", "7_heavy_clouds (흐림)");
            A(d, "home.lbl_time", "시간대");
            A(d, "home.time.0", "09:30 (아침)");
            A(d, "home.time.1", "13:00 (정오)");
            A(d, "home.time.2", "16:30 (오후)");
            A(d, "home.time.3", "17:45 (해질녘)");
            A(d, "home.btn_start", "싱글 플레이 시작 (acs.exe)");
            A(d, "home.card_rules", "난이도, 어시스트 및 물리 규칙");
            A(d, "home.lbl_abs", "ABS 브레이크");
            A(d, "home.lbl_tc", "트랙션 컨트롤 (TC)");
            A(d, "home.assist.0", "끔 (Off)");
            A(d, "home.assist.1", "공장 설정 (Factory)");
            A(d, "home.assist.2", "강제 켬 (On)");
            A(d, "home.lbl_tyre_wear", "타이어 마모율 (%) [0=끔]");
            A(d, "home.lbl_fuel_rate", "연료 소모율 (%) [0=끔]");
            A(d, "home.lbl_damage", "차량 손상률 (%) [0=없음]");
            A(d, "home.lbl_tyres_out", "트랙 이탈 허용 타이어 수");
            A(d, "home.chk_penalties", "트랙 이탈 페널티 활성화");
            A(d, "home.chk_stability", "차체 안정화 제어 (Stability) 활성화");
            A(d, "home.chk_autoclutch", "자동 클러치 (Auto Clutch) 활성화");
            A(d, "home.chk_autoshifter", "자동 변속 (Auto Shifter) 활성화");
            A(d, "home.chk_blankets", "타이어 워머 (Blankets) 활성화");
            A(d, "home.lbl_presets", "빠른 프리셋:");
            A(d, "home.btn_preset_gamer", "초보자");
            A(d, "home.btn_preset_balanced", "표준 시뮬");
            A(d, "home.btn_preset_pro", "하드코어 Pro");
            A(d, "home.btn_rescan", "차량 및 트랙 다시 스캔");
            A(d, "home.rescan_done_msg", "스캔 완료: 차량 {0}대, 트랙 레이아웃 {1}개 발견.");
            A(d, "home.rescan_done_title", "스캔 완료");
            A(d, "home.card_stats", "콘텐츠 라이브러리 통계");
            A(d, "home.stats_text", "게임 경로: {0}    |    서버 (acServer.exe): {1}\r\n차량: 총 {2}대 (기본 {3} / DLC {4} / MOD {5})    |    트랙: 총 {6}개 (기본 {7} / DLC {8} / MOD {9})");

            A(d, "mods.card_list", "설치된 사용자 MOD 관리 (설치 / 내보내기 / 삭제)");
            A(d, "mods.drop_banner", "MOD / AssettoServer / CSP 파일 (.zip/.7z/.rar)을 드래그하거나 클릭하여 자동 설치");
            A(d, "mods.filter.0", "전체 MOD");
            A(d, "mods.filter.1", "차량 MOD만");
            A(d, "mods.filter.2", "트랙 MOD만");
            A(d, "mods.btn_export", "ZIP 내보내기");
            A(d, "mods.btn_open_folder", "폴더 열기");
            A(d, "mods.btn_delete", "MOD 삭제");
            A(d, "mods.col_type", "유형");
            A(d, "mods.col_name", "MOD 이름");
            A(d, "mods.col_id", "폴더 ID");
            A(d, "mods.col_author", "제작자");
            A(d, "mods.type_car", "차량 MOD");
            A(d, "mods.type_track", "트랙 MOD");
            A(d, "mods.type_car_patch", "차량 패치/스킨");
            A(d, "mods.type_track_patch", "트랙 패치");
            A(d, "mods.author_patch", "패치 팩");
            A(d, "mods.author_unknown", "알 수 없음");
            A(d, "mods.count_initial", "사용자 MOD 0개 (안전 보호: 기본 콘텐츠 및 공식 DLC는 목록에 표시되지 않습니다)");
            A(d, "mods.count_fmt", "총 {0}개의 사용자 MOD ({1}개 표시 중) | Ctrl/Shift로 다중 선택 후 ZIP 공유 가능");
            A(d, "mods.card_sites", "인기 아세토 코르사 MOD 사이트");
            A(d, "mods.site.0.title", "Overtake.gg (구 RaceDepartment)");
            A(d, "mods.site.0.desc", "세계 최대 AC MOD 커뮤니티 (차량/트랙/스킨/앱)");
            A(d, "mods.site.1.title", "Assetto World");
            A(d, "mods.site.1.desc", "깔끔한 UI와 회원가입 없는 빠른 차량/트랙 다운로드");
            A(d, "mods.site.2.title", "Vosán (드리프트)");
            A(d, "mods.site.2.desc", "드리프트 차량 팩, 고갯길 및 드리프트 트랙 전문 사이트");
            A(d, "mods.site.3.title", "Shutoko Revival Project (수도고)");
            A(d, "mods.site.3.desc", "인기 도쿄 수도고 고속도로 멀티 및 AI 교통 맵");
            A(d, "mods.site.4.title", "Race Sim Studio (RSS)");
            A(d, "mods.site.4.desc", "최고 수준의 F1 / GT3 / 포뮬러 레이싱카 MOD 팀");
            A(d, "mods.site.5.title", "VRC Modding Team");
            A(d, "mods.site.5.desc", "고품질 내구 레이스, 프로토타입, 클래식 포뮬러 MOD");
            A(d, "mods.site.6.title", "Assetto Corsa Club");
            A(d, "mods.site.6.desc", "엄선된 무료 클래식 차량 및 트랙 MOD 모음");
            A(d, "mods.open_browser_err", "브라우저를 열 수 없습니다:\r\n{0}");
            A(d, "mods.ofd_title", "아세토 코르사 MOD 압축 파일 선택");
            A(d, "mods.ofd_filter", "MOD 압축 파일 (*.zip;*.7z;*.rar)|*.zip;*.7z;*.rar|ZIP 파일 (*.zip)|*.zip");
            A(d, "mods.export_none", "내보낼 MOD를 1개 이상 선택하세요 (Ctrl/Shift 다중 선택 가능).");
            A(d, "mods.export_dir_missing", "선택한 MOD 폴더가 없습니다. 목록을 새로고침 후 다시 시도하세요.");
            A(d, "mods.export_sfd_title", "공유용 MOD ZIP 내보내기 (친구가 런처에 드롭하면 바로 설치됨)");
            A(d, "mods.export_sfd_filter", "ZIP 파일 (*.zip)|*.zip");
            A(d, "mods.export_ok_msg", "{0}개의 MOD를 내보냈습니다:\r\n{1}\r\n\r\n친구가 이 ZIP을 런처 창에 드래그하면 즉시 설치됩니다!\r\n폴더를 열까요?");
            A(d, "mods.export_ok_title", "내보내기 완료");
            A(d, "mods.export_err_msg", "MOD 내보내기 실패:\r\n{0}");
            A(d, "mods.export_err_title", "내보내기 실패");
            A(d, "mods.open_none", "목록에서 MOD를 먼저 선택하세요.");
            A(d, "mods.del_none", "삭제할 MOD를 먼저 선택하세요.");
            A(d, "mods.del_confirm_msg", "다음 MOD를 영구 삭제하시겠습니까?\r\n\r\n유형: {0}\r\n이름: {1}\r\n경로: {2}");
            A(d, "mods.del_confirm_title", "MOD 삭제 확인");
            A(d, "mods.del_done_msg", "MOD 삭제 완료: {0}");
            A(d, "mods.del_done_title", "삭제 완료");
            A(d, "mods.del_err_msg", "MOD 삭제 실패 (게임이 종료되었는지 확인하세요):\r\n{0}");
            A(d, "mods.del_err_title", "삭제 실패");

            A(d, "lan.tab_join", "  LAN 방 참가  ");
            A(d, "lan.tab_host", "  LAN 방 호스트 (서버)  ");
            A(d, "join.card_list", "자동 검색된 LAN 방 (필요한 MOD / DLC 표시)");
            A(d, "join.btn_refresh", "방 목록 새로고침");
            A(d, "join.btn_refreshing", "검색 중...");
            A(d, "join.col_room", "방 이름");
            A(d, "join.col_ip", "호스트 IP");
            A(d, "join.col_port", "포트");
            A(d, "join.col_track", "트랙");
            A(d, "join.col_tags", "필요한 MOD / DLC");
            A(d, "join.col_cars", "허용 차량 ID");
            A(d, "join.col_pwd", "비번");
            A(d, "join.card_direct", "방 참가 / 직접 연결 (LAN / Radmin VPN / ZeroTier)");
            A(d, "join.chk_autoshifter", "입장 시 자동 변속 (Auto Shifter) 켜기");
            A(d, "join.lbl_ip", "호스트 IP 주소");
            A(d, "join.lbl_port", "게임 포트");
            A(d, "join.lbl_http_port", "HTTP 포트");
            A(d, "join.btn_probe", "방 정보 조회 (HTTP)");
            A(d, "join.lbl_pwd", "방 비밀번호 (없으면 비워둠)");
            A(d, "join.lbl_car", "출전 차량 선택 (기본 / DLC / MOD 아이콘 표시)");
            A(d, "join.btn_join", "직접 연결하여 참가 (acs.exe)");
            A(d, "join.detail_default", "팁: 위 목록에서 방을 클릭하거나 호스트 IP 입력 후 '방 정보 조회'를 누르면 필요한 MOD/DLC를 확인하고 바로 입장할 수 있습니다.\r\n[AI 트래픽] 방은 참가자가 서버 파일을 설치할 필요 없이 오른쪽 버튼으로 CSP만 설치하면 됩니다!");
            A(d, "join.btn_ai_guide", "AI 방 필수: CSP 설치 마법사");
            A(d, "join.searching_detail", "LAN 네트워크에서 방을 검색하고 있습니다...");
            A(d, "join.refresh_found", "새로고침 완료! {0}개의 LAN 방을 찾았습니다. 선택 후 참가하세요.");
            A(d, "join.refresh_none", "새로고침 완료: 발견된 방이 없습니다. 방화벽/서브넷을 확인하거나 IP를 입력해 조회하세요.");
            A(d, "join.selected_fmt", "선택된 방: {0} | 트랙: {1} | 최대 인원: {2}\r\n필요 콘텐츠: {3}");
            A(d, "join.probe_enter_ip", "호스트 IP 주소를 입력하세요.");
            A(d, "join.probe_unknown_room", "알 수 없는 방");
            A(d, "join.probe_ok_fmt", "조회 성공! 방: {0} | 트랙: {1} | 인원: {2}/{3}\r\n필요 콘텐츠: {4}");
            A(d, "join.probe_fail_detail", "조회 실패: {0}:{1}에 연결할 수 없음");
            A(d, "join.probe_fail_msg", "방 정보를 조회할 수 없습니다:\r\n{0}");
            A(d, "join.probe_fail_title", "조회 실패");
            A(d, "join.select_car", "차량을 선택하세요.");
            A(d, "join.missing_car_msg", "차량 '{0}'이(가) 로컬에 설치되어 있지 않아 오류가 발생할 수 있습니다. 계속할까요?");
            A(d, "join.missing_car_title", "차량 미설치");
            A(d, "join.unreachable_msg", "http://{0}:{1}/INFO에 연결할 수 없습니다.\r\n1. 호스트 서버가 켜져 있는지\r\n2. 호스트가 설정에서 방화벽 포트를 허용했는지\r\n3. IP가 정확한지 확인하세요.\r\n\r\n그래도 연결을 시도할까요?");
            A(d, "join.unreachable_title", "서버 응답 없음");
            A(d, "room.base_only", "기본 게임만 (추가 DLC/MOD 없음)");
            A(d, "room.tag_track_prefix", "트랙:");
            A(d, "room.tag_ai_prefix", "[AI트래픽·CSP필수] ");

            A(d, "host.card_room", "방 기본 정보, 트랙 및 허용 차량");
            A(d, "host.lbl_room_name", "방 이름");
            A(d, "host.default_room_name", "{0}의 AC LAN 방");
            A(d, "host.lbl_max_clients", "최대 인원");
            A(d, "host.chk_use_pwd", "비밀번호 설정");
            A(d, "host.chk_show_pwd", "표시");
            A(d, "host.lbl_track", "트랙 / 레이아웃 선택");
            A(d, "host.lbl_port", "UDP/TCP 포트");
            A(d, "host.lbl_http_port", "HTTP 포트");
            A(d, "host.lbl_weather", "날씨");
            A(d, "host.lbl_time", "시간대");
            A(d, "host.lbl_cars", "허용 차량 (클릭하여 선택/해제, 검색/필터)");
            A(d, "host.mod_warn_has", "선택됨: {0}대 | ⚠ 사용자 MOD 포함 — 친구도 설치 필요");
            A(d, "host.mod_warn_clean", "선택됨: {0}대 | 모두 기본 게임 / 공식 DLC");
            A(d, "host.card_rules", "세션, AI 트래픽 및 물리 규칙");
            A(d, "host.lbl_mode", "세션 모드");
            A(d, "host.mode.0", "자유 연습 (연습만)");
            A(d, "host.mode.1", "스프린트 레이스");
            A(d, "host.mode.2", "표준 레이스 (연습 + 결승)");
            A(d, "host.mode.3", "풀 주말 (연습 + 예선 + 결승)");
            A(d, "host.lbl_practice", "연습(분)");
            A(d, "host.lbl_qualify", "예선(분)");
            A(d, "host.lbl_laps", "결승 랩");
            A(d, "host.lbl_abs", "ABS 규칙");
            A(d, "host.lbl_tc", "TC 규칙");
            A(d, "host.assist.0", "금지 (0)");
            A(d, "host.assist.1", "공장 허용 (1)");
            A(d, "host.assist.2", "강제 켬 (2)");
            A(d, "host.lbl_tyre_wear", "타이어 마모(%)");
            A(d, "host.lbl_fuel_rate", "연료 소모(%)");
            A(d, "host.lbl_damage", "충돌 손상(%)");
            A(d, "host.lbl_tyres_out", "이탈 허용 타이어");
            A(d, "host.chk_stability", "안정화");
            A(d, "host.chk_autoclutch", "자동 클러치");
            A(d, "host.chk_autoshifter", "자동 변속");
            A(d, "host.chk_blankets", "워머");
            A(d, "host.lbl_engine", "서버 엔진");
            A(d, "host.engine.0", "공식 acServer (플레이어 전용)");
            A(d, "host.engine.1", "AssettoServer (AI 트래픽·CSP)");
            A(d, "host.lbl_ai_diff", "AI 난이도");
            A(d, "host.ai_diff.0", "초급 (65 km/h)");
            A(d, "host.ai_diff.1", "보통 (95 km/h)");
            A(d, "host.ai_diff.2", "숙련 (125 km/h)");
            A(d, "host.ai_diff.3", "하드코어 (155 km/h)");
            A(d, "host.lbl_ai_count", "AI 수");
            A(d, "host.ai_status_off", "현재: 플레이어 전용. AI 트래픽을 추가하려면 오른쪽 [AI 설치 가이드] 클릭 →");
            A(d, "host.ai_status_no_srv", "⚠ AssettoServer 미연결! 오른쪽 [AI 설치 가이드]에서 원클릭 설치 →");
            A(d, "host.ai_status_no_csp", "⚠ 서버 준비됨, 로컬 CSP 미설치! 오른쪽 버튼으로 설치 →");
            A(d, "host.ai_status_no_trk", "⚠ 이 트랙에 AI 경로(fast_lane.ai)가 없습니다. 기본/DLC/SRP-AI 선택");
            A(d, "host.ai_status_ready", "✔ AI 트래픽 준비 완료 (무제한 연습 모드 자동 적용)");
            A(d, "host.btn_ai_guide", "AI 설치 가이드 / 원클릭 가져오기");
            A(d, "host.btn_start_srv", "LAN 서버 시작");
            A(d, "host.btn_stop_srv", "서버 중지");
            A(d, "host.btn_join_own", "호스트 바로 참가");
            A(d, "host.card_console", "호스트 차량 및 서버 로그");
            A(d, "host.lbl_my_car", "내가 운전할 차량:");
            A(d, "host.btn_copy_ip", "내 LAN IP 복사 ({0})");
            A(d, "host.log_copied_ip", "[팁] 로컬 LAN IP 복사됨: {0}");
            A(d, "host.log_waiting", "LAN 서버 시작 대기 중...\r\n팁: 'LAN 서버 시작'을 누르면 확인 후 서버와 LAN 브로드캐스트가 시작됩니다.\r\n");
            A(d, "host.log_cleaned_procs", "[시스템] 포트 해제를 위해 이전 서버 프로세스 {0}개를 정리했습니다.");
            A(d, "host.log_starting", "[시스템] LAN 방 시작 중: {0} (포트 {1}/{2})");
            A(d, "host.log_stopped", "[시스템] 서버가 중지되었습니다.");
            A(d, "host.log_beacon_on", "[시스템] LAN 브로드캐스트 켜짐, IP: {0}");
            A(d, "host.log_tags", "[시스템] 콘텐츠 태그: {0}");
            A(d, "host.log_hint_dotnet", "[해결 팁] ASP.NET Core Runtime 8.0이 없습니다! [AI 설치 가이드] 2단계에서 설치하세요.");
            A(d, "host.log_hint_spline", "[해결 팁] 트랙에 AI 경로 (ai\\fast_lane.ai)가 없습니다. 다른 트랙을 선택하세요!");
            A(d, "host.log_hint_port", "[해결 팁] 포트가 사용 중입니다 (10048). 다시 시작하거나 포트를 변경하세요.");

            A(d, "set.card_main", "런처 전역 설정");
            A(d, "set.lbl_ac_path", "아세토 코르사 설치 폴더 (acs.exe 포함)");
            A(d, "set.btn_browse", "찾아보기...");
            A(d, "set.btn_autodetect", "Steam 게임 경로 자동 감지");
            A(d, "set.lbl_player_name", "드라이버 이름 (Driver Name)");
            A(d, "set.lbl_team_name", "팀 이름 (Team)");
            A(d, "set.lbl_steam_guid", "Steam64 ID / GUID (선택)");
            A(d, "set.lbl_language", "인터페이스 언어 / Language");
            A(d, "set.lbl_theme", "UI 테마 (즉시 전환)");
            A(d, "set.theme.0", "다크 모드 (Dark)");
            A(d, "set.theme.1", "라이트 모드 (Light)");
            A(d, "set.lbl_port", "기본 UDP/TCP 포트");
            A(d, "set.lbl_http_port", "기본 HTTP 조회 포트");
            A(d, "set.lbl_as_path", "AssettoServer.exe 경로 (AI 트래픽용 · ZIP 원클릭 설치 지원)");
            A(d, "set.btn_browse_short", "찾기");
            A(d, "set.btn_import_as", "ZIP 설치");
            A(d, "set.btn_ai_guide", "AI 가이드");
            A(d, "set.chk_confirm_mod", "MOD 압축 파일 설치 전 확인 창 표시");
            A(d, "set.chk_confirm_host", "LAN 서버 시작 전 확인 창 표시");
            A(d, "set.btn_save", "모든 설정 저장");
            A(d, "set.btn_restore", "기본 설정 복원");
            A(d, "set.btn_open_cfg", "게임 설정 폴더 열기");
            A(d, "set.btn_open_game", "게임 설치 폴더 열기");
            A(d, "set.card_diag", "네트워크 진단 및 방화벽");
            A(d, "set.btn_firewall", "LAN 방화벽 포트 허용 (관리자)");
            A(d, "set.btn_run_diag", "네트워크 및 파일 자가 진단");
            A(d, "set.restore_confirm_msg", "모든 설정을 기본값으로 되돌릴까요?\r\n(포트, 규칙, 확인 팝업, 테마 및 언어를 초기화하며 게임/MOD 파일은 삭제되지 않습니다)");
            A(d, "set.restore_confirm_title", "기본 설정 복원");
            A(d, "set.restore_done_msg", "기본 설정으로 복원되었습니다!");
            A(d, "set.restore_done_title", "완료");
            A(d, "set.fbd_desc", "아세토 코르사 설치 폴더 선택 (acs.exe 포함)");
            A(d, "set.detect_ok_msg", "경로를 자동으로 찾았습니다:\r\n{0}");
            A(d, "set.detect_ok_title", "감지 성공");
            A(d, "set.detect_fail_msg", "Steam에서 자동으로 찾지 못했습니다. 수동으로 선택해 주세요.");
            A(d, "set.detect_fail_title", "찾을 수 없음");
            A(d, "set.save_ok_msg", "모든 설정이 저장되었습니다!");
            A(d, "set.save_ok_title", "저장 완료");
            A(d, "set.fw_ok_msg", "Windows 방화벽 인바운드 규칙(9600 / 8081 / 45678)이 추가되었습니다!");
            A(d, "set.fw_ok_title", "완료");
            A(d, "set.fw_err_msg", "방화벽 규칙 추가 실패:\r\n{0}");

            A(d, "diag.sec_net", "=== 로컬 네트워크 (IPv4) ===");
            A(d, "diag.sec_dpi", "=== 디스플레이 및 고해상도 DPI ===");
            A(d, "diag.dpi_line", "  창 DPI        : {0} DPI ({1}% · Per-Monitor V2 선명한 벡터)");
            A(d, "diag.sec_files", "=== 게임 핵심 파일 점검 ===");
            A(d, "diag.appid_auto", "실행 시 자동 생성");
            A(d, "diag.cars_count", "  스캔된 차량   : {0}");
            A(d, "diag.tracks_count", "  스캔된 트랙   : {0}");
            A(d, "diag.mods_count", "  사용자 MOD    : {0}");
            A(d, "diag.sec_ai", "=== AI 트래픽 환경 점검 ===");
            A(d, "diag.as_ok", "OK (연결됨)");
            A(d, "diag.as_no", "미설치/미연결");
            A(d, "diag.csp_ok", "OK (dwrite.dll 확인)");
            A(d, "diag.csp_no", "미설치 (AI 방 필수)");
            A(d, "diag.sec_tips", "=== 멀티플레이 팁 ===");
            A(d, "diag.tip1", "1. 같은 LAN/Wi-Fi: 방을 열면 친구 목록에 자동 표시됩니다.");
            A(d, "diag.tip2", "2. 원격 플레이: Radmin VPN / ZeroTier IP를 입력해 조회 후 접속.");
            A(d, "diag.tip3", "3. 접속 불가 시 위 'LAN 방화벽 포트 허용'을 클릭하세요.");
            A(d, "diag.tip4", "4. AI 트래픽 설정은 [AI 가이드]에서 원클릭으로 진행하세요.");

            A(d, "msg.select_car_track", "먼저 차량과 트랙을 선택하세요.");
            A(d, "msg.need_acs_msg", "acs.exe를 찾을 수 없습니다. 설정에서 아세토 코르사 폴더를 지정하세요.");
            A(d, "msg.need_acs_title", "게임 없음");
            A(d, "msg.steam_call_err", "Steam 실행 실패:\r\n{0}");
            A(d, "msg.launch_fail_title", "실행 실패");
            A(d, "msg.no_orig_exe", "AssettoCorsa.exe를 찾을 수 없습니다. 게임 폴더를 확인하세요.");
            A(d, "msg.steam_not_running_msg", "Steam이 실행 중이 아닙니다!\r\n게임을 실행하려면 Steam 로그인이 필요합니다.\r\n\r\n[예] 그대로 실행 시도 / [아니오] Steam 먼저 켜기");
            A(d, "msg.steam_not_running_title", "Steam 미실행");
            A(d, "msg.acs_launch_err", "acs.exe 실행 실패:\r\n{0}");
            A(d, "msg.close_game_err", "게임 종료 중 오류:\r\n{0}");
            A(d, "msg.folder_missing", "폴더가 존재하지 않습니다: {0}");
            A(d, "msg.7z_missing", "7-Zip이 감지되지 않아 현재 .zip 형식만 기본 지원됩니다.\r\n.zip 파일을 사용하거나 7-Zip을 설치해 주세요.");
            A(d, "msg.archive_unrecognized_msg", "[차량/트랙 MOD], [AssettoServer], [CSP 패치(dwrite.dll)]를 인식하지 못했습니다.\r\n\r\n팁: Windows용 assetto-server-win-x64.zip을 다운로드하세요.");
            A(d, "msg.archive_unrecognized_title", "인식할 수 없는 압축 파일");
            A(d, "msg.mod_install_ok_msg", "MOD 설치 완료! 총 {0}개 항목이 설치/업데이트되었습니다.");
            A(d, "msg.mod_install_ok_title", "설치 완료");
            A(d, "msg.unsupported_archive_title", "지원하지 않는 형식");
            A(d, "msg.archive_err_msg", "압축 해제 또는 설치 오류:\r\n{0}");
            A(d, "msg.archive_err_title", "설치 실패");

            A(d, "ai.net_embedded", "자체 포함 런타임 (Self-Contained)");
            A(d, "ai.net_old", "구버전만 감지 ({0}); .NET 8.0 권장");
            A(d, "ai.net_none", "Microsoft.AspNetCore.App 8.0 미감지");
            A(d, "ai.as_confirm_msg", "[AssettoServer AI 서버] 패키지 감지:\r\n{0}\r\n\r\n게임 폴더를 건드리지 않는 안전 경로에 자동 설치할까요?\r\n{1}");
            A(d, "ai.as_confirm_title", "AssettoServer 감지됨");
            A(d, "ai.as_done_msg", "AssettoServer 설치 및 연결 완료!\r\n\r\n경로: {0}\r\n\r\n1. 호스트와 참가자 모두 [CSP (dwrite.dll)]를 설치하세요;\r\n2. 실행 직후 꺼지면 가이드 2단계에서 .NET 8을 설치하세요.");
            A(d, "ai.as_done_title", "AssettoServer 설정 완료");
            A(d, "ai.csp_game_running", "acs.exe가 실행 중입니다. 게임을 종료한 후 CSP를 설치하세요!");
            A(d, "ai.csp_game_running_title", "게임 종료 필요");
            A(d, "ai.csp_confirm_msg", "[CSP 패치 (Custom Shaders Patch)] 감지:\r\n{0}\r\n\r\ndwrite.dll 및 extension을 AC 루트에 설치할까요?\r\n{1}");
            A(d, "ai.csp_confirm_title", "CSP 패치 감지");
            A(d, "ai.csp_done_msg", "CSP 설치가 완료되었습니다!\r\n참가할 친구에게도 이 ZIP을 보내 런처에 드래그하면 바로 설치됩니다.");
            A(d, "ai.csp_done_title", "CSP 설치 완료");
            A(d, "ai.as_wrong_os_msg", "다운로드에서 발견됨:\r\n{0}\r\n\r\nLinux/macOS 버전은 Windows에서 실행할 수 없습니다!\r\n[assetto-server-win-x64.zip]을 받으세요.");
            A(d, "ai.as_wrong_os_title", "잘못된 OS 버전");
            A(d, "ai.as_found_msg", "다운로드/바탕화면에서 발견됨:\r\n{0}\r\n\r\n[예] 자동 압축 해제 및 연결 (권장)\r\n[아니오] 직접 찾아보기\r\n[취소] 돌아가기");
            A(d, "ai.as_found_title", "AssettoServer 파일 발견");
            A(d, "ai.as_ofd_auto", "assetto-server-win-x64.zip 또는 AssettoServer.exe 선택");
            A(d, "ai.as_ofd_manual", "AssettoServer.exe 또는 압축 파일 선택");
            A(d, "ai.as_ofd_filter", "AssettoServer (*.zip;*.7z;*.rar;AssettoServer.exe)|*.zip;*.7z;*.rar;AssettoServer.exe|EXE (*.exe)|*.exe|모든 파일 (*.*)|*.*");
            A(d, "ai.as_conflict_msg", "⚠ 경고: AssettoServer를 AC 게임 루트에 직접 풀면 steam_api64.dll 충돌이 발생합니다!\r\nZIP 파일을 런처에 드래그하여 분리된 폴더에 설치하세요.");
            A(d, "ai.as_conflict_title", "폴더 충돌 경고");
            A(d, "ai.as_bind_ok_msg", "AssettoServer 경로 연결 완료:\r\n{0}");
            A(d, "ai.as_bind_ok_title", "연결 성공");
            A(d, "ai.csp_found_msg", "다운로드/바탕화면에서 CSP 발견:\r\n{0}\r\n\r\n[예] AC 루트에 자동 설치\r\n[아니오] 직접 찾아보기\r\n[취소] 돌아가기");
            A(d, "ai.csp_found_title", "CSP 패키지 발견");
            A(d, "ai.csp_ofd_title", "CSP 압축 파일 (lights-patch-*.zip) 또는 dwrite.dll 선택");
            A(d, "ai.csp_ofd_filter", "CSP 또는 dwrite.dll (*.zip;*.7z;*.rar;dwrite.dll)|*.zip;*.7z;*.rar;dwrite.dll|모든 파일 (*.*)|*.*");
            A(d, "ai.csp_incomplete_msg", "dwrite.dll 옆에 extension 폴더가 없습니다. 전체 CSP .zip 파일을 선택하세요!");
            A(d, "ai.csp_incomplete_title", "파일 불완전");
            A(d, "ai.join_need_csp_msg", "이 방은 [AssettoServer AI 트래픽] 모드이지만 CSP (dwrite.dll)가 없습니다!\r\n\r\n[예] AI/CSP 설치 마법사 열기 (권장)\r\n[아니오] 강제 참가\r\n[취소] 돌아가기");
            A(d, "ai.join_need_csp_title", "AI 방에는 CSP 필요");

            A(d, "host.need_as_msg", "[AssettoServer (AI 트래픽)]을 선택했지만 연결되지 않았습니다!\r\n\r\n[예] AI 설치 마법사 열기\r\n[아니오] 기존 AssettoServer.exe 찾기");
            A(d, "host.need_as_title", "AI 서버 미설정");
            A(d, "host.no_acserver_msg", "server\\acServer.exe가 없습니다. Steam 무결성 검사를 진행하세요.");
            A(d, "host.no_acserver_title", "서버 누락");
            A(d, "host.select_track", "트랙을 선택하세요.");
            A(d, "host.no_spline_msg", "트랙 [{0}]에 AI 경로(ai\\fast_lane.ai)가 없습니다!\r\n[아니오]를 눌러 다른 트랙을 고르거나 [예]로 시작을 시도하세요.");
            A(d, "host.no_spline_title", "AI 경로 없음");
            A(d, "host.select_car", "허용할 차량을 1대 이상 체크하세요.");
            A(d, "host.enter_pwd", "비밀번호가 체크되어 있습니다. 입력하거나 체크를 해제하세요.");
            A(d, "host.start_err_msg", "LAN 서버 시작 실패:\r\n{0}");

            A(d, "aiguide.title", "멀티플레이 AI 트래픽 (AssettoServer) 설치 마법사");
            A(d, "aiguide.banner_title", "멀티플레이 AI 트래픽 (AssettoServer) 원클릭 설치 가이드");
            A(d, "aiguide.banner_sub", "아래 3단계 [다운로드 자동 검색 / 원클릭 설치]를 누르면 압축 해제부터 설정까지 자동으로 완료됩니다!");
            A(d, "aiguide.status_head", "로컬 AI 환경 실시간 점검 (모두 녹색이면 준비 완료):");
            A(d, "aiguide.btn_refresh", "다시 검사");
            A(d, "aiguide.chk1_ok", "✔ [호스트] 1. AssettoServer: 준비됨 ({0})");
            A(d, "aiguide.chk1_no", "✖ [호스트] 1. AssettoServer: 미설치 (win-x64.zip 다운로드 후 1단계로 설치)");
            A(d, "aiguide.chk2_ok", "✔ [호스트] 2. Microsoft .NET 8 런타임: 준비됨 ({0})");
            A(d, "aiguide.chk2_no", "⚠ [호스트] 2. Microsoft .NET 8: {0} (실행 직후 종료 시 2단계 설치)");
            A(d, "aiguide.chk3_ok", "✔ [모두 필수] 3. CSP (dwrite.dll + extension): 설치됨 (친구도 필수)");
            A(d, "aiguide.chk3_no", "✖ [모두 필수] 3. CSP (Custom Shaders Patch): 미설치 (3단계로 설치)");
            A(d, "aiguide.chk4_none", "• [트랙] 4. AI 경로 검사: 호스트 탭에서 트랙 미선택");
            A(d, "aiguide.chk4_ok", "✔ [트랙] 4. AI 경로 (fast_lane.ai): [{0}] AI 트래픽 지원");
            A(d, "aiguide.chk4_no", "⚠ [트랙] 4. AI 경로: [{0}] 미지원 — 기본/DLC/SRP-AI 선택");
            A(d, "aiguide.s1_title", "[1단계 · 호스트 전용] AssettoServer 다운로드 및 원클릭 설치");
            A(d, "aiguide.s1_desc", "① 다운로드 페이지에서 assetto-server-win-x64.zip을 받으세요.\r\n② [2. 다운로드 자동 검색 / 원클릭 설치]를 누르면 안전 폴더에 자동 설치됩니다!");
            A(d, "aiguide.s1_btn_dl", "1. 다운로드 (win-x64.zip) ↗");
            A(d, "aiguide.s1_btn_auto", "2. 다운로드 검색 / 원클릭 설치");
            A(d, "aiguide.s1_btn_pick", "exe 선택");
            A(d, "aiguide.s1_btn_open", "서버 폴더");
            A(d, "aiguide.s2_title", "[2단계 · 호스트 전용] ASP.NET Core Runtime 8.0 확인");
            A(d, "aiguide.s2_desc", "2번 항목이 노란색이거나 서버가 바로 꺼지면 Microsoft 페이지에서\r\nASP.NET Core Runtime 8.0의 [Hosting Bundle] 또는 [x64]를 설치하세요.");
            A(d, "aiguide.s2_btn_dl", ".NET 8 다운로드 열기 ↗");
            A(d, "aiguide.s3_title", "[3단계 · 호스트 + 참가자 필수] CSP (Custom Shaders Patch) 설치");
            A(d, "aiguide.s3_desc", "① 호스트와 친구 모두 CSP가 필요합니다! CSP 사이트에서 lights-patch-*.zip을 받으세요.\r\n② [2. 다운로드 검색 / CSP 설치]를 누르면 AC 루트에 자동 설치됩니다!");
            A(d, "aiguide.s3_btn_dl", "1. CSP 공식 사이트 ↗");
            A(d, "aiguide.s3_btn_auto", "2. 다운로드 검색 / CSP 원클릭 설치");
            A(d, "aiguide.s3_btn_open", "게임 폴더 열기");
            A(d, "aiguide.s4_title", "[4단계 · 서버 개설 및 참가 방법]");
            A(d, "aiguide.s4_desc", "1) 아래 [AI 트래픽 모드로 전환] 클릭 후 AI 경로가 있는 트랙과 차량 선택;\r\n2) [LAN 서버 시작] → [호스트 바로 참가]. 친구는 CSP와 동일 MOD 설치 후 참가하세요!");
            A(d, "aiguide.foot_tip", "팁: 다운로드한 MOD / AssettoServer / CSP 파일은 메인 창에 드래그해도 바로 설치됩니다!");
            A(d, "aiguide.btn_switch_ai", "AI 트래픽 모드로 전환");

            A(d, "moddlg.title", "MOD 압축 파일 감지 - 설치 확인");
            A(d, "moddlg.head", "압축 파일을 설치할까요: {0}?");
            A(d, "moddlg.target", "대상 폴더: {0}");
            A(d, "moddlg.col_type", "유형");
            A(d, "moddlg.col_name", "이름");
            A(d, "moddlg.col_id", "폴더 ID");
            A(d, "moddlg.col_author", "제작자");
            A(d, "moddlg.col_status", "상태");
            A(d, "moddlg.status_overwrite", "덮어쓰기");
            A(d, "moddlg.status_new", "신규 설치");
            A(d, "moddlg.btn_ok", "MOD 설치 확인");

            A(d, "srvdlg.title", "LAN 서버 시작 확인");
            A(d, "srvdlg.head", "지금 로컬 LAN 서버를 시작할까요?");
            A(d, "srvdlg.sub_ai", "AssettoServer (AI 트래픽)를 시작하고 LAN에 방송합니다:");
            A(d, "srvdlg.sub_ac", "공식 acServer.exe를 시작하고 LAN에 방송합니다:");
            A(d, "srvdlg.line_room", "방 이름   : {0}");
            A(d, "srvdlg.line_ip", "로컬 IP   : {0}");
            A(d, "srvdlg.line_track", "트랙      : [{0}] {1}");
            A(d, "srvdlg.line_players", "인원/비번 : 최대 {0}명{1} | {2}");
            A(d, "srvdlg.line_players_ai", " + AI {0}대");
            A(d, "srvdlg.pwd_yes", "비번 설정됨");
            A(d, "srvdlg.pwd_no", "비번 없음");
            A(d, "srvdlg.line_ports", "포트      : UDP/TCP {0} | HTTP {1}");
            A(d, "srvdlg.line_mode_ai", "세션      : 무제한 AI 프리롬 연습");
            A(d, "srvdlg.line_mode_ac", "세션      : {0} (연습{1}분 / 예선{2}분 / 결승{3}랩)");
            A(d, "srvdlg.line_rules", "물리 규칙 : 마모 {0}% | 연료 {1}% | 손상 {2}% | 이탈 {3} | 날씨 {4}");
            A(d, "srvdlg.line_assists", "어시스트  : ABS({0}) / TC({1}) / 안정({2}) / 클러치({3}) / 변속({4}) / 워머({5})");
            A(d, "srvdlg.line_engine", "서버 엔진 : {0}");
            A(d, "srvdlg.engine_ai", "AssettoServer AI 트래픽 ({0}, AI {1}대, CSP 필수)");
            A(d, "srvdlg.engine_ac", "공식 acServer.exe (플레이어 전용)");
            A(d, "srvdlg.line_content", "필요 항목 : {0}");
            A(d, "srvdlg.cars_header", "허용 차량 (총 {0}대):");
            A(d, "srvdlg.btn_ok", "서버 시작");

            return d;
        }

        private static Dictionary<string, string> BuildEs()
        {
            Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.Ordinal);
            A(d, "app.title", "Lanzador Steam y LAN de Assetto Corsa v{0}");
            A(d, "app.sidebar_sub", "AC LAN Launcher v{0}");
            A(d, "nav.home", "  Inicio · Un Jugador");
            A(d, "nav.mods", "  Gestor y Webs de MODs");
            A(d, "nav.lan", "  Multijugador LAN (Unirse/Crear)");
            A(d, "nav.settings", "  Ajustes del Lanzador");
            A(d, "side.launch_steam", "Iniciar vía Steam");
            A(d, "side.launch_orig", "Lanzador Original AC");
            A(d, "side.drag_hint", "Arrastra archivos MOD / AI / CSP aquí");
            A(d, "status.detecting", "Detectando juego...");
            A(d, "status.detected", "● Assetto Corsa Detectado (Steam)");
            A(d, "status.not_found", "● Carpeta no encontrada. Configúrala en Ajustes.");
            A(d, "top.ip_banner", "IP LAN Local: {0}");

            A(d, "origin.base", "Base");
            A(d, "origin.dlc", "DLC");
            A(d, "origin.mod", "MOD");
            A(d, "origin.filter_all", "Todos los orígenes");
            A(d, "origin.filter_base", "Solo Juego Base");
            A(d, "origin.filter_dlc", "Solo DLC Oficial");
            A(d, "origin.filter_mod", "Solo MODs");
            A(d, "legend.prefix", "Leyenda:");
            A(d, "legend.base", "Base");
            A(d, "legend.dlc", "DLC Oficial");
            A(d, "legend.mod", "MOD Usuario");
            A(d, "car.missing_local", "{0} (No instalado)");

            A(d, "common.not_configured", "Sin configurar");
            A(d, "common.available", "Disponible");
            A(d, "common.not_found", "No encontrado");
            A(d, "common.tip", "Aviso");
            A(d, "common.error", "Error");
            A(d, "common.warning", "Advertencia");
            A(d, "common.cancel", "Cancelar");
            A(d, "common.close", "Cerrar");
            A(d, "common.unknown", "Desconocido");
            A(d, "common.yes", "Sí");
            A(d, "common.no", "No");
            A(d, "common.on", "Sí");
            A(d, "common.off", "No");
            A(d, "common.ok_status", "OK");
            A(d, "common.missing", "Falta");

            A(d, "btn.game_running_close", "Juego en curso (Clic para cerrar)");
            A(d, "btn.game_running_short", "En curso (Clic p/ cerrar)");

            A(d, "home.card_drive", "Coche, Circuito y Sesión");
            A(d, "home.lbl_car", "Elegir Coche");
            A(d, "home.lbl_skin", "Diseño (Skin)");
            A(d, "home.lbl_track", "Elegir Circuito / Trazado");
            A(d, "home.lbl_mode", "Modo de Sesión");
            A(d, "home.mode.0", "Vuelta Rápida (Hotlap)");
            A(d, "home.mode.1", "Práctica (Practice)");
            A(d, "home.mode.2", "Carrera Sprint");
            A(d, "home.mode.3", "Carrera (Race)");
            A(d, "home.mode.4", "Fin de Semana (Práctica + Clasif. + Carrera)");
            A(d, "home.lbl_practice_min", "Práctica (min)");
            A(d, "home.lbl_qualify_min", "Clasif. (min)");
            A(d, "home.lbl_race_laps", "Vueltas");
            A(d, "home.lbl_ai_count", "Rivales IA");
            A(d, "home.lbl_ai_level", "Nivel IA (%)");
            A(d, "home.lbl_weather", "Clima");
            A(d, "home.weather.0", "3_clear (Despejado)");
            A(d, "home.weather.1", "4_mid_clear (Poco nuboso)");
            A(d, "home.weather.2", "5_light_clouds (Nubes ligeras)");
            A(d, "home.weather.3", "6_mid_clouds (Nuboso)");
            A(d, "home.weather.4", "7_heavy_clouds (Muy nuboso)");
            A(d, "home.lbl_time", "Hora del día");
            A(d, "home.time.0", "09:30 (Mañana)");
            A(d, "home.time.1", "13:00 (Mediodía)");
            A(d, "home.time.2", "16:30 (Tarde)");
            A(d, "home.time.3", "17:45 (Atardecer)");
            A(d, "home.btn_start", "Iniciar Un Jugador (acs.exe)");
            A(d, "home.card_rules", "Dificultad, Asistencias y Realismo");
            A(d, "home.lbl_abs", "Frenos ABS");
            A(d, "home.lbl_tc", "Control de Tracción (TC)");
            A(d, "home.assist.0", "Apagado (Off)");
            A(d, "home.assist.1", "De Fábrica (Factory)");
            A(d, "home.assist.2", "Forzado (On)");
            A(d, "home.lbl_tyre_wear", "Desgaste Neumáticos (%) [0=Off]");
            A(d, "home.lbl_fuel_rate", "Consumo Combustible (%) [0=Off]");
            A(d, "home.lbl_damage", "Daños Mecánicos (%) [0=Off]");
            A(d, "home.lbl_tyres_out", "Ruedas fuera permitidas");
            A(d, "home.chk_penalties", "Activar Penalizaciones de Pista");
            A(d, "home.chk_stability", "Activar Control de Estabilidad");
            A(d, "home.chk_autoclutch", "Activar Embrague Automático");
            A(d, "home.chk_autoshifter", "Activar Cambio Automático");
            A(d, "home.chk_blankets", "Activar Calentadores de Neumáticos");
            A(d, "home.lbl_presets", "Preajustes rápidos:");
            A(d, "home.btn_preset_gamer", "Principiante");
            A(d, "home.btn_preset_balanced", "Estándar");
            A(d, "home.btn_preset_pro", "Pro Realista");
            A(d, "home.btn_rescan", "Reescanear Biblioteca de Coches y Circuitos");
            A(d, "home.rescan_done_msg", "Escaneo completo: {0} coches y {1} trazados.");
            A(d, "home.rescan_done_title", "Escaneo Completo");
            A(d, "home.card_stats", "Estadísticas de Contenido");
            A(d, "home.stats_text", "Ruta: {0}    |    Servidor (acServer.exe): {1}\r\nCoches: {2} (Base {3} / DLC {4} / MOD {5})    |    Circuitos: {6} trazados (Base {7} / DLC {8} / MOD {9})");

            A(d, "mods.card_list", "Gestión de MODs Instalados (Instalar, Exportar y Borrar)");
            A(d, "mods.drop_banner", "Arrastra archivos MOD / AssettoServer / CSP (.zip/.7z/.rar) aquí o haz clic");
            A(d, "mods.filter.0", "Todos MODs");
            A(d, "mods.filter.1", "Solo Coches");
            A(d, "mods.filter.2", "Solo Circuitos");
            A(d, "mods.btn_export", "Exportar ZIP");
            A(d, "mods.btn_open_folder", "Abrir Carpeta");
            A(d, "mods.btn_delete", "Borrar MOD");
            A(d, "mods.col_type", "Tipo");
            A(d, "mods.col_name", "Nombre del MOD");
            A(d, "mods.col_id", "ID Carpeta");
            A(d, "mods.col_author", "Autor");
            A(d, "mods.type_car", "MOD Coche");
            A(d, "mods.type_track", "MOD Circuito");
            A(d, "mods.type_car_patch", "Parche/Skin Coche");
            A(d, "mods.type_track_patch", "Parche Circuito");
            A(d, "mods.author_patch", "Paquete Parche");
            A(d, "mods.author_unknown", "Desconocido");
            A(d, "mods.count_initial", "0 MODs de usuario (Protección: Juego Base y DLC están protegidos)");
            A(d, "mods.count_fmt", "{0} MODs de usuario ({1} mostrados) | Usa Ctrl/Shift para exportar en ZIP y compartir");
            A(d, "mods.card_sites", "Sitios Populares de MODs AC");
            A(d, "mods.site.0.title", "Overtake.gg (RaceDepartment)");
            A(d, "mods.site.0.desc", "La mayor comunidad AC: coches, circuitos, skins y apps");
            A(d, "mods.site.1.title", "Assetto World");
            A(d, "mods.site.1.desc", "Descargas rápidas sin registro de coches y circuitos");
            A(d, "mods.site.2.title", "Vosán (Drift)");
            A(d, "mods.site.2.desc", "Packs de drift, touge y circuitos de derrape");
            A(d, "mods.site.3.title", "Shutoko Revival Project (SRP)");
            A(d, "mods.site.3.desc", "Icónica autopista de Tokio para multijugador y tráfico");
            A(d, "mods.site.4.title", "Race Sim Studio (RSS)");
            A(d, "mods.site.4.desc", "MODs de estudio de F1, GT3 y fórmulas de alta precisión");
            A(d, "mods.site.5.title", "VRC Modding Team");
            A(d, "mods.site.5.desc", "MODs de resistencia, prototipos y fórmula clásica");
            A(d, "mods.site.6.title", "Assetto Corsa Club");
            A(d, "mods.site.6.desc", "Colección clásica de coches y circuitos gratuitos");
            A(d, "mods.open_browser_err", "No se pudo abrir el navegador:\r\n{0}");
            A(d, "mods.ofd_title", "Seleccionar archivo MOD de Assetto Corsa");
            A(d, "mods.ofd_filter", "Archivos MOD (*.zip;*.7z;*.rar)|*.zip;*.7z;*.rar|Archivos ZIP (*.zip)|*.zip");
            A(d, "mods.export_none", "Selecciona 1 o más MODs de la lista (usa Ctrl o Shift).");
            A(d, "mods.export_dir_missing", "La carpeta del MOD ya no existe. Actualiza la lista.");
            A(d, "mods.export_sfd_title", "Exportar ZIP de MODs (tus amigos pueden arrastrarlo al lanzador)");
            A(d, "mods.export_sfd_filter", "Archivo ZIP (*.zip)|*.zip");
            A(d, "mods.export_ok_msg", "{0} MOD(s) exportado(s) a:\r\n{1}\r\n\r\n¡Tus amigos solo tienen que arrastrar este ZIP al lanzador!\r\n¿Abrir la carpeta de destino?");
            A(d, "mods.export_ok_title", "Exportación Exitosa");
            A(d, "mods.export_err_msg", "Error al exportar ZIP:\r\n{0}");
            A(d, "mods.export_err_title", "Error al Exportar");
            A(d, "mods.open_none", "Selecciona primero un MOD de la lista.");
            A(d, "mods.del_none", "Selecciona primero el MOD a eliminar.");
            A(d, "mods.del_confirm_msg", "¿Eliminar permanentemente este MOD?\r\n\r\nTipo: {0}\r\nNombre: {1}\r\nRuta: {2}");
            A(d, "mods.del_confirm_title", "Confirmar Eliminación");
            A(d, "mods.del_done_msg", "MOD eliminado: {0}");
            A(d, "mods.del_done_title", "Eliminado");
            A(d, "mods.del_err_msg", "Error al eliminar MOD (cierra el juego primero):\r\n{0}");
            A(d, "mods.del_err_title", "Error al Eliminar");

            A(d, "lan.tab_join", "  Unirse a Sala LAN  ");
            A(d, "lan.tab_host", "  Crear Sala LAN (Servidor)  ");
            A(d, "join.card_list", "Salas LAN Detectadas (Muestra MOD / DLC necesarios)");
            A(d, "join.btn_refresh", "Actualizar Salas");
            A(d, "join.btn_refreshing", "Buscando...");
            A(d, "join.col_room", "Nombre Sala");
            A(d, "join.col_ip", "IP Host");
            A(d, "join.col_port", "Puerto");
            A(d, "join.col_track", "Circuito");
            A(d, "join.col_tags", "MOD / DLC Requeridos");
            A(d, "join.col_cars", "IDs Coches");
            A(d, "join.col_pwd", "Clave");
            A(d, "join.card_direct", "Unirse / Conexión Directa (LAN / Radmin VPN / ZeroTier)");
            A(d, "join.chk_autoshifter", "Activar Cambio Automático al unirse");
            A(d, "join.lbl_ip", "IP del Anfitrión");
            A(d, "join.lbl_port", "Puerto Juego");
            A(d, "join.lbl_http_port", "Puerto HTTP");
            A(d, "join.btn_probe", "Consultar Sala (HTTP)");
            A(d, "join.lbl_pwd", "Contraseña (si hay)");
            A(d, "join.lbl_car", "Elegir Coche (con insignias Base / DLC / MOD)");
            A(d, "join.btn_join", "Unirse Directamente (acs.exe)");
            A(d, "join.detail_default", "Consejo: Haz clic en una sala arriba o introduce la IP y pulsa 'Consultar Sala (HTTP)' para ver requisitos.\r\nEn salas con [Tráfico IA], solo necesitas instalar CSP desde el botón derecho.");
            A(d, "join.btn_ai_guide", "Guía Sala IA: Instalar CSP");
            A(d, "join.searching_detail", "Buscando salas en la red LAN, espera...");
            A(d, "join.refresh_found", "¡Listo! {0} sala(s) LAN encontrada(s). Selecciona una arriba.");
            A(d, "join.refresh_none", "Sin salas detectadas. Revisa el firewall o usa 'Consultar Sala' con la IP.");
            A(d, "join.selected_fmt", "Sala: {0} | Circuito: {1} | Máx: {2}\r\nContenido: {3}");
            A(d, "join.probe_enter_ip", "Introduce la dirección IP del anfitrión.");
            A(d, "join.probe_unknown_room", "Sala Desconocida");
            A(d, "join.probe_ok_fmt", "¡Conectado! Sala: {0} | Circuito: {1} | Jugadores: {2}/{3}\r\nContenido: {4}");
            A(d, "join.probe_fail_detail", "Fallo al consultar {0}:{1}");
            A(d, "join.probe_fail_msg", "No se pudo consultar la sala:\r\n{0}");
            A(d, "join.probe_fail_title", "Fallo de Consulta");
            A(d, "join.select_car", "Por favor elige un coche.");
            A(d, "join.missing_car_msg", "El coche '{0}' no está instalado aquí. ¿Intentar unirse igual?");
            A(d, "join.missing_car_title", "Falta Coche");
            A(d, "join.unreachable_msg", "Sin respuesta de http://{0}:{1}/INFO.\r\nVerifica:\r\n1. El servidor está activo\r\n2. El anfitrión permitió puertos en Ajustes\r\n3. La IP es correcta\r\n\r\n¿Intentar conectar de todos modos?");
            A(d, "join.unreachable_title", "Servidor No Responde");
            A(d, "room.base_only", "Solo Juego Base (Sin DLC/MOD)");
            A(d, "room.tag_track_prefix", "Pista:");
            A(d, "room.tag_ai_prefix", "[Tráfico IA·CSP] ");

            A(d, "host.card_room", "Info de Sala, Circuito y Coches Permitidos");
            A(d, "host.lbl_room_name", "Nombre de Sala");
            A(d, "host.default_room_name", "Sala AC LAN de {0}");
            A(d, "host.lbl_max_clients", "Jugadores");
            A(d, "host.chk_use_pwd", "Usar Contraseña");
            A(d, "host.chk_show_pwd", "Mostrar");
            A(d, "host.lbl_track", "Elegir Circuito / Trazado");
            A(d, "host.lbl_port", "Puerto UDP/TCP");
            A(d, "host.lbl_http_port", "Puerto HTTP");
            A(d, "host.lbl_weather", "Clima");
            A(d, "host.lbl_time", "Hora");
            A(d, "host.lbl_cars", "Coches Permitidos (clic para marcar, buscar y filtrar)");
            A(d, "host.mod_warn_has", "Elegidos: {0} coche(s) | ⚠ Incluye MODs — amigos deben instalarlos");
            A(d, "host.mod_warn_clean", "Elegidos: {0} coche(s) | Todo Juego Base / DLC Oficial");
            A(d, "host.card_rules", "Sesiones, Tráfico IA y Reglas Físicas");
            A(d, "host.lbl_mode", "Modo de Sesión");
            A(d, "host.mode.0", "Práctica Libre");
            A(d, "host.mode.1", "Carrera Sprint");
            A(d, "host.mode.2", "Práctica + Carrera");
            A(d, "host.mode.3", "Fin de Semana (Prác + Clasif + Carr)");
            A(d, "host.lbl_practice", "Prác(m)");
            A(d, "host.lbl_qualify", "Clas(m)");
            A(d, "host.lbl_laps", "Vueltas");
            A(d, "host.lbl_abs", "Regla ABS");
            A(d, "host.lbl_tc", "Regla TC");
            A(d, "host.assist.0", "Prohibido (0)");
            A(d, "host.assist.1", "Fábrica (1)");
            A(d, "host.assist.2", "Forzado (2)");
            A(d, "host.lbl_tyre_wear", "Desgaste(%)");
            A(d, "host.lbl_fuel_rate", "Consumo(%)");
            A(d, "host.lbl_damage", "Daños(%)");
            A(d, "host.lbl_tyres_out", "Ruedas Fuera");
            A(d, "host.chk_stability", "Estabilidad");
            A(d, "host.chk_autoclutch", "Embrague Aut.");
            A(d, "host.chk_autoshifter", "Cambio Aut.");
            A(d, "host.chk_blankets", "Calent.");
            A(d, "host.lbl_engine", "Motor del Servidor");
            A(d, "host.engine.0", "acServer Oficial (Solo Humanos)");
            A(d, "host.engine.1", "AssettoServer (Tráfico IA + CSP)");
            A(d, "host.lbl_ai_diff", "Nivel de IA");
            A(d, "host.ai_diff.0", "Novato (65 km/h)");
            A(d, "host.ai_diff.1", "Estándar (95 km/h)");
            A(d, "host.ai_diff.2", "Avanzado (125 km/h)");
            A(d, "host.ai_diff.3", "Extremo (155 km/h)");
            A(d, "host.lbl_ai_count", "Cant. IA");
            A(d, "host.ai_status_off", "Solo humanos. ¿Quieres tráfico IA? Pulsa 'Guía IA' a la derecha →");
            A(d, "host.ai_status_no_srv", "⚠ AssettoServer sin configurar! Pulsa 'Guía IA' para instalar →");
            A(d, "host.ai_status_no_csp", "⚠ Servidor listo, ¡falta CSP local! Usa el botón derecho →");
            A(d, "host.ai_status_no_trk", "⚠ Falta ruta IA (fast_lane.ai). Usa pista Base/DLC/SRP-AI");
            A(d, "host.ai_status_ready", "✔ Tráfico IA listo (Práctica infinita activada automáticamente)");
            A(d, "host.btn_ai_guide", "Guía IA / Importar en 1 Clic");
            A(d, "host.btn_start_srv", "Iniciar Servidor");
            A(d, "host.btn_stop_srv", "Detener");
            A(d, "host.btn_join_own", "Entrar a Mi Sala");
            A(d, "host.card_console", "Mi Coche y Consola del Servidor");
            A(d, "host.lbl_my_car", "Mi Coche al Entrar:");
            A(d, "host.btn_copy_ip", "Copiar mi IP LAN ({0})");
            A(d, "host.log_copied_ip", "[Info] IP LAN copiada: {0}");
            A(d, "host.log_waiting", "Esperando iniciar servidor LAN...\r\nPulsa 'Iniciar Servidor' para confirmar y transmitir en la red LAN.\r\n");
            A(d, "host.log_cleaned_procs", "[Sistema] Se cerraron {0} proceso(s) previo(s) para liberar puertos.");
            A(d, "host.log_starting", "[Sistema] Iniciando sala LAN: {0} (Puertos {1}/{2})");
            A(d, "host.log_stopped", "[Sistema] Servidor detenido.");
            A(d, "host.log_beacon_on", "[Sistema] Difusión LAN activa. IP Local: {0}");
            A(d, "host.log_tags", "[Sistema] Contenido: {0}");
            A(d, "host.log_hint_dotnet", "[Ayuda] ¡Falta ASP.NET Core Runtime 8.0! Instálalo en el Paso 2 de la Guía IA.");
            A(d, "host.log_hint_spline", "[Ayuda] El circuito no tiene línea IA (ai\\fast_lane.ai). ¡Elige otro circuito!");
            A(d, "host.log_hint_port", "[Ayuda] Puerto ocupado (10048). Reintenta o cambia los puertos.");

            A(d, "set.card_main", "Ajustes Globales del Lanzador");
            A(d, "set.lbl_ac_path", "Carpeta de Assetto Corsa (contiene acs.exe)");
            A(d, "set.btn_browse", "Examinar...");
            A(d, "set.btn_autodetect", "Autodetectar Ruta Steam");
            A(d, "set.lbl_player_name", "Nombre del Piloto");
            A(d, "set.lbl_team_name", "Equipo (Team)");
            A(d, "set.lbl_steam_guid", "Steam64 ID / GUID (Opcional)");
            A(d, "set.lbl_language", "Idioma / Language");
            A(d, "set.lbl_theme", "Tema Visual (Instantáneo)");
            A(d, "set.theme.0", "Modo Oscuro (Dark)");
            A(d, "set.theme.1", "Modo Claro (Light)");
            A(d, "set.lbl_port", "Puerto UDP/TCP por defecto");
            A(d, "set.lbl_http_port", "Puerto HTTP por defecto");
            A(d, "set.lbl_as_path", "Ruta AssettoServer.exe (Modo Tráfico IA; soporta importar ZIP)");
            A(d, "set.btn_browse_short", "Buscar");
            A(d, "set.btn_import_as", "Importar");
            A(d, "set.btn_ai_guide", "Guía IA");
            A(d, "set.chk_confirm_mod", "Pedir confirmación antes de instalar archivos MOD");
            A(d, "set.chk_confirm_host", "Pedir confirmación antes de iniciar servidor LAN");
            A(d, "set.btn_save", "Guardar Ajustes");
            A(d, "set.btn_restore", "Restaurar Valores");
            A(d, "set.btn_open_cfg", "Carpeta Config Juego");
            A(d, "set.btn_open_game", "Carpeta Raíz Juego");
            A(d, "set.card_diag", "Diagnóstico de Red y Firewall");
            A(d, "set.btn_firewall", "Permitir Puertos LAN en Firewall (Admin)");
            A(d, "set.btn_run_diag", "Actualizar Diagnóstico de Red y Archivos");
            A(d, "set.restore_confirm_msg", "¿Restaurar todos los ajustes predeterminados?\r\n(Puertos, reglas, avisos, tema e idioma del sistema; no borra archivos del juego ni MODs)");
            A(d, "set.restore_confirm_title", "Restaurar Ajustes");
            A(d, "set.restore_done_msg", "¡Ajustes predeterminados restaurados!");
            A(d, "set.restore_done_title", "Restaurado");
            A(d, "set.fbd_desc", "Selecciona la carpeta de Assetto Corsa (con acs.exe)");
            A(d, "set.detect_ok_msg", "Ruta de Assetto Corsa detectada:\r\n{0}");
            A(d, "set.detect_ok_title", "Detectado");
            A(d, "set.detect_fail_msg", "No se pudo autodetectar en Steam. Selecciónala manualmente.");
            A(d, "set.detect_fail_title", "No Encontrado");
            A(d, "set.save_ok_msg", "¡Todos los ajustes guardados!");
            A(d, "set.save_ok_title", "Guardado");
            A(d, "set.fw_ok_msg", "¡Reglas de Firewall de Windows añadidas (9600 / 8081 / 45678)!");
            A(d, "set.fw_ok_title", "Hecho");
            A(d, "set.fw_err_msg", "No se pudieron añadir las reglas de firewall:\r\n{0}");

            A(d, "diag.sec_net", "=== Interfaces de Red Local (IPv4) ===");
            A(d, "diag.sec_dpi", "=== Pantalla y Escalado DPI ===");
            A(d, "diag.dpi_line", "  DPI Ventana   : {0} DPI ({1}% · Vector Per-Monitor V2)");
            A(d, "diag.sec_files", "=== Verificación de Archivos ===");
            A(d, "diag.appid_auto", "Se creará al iniciar");
            A(d, "diag.cars_count", "  Coches        : {0}");
            A(d, "diag.tracks_count", "  Circuitos     : {0}");
            A(d, "diag.mods_count", "  MODs Usuario  : {0}");
            A(d, "diag.sec_ai", "=== Entorno Tráfico IA ===");
            A(d, "diag.as_ok", "OK (Configurado)");
            A(d, "diag.as_no", "Sin instalar");
            A(d, "diag.csp_ok", "OK (dwrite.dll presente)");
            A(d, "diag.csp_no", "Falta (Necesario p/ IA)");
            A(d, "diag.sec_tips", "=== Consejos Multijugador ===");
            A(d, "diag.tip1", "1. Misma LAN/Wi-Fi: Crea sala y aparecerá automáticamente.");
            A(d, "diag.tip2", "2. VPN Remoto: Usa Radmin VPN o ZeroTier e introduce la IP.");
            A(d, "diag.tip3", "3. ¿Sin conexión? Pulsa 'Permitir Puertos LAN en Firewall'.");
            A(d, "diag.tip4", "4. Tráfico IA: Usa 'Guía IA' para configurar en 1 clic.");

            A(d, "msg.select_car_track", "Selecciona primero un coche y circuito.");
            A(d, "msg.need_acs_msg", "No se encontró acs.exe. Configura la ruta en Ajustes.");
            A(d, "msg.need_acs_title", "Juego No Encontrado");
            A(d, "msg.steam_call_err", "Error al abrir vía Steam:\r\n{0}");
            A(d, "msg.launch_fail_title", "Error al Iniciar");
            A(d, "msg.no_orig_exe", "No se encontró AssettoCorsa.exe. Revisa la carpeta en Ajustes.");
            A(d, "msg.steam_not_running_msg", "¡Steam no está ejecutándose!\r\nAssetto Corsa requiere Steam abierto.\r\n\r\n[Sí] Intentar iniciar igual | [No] Abrir Steam primero");
            A(d, "msg.steam_not_running_title", "Steam Cerrado");
            A(d, "msg.acs_launch_err", "Error al ejecutar acs.exe:\r\n{0}");
            A(d, "msg.close_game_err", "Error al cerrar el juego:\r\n{0}");
            A(d, "msg.folder_missing", "La carpeta no existe: {0}");
            A(d, "msg.7z_missing", "7-Zip no encontrado. Solo .zip está soportado nativamente.\r\nUsa .zip o instala 7-Zip.");
            A(d, "msg.archive_unrecognized_msg", "No se detectó ningún [MOD Coche/Circuito], [AssettoServer] o [Parche CSP].\r\n\r\nDescarga assetto-server-win-x64.zip para Windows.");
            A(d, "msg.archive_unrecognized_title", "Archivo No Reconocido");
            A(d, "msg.mod_install_ok_msg", "¡Instalación completa! {0} elemento(s) instalado(s).");
            A(d, "msg.mod_install_ok_title", "Instalado");
            A(d, "msg.unsupported_archive_title", "Formato No Soportado");
            A(d, "msg.archive_err_msg", "Error al extraer o instalar:\r\n{0}");
            A(d, "msg.archive_err_title", "Fallo al Instalar");

            A(d, "ai.net_embedded", "Runtime Integrado (Self-Contained)");
            A(d, "ai.net_old", "Solo versión antigua ({0}); usa .NET 8.0");
            A(d, "ai.net_none", "Microsoft.AspNetCore.App 8.0 no detectado");
            A(d, "ai.as_confirm_msg", "Detectado [AssettoServer IA]:\r\n{0}\r\n\r\n¿Extraer en carpeta aislada y vincular?\r\n{1}");
            A(d, "ai.as_confirm_title", "AssettoServer Detectado");
            A(d, "ai.as_done_msg", "¡AssettoServer instalado y configurado!\r\n\r\nRuta: {0}\r\n\r\n1. Todos los jugadores deben instalar [CSP (dwrite.dll)].\r\n2. Si se cierra al abrir, instala .NET 8 en el Paso 2.");
            A(d, "ai.as_done_title", "AssettoServer Listo");
            A(d, "ai.csp_game_running", "acs.exe está abierto. ¡Cierra el juego antes de instalar CSP!");
            A(d, "ai.csp_game_running_title", "Cierra el Juego");
            A(d, "ai.csp_confirm_msg", "Detectado [CSP (Custom Shaders Patch)]:\r\n{0}\r\n\r\n¿Instalar dwrite.dll y extension/ en la raíz de AC?\r\n{1}");
            A(d, "ai.csp_confirm_title", "Parche CSP Detectado");
            A(d, "ai.csp_done_msg", "¡CSP instalado en Assetto Corsa!\r\nComparte este ZIP con tus amigos para que lo arrastren al lanzador.");
            A(d, "ai.csp_done_title", "CSP Instalado");
            A(d, "ai.as_wrong_os_msg", "Encontrado en Descargas:\r\n{0}\r\n\r\nEs versión Linux/macOS. ¡Descarga [assetto-server-win-x64.zip]!");
            A(d, "ai.as_wrong_os_title", "Sistema Incorrecto");
            A(d, "ai.as_found_msg", "Encontrado en Descargas/Escritorio:\r\n{0}\r\n\r\n[Sí] Instalar automáticamente (Recomendado)\r\n[No] Buscar manual\r\n[Cancelar] Volver");
            A(d, "ai.as_found_title", "AssettoServer Encontrado");
            A(d, "ai.as_ofd_auto", "Elige assetto-server-win-x64.zip (o AssettoServer.exe)");
            A(d, "ai.as_ofd_manual", "Elige AssettoServer.exe o archivo (.zip/.7z/.rar)");
            A(d, "ai.as_ofd_filter", "AssettoServer (*.zip;*.7z;*.rar;AssettoServer.exe)|*.zip;*.7z;*.rar;AssettoServer.exe|EXE (*.exe)|*.exe|Todos (*.*)|*.*");
            A(d, "ai.as_conflict_msg", "⚠ ¡Advertencia! No pongas AssettoServer en la raíz de AC (steam_api64.dll entra en conflicto).\r\nArrastra el ZIP aquí para aislarlo automáticamente.");
            A(d, "ai.as_conflict_title", "Conflicto de Carpeta");
            A(d, "ai.as_bind_ok_msg", "Ruta AssettoServer vinculada:\r\n{0}");
            A(d, "ai.as_bind_ok_title", "Vinculado");
            A(d, "ai.csp_found_msg", "CSP encontrado en Descargas:\r\n{0}\r\n\r\n[Sí] Instalar en AC automáticamente\r\n[No] Buscar manual\r\n[Cancelar] Volver");
            A(d, "ai.csp_found_title", "CSP Encontrado");
            A(d, "ai.csp_ofd_title", "Elige archivo CSP (lights-patch-*.zip) o dwrite.dll");
            A(d, "ai.csp_ofd_filter", "CSP o dwrite.dll (*.zip;*.7z;*.rar;dwrite.dll)|*.zip;*.7z;*.rar;dwrite.dll|Todos (*.*)|*.*");
            A(d, "ai.csp_incomplete_msg", "Falta la carpeta 'extension' junto a dwrite.dll. ¡Selecciona el .zip completo!");
            A(d, "ai.csp_incomplete_title", "Archivos Incompletos");
            A(d, "ai.join_need_csp_msg", "Esta sala usa [Tráfico IA] pero falta CSP (dwrite.dll).\r\n\r\n[Sí] Abrir Guía CSP (Recomendado)\r\n[No] Entrar igual\r\n[Cancelar] Volver");
            A(d, "ai.join_need_csp_title", "CSP Requerido");

            A(d, "host.need_as_msg", "Elegiste [AssettoServer (Tráfico IA)], pero no está configurado.\r\n\r\n[Sí] Abrir Asistente de Instalación\r\n[No] Buscar AssettoServer.exe");
            A(d, "host.need_as_title", "Falta Servidor IA");
            A(d, "host.no_acserver_msg", "Falta server\\acServer.exe. Verifica archivos en Steam.");
            A(d, "host.no_acserver_title", "Falta Servidor");
            A(d, "host.select_track", "Elige un circuito.");
            A(d, "host.no_spline_msg", "El circuito [{0}] no tiene ruta IA (ai\\fast_lane.ai).\r\nPulsa [No] para cambiar o [Sí] para intentar iniciar.");
            A(d, "host.no_spline_title", "Falta Ruta IA");
            A(d, "host.select_car", "Marca al menos 1 coche permitido.");
            A(d, "host.enter_pwd", "Contraseña activada: escríbela o desmarca la casilla.");
            A(d, "host.start_err_msg", "Error al iniciar servidor:\r\n{0}");

            A(d, "aiguide.title", "Asistente de Tráfico IA (AssettoServer) - Instalación en 1 Clic");
            A(d, "aiguide.banner_title", "Asistente de Tráfico IA (AssettoServer)");
            A(d, "aiguide.banner_sub", "Sigue los 3 pasos con [Buscar Descargas / Instalar] para configuración automática:");
            A(d, "aiguide.status_head", "Comprobación en vivo del entorno IA (Todo verde = Listo):");
            A(d, "aiguide.btn_refresh", "Recomprobar");
            A(d, "aiguide.chk1_ok", "✔ [Host] 1. AssettoServer: Listo ({0})");
            A(d, "aiguide.chk1_no", "✖ [Host] 1. AssettoServer: Falta (Baja win-x64.zip y usa el Paso 1)");
            A(d, "aiguide.chk2_ok", "✔ [Host] 2. Runtime .NET 8: Listo ({0})");
            A(d, "aiguide.chk2_no", "⚠ [Host] 2. Runtime .NET 8: {0} (Instala en Paso 2 si falla al abrir)");
            A(d, "aiguide.chk3_ok", "✔ [Todos] 3. CSP (dwrite.dll + extension): Instalado (Amigos también)");
            A(d, "aiguide.chk3_no", "✖ [Todos] 3. CSP (Custom Shaders Patch): Falta (Instalar en Paso 3)");
            A(d, "aiguide.chk4_none", "• [Circuito] 4. Ruta IA: Ningún circuito seleccionado aún");
            A(d, "aiguide.chk4_ok", "✔ [Circuito] 4. Ruta IA (fast_lane.ai): [{0}] soporta tráfico IA");
            A(d, "aiguide.chk4_no", "⚠ [Circuito] 4. Ruta IA: [{0}] sin línea IA — cambia a Base/DLC/SRP-AI");
            A(d, "aiguide.s1_title", "[Paso 1 · Solo Host] Descargar e Instalar AssettoServer");
            A(d, "aiguide.s1_desc", "1) Baja assetto-server-win-x64.zip (no lo pongas en la raíz de AC).\r\n2) Pulsa [2. Buscar Descargas / Instalar] para extraer y vincular automáticamente.");
            A(d, "aiguide.s1_btn_dl", "1. Descargar (win-x64.zip) ↗");
            A(d, "aiguide.s1_btn_auto", "2. Buscar Descargas / Instalar");
            A(d, "aiguide.s1_btn_pick", "Elegir exe");
            A(d, "aiguide.s1_btn_open", "Carpeta Server");
            A(d, "aiguide.s2_title", "[Paso 2 · Solo Host] Comprobar ASP.NET Core Runtime 8.0");
            A(d, "aiguide.s2_desc", "AssettoServer requiere .NET 8. Si el punto 2 está amarillo, descarga Windows [Hosting Bundle]\r\no [x64] en la web oficial de Microsoft y pulsa Recomprobar.");
            A(d, "aiguide.s2_btn_dl", "Abrir descarga .NET 8 ↗");
            A(d, "aiguide.s3_title", "[Paso 3 · Host + Todos los Amigos] Instalar CSP");
            A(d, "aiguide.s3_desc", "1) Todos necesitan CSP para el tráfico IA. Descarga lights-patch-*.zip en acstuff.club.\r\n2) Pulsa [2. Buscar Descargas / Instalar CSP] para instalarlo en la raíz de AC.");
            A(d, "aiguide.s3_btn_dl", "1. Web Oficial CSP ↗");
            A(d, "aiguide.s3_btn_auto", "2. Buscar Descargas / Instalar CSP");
            A(d, "aiguide.s3_btn_open", "Carpeta AC");
            A(d, "aiguide.s4_title", "[Paso 4 · Flujo para Crear y Unirse]");
            A(d, "aiguide.s4_desc", "1) Pulsa [Cambiar a Modo IA], elige pista con línea IA y marca coches;\r\n2) Inicia el servidor y entra. ¡Tus amigos solo necesitan CSP y los mismos MODs!");
            A(d, "aiguide.foot_tip", "Consejo: ¡También puedes soltar cualquier ZIP de MOD/CSP en la ventana principal!");
            A(d, "aiguide.btn_switch_ai", "Cambiar a Modo IA");

            A(d, "moddlg.title", "MOD Detectado - Confirmar Instalación");
            A(d, "moddlg.head", "¿Instalar archivo: {0}?");
            A(d, "moddlg.target", "Destino: {0}");
            A(d, "moddlg.col_type", "Tipo");
            A(d, "moddlg.col_name", "Nombre");
            A(d, "moddlg.col_id", "ID Carpeta");
            A(d, "moddlg.col_author", "Autor");
            A(d, "moddlg.col_status", "Estado");
            A(d, "moddlg.status_overwrite", "Sobrescribir");
            A(d, "moddlg.status_new", "Nuevo");
            A(d, "moddlg.btn_ok", "Instalar MOD");

            A(d, "srvdlg.title", "Confirmar Inicio de Servidor");
            A(d, "srvdlg.head", "¿Iniciar el servidor LAN local ahora?");
            A(d, "srvdlg.sub_ai", "Iniciará AssettoServer (Tráfico IA) y anunciará la sala:");
            A(d, "srvdlg.sub_ac", "Iniciará acServer.exe oficial y anunciará la sala:");
            A(d, "srvdlg.line_room", "Sala      : {0}");
            A(d, "srvdlg.line_ip", "IP Local  : {0}");
            A(d, "srvdlg.line_track", "Circuito  : [{0}] {1}");
            A(d, "srvdlg.line_players", "Plazas/Clv: Máx {0} jug.{1} | {2}");
            A(d, "srvdlg.line_players_ai", " + {0} coches IA");
            A(d, "srvdlg.pwd_yes", "Con Contraseña");
            A(d, "srvdlg.pwd_no", "Sin Contraseña");
            A(d, "srvdlg.line_ports", "Puertos   : UDP/TCP {0} | HTTP {1}");
            A(d, "srvdlg.line_mode_ai", "Sesión    : Práctica Libre Infinita IA");
            A(d, "srvdlg.line_mode_ac", "Sesión    : {0} (Prác {1}m / Clasif {2}m / Carrera {3} v.)");
            A(d, "srvdlg.line_rules", "Física    : Neum {0}% | Comb {1}% | Daño {2}% | Fuera {3} | Clima {4}");
            A(d, "srvdlg.line_assists", "Ayudas    : ABS({0}) / TC({1}) / Est({2}) / Embr({3}) / Camb({4}) / Cal({5})");
            A(d, "srvdlg.line_engine", "Motor     : {0}");
            A(d, "srvdlg.engine_ai", "AssettoServer Tráfico IA ({0}, {1} IA, requiere CSP)");
            A(d, "srvdlg.engine_ac", "acServer.exe Oficial (Solo Humanos)");
            A(d, "srvdlg.line_content", "Contenido : {0}");
            A(d, "srvdlg.cars_header", "Coches Permitidos ({0}):");
            A(d, "srvdlg.btn_ok", "Iniciar Servidor");

            return d;
        }

        private static Dictionary<string, string> BuildFr()
        {
            Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.Ordinal);
            A(d, "app.title", "Lanceur Steam & LAN Assetto Corsa v{0}");
            A(d, "app.sidebar_sub", "AC LAN Launcher v{0}");
            A(d, "nav.home", "  Accueil · Solo");
            A(d, "nav.mods", "  Gestionnaire de MODs");
            A(d, "nav.lan", "  Multijoueur LAN (Rejoindre/Créer)");
            A(d, "nav.settings", "  Paramètres du Lanceur");
            A(d, "side.launch_steam", "Lancer via Steam");
            A(d, "side.launch_orig", "Lanceur AC Officiel");
            A(d, "side.drag_hint", "Glissez des archives MOD / AI / CSP ici");
            A(d, "status.detecting", "Détection du jeu...");
            A(d, "status.detected", "● Assetto Corsa Détecté (Steam)");
            A(d, "status.not_found", "● Dossier du jeu introuvable. Définissez-le dans Paramètres.");
            A(d, "top.ip_banner", "IP LAN Locale : {0}");

            A(d, "origin.base", "Base");
            A(d, "origin.dlc", "DLC");
            A(d, "origin.mod", "MOD");
            A(d, "origin.filter_all", "Toutes origines");
            A(d, "origin.filter_base", "Jeu de base");
            A(d, "origin.filter_dlc", "DLC Officiels");
            A(d, "origin.filter_mod", "MODs Utilisateur");
            A(d, "legend.prefix", "Légende :");
            A(d, "legend.base", "Base");
            A(d, "legend.dlc", "DLC Officiel");
            A(d, "legend.mod", "MOD Perso");
            A(d, "car.missing_local", "{0} (Non installé)");

            A(d, "common.not_configured", "Non configuré");
            A(d, "common.available", "Disponible");
            A(d, "common.not_found", "Introuvable");
            A(d, "common.tip", "Information");
            A(d, "common.error", "Erreur");
            A(d, "common.warning", "Avertissement");
            A(d, "common.cancel", "Annuler");
            A(d, "common.close", "Fermer");
            A(d, "common.unknown", "Inconnu");
            A(d, "common.yes", "Oui");
            A(d, "common.no", "Non");
            A(d, "common.on", "Activé");
            A(d, "common.off", "Désactivé");
            A(d, "common.ok_status", "OK");
            A(d, "common.missing", "Manquant");

            A(d, "btn.game_running_close", "Jeu lancé (Cliquer pour fermer)");
            A(d, "btn.game_running_short", "Lancé (Cliquer p/ fermer)");

            A(d, "home.card_drive", "Voiture, Circuit et Session");
            A(d, "home.lbl_car", "Choisir la Voiture");
            A(d, "home.lbl_skin", "Livrée (Skin)");
            A(d, "home.lbl_track", "Choisir le Circuit / Tracé");
            A(d, "home.lbl_mode", "Mode de Session");
            A(d, "home.mode.0", "Tour Chrono (Hotlap)");
            A(d, "home.mode.1", "Essais Libres (Practice)");
            A(d, "home.mode.2", "Course Sprint");
            A(d, "home.mode.3", "Course (Race)");
            A(d, "home.mode.4", "Week-end Complet (Essais + Qualifs + Course)");
            A(d, "home.lbl_practice_min", "Essais (min)");
            A(d, "home.lbl_qualify_min", "Qualifs (min)");
            A(d, "home.lbl_race_laps", "Tours");
            A(d, "home.lbl_ai_count", "Adversaires IA");
            A(d, "home.lbl_ai_level", "Niveau IA (%)");
            A(d, "home.lbl_weather", "Météo");
            A(d, "home.weather.0", "3_clear (Dégagé)");
            A(d, "home.weather.1", "4_mid_clear (Peu nuageux)");
            A(d, "home.weather.2", "5_light_clouds (Éclaircies)");
            A(d, "home.weather.3", "6_mid_clouds (Nuageux)");
            A(d, "home.weather.4", "7_heavy_clouds (Couvert)");
            A(d, "home.lbl_time", "Heure");
            A(d, "home.time.0", "09:30 (Matin)");
            A(d, "home.time.1", "13:00 (Midi)");
            A(d, "home.time.2", "16:30 (Après-midi)");
            A(d, "home.time.3", "17:45 (Crépuscule)");
            A(d, "home.btn_start", "Lancer Partie Solo (acs.exe)");
            A(d, "home.card_rules", "Difficulté, Aides et Réalisme");
            A(d, "home.lbl_abs", "Freinage ABS");
            A(d, "home.lbl_tc", "Contrôle de Traction (TC)");
            A(d, "home.assist.0", "Désactivé (Off)");
            A(d, "home.assist.1", "Usine (Factory)");
            A(d, "home.assist.2", "Forcé (On)");
            A(d, "home.lbl_tyre_wear", "Usure Pneus (%) [0=Off]");
            A(d, "home.lbl_fuel_rate", "Conso Carburant (%) [0=Off]");
            A(d, "home.lbl_damage", "Dégâts (%) [0=Off]");
            A(d, "home.lbl_tyres_out", "Roues hors-piste tolérées");
            A(d, "home.chk_penalties", "Activer les pénalités de coupe de piste");
            A(d, "home.chk_stability", "Activer le contrôle de stabilité");
            A(d, "home.chk_autoclutch", "Activer l'embrayage automatique");
            A(d, "home.chk_autoshifter", "Activer la boîte automatique");
            A(d, "home.chk_blankets", "Activer les couvertures chauffantes");
            A(d, "home.lbl_presets", "Préréglages rapides :");
            A(d, "home.btn_preset_gamer", "Débutant");
            A(d, "home.btn_preset_balanced", "Standard");
            A(d, "home.btn_preset_pro", "Hardcore Pro");
            A(d, "home.btn_rescan", "Rescanner Voitures & Circuits");
            A(d, "home.rescan_done_msg", "Scan terminé : {0} voitures et {1} tracés trouvés.");
            A(d, "home.rescan_done_title", "Scan Terminé");
            A(d, "home.card_stats", "Statistiques de la Bibliothèque");
            A(d, "home.stats_text", "Chemin : {0}    |    Serveur (acServer.exe) : {1}\r\nVoitures : {2} (Base {3} / DLC {4} / MOD {5})    |    Circuits : {6} tracés (Base {7} / DLC {8} / MOD {9})");

            A(d, "mods.card_list", "MODs Utilisateur Installés (Installer, Exporter, Supprimer)");
            A(d, "mods.drop_banner", "Glissez des archives MOD / AssettoServer / CSP (.zip/.7z/.rar) ici ou cliquez");
            A(d, "mods.filter.0", "Tous MODs");
            A(d, "mods.filter.1", "Voitures");
            A(d, "mods.filter.2", "Circuits");
            A(d, "mods.btn_export", "Exporter ZIP");
            A(d, "mods.btn_open_folder", "Ouvrir Dossier");
            A(d, "mods.btn_delete", "Supprimer");
            A(d, "mods.col_type", "Type");
            A(d, "mods.col_name", "Nom du MOD");
            A(d, "mods.col_id", "ID Dossier");
            A(d, "mods.col_author", "Auteur");
            A(d, "mods.type_car", "MOD Voiture");
            A(d, "mods.type_track", "MOD Circuit");
            A(d, "mods.type_car_patch", "Patch/Skin Voiture");
            A(d, "mods.type_track_patch", "Patch Circuit");
            A(d, "mods.author_patch", "Pack Patch");
            A(d, "mods.author_unknown", "Inconnu");
            A(d, "mods.count_initial", "0 MOD détecté (Protection : jeu de base et DLC sont protégés)");
            A(d, "mods.count_fmt", "{0} MODs ({1} affichés) | Ctrl/Shift pour sélectionner et exporter en ZIP");
            A(d, "mods.card_sites", "Sites Populaires de MODs AC");
            A(d, "mods.site.0.title", "Overtake.gg (RaceDepartment)");
            A(d, "mods.site.0.desc", "Plus grande communauté AC : voitures, circuits, skins et apps");
            A(d, "mods.site.1.title", "Assetto World");
            A(d, "mods.site.1.desc", "Téléchargements rapides sans inscription de voitures et circuits");
            A(d, "mods.site.2.title", "Vosán (Drift)");
            A(d, "mods.site.2.desc", "Packs de drift, touge et circuits dédiés au drift");
            A(d, "mods.site.3.title", "Shutoko Revival Project (SRP)");
            A(d, "mods.site.3.desc", "Autoroute de Tokyo pour multijoueur et trafic IA");
            A(d, "mods.site.4.title", "Race Sim Studio (RSS)");
            A(d, "mods.site.4.desc", "MODs studio F1, GT3 et monoplaces haute précision");
            A(d, "mods.site.5.title", "VRC Modding Team");
            A(d, "mods.site.5.desc", "MODs d'endurance, prototypes et formules classiques");
            A(d, "mods.site.6.title", "Assetto Corsa Club");
            A(d, "mods.site.6.desc", "Sélection classique de voitures et circuits gratuits");
            A(d, "mods.open_browser_err", "Impossible d'ouvrir le navigateur :\r\n{0}");
            A(d, "mods.ofd_title", "Choisir une archive MOD Assetto Corsa");
            A(d, "mods.ofd_filter", "Archives MOD (*.zip;*.7z;*.rar)|*.zip;*.7z;*.rar|Archives ZIP (*.zip)|*.zip");
            A(d, "mods.export_none", "Sélectionnez au moins 1 MOD dans la liste (Ctrl/Shift).");
            A(d, "mods.export_dir_missing", "Le dossier du MOD n'existe plus. Actualisez la liste.");
            A(d, "mods.export_sfd_title", "Exporter les MODs en ZIP (à partager avec vos amis)");
            A(d, "mods.export_sfd_filter", "Archive ZIP (*.zip)|*.zip");
            A(d, "mods.export_ok_msg", "{0} MOD(s) exporté(s) vers :\r\n{1}\r\n\r\nVos amis n'ont qu'à glisser ce ZIP dans le lanceur !\r\nOuvrir le dossier ?");
            A(d, "mods.export_ok_title", "Export Réussi");
            A(d, "mods.export_err_msg", "Échec de l'export ZIP :\r\n{0}");
            A(d, "mods.export_err_title", "Échec Export");
            A(d, "mods.open_none", "Sélectionnez d'abord un MOD.");
            A(d, "mods.del_none", "Sélectionnez d'abord le MOD à supprimer.");
            A(d, "mods.del_confirm_msg", "Supprimer définitivement ce MOD ?\r\n\r\nType : {0}\r\nNom : {1}\r\nChemin : {2}");
            A(d, "mods.del_confirm_title", "Confirmer Suppression");
            A(d, "mods.del_done_msg", "MOD supprimé : {0}");
            A(d, "mods.del_done_title", "Supprimé");
            A(d, "mods.del_err_msg", "Échec suppression (fermez le jeu d'abord) :\r\n{0}");
            A(d, "mods.del_err_title", "Échec Suppression");

            A(d, "lan.tab_join", "  Rejoindre Salon LAN  ");
            A(d, "lan.tab_host", "  Héberger Salon LAN (Serveur)  ");
            A(d, "join.card_list", "Salons LAN Détectés (Affiche les MOD / DLC requis)");
            A(d, "join.btn_refresh", "Actualiser");
            A(d, "join.btn_refreshing", "Recherche...");
            A(d, "join.col_room", "Nom du Salon");
            A(d, "join.col_ip", "IP Hôte");
            A(d, "join.col_port", "Port");
            A(d, "join.col_track", "Circuit");
            A(d, "join.col_tags", "MOD / DLC Requis");
            A(d, "join.col_cars", "IDs Voitures");
            A(d, "join.col_pwd", "Mdp");
            A(d, "join.card_direct", "Rejoindre / Connexion Directe (LAN / Radmin VPN / ZeroTier)");
            A(d, "join.chk_autoshifter", "Activer boîte auto en rejoignant");
            A(d, "join.lbl_ip", "Adresse IP Hôte");
            A(d, "join.lbl_port", "Port Jeu");
            A(d, "join.lbl_http_port", "Port HTTP");
            A(d, "join.btn_probe", "Tester Salon (HTTP)");
            A(d, "join.lbl_pwd", "Mot de passe (optionnel)");
            A(d, "join.lbl_car", "Choisir Voiture (badges Base / DLC / MOD)");
            A(d, "join.btn_join", "Rejoindre Directement (acs.exe)");
            A(d, "join.detail_default", "Astuce : Cliquez sur un salon ci-dessus ou entrez l'IP puis 'Tester Salon (HTTP)'.\r\nPour les salons [Trafic IA], installez simplement CSP via le bouton à droite !");
            A(d, "join.btn_ai_guide", "Guide Salon IA : Installer CSP");
            A(d, "join.searching_detail", "Recherche des salons LAN en cours...");
            A(d, "join.refresh_found", "Terminé ! {0} salon(s) LAN trouvé(s). Sélectionnez-en un ci-dessus.");
            A(d, "join.refresh_none", "Aucun salon détecté. Vérifiez le pare-feu ou testez l'IP.");
            A(d, "join.selected_fmt", "Salon : {0} | Circuit : {1} | Max : {2}\r\nContenu : {3}");
            A(d, "join.probe_enter_ip", "Veuillez entrer l'IP de l'hôte.");
            A(d, "join.probe_unknown_room", "Salon Inconnu");
            A(d, "join.probe_ok_fmt", "Succès ! Salon : {0} | Circuit : {1} | Joueurs : {2}/{3}\r\nContenu : {4}");
            A(d, "join.probe_fail_detail", "Échec : impossible de joindre {0}:{1}");
            A(d, "join.probe_fail_msg", "Impossible d'interroger le salon :\r\n{0}");
            A(d, "join.probe_fail_title", "Échec Test");
            A(d, "join.select_car", "Veuillez choisir une voiture.");
            A(d, "join.missing_car_msg", "Voiture '{0}' non installée localement. Continuer quand même ?");
            A(d, "join.missing_car_title", "Voiture Manquante");
            A(d, "join.unreachable_msg", "Impossible de joindre http://{0}:{1}/INFO.\r\nVérifiez :\r\n1. Le serveur est lancé\r\n2. Le pare-feu autorise les ports\r\n3. L'IP est exacte\r\n\r\nTenter quand même ?");
            A(d, "join.unreachable_title", "Serveur Injoignable");
            A(d, "room.base_only", "Jeu de Base Uniquement");
            A(d, "room.tag_track_prefix", "Piste :");
            A(d, "room.tag_ai_prefix", "[Trafic IA·CSP] ");

            A(d, "host.card_room", "Infos Salon, Circuit & Voitures Autorisées");
            A(d, "host.lbl_room_name", "Nom du Salon");
            A(d, "host.default_room_name", "Salon AC LAN de {0}");
            A(d, "host.lbl_max_clients", "Joueurs Max");
            A(d, "host.chk_use_pwd", "Mot de passe");
            A(d, "host.chk_show_pwd", "Afficher");
            A(d, "host.lbl_track", "Choisir Circuit / Tracé");
            A(d, "host.lbl_port", "Port UDP/TCP");
            A(d, "host.lbl_http_port", "Port HTTP");
            A(d, "host.lbl_weather", "Météo");
            A(d, "host.lbl_time", "Heure");
            A(d, "host.lbl_cars", "Voitures Autorisées (cliquer pour cocher, filtrer)");
            A(d, "host.mod_warn_has", "Sélection : {0} voiture(s) | ⚠ Contient des MODs requis pour vos amis");
            A(d, "host.mod_warn_clean", "Sélection : {0} voiture(s) | Contenu Officiel / DLC uniquement");
            A(d, "host.card_rules", "Sessions, Trafic IA & Règles Physiques");
            A(d, "host.lbl_mode", "Mode de Session");
            A(d, "host.mode.0", "Essais Libres Uniquement");
            A(d, "host.mode.1", "Course Sprint");
            A(d, "host.mode.2", "Essais + Course");
            A(d, "host.mode.3", "Week-end Complet (Ess + Qual + Crs)");
            A(d, "host.lbl_practice", "Essais(m)");
            A(d, "host.lbl_qualify", "Qualif(m)");
            A(d, "host.lbl_laps", "Tours");
            A(d, "host.lbl_abs", "Règle ABS");
            A(d, "host.lbl_tc", "Règle TC");
            A(d, "host.assist.0", "Interdit (0)");
            A(d, "host.assist.1", "Usine (1)");
            A(d, "host.assist.2", "Forcé (2)");
            A(d, "host.lbl_tyre_wear", "Usure(%)");
            A(d, "host.lbl_fuel_rate", "Carburant(%)");
            A(d, "host.lbl_damage", "Dégâts(%)");
            A(d, "host.lbl_tyres_out", "Roues Hors");
            A(d, "host.chk_stability", "Stabilité");
            A(d, "host.chk_autoclutch", "Emb. Auto");
            A(d, "host.chk_autoshifter", "Boîte Auto");
            A(d, "host.chk_blankets", "Chauff.");
            A(d, "host.lbl_engine", "Moteur Serveur");
            A(d, "host.engine.0", "acServer Officiel (Humains)");
            A(d, "host.engine.1", "AssettoServer (Trafic IA + CSP)");
            A(d, "host.lbl_ai_diff", "Niveau IA");
            A(d, "host.ai_diff.0", "Débutant (65 km/h)");
            A(d, "host.ai_diff.1", "Standard (95 km/h)");
            A(d, "host.ai_diff.2", "Avancé (125 km/h)");
            A(d, "host.ai_diff.3", "Extrême (155 km/h)");
            A(d, "host.lbl_ai_count", "Nb IA");
            A(d, "host.ai_status_off", "Humains seuls. Trafic IA ? Cliquez sur 'Guide IA' à droite →");
            A(d, "host.ai_status_no_srv", "⚠ AssettoServer non lié ! Utilisez 'Guide IA' pour installer →");
            A(d, "host.ai_status_no_csp", "⚠ Serveur prêt mais CSP manque ! Bouton à droite →");
            A(d, "host.ai_status_no_trk", "⚠ Circuit sans ligne IA (fast_lane.ai). Choisissez Base/DLC/SRP-AI");
            A(d, "host.ai_status_ready", "✔ Trafic IA prêt (Essais infinis activés automatiquement)");
            A(d, "host.btn_ai_guide", "Guide IA / Import 1-Clic");
            A(d, "host.btn_start_srv", "Démarrer Serveur");
            A(d, "host.btn_stop_srv", "Arrêter");
            A(d, "host.btn_join_own", "Rejoindre Hôte");
            A(d, "host.card_console", "Voiture Hôte & Console Serveur");
            A(d, "host.lbl_my_car", "Ma Voiture en Jeu :");
            A(d, "host.btn_copy_ip", "Copier mon IP LAN ({0})");
            A(d, "host.log_copied_ip", "[Info] IP LAN copiée : {0}");
            A(d, "host.log_waiting", "En attente du serveur LAN...\r\nCliquez sur 'Démarrer Serveur' pour lancer et diffuser sur le LAN.\r\n");
            A(d, "host.log_cleaned_procs", "[Système] {0} ancien(s) processus serveur fermé(s).");
            A(d, "host.log_starting", "[Système] Démarrage salon : {0} (Ports {1}/{2})");
            A(d, "host.log_stopped", "[Système] Serveur arrêté.");
            A(d, "host.log_beacon_on", "[Système] Diffusion LAN active. IP : {0}");
            A(d, "host.log_tags", "[Système] Contenu : {0}");
            A(d, "host.log_hint_dotnet", "[Aide] ASP.NET Core Runtime 8.0 manquant ! Voir Étape 2 du Guide IA.");
            A(d, "host.log_hint_spline", "[Aide] Ligne IA (ai\\fast_lane.ai) absente sur ce circuit !");
            A(d, "host.log_hint_port", "[Aide] Port déjà utilisé (10048). Réessayez ou changez les ports.");

            A(d, "set.card_main", "Paramètres Globaux du Lanceur");
            A(d, "set.lbl_ac_path", "Dossier Assetto Corsa (contenant acs.exe)");
            A(d, "set.btn_browse", "Parcourir...");
            A(d, "set.btn_autodetect", "Détecter le Chemin Steam");
            A(d, "set.lbl_player_name", "Nom du Pilote (Driver)");
            A(d, "set.lbl_team_name", "Nom d'Équipe (Team)");
            A(d, "set.lbl_steam_guid", "Steam64 ID / GUID (Optionnel)");
            A(d, "set.lbl_language", "Langue / Language");
            A(d, "set.lbl_theme", "Thème Visuel (Instantané)");
            A(d, "set.theme.0", "Mode Sombre (Dark)");
            A(d, "set.theme.1", "Mode Clair (Light)");
            A(d, "set.lbl_port", "Port UDP/TCP par défaut");
            A(d, "set.lbl_http_port", "Port HTTP par défaut");
            A(d, "set.lbl_as_path", "Chemin AssettoServer.exe (Mode Trafic IA · Import ZIP)");
            A(d, "set.btn_browse_short", "Ouvrir");
            A(d, "set.btn_import_as", "Importer");
            A(d, "set.btn_ai_guide", "Guide IA");
            A(d, "set.chk_confirm_mod", "Confirmer avant d'installer des archives MOD");
            A(d, "set.chk_confirm_host", "Confirmer avant de démarrer le serveur LAN");
            A(d, "set.btn_save", "Enregistrer Tout");
            A(d, "set.btn_restore", "Réinitialiser Défauts");
            A(d, "set.btn_open_cfg", "Dossier Config Jeu");
            A(d, "set.btn_open_game", "Dossier Racine Jeu");
            A(d, "set.card_diag", "Diagnostic Réseau & Pare-feu");
            A(d, "set.btn_firewall", "Autoriser Ports LAN (Admin)");
            A(d, "set.btn_run_diag", "Actualiser Diagnostic Réseau/Fichiers");
            A(d, "set.restore_confirm_msg", "Réinitialiser tous les paramètres par défaut ?\r\n(Ports, règles, confirmations, thème et langue système ; aucun jeu/MOD ne sera supprimé)");
            A(d, "set.restore_confirm_title", "Réinitialiser");
            A(d, "set.restore_done_msg", "Paramètres par défaut restaurés !");
            A(d, "set.restore_done_title", "Terminé");
            A(d, "set.fbd_desc", "Choisir le dossier d'installation Assetto Corsa (acs.exe)");
            A(d, "set.detect_ok_msg", "Chemin trouvé :\r\n{0}");
            A(d, "set.detect_ok_title", "Trouvé");
            A(d, "set.detect_fail_msg", "Détection Steam impossible. Choisissez le dossier manuellement.");
            A(d, "set.detect_fail_title", "Introuvable");
            A(d, "set.save_ok_msg", "Paramètres enregistrés !");
            A(d, "set.save_ok_title", "Enregistré");
            A(d, "set.fw_ok_msg", "Règles du pare-feu Windows ajoutées (9600 / 8081 / 45678) !");
            A(d, "set.fw_ok_title", "Terminé");
            A(d, "set.fw_err_msg", "Échec ajout pare-feu :\r\n{0}");

            A(d, "diag.sec_net", "=== Interfaces Réseau (IPv4) ===");
            A(d, "diag.sec_dpi", "=== Écran & Mise à l'échelle DPI ===");
            A(d, "diag.dpi_line", "  DPI Fenêtre   : {0} DPI ({1}% · Vecteur Per-Monitor V2)");
            A(d, "diag.sec_files", "=== Fichiers du Jeu ===");
            A(d, "diag.appid_auto", "Créé au lancement");
            A(d, "diag.cars_count", "  Voitures      : {0}");
            A(d, "diag.tracks_count", "  Circuits      : {0}");
            A(d, "diag.mods_count", "  MODs Perso    : {0}");
            A(d, "diag.sec_ai", "=== Environnement Trafic IA ===");
            A(d, "diag.as_ok", "OK (Configuré)");
            A(d, "diag.as_no", "Non installé");
            A(d, "diag.csp_ok", "OK (dwrite.dll présent)");
            A(d, "diag.csp_no", "Absent (Requis p/ IA)");
            A(d, "diag.sec_tips", "=== Astuces Multijoueur ===");
            A(d, "diag.tip1", "1. Même LAN/Wi-Fi : Créez un salon, vos amis le verront auto.");
            A(d, "diag.tip2", "2. VPN Distant : Utilisez Radmin VPN ou ZeroTier puis Testez l'IP.");
            A(d, "diag.tip3", "3. Bloqué ? Cliquez sur 'Autoriser Ports LAN' ci-dessus.");
            A(d, "diag.tip4", "4. Trafic IA : Utilisez 'Guide IA' pour configurer en 1 clic.");

            A(d, "msg.select_car_track", "Sélectionnez d'abord une voiture et un circuit.");
            A(d, "msg.need_acs_msg", "acs.exe introuvable. Réglez le dossier dans Paramètres.");
            A(d, "msg.need_acs_title", "Jeu Introuvable");
            A(d, "msg.steam_call_err", "Échec du lancement Steam :\r\n{0}");
            A(d, "msg.launch_fail_title", "Échec Lancement");
            A(d, "msg.no_orig_exe", "AssettoCorsa.exe introuvable. Vérifiez le dossier.");
            A(d, "msg.steam_not_running_msg", "Steam n'est pas lancé !\r\nAssetto Corsa requiert Steam en arrière-plan.\r\n\r\n[Oui] Tenter quand même | [Non] Ouvrir Steam");
            A(d, "msg.steam_not_running_title", "Steam Arrêté");
            A(d, "msg.acs_launch_err", "Échec acs.exe :\r\n{0}");
            A(d, "msg.close_game_err", "Erreur fermeture du jeu :\r\n{0}");
            A(d, "msg.folder_missing", "Dossier inexistant : {0}");
            A(d, "msg.7z_missing", "7-Zip absent. Seul .zip est supporté nativement.");
            A(d, "msg.archive_unrecognized_msg", "Aucun [MOD], [AssettoServer] ou [CSP] reconnu.\r\nTéléchargez assetto-server-win-x64.zip pour Windows.");
            A(d, "msg.archive_unrecognized_title", "Archive Inconnue");
            A(d, "msg.mod_install_ok_msg", "Installation terminée ! {0} élément(s) installé(s).");
            A(d, "msg.mod_install_ok_title", "Installé");
            A(d, "msg.unsupported_archive_title", "Format Non Supporté");
            A(d, "msg.archive_err_msg", "Erreur d'extraction :\r\n{0}");
            A(d, "msg.archive_err_title", "Échec Installation");

            A(d, "ai.net_embedded", "Runtime Intégré (Self-Contained)");
            A(d, "ai.net_old", "Ancienne version ({0}) ; .NET 8.0 requis");
            A(d, "ai.net_none", "Microsoft.AspNetCore.App 8.0 absent");
            A(d, "ai.as_confirm_msg", "[AssettoServer IA] détecté :\r\n{0}\r\n\r\nExtraire dans un dossier isolé et lier ?\r\n{1}");
            A(d, "ai.as_confirm_title", "AssettoServer Détecté");
            A(d, "ai.as_done_msg", "AssettoServer installé !\r\n\r\nChemin : {0}\r\n1. Tous les joueurs doivent avoir [CSP].\r\n2. Installez .NET 8 (Étape 2) si le serveur quitte.");
            A(d, "ai.as_done_title", "AssettoServer Prêt");
            A(d, "ai.csp_game_running", "acs.exe est ouvert. Fermez le jeu avant d'installer CSP !");
            A(d, "ai.csp_game_running_title", "Fermer le Jeu");
            A(d, "ai.csp_confirm_msg", "[CSP (Custom Shaders Patch)] détecté :\r\n{0}\r\n\r\nInstaller dwrite.dll + extension dans AC ?\r\n{1}");
            A(d, "ai.csp_confirm_title", "CSP Détecté");
            A(d, "ai.csp_done_msg", "CSP installé ! Partagez ce ZIP avec vos amis.");
            A(d, "ai.csp_done_title", "CSP Installé");
            A(d, "ai.as_wrong_os_msg", "Trouvé dans Téléchargements :\r\n{0}\r\n\r\nVersion Linux/macOS ! Téléchargez [assetto-server-win-x64.zip].");
            A(d, "ai.as_wrong_os_title", "Mauvais OS");
            A(d, "ai.as_found_msg", "Trouvé :\r\n{0}\r\n\r\n[Oui] Installer auto (Recommandé)\r\n[Non] Parcourir\r\n[Annuler] Retour");
            A(d, "ai.as_found_title", "AssettoServer Trouvé");
            A(d, "ai.as_ofd_auto", "Choisir assetto-server-win-x64.zip (ou AssettoServer.exe)");
            A(d, "ai.as_ofd_manual", "Choisir AssettoServer.exe ou archive (.zip/.7z/.rar)");
            A(d, "ai.as_ofd_filter", "AssettoServer (*.zip;*.7z;*.rar;AssettoServer.exe)|*.zip;*.7z;*.rar;AssettoServer.exe|EXE (*.exe)|*.exe|Tous (*.*)|*.*");
            A(d, "ai.as_conflict_msg", "⚠ Ne placez pas AssettoServer dans le dossier AC ! Glissez le ZIP ici pour l'isoler.");
            A(d, "ai.as_conflict_title", "Conflit de Dossier");
            A(d, "ai.as_bind_ok_msg", "Chemin AssettoServer lié :\r\n{0}");
            A(d, "ai.as_bind_ok_title", "Lié");
            A(d, "ai.csp_found_msg", "CSP trouvé :\r\n{0}\r\n\r\n[Oui] Installer dans AC\r\n[Non] Parcourir\r\n[Annuler] Retour");
            A(d, "ai.csp_found_title", "CSP Trouvé");
            A(d, "ai.csp_ofd_title", "Choisir archive CSP (lights-patch-*.zip) ou dwrite.dll");
            A(d, "ai.csp_ofd_filter", "CSP ou dwrite.dll (*.zip;*.7z;*.rar;dwrite.dll)|*.zip;*.7z;*.rar;dwrite.dll|Tous (*.*)|*.*");
            A(d, "ai.csp_incomplete_msg", "Dossier 'extension' manquant près de dwrite.dll. Choisissez le ZIP complet !");
            A(d, "ai.csp_incomplete_title", "Incomplet");
            A(d, "ai.join_need_csp_msg", "Ce salon utilise [Trafic IA] mais CSP (dwrite.dll) est absent !\r\n\r\n[Oui] Ouvrir Guide CSP\r\n[Non] Rejoindre quand même\r\n[Annuler] Retour");
            A(d, "ai.join_need_csp_title", "CSP Requis");

            A(d, "host.need_as_msg", "[AssettoServer (Trafic IA)] sélectionné mais non configuré.\r\n\r\n[Oui] Assistant d'installation\r\n[Non] Parcourir AssettoServer.exe");
            A(d, "host.need_as_title", "Serveur IA Non Configuré");
            A(d, "host.no_acserver_msg", "server\\acServer.exe introuvable. Vérifiez les fichiers Steam.");
            A(d, "host.no_acserver_title", "Serveur Absent");
            A(d, "host.select_track", "Veuillez choisir un circuit.");
            A(d, "host.no_spline_msg", "Le circuit [{0}] n'a pas de ligne IA (ai\\fast_lane.ai).\r\n[Non] pour changer, [Oui] pour tenter quand même.");
            A(d, "host.no_spline_title", "Ligne IA Absente");
            A(d, "host.select_car", "Cochez au moins 1 voiture.");
            A(d, "host.enter_pwd", "Mot de passe coché : saisissez-le ou décochez.");
            A(d, "host.start_err_msg", "Échec démarrage serveur :\r\n{0}");

            A(d, "aiguide.title", "Assistant Trafic IA (AssettoServer) - Installation 1-Clic");
            A(d, "aiguide.banner_title", "Assistant Trafic IA (AssettoServer)");
            A(d, "aiguide.banner_sub", "Suivez les 3 étapes avec [Scanner / Installer] pour tout configurer automatiquement :");
            A(d, "aiguide.status_head", "Vérification en direct de l'environnement IA (Tout vert = Prêt) :");
            A(d, "aiguide.btn_refresh", "Revérifier");
            A(d, "aiguide.chk1_ok", "✔ [Hôte] 1. AssettoServer : Prêt ({0})");
            A(d, "aiguide.chk1_no", "✖ [Hôte] 1. AssettoServer : Absent (Téléchargez win-x64.zip puis Étape 1)");
            A(d, "aiguide.chk2_ok", "✔ [Hôte] 2. Runtime .NET 8 : Prêt ({0})");
            A(d, "aiguide.chk2_no", "⚠ [Hôte] 2. Runtime .NET 8 : {0} (Installez à l'Étape 2 si crash)");
            A(d, "aiguide.chk3_ok", "✔ [Tous] 3. CSP (dwrite.dll + extension) : Installé (Requis chez tous)");
            A(d, "aiguide.chk3_no", "✖ [Tous] 3. CSP (Custom Shaders Patch) : Absent (Installer à l'Étape 3)");
            A(d, "aiguide.chk4_none", "• [Circuit] 4. Ligne IA : Aucun circuit sélectionné dans Hôte");
            A(d, "aiguide.chk4_ok", "✔ [Circuit] 4. Ligne IA (fast_lane.ai) : [{0}] compatible IA");
            A(d, "aiguide.chk4_no", "⚠ [Circuit] 4. Ligne IA : [{0}] sans ligne IA — prenez Base/DLC/SRP-AI");
            A(d, "aiguide.s1_title", "[Étape 1 · Hôte seul] Installer AssettoServer");
            A(d, "aiguide.s1_desc", "1) Téléchargez assetto-server-win-x64.zip (hors du dossier AC).\r\n2) Cliquez sur [2. Scanner / Installer] pour extraire et lier automatiquement.");
            A(d, "aiguide.s1_btn_dl", "1. Télécharger (win-x64.zip) ↗");
            A(d, "aiguide.s1_btn_auto", "2. Scanner / Installer 1-Clic");
            A(d, "aiguide.s1_btn_pick", "Choisir exe");
            A(d, "aiguide.s1_btn_open", "Dossier Serveur");
            A(d, "aiguide.s2_title", "[Étape 2 · Hôte seul] Vérifier ASP.NET Core Runtime 8.0");
            A(d, "aiguide.s2_desc", "AssettoServer requiert .NET 8. Si le point 2 est jaune, installez Windows [Hosting Bundle]\r\nou [x64] depuis Microsoft puis cliquez sur Revérifier.");
            A(d, "aiguide.s2_btn_dl", "Télécharger .NET 8 ↗");
            A(d, "aiguide.s3_title", "[Étape 3 · Hôte + Amis] Installer Custom Shaders Patch (CSP)");
            A(d, "aiguide.s3_desc", "1) Tous les joueurs ont besoin de CSP ! Téléchargez lights-patch-*.zip sur acstuff.club.\r\n2) Cliquez sur [2. Scanner / Installer CSP] pour l'installer dans AC.");
            A(d, "aiguide.s3_btn_dl", "1. Site Officiel CSP ↗");
            A(d, "aiguide.s3_btn_auto", "2. Scanner / Installer CSP 1-Clic");
            A(d, "aiguide.s3_btn_open", "Dossier AC");
            A(d, "aiguide.s4_title", "[Étape 4 · Héberger & Rejoindre]");
            A(d, "aiguide.s4_desc", "1) Cliquez [Passer en Mode IA], choisissez circuit avec ligne IA et voitures ;\r\n2) Démarrez le serveur et rejoignez. Vos amis installent CSP + mêmes MODs !");
            A(d, "aiguide.foot_tip", "Astuce : Glissez n'importe quel ZIP MOD/CSP sur la fenêtre principale !");
            A(d, "aiguide.btn_switch_ai", "Passer en Mode IA");

            A(d, "moddlg.title", "MOD Détecté - Confirmer Installation");
            A(d, "moddlg.head", "Installer l'archive : {0} ?");
            A(d, "moddlg.target", "Destination : {0}");
            A(d, "moddlg.col_type", "Type");
            A(d, "moddlg.col_name", "Nom");
            A(d, "moddlg.col_id", "ID Dossier");
            A(d, "moddlg.col_author", "Auteur");
            A(d, "moddlg.col_status", "Statut");
            A(d, "moddlg.status_overwrite", "Écraser");
            A(d, "moddlg.status_new", "Nouveau");
            A(d, "moddlg.btn_ok", "Installer MOD");

            A(d, "srvdlg.title", "Confirmer Démarrage Serveur");
            A(d, "srvdlg.head", "Démarrer le serveur LAN local maintenant ?");
            A(d, "srvdlg.sub_ai", "Démarrera AssettoServer (Trafic IA) et diffusera sur le LAN :");
            A(d, "srvdlg.sub_ac", "Démarrera acServer.exe officiel et diffusera sur le LAN :");
            A(d, "srvdlg.line_room", "Salon     : {0}");
            A(d, "srvdlg.line_ip", "IP Locale : {0}");
            A(d, "srvdlg.line_track", "Circuit   : [{0}] {1}");
            A(d, "srvdlg.line_players", "Places/Mdp: Max {0} jou.{1} | {2}");
            A(d, "srvdlg.line_players_ai", " + {0} voitures IA");
            A(d, "srvdlg.pwd_yes", "Avec Mot de passe");
            A(d, "srvdlg.pwd_no", "Sans Mot de passe");
            A(d, "srvdlg.line_ports", "Ports     : UDP/TCP {0} | HTTP {1}");
            A(d, "srvdlg.line_mode_ai", "Session   : Essais Libres IA Infinis");
            A(d, "srvdlg.line_mode_ac", "Session   : {0} (Ess {1}m / Qual {2}m / Crs {3} trs)");
            A(d, "srvdlg.line_rules", "Physique  : Pneus {0}% | Carb {1}% | Dég {2}% | Hors {3} | Météo {4}");
            A(d, "srvdlg.line_assists", "Aides     : ABS({0}) / TC({1}) / Stab({2}) / Embr({3}) / Bte({4}) / Couv({5})");
            A(d, "srvdlg.line_engine", "Moteur    : {0}");
            A(d, "srvdlg.engine_ai", "AssettoServer Trafic IA ({0}, {1} IA, CSP requis)");
            A(d, "srvdlg.engine_ac", "acServer.exe Officiel (Humains Seuls)");
            A(d, "srvdlg.line_content", "Requis    : {0}");
            A(d, "srvdlg.cars_header", "Voitures Autorisées ({0}) :");
            A(d, "srvdlg.btn_ok", "Démarrer Serveur");

            return d;
        }

        private static Dictionary<string, string> BuildDe()
        {
            Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.Ordinal);
            A(d, "app.title", "Assetto Corsa Steam & LAN Launcher v{0}");
            A(d, "app.sidebar_sub", "AC LAN Launcher v{0}");
            A(d, "nav.home", "  Start · Einzelspieler");
            A(d, "nav.mods", "  MOD-Manager & Browser");
            A(d, "nav.lan", "  LAN-Mehrspieler (Beitreten/Host)");
            A(d, "nav.settings", "  Launcher-Einstellungen");
            A(d, "side.launch_steam", "Über Steam starten");
            A(d, "side.launch_orig", "Original AC-Launcher");
            A(d, "side.drag_hint", "MOD / AI / CSP-Archive hier ablegen");
            A(d, "status.detecting", "Spiel wird gesucht...");
            A(d, "status.detected", "● Assetto Corsa Gefunden (Steam)");
            A(d, "status.not_found", "● Spielordner nicht gefunden. Bitte in Einstellungen angeben.");
            A(d, "top.ip_banner", "Lokale LAN-IP: {0}");

            A(d, "origin.base", "Basis");
            A(d, "origin.dlc", "DLC");
            A(d, "origin.mod", "MOD");
            A(d, "origin.filter_all", "Alle Quellen");
            A(d, "origin.filter_base", "Nur Basisspiel");
            A(d, "origin.filter_dlc", "Nur Offizielle DLCs");
            A(d, "origin.filter_mod", "Nur Benutzer-MODs");
            A(d, "legend.prefix", "Legende:");
            A(d, "legend.base", "Basis");
            A(d, "legend.dlc", "Offiz. DLC");
            A(d, "legend.mod", "User-MOD");
            A(d, "car.missing_local", "{0} (Nicht installiert)");

            A(d, "common.not_configured", "Nicht gesetzt");
            A(d, "common.available", "Verfügbar");
            A(d, "common.not_found", "Nicht gefunden");
            A(d, "common.tip", "Hinweis");
            A(d, "common.error", "Fehler");
            A(d, "common.warning", "Warnung");
            A(d, "common.cancel", "Abbrechen");
            A(d, "common.close", "Schließen");
            A(d, "common.unknown", "Unbekannt");
            A(d, "common.yes", "Ja");
            A(d, "common.no", "Nein");
            A(d, "common.on", "Ein");
            A(d, "common.off", "Aus");
            A(d, "common.ok_status", "OK");
            A(d, "common.missing", "Fehlt");

            A(d, "btn.game_running_close", "Spiel läuft (Klicken zum Beenden)");
            A(d, "btn.game_running_short", "Läuft (Zum Beenden klicken)");

            A(d, "home.card_drive", "Fahrzeug, Strecke & Session");
            A(d, "home.lbl_car", "Fahrzeug wählen");
            A(d, "home.lbl_skin", "Lackierung (Skin)");
            A(d, "home.lbl_track", "Strecke / Layout wählen");
            A(d, "home.lbl_mode", "Session-Modus");
            A(d, "home.mode.0", "Hotlap (Zeitfahren)");
            A(d, "home.mode.1", "Training (Practice)");
            A(d, "home.mode.2", "Sprintrennen");
            A(d, "home.mode.3", "Rennen (Race)");
            A(d, "home.mode.4", "Komplettes Wochenende (Training + Quali + Rennen)");
            A(d, "home.lbl_practice_min", "Training (Min)");
            A(d, "home.lbl_qualify_min", "Quali (Min)");
            A(d, "home.lbl_race_laps", "Runden");
            A(d, "home.lbl_ai_count", "KI-Gegner");
            A(d, "home.lbl_ai_level", "KI-Stärke (%)");
            A(d, "home.lbl_weather", "Wetter");
            A(d, "home.weather.0", "3_clear (Klar)");
            A(d, "home.weather.1", "4_mid_clear (Leicht bewölkt)");
            A(d, "home.weather.2", "5_light_clouds (Heiter)");
            A(d, "home.weather.3", "6_mid_clouds (Bewölkt)");
            A(d, "home.weather.4", "7_heavy_clouds (Bedeckt)");
            A(d, "home.lbl_time", "Tageszeit");
            A(d, "home.time.0", "09:30 (Morgen)");
            A(d, "home.time.1", "13:00 (Mittag)");
            A(d, "home.time.2", "16:30 (Nachmittag)");
            A(d, "home.time.3", "17:45 (Abendrot)");
            A(d, "home.btn_start", "Einzelspieler starten (acs.exe)");
            A(d, "home.card_rules", "Schwierigkeit, Hilfen & Realismus");
            A(d, "home.lbl_abs", "ABS-Bremssystem");
            A(d, "home.lbl_tc", "Traktionskontrolle (TC)");
            A(d, "home.assist.0", "Aus (Off)");
            A(d, "home.assist.1", "Werk (Factory)");
            A(d, "home.assist.2", "Erzwungen (On)");
            A(d, "home.lbl_tyre_wear", "Reifenverschleiß (%) [0=Aus]");
            A(d, "home.lbl_fuel_rate", "Kraftstoffverbrauch (%) [0=Aus]");
            A(d, "home.lbl_damage", "Schadensfaktor (%) [0=Aus]");
            A(d, "home.lbl_tyres_out", "Erlaubte Reifen abseits");
            A(d, "home.chk_penalties", "Streckengrenzen-Strafen aktivieren");
            A(d, "home.chk_stability", "Stabilitätskontrolle aktivieren");
            A(d, "home.chk_autoclutch", "Automatische Kupplung aktivieren");
            A(d, "home.chk_autoshifter", "Automatikgetriebe aktivieren");
            A(d, "home.chk_blankets", "Reifenheizdecken aktivieren");
            A(d, "home.lbl_presets", "Schnell-Presets:");
            A(d, "home.btn_preset_gamer", "Einsteiger");
            A(d, "home.btn_preset_balanced", "Standard");
            A(d, "home.btn_preset_pro", "Hardcore Pro");
            A(d, "home.btn_rescan", "Fahrzeuge & Strecken neu scannen");
            A(d, "home.rescan_done_msg", "Scan fertig: {0} Fahrzeuge und {1} Streckenlayouts gefunden.");
            A(d, "home.rescan_done_title", "Scan Fertig");
            A(d, "home.card_stats", "Inhalts-Statistiken");
            A(d, "home.stats_text", "Spielpfad: {0}    |    Server (acServer.exe): {1}\r\nAutos: {2} gesamt (Basis {3} / DLC {4} / MOD {5})    |    Strecken: {6} Layouts (Basis {7} / DLC {8} / MOD {9})");

            A(d, "mods.card_list", "Installierte Benutzer-MODs (Installieren, Export, Löschen)");
            A(d, "mods.drop_banner", "MOD / AssettoServer / CSP-Archive (.zip/.7z/.rar) hier ablegen oder klicken");
            A(d, "mods.filter.0", "Alle MODs");
            A(d, "mods.filter.1", "Nur Autos");
            A(d, "mods.filter.2", "Nur Strecken");
            A(d, "mods.btn_export", "ZIP Export");
            A(d, "mods.btn_open_folder", "Ordner öffnen");
            A(d, "mods.btn_delete", "MOD löschen");
            A(d, "mods.col_type", "Typ");
            A(d, "mods.col_name", "MOD-Name");
            A(d, "mods.col_id", "Ordner-ID");
            A(d, "mods.col_author", "Autor");
            A(d, "mods.type_car", "Auto-MOD");
            A(d, "mods.type_track", "Strecken-MOD");
            A(d, "mods.type_car_patch", "Auto-Patch/Skin");
            A(d, "mods.type_track_patch", "Strecken-Patch");
            A(d, "mods.author_patch", "Patch-Paket");
            A(d, "mods.author_unknown", "Unbekannt");
            A(d, "mods.count_initial", "0 User-MODs gefunden (Schutz: Basisspiel & DLCs werden nicht gelöscht)");
            A(d, "mods.count_fmt", "{0} User-MODs ({1} angezeigt) | Ctrl/Shift für Mehrfachauswahl & ZIP-Export");
            A(d, "mods.card_sites", "Beliebte AC-MOD-Webseiten");
            A(d, "mods.site.0.title", "Overtake.gg (RaceDepartment)");
            A(d, "mods.site.0.desc", "Weltgrößte AC-Community: Autos, Strecken, Skins & Apps");
            A(d, "mods.site.1.title", "Assetto World");
            A(d, "mods.site.1.desc", "Schnelle Downloads ohne Registrierung für Autos & Strecken");
            A(d, "mods.site.2.title", "Vosán (Drift)");
            A(d, "mods.site.2.desc", "Spezialisiert auf Drift-Pakete, Touge & Drift-Strecken");
            A(d, "mods.site.3.title", "Shutoko Revival Project (SRP)");
            A(d, "mods.site.3.desc", "Berühmtes Tokio-Autobahnnetz für Multiplayer & KI-Verkehr");
            A(d, "mods.site.4.title", "Race Sim Studio (RSS)");
            A(d, "mods.site.4.desc", "Hochpräzise F1-, GT3- und Formel-MODs in Studioqualität");
            A(d, "mods.site.5.title", "VRC Modding Team");
            A(d, "mods.site.5.desc", "Hochwertige Langstrecken-, Prototyp- und Klassik-Formel-MODs");
            A(d, "mods.site.6.title", "Assetto Corsa Club");
            A(d, "mods.site.6.desc", "Klassische Sammlung kostenloser Auto- & Strecken-MODs");
            A(d, "mods.open_browser_err", "Browser konnte nicht geöffnet werden:\r\n{0}");
            A(d, "mods.ofd_title", "Assetto Corsa MOD-Archiv wählen");
            A(d, "mods.ofd_filter", "MOD-Archive (*.zip;*.7z;*.rar)|*.zip;*.7z;*.rar|ZIP-Archive (*.zip)|*.zip");
            A(d, "mods.export_none", "Bitte wähle 1 oder mehrere MODs aus (Ctrl/Shift).");
            A(d, "mods.export_dir_missing", "MOD-Ordner existiert nicht mehr. Liste aktualisieren.");
            A(d, "mods.export_sfd_title", "MOD-ZIP exportieren (Freunde ziehen es einfach in den Launcher)");
            A(d, "mods.export_sfd_filter", "ZIP-Archiv (*.zip)|*.zip");
            A(d, "mods.export_ok_msg", "{0} MOD(s) exportiert nach:\r\n{1}\r\n\r\nFreunde können diese ZIP einfach hierher ziehen!\r\nZielordner öffnen?");
            A(d, "mods.export_ok_title", "Export Erfolgreich");
            A(d, "mods.export_err_msg", "ZIP-Export fehlgeschlagen:\r\n{0}");
            A(d, "mods.export_err_title", "Export Fehlgeschlagen");
            A(d, "mods.open_none", "Bitte zuerst einen MOD auswählen.");
            A(d, "mods.del_none", "Bitte zu löschenden MOD auswählen.");
            A(d, "mods.del_confirm_msg", "Diesen MOD endgültig löschen?\r\n\r\nTyp: {0}\r\nName: {1}\r\nPfad: {2}");
            A(d, "mods.del_confirm_title", "Löschen bestätigen");
            A(d, "mods.del_done_msg", "MOD gelöscht: {0}");
            A(d, "mods.del_done_title", "Gelöscht");
            A(d, "mods.del_err_msg", "Löschen fehlgeschlagen (Spiel schließen):\r\n{0}");
            A(d, "mods.del_err_title", "Fehler beim Löschen");

            A(d, "lan.tab_join", "  LAN-Raum Beitreten  ");
            A(d, "lan.tab_host", "  LAN-Raum Hosten (Server)  ");
            A(d, "join.card_list", "Gefundene LAN-Räume (Zeigt benötigte MODs / DLCs)");
            A(d, "join.btn_refresh", "Aktualisieren");
            A(d, "join.btn_refreshing", "Suche...");
            A(d, "join.col_room", "Raumname");
            A(d, "join.col_ip", "Host-IP");
            A(d, "join.col_port", "Port");
            A(d, "join.col_track", "Strecke");
            A(d, "join.col_tags", "Benötigte MODs / DLC");
            A(d, "join.col_cars", "Erlaubte Auto-IDs");
            A(d, "join.col_pwd", "Passw.");
            A(d, "join.card_direct", "Raum Beitreten / Direktverbindung (LAN / Radmin VPN / ZeroTier)");
            A(d, "join.chk_autoshifter", "Automatik beim Beitritt aktivieren");
            A(d, "join.lbl_ip", "Host-IP-Adresse");
            A(d, "join.lbl_port", "Spiel-Port");
            A(d, "join.lbl_http_port", "HTTP-Port");
            A(d, "join.btn_probe", "Raum Abfragen (HTTP)");
            A(d, "join.lbl_pwd", "Passwort (falls nötig)");
            A(d, "join.lbl_car", "Fahrzeug wählen (mit Basis / DLC / MOD-Symbolen)");
            A(d, "join.btn_join", "Direkt Beitreten (acs.exe)");
            A(d, "join.detail_default", "Tipp: Raum oben anklicken oder Host-IP eingeben und 'Raum Abfragen (HTTP)' klicken.\r\nFür [KI-Verkehr]-Räume müssen Mitspieler rechts nur CSP installieren!");
            A(d, "join.btn_ai_guide", "KI-Raum-Hilfe: CSP installieren");
            A(d, "join.searching_detail", "Suche nach LAN-Räumen läuft...");
            A(d, "join.refresh_found", "Fertig! {0} LAN-Raum/-Räume gefunden. Oben auswählen und beitreten.");
            A(d, "join.refresh_none", "Keine LAN-Räume gefunden. Firewall prüfen oder Host-IP manuell abfragen.");
            A(d, "join.selected_fmt", "Gewählt: {0} | Strecke: {1} | Max Spieler: {2}\r\nBenötigt: {3}");
            A(d, "join.probe_enter_ip", "Bitte Host-IP-Adresse eingeben.");
            A(d, "join.probe_unknown_room", "Unbekannter Raum");
            A(d, "join.probe_ok_fmt", "Erfolg! Raum: {0} | Strecke: {1} | Spieler: {2}/{3}\r\nBenötigt: {4}");
            A(d, "join.probe_fail_detail", "Abfrage fehlgeschlagen: {0}:{1} nicht erreichbar");
            A(d, "join.probe_fail_msg", "Rauminfos nicht abrufbar:\r\n{0}");
            A(d, "join.probe_fail_title", "Abfrage Fehlgeschlagen");
            A(d, "join.select_car", "Bitte ein Fahrzeug auswählen.");
            A(d, "join.missing_car_msg", "Auto '{0}' fehlt lokal und kann abstürzen. Trotzdem fortfahren?");
            A(d, "join.missing_car_title", "Auto Fehlt");
            A(d, "join.unreachable_msg", "Keine Antwort von http://{0}:{1}/INFO.\r\nPrüfen:\r\n1. Server läuft\r\n2. Firewall-Ports beim Host frei\r\n3. IP korrekt\r\n\r\nTrotzdem verbinden?");
            A(d, "join.unreachable_title", "Server Nicht Erreichbar");
            A(d, "room.base_only", "Nur Basisspiel (Keine DLC/MOD)");
            A(d, "room.tag_track_prefix", "Strecke:");
            A(d, "room.tag_ai_prefix", "[KI-Verkehr·CSP] ");

            A(d, "host.card_room", "Raumdaten, Strecke & Erlaubte Autos");
            A(d, "host.lbl_room_name", "Raumname");
            A(d, "host.default_room_name", "{0}s AC LAN Raum");
            A(d, "host.lbl_max_clients", "Max. Spieler");
            A(d, "host.chk_use_pwd", "Passwort setzen");
            A(d, "host.chk_show_pwd", "Zeigen");
            A(d, "host.lbl_track", "Strecke / Layout wählen");
            A(d, "host.lbl_port", "UDP/TCP Port");
            A(d, "host.lbl_http_port", "HTTP Port");
            A(d, "host.lbl_weather", "Wetter");
            A(d, "host.lbl_time", "Zeit");
            A(d, "host.lbl_cars", "Erlaubte Autos (Klicken zum Wählen, Suche & Filter)");
            A(d, "host.mod_warn_has", "Gewählt: {0} Auto(s) | ⚠ Enthält MODs — Freunde brauchen diese auch");
            A(d, "host.mod_warn_clean", "Gewählt: {0} Auto(s) | Nur Basisspiel / Offizielle DLCs");
            A(d, "host.card_rules", "Sessions, KI-Verkehr & Physikregeln");
            A(d, "host.lbl_mode", "Session-Modus");
            A(d, "host.mode.0", "Freies Training");
            A(d, "host.mode.1", "Sprintrennen");
            A(d, "host.mode.2", "Training + Rennen");
            A(d, "host.mode.3", "Wochenende (Train + Qual + Ren)");
            A(d, "host.lbl_practice", "Train(m)");
            A(d, "host.lbl_qualify", "Qual(m)");
            A(d, "host.lbl_laps", "Runden");
            A(d, "host.lbl_abs", "ABS-Regel");
            A(d, "host.lbl_tc", "TC-Regel");
            A(d, "host.assist.0", "Verboten (0)");
            A(d, "host.assist.1", "Werk (1)");
            A(d, "host.assist.2", "Erzwungen (2)");
            A(d, "host.lbl_tyre_wear", "Reifen(%)");
            A(d, "host.lbl_fuel_rate", "Sprit(%)");
            A(d, "host.lbl_damage", "Schaden(%)");
            A(d, "host.lbl_tyres_out", "Reifen raus");
            A(d, "host.chk_stability", "Stabilität");
            A(d, "host.chk_autoclutch", "Autokuppl.");
            A(d, "host.chk_autoshifter", "Automatik");
            A(d, "host.chk_blankets", "Heizdeck.");
            A(d, "host.lbl_engine", "Server-Engine");
            A(d, "host.engine.0", "Offizieller acServer (Nur Menschen)");
            A(d, "host.engine.1", "AssettoServer (KI-Verkehr + CSP)");
            A(d, "host.lbl_ai_diff", "KI-Stufe");
            A(d, "host.ai_diff.0", "Anfänger (65 km/h)");
            A(d, "host.ai_diff.1", "Standard (95 km/h)");
            A(d, "host.ai_diff.2", "Fortgeschr. (125 km/h)");
            A(d, "host.ai_diff.3", "Hardcore (155 km/h)");
            A(d, "host.lbl_ai_count", "KI-Anzahl");
            A(d, "host.ai_status_off", "Nur Menschen. KI-Verkehr? Klicke rechts auf 'KI-Einrichtung' →");
            A(d, "host.ai_status_no_srv", "⚠ AssettoServer fehlt! Rechts 'KI-Einrichtung' klicken →");
            A(d, "host.ai_status_no_csp", "⚠ Server bereit, lokales CSP fehlt! Button rechts →");
            A(d, "host.ai_status_no_trk", "⚠ Strecke hat keine KI-Linie (fast_lane.ai). Basis/DLC/SRP-AI wählen");
            A(d, "host.ai_status_ready", "✔ KI-Verkehr bereit (Endlos-Training automatisch aktiv)");
            A(d, "host.btn_ai_guide", "KI-Einrichtung / 1-Klick-Import");
            A(d, "host.btn_start_srv", "Server Starten");
            A(d, "host.btn_stop_srv", "Stoppen");
            A(d, "host.btn_join_own", "Selbst Beitreten");
            A(d, "host.card_console", "Host-Fahrzeug & Server-Konsole");
            A(d, "host.lbl_my_car", "Mein Fahrzeug beim Beitritt:");
            A(d, "host.btn_copy_ip", "Meine LAN-IP kopieren ({0})");
            A(d, "host.log_copied_ip", "[Info] Lokale LAN-IP kopiert: {0}");
            A(d, "host.log_waiting", "Warte auf Serverstart...\r\nKlicke 'Server Starten' zum Prüfen, Starten & LAN-Broadcast.\r\n");
            A(d, "host.log_cleaned_procs", "[System] {0} alte Server-Prozess(e) beendet, Ports freigegeben.");
            A(d, "host.log_starting", "[System] Starte LAN-Raum: {0} (Ports {1}/{2})");
            A(d, "host.log_stopped", "[System] LAN-Server gestoppt.");
            A(d, "host.log_beacon_on", "[System] LAN-Broadcast aktiv. IP: {0}");
            A(d, "host.log_tags", "[System] Raum-Tags: {0}");
            A(d, "host.log_hint_dotnet", "[Hilfe] ASP.NET Core Runtime 8.0 fehlt! Siehe KI-Einrichtung Schritt 2.");
            A(d, "host.log_hint_spline", "[Hilfe] Strecke ohne KI-Linie (ai\\fast_lane.ai)!");
            A(d, "host.log_hint_port", "[Hilfe] Port belegt (10048). Neu starten oder Ports ändern.");

            A(d, "set.card_main", "Globale Launcher-Einstellungen");
            A(d, "set.lbl_ac_path", "Assetto Corsa Ordner (enthält acs.exe)");
            A(d, "set.btn_browse", "Wählen...");
            A(d, "set.btn_autodetect", "Steam-Pfad automatisch finden");
            A(d, "set.lbl_player_name", "Fahrername (Driver Name)");
            A(d, "set.lbl_team_name", "Teamname (Team)");
            A(d, "set.lbl_steam_guid", "Steam64 ID / GUID (Optional)");
            A(d, "set.lbl_language", "Sprache / Language");
            A(d, "set.lbl_theme", "Design-Theme (Sofortwechsel)");
            A(d, "set.theme.0", "Dunkel (Dark Mode)");
            A(d, "set.theme.1", "Hell (Light Mode)");
            A(d, "set.lbl_port", "Standard UDP/TCP Port");
            A(d, "set.lbl_http_port", "Standard HTTP Port");
            A(d, "set.lbl_as_path", "AssettoServer.exe Pfad (KI-Verkehr · ZIP-Import)");
            A(d, "set.btn_browse_short", "Suchen");
            A(d, "set.btn_import_as", "Importieren");
            A(d, "set.btn_ai_guide", "KI-Guide");
            A(d, "set.chk_confirm_mod", "Vor Installation von MOD-Archiven nachfragen");
            A(d, "set.chk_confirm_host", "Vor Start des LAN-Servers nachfragen");
            A(d, "set.btn_save", "Alle Speichern");
            A(d, "set.btn_restore", "Standards Wiederherstellen");
            A(d, "set.btn_open_cfg", "Spiel-Config-Ordner");
            A(d, "set.btn_open_game", "Spiel-Hauptordner");
            A(d, "set.card_diag", "Netzwerkdiagnose & Firewall");
            A(d, "set.btn_firewall", "LAN-Ports in Firewall freigeben (Admin)");
            A(d, "set.btn_run_diag", "Netzwerk & Dateien neu prüfen");
            A(d, "set.restore_confirm_msg", "Alle Einstellungen auf Standard zurücksetzen?\r\n(Ports, Regeln, Abfragen, Theme & Systemsprache; keine Spiele/MODs werden gelöscht)");
            A(d, "set.restore_confirm_title", "Zurücksetzen");
            A(d, "set.restore_done_msg", "Standardeinstellungen wiederhergestellt!");
            A(d, "set.restore_done_title", "Fertig");
            A(d, "set.fbd_desc", "Assetto Corsa Ordner wählen (mit acs.exe)");
            A(d, "set.detect_ok_msg", "Pfad gefunden:\r\n{0}");
            A(d, "set.detect_ok_title", "Gefunden");
            A(d, "set.detect_fail_msg", "Steam-Pfad nicht gefunden. Bitte manuell wählen.");
            A(d, "set.detect_fail_title", "Nicht Gefunden");
            A(d, "set.save_ok_msg", "Alle Einstellungen gespeichert!");
            A(d, "set.save_ok_title", "Gespeichert");
            A(d, "set.fw_ok_msg", "Windows-Firewall-Regeln hinzugefügt (9600 / 8081 / 45678)!");
            A(d, "set.fw_ok_title", "Fertig");
            A(d, "set.fw_err_msg", "Firewall-Regeln fehlgeschlagen:\r\n{0}");

            A(d, "diag.sec_net", "=== Lokale Netzwerke (IPv4) ===");
            A(d, "diag.sec_dpi", "=== Anzeige & DPI-Skalierung ===");
            A(d, "diag.dpi_line", "  Fenster-DPI   : {0} DPI ({1}% · Per-Monitor V2 Vektor)");
            A(d, "diag.sec_files", "=== Spieldateien-Prüfung ===");
            A(d, "diag.appid_auto", "Wird beim Start erstellt");
            A(d, "diag.cars_count", "  Autos         : {0}");
            A(d, "diag.tracks_count", "  Strecken      : {0}");
            A(d, "diag.mods_count", "  User-MODs     : {0}");
            A(d, "diag.sec_ai", "=== KI-Verkehr-Prüfung ===");
            A(d, "diag.as_ok", "OK (Konfiguriert)");
            A(d, "diag.as_no", "Nicht installiert");
            A(d, "diag.csp_ok", "OK (dwrite.dll vorhanden)");
            A(d, "diag.csp_no", "Fehlt (Nötig für KI)");
            A(d, "diag.sec_tips", "=== Mehrspieler-Tipps ===");
            A(d, "diag.tip1", "1. Gleiches LAN/WLAN: Raum starten, erscheint automatisch.");
            A(d, "diag.tip2", "2. Fern-VPN: Radmin VPN / ZeroTier nutzen & IP abfragen.");
            A(d, "diag.tip3", "3. Verbindungsprobleme? Oben Firewall-Ports freigeben.");
            A(d, "diag.tip4", "4. KI-Verkehr: Über 'KI-Guide' mit 1 Klick einrichten.");

            A(d, "msg.select_car_track", "Bitte zuerst Auto und Strecke wählen.");
            A(d, "msg.need_acs_msg", "acs.exe nicht gefunden. Pfad in Einstellungen prüfen.");
            A(d, "msg.need_acs_title", "Spiel Fehlt");
            A(d, "msg.steam_call_err", "Steam-Start fehlgeschlagen:\r\n{0}");
            A(d, "msg.launch_fail_title", "Start Fehlgeschlagen");
            A(d, "msg.no_orig_exe", "AssettoCorsa.exe nicht gefunden.");
            A(d, "msg.steam_not_running_msg", "Steam läuft nicht!\r\nAssetto Corsa benötigt aktives Steam.\r\n\r\n[Ja] Trotzdem starten | [Nein] Erst Steam öffnen");
            A(d, "msg.steam_not_running_title", "Steam Läuft Nicht");
            A(d, "msg.acs_launch_err", "Fehler bei acs.exe:\r\n{0}");
            A(d, "msg.close_game_err", "Fehler beim Beenden:\r\n{0}");
            A(d, "msg.folder_missing", "Ordner existiert nicht: {0}");
            A(d, "msg.7z_missing", "7-Zip fehlt. Nativ wird nur .zip unterstützt.");
            A(d, "msg.archive_unrecognized_msg", "Kein [Auto/Strecken-MOD], [AssettoServer] oder [CSP] erkannt.\r\nLade assetto-server-win-x64.zip für Windows herunter.");
            A(d, "msg.archive_unrecognized_title", "Unbekanntes Archiv");
            A(d, "msg.mod_install_ok_msg", "Installation erfolgreich! {0} Element(e) installiert.");
            A(d, "msg.mod_install_ok_title", "Fertig");
            A(d, "msg.unsupported_archive_title", "Format Nicht Unterstützt");
            A(d, "msg.archive_err_msg", "Fehler beim Entpacken:\r\n{0}");
            A(d, "msg.archive_err_title", "Installation Fehlgeschlagen");

            A(d, "ai.net_embedded", "Integrierte Runtime (Self-Contained)");
            A(d, "ai.net_old", "Nur alte Version ({0}); .NET 8.0 empfohlen");
            A(d, "ai.net_none", "Microsoft.AspNetCore.App 8.0 fehlt");
            A(d, "ai.as_confirm_msg", "[AssettoServer KI-Server] erkannt:\r\n{0}\r\n\r\nIn isolierten Ordner entpacken & verknüpfen?\r\n{1}");
            A(d, "ai.as_confirm_title", "AssettoServer Erkannt");
            A(d, "ai.as_done_msg", "AssettoServer installiert!\r\n\r\nPfad: {0}\r\n1. Alle Spieler brauchen [CSP].\r\n2. Bei sofortigem Abbruch .NET 8 in Schritt 2 installieren.");
            A(d, "ai.as_done_title", "AssettoServer Bereit");
            A(d, "ai.csp_game_running", "acs.exe läuft noch. Spiel vor CSP-Installation schließen!");
            A(d, "ai.csp_game_running_title", "Spiel Schließen");
            A(d, "ai.csp_confirm_msg", "[CSP (Custom Shaders Patch)] erkannt:\r\n{0}\r\n\r\ndwrite.dll + extension in AC-Ordner installieren?\r\n{1}");
            A(d, "ai.csp_confirm_title", "CSP Erkannt");
            A(d, "ai.csp_done_msg", "CSP installiert! Teile diese ZIP-Datei mit deinen Freunden.");
            A(d, "ai.csp_done_title", "CSP Installiert");
            A(d, "ai.as_wrong_os_msg", "In Downloads gefunden:\r\n{0}\r\n\r\nLinux/macOS-Version! Lade [assetto-server-win-x64.zip] herunter.");
            A(d, "ai.as_wrong_os_title", "Falsches OS");
            A(d, "ai.as_found_msg", "Gefunden:\r\n{0}\r\n\r\n[Ja] Auto-Installieren (Empfohlen)\r\n[Nein] Manuell wählen\r\n[Abbrechen] Zurück");
            A(d, "ai.as_found_title", "AssettoServer Gefunden");
            A(d, "ai.as_ofd_auto", "assetto-server-win-x64.zip (oder AssettoServer.exe) wählen");
            A(d, "ai.as_ofd_manual", "AssettoServer.exe oder Archiv wählen");
            A(d, "ai.as_ofd_filter", "AssettoServer (*.zip;*.7z;*.rar;AssettoServer.exe)|*.zip;*.7z;*.rar;AssettoServer.exe|EXE (*.exe)|*.exe|Alle (*.*)|*.*");
            A(d, "ai.as_conflict_msg", "⚠ Nicht in den AC-Hauptordner entpacken (steam_api64.dll Konflikt)!\r\nZIP hierher ziehen für saubere Installation.");
            A(d, "ai.as_conflict_title", "Ordnerkonflikt");
            A(d, "ai.as_bind_ok_msg", "AssettoServer verknüpft:\r\n{0}");
            A(d, "ai.as_bind_ok_title", "Verknüpft");
            A(d, "ai.csp_found_msg", "CSP gefunden:\r\n{0}\r\n\r\n[Ja] In AC installieren\r\n[Nein] Manuell wählen\r\n[Abbrechen] Zurück");
            A(d, "ai.csp_found_title", "CSP Gefunden");
            A(d, "ai.csp_ofd_title", "CSP-Archiv (lights-patch-*.zip) oder dwrite.dll wählen");
            A(d, "ai.csp_ofd_filter", "CSP oder dwrite.dll (*.zip;*.7z;*.rar;dwrite.dll)|*.zip;*.7z;*.rar;dwrite.dll|Alle (*.*)|*.*");
            A(d, "ai.csp_incomplete_msg", "Ordner 'extension' neben dwrite.dll fehlt. Bitte volles ZIP wählen!");
            A(d, "ai.csp_incomplete_title", "Unvollständig");
            A(d, "ai.join_need_csp_msg", "Dieser Raum nutzt [KI-Verkehr], aber CSP (dwrite.dll) fehlt!\r\n\r\n[Ja] CSP-Assistent öffnen\r\n[Nein] Trotzdem beitreten\r\n[Abbrechen] Zurück");
            A(d, "ai.join_need_csp_title", "CSP Erforderlich");

            A(d, "host.need_as_msg", "[AssettoServer (KI-Verkehr)] gewählt, aber nicht eingerichtet.\r\n\r\n[Ja] KI-Assistent öffnen\r\n[Nein] AssettoServer.exe suchen");
            A(d, "host.need_as_title", "KI-Server Fehlt");
            A(d, "host.no_acserver_msg", "server\\acServer.exe fehlt. Dateien auf Steam prüfen.");
            A(d, "host.no_acserver_title", "Server Fehlt");
            A(d, "host.select_track", "Bitte Strecke wählen.");
            A(d, "host.no_spline_msg", "Strecke [{0}] hat keine KI-Linie (ai\\fast_lane.ai).\r\n[Nein] zum Ändern, [Ja] zum Startversuch.");
            A(d, "host.no_spline_title", "KI-Linie Fehlt");
            A(d, "host.select_car", "Mindestens 1 Fahrzeug anhaken.");
            A(d, "host.enter_pwd", "Passwort aktiviert: eingeben oder abwählen.");
            A(d, "host.start_err_msg", "Serverstart fehlgeschlagen:\r\n{0}");

            A(d, "aiguide.title", "KI-Verkehr (AssettoServer) - 1-Klick-Assistent");
            A(d, "aiguide.banner_title", "KI-Verkehr (AssettoServer) Einrichtung");
            A(d, "aiguide.banner_sub", "Nutze [Downloads scannen / 1-Klick-Install] für automatische Einrichtung:");
            A(d, "aiguide.status_head", "Live-Systemprüfung (Alles Grün = Startklar):");
            A(d, "aiguide.btn_refresh", "Neu prüfen");
            A(d, "aiguide.chk1_ok", "✔ [Host] 1. AssettoServer: Bereit ({0})");
            A(d, "aiguide.chk1_no", "✖ [Host] 1. AssettoServer: Fehlt (win-x64.zip laden & Schritt 1 nutzen)");
            A(d, "aiguide.chk2_ok", "✔ [Host] 2. Runtime .NET 8: Bereit ({0})");
            A(d, "aiguide.chk2_no", "⚠ [Host] 2. Runtime .NET 8: {0} (Bei Absturz Schritt 2 installieren)");
            A(d, "aiguide.chk3_ok", "✔ [Alle] 3. CSP (dwrite.dll + extension): Installiert (Freunde auch)");
            A(d, "aiguide.chk3_no", "✖ [Alle] 3. CSP (Custom Shaders Patch): Fehlt (Schritt 3)");
            A(d, "aiguide.chk4_none", "• [Strecke] 4. KI-Linie: Noch keine Strecke gewählt");
            A(d, "aiguide.chk4_ok", "✔ [Strecke] 4. KI-Linie (fast_lane.ai): [{0}] unterstützt KI");
            A(d, "aiguide.chk4_no", "⚠ [Strecke] 4. KI-Linie: [{0}] ohne KI — Basis/DLC/SRP-AI wählen");
            A(d, "aiguide.s1_title", "[Schritt 1 · Nur Host] AssettoServer installieren");
            A(d, "aiguide.s1_desc", "1) Lade assetto-server-win-x64.zip (nicht in AC-Ordner legen).\r\n2) Klicke [2. Scannen / 1-Klick-Install] zum automatischen Einrichten!");
            A(d, "aiguide.s1_btn_dl", "1. Download (win-x64.zip) ↗");
            A(d, "aiguide.s1_btn_auto", "2. Scannen / 1-Klick-Install");
            A(d, "aiguide.s1_btn_pick", "exe wählen");
            A(d, "aiguide.s1_btn_open", "Server-Ordner");
            A(d, "aiguide.s2_title", "[Schritt 2 · Nur Host] ASP.NET Core Runtime 8.0 prüfen");
            A(d, "aiguide.s2_desc", "Für AssettoServer ist .NET 8 nötig. Bei Gelb oben Windows [Hosting Bundle]\r\noder [x64] bei Microsoft installieren und Neu prüfen.");
            A(d, "aiguide.s2_btn_dl", ".NET 8 laden ↗");
            A(d, "aiguide.s3_title", "[Schritt 3 · Host + Freunde] CSP installieren");
            A(d, "aiguide.s3_desc", "1) Alle brauchen CSP! Lade lights-patch-*.zip auf acstuff.club.\r\n2) Klicke [2. Scannen / CSP installieren] für automatische Einrichtung!");
            A(d, "aiguide.s3_btn_dl", "1. CSP Webseite ↗");
            A(d, "aiguide.s3_btn_auto", "2. Scannen / CSP 1-Klick-Install");
            A(d, "aiguide.s3_btn_open", "AC-Ordner");
            A(d, "aiguide.s4_title", "[Schritt 4 · Ablauf]");
            A(d, "aiguide.s4_desc", "1) Unten [Auf KI-Modus wechseln], Strecke mit KI-Linie & Autos wählen;\r\n2) Server starten & beitreten. Freunde installieren CSP + gleiche MODs!");
            A(d, "aiguide.foot_tip", "Tipp: Jedes MOD/CSP-ZIP lässt sich direkt aufs Hauptfenster ziehen!");
            A(d, "aiguide.btn_switch_ai", "Auf KI-Modus wechseln");

            A(d, "moddlg.title", "MOD Erkannt - Installation bestätigen");
            A(d, "moddlg.head", "Archiv installieren: {0}?");
            A(d, "moddlg.target", "Zielordner: {0}");
            A(d, "moddlg.col_type", "Typ");
            A(d, "moddlg.col_name", "Name");
            A(d, "moddlg.col_id", "Ordner-ID");
            A(d, "moddlg.col_author", "Autor");
            A(d, "moddlg.col_status", "Status");
            A(d, "moddlg.status_overwrite", "Überschreiben");
            A(d, "moddlg.status_new", "Neu");
            A(d, "moddlg.btn_ok", "MOD Installieren");

            A(d, "srvdlg.title", "Serverstart Bestätigen");
            A(d, "srvdlg.head", "Lokalen LAN-Server jetzt starten?");
            A(d, "srvdlg.sub_ai", "Startet AssettoServer (KI-Verkehr) und sendet im LAN:");
            A(d, "srvdlg.sub_ac", "Startet acServer.exe und sendet im LAN:");
            A(d, "srvdlg.line_room", "Raum      : {0}");
            A(d, "srvdlg.line_ip", "Lokale IP : {0}");
            A(d, "srvdlg.line_track", "Strecke   : [{0}] {1}");
            A(d, "srvdlg.line_players", "Plätze/PW : Max {0} Sp.{1} | {2}");
            A(d, "srvdlg.line_players_ai", " + {0} KI-Verkehr");
            A(d, "srvdlg.pwd_yes", "Passwort aktiv");
            A(d, "srvdlg.pwd_no", "Kein Passwort");
            A(d, "srvdlg.line_ports", "Ports     : UDP/TCP {0} | HTTP {1}");
            A(d, "srvdlg.line_mode_ai", "Session   : Endloses KI-Freies Fahren");
            A(d, "srvdlg.line_mode_ac", "Session   : {0} (Train {1}m / Qual {2}m / Ren {3} Rd.)");
            A(d, "srvdlg.line_rules", "Physik    : Reif {0}% | Sprit {1}% | Schad {2}% | Raus {3} | Wetter {4}");
            A(d, "srvdlg.line_assists", "Hilfen    : ABS({0}) / TC({1}) / Stab({2}) / Kup({3}) / Aut({4}) / Heiz({5})");
            A(d, "srvdlg.line_engine", "Engine    : {0}");
            A(d, "srvdlg.engine_ai", "AssettoServer KI ({0}, {1} KI, CSP nötig)");
            A(d, "srvdlg.engine_ac", "Offizieller acServer.exe (Nur Menschen)");
            A(d, "srvdlg.line_content", "Benötigt  : {0}");
            A(d, "srvdlg.cars_header", "Erlaubte Fahrzeuge ({0}):");
            A(d, "srvdlg.btn_ok", "Server Starten");

            return d;
        }

        private static Dictionary<string, string> BuildIt()
        {
            Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.Ordinal);
            A(d, "app.title", "Launcher Steam e LAN per Assetto Corsa v{0}");
            A(d, "app.sidebar_sub", "AC LAN Launcher v{0}");
            A(d, "nav.home", "  Home · Giocatore Singolo");
            A(d, "nav.mods", "  Gestione e Sfoglia MOD");
            A(d, "nav.lan", "  Multigiocatore LAN (Entra/Crea)");
            A(d, "nav.settings", "  Impostazioni Launcher");
            A(d, "side.launch_steam", "Avvia tramite Steam");
            A(d, "side.launch_orig", "Launcher AC Originale");
            A(d, "side.drag_hint", "Trascina pacchetti MOD / AI / CSP qui");
            A(d, "status.detecting", "Rilevamento gioco...");
            A(d, "status.detected", "● Assetto Corsa Rilevato (Steam)");
            A(d, "status.not_found", "● Cartella gioco non trovata. Impostala nelle Impostazioni.");
            A(d, "top.ip_banner", "IP LAN Locale: {0}");

            A(d, "origin.base", "Base");
            A(d, "origin.dlc", "DLC");
            A(d, "origin.mod", "MOD");
            A(d, "origin.filter_all", "Tutte le origini");
            A(d, "origin.filter_base", "Solo Gioco Base");
            A(d, "origin.filter_dlc", "Solo DLC Ufficiali");
            A(d, "origin.filter_mod", "Solo MOD Utente");
            A(d, "legend.prefix", "Legenda:");
            A(d, "legend.base", "Base");
            A(d, "legend.dlc", "DLC Uff.");
            A(d, "legend.mod", "MOD Utente");
            A(d, "car.missing_local", "{0} (Non installata)");

            A(d, "common.not_configured", "Non imp.");
            A(d, "common.available", "Disponibile");
            A(d, "common.not_found", "Non trovato");
            A(d, "common.tip", "Avviso");
            A(d, "common.error", "Errore");
            A(d, "common.warning", "Attenzione");
            A(d, "common.cancel", "Annulla");
            A(d, "common.close", "Chiudi");
            A(d, "common.unknown", "Sconosciuto");
            A(d, "common.yes", "Sì");
            A(d, "common.no", "No");
            A(d, "common.on", "On");
            A(d, "common.off", "Off");
            A(d, "common.ok_status", "OK");
            A(d, "common.missing", "Mancante");

            A(d, "btn.game_running_close", "Gioco in corso (Clicca per chiudere)");
            A(d, "btn.game_running_short", "In corso (Clicca p/ chiudere)");

            A(d, "home.card_drive", "Auto, Pista e Sessione");
            A(d, "home.lbl_car", "Scegli Auto");
            A(d, "home.lbl_skin", "Livrea (Skin)");
            A(d, "home.lbl_track", "Scegli Pista / Circuito");
            A(d, "home.lbl_mode", "Modalità Sessione");
            A(d, "home.mode.0", "Giro Veloce (Hotlap)");
            A(d, "home.mode.1", "Prove Libere (Practice)");
            A(d, "home.mode.2", "Gara Sprint");
            A(d, "home.mode.3", "Gara (Race)");
            A(d, "home.mode.4", "Weekend Completo (Prove + Qualifiche + Gara)");
            A(d, "home.lbl_practice_min", "Prove (min)");
            A(d, "home.lbl_qualify_min", "Qualif. (min)");
            A(d, "home.lbl_race_laps", "Giri Gara");
            A(d, "home.lbl_ai_count", "Avversari IA");
            A(d, "home.lbl_ai_level", "Livello IA (%)");
            A(d, "home.lbl_weather", "Meteo");
            A(d, "home.weather.0", "3_clear (Sereno)");
            A(d, "home.weather.1", "4_mid_clear (Poco nuvoloso)");
            A(d, "home.weather.2", "5_light_clouds (Nubi sparse)");
            A(d, "home.weather.3", "6_mid_clouds (Nuvoloso)");
            A(d, "home.weather.4", "7_heavy_clouds (Coperto)");
            A(d, "home.lbl_time", "Orario");
            A(d, "home.time.0", "09:30 (Mattina)");
            A(d, "home.time.1", "13:00 (Mezzogiorno)");
            A(d, "home.time.2", "16:30 (Pomeriggio)");
            A(d, "home.time.3", "17:45 (Tramonto)");
            A(d, "home.btn_start", "Avvia Giocatore Singolo (acs.exe)");
            A(d, "home.card_rules", "Difficoltà, Aiuti e Realismo");
            A(d, "home.lbl_abs", "Freni ABS");
            A(d, "home.lbl_tc", "Controllo Trazione (TC)");
            A(d, "home.assist.0", "Disattivato (Off)");
            A(d, "home.assist.1", "Di Fabbrica (Factory)");
            A(d, "home.assist.2", "Forzato (On)");
            A(d, "home.lbl_tyre_wear", "Usura Gomme (%) [0=Off]");
            A(d, "home.lbl_fuel_rate", "Consumo Carburante (%) [0=Off]");
            A(d, "home.lbl_damage", "Danni Meccanici (%) [0=Off]");
            A(d, "home.lbl_tyres_out", "Ruote fuori pista consentite");
            A(d, "home.chk_penalties", "Attiva Penalità Limiti Pista");
            A(d, "home.chk_stability", "Attiva Controllo Stabilità");
            A(d, "home.chk_autoclutch", "Attiva Frizione Automatica");
            A(d, "home.chk_autoshifter", "Attiva Cambio Automatico");
            A(d, "home.chk_blankets", "Attiva Termocoperte Gomme");
            A(d, "home.lbl_presets", "Preset Rapidi:");
            A(d, "home.btn_preset_gamer", "Principiante");
            A(d, "home.btn_preset_balanced", "Standard");
            A(d, "home.btn_preset_pro", "Hardcore Pro");
            A(d, "home.btn_rescan", "Riesegui Scansione Auto & Piste");
            A(d, "home.rescan_done_msg", "Scansione completata: {0} auto e {1} piste trovate.");
            A(d, "home.rescan_done_title", "Scansione Completata");
            A(d, "home.card_stats", "Statistiche Libreria Contenuti");
            A(d, "home.stats_text", "Percorso: {0}    |    Server (acServer.exe): {1}\r\nAuto: {2} totali (Base {3} / DLC {4} / MOD {5})    |    Piste: {6} layout (Base {7} / DLC {8} / MOD {9})");

            A(d, "mods.card_list", "MOD Utente Installate (Installa, Esporta, Elimina)");
            A(d, "mods.drop_banner", "Trascina pacchetti MOD / AssettoServer / CSP (.zip/.7z/.rar) qui o clicca");
            A(d, "mods.filter.0", "Tutte MOD");
            A(d, "mods.filter.1", "Solo Auto");
            A(d, "mods.filter.2", "Solo Piste");
            A(d, "mods.btn_export", "Esporta ZIP");
            A(d, "mods.btn_open_folder", "Apri Cartella");
            A(d, "mods.btn_delete", "Elimina MOD");
            A(d, "mods.col_type", "Tipo");
            A(d, "mods.col_name", "Nome MOD");
            A(d, "mods.col_id", "ID Cartella");
            A(d, "mods.col_author", "Autore");
            A(d, "mods.type_car", "MOD Auto");
            A(d, "mods.type_track", "MOD Pista");
            A(d, "mods.type_car_patch", "Patch/Skin Auto");
            A(d, "mods.type_track_patch", "Patch Pista");
            A(d, "mods.author_patch", "Pacchetto Patch");
            A(d, "mods.author_unknown", "Sconosciuto");
            A(d, "mods.count_initial", "0 MOD trovate (Protezione: Gioco Base e DLC protetti)");
            A(d, "mods.count_fmt", "{0} MOD utente ({1} mostrate) | Usa Ctrl/Shift per esportare in ZIP");
            A(d, "mods.card_sites", "Siti Popolari di MOD per AC");
            A(d, "mods.site.0.title", "Overtake.gg (RaceDepartment)");
            A(d, "mods.site.0.desc", "La più grande community AC: auto, piste, livree e app");
            A(d, "mods.site.1.title", "Assetto World");
            A(d, "mods.site.1.desc", "Download rapidi senza registrazione per auto e piste");
            A(d, "mods.site.2.title", "Vosán (Drift)");
            A(d, "mods.site.2.desc", "Pacchetti drift, touge e piste dedicate al drifting");
            A(d, "mods.site.3.title", "Shutoko Revival Project (SRP)");
            A(d, "mods.site.3.desc", "Celebre autostrada di Tokyo per multiplayer e traffico IA");
            A(d, "mods.site.4.title", "Race Sim Studio (RSS)");
            A(d, "mods.site.4.desc", "MOD di alta precisione F1, GT3 e monoposto");
            A(d, "mods.site.5.title", "VRC Modding Team");
            A(d, "mods.site.5.desc", "MOD endurance, prototipi e formula storiche");
            A(d, "mods.site.6.title", "Assetto Corsa Club");
            A(d, "mods.site.6.desc", "Selezione classica di auto e piste gratuite");
            A(d, "mods.open_browser_err", "Impossibile aprire il browser:\r\n{0}");
            A(d, "mods.ofd_title", "Seleziona archivio MOD di Assetto Corsa");
            A(d, "mods.ofd_filter", "Archivi MOD (*.zip;*.7z;*.rar)|*.zip;*.7z;*.rar|Archivi ZIP (*.zip)|*.zip");
            A(d, "mods.export_none", "Seleziona almeno 1 MOD dall'elenco (usa Ctrl/Shift).");
            A(d, "mods.export_dir_missing", "La cartella del MOD non esiste più. Aggiorna l'elenco.");
            A(d, "mods.export_sfd_title", "Esporta ZIP MOD (gli amici possono trascinarlo nel launcher)");
            A(d, "mods.export_sfd_filter", "Archivio ZIP (*.zip)|*.zip");
            A(d, "mods.export_ok_msg", "Esportate {0} MOD in:\r\n{1}\r\n\r\nGli amici possono trascinare questo ZIP nel launcher!\r\nAprire la cartella?");
            A(d, "mods.export_ok_title", "Esportazione Riuscita");
            A(d, "mods.export_err_msg", "Errore esportazione ZIP:\r\n{0}");
            A(d, "mods.export_err_title", "Errore Esportazione");
            A(d, "mods.open_none", "Seleziona prima una MOD.");
            A(d, "mods.del_none", "Seleziona prima la MOD da eliminare.");
            A(d, "mods.del_confirm_msg", "Eliminare definitivamente questa MOD?\r\n\r\nTipo: {0}\r\nNome: {1}\r\nPercorso: {2}");
            A(d, "mods.del_confirm_title", "Conferma Eliminazione");
            A(d, "mods.del_done_msg", "MOD eliminata: {0}");
            A(d, "mods.del_done_title", "Eliminata");
            A(d, "mods.del_err_msg", "Errore eliminazione (chiudi prima il gioco):\r\n{0}");
            A(d, "mods.del_err_title", "Errore Eliminazione");

            A(d, "lan.tab_join", "  Entra in Stanza LAN  ");
            A(d, "lan.tab_host", "  Crea Stanza LAN (Server)  ");
            A(d, "join.card_list", "Stanze LAN Rilevate (Mostra MOD / DLC richiesti)");
            A(d, "join.btn_refresh", "Aggiorna Stanze");
            A(d, "join.btn_refreshing", "Ricerca...");
            A(d, "join.col_room", "Nome Stanza");
            A(d, "join.col_ip", "IP Host");
            A(d, "join.col_port", "Porta");
            A(d, "join.col_track", "Pista");
            A(d, "join.col_tags", "MOD / DLC Richiesti");
            A(d, "join.col_cars", "ID Auto");
            A(d, "join.col_pwd", "Pass");
            A(d, "join.card_direct", "Entra / Connessione Diretta (LAN / Radmin VPN / ZeroTier)");
            A(d, "join.chk_autoshifter", "Attiva Cambio Automatico all'ingresso");
            A(d, "join.lbl_ip", "Indirizzo IP Host");
            A(d, "join.lbl_port", "Porta Gioco");
            A(d, "join.lbl_http_port", "Porta HTTP");
            A(d, "join.btn_probe", "Verifica Stanza (HTTP)");
            A(d, "join.lbl_pwd", "Password (se presente)");
            A(d, "join.lbl_car", "Scegli Auto (con icone Base / DLC / MOD)");
            A(d, "join.btn_join", "Entra Direttamente (acs.exe)");
            A(d, "join.detail_default", "Suggerimento: Clicca una stanza sopra o inserisci l'IP e premi 'Verifica Stanza (HTTP)'.\r\nPer le stanze [Traffico IA], basta installare CSP col pulsante a destra!");
            A(d, "join.btn_ai_guide", "Guida Stanza IA: Installa CSP");
            A(d, "join.searching_detail", "Ricerca stanze nella rete LAN in corso...");
            A(d, "join.refresh_found", "Fatto! Trovate {0} stanze LAN. Selezionane una sopra ed entra.");
            A(d, "join.refresh_none", "Nessuna stanza rilevata. Controlla firewall o usa 'Verifica Stanza'.");
            A(d, "join.selected_fmt", "Stanza: {0} | Pista: {1} | Max: {2}\r\nContenuti: {3}");
            A(d, "join.probe_enter_ip", "Inserisci l'indirizzo IP dell'Host.");
            A(d, "join.probe_unknown_room", "Stanza Sconosciuta");
            A(d, "join.probe_ok_fmt", "Riuscito! Stanza: {0} | Pista: {1} | Giocatori: {2}/{3}\r\nContenuti: {4}");
            A(d, "join.probe_fail_detail", "Verifica fallita: impossibile raggiungere {0}:{1}");
            A(d, "join.probe_fail_msg", "Impossibile verificare la stanza:\r\n{0}");
            A(d, "join.probe_fail_title", "Verifica Fallita");
            A(d, "join.select_car", "Seleziona un'auto.");
            A(d, "join.missing_car_msg", "Auto '{0}' non installata qui. Continuare comunque?");
            A(d, "join.missing_car_title", "Auto Mancante");
            A(d, "join.unreachable_msg", "Impossibile connettersi a http://{0}:{1}/INFO.\r\nVerifica:\r\n1. Server attivo\r\n2. Porte sbloccate sul firewall\r\n3. IP corretto\r\n\r\nProvare lo stesso?");
            A(d, "join.unreachable_title", "Server Irraggiungibile");
            A(d, "room.base_only", "Solo Gioco Base");
            A(d, "room.tag_track_prefix", "Pista:");
            A(d, "room.tag_ai_prefix", "[Traffico IA·CSP] ");

            A(d, "host.card_room", "Info Stanza, Pista e Auto Consentite");
            A(d, "host.lbl_room_name", "Nome Stanza");
            A(d, "host.default_room_name", "Stanza AC LAN di {0}");
            A(d, "host.lbl_max_clients", "Max Giocatori");
            A(d, "host.chk_use_pwd", "Usa Password");
            A(d, "host.chk_show_pwd", "Mostra");
            A(d, "host.lbl_track", "Scegli Pista / Layout");
            A(d, "host.lbl_port", "Porta UDP/TCP");
            A(d, "host.lbl_http_port", "Porta HTTP");
            A(d, "host.lbl_weather", "Meteo");
            A(d, "host.lbl_time", "Orario");
            A(d, "host.lbl_cars", "Auto Consentite (clicca per selezionare, cerca e filtra)");
            A(d, "host.mod_warn_has", "Scelte: {0} auto | ⚠ Include MOD — gli amici devono installarle");
            A(d, "host.mod_warn_clean", "Scelte: {0} auto | Solo Gioco Base / DLC Ufficiali");
            A(d, "host.card_rules", "Sessioni, Traffico IA e Regole Fisiche");
            A(d, "host.lbl_mode", "Modalità Sessione");
            A(d, "host.mode.0", "Prove Libere");
            A(d, "host.mode.1", "Gara Sprint");
            A(d, "host.mode.2", "Prove + Gara");
            A(d, "host.mode.3", "Weekend Completo (Pr + Qual + Gara)");
            A(d, "host.lbl_practice", "Prove(m)");
            A(d, "host.lbl_qualify", "Qual(m)");
            A(d, "host.lbl_laps", "Giri");
            A(d, "host.lbl_abs", "Regola ABS");
            A(d, "host.lbl_tc", "Regola TC");
            A(d, "host.assist.0", "Vietato (0)");
            A(d, "host.assist.1", "Fabbrica (1)");
            A(d, "host.assist.2", "Forzato (2)");
            A(d, "host.lbl_tyre_wear", "Gomme(%)");
            A(d, "host.lbl_fuel_rate", "Carbur.(%)");
            A(d, "host.lbl_damage", "Danni(%)");
            A(d, "host.lbl_tyres_out", "Ruote Fuori");
            A(d, "host.chk_stability", "Stabilità");
            A(d, "host.chk_autoclutch", "Friz. Auto");
            A(d, "host.chk_autoshifter", "Cambio Auto");
            A(d, "host.chk_blankets", "Termoc.");
            A(d, "host.lbl_engine", "Motore Server");
            A(d, "host.engine.0", "acServer Ufficiale (Umani)");
            A(d, "host.engine.1", "AssettoServer (Traffico IA + CSP)");
            A(d, "host.lbl_ai_diff", "Livello IA");
            A(d, "host.ai_diff.0", "Principiante (65 km/h)");
            A(d, "host.ai_diff.1", "Standard (95 km/h)");
            A(d, "host.ai_diff.2", "Avanzato (125 km/h)");
            A(d, "host.ai_diff.3", "Hardcore (155 km/h)");
            A(d, "host.lbl_ai_count", "Num IA");
            A(d, "host.ai_status_off", "Solo umani. Traffico IA? Clicca 'Guida IA' a destra →");
            A(d, "host.ai_status_no_srv", "⚠ AssettoServer non legato! Clicca 'Guida IA' a destra →");
            A(d, "host.ai_status_no_csp", "⚠ Server pronto, manca CSP locale! Pulsante a destra →");
            A(d, "host.ai_status_no_trk", "⚠ Pista senza linea IA (fast_lane.ai). Scegli Base/DLC/SRP-AI");
            A(d, "host.ai_status_ready", "✔ Traffico IA pronto (Prove infinite attive automaticamente)");
            A(d, "host.btn_ai_guide", "Guida IA / Importa 1-Clic");
            A(d, "host.btn_start_srv", "Avvia Server LAN");
            A(d, "host.btn_stop_srv", "Ferma");
            A(d, "host.btn_join_own", "Entra da Host");
            A(d, "host.card_console", "Auto Host & Console Server");
            A(d, "host.lbl_my_car", "La Mia Auto:");
            A(d, "host.btn_copy_ip", "Copia mio IP LAN ({0})");
            A(d, "host.log_copied_ip", "[Info] IP LAN copiato: {0}");
            A(d, "host.log_waiting", "In attesa di avviare il server...\r\nClicca 'Avvia Server LAN' per confermare, avviare e trasmettere.\r\n");
            A(d, "host.log_cleaned_procs", "[Sistema] Chiusi {0} vecchi processi server.");
            A(d, "host.log_starting", "[Sistema] Avvio stanza LAN: {0} (Porte {1}/{2})");
            A(d, "host.log_stopped", "[Sistema] Server arrestato.");
            A(d, "host.log_beacon_on", "[Sistema] Trasmissione LAN attiva. IP: {0}");
            A(d, "host.log_tags", "[Sistema] Contenuti: {0}");
            A(d, "host.log_hint_dotnet", "[Aiuto] ASP.NET Core Runtime 8.0 mancante! Vedi Passo 2 nella Guida IA.");
            A(d, "host.log_hint_spline", "[Aiuto] Pista senza linea IA (ai\\fast_lane.ai)!");
            A(d, "host.log_hint_port", "[Aiuto] Porta occupata (10048). Riprova o cambia le porte.");

            A(d, "set.card_main", "Impostazioni Globali Launcher");
            A(d, "set.lbl_ac_path", "Cartella Assetto Corsa (contiene acs.exe)");
            A(d, "set.btn_browse", "Sfoglia...");
            A(d, "set.btn_autodetect", "Rileva Percorso Steam");
            A(d, "set.lbl_player_name", "Nome Pilota (Driver)");
            A(d, "set.lbl_team_name", "Team");
            A(d, "set.lbl_steam_guid", "Steam64 ID / GUID (Opzionale)");
            A(d, "set.lbl_language", "Lingua / Language");
            A(d, "set.lbl_theme", "Tema UI (Cambio Immediato)");
            A(d, "set.theme.0", "Modalità Scura (Dark)");
            A(d, "set.theme.1", "Modalità Chiara (Light)");
            A(d, "set.lbl_port", "Porta UDP/TCP predefinita");
            A(d, "set.lbl_http_port", "Porta HTTP predefinita");
            A(d, "set.lbl_as_path", "Percorso AssettoServer.exe (Traffico IA · Importa ZIP)");
            A(d, "set.btn_browse_short", "Sfoglia");
            A(d, "set.btn_import_as", "Importa");
            A(d, "set.btn_ai_guide", "Guida IA");
            A(d, "set.chk_confirm_mod", "Chiedi conferma prima di installare pacchetti MOD");
            A(d, "set.chk_confirm_host", "Chiedi conferma prima di avviare il server LAN");
            A(d, "set.btn_save", "Salva Tutto");
            A(d, "set.btn_restore", "Ripristina Predefiniti");
            A(d, "set.btn_open_cfg", "Cartella Config Gioco");
            A(d, "set.btn_open_game", "Cartella Gioco");
            A(d, "set.card_diag", "Diagnostica Rete & Firewall");
            A(d, "set.btn_firewall", "Consenti Porte LAN Firewall (Admin)");
            A(d, "set.btn_run_diag", "Aggiorna Diagnostica Rete e File");
            A(d, "set.restore_confirm_msg", "Ripristinare tutte le impostazioni predefinite?\r\n(Porte, regole, avvisi, tema e lingua di sistema; nessun file di gioco o MOD verrà eliminato)");
            A(d, "set.restore_confirm_title", "Ripristina");
            A(d, "set.restore_done_msg", "Impostazioni predefinite ripristinate!");
            A(d, "set.restore_done_title", "Fatto");
            A(d, "set.fbd_desc", "Scegli la cartella di Assetto Corsa (con acs.exe)");
            A(d, "set.detect_ok_msg", "Percorso rilevato:\r\n{0}");
            A(d, "set.detect_ok_title", "Trovato");
            A(d, "set.detect_fail_msg", "Impossibile rilevare da Steam. Scegli manualmente.");
            A(d, "set.detect_fail_title", "Non Trovato");
            A(d, "set.save_ok_msg", "Impostazioni salvate!");
            A(d, "set.save_ok_title", "Salvato");
            A(d, "set.fw_ok_msg", "Regole Firewall di Windows aggiunte (9600 / 8081 / 45678)!");
            A(d, "set.fw_ok_title", "Fatto");
            A(d, "set.fw_err_msg", "Errore regole firewall:\r\n{0}");

            A(d, "diag.sec_net", "=== Interfacce di Rete (IPv4) ===");
            A(d, "diag.sec_dpi", "=== Schermo e Scala DPI ===");
            A(d, "diag.dpi_line", "  DPI Finestra  : {0} DPI ({1}% · Vettoriale Per-Monitor V2)");
            A(d, "diag.sec_files", "=== Controllo File Gioco ===");
            A(d, "diag.appid_auto", "Creato all'avvio");
            A(d, "diag.cars_count", "  Auto          : {0}");
            A(d, "diag.tracks_count", "  Piste         : {0}");
            A(d, "diag.mods_count", "  MOD Utente    : {0}");
            A(d, "diag.sec_ai", "=== Ambiente Traffico IA ===");
            A(d, "diag.as_ok", "OK (Configurato)");
            A(d, "diag.as_no", "Non installato");
            A(d, "diag.csp_ok", "OK (dwrite.dll presente)");
            A(d, "diag.csp_no", "Mancante (Richiesto p/ IA)");
            A(d, "diag.sec_tips", "=== Consigli Multigiocatore ===");
            A(d, "diag.tip1", "1. Stessa LAN/Wi-Fi: Avvia il server e apparirà agli amici.");
            A(d, "diag.tip2", "2. VPN Remota: Usa Radmin VPN o ZeroTier e Verifica IP.");
            A(d, "diag.tip3", "3. Problemi? Clicca 'Consenti Porte LAN Firewall' sopra.");
            A(d, "diag.tip4", "4. Traffico IA: Apri 'Guida IA' per configurare in 1 clic.");

            A(d, "msg.select_car_track", "Seleziona prima un'auto e una pista.");
            A(d, "msg.need_acs_msg", "acs.exe non trovato. Imposta il percorso nelle Impostazioni.");
            A(d, "msg.need_acs_title", "Gioco Non Trovato");
            A(d, "msg.steam_call_err", "Errore avvio Steam:\r\n{0}");
            A(d, "msg.launch_fail_title", "Errore Avvio");
            A(d, "msg.no_orig_exe", "AssettoCorsa.exe non trovato.");
            A(d, "msg.steam_not_running_msg", "Steam non è in esecuzione!\r\nAssetto Corsa richiede Steam attivo.\r\n\r\n[Sì] Avvia comunque | [No] Apri prima Steam");
            A(d, "msg.steam_not_running_title", "Steam Chiuso");
            A(d, "msg.acs_launch_err", "Errore acs.exe:\r\n{0}");
            A(d, "msg.close_game_err", "Errore chiusura gioco:\r\n{0}");
            A(d, "msg.folder_missing", "Cartella inesistente: {0}");
            A(d, "msg.7z_missing", "7-Zip mancante. Supporto nativo solo per .zip.");
            A(d, "msg.archive_unrecognized_msg", "Nessun [MOD], [AssettoServer] o [CSP] riconosciuto.\r\nScarica assetto-server-win-x64.zip per Windows.");
            A(d, "msg.archive_unrecognized_title", "Archivio Sconosciuto");
            A(d, "msg.mod_install_ok_msg", "Installazione completata! {0} elemento/i installato/i.");
            A(d, "msg.mod_install_ok_title", "Installato");
            A(d, "msg.unsupported_archive_title", "Formato Non Supportato");
            A(d, "msg.archive_err_msg", "Errore estrazione:\r\n{0}");
            A(d, "msg.archive_err_title", "Errore");

            A(d, "ai.net_embedded", "Runtime Integrato (Self-Contained)");
            A(d, "ai.net_old", "Solo versione vecchia ({0}); serve .NET 8.0");
            A(d, "ai.net_none", "Microsoft.AspNetCore.App 8.0 mancante");
            A(d, "ai.as_confirm_msg", "[AssettoServer IA] rilevato:\r\n{0}\r\n\r\nEstrarre in cartella isolata e collegare?\r\n{1}");
            A(d, "ai.as_confirm_title", "AssettoServer Rilevato");
            A(d, "ai.as_done_msg", "AssettoServer installato!\r\n\r\nPercorso: {0}\r\n1. Tutti devono avere [CSP].\r\n2. Se si chiude subito, installa .NET 8 al Passo 2.");
            A(d, "ai.as_done_title", "AssettoServer Pronto");
            A(d, "ai.csp_game_running", "acs.exe è aperto. Chiudi il gioco prima di installare CSP!");
            A(d, "ai.csp_game_running_title", "Chiudi il Gioco");
            A(d, "ai.csp_confirm_msg", "[CSP (Custom Shaders Patch)] rilevato:\r\n{0}\r\n\r\nInstallare dwrite.dll + extension in AC?\r\n{1}");
            A(d, "ai.csp_confirm_title", "CSP Rilevato");
            A(d, "ai.csp_done_msg", "CSP installato! Condividi questo ZIP con gli amici.");
            A(d, "ai.csp_done_title", "CSP Installato");
            A(d, "ai.as_wrong_os_msg", "Trovato in Download:\r\n{0}\r\n\r\nVersione Linux/macOS! Scarica [assetto-server-win-x64.zip].");
            A(d, "ai.as_wrong_os_title", "OS Errato");
            A(d, "ai.as_found_msg", "Trovato:\r\n{0}\r\n\r\n[Sì] Installa auto (Consigliato)\r\n[No] Sfoglia\r\n[Annulla] Indietro");
            A(d, "ai.as_found_title", "AssettoServer Trovato");
            A(d, "ai.as_ofd_auto", "Scegli assetto-server-win-x64.zip (o AssettoServer.exe)");
            A(d, "ai.as_ofd_manual", "Scegli AssettoServer.exe o archivio (.zip/.7z/.rar)");
            A(d, "ai.as_ofd_filter", "AssettoServer (*.zip;*.7z;*.rar;AssettoServer.exe)|*.zip;*.7z;*.rar;AssettoServer.exe|EXE (*.exe)|*.exe|Tutti (*.*)|*.*");
            A(d, "ai.as_conflict_msg", "⚠ Non estrarre AssettoServer nella cartella di AC! Trascina lo ZIP qui per isolarlo.");
            A(d, "ai.as_conflict_title", "Conflitto Cartella");
            A(d, "ai.as_bind_ok_msg", "Percorso AssettoServer collegato:\r\n{0}");
            A(d, "ai.as_bind_ok_title", "Collegato");
            A(d, "ai.csp_found_msg", "CSP trovato:\r\n{0}\r\n\r\n[Sì] Installa in AC\r\n[No] Sfoglia\r\n[Annulla] Indietro");
            A(d, "ai.csp_found_title", "CSP Trovato");
            A(d, "ai.csp_ofd_title", "Scegli archivio CSP (lights-patch-*.zip) o dwrite.dll");
            A(d, "ai.csp_ofd_filter", "CSP o dwrite.dll (*.zip;*.7z;*.rar;dwrite.dll)|*.zip;*.7z;*.rar;dwrite.dll|Tutti (*.*)|*.*");
            A(d, "ai.csp_incomplete_msg", "Cartella 'extension' assente vicino a dwrite.dll. Scegli lo ZIP completo!");
            A(d, "ai.csp_incomplete_title", "File Incompleti");
            A(d, "ai.join_need_csp_msg", "Questa stanza usa [Traffico IA] ma manca CSP (dwrite.dll)!\r\n\r\n[Sì] Apri Guida CSP\r\n[No] Entra comunque\r\n[Annulla] Indietro");
            A(d, "ai.join_need_csp_title", "CSP Richiesto");

            A(d, "host.need_as_msg", "Hai scelto [AssettoServer (Traffico IA)], ma non è configurato.\r\n\r\n[Sì] Apri Guida IA\r\n[No] Cerca AssettoServer.exe");
            A(d, "host.need_as_title", "Server IA Mancante");
            A(d, "host.no_acserver_msg", "server\\acServer.exe mancante. Verifica i file su Steam.");
            A(d, "host.no_acserver_title", "Server Mancante");
            A(d, "host.select_track", "Scegli una pista.");
            A(d, "host.no_spline_msg", "La pista [{0}] non ha linea IA (ai\\fast_lane.ai).\r\n[No] per cambiare, [Sì] per provare comunque.");
            A(d, "host.no_spline_title", "Linea IA Mancante");
            A(d, "host.select_car", "Seleziona almeno 1 auto.");
            A(d, "host.enter_pwd", "Password attiva: inseriscila o disattivala.");
            A(d, "host.start_err_msg", "Errore avvio server:\r\n{0}");

            A(d, "aiguide.title", "Guida Traffico IA (AssettoServer) - Installazione 1-Clic");
            A(d, "aiguide.banner_title", "Guida Traffico IA (AssettoServer)");
            A(d, "aiguide.banner_sub", "Segui i 3 passi con [Scansiona / Installa] per configurare tutto in automatico:");
            A(d, "aiguide.status_head", "Controllo live ambiente IA (Tutto verde = Pronto):");
            A(d, "aiguide.btn_refresh", "Ricontrolla");
            A(d, "aiguide.chk1_ok", "✔ [Host] 1. AssettoServer: Pronto ({0})");
            A(d, "aiguide.chk1_no", "✖ [Host] 1. AssettoServer: Mancante (Scarica win-x64.zip e usa Passo 1)");
            A(d, "aiguide.chk2_ok", "✔ [Host] 2. Runtime .NET 8: Pronto ({0})");
            A(d, "aiguide.chk2_no", "⚠ [Host] 2. Runtime .NET 8: {0} (Installa al Passo 2 se crasha)");
            A(d, "aiguide.chk3_ok", "✔ [Tutti] 3. CSP (dwrite.dll + extension): Installato (Anche gli amici)");
            A(d, "aiguide.chk3_no", "✖ [Tutti] 3. CSP (Custom Shaders Patch): Mancante (Passo 3)");
            A(d, "aiguide.chk4_none", "• [Pista] 4. Linea IA: Nessuna pista scelta in Host");
            A(d, "aiguide.chk4_ok", "✔ [Pista] 4. Linea IA (fast_lane.ai): [{0}] supporta IA");
            A(d, "aiguide.chk4_no", "⚠ [Pista] 4. Linea IA: [{0}] senza IA — scegli Base/DLC/SRP-AI");
            A(d, "aiguide.s1_title", "[Passo 1 · Solo Host] Installa AssettoServer");
            A(d, "aiguide.s1_desc", "1) Scarica assetto-server-win-x64.zip (fuori dalla cartella AC).\r\n2) Clicca [2. Scansiona / Installa] per estrarre e configurare.");
            A(d, "aiguide.s1_btn_dl", "1. Scarica (win-x64.zip) ↗");
            A(d, "aiguide.s1_btn_auto", "2. Scansiona / Installa 1-Clic");
            A(d, "aiguide.s1_btn_pick", "Scegli exe");
            A(d, "aiguide.s1_btn_open", "Cartella Server");
            A(d, "aiguide.s2_title", "[Passo 2 · Solo Host] Verifica ASP.NET Core Runtime 8.0");
            A(d, "aiguide.s2_desc", "AssettoServer richiede .NET 8. Se giallo sopra, installa Windows [Hosting Bundle]\r\no [x64] da Microsoft e clicca Ricontrolla.");
            A(d, "aiguide.s2_btn_dl", "Scarica .NET 8 ↗");
            A(d, "aiguide.s3_title", "[Passo 3 · Host + Amici] Installa CSP");
            A(d, "aiguide.s3_desc", "1) Tutti devono avere CSP! Scarica lights-patch-*.zip su acstuff.club.\r\n2) Clicca [2. Scansiona / Installa CSP] per configurare AC.");
            A(d, "aiguide.s3_btn_dl", "1. Sito CSP ↗");
            A(d, "aiguide.s3_btn_auto", "2. Scansiona / Installa CSP");
            A(d, "aiguide.s3_btn_open", "Cartella AC");
            A(d, "aiguide.s4_title", "[Passo 4 · Avvio & Partecipazione]");
            A(d, "aiguide.s4_desc", "1) Clicca [Passa a Modalità IA], scegli pista con linea IA e auto;\r\n2) Avvia il server ed entra. Gli amici installano CSP + stesse MOD!");
            A(d, "aiguide.foot_tip", "Consiglio: Puoi trascinare qualsiasi ZIP MOD/CSP sulla finestra principale!");
            A(d, "aiguide.btn_switch_ai", "Passa a Modalità IA");

            A(d, "moddlg.title", "MOD Rilevata - Conferma");
            A(d, "moddlg.head", "Installare archivio: {0}?");
            A(d, "moddlg.target", "Destinazione: {0}");
            A(d, "moddlg.col_type", "Tipo");
            A(d, "moddlg.col_name", "Nome");
            A(d, "moddlg.col_id", "ID Cartella");
            A(d, "moddlg.col_author", "Autore");
            A(d, "moddlg.col_status", "Stato");
            A(d, "moddlg.status_overwrite", "Sovrascrivi");
            A(d, "moddlg.status_new", "Nuovo");
            A(d, "moddlg.btn_ok", "Installa MOD");

            A(d, "srvdlg.title", "Conferma Avvio Server");
            A(d, "srvdlg.head", "Avviare il server LAN locale ora?");
            A(d, "srvdlg.sub_ai", "Avvierà AssettoServer (Traffico IA) e annuncerà su LAN:");
            A(d, "srvdlg.sub_ac", "Avvierà acServer.exe ufficiale e annuncerà su LAN:");
            A(d, "srvdlg.line_room", "Stanza    : {0}");
            A(d, "srvdlg.line_ip", "IP Locale : {0}");
            A(d, "srvdlg.line_track", "Pista     : [{0}] {1}");
            A(d, "srvdlg.line_players", "Posti/Pwd : Max {0} gioc.{1} | {2}");
            A(d, "srvdlg.line_players_ai", " + {0} auto IA");
            A(d, "srvdlg.pwd_yes", "Con Password");
            A(d, "srvdlg.pwd_no", "Senza Password");
            A(d, "srvdlg.line_ports", "Porte     : UDP/TCP {0} | HTTP {1}");
            A(d, "srvdlg.line_mode_ai", "Sessione  : Prove Libere IA Infinite");
            A(d, "srvdlg.line_mode_ac", "Sessione  : {0} (Pr {1}m / Qual {2}m / Gara {3} giri)");
            A(d, "srvdlg.line_rules", "Fisica    : Gomme {0}% | Carb {1}% | Danni {2}% | Fuori {3} | Meteo {4}");
            A(d, "srvdlg.line_assists", "Aiuti     : ABS({0}) / TC({1}) / Stab({2}) / Friz({3}) / Camb({4}) / Term({5})");
            A(d, "srvdlg.line_engine", "Motore    : {0}");
            A(d, "srvdlg.engine_ai", "AssettoServer Traffico IA ({0}, {1} IA, CSP richiesto)");
            A(d, "srvdlg.engine_ac", "acServer.exe Ufficiale (Solo Umani)");
            A(d, "srvdlg.line_content", "Richiesti : {0}");
            A(d, "srvdlg.cars_header", "Auto Consentite ({0}):");
            A(d, "srvdlg.btn_ok", "Avvia Server");

            return d;
        }

        private static Dictionary<string, string> BuildPtBr()
        {
            Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.Ordinal);
            A(d, "app.title", "Launcher Steam e LAN Assetto Corsa v{0}");
            A(d, "app.sidebar_sub", "AC LAN Launcher v{0}");
            A(d, "nav.home", "  Início · Um Jogador");
            A(d, "nav.mods", "  Gerenciador de MODs");
            A(d, "nav.lan", "  Multijogador LAN (Entrar/Criar)");
            A(d, "nav.settings", "  Configurações");
            A(d, "side.launch_steam", "Iniciar via Steam");
            A(d, "side.launch_orig", "Launcher Original AC");
            A(d, "side.drag_hint", "Solte arquivos MOD / AI / CSP aqui");
            A(d, "status.detecting", "Detectando jogo...");
            A(d, "status.detected", "● Assetto Corsa Detectado (Steam)");
            A(d, "status.not_found", "● Pasta do jogo não encontrada. Defina nas Configurações.");
            A(d, "top.ip_banner", "IP LAN Local: {0}");

            A(d, "origin.base", "Base");
            A(d, "origin.dlc", "DLC");
            A(d, "origin.mod", "MOD");
            A(d, "origin.filter_all", "Todas origens");
            A(d, "origin.filter_base", "Apenas Jogo Base");
            A(d, "origin.filter_dlc", "Apenas DLC Oficial");
            A(d, "origin.filter_mod", "Apenas MODs");
            A(d, "legend.prefix", "Legenda:");
            A(d, "legend.base", "Base");
            A(d, "legend.dlc", "DLC Oficial");
            A(d, "legend.mod", "MOD Usuário");
            A(d, "car.missing_local", "{0} (Não instalado)");

            A(d, "common.not_configured", "Não def.");
            A(d, "common.available", "Disponível");
            A(d, "common.not_found", "Não encontrado");
            A(d, "common.tip", "Aviso");
            A(d, "common.error", "Erro");
            A(d, "common.warning", "Atenção");
            A(d, "common.cancel", "Cancelar");
            A(d, "common.close", "Fechar");
            A(d, "common.unknown", "Desconhecido");
            A(d, "common.yes", "Sim");
            A(d, "common.no", "Não");
            A(d, "common.on", "Lig");
            A(d, "common.off", "Desl");
            A(d, "common.ok_status", "OK");
            A(d, "common.missing", "Ausente");

            A(d, "btn.game_running_close", "Jogo em execução (Clique para fechar)");
            A(d, "btn.game_running_short", "Em execução (Fechar)");

            A(d, "home.card_drive", "Carro, Pista e Sessão");
            A(d, "home.lbl_car", "Escolher Carro");
            A(d, "home.lbl_skin", "Pintura (Skin)");
            A(d, "home.lbl_track", "Escolher Pista / Traçado");
            A(d, "home.lbl_mode", "Modo de Sessão");
            A(d, "home.mode.0", "Volta Rápida (Hotlap)");
            A(d, "home.mode.1", "Treino Livre (Practice)");
            A(d, "home.mode.2", "Corrida Sprint");
            A(d, "home.mode.3", "Corrida (Race)");
            A(d, "home.mode.4", "Fim de Semana (Treino + Classif. + Corrida)");
            A(d, "home.lbl_practice_min", "Treino (min)");
            A(d, "home.lbl_qualify_min", "Classif. (min)");
            A(d, "home.lbl_race_laps", "Voltas");
            A(d, "home.lbl_ai_count", "Rivais IA");
            A(d, "home.lbl_ai_level", "Nível IA (%)");
            A(d, "home.lbl_weather", "Clima");
            A(d, "home.weather.0", "3_clear (Limpo)");
            A(d, "home.weather.1", "4_mid_clear (Poucas nuvens)");
            A(d, "home.weather.2", "5_light_clouds (Nuvens leves)");
            A(d, "home.weather.3", "6_mid_clouds (Nublado)");
            A(d, "home.weather.4", "7_heavy_clouds (Encoberto)");
            A(d, "home.lbl_time", "Horário");
            A(d, "home.time.0", "09:30 (Manhã)");
            A(d, "home.time.1", "13:00 (Meio-dia)");
            A(d, "home.time.2", "16:30 (Tarde)");
            A(d, "home.time.3", "17:45 (Pôr do sol)");
            A(d, "home.btn_start", "Iniciar Um Jogador (acs.exe)");
            A(d, "home.card_rules", "Dificuldade, Assistências e Realismo");
            A(d, "home.lbl_abs", "Freios ABS");
            A(d, "home.lbl_tc", "Controle de Tração (TC)");
            A(d, "home.assist.0", "Desligado (Off)");
            A(d, "home.assist.1", "Fábrica (Factory)");
            A(d, "home.assist.2", "Forçado (On)");
            A(d, "home.lbl_tyre_wear", "Desgaste Pneus (%) [0=Off]");
            A(d, "home.lbl_fuel_rate", "Consumo Combustível (%) [0=Off]");
            A(d, "home.lbl_damage", "Danos (%) [0=Off]");
            A(d, "home.lbl_tyres_out", "Pneus fora permitidos");
            A(d, "home.chk_penalties", "Ativar Penalidades de Limite de Pista");
            A(d, "home.chk_stability", "Ativar Controle de Estabilidade");
            A(d, "home.chk_autoclutch", "Ativar Embreagem Automática");
            A(d, "home.chk_autoshifter", "Ativar Câmbio Automático");
            A(d, "home.chk_blankets", "Ativar Aquecedores de Pneus");
            A(d, "home.lbl_presets", "Predefinições rápidas:");
            A(d, "home.btn_preset_gamer", "Iniciante");
            A(d, "home.btn_preset_balanced", "Padrão");
            A(d, "home.btn_preset_pro", "Hardcore Pro");
            A(d, "home.btn_rescan", "Reescanear Biblioteca de Carros e Pistas");
            A(d, "home.rescan_done_msg", "Concluído: {0} carros e {1} traçados encontrados.");
            A(d, "home.rescan_done_title", "Scan Concluído");
            A(d, "home.card_stats", "Estatísticas de Conteúdo");
            A(d, "home.stats_text", "Caminho: {0}    |    Servidor (acServer.exe): {1}\r\nCarros: {2} total (Base {3} / DLC {4} / MOD {5})    |    Pistas: {6} traçados (Base {7} / DLC {8} / MOD {9})");

            A(d, "mods.card_list", "MODs Instalados (Instalar, Exportar e Remover)");
            A(d, "mods.drop_banner", "Arraste arquivos MOD / AssettoServer / CSP (.zip/.7z/.rar) aqui ou clique");
            A(d, "mods.filter.0", "Todos MODs");
            A(d, "mods.filter.1", "Só Carros");
            A(d, "mods.filter.2", "Só Pistas");
            A(d, "mods.btn_export", "Exportar ZIP");
            A(d, "mods.btn_open_folder", "Abrir Pasta");
            A(d, "mods.btn_delete", "Excluir MOD");
            A(d, "mods.col_type", "Tipo");
            A(d, "mods.col_name", "Nome do MOD");
            A(d, "mods.col_id", "ID Pasta");
            A(d, "mods.col_author", "Autor");
            A(d, "mods.type_car", "MOD Carro");
            A(d, "mods.type_track", "MOD Pista");
            A(d, "mods.type_car_patch", "Patch/Skin Carro");
            A(d, "mods.type_track_patch", "Patch Pista");
            A(d, "mods.author_patch", "Pacote Patch");
            A(d, "mods.author_unknown", "Desconhecido");
            A(d, "mods.count_initial", "0 MODs de usuário (Proteção: Jogo Base e DLCs protegidos)");
            A(d, "mods.count_fmt", "{0} MODs de usuário ({1} exibidos) | Use Ctrl/Shift para exportar em ZIP");
            A(d, "mods.card_sites", "Sites Populares de MODs AC");
            A(d, "mods.site.0.title", "Overtake.gg (RaceDepartment)");
            A(d, "mods.site.0.desc", "Maior comunidade AC: carros, pistas, pinturas e apps");
            A(d, "mods.site.1.title", "Assetto World");
            A(d, "mods.site.1.desc", "Downloads rápidos sem cadastro de carros e pistas");
            A(d, "mods.site.2.title", "Vosán (Drift)");
            A(d, "mods.site.2.desc", "Pacotes de drift, touge e pistas dedicadas");
            A(d, "mods.site.3.title", "Shutoko Revival Project (SRP)");
            A(d, "mods.site.3.desc", "Famosa rodovia de Tóquio para multiplayer e tráfego IA");
            A(d, "mods.site.4.title", "Race Sim Studio (RSS)");
            A(d, "mods.site.4.desc", "MODs de estúdio F1, GT3 e fórmulas de precisão");
            A(d, "mods.site.5.title", "VRC Modding Team");
            A(d, "mods.site.5.desc", "MODs de endurance, protótipos e fórmula clássica");
            A(d, "mods.site.6.title", "Assetto Corsa Club");
            A(d, "mods.site.6.desc", "Coleção clássica de carros e pistas gratuitos");
            A(d, "mods.open_browser_err", "Erro ao abrir navegador:\r\n{0}");
            A(d, "mods.ofd_title", "Selecionar arquivo MOD do Assetto Corsa");
            A(d, "mods.ofd_filter", "Arquivos MOD (*.zip;*.7z;*.rar)|*.zip;*.7z;*.rar|Arquivos ZIP (*.zip)|*.zip");
            A(d, "mods.export_none", "Selecione 1 ou mais MODs na lista (Ctrl/Shift).");
            A(d, "mods.export_dir_missing", "A pasta do MOD não existe mais. Atualize a lista.");
            A(d, "mods.export_sfd_title", "Exportar ZIP de MODs (amigos podem arrastar para o launcher)");
            A(d, "mods.export_sfd_filter", "Arquivo ZIP (*.zip)|*.zip");
            A(d, "mods.export_ok_msg", "{0} MOD(s) exportado(s) para:\r\n{1}\r\n\r\nSeus amigos só precisam arrastar este ZIP para o launcher!\r\nAbrir a pasta?");
            A(d, "mods.export_ok_title", "Exportação Concluída");
            A(d, "mods.export_err_msg", "Erro ao exportar ZIP:\r\n{0}");
            A(d, "mods.export_err_title", "Erro ao Exportar");
            A(d, "mods.open_none", "Selecione primeiro um MOD.");
            A(d, "mods.del_none", "Selecione o MOD para excluir.");
            A(d, "mods.del_confirm_msg", "Excluir permanentemente este MOD?\r\n\r\nTipo: {0}\r\nNome: {1}\r\nPasta: {2}");
            A(d, "mods.del_confirm_title", "Confirmar Exclusão");
            A(d, "mods.del_done_msg", "MOD excluído: {0}");
            A(d, "mods.del_done_title", "Excluído");
            A(d, "mods.del_err_msg", "Erro ao excluir MOD (feche o jogo antes):\r\n{0}");
            A(d, "mods.del_err_title", "Erro ao Excluir");

            A(d, "lan.tab_join", "  Entrar em Sala LAN  ");
            A(d, "lan.tab_host", "  Criar Sala LAN (Servidor)  ");
            A(d, "join.card_list", "Salas LAN Encontradas (Mostra MOD / DLC necessários)");
            A(d, "join.btn_refresh", "Atualizar Salas");
            A(d, "join.btn_refreshing", "Buscando...");
            A(d, "join.col_room", "Nome da Sala");
            A(d, "join.col_ip", "IP Host");
            A(d, "join.col_port", "Porta");
            A(d, "join.col_track", "Pista");
            A(d, "join.col_tags", "MOD / DLC Necessários");
            A(d, "join.col_cars", "IDs Carros");
            A(d, "join.col_pwd", "Senha");
            A(d, "join.card_direct", "Entrar / Conexão Direta (LAN / Radmin VPN / ZeroTier)");
            A(d, "join.chk_autoshifter", "Ativar Câmbio Automático ao entrar");
            A(d, "join.lbl_ip", "Endereço IP do Host");
            A(d, "join.lbl_port", "Porta Jogo");
            A(d, "join.lbl_http_port", "Porta HTTP");
            A(d, "join.btn_probe", "Consultar Sala (HTTP)");
            A(d, "join.lbl_pwd", "Senha (se houver)");
            A(d, "join.lbl_car", "Escolher Carro (ícones Base / DLC / MOD)");
            A(d, "join.btn_join", "Entrar Diretamente (acs.exe)");
            A(d, "join.detail_default", "Dica: Clique numa sala acima ou digite o IP e clique em 'Consultar Sala (HTTP)'.\r\nEm salas [Tráfego IA], apenas instale o CSP no botão ao lado!");
            A(d, "join.btn_ai_guide", "Guia Sala IA: Instalar CSP");
            A(d, "join.searching_detail", "Procurando salas na rede LAN, aguarde...");
            A(d, "join.refresh_found", "Pronto! {0} sala(s) LAN encontrada(s). Selecione acima e entre.");
            A(d, "join.refresh_none", "Nenhuma sala detectada. Verifique o firewall ou consulte o IP.");
            A(d, "join.selected_fmt", "Sala: {0} | Pista: {1} | Máx: {2}\r\nConteúdo: {3}");
            A(d, "join.probe_enter_ip", "Digite o IP do Host.");
            A(d, "join.probe_unknown_room", "Sala Desconhecida");
            A(d, "join.probe_ok_fmt", "Sucesso! Sala: {0} | Pista: {1} | Jogadores: {2}/{3}\r\nConteúdo: {4}");
            A(d, "join.probe_fail_detail", "Falha: sem resposta de {0}:{1}");
            A(d, "join.probe_fail_msg", "Erro ao consultar sala:\r\n{0}");
            A(d, "join.probe_fail_title", "Falha na Consulta");
            A(d, "join.select_car", "Escolha um carro primeiro.");
            A(d, "join.missing_car_msg", "Carro '{0}' não instalado localmente. Tentar mesmo assim?");
            A(d, "join.missing_car_title", "Carro Ausente");
            A(d, "join.unreachable_msg", "Sem resposta de http://{0}:{1}/INFO.\r\nVerifique:\r\n1. Servidor ativo\r\n2. Firewall liberado pelo host\r\n3. IP correto\r\n\r\nTentar conectar assim mesmo?");
            A(d, "join.unreachable_title", "Servidor Sem Resposta");
            A(d, "room.base_only", "Somente Jogo Base");
            A(d, "room.tag_track_prefix", "Pista:");
            A(d, "room.tag_ai_prefix", "[Tráfego IA·CSP] ");

            A(d, "host.card_room", "Info da Sala, Pista e Carros Permitidos");
            A(d, "host.lbl_room_name", "Nome da Sala");
            A(d, "host.default_room_name", "Sala AC LAN de {0}");
            A(d, "host.lbl_max_clients", "Jogadores");
            A(d, "host.chk_use_pwd", "Usar Senha");
            A(d, "host.chk_show_pwd", "Mostrar");
            A(d, "host.lbl_track", "Escolher Pista / Traçado");
            A(d, "host.lbl_port", "Porta UDP/TCP");
            A(d, "host.lbl_http_port", "Porta HTTP");
            A(d, "host.lbl_weather", "Clima");
            A(d, "host.lbl_time", "Hora");
            A(d, "host.lbl_cars", "Carros Permitidos (clique para marcar, buscar e filtrar)");
            A(d, "host.mod_warn_has", "Selecionados: {0} | ⚠ Inclui MODs — amigos devem instalar");
            A(d, "host.mod_warn_clean", "Selecionados: {0} | Tudo Jogo Base / DLC Oficial");
            A(d, "host.card_rules", "Sessões, Tráfego IA e Regras Físicas");
            A(d, "host.lbl_mode", "Modo de Sessão");
            A(d, "host.mode.0", "Treino Livre");
            A(d, "host.mode.1", "Corrida Sprint");
            A(d, "host.mode.2", "Treino + Corrida");
            A(d, "host.mode.3", "Fim de Semana (Trn + Cl + Cor)");
            A(d, "host.lbl_practice", "Treino(m)");
            A(d, "host.lbl_qualify", "Class(m)");
            A(d, "host.lbl_laps", "Voltas");
            A(d, "host.lbl_abs", "Regra ABS");
            A(d, "host.lbl_tc", "Regra TC");
            A(d, "host.assist.0", "Proibido (0)");
            A(d, "host.assist.1", "Fábrica (1)");
            A(d, "host.assist.2", "Forçado (2)");
            A(d, "host.lbl_tyre_wear", "Pneus(%)");
            A(d, "host.lbl_fuel_rate", "Combust.(%)");
            A(d, "host.lbl_damage", "Danos(%)");
            A(d, "host.lbl_tyres_out", "Pneus Fora");
            A(d, "host.chk_stability", "Estabilid.");
            A(d, "host.chk_autoclutch", "Embr. Auto");
            A(d, "host.chk_autoshifter", "Câmbio Auto");
            A(d, "host.chk_blankets", "Aquec.");
            A(d, "host.lbl_engine", "Motor do Servidor");
            A(d, "host.engine.0", "acServer Oficial (Humanos)");
            A(d, "host.engine.1", "AssettoServer (Tráfego IA + CSP)");
            A(d, "host.lbl_ai_diff", "Nível de IA");
            A(d, "host.ai_diff.0", "Iniciante (65 km/h)");
            A(d, "host.ai_diff.1", "Padrão (95 km/h)");
            A(d, "host.ai_diff.2", "Avançado (125 km/h)");
            A(d, "host.ai_diff.3", "Hardcore (155 km/h)");
            A(d, "host.lbl_ai_count", "Qtd IA");
            A(d, "host.ai_status_off", "Só humanos. Quer tráfego IA? Clique em 'Guia IA' →");
            A(d, "host.ai_status_no_srv", "⚠ AssettoServer não vinculado! Clique em 'Guia IA' →");
            A(d, "host.ai_status_no_csp", "⚠ Servidor pronto, falta CSP local! Botão à direita →");
            A(d, "host.ai_status_no_trk", "⚠ Pista sem rota IA (fast_lane.ai). Use Base/DLC/SRP-AI");
            A(d, "host.ai_status_ready", "✔ Tráfego IA pronto (Treino infinito ativado automaticamente)");
            A(d, "host.btn_ai_guide", "Guia IA / Importar em 1 Clique");
            A(d, "host.btn_start_srv", "Iniciar Servidor");
            A(d, "host.btn_stop_srv", "Parar");
            A(d, "host.btn_join_own", "Entrar na Sala");
            A(d, "host.card_console", "Meu Carro e Console do Servidor");
            A(d, "host.lbl_my_car", "Meu Carro ao Entrar:");
            A(d, "host.btn_copy_ip", "Copiar meu IP LAN ({0})");
            A(d, "host.log_copied_ip", "[Info] IP LAN copiado: {0}");
            A(d, "host.log_waiting", "Aguardando iniciar servidor LAN...\r\nClique em 'Iniciar Servidor' para confirmar e transmitir.\r\n");
            A(d, "host.log_cleaned_procs", "[Sistema] {0} processo(s) antigo(s) encerrado(s).");
            A(d, "host.log_starting", "[Sistema] Iniciando sala LAN: {0} (Portas {1}/{2})");
            A(d, "host.log_stopped", "[Sistema] Servidor parado.");
            A(d, "host.log_beacon_on", "[Sistema] Transmissão LAN ativa. IP: {0}");
            A(d, "host.log_tags", "[Sistema] Conteúdo: {0}");
            A(d, "host.log_hint_dotnet", "[Ajuda] Falta ASP.NET Core Runtime 8.0! Instale no Passo 2 do Guia IA.");
            A(d, "host.log_hint_spline", "[Ajuda] Pista sem rota IA (ai\\fast_lane.ai)!");
            A(d, "host.log_hint_port", "[Ajuda] Porta em uso (10048). Tente novamente ou mude as portas.");

            A(d, "set.card_main", "Configurações Globais do Launcher");
            A(d, "set.lbl_ac_path", "Pasta do Assetto Corsa (contém acs.exe)");
            A(d, "set.btn_browse", "Procurar...");
            A(d, "set.btn_autodetect", "Detectar Caminho Steam");
            A(d, "set.lbl_player_name", "Nome do Piloto (Driver)");
            A(d, "set.lbl_team_name", "Equipe (Team)");
            A(d, "set.lbl_steam_guid", "Steam64 ID / GUID (Opcional)");
            A(d, "set.lbl_language", "Idioma / Language");
            A(d, "set.lbl_theme", "Tema da Interface (Instantâneo)");
            A(d, "set.theme.0", "Modo Escuro (Dark)");
            A(d, "set.theme.1", "Modo Claro (Light)");
            A(d, "set.lbl_port", "Porta UDP/TCP padrão");
            A(d, "set.lbl_http_port", "Porta HTTP padrão");
            A(d, "set.lbl_as_path", "Caminho AssettoServer.exe (Tráfego IA · Importar ZIP)");
            A(d, "set.btn_browse_short", "Buscar");
            A(d, "set.btn_import_as", "Importar");
            A(d, "set.btn_ai_guide", "Guia IA");
            A(d, "set.chk_confirm_mod", "Pedir confirmação antes de instalar arquivos MOD");
            A(d, "set.chk_confirm_host", "Pedir confirmação antes de iniciar servidor LAN");
            A(d, "set.btn_save", "Salvar Tudo");
            A(d, "set.btn_restore", "Restaurar Padrões");
            A(d, "set.btn_open_cfg", "Pasta Config do Jogo");
            A(d, "set.btn_open_game", "Pasta Raiz do Jogo");
            A(d, "set.card_diag", "Diagnóstico de Rede e Firewall");
            A(d, "set.btn_firewall", "Liberar Portas LAN no Firewall (Admin)");
            A(d, "set.btn_run_diag", "Atualizar Diagnóstico de Rede e Arquivos");
            A(d, "set.restore_confirm_msg", "Restaurar todas as configurações padrão?\r\n(Portas, regras, avisos, tema e idioma; nenhum arquivo do jogo/MOD será apagado)");
            A(d, "set.restore_confirm_title", "Restaurar Padrões");
            A(d, "set.restore_done_msg", "Padrões restaurados!");
            A(d, "set.restore_done_title", "Concluído");
            A(d, "set.fbd_desc", "Selecione a pasta do Assetto Corsa (com acs.exe)");
            A(d, "set.detect_ok_msg", "Caminho detectado:\r\n{0}");
            A(d, "set.detect_ok_title", "Detectado");
            A(d, "set.detect_fail_msg", "Não detectado no Steam. Escolha manualmente.");
            A(d, "set.detect_fail_title", "Não Encontrado");
            A(d, "set.save_ok_msg", "Configurações salvas!");
            A(d, "set.save_ok_title", "Salvo");
            A(d, "set.fw_ok_msg", "Regras do Firewall adicionadas (9600 / 8081 / 45678)!");
            A(d, "set.fw_ok_title", "Concluído");
            A(d, "set.fw_err_msg", "Erro ao configurar firewall:\r\n{0}");

            A(d, "diag.sec_net", "=== Interfaces de Rede (IPv4) ===");
            A(d, "diag.sec_dpi", "=== Tela e Escala DPI ===");
            A(d, "diag.dpi_line", "  DPI Janela    : {0} DPI ({1}% · Vetor Per-Monitor V2)");
            A(d, "diag.sec_files", "=== Arquivos do Jogo ===");
            A(d, "diag.appid_auto", "Criado ao iniciar");
            A(d, "diag.cars_count", "  Carros        : {0}");
            A(d, "diag.tracks_count", "  Pistas        : {0}");
            A(d, "diag.mods_count", "  MODs Usuário  : {0}");
            A(d, "diag.sec_ai", "=== Ambiente Tráfego IA ===");
            A(d, "diag.as_ok", "OK (Configurado)");
            A(d, "diag.as_no", "Não instalado");
            A(d, "diag.csp_ok", "OK (dwrite.dll presente)");
            A(d, "diag.csp_no", "Ausente (Obrigatório IA)");
            A(d, "diag.sec_tips", "=== Dicas Multiplayer ===");
            A(d, "diag.tip1", "1. Mesma LAN/Wi-Fi: Crie a sala e aparecerá automaticamente.");
            A(d, "diag.tip2", "2. VPN Remoto: Use Radmin VPN ou ZeroTier e consulte o IP.");
            A(d, "diag.tip3", "3. Sem conexão? Clique em 'Liberar Portas LAN no Firewall'.");
            A(d, "diag.tip4", "4. Tráfego IA: Abra o 'Guia IA' para configurar em 1 clique.");

            A(d, "msg.select_car_track", "Escolha primeiro um carro e uma pista.");
            A(d, "msg.need_acs_msg", "acs.exe não encontrado. Defina o caminho nas Configurações.");
            A(d, "msg.need_acs_title", "Jogo Não Encontrado");
            A(d, "msg.steam_call_err", "Erro ao iniciar Steam:\r\n{0}");
            A(d, "msg.launch_fail_title", "Falha ao Iniciar");
            A(d, "msg.no_orig_exe", "AssettoCorsa.exe não encontrado.");
            A(d, "msg.steam_not_running_msg", "O Steam não está rodando!\r\nAssetto Corsa precisa do Steam aberto.\r\n\r\n[Sim] Tentar assim mesmo | [Não] Abrir Steam");
            A(d, "msg.steam_not_running_title", "Steam Fechado");
            A(d, "msg.acs_launch_err", "Erro ao iniciar acs.exe:\r\n{0}");
            A(d, "msg.close_game_err", "Erro ao fechar jogo:\r\n{0}");
            A(d, "msg.folder_missing", "Pasta não existe: {0}");
            A(d, "msg.7z_missing", "7-Zip não encontrado. Suporte nativo apenas para .zip.");
            A(d, "msg.archive_unrecognized_msg", "Nenhum [MOD], [AssettoServer] ou [CSP] identificado.\r\nBaixe assetto-server-win-x64.zip para Windows.");
            A(d, "msg.archive_unrecognized_title", "Arquivo Desconhecido");
            A(d, "msg.mod_install_ok_msg", "Instalação concluída! {0} item(ns) instalado(s).");
            A(d, "msg.mod_install_ok_title", "Instalado");
            A(d, "msg.unsupported_archive_title", "Formato Não Suportado");
            A(d, "msg.archive_err_msg", "Erro ao extrair:\r\n{0}");
            A(d, "msg.archive_err_title", "Falha");

            A(d, "ai.net_embedded", "Runtime Integrado (Self-Contained)");
            A(d, "ai.net_old", "Versão antiga ({0}); recomenda .NET 8.0");
            A(d, "ai.net_none", "Microsoft.AspNetCore.App 8.0 não encontrado");
            A(d, "ai.as_confirm_msg", "[AssettoServer IA] detectado:\r\n{0}\r\n\r\nExtrair em pasta isolada e vincular?\r\n{1}");
            A(d, "ai.as_confirm_title", "AssettoServer Detectado");
            A(d, "ai.as_done_msg", "AssettoServer instalado!\r\n\r\nLocal: {0}\r\n1. Todos precisam ter [CSP].\r\n2. Se fechar ao abrir, instale .NET 8 no Passo 2.");
            A(d, "ai.as_done_title", "AssettoServer Pronto");
            A(d, "ai.csp_game_running", "acs.exe está aberto. Feche o jogo antes de instalar o CSP!");
            A(d, "ai.csp_game_running_title", "Feche o Jogo");
            A(d, "ai.csp_confirm_msg", "[CSP (Custom Shaders Patch)] detectado:\r\n{0}\r\n\r\nInstalar dwrite.dll + extension no AC?\r\n{1}");
            A(d, "ai.csp_confirm_title", "CSP Detectado");
            A(d, "ai.csp_done_msg", "CSP instalado! Envie este ZIP para seus amigos também.");
            A(d, "ai.csp_done_title", "CSP Instalado");
            A(d, "ai.as_wrong_os_msg", "Encontrado em Downloads:\r\n{0}\r\n\r\nVersão Linux/macOS! Baixe [assetto-server-win-x64.zip].");
            A(d, "ai.as_wrong_os_title", "Sistema Errado");
            A(d, "ai.as_found_msg", "Encontrado:\r\n{0}\r\n\r\n[Sim] Instalar auto (Recomendado)\r\n[Não] Procurar\r\n[Cancelar] Voltar");
            A(d, "ai.as_found_title", "AssettoServer Encontrado");
            A(d, "ai.as_ofd_auto", "Escolha assetto-server-win-x64.zip (ou AssettoServer.exe)");
            A(d, "ai.as_ofd_manual", "Escolha AssettoServer.exe ou arquivo (.zip/.7z/.rar)");
            A(d, "ai.as_ofd_filter", "AssettoServer (*.zip;*.7z;*.rar;AssettoServer.exe)|*.zip;*.7z;*.rar;AssettoServer.exe|EXE (*.exe)|*.exe|Todos (*.*)|*.*");
            A(d, "ai.as_conflict_msg", "⚠ Não coloque AssettoServer na raiz do AC (conflito steam_api64.dll)!\r\nArraste o ZIP aqui para isolá-lo.");
            A(d, "ai.as_conflict_title", "Conflito de Pasta");
            A(d, "ai.as_bind_ok_msg", "Caminho AssettoServer vinculado:\r\n{0}");
            A(d, "ai.as_bind_ok_title", "Vinculado");
            A(d, "ai.csp_found_msg", "CSP encontrado:\r\n{0}\r\n\r\n[Sim] Instalar no AC\r\n[Não] Procurar\r\n[Cancelar] Voltar");
            A(d, "ai.csp_found_title", "CSP Encontrado");
            A(d, "ai.csp_ofd_title", "Escolha arquivo CSP (lights-patch-*.zip) ou dwrite.dll");
            A(d, "ai.csp_ofd_filter", "CSP ou dwrite.dll (*.zip;*.7z;*.rar;dwrite.dll)|*.zip;*.7z;*.rar;dwrite.dll|Todos (*.*)|*.*");
            A(d, "ai.csp_incomplete_msg", "Pasta 'extension' faltando junto de dwrite.dll. Escolha o ZIP completo!");
            A(d, "ai.csp_incomplete_title", "Incompleto");
            A(d, "ai.join_need_csp_msg", "Esta sala usa [Tráfego IA], mas falta CSP (dwrite.dll)!\r\n\r\n[Sim] Abrir Guia CSP\r\n[Não] Entrar assim mesmo\r\n[Cancelar] Voltar");
            A(d, "ai.join_need_csp_title", "CSP Necessário");

            A(d, "host.need_as_msg", "Você escolheu [AssettoServer (Tráfego IA)], mas não configurou.\r\n\r\n[Sim] Abrir Assistente IA\r\n[Não] Procurar AssettoServer.exe");
            A(d, "host.need_as_title", "Servidor IA Faltando");
            A(d, "host.no_acserver_msg", "server\\acServer.exe não encontrado. Verifique no Steam.");
            A(d, "host.no_acserver_title", "Servidor Ausente");
            A(d, "host.select_track", "Escolha uma pista.");
            A(d, "host.no_spline_msg", "A pista [{0}] não possui rota IA (ai\\fast_lane.ai).\r\n[Não] para trocar, [Sim] para tentar iniciar.");
            A(d, "host.no_spline_title", "Rota IA Ausente");
            A(d, "host.select_car", "Marque pelo menos 1 carro.");
            A(d, "host.enter_pwd", "Senha marcada: digite uma ou desmarque.");
            A(d, "host.start_err_msg", "Erro ao iniciar servidor:\r\n{0}");

            A(d, "aiguide.title", "Guia Tráfego IA (AssettoServer) - Instalação em 1 Clique");
            A(d, "aiguide.banner_title", "Guia Tráfego IA (AssettoServer)");
            A(d, "aiguide.banner_sub", "Siga os 3 passos com [Buscar Downloads / Instalar] para configurar tudo:");
            A(d, "aiguide.status_head", "Verificação ao vivo do ambiente IA (Tudo verde = Pronto):");
            A(d, "aiguide.btn_refresh", "Reverificar");
            A(d, "aiguide.chk1_ok", "✔ [Host] 1. AssettoServer: Pronto ({0})");
            A(d, "aiguide.chk1_no", "✖ [Host] 1. AssettoServer: Falta (Baixe win-x64.zip e use Passo 1)");
            A(d, "aiguide.chk2_ok", "✔ [Host] 2. Runtime .NET 8: Pronto ({0})");
            A(d, "aiguide.chk2_no", "⚠ [Host] 2. Runtime .NET 8: {0} (Instale no Passo 2 se fechar)");
            A(d, "aiguide.chk3_ok", "✔ [Todos] 3. CSP (dwrite.dll + extension): Instalado (Amigos também)");
            A(d, "aiguide.chk3_no", "✖ [Todos] 3. CSP (Custom Shaders Patch): Ausente (Passo 3)");
            A(d, "aiguide.chk4_none", "• [Pista] 4. Rota IA: Nenhuma pista escolhida no Host");
            A(d, "aiguide.chk4_ok", "✔ [Pista] 4. Rota IA (fast_lane.ai): [{0}] suporta IA");
            A(d, "aiguide.chk4_no", "⚠ [Pista] 4. Rota IA: [{0}] sem IA — escolha Base/DLC/SRP-AI");
            A(d, "aiguide.s1_title", "[Passo 1 · Só Host] Instalar AssettoServer");
            A(d, "aiguide.s1_desc", "1) Baixe assetto-server-win-x64.zip (fora da pasta AC).\r\n2) Clique em [2. Buscar / Instalar] para extrair e vincular.");
            A(d, "aiguide.s1_btn_dl", "1. Baixar (win-x64.zip) ↗");
            A(d, "aiguide.s1_btn_auto", "2. Buscar / Instalar 1-Clique");
            A(d, "aiguide.s1_btn_pick", "Escolher exe");
            A(d, "aiguide.s1_btn_open", "Pasta Server");
            A(d, "aiguide.s2_title", "[Passo 2 · Só Host] Verificar ASP.NET Core Runtime 8.0");
            A(d, "aiguide.s2_desc", "AssettoServer exige .NET 8. Se amarelo acima, instale Windows [Hosting Bundle]\r\nou [x64] da Microsoft e clique Reverificar.");
            A(d, "aiguide.s2_btn_dl", "Baixar .NET 8 ↗");
            A(d, "aiguide.s3_title", "[Passo 3 · Host + Amigos] Instalar CSP");
            A(d, "aiguide.s3_desc", "1) Todos precisam do CSP! Baixe lights-patch-*.zip em acstuff.club.\r\n2) Clique em [2. Buscar / Instalar CSP] para instalar no AC.");
            A(d, "aiguide.s3_btn_dl", "1. Site CSP ↗");
            A(d, "aiguide.s3_btn_auto", "2. Buscar / Instalar CSP");
            A(d, "aiguide.s3_btn_open", "Pasta do AC");
            A(d, "aiguide.s4_title", "[Passo 4 · Iniciar e Entrar]");
            A(d, "aiguide.s4_desc", "1) Clique [Mudar p/ Modo IA], escolha pista com rota IA e carros;\r\n2) Inicie o servidor e entre. Amigos instalam CSP + mesmos MODs!");
            A(d, "aiguide.foot_tip", "Dica: Você também pode soltar qualquer ZIP MOD/CSP na janela principal!");
            A(d, "aiguide.btn_switch_ai", "Mudar p/ Modo IA");

            A(d, "moddlg.title", "MOD Detectado - Confirmar");
            A(d, "moddlg.head", "Instalar arquivo: {0}?");
            A(d, "moddlg.target", "Destino: {0}");
            A(d, "moddlg.col_type", "Tipo");
            A(d, "moddlg.col_name", "Nome");
            A(d, "moddlg.col_id", "ID Pasta");
            A(d, "moddlg.col_author", "Autor");
            A(d, "moddlg.col_status", "Status");
            A(d, "moddlg.status_overwrite", "Substituir");
            A(d, "moddlg.status_new", "Novo");
            A(d, "moddlg.btn_ok", "Instalar MOD");

            A(d, "srvdlg.title", "Confirmar Início do Servidor");
            A(d, "srvdlg.head", "Iniciar servidor LAN local agora?");
            A(d, "srvdlg.sub_ai", "Iniciará AssettoServer (Tráfego IA) e transmitirá na LAN:");
            A(d, "srvdlg.sub_ac", "Iniciará acServer.exe oficial e transmitirá na LAN:");
            A(d, "srvdlg.line_room", "Sala      : {0}");
            A(d, "srvdlg.line_ip", "IP Local  : {0}");
            A(d, "srvdlg.line_track", "Pista     : [{0}] {1}");
            A(d, "srvdlg.line_players", "Vagas/Snh : Máx {0} jog.{1} | {2}");
            A(d, "srvdlg.line_players_ai", " + {0} carros IA");
            A(d, "srvdlg.pwd_yes", "Com Senha");
            A(d, "srvdlg.pwd_no", "Sem Senha");
            A(d, "srvdlg.line_ports", "Portas    : UDP/TCP {0} | HTTP {1}");
            A(d, "srvdlg.line_mode_ai", "Sessão    : Treino Livre IA Infinito");
            A(d, "srvdlg.line_mode_ac", "Sessão    : {0} (Trn {1}m / Class {2}m / Corr {3} v.)");
            A(d, "srvdlg.line_rules", "Física    : Pneus {0}% | Comb {1}% | Dano {2}% | Fora {3} | Clima {4}");
            A(d, "srvdlg.line_assists", "Ajudas    : ABS({0}) / TC({1}) / Est({2}) / Embr({3}) / Câmb({4}) / Aquec({5})");
            A(d, "srvdlg.line_engine", "Motor     : {0}");
            A(d, "srvdlg.engine_ai", "AssettoServer Tráfego IA ({0}, {1} IA, requer CSP)");
            A(d, "srvdlg.engine_ac", "acServer.exe Oficial (Só Humanos)");
            A(d, "srvdlg.line_content", "Conteúdo  : {0}");
            A(d, "srvdlg.cars_header", "Carros Permitidos ({0}):");
            A(d, "srvdlg.btn_ok", "Iniciar Servidor");

            return d;
        }

        private static Dictionary<string, string> BuildRu()
        {
            Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.Ordinal);
            A(d, "app.title", "Лаунчер Steam и LAN для Assetto Corsa v{0}");
            A(d, "app.sidebar_sub", "AC LAN Launcher v{0}");
            A(d, "nav.home", "  Главная · Одиночная");
            A(d, "nav.mods", "  Менеджер и сайты MOD");
            A(d, "nav.lan", "  Локальная сеть (Вход/Хост)");
            A(d, "nav.settings", "  Настройки лаунчера");
            A(d, "side.launch_steam", "Запуск через Steam");
            A(d, "side.launch_orig", "Родной лаунчер AC");
            A(d, "side.drag_hint", "Перетащите архивы MOD / AI / CSP сюда");
            A(d, "status.detecting", "Поиск игры...");
            A(d, "status.detected", "● Assetto Corsa найдена (Steam)");
            A(d, "status.not_found", "● Папка игры не найдена. Укажите путь в Настройках.");
            A(d, "top.ip_banner", "Локальный LAN IP: {0}");

            A(d, "origin.base", "База");
            A(d, "origin.dlc", "DLC");
            A(d, "origin.mod", "MOD");
            A(d, "origin.filter_all", "Все источники");
            A(d, "origin.filter_base", "Базовая игра");
            A(d, "origin.filter_dlc", "Офиц. DLC");
            A(d, "origin.filter_mod", "Пользовательские MOD");
            A(d, "legend.prefix", "Легенда:");
            A(d, "legend.base", "База");
            A(d, "legend.dlc", "Офиц. DLC");
            A(d, "legend.mod", "MOD");
            A(d, "car.missing_local", "{0} (Не установлена)");

            A(d, "common.not_configured", "Не задано");
            A(d, "common.available", "Доступен");
            A(d, "common.not_found", "Не найден");
            A(d, "common.tip", "Инфо");
            A(d, "common.error", "Ошибка");
            A(d, "common.warning", "Внимание");
            A(d, "common.cancel", "Отмена");
            A(d, "common.close", "Закрыть");
            A(d, "common.unknown", "Неизвестно");
            A(d, "common.yes", "Да");
            A(d, "common.no", "Нет");
            A(d, "common.on", "Вкл");
            A(d, "common.off", "Выкл");
            A(d, "common.ok_status", "OK");
            A(d, "common.missing", "Нет");

            A(d, "btn.game_running_close", "Игра запущена (Нажмите для выхода)");
            A(d, "btn.game_running_short", "Запущена (Закрыть)");

            A(d, "home.card_drive", "Авто, трасса и режим заезда");
            A(d, "home.lbl_car", "Выбор автомобиля");
            A(d, "home.lbl_skin", "Раскраска (Skin)");
            A(d, "home.lbl_track", "Выбор трассы / конфигурации");
            A(d, "home.lbl_mode", "Режим сессии");
            A(d, "home.mode.0", "Быстрый круг (Hotlap)");
            A(d, "home.mode.1", "Практика (Practice)");
            A(d, "home.mode.2", "Спринт-гонка (Sprint)");
            A(d, "home.mode.3", "Гонка (Race)");
            A(d, "home.mode.4", "Полный уик-энд (Практ. + Квал. + Гонка)");
            A(d, "home.lbl_practice_min", "Практ. (мин)");
            A(d, "home.lbl_qualify_min", "Квал. (мин)");
            A(d, "home.lbl_race_laps", "Круги");
            A(d, "home.lbl_ai_count", "Соперники ИИ");
            A(d, "home.lbl_ai_level", "Сложн. ИИ (%)");
            A(d, "home.lbl_weather", "Погода");
            A(d, "home.weather.0", "3_clear (Ясно)");
            A(d, "home.weather.1", "4_mid_clear (Малообл.)");
            A(d, "home.weather.2", "5_light_clouds (Лёгкие обл.)");
            A(d, "home.weather.3", "6_mid_clouds (Облачно)");
            A(d, "home.weather.4", "7_heavy_clouds (Пасмурно)");
            A(d, "home.lbl_time", "Время суток");
            A(d, "home.time.0", "09:30 (Утро)");
            A(d, "home.time.1", "13:00 (Полдень)");
            A(d, "home.time.2", "16:30 (День)");
            A(d, "home.time.3", "17:45 (Закат)");
            A(d, "home.btn_start", "Запустить одиночную игру (acs.exe)");
            A(d, "home.card_rules", "Сложность, помощники и реализм");
            A(d, "home.lbl_abs", "Система ABS");
            A(d, "home.lbl_tc", "Трекшн-контроль (TC)");
            A(d, "home.assist.0", "Выкл (Off)");
            A(d, "home.assist.1", "Заводская (Factory)");
            A(d, "home.assist.2", "Принудительно (On)");
            A(d, "home.lbl_tyre_wear", "Износ шин (%) [0=Выкл]");
            A(d, "home.lbl_fuel_rate", "Расход топлива (%) [0=Выкл]");
            A(d, "home.lbl_damage", "Повреждения (%) [0=Выкл]");
            A(d, "home.lbl_tyres_out", "Колёс за трассой");
            A(d, "home.chk_penalties", "Штрафы за срезку трассы");
            A(d, "home.chk_stability", "Контроль устойчивости (Stability)");
            A(d, "home.chk_autoclutch", "Автосцепление (Auto Clutch)");
            A(d, "home.chk_autoshifter", "Автокоробка (Auto Shifter)");
            A(d, "home.chk_blankets", "Термочехлы для шин");
            A(d, "home.lbl_presets", "Быстрые пресеты:");
            A(d, "home.btn_preset_gamer", "Новичок");
            A(d, "home.btn_preset_balanced", "Стандарт");
            A(d, "home.btn_preset_pro", "Хардкор Pro");
            A(d, "home.btn_rescan", "Пересканировать авто и трассы");
            A(d, "home.rescan_done_msg", "Готово: найдено {0} авто и {1} конфигураций трасс.");
            A(d, "home.rescan_done_title", "Сканирование завершено");
            A(d, "home.card_stats", "Статистика библиотеки");
            A(d, "home.stats_text", "Путь: {0}    |    Сервер (acServer.exe): {1}\r\nАвто: {2} всего (База {3} / DLC {4} / MOD {5})    |    Трассы: {6} конф. (База {7} / DLC {8} / MOD {9})");

            A(d, "mods.card_list", "Установленные MOD (Установка, Экспорт и Удаление)");
            A(d, "mods.drop_banner", "Перетащите архив MOD / AssettoServer / CSP (.zip/.7z/.rar) или нажмите сюда");
            A(d, "mods.filter.0", "Все MOD");
            A(d, "mods.filter.1", "Только авто");
            A(d, "mods.filter.2", "Только трассы");
            A(d, "mods.btn_export", "Экспорт ZIP");
            A(d, "mods.btn_open_folder", "Папка");
            A(d, "mods.btn_delete", "Удалить");
            A(d, "mods.col_type", "Тип");
            A(d, "mods.col_name", "Название MOD");
            A(d, "mods.col_id", "ID папки");
            A(d, "mods.col_author", "Автор");
            A(d, "mods.type_car", "MOD Авто");
            A(d, "mods.type_track", "MOD Трасса");
            A(d, "mods.type_car_patch", "Патч/Скин авто");
            A(d, "mods.type_track_patch", "Патч трассы");
            A(d, "mods.author_patch", "Патч-пакет");
            A(d, "mods.author_unknown", "Неизвестен");
            A(d, "mods.count_initial", "0 пользовательских MOD (Защита: база и DLC не удаляются)");
            A(d, "mods.count_fmt", "{0} MOD (показано {1}) | Ctrl/Shift для выбора нескольких и экспорта в ZIP");
            A(d, "mods.card_sites", "Популярные сайты с MOD");
            A(d, "mods.site.0.title", "Overtake.gg (RaceDepartment)");
            A(d, "mods.site.0.desc", "Крупнейшее сообщество AC: авто, трассы, скины и приложения");
            A(d, "mods.site.1.title", "Assetto World");
            A(d, "mods.site.1.desc", "Быстрое скачивание авто и трасс без регистрации");
            A(d, "mods.site.2.title", "Vosán (Дрифт)");
            A(d, "mods.site.2.desc", "Дрифт-паки, тоге и трассы для дрифта");
            A(d, "mods.site.3.title", "Shutoko Revival Project (SRP)");
            A(d, "mods.site.3.desc", "Культовая сеть шоссе Токио для мультиплеера и трафика");
            A(d, "mods.site.4.title", "Race Sim Studio (RSS)");
            A(d, "mods.site.4.desc", "Высокоточные моды F1, GT3 и формульных болидов");
            A(d, "mods.site.5.title", "VRC Modding Team");
            A(d, "mods.site.5.desc", "Моды гонок на выносливость, прототипов и классической Ф1");
            A(d, "mods.site.6.title", "Assetto Corsa Club");
            A(d, "mods.site.6.desc", "Классическая подборка бесплатных авто и трасс");
            A(d, "mods.open_browser_err", "Не удалось открыть браузер:\r\n{0}");
            A(d, "mods.ofd_title", "Выберите архив MOD для Assetto Corsa");
            A(d, "mods.ofd_filter", "Архивы MOD (*.zip;*.7z;*.rar)|*.zip;*.7z;*.rar|ZIP архивы (*.zip)|*.zip");
            A(d, "mods.export_none", "Выберите 1 или более MOD из списка (Ctrl/Shift).");
            A(d, "mods.export_dir_missing", "Папка MOD не найдена. Обновите список.");
            A(d, "mods.export_sfd_title", "Экспорт MOD в ZIP (друзья просто перетащат его в лаунчер)");
            A(d, "mods.export_sfd_filter", "ZIP архив (*.zip)|*.zip");
            A(d, "mods.export_ok_msg", "Экспортировано {0} MOD в:\r\n{1}\r\n\r\nДрузья могут просто перетащить этот ZIP в лаунчер!\r\nОткрыть папку?");
            A(d, "mods.export_ok_title", "Экспорт успешен");
            A(d, "mods.export_err_msg", "Ошибка экспорта ZIP:\r\n{0}");
            A(d, "mods.export_err_title", "Ошибка экспорта");
            A(d, "mods.open_none", "Сначала выберите MOD в списке.");
            A(d, "mods.del_none", "Сначала выберите MOD для удаления.");
            A(d, "mods.del_confirm_msg", "Удалить этот MOD навсегда?\r\n\r\nТип: {0}\r\nНазвание: {1}\r\nПуть: {2}");
            A(d, "mods.del_confirm_title", "Подтверждение удаления");
            A(d, "mods.del_done_msg", "MOD удалён: {0}");
            A(d, "mods.del_done_title", "Удалено");
            A(d, "mods.del_err_msg", "Ошибка удаления (убедитесь, что игра закрыта):\r\n{0}");
            A(d, "mods.del_err_title", "Ошибка удаления");

            A(d, "lan.tab_join", "  Войти в LAN-комнату  ");
            A(d, "lan.tab_host", "  Создать LAN-комнату (Сервер)  ");
            A(d, "join.card_list", "Найденные LAN-комнаты (Показывает нужные MOD / DLC)");
            A(d, "join.btn_refresh", "Обновить список");
            A(d, "join.btn_refreshing", "Поиск...");
            A(d, "join.col_room", "Комната");
            A(d, "join.col_ip", "IP хоста");
            A(d, "join.col_port", "Порт");
            A(d, "join.col_track", "Трасса");
            A(d, "join.col_tags", "Нужные MOD / DLC");
            A(d, "join.col_cars", "ID авто");
            A(d, "join.col_pwd", "Пароль");
            A(d, "join.card_direct", "Вход / Прямое подключение (LAN / Radmin VPN / ZeroTier)");
            A(d, "join.chk_autoshifter", "Включить автокоробку при входе");
            A(d, "join.lbl_ip", "IP-адрес хоста");
            A(d, "join.lbl_port", "Игровой порт");
            A(d, "join.lbl_http_port", "HTTP порт");
            A(d, "join.btn_probe", "Проверить комнату (HTTP)");
            A(d, "join.lbl_pwd", "Пароль (если есть)");
            A(d, "join.lbl_car", "Выберите автомобиль (со значками База / DLC / MOD)");
            A(d, "join.btn_join", "Подключиться напрямую (acs.exe)");
            A(d, "join.detail_default", "Совет: выберите комнату выше или введите IP и нажмите 'Проверить комнату (HTTP)'.\r\nДля комнат [ИИ-трафик] игрокам достаточно установить CSP кнопкой справа!");
            A(d, "join.btn_ai_guide", "Для ИИ-комнат: Установить CSP");
            A(d, "join.searching_detail", "Поиск комнат в локальной сети...");
            A(d, "join.refresh_found", "Готово! Найдено LAN-комнат: {0}. Выберите одну выше и нажмите Подключиться.");
            A(d, "join.refresh_none", "Комнаты не найдены. Проверьте брандмауэр или введите IP вручную.");
            A(d, "join.selected_fmt", "Выбрано: {0} | Трасса: {1} | Макс. игроков: {2}\r\nКонтент: {3}");
            A(d, "join.probe_enter_ip", "Введите IP-адрес хоста.");
            A(d, "join.probe_unknown_room", "Неизвестная комната");
            A(d, "join.probe_ok_fmt", "Успех! Комната: {0} | Трасса: {1} | Игроков: {2}/{3}\r\nКонтент: {4}");
            A(d, "join.probe_fail_detail", "Ошибка: нет ответа от {0}:{1}");
            A(d, "join.probe_fail_msg", "Не удалось проверить комнату:\r\n{0}");
            A(d, "join.probe_fail_title", "Ошибка проверки");
            A(d, "join.select_car", "Выберите автомобиль.");
            A(d, "join.missing_car_msg", "Авто '{0}' не установлено локально. Продолжить?");
            A(d, "join.missing_car_title", "Нет автомобиля");
            A(d, "join.unreachable_msg", "Нет ответа от http://{0}:{1}/INFO.\r\nПроверьте:\r\n1. Сервер запущен\r\n2. Порты открыты в брандмауэре\r\n3. IP указан верно\r\n\r\nПопробовать войти всё равно?");
            A(d, "join.unreachable_title", "Сервер не отвечает");
            A(d, "room.base_only", "Только базовая игра");
            A(d, "room.tag_track_prefix", "Трасса:");
            A(d, "room.tag_ai_prefix", "[ИИ-трафик·CSP] ");

            A(d, "host.card_room", "Данные комнаты, трасса и доступные авто");
            A(d, "host.lbl_room_name", "Название комнаты");
            A(d, "host.default_room_name", "LAN-комната {0}");
            A(d, "host.lbl_max_clients", "Игроков");
            A(d, "host.chk_use_pwd", "Пароль сервера");
            A(d, "host.chk_show_pwd", "Показать");
            A(d, "host.lbl_track", "Выбор трассы / конфигурации");
            A(d, "host.lbl_port", "Порт UDP/TCP");
            A(d, "host.lbl_http_port", "Порт HTTP");
            A(d, "host.lbl_weather", "Погода");
            A(d, "host.lbl_time", "Время");
            A(d, "host.lbl_cars", "Разрешённые авто (клик для выбора, поиск и фильтр)");
            A(d, "host.mod_warn_has", "Выбрано: {0} | ⚠ Есть MOD — друзья должны их установить");
            A(d, "host.mod_warn_clean", "Выбрано: {0} | Только базовая игра / DLC");
            A(d, "host.card_rules", "Сессии, ИИ-трафик и правила физики");
            A(d, "host.lbl_mode", "Режим сессии");
            A(d, "host.mode.0", "Свободная практика");
            A(d, "host.mode.1", "Спринт-гонка");
            A(d, "host.mode.2", "Практика + Гонка");
            A(d, "host.mode.3", "Полный уик-энд (Пр + Кв + Гн)");
            A(d, "host.lbl_practice", "Практ(м)");
            A(d, "host.lbl_qualify", "Квал(м)");
            A(d, "host.lbl_laps", "Круги");
            A(d, "host.lbl_abs", "Правило ABS");
            A(d, "host.lbl_tc", "Правило TC");
            A(d, "host.assist.0", "Запрет (0)");
            A(d, "host.assist.1", "Завод (1)");
            A(d, "host.assist.2", "Принуд. (2)");
            A(d, "host.lbl_tyre_wear", "Шины(%)");
            A(d, "host.lbl_fuel_rate", "Топливо(%)");
            A(d, "host.lbl_damage", "Урон(%)");
            A(d, "host.lbl_tyres_out", "За трасс.");
            A(d, "host.chk_stability", "Стабил.");
            A(d, "host.chk_autoclutch", "Автосцеп.");
            A(d, "host.chk_autoshifter", "АвтоКПП");
            A(d, "host.chk_blankets", "Чехлы");
            A(d, "host.lbl_engine", "Движок сервера");
            A(d, "host.engine.0", "Офиц. acServer (Без ИИ)");
            A(d, "host.engine.1", "AssettoServer (ИИ-трафик + CSP)");
            A(d, "host.lbl_ai_diff", "Уровень ИИ");
            A(d, "host.ai_diff.0", "Новичок (65 km/h)");
            A(d, "host.ai_diff.1", "Стандарт (95 km/h)");
            A(d, "host.ai_diff.2", "Продвинутый (125 km/h)");
            A(d, "host.ai_diff.3", "Хардкор (155 km/h)");
            A(d, "host.lbl_ai_count", "Кол-во ИИ");
            A(d, "host.ai_status_off", "Только люди. Нужен ИИ-трафик? Нажмите 'Мастер ИИ' справа →");
            A(d, "host.ai_status_no_srv", "⚠ AssettoServer не настроен! Нажмите 'Мастер ИИ' справа →");
            A(d, "host.ai_status_no_csp", "⚠ Сервер готов, но нет локального CSP! Кнопка справа →");
            A(d, "host.ai_status_no_trk", "⚠ У трассы нет пути ИИ (fast_lane.ai). Выберите База/DLC/SRP-AI");
            A(d, "host.ai_status_ready", "✔ ИИ-трафик готов (Включена бесконечная практика)");
            A(d, "host.btn_ai_guide", "Мастер ИИ / Импорт в 1 клик");
            A(d, "host.btn_start_srv", "Запустить сервер");
            A(d, "host.btn_stop_srv", "Остановить");
            A(d, "host.btn_join_own", "Зайти на свой");
            A(d, "host.card_console", "Авто хоста и консоль сервера");
            A(d, "host.lbl_my_car", "Моё авто при входе:");
            A(d, "host.btn_copy_ip", "Копировать мой LAN IP ({0})");
            A(d, "host.log_copied_ip", "[Инфо] Локальный IP скопирован: {0}");
            A(d, "host.log_waiting", "Ожидание запуска LAN-сервера...\r\nНажмите 'Запустить сервер' для старта и вещания в локальной сети.\r\n");
            A(d, "host.log_cleaned_procs", "[Система] Завершено старых процессов сервера: {0} (порты освобождены).");
            A(d, "host.log_starting", "[Система] Запуск LAN-комнаты: {0} (Порты {1}/{2})");
            A(d, "host.log_stopped", "[Система] Сервер остановлен.");
            A(d, "host.log_beacon_on", "[Система] LAN-вещание включено. IP: {0}");
            A(d, "host.log_tags", "[Система] Теги контента: {0}");
            A(d, "host.log_hint_dotnet", "[Совет] Не найден ASP.NET Core Runtime 8.0! Установите на Шаге 2 в Мастере ИИ.");
            A(d, "host.log_hint_spline", "[Совет] У трассы отсутствует путь ИИ (ai\\fast_lane.ai)!");
            A(d, "host.log_hint_port", "[Совет] Порт занят (10048). Повторите запуск или смените порты.");

            A(d, "set.card_main", "Глобальные настройки лаунчера");
            A(d, "set.lbl_ac_path", "Папка Assetto Corsa (с acs.exe)");
            A(d, "set.btn_browse", "Обзор...");
            A(d, "set.btn_autodetect", "Автопоиск игры в Steam");
            A(d, "set.lbl_player_name", "Имя пилота (Driver Name)");
            A(d, "set.lbl_team_name", "Команда (Team)");
            A(d, "set.lbl_steam_guid", "Steam64 ID / GUID (опц.)");
            A(d, "set.lbl_language", "Язык / Language");
            A(d, "set.lbl_theme", "Тема интерфейса (Мгновенно)");
            A(d, "set.theme.0", "Тёмная тема (Dark)");
            A(d, "set.theme.1", "Светлая тема (Light)");
            A(d, "set.lbl_port", "Порт UDP/TCP по умолч.");
            A(d, "set.lbl_http_port", "HTTP порт по умолч.");
            A(d, "set.lbl_as_path", "Путь к AssettoServer.exe (ИИ-трафик · Импорт ZIP)");
            A(d, "set.btn_browse_short", "Обзор");
            A(d, "set.btn_import_as", "Импорт");
            A(d, "set.btn_ai_guide", "Мастер ИИ");
            A(d, "set.chk_confirm_mod", "Подтверждать перед установкой архивов MOD");
            A(d, "set.chk_confirm_host", "Подтверждать перед запуском LAN-сервера");
            A(d, "set.btn_save", "Сохранить всё");
            A(d, "set.btn_restore", "Сбросить по умолчанию");
            A(d, "set.btn_open_cfg", "Папка конфигов игры");
            A(d, "set.btn_open_game", "Корневая папка игры");
            A(d, "set.card_diag", "Диагностика сети и брандмауэр");
            A(d, "set.btn_firewall", "Открыть порты LAN в брандмауэре (Админ)");
            A(d, "set.btn_run_diag", "Обновить диагностику сети и файлов");
            A(d, "set.restore_confirm_msg", "Сбросить все настройки по умолчанию?\r\n(Порты, правила, запросы, тема и язык системы; файлы игры и MOD не удаляются)");
            A(d, "set.restore_confirm_title", "Сброс настроек");
            A(d, "set.restore_done_msg", "Настройки по умолчанию восстановлены!");
            A(d, "set.restore_done_title", "Готово");
            A(d, "set.fbd_desc", "Выберите папку Assetto Corsa (содержит acs.exe)");
            A(d, "set.detect_ok_msg", "Путь найден:\r\n{0}");
            A(d, "set.detect_ok_title", "Найдено");
            A(d, "set.detect_fail_msg", "Не удалось найти игру в Steam. Выберите папку вручную.");
            A(d, "set.detect_fail_title", "Не найдено");
            A(d, "set.save_ok_msg", "Все настройки сохранены!");
            A(d, "set.save_ok_title", "Сохранено");
            A(d, "set.fw_ok_msg", "Правила брандмауэра Windows добавлены (9600 / 8081 / 45678)!");
            A(d, "set.fw_ok_title", "Готово");
            A(d, "set.fw_err_msg", "Не удалось добавить правила:\r\n{0}");

            A(d, "diag.sec_net", "=== Сетевые интерфейсы (IPv4) ===");
            A(d, "diag.sec_dpi", "=== Экран и масштаб DPI ===");
            A(d, "diag.dpi_line", "  DPI окна      : {0} DPI ({1}% · Per-Monitor V2)");
            A(d, "diag.sec_files", "=== Проверка файлов игры ===");
            A(d, "diag.appid_auto", "Создаётся при запуске");
            A(d, "diag.cars_count", "  Автомобилей   : {0}");
            A(d, "diag.tracks_count", "  Трасс         : {0}");
            A(d, "diag.mods_count", "  MOD-файлов    : {0}");
            A(d, "diag.sec_ai", "=== Проверка ИИ-трафика ===");
            A(d, "diag.as_ok", "OK (Настроен)");
            A(d, "diag.as_no", "Не установлен");
            A(d, "diag.csp_ok", "OK (dwrite.dll найден)");
            A(d, "diag.csp_no", "Отсутствует (Нужен для ИИ)");
            A(d, "diag.sec_tips", "=== Подсказки для сети ===");
            A(d, "diag.tip1", "1. Одна LAN/Wi-Fi: создайте комнату — она появится у друзей.");
            A(d, "diag.tip2", "2. Через интернет: Radmin VPN / ZeroTier + Проверка IP.");
            A(d, "diag.tip3", "3. Не видно комнату? Откройте порты в брандмауэре выше.");
            A(d, "diag.tip4", "4. ИИ-трафик: настройте в 1 клик через 'Мастер ИИ'.");

            A(d, "msg.select_car_track", "Сначала выберите автомобиль и трассу.");
            A(d, "msg.need_acs_msg", "acs.exe не найден. Укажите папку игры в Настройках.");
            A(d, "msg.need_acs_title", "Игра не найдена");
            A(d, "msg.steam_call_err", "Ошибка запуска Steam:\r\n{0}");
            A(d, "msg.launch_fail_title", "Ошибка запуска");
            A(d, "msg.no_orig_exe", "AssettoCorsa.exe не найден.");
            A(d, "msg.steam_not_running_msg", "Клиент Steam не запущен!\r\nДля игры требуется запущенный Steam.\r\n\r\n[Да] Попробовать всё равно | [Нет] Открыть Steam");
            A(d, "msg.steam_not_running_title", "Steam не запущен");
            A(d, "msg.acs_launch_err", "Ошибка acs.exe:\r\n{0}");
            A(d, "msg.close_game_err", "Ошибка закрытия игры:\r\n{0}");
            A(d, "msg.folder_missing", "Папка не существует: {0}");
            A(d, "msg.7z_missing", "7-Zip не найден. Нативно поддерживаются только .zip архивы.");
            A(d, "msg.archive_unrecognized_msg", "Не удалось распознать [MOD], [AssettoServer] или [CSP].\r\nСкачайте assetto-server-win-x64.zip для Windows.");
            A(d, "msg.archive_unrecognized_title", "Неизвестный архив");
            A(d, "msg.mod_install_ok_msg", "Установка завершена! Установлено/обновлено: {0}.");
            A(d, "msg.mod_install_ok_title", "Готово");
            A(d, "msg.unsupported_archive_title", "Формат не поддерживается");
            A(d, "msg.archive_err_msg", "Ошибка распаковки или установки:\r\n{0}");
            A(d, "msg.archive_err_title", "Ошибка установки");

            A(d, "ai.net_embedded", "Встроенный Runtime (Self-Contained)");
            A(d, "ai.net_old", "Старая версия ({0}); нужен .NET 8.0");
            A(d, "ai.net_none", "Microsoft.AspNetCore.App 8.0 не найден");
            A(d, "ai.as_confirm_msg", "Найден [AssettoServer ИИ]:\r\n{0}\r\n\r\nРаспаковать в отдельную папку и привязать?\r\n{1}");
            A(d, "ai.as_confirm_title", "Обнаружен AssettoServer");
            A(d, "ai.as_done_msg", "AssettoServer установлен!\r\n\r\nПуть: {0}\r\n1. Все игроки должны установить [CSP].\r\n2. Если сервер сразу закрывается, поставьте .NET 8 (Шаг 2).");
            A(d, "ai.as_done_title", "AssettoServer готов");
            A(d, "ai.csp_game_running", "Игра acs.exe запущена. Закройте её перед установкой CSP!");
            A(d, "ai.csp_game_running_title", "Закройте игру");
            A(d, "ai.csp_confirm_msg", "Найден [CSP (Custom Shaders Patch)]:\r\n{0}\r\n\r\nУстановить dwrite.dll и extension в папку AC?\r\n{1}");
            A(d, "ai.csp_confirm_title", "Обнаружен CSP");
            A(d, "ai.csp_done_msg", "CSP установлен в корневую папку AC!\r\nПоделитесь этим ZIP с друзьями для быстрой установки.");
            A(d, "ai.csp_done_title", "CSP установлен");
            A(d, "ai.as_wrong_os_msg", "Найдено в Загрузках:\r\n{0}\r\n\r\nЭто версия Linux/macOS! Скачайте [assetto-server-win-x64.zip].");
            A(d, "ai.as_wrong_os_title", "Неверная ОС");
            A(d, "ai.as_found_msg", "Найдено в Загрузках:\r\n{0}\r\n\r\n[Да] Автоустановка (Рекомендуется)\r\n[Нет] Выбрать вручную\r\n[Отмена] Назад");
            A(d, "ai.as_found_title", "Найден AssettoServer");
            A(d, "ai.as_ofd_auto", "Выберите assetto-server-win-x64.zip (или AssettoServer.exe)");
            A(d, "ai.as_ofd_manual", "Выберите AssettoServer.exe или архив (.zip/.7z/.rar)");
            A(d, "ai.as_ofd_filter", "AssettoServer (*.zip;*.7z;*.rar;AssettoServer.exe)|*.zip;*.7z;*.rar;AssettoServer.exe|EXE (*.exe)|*.exe|Все (*.*)|*.*");
            A(d, "ai.as_conflict_msg", "⚠ Не распаковывайте AssettoServer в корень AC (конфликт steam_api64.dll)!\r\nПеретащите ZIP сюда для безопасной установки.");
            A(d, "ai.as_conflict_title", "Конфликт папок");
            A(d, "ai.as_bind_ok_msg", "Путь AssettoServer привязан:\r\n{0}");
            A(d, "ai.as_bind_ok_title", "Привязано");
            A(d, "ai.csp_found_msg", "CSP найден:\r\n{0}\r\n\r\n[Да] Установить в AC\r\n[Нет] Выбрать вручную\r\n[Отмена] Назад");
            A(d, "ai.csp_found_title", "Найден CSP");
            A(d, "ai.csp_ofd_title", "Выберите архив CSP (lights-patch-*.zip) или dwrite.dll");
            A(d, "ai.csp_ofd_filter", "CSP или dwrite.dll (*.zip;*.7z;*.rar;dwrite.dll)|*.zip;*.7z;*.rar;dwrite.dll|Все (*.*)|*.*");
            A(d, "ai.csp_incomplete_msg", "Рядом с dwrite.dll нет папки 'extension'. Выберите полный ZIP-архив!");
            A(d, "ai.csp_incomplete_title", "Неполные файлы");
            A(d, "ai.join_need_csp_msg", "В этой комнате включён [ИИ-трафик], но отсутствует CSP (dwrite.dll)!\r\n\r\n[Да] Открыть Мастер CSP\r\n[Нет] Войти всё равно\r\n[Отмена] Назад");
            A(d, "ai.join_need_csp_title", "Требуется CSP");

            A(d, "host.need_as_msg", "Выбран [AssettoServer (ИИ-трафик)], но он не настроен.\r\n\r\n[Да] Открыть Мастер ИИ\r\n[Нет] Найти AssettoServer.exe");
            A(d, "host.need_as_title", "Сервер ИИ не настроен");
            A(d, "host.no_acserver_msg", "server\\acServer.exe не найден. Проверьте файлы в Steam.");
            A(d, "host.no_acserver_title", "Нет сервера");
            A(d, "host.select_track", "Выберите трассу.");
            A(d, "host.no_spline_msg", "У трассы [{0}] нет маршрута ИИ (ai\\fast_lane.ai).\r\n[Нет] — сменить трассу, [Да] — попробовать запуск.");
            A(d, "host.no_spline_title", "Нет маршрута ИИ");
            A(d, "host.select_car", "Отметьте хотя бы 1 автомобиль.");
            A(d, "host.enter_pwd", "Включён пароль: введите его или снимите галочку.");
            A(d, "host.start_err_msg", "Ошибка запуска сервера:\r\n{0}");

            A(d, "aiguide.title", "Мастер настройки ИИ-трафика (AssettoServer) в 1 клик");
            A(d, "aiguide.banner_title", "Мастер настройки ИИ-трафика (AssettoServer)");
            A(d, "aiguide.banner_sub", "Нажмите [Поиск в Загрузках / Установить] в шагах ниже для автонастройки:");
            A(d, "aiguide.status_head", "Проверка среды ИИ (Всё зелёное = готово к запуску):");
            A(d, "aiguide.btn_refresh", "Проверить");
            A(d, "aiguide.chk1_ok", "✔ [Хост] 1. AssettoServer: Готов ({0})");
            A(d, "aiguide.chk1_no", "✖ [Хост] 1. AssettoServer: Нет (Скачайте win-x64.zip и Шаг 1)");
            A(d, "aiguide.chk2_ok", "✔ [Хост] 2. Runtime .NET 8: Готов ({0})");
            A(d, "aiguide.chk2_no", "⚠ [Хост] 2. Runtime .NET 8: {0} (Установите на Шаге 2 при вылете)");
            A(d, "aiguide.chk3_ok", "✔ [Все] 3. CSP (dwrite.dll + extension): Установлен (И у друзей)");
            A(d, "aiguide.chk3_no", "✖ [Все] 3. CSP (Custom Shaders Patch): Нет (Шаг 3)");
            A(d, "aiguide.chk4_none", "• [Трасса] 4. Путь ИИ: Трасса ещё не выбрана во вкладке Хост");
            A(d, "aiguide.chk4_ok", "✔ [Трасса] 4. Путь ИИ (fast_lane.ai): [{0}] поддерживает ИИ");
            A(d, "aiguide.chk4_no", "⚠ [Трасса] 4. Путь ИИ: [{0}] без ИИ — выберите База/DLC/SRP-AI");
            A(d, "aiguide.s1_title", "[Шаг 1 · Только хост] Установка AssettoServer");
            A(d, "aiguide.s1_desc", "1) Скачайте assetto-server-win-x64.zip (не в папку AC).\r\n2) Нажмите [2. Поиск / Установить] для распаковки и привязки.");
            A(d, "aiguide.s1_btn_dl", "1. Скачать (win-x64.zip) ↗");
            A(d, "aiguide.s1_btn_auto", "2. Поиск / Установить");
            A(d, "aiguide.s1_btn_pick", "Выбрать exe");
            A(d, "aiguide.s1_btn_open", "Папка сервера");
            A(d, "aiguide.s2_title", "[Шаг 2 · Только хост] Проверка ASP.NET Core Runtime 8.0");
            A(d, "aiguide.s2_desc", "AssettoServer нужен .NET 8. Если пункт 2 жёлтый, скачайте [Hosting Bundle]\r\nили [x64] с сайта Microsoft и нажмите Проверить.");
            A(d, "aiguide.s2_btn_dl", "Скачать .NET 8 ↗");
            A(d, "aiguide.s3_title", "[Шаг 3 · Хост + Друзья] Установка CSP");
            A(d, "aiguide.s3_desc", "1) CSP нужен всем! Скачайте lights-patch-*.zip на acstuff.club.\r\n2) Нажмите [2. Поиск / Установить CSP] для автоустановки в AC.");
            A(d, "aiguide.s3_btn_dl", "1. Сайт CSP ↗");
            A(d, "aiguide.s3_btn_auto", "2. Поиск / Установить CSP");
            A(d, "aiguide.s3_btn_open", "Папка AC");
            A(d, "aiguide.s4_title", "[Шаг 4 · Запуск и подключение]");
            A(d, "aiguide.s4_desc", "1) Нажмите [Перейти в режим ИИ], выберите трассу с маршрутом ИИ и авто;\r\n2) Запустите сервер и войдите. Друзья ставят CSP + те же MOD!");
            A(d, "aiguide.foot_tip", "Совет: любой ZIP с MOD/CSP можно просто перетащить в главное окно!");
            A(d, "aiguide.btn_switch_ai", "Перейти в режим ИИ");

            A(d, "moddlg.title", "Обнаружен MOD - Подтверждение");
            A(d, "moddlg.head", "Установить архив: {0}?");
            A(d, "moddlg.target", "Папка назначения: {0}");
            A(d, "moddlg.col_type", "Тип");
            A(d, "moddlg.col_name", "Название");
            A(d, "moddlg.col_id", "ID папки");
            A(d, "moddlg.col_author", "Автор");
            A(d, "moddlg.col_status", "Статус");
            A(d, "moddlg.status_overwrite", "Перезапись");
            A(d, "moddlg.status_new", "Новый");
            A(d, "moddlg.btn_ok", "Установить MOD");

            A(d, "srvdlg.title", "Запуск LAN-сервера");
            A(d, "srvdlg.head", "Запустить локальный LAN-сервер сейчас?");
            A(d, "srvdlg.sub_ai", "Запустит AssettoServer (ИИ-трафик) и объявит в сети:");
            A(d, "srvdlg.sub_ac", "Запустит acServer.exe и объявит в сети:");
            A(d, "srvdlg.line_room", "Комната   : {0}");
            A(d, "srvdlg.line_ip", "Лок. IP   : {0}");
            A(d, "srvdlg.line_track", "Трасса    : [{0}] {1}");
            A(d, "srvdlg.line_players", "Места/Пар.: Макс {0} чел.{1} | {2}");
            A(d, "srvdlg.line_players_ai", " + {0} ИИ");
            A(d, "srvdlg.pwd_yes", "С паролем");
            A(d, "srvdlg.pwd_no", "Без пароля");
            A(d, "srvdlg.line_ports", "Порты     : UDP/TCP {0} | HTTP {1}");
            A(d, "srvdlg.line_mode_ai", "Сессия    : Бесконечная практика ИИ");
            A(d, "srvdlg.line_mode_ac", "Сессия    : {0} (Пр {1}м / Кв {2}м / Гонка {3} кр.)");
            A(d, "srvdlg.line_rules", "Физика    : Шины {0}% | Топл {1}% | Урон {2}% | Выезд {3} | Погода {4}");
            A(d, "srvdlg.line_assists", "Помощь    : ABS({0}) / TC({1}) / Стаб({2}) / Сцеп({3}) / КПП({4}) / Чех({5})");
            A(d, "srvdlg.line_engine", "Сервер    : {0}");
            A(d, "srvdlg.engine_ai", "AssettoServer ИИ-трафик ({0}, {1} ИИ, нужен CSP)");
            A(d, "srvdlg.engine_ac", "Офиц. acServer.exe (Только люди)");
            A(d, "srvdlg.line_content", "Требуется : {0}");
            A(d, "srvdlg.cars_header", "Доступные авто ({0}):");
            A(d, "srvdlg.btn_ok", "Запустить сервер");

            return d;
        }
    }
}
