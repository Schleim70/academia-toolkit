using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
using UnityEngine.EventSystems;

namespace AcademiaMods
{
    public partial class AcademiaMod
    {
        private const int MenuVersion = 2;
        private const string BusKey = "AcademiaModMenu.v1";
        private const string SettingsPage = "#settings";
        private const string ModsPage = "#mods";
        private const string KeysPage = "#keys";
        private const int MenuWindowId = 0x5EED10;

        private static Hashtable _bus;
        private static Hashtable _me;
        private static Hashtable _host;
        private static int _hostCount = -1;

        private MelonPreferences_Category _menuCat;
        private MelonPreferences_Entry<float> _btnXEntry, _btnYEntry, _menuScaleEntry;
        private MelonPreferences_Entry<bool> _showButtonEntry, _menuToastEntry, _motionEntry;
        private MelonPreferences_Entry<string> _menuKeyEntry, _languageEntry, _pageEntry;
        private KeyCode _menuKey = KeyCode.F8;
        private string _menuKeyName;
        private bool _menuOpen;
        private string _page;
        private Rect _btnRect, _panelRect;
        private float _contentH = 200f, _scroll, _scrollTo, _barGrab;
        private float _openT, _pageT = 1f, _btnT, _toastT, _toastW;   // animation states
        private Vector2 _grab, _btnPivot, _pageFrom;
        private Hashtable _nextTab;
        private int _nextTabIndex;
        private float _nextTabDir;
        private static readonly Action PopupAction = Ui.Popup;
        private bool _dragged;
        private readonly Dictionary<string, int> _pageErrors = new Dictionary<string, int>();

        private void RegisterInMenu()
        {
            _bus = AppDomain.CurrentDomain.GetData(BusKey) as Hashtable;
            if (_bus == null)
            {
                _bus = new Hashtable();
                _bus["mods"] = new List<Hashtable>();
                _bus["typing"] = false;
                AppDomain.CurrentDomain.SetData(BusKey, _bus);
            }
            _me = new Hashtable();
            _me["id"] = ModId;
            _me["title"] = ModTitle;
            _me["version"] = Info.Version;
            _me["order"] = ModOrder;
            _me["menu"] = MenuVersion;
            _me["accent"] = ModAccent;
            _me["icon"] = new Func<Texture2D>(delegate { return LoadIcon("icon.png", ref _iconTex); });
            _me["draw"] = new Action(DrawMyPage);
            _me["hotkeys"] = ModHotkeys();
            _me["enabled"] = new Func<bool>(delegate { return _enabledEntry.Value; });
            _me["setEnabled"] = new Action<bool>(delegate (bool v) { _enabledEntry.Value = v; _enabledEntry.Category.SaveToFile(false); if (!v) DisableNow(); });
            _me["badge"] = new Func<string>(delegate { return _problem == null ? ModBadge() : null; });
            // Since menu version 2: tabs of the page and the open one. Older menus ignore both.
            _me["tabs"] = new Func<string[]>(delegate { return _problem == null ? ModTabs() : null; });
            _me["tab"] = 0;
            Mods().Add(_me);

            HarmonyLib.Harmony menuHarmony = new HarmonyLib.Harmony("AcademiaModMenu." + ModId);
            HarmonyMethod post = new HarmonyMethod(typeof(AcademiaMod), "PointerOverPostfix");
            foreach (MethodInfo m in typeof(EventSystem).GetMethods(BindingFlags.Public | BindingFlags.Instance))
            {
                if (m.Name != "IsPointerOverGameObject" || m.ReturnType != typeof(bool)) continue;
                try { menuHarmony.Patch(m, null, post); }
                catch (Exception e) { LoggerInstance.Warning("Click protection failed: " + e.Message); }
            }
        }

        private static List<Hashtable> Mods()
        {
            return (List<Hashtable>)_bus["mods"];
        }

        private static bool IsHost()
        {
            if (_bus == null) return false;
            List<Hashtable> mods = Mods();
            if (mods.Count != _hostCount)
            {
                _hostCount = mods.Count;
                mods.Sort(delegate (Hashtable a, Hashtable b) { return ((int)a["order"]).CompareTo((int)b["order"]); });
                _host = null;
                foreach (Hashtable m in mods)
                    if (_host == null || (int)m["menu"] > (int)_host["menu"]) _host = m;
            }
            return ReferenceEquals(_host, _me);
        }

        private static void PointerOverPostfix(ref bool __result)
        {
            if (__result || _instance == null || !IsHost()) return;
            Vector2 p = CurrentGuiMouse();
            if (_instance._btnRect.Contains(p) || (_instance._menuOpen && _instance._panelRect.Contains(p))) __result = true;
        }

        private static void Toast(string text, Color color)
        {
            if (_bus == null) return;
            _bus["toast"] = text;
            _bus["toastColor"] = color;
            _bus["toastUntil"] = Time.unscaledTime + 1.6f;
        }

        private static void RequestMyPage()
        {
            if (_bus != null) _bus["request"] = ModId;
        }

        private static void SaveToggle(MelonPreferences_Entry<bool> entry, MelonPreferences_Category cat, string label, string hint)
        {
            bool v = Ui.Toggle(entry.Value, label, hint);
            if (v == entry.Value) return;
            entry.Value = v;
            cat.SaveToFile(false);
        }

        private void DrawMyPage()
        {
            object scale = _bus["scale"], height = _bus["winH"];
            Ui.Motion = !(_bus["motion"] is bool) || (bool)_bus["motion"];
            Ui.Block = _bus["block"] is bool && (bool)_bus["block"];
            if (height is float) Ui.WindowHeight = (float)height;
            Ui.Begin(scale is float ? (float)scale : 1f);
            Ui.Accent = ModAccent;
            DrawMyPageContent();
            _bus["overlay"] = Ui.PopupOpen ? PopupAction : null;
        }

        private void DrawMyPageContent()
        {
            if (_problem == null)
            {
                ModPage(_me["tab"] is int ? (int)_me["tab"] : 0);
                return;
            }
            if (_problem == "off")
            {
                Ui.BeginList();
                bool on = Ui.Toggle(_enabledEntry.Value, T("Enabled"), T("Takes effect after a restart"));
                if (on != _enabledEntry.Value) { _enabledEntry.Value = on; _enabledEntry.Category.SaveToFile(false); Toast(T("Restart the game to apply"), Ui.Good); }
                Ui.EndList();
                Ui.Note(T("This mod is switched off."), Ui.Dust);
                return;
            }
            Ui.Note(_problem == "old"
                ? T("The old AcademiaMegaMod.dll or AcademiaSpeedMod.dll is still in your Mods folder. Delete it and restart the game.")
                : T("This mod doesn't work with your game version and is off. See the MelonLoader log for details."), Ui.Warn);
        }

        private static Texture2D _iconTex, _buttonTex;

        private static Texture2D LoadIcon(string resource, ref Texture2D cache)
        {
            if (cache != null) return cache;
            cache = new Texture2D(2, 2, TextureFormat.RGBA32, true);
            cache.hideFlags = HideFlags.HideAndDontSave;
            using (Stream s = typeof(AcademiaMod).Assembly.GetManifestResourceStream(resource))
            {
                if (s == null) return cache;
                byte[] data = new byte[s.Length];
                int off = 0, n;
                while (off < data.Length && (n = s.Read(data, off, data.Length - off)) > 0) off += n;
                ImageConversion.LoadImage(cache, data);
            }
            cache.filterMode = FilterMode.Trilinear;
            cache.wrapMode = TextureWrapMode.Clamp;
            return cache;
        }

        private void EnsureMenuPrefs()
        {
            if (_menuCat != null) return;
            _menuCat = MelonPreferences.CreateCategory("AcademiaModMenu", "Academia Mods - Menu");
            _btnXEntry = _menuCat.CreateEntry<float>("ButtonX", 0.945f, null, "Button position X (0-1)");
            _btnYEntry = _menuCat.CreateEntry<float>("ButtonY", 0.07f, null, "Button position Y (0-1)");
            _menuScaleEntry = _menuCat.CreateEntry<float>("Scale", 1f, null, "Menu size (0.7 - 1.8)");
            _showButtonEntry = _menuCat.CreateEntry<bool>("ShowButton", true, null, "Show the round button (the menu key always works)");
            _menuToastEntry = _menuCat.CreateEntry<bool>("ShowToasts", true, null, "Short messages at the top of the screen");
            _motionEntry = _menuCat.CreateEntry<bool>("Animations", true, null, "Animations in the menu");
            _menuKeyEntry = _menuCat.CreateEntry<string>("MenuKey", "F8", null, "Key that opens the menu (Unity KeyCode name)");
            _languageEntry = _menuCat.CreateEntry<string>("Language", "en", null, "Language code: en, de, es, fr, pt, ru, it, pl, tr, zh");
            _pageEntry = _menuCat.CreateEntry<string>("LastPage", "", null, "Internal: last opened page");
            _menuKeyName = _menuKeyEntry.Value;
            _menuKey = ParseKey(_menuKeyName, KeyCode.F8);
            _page = _pageEntry.Value;
            ApplyLanguage();
        }

        private void ApplyLanguage()
        {
            string l = (_languageEntry.Value ?? "").Trim().ToLowerInvariant();
            if (Array.IndexOf(LangCodes, l) < 0) l = "en";
            _bus["lang"] = l;
        }

        private void SetLanguage(string l)
        {
            _languageEntry.Value = l;
            ApplyLanguage();
            SaveMenu();
        }

        private void SaveMenu()
        {
            _menuCat.SaveToFile(false);
        }

        private void MenuUpdate()
        {
            if (!IsHost()) return;
            EnsureMenuPrefs();
            CaptureFromInput();
            if (_menuKeyEntry.Value != _menuKeyName)
            {
                _menuKeyName = _menuKeyEntry.Value;
                _menuKey = ParseKey(_menuKeyName, KeyCode.F8);
            }
            if (_menuKey != KeyCode.None && Input.GetKeyDown(_menuKey)) MenuKeyPressed();
            string req = _bus["request"] as string;
            if (req == null) return;
            _bus["request"] = null;
            if (_menuOpen && CurrentPage() == req) { _menuOpen = false; return; }
            _menuOpen = true;
            OpenPage(req);
        }

        private void MenuKeyPressed()
        {
            if (FirstReport(_menuKey) && !KeyIsTyping(_menuKey)) _menuOpen = !_menuOpen;
        }

        private void OpenPage(string id)
        {
            _page = id;
            _scroll = _scrollTo = 0f;
            _bus["overlay"] = null;
            _pageErrors.Remove(id);
            _pageEntry.Value = id;
        }

        private string CurrentPage()
        {
            if (_page == SettingsPage || _page == ModsPage || _page == KeysPage) return _page;
            foreach (Hashtable m in Mods()) if ((string)m["id"] == _page) return _page;
            return (string)Mods()[0]["id"];
        }

        private void MenuGui()
        {
            if (!IsHost() || _menuCat == null) return;
            Event e = Event.current;
            if (!_menuOpen)
            {
                _bus["overlay"] = null;
                if (_bus["typing"] is bool && (bool)_bus["typing"]) { _bus["typing"] = false; GUI.FocusControl(""); }
            }
            if (_bindId != null && e.rawType == EventType.KeyDown) CaptureKey(e.keyCode);
            if (GuiKeyDown(e, _menuKey)) MenuKeyPressed();

            float scale = Mathf.Clamp(_menuScaleEntry.Value, 0.7f, 1.8f) * Mathf.Clamp(Screen.height / 1080f, 0.8f, 2.5f);
            _bus["scale"] = scale;
            _bus["motion"] = _motionEntry.Value;
            Ui.Motion = _motionEntry.Value;
            Ui.Begin(scale);
            Ui.Accent = Ui.Gold;

            UpdateTitleState();
            if (_mlTarget != null) DrawLoadedLabel();
            LayoutMenu();
            if (_showButtonEntry.Value || _menuOpen) DrawMenuButton();
            else _btnRect = new Rect();
            if (_panelRect.width > 0f)
            {
                // The window grows out of the round button.
                Matrix4x4 matrix = GUI.matrix;
                Color color = GUI.color;
                if (_openT < 1f)
                {
                    float s = Mathf.Lerp(0.92f, 1f, _openT);
                    Vector3 p = new Vector3(_btnPivot.x, _btnPivot.y, 0f);
                    GUI.matrix = matrix * Matrix4x4.TRS(p, Quaternion.identity, Vector3.one)
                        * Matrix4x4.Scale(new Vector3(s, s, 1f)) * Matrix4x4.TRS(-p, Quaternion.identity, Vector3.one);
                }
                GUI.color = new Color(1f, 1f, 1f, _openT);
                Ui.Shadow(_panelRect, Ui.S(34), 0.42f);
                GUI.color = color;
                GUI.Window(MenuWindowId, _panelRect, DrawPanel, GUIContent.none, GUIStyle.none);
                GUI.matrix = matrix;
            }
            DrawToast();
        }

        private void DrawToast()
        {
            if (Event.current.type != EventType.Repaint) return;
            string text = _bus["toast"] as string;
            bool on = _menuToastEntry.Value && !string.IsNullOrEmpty(text)
                && _bus["toastUntil"] is float && (float)_bus["toastUntil"] > Time.unscaledTime;
            _toastT = Ui.Approach(_toastT, on ? 1f : 0f, on ? 18f : 12f);
            if (_toastT <= 0.01f || string.IsNullOrEmpty(text)) return;
            float w = Ui.TextWidth(text, 18) + Ui.S(48);
            _toastW = on && _toastT > 0.05f ? Ui.Approach(_toastW, w, 20f) : w;
            Rect r = new Rect(Mathf.Round((Screen.width - _toastW) / 2f), Ui.S(108) - (1f - _toastT) * Ui.S(22), _toastW, Ui.S(46));
            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, _toastT);
            Ui.Shadow(r, Ui.S(18), 0.45f);
            Ui.Fill(r, Ui.Board, r.height / 2f);
            Ui.Text(new Rect(r.center.x - w / 2f, r.y, w, r.height), text, 18, (Color)_bus["toastColor"], TextAnchor.MiddleCenter, true);
            GUI.color = old;
        }

        private void LayoutMenu()
        {
            float b = Ui.S(60), m = Ui.S(8);
            _btnRect = new Rect(
                Mathf.Round(Mathf.Clamp(_btnXEntry.Value * Screen.width, m, Mathf.Max(m, Screen.width - b - m))),
                Mathf.Round(Mathf.Clamp(_btnYEntry.Value * Screen.height, m, Mathf.Max(m, Screen.height - b - m))), b, b);
            _btnPivot = _btnRect.center;

            if (Event.current.type == EventType.Repaint) _openT = Ui.Approach(_openT, _menuOpen ? 1f : 0f, _menuOpen ? 18f : 26f);
            if (!_menuOpen && _openT < 0.02f) { _openT = 0f; _panelRect = new Rect(); return; }
            float w = Mathf.Min(Ui.S(680), Screen.width - m * 2f), h = Mathf.Min(Ui.S(512), Screen.height - m * 2f), gap = Ui.S(14);
            bool right = _btnRect.center.x < Screen.width / 2f;
            float x = right ? _btnRect.xMax + gap : _btnRect.x - gap - w;
            _panelRect = new Rect(Mathf.Round(Mathf.Clamp(x, m, Screen.width - w - m)),
                Mathf.Round(Mathf.Clamp(_btnRect.y, m, Screen.height - h - m)), w, h);
        }

        private void DrawMenuButton()
        {
            Event e = Event.current;
            int id = GUIUtility.GetControlID(0x5EED11, FocusType.Passive);
            EventType t = e.GetTypeForControl(id);
            if (t == EventType.MouseDown && e.button == 0 && _btnRect.Contains(e.mousePosition))
            {
                GUIUtility.hotControl = id;
                _grab = e.mousePosition - _btnRect.position;
                _dragged = false;
                e.Use();
            }
            else if (t == EventType.MouseDrag && GUIUtility.hotControl == id)
            {
                Vector2 p = e.mousePosition - _grab;
                if (_dragged || (p - _btnRect.position).magnitude > Ui.S(5))
                {
                    _dragged = true;
                    _btnXEntry.Value = p.x / Screen.width;
                    _btnYEntry.Value = p.y / Screen.height;
                }
                e.Use();
            }
            else if (t == EventType.MouseUp && GUIUtility.hotControl == id)
            {
                GUIUtility.hotControl = 0;
                if (_dragged) SaveMenu();
                else _menuOpen = !_menuOpen;
                e.Use();
            }
            if (e.type != EventType.Repaint) return;

            bool held = GUIUtility.hotControl == id;
            _btnT = Ui.Approach(_btnT, held && !_dragged ? -1f : _btnRect.Contains(e.mousePosition) || held ? 1f : 0f, 20f);
            Rect r = Inset(_btnRect, -Ui.S(3) * _btnT);
            float rad = _btnRect.width;
            Ui.Shadow(r, Ui.S(12), 0.45f);
            Ui.Fill(r, Color.Lerp(Ui.Chalk, Ui.Gold, _openT), rad);
            Ui.Fill(Inset(r, Ui.S(3)), Color.Lerp(Ui.Board, Ui.Key, Mathf.Clamp01(_btnT)), rad);
            Ui.Picture(Inset(r, Ui.S(8)), LoadIcon("button.png", ref _buttonTex), Color.white);

            foreach (Hashtable m in Mods())
            {
                string badge = Badge(m);
                if (string.IsNullOrEmpty(badge)) continue;
                float w = Mathf.Max(Ui.S(34), Ui.TextWidth(badge, 13) + Ui.S(14));
                Rect b = new Rect(Mathf.Round(_btnRect.center.x - w / 2f), _btnRect.yMax - Ui.S(11), w, Ui.S(21));
                Ui.Fill(b, (Color)m["accent"], b.height / 2f);
                Ui.Text(b, badge, 13, Ui.Rail, TextAnchor.MiddleCenter, true);
                break;
            }
        }

        private static string Badge(Hashtable m)
        {
            try { return ((Func<string>)m["badge"])(); }
            catch { return null; }
        }

        private static Rect Inset(Rect r, float d)
        {
            return new Rect(r.x + d, r.y + d, r.width - d * 2f, r.height - d * 2f);
        }

        // ---------------------------------------------------------------- window

        private void DrawPanel(int windowId)
        {
            Event e = Event.current;
            GUI.color = new Color(1f, 1f, 1f, _openT);
            if (e.type == EventType.Layout && _nextTab != null)
            {
                _nextTab["tab"] = _nextTabIndex;
                _nextTab = null;
                StartPage(new Vector2(_nextTabDir, 0f));
            }
            string page = CurrentPage();
            float w = _panelRect.width, h = _panelRect.height, rail = Ui.S(196), r = Ui.S(16);

            // An open dropdown list lies above everything, so it gets the mouse first.
            Action overlay = _bus["overlay"] as Action;
            _bus["winH"] = h;
            _bus["block"] = overlay != null;
            Ui.WindowHeight = h;
            Ui.Block = overlay != null;
            if (overlay != null && e.type != EventType.Repaint && e.type != EventType.Layout) overlay();

            Ui.Fill(new Rect(0, 0, w, h), Ui.Board, r);
            Ui.Fill(new Rect(0, 0, rail, h), Ui.Rail, r);
            Ui.Fill(new Rect(rail - r, 0, r, h), Ui.Rail, 1);
            Ui.Accent = Ui.Gold;

            Hashtable current = DrawNavigation(page, rail, h);

            string title = current != null ? (string)current["title"]
                : page == ModsPage ? T("Installed mods") : page == KeysPage ? T("Hotkeys") : T("Menu settings");
            float x = rail + Ui.S(22), head = Ui.S(58);
            Ui.Text(new Rect(x, 0, w - x - Ui.S(130), head), title, 21, Ui.Chalk, TextAnchor.MiddleLeft, true);
            if (current != null)
                Ui.Text(new Rect(x + Ui.TextWidth(title, 21) + Ui.S(10), Ui.S(3), Ui.S(70), head), "v" + (string)current["version"], 13, Ui.Dust, TextAnchor.MiddleLeft, false);
            Rect close = new Rect(w - Ui.S(48), Ui.S(13), Ui.S(32), Ui.S(32));
            float hot = Ui.Anim(0x5EED20, Ui.Hover(close) ? 1f : 0f, 18f);
            Ui.Fill(close, new Color(Ui.Key.r, Ui.Key.g, Ui.Key.b, hot), Ui.S(9));
            Ui.Icon(close.center, 18, Ic.Close, Color.Lerp(Ui.Dust, Ui.Chalk, hot));
            if (Ui.Click(close)) _menuOpen = false;

            string[] tabs = TabsOf(current);
            if (tabs != null) head = DrawTabs(current, tabs, x, Ui.S(52), w);
            Ui.Fill(new Rect(rail, head, w - rail, 1f), Ui.Hairline, 1);

            Rect view = new Rect(rail, head + 1f, w - rail, Mathf.Max(1f, h - head - 1f));
            DrawPageContent(current, page, view);
            DrawScrollbar(view);

            if (e.type == EventType.Repaint)
            {
                overlay = _bus["overlay"] as Action;
                if (overlay != null) overlay();
            }
            else if (e.type == EventType.MouseDown) { GUI.FocusControl(""); e.Use(); }
        }

        private static string[] TabsOf(Hashtable m)
        {
            Func<string[]> f = m == null || !m.ContainsKey("tabs") ? null : m["tabs"] as Func<string[]>;
            try { return f == null ? null : f(); }
            catch { return null; }
        }

        // Mods at the top, everything about the menu itself at the bottom.
        private Hashtable DrawNavigation(string page, float rail, float h)
        {
            float pad = Ui.S(10), cell = Ui.S(44), gap = Ui.S(4), y = Ui.S(14);
            List<Hashtable> mods = Mods();
            Hashtable current = null;
            string[] own = { ModsPage, KeysPage, SettingsPage };
            string[] names = { T("Mods"), T("Hotkeys"), T("Settings") };
            Ic[] icons = { Ic.Grid, Ic.Keys, Ic.Sliders };
            int total = mods.Count + own.Length;
            float bottom = Mathf.Max(y + mods.Count * (cell + gap), h - Ui.S(14) - own.Length * (cell + gap) + gap);

            int active = 0;
            for (int i = 0; i < total; i++)
                if ((i < mods.Count ? (string)mods[i]["id"] : own[i - mods.Count]) == page) active = i;
            float ay = active < mods.Count ? y + active * (cell + gap) : bottom + (active - mods.Count) * (cell + gap);
            Ui.Fill(new Rect(pad, Ui.Anim(0x5EED21, ay, 18f), rail - pad * 2f, cell), Ui.Key, Ui.S(10));

            for (int i = 0; i < total; i++)
            {
                bool mod = i < mods.Count, on = i == active;
                Hashtable m = mod ? mods[i] : null;
                if (mod && on) current = m;
                Rect c = new Rect(pad, mod ? y + i * (cell + gap) : bottom + (i - mods.Count) * (cell + gap), rail - pad * 2f, cell);
                float hot = Ui.Anim(0x5EED30 + i, !on && Ui.Hover(c) ? 1f : 0f, 18f);
                float sel = Ui.Anim(0x5EED50 + i, on ? 1f : 0f, 16f);
                Ui.Fill(c, new Color(Ui.Key.r, Ui.Key.g, Ui.Key.b, hot * 0.45f), Ui.S(10));
                Color fg = Color.Lerp(Ui.Dust, Ui.Chalk, Mathf.Max(hot, sel));
                bool off = mod && m.ContainsKey("enabled") && !((Func<bool>)m["enabled"])();
                string side = mod ? (off ? T("Off") : Badge(m)) : null;
                float sw = string.IsNullOrEmpty(side) ? 0f : Ui.TextWidth(side, 13);
                if (mod)
                {
                    float s = Ui.S(26);
                    Ui.Picture(new Rect(c.x + Ui.S(9), Mathf.Round(c.center.y - s / 2f), s, s), ((Func<Texture2D>)m["icon"])(),
                        new Color(1f, 1f, 1f, off ? 0.4f : Mathf.Lerp(0.8f, 1f, Mathf.Max(hot, sel))));
                }
                else Ui.Icon(new Vector2(c.x + Ui.S(22), c.center.y), 20, icons[i - mods.Count], fg);
                Ui.Text(new Rect(c.x + Ui.S(44), c.y, c.width - Ui.S(54) - sw - (sw > 0f ? Ui.S(6) : 0f), c.height),
                    mod ? (string)m["title"] : names[i - mods.Count], 15, fg, TextAnchor.MiddleLeft, true);
                if (sw > 0f) Ui.Text(new Rect(c.xMax - Ui.S(10) - sw, c.y, sw, c.height), side, 13, off ? Ui.Dust : (Color)m["accent"], TextAnchor.MiddleRight, true);
                if (!Ui.Click(c) || on) continue;
                if (!mod && own[i - mods.Count] == KeysPage) _bindId = null;
                OpenPage(mod ? (string)m["id"] : own[i - mods.Count]);
                StartPage(new Vector2(0f, i > active ? 1f : -1f));
            }
            return current;
        }

        private float DrawTabs(Hashtable m, string[] tabs, float x, float y, float w)
        {
            float h = Ui.S(40), gap = Ui.S(24), ux = x, uw = 0f;
            int sel = m["tab"] is int ? Mathf.Clamp((int)m["tab"], 0, tabs.Length - 1) : 0;
            Color accent = (Color)m["accent"];
            for (int i = 0; i < tabs.Length; i++)
            {
                float tw = Ui.TextWidth(tabs[i], 15);
                Rect c = new Rect(x - Ui.S(6), y, tw + Ui.S(12), h);
                if (i == sel) { ux = x; uw = tw; }
                float hot = Ui.Anim(0x5EED70 + i, i == sel || Ui.Hover(c) ? 1f : 0f, 18f);
                Ui.Text(new Rect(x, y, tw, h - Ui.S(2)), tabs[i], 15, Color.Lerp(Ui.Dust, Ui.Chalk, hot), TextAnchor.MiddleLeft, true);
                if (Ui.Click(c) && i != sel)
                {
                    _nextTab = m;
                    _nextTabIndex = i;
                    _nextTabDir = i > sel ? 1f : -1f;
                }
                x += tw + gap;
            }
            ux = Ui.Anim(0x5EED22, ux, 18f);
            uw = Ui.Anim(0x5EED23, uw, 18f);
            Ui.Fill(new Rect(ux, y + h - Ui.S(3), uw, Ui.S(3)), accent, Ui.S(2));
            return y + h;
        }

        private void StartPage(Vector2 from)
        {
            _pageT = 0f;
            _pageFrom = from;
            _scroll = _scrollTo = 0f;
            _bus["overlay"] = null;
        }

        private void DrawPageContent(Hashtable current, string page, Rect view)
        {
            Event e = Event.current;
            float max = Mathf.Max(0f, _contentH - view.height);
            if (e.type == EventType.ScrollWheel && view.Contains(e.mousePosition)) { _scrollTo += e.delta.y * Ui.S(30); e.Use(); }
            _scrollTo = Mathf.Clamp(_scrollTo, 0f, max);
            if (e.type == EventType.Repaint)
            {
                _scroll = Mathf.Abs(_scroll - _scrollTo) < 0.5f ? _scrollTo : Ui.Approach(_scroll, _scrollTo, 20f);
                _pageT = Ui.Approach(_pageT, 1f, 16f);
            }

            Ui.Typing = false;
            Color old = GUI.color;
            GUI.color = new Color(old.r, old.g, old.b, old.a * _pageT);
            Vector2 off = _pageFrom * (Ui.S(26) * (1f - _pageT));
            GUI.BeginGroup(view);
            GUILayout.BeginArea(new Rect(off.x, off.y, view.width, view.height));
            GUILayout.BeginScrollView(new Vector2(0f, Mathf.Round(_scroll)), false, false, GUIStyle.none, GUIStyle.none, GUIStyle.none);
            Ui.BeginPage();
            int errors;
            _pageErrors.TryGetValue(page, out errors);
            if (errors >= 10)
                Ui.Note(T("This page failed. See the MelonLoader log."), Ui.Warn);
            else
            {
                try
                {
                    if (current != null)
                    {
                        if ((int)current["menu"] < 2) _bus["overlay"] = null;
                        ((Action)current["draw"])();
                    }
                    else
                    {
                        if (page == ModsPage) DrawModsPage();
                        else if (page == KeysPage) DrawKeysPage();
                        else DrawMenuSettings();
                        _bus["overlay"] = Ui.PopupOpen ? PopupAction : null;
                    }
                }
                catch (Exception ex)
                {
                    _pageErrors[page] = errors + 1;
                    LoggerInstance.Error("Menu page '" + page + "' failed: " + ex);
                }
            }
            Ui.EndPage();
            // The page may come from another DLL with its own Ui class, so ask Unity for the focused field.
            string field = GUI.GetNameOfFocusedControl();
            _bus["typing"] = Ui.Typing || Time.unscaledTime < _bindQuiet || (field != null && field.StartsWith("Academia"));
            if (e.type == EventType.Repaint) _contentH = GUILayoutUtility.GetLastRect().height;
            GUILayout.EndScrollView();
            GUILayout.EndArea();
            GUI.EndGroup();
            GUI.color = old;

            float fade = Ui.S(26);
            Color board = Ui.Board;
            board.a = Mathf.Clamp01(_scroll / fade);
            Ui.EdgeFade(new Rect(view.x, view.y, view.width, fade), board, true);
            board.a = Mathf.Clamp01((max - _scroll) / fade);
            Ui.EdgeFade(new Rect(view.x, view.yMax - fade - Ui.S(12), view.width, fade), board, false);
            if (board.a > 0.003f) Ui.Fill(new Rect(view.x, view.yMax - Ui.S(12), view.width - Ui.S(12), Ui.S(12)), board, 1);
        }

        private void DrawScrollbar(Rect view)
        {
            float max = _contentH - view.height;
            if (max <= 1f) return;
            Event e = Event.current;
            int id = GUIUtility.GetControlID(0x5EED12, FocusType.Passive);
            EventType t = e.GetTypeForControl(id);
            float pad = Ui.S(10), track = view.height - pad * 2f, bar = Mathf.Max(Ui.S(36), track * view.height / _contentH), run = track - bar;
            Rect zone = new Rect(view.xMax - Ui.S(16), view.y + pad, Ui.S(16), track);
            float at = zone.y + run * Mathf.Clamp01(_scroll / max);
            if (t == EventType.MouseDown && e.button == 0 && zone.Contains(e.mousePosition))
            {
                GUIUtility.hotControl = id;
                _barGrab = e.mousePosition.y >= at && e.mousePosition.y <= at + bar ? e.mousePosition.y - at : bar / 2f;
                _scrollTo = Mathf.Clamp01((e.mousePosition.y - _barGrab - zone.y) / run) * max;
                e.Use();
            }
            else if (t == EventType.MouseDrag && GUIUtility.hotControl == id)
            {
                _scroll = _scrollTo = Mathf.Clamp01((e.mousePosition.y - _barGrab - zone.y) / run) * max;
                e.Use();
            }
            else if (t == EventType.MouseUp && GUIUtility.hotControl == id) { GUIUtility.hotControl = 0; e.Use(); }
            float hot = Ui.Anim(0x5EED24, GUIUtility.hotControl == id || Ui.Hover(zone) ? 1f : 0f, 18f);
            float w = Ui.S(4) + Ui.S(3) * hot;
            Ui.Fill(new Rect(view.xMax - Ui.S(5) - w, at, w, bar), Color.Lerp(Ui.Key, Ui.KeyHover, hot), Ui.S(3));
        }

        // ---------------------------------------------------------------- settings page

        private void DrawMenuSettings()
        {
            Ui.BeginList();
            int lang = Mathf.Max(0, Array.IndexOf(LangCodes, (string)_bus["lang"]));
            int pick = Ui.Dropdown(T("Language"), null, LangNames, lang);
            if (pick != lang) SetLanguage(LangCodes[pick]);
            int d = Ui.Stepper(T("Size"), null, Mathf.RoundToInt(_menuScaleEntry.Value * 100f) + " %");
            if (d != 0)
            {
                _menuScaleEntry.Value = Mathf.Clamp(Mathf.Round((_menuScaleEntry.Value + d * 0.1f) * 10f) / 10f, 0.7f, 1.8f);
                SaveMenu();
            }
            SaveToggle(_motionEntry, _menuCat, T("Animations"), null);
            SaveToggle(_menuToastEntry, _menuCat, T("Short messages"), T("e.g. when the speed changes"));
            SaveToggle(_showButtonEntry, _menuCat, T("Show round button"),
                _showButtonEntry.Value ? T("Drag the round button to move it.") : T("Without it, open the menu with {0}", _menuKey));
            Ui.EndList();

            Ui.Section(T("About"));
            Ui.BeginCard();
            Rect[] b = Ui.Row(38, 1, 1);
            if (Ui.Button(b[0], Ic.Link, T("Project page"), false, true)) Application.OpenURL(ProjectUrl);
            if (Ui.Button(b[1], Ic.Link, T("Report a problem"), false, true)) Application.OpenURL(ProjectUrl + "/issues");
            Ui.Space(8);
            if (Ui.Button(Ui.Line(38), Ic.Copy, T("Copy info for bug reports"), false, true)) CopyInfo();
            Ui.EndCard();
        }

        private static void CopyInfo()
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.AppendLine("Academia Toolkit info");
            foreach (Hashtable m in Mods()) sb.AppendLine((string)m["title"] + " v" + (string)m["version"]);
            sb.AppendLine("Game " + Application.version + ", Unity " + Application.unityVersion);
            sb.AppendLine("MelonLoader " + MelonLoader.BuildInfo.Version);
            sb.AppendLine("Language " + (_bus == null ? "en" : (string)_bus["lang"]));
            GUIUtility.systemCopyBuffer = sb.ToString();
            Toast(T("Copied"), Ui.Good);
        }

        private const string ProjectUrl = "https://github.com/Schleim70/academia-toolkit";
    }
}
