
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
        private const int MenuVersion = 1;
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
        private MelonPreferences_Entry<bool> _showButtonEntry, _menuToastEntry;
        private MelonPreferences_Entry<string> _menuKeyEntry, _languageEntry, _pageEntry;
        private KeyCode _menuKey = KeyCode.F8;
        private string _menuKeyName;
        private bool _menuOpen;
        private string _page;
        private Rect _btnRect, _panelRect;
        private float _panelH, _contentH = 200f;
        private Vector2 _scroll, _grab;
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
            if (_instance._btnRect.Contains(p) || _instance._panelRect.Contains(p)) __result = true;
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
            SaveToggle(entry, cat, label, hint, Ic.None);
        }

        private static void SaveToggle(MelonPreferences_Entry<bool> entry, MelonPreferences_Category cat, string label, string hint, Ic icon)
        {
            bool v = Ui.Toggle(entry.Value, label, hint, icon, Ui.Dust);
            if (v == entry.Value) return;
            entry.Value = v;
            cat.SaveToFile(false);
        }

        private void DrawMyPage()
        {
            object scale = _bus["scale"];
            Ui.Begin(scale is float ? (float)scale : 1f);
            Ui.Accent = ModAccent;
            if (_problem == null) { ModPage(); return; }
            if (_problem == "off")
            {
                Ui.BeginCard();
                bool on = Ui.Toggle(_enabledEntry.Value, T("Enabled"), T("Takes effect after a restart"));
                if (on != _enabledEntry.Value) { _enabledEntry.Value = on; _enabledEntry.Category.SaveToFile(false); Toast(T("Restart the game to apply"), Ui.Good); }
                Ui.EndCard();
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
            if (FirstReport(_menuKey) && TypingTarget() == null) _menuOpen = !_menuOpen;
        }

        private void OpenPage(string id)
        {
            _page = id;
            _scroll = Vector2.zero;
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
            if (!_menuOpen && Ui.Typing) { Ui.Typing = false; _bus["typing"] = false; GUI.FocusControl(""); }
            if (GuiKeyDown(e, _menuKey)) MenuKeyPressed();

            float scale = Mathf.Clamp(_menuScaleEntry.Value, 0.7f, 1.8f) * Mathf.Clamp(Screen.height / 1080f, 0.8f, 2.5f);
            _bus["scale"] = scale;
            Ui.Begin(scale);

            DrawToast();
            UpdateTitleState();
            if (_mlTarget != null) DrawLoadedLabel();
            LayoutMenu();
            if (_showButtonEntry.Value || _menuOpen) DrawMenuButton();
            else _btnRect = new Rect();
            if (_panelRect.width > 0f) GUI.Window(MenuWindowId, _panelRect, DrawPanel, GUIContent.none, GUIStyle.none);
        }

        private void DrawToast()
        {
            if (!_menuToastEntry.Value || !(_bus["toastUntil"] is float)) return;
            float left = (float)_bus["toastUntil"] - Time.unscaledTime;
            string text = _bus["toast"] as string;
            if (left <= 0f || string.IsNullOrEmpty(text)) return;
            float w = Ui.TextWidth(text, 20) + Ui.S(40), a = Mathf.Clamp01(left / 0.3f);
            Rect r = new Rect(Mathf.Round((Screen.width - w) / 2f), Ui.S(108), w, Ui.S(44));
            Color bg = Ui.Board, fg = (Color)_bus["toastColor"];
            bg.a *= a;
            fg.a *= a;
            Ui.Fill(r, bg, r.height / 2f);
            Ui.Text(r, text, 20, fg, TextAnchor.MiddleCenter, true);
        }

        private void LayoutMenu()
        {
            float b = Ui.S(60), m = Ui.S(8), w = Ui.S(380);
            _btnRect = new Rect(
                Mathf.Round(Mathf.Clamp(_btnXEntry.Value * Screen.width, m, Mathf.Max(m, Screen.width - b - m))),
                Mathf.Round(Mathf.Clamp(_btnYEntry.Value * Screen.height, m, Mathf.Max(m, Screen.height - b - m))), b, b);

            float railH = Ui.S(46) * (Mods().Count + 3) + Ui.S(20);
            float full = Mathf.Min(Screen.height - m * 2, Mathf.Max(railH, _contentH + Ui.S(54)));
            if (Event.current.type == EventType.Repaint)
            {
                float target = _menuOpen ? full : 0f;
                _panelH = Mathf.Lerp(_panelH, target, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
                if (Mathf.Abs(_panelH - target) < 1f) _panelH = target;
            }
            if (!_menuOpen && _panelH < 1f) { _panelRect = new Rect(); return; }
            bool right = _btnRect.center.x < Screen.width / 2f;
            _panelRect = new Rect(right ? _btnRect.xMax + m : _btnRect.x - m - w,
                Mathf.Clamp(_btnRect.y, m, Mathf.Max(m, Screen.height - full - m)), w, Mathf.Max(1f, Mathf.Round(_panelH)));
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

            Rect shadow = _btnRect;
            shadow.y += Ui.S(3);
            Ui.Fill(shadow, new Color(0f, 0f, 0f, 0.3f), shadow.width / 2f);
            Ui.Fill(_btnRect, Ui.Chalk, _btnRect.width / 2f);
            Ui.Fill(Inset(_btnRect, Ui.S(3)), _menuOpen || _btnRect.Contains(e.mousePosition) ? Ui.KeyHover : Ui.Key, _btnRect.width / 2f);
            GUI.DrawTexture(Inset(_btnRect, Ui.S(6)), LoadIcon("button.png", ref _buttonTex), ScaleMode.ScaleToFit, true);

            foreach (Hashtable m in Mods())
            {
                string badge = null;
                try { badge = ((Func<string>)m["badge"])(); }
                catch { }
                if (string.IsNullOrEmpty(badge)) continue;
                float w = Mathf.Max(Ui.S(30), Ui.TextWidth(badge, 12) + Ui.S(12));
                Rect r = new Rect(Mathf.Round(_btnRect.center.x - w / 2f), _btnRect.yMax - Ui.S(11), w, Ui.S(19));
                Ui.Fill(r, (Color)m["accent"], r.height / 2f);
                Ui.Text(r, badge, 12, Color.white, TextAnchor.MiddleCenter, true);
                break;
            }
        }

        private static Rect Inset(Rect r, float d)
        {
            return new Rect(r.x + d, r.y + d, r.width - d * 2f, r.height - d * 2f);
        }

        private void DrawPanel(int windowId)
        {
            string page = CurrentPage();
            float w = _panelRect.width, h = _panelRect.height, rail = Ui.S(60), head = Ui.S(46);
            Ui.Fill(new Rect(0, 0, w, h), Ui.Board, Ui.S(14));
            Ui.Fill(new Rect(0, 0, rail, h), Ui.Rail, Ui.S(14));

            Hashtable current = null;
            float y = Ui.S(10), cellH = Ui.S(46), icon = Ui.S(34);
            Rect modsCell = new Rect(0, y, rail, cellH);
            bool modsActive = page == ModsPage;
            if (modsActive) Ui.Fill(new Rect(0, y + Ui.S(9), Ui.S(4), Ui.S(28)), Ui.Chalk, Ui.S(2));
            DrawGridIcon(modsCell, modsActive || Ui.Hover(modsCell) ? Ui.Chalk : Ui.Dust);
            if (Ui.Click(modsCell)) { _mlChanged = false; OpenPage(ModsPage); }
            y += cellH;
            foreach (Hashtable m in Mods())
            {
                string id = (string)m["id"];
                bool active = id == page;
                if (active) current = m;
                Rect cell = new Rect(0, y, rail, cellH);
                if (active) Ui.Fill(new Rect(0, y + Ui.S(9), Ui.S(4), Ui.S(28)), (Color)m["accent"], Ui.S(2));
                if (Event.current.type == EventType.Repaint)
                {
                    Color old = GUI.color;
                    GUI.color = new Color(1f, 1f, 1f, active || Ui.Hover(cell) ? 1f : 0.6f);
                    GUI.DrawTexture(new Rect(Mathf.Round((rail - icon) / 2f), y + Ui.S(6), icon, icon),
                        ((Func<Texture2D>)m["icon"])(), ScaleMode.ScaleToFit, true);
                    GUI.color = old;
                }
                if (Ui.Click(cell)) OpenPage(id);
                y += cellH;
            }
            Rect gear = new Rect(0, Mathf.Max(y + cellH, h - Ui.S(52)), rail, cellH);
            Rect keysCell = new Rect(0, gear.y - cellH, rail, cellH);
            bool keysActive = page == KeysPage;
            if (keysActive) Ui.Fill(new Rect(0, keysCell.y + Ui.S(9), Ui.S(4), Ui.S(28)), Ui.Chalk, Ui.S(2));
            DrawKeysIcon(keysCell, keysActive || Ui.Hover(keysCell) ? Ui.Chalk : Ui.Dust);
            if (Ui.Click(keysCell)) { _bindId = null; OpenPage(KeysPage); }
            if (page == SettingsPage) Ui.Fill(new Rect(0, gear.y + Ui.S(9), Ui.S(4), Ui.S(28)), Ui.Chalk, Ui.S(2));
            DrawSlidersIcon(gear, page == SettingsPage || Ui.Hover(gear) ? Ui.Chalk : Ui.Dust);
            if (Ui.Click(gear)) OpenPage(SettingsPage);

            string title = current == null ? (page == ModsPage ? T("Installed mods") : page == KeysPage ? T("Hotkeys") : T("Menu settings")) : (string)current["title"];
            float hx = rail + Ui.S(14);
            if (current != null && Event.current.type == EventType.Repaint)
            {
                float ls = Ui.S(24);
                GUI.DrawTexture(new Rect(hx, Mathf.Round((head - ls) / 2f), ls, ls), ((Func<Texture2D>)current["icon"])(), ScaleMode.ScaleToFit, true);
            }
            if (current != null) hx += Ui.S(32);
            else if (page == ModsPage)
            {
                DrawGridIcon(new Rect(hx, 0, Ui.S(24), head), Ui.Chalk);
                hx += Ui.S(32);
            }
            else if (page == KeysPage)
            {
                DrawKeysIcon(new Rect(hx, 0, Ui.S(28), head), Ui.Chalk);
                hx += Ui.S(36);
            }
            Ui.Text(new Rect(hx, 0, w - hx - Ui.S(50), head), title, 17, Ui.Chalk, TextAnchor.MiddleLeft, true);
            if (current != null)
            {
                string ver = "v" + (string)current["version"];
                float vw = Ui.TextWidth(title, 17) + Ui.S(10);
                float pw = Ui.TextWidth(ver, 10) + Ui.S(12);
                if (hx + vw + pw < w - Ui.S(50))
                {
                    Rect pr = new Rect(Mathf.Round(hx + vw), Mathf.Round((head - Ui.S(18)) / 2f), pw, Ui.S(18));
                    Ui.Fill(pr, Ui.Key, pr.height / 2f);
                    Ui.Text(pr, ver, 10, Ui.Dust, TextAnchor.MiddleCenter, true);
                }
            }
            Ui.Fill(new Rect(rail + Ui.S(12), head - 1, w - rail - Ui.S(24), Mathf.Max(1, Ui.S(1))), Ui.Key, 1);
            Rect close = new Rect(w - Ui.S(40), Ui.S(9), Ui.S(28), Ui.S(28));
            bool closeHot = Ui.Hover(close);
            if (closeHot) Ui.Fill(close, Ui.Key, Ui.S(7));
            Ui.Text(close, "×", 20, closeHot ? Ui.Chalk : Ui.Dust, TextAnchor.MiddleCenter, false);
            if (Ui.Click(close)) _menuOpen = false;

            Ui.Typing = false;
            Rect view = new Rect(rail, head, w - rail, Mathf.Max(1f, h - head - Ui.S(4)));
            GUILayout.BeginArea(view);
            _scroll = GUILayout.BeginScrollView(_scroll, false, false, GUIStyle.none, GUIStyle.none, GUIStyle.none);
            Ui.BeginPage();
            int errors;
            _pageErrors.TryGetValue(page, out errors);
            if (errors >= 10)
                Ui.Note(T("This page failed. See the MelonLoader log."), Ui.Warn);
            else
            {
                try
                {
                    if (current == null) { if (page == ModsPage) DrawModsPage(); else if (page == KeysPage) DrawKeysPage(); else DrawMenuSettings(); }
                    else ((Action)current["draw"])();
                }
                catch (Exception ex)
                {
                    _pageErrors[page] = errors + 1;
                    LoggerInstance.Error("Menu page '" + page + "' failed: " + ex);
                }
            }
            Ui.EndPage();
            _bus["typing"] = Ui.Typing;
            if (Event.current.type == EventType.Repaint) _contentH = GUILayoutUtility.GetLastRect().height;
            GUILayout.EndScrollView();
            GUILayout.EndArea();

            if (_panelH + 1f >= Screen.height - Ui.S(8) * 2 && _contentH > view.height + 1f)
            {
                float bar = view.height * view.height / _contentH;
                float pos = (view.height - bar) * Mathf.Clamp01(_scroll.y / (_contentH - view.height));
                Ui.Fill(new Rect(w - Ui.S(7), view.y + pos, Ui.S(3), bar), Ui.KeyHover, Ui.S(2));
            }
        }

        private static void DrawSlidersIcon(Rect cell, Color c)
        {
            float w = Ui.S(22), x = Mathf.Round(cell.center.x - w / 2f), k = Ui.S(7), l = Ui.S(2);
            float[] knob = { 0.75f, 0.15f, 0.5f };
            for (int i = 0; i < 3; i++)
            {
                float y = Mathf.Round(cell.center.y + (i - 1) * Ui.S(8));
                Ui.Fill(new Rect(x, Mathf.Round(y - l / 2f), w, l), c, 1);
                Ui.Fill(new Rect(Mathf.Round(x + (w - k) * knob[i]), Mathf.Round(y - k / 2f), k, k), c, k / 2f);
            }
        }

        private void DrawMenuSettings()
        {
            Ui.Accent = new Color32(0x5F, 0xA8, 0x92, 0xFF);

            Ui.BeginCard();
            int d = Ui.Stepper(T("Size"), Mathf.RoundToInt(_menuScaleEntry.Value * 100f) + " %");
            if (d != 0)
            {
                _menuScaleEntry.Value = Mathf.Clamp(Mathf.Round((_menuScaleEntry.Value + d * 0.1f) * 10f) / 10f, 0.7f, 1.8f);
                SaveMenu();
            }
            Ui.Space(6);
            Ui.Section(Ic.None, T("Language"));
            string lang = (string)_bus["lang"];
            for (int i = 0; i < LangCodes.Length; i += 3)
            {
                if (i > 0) Ui.Space(6);
                Rect[] c = Ui.Row(30, 1, 1, 1);
                for (int j = 0; j < 3 && i + j < LangCodes.Length; j++)
                    if (Ui.Button(c[j], LangNames[i + j], lang == LangCodes[i + j])) SetLanguage(LangCodes[i + j]);
            }
            Ui.EndCard();

            Ui.BeginCard();
            SaveToggle(_showButtonEntry, _menuCat, T("Show round button"),
                T("Without it, open the menu with {0}", _menuKey));
            SaveToggle(_menuToastEntry, _menuCat, T("Short messages"), T("e.g. when the speed changes"));
            Ui.EndCard();

            Ui.BeginCard();
            foreach (Hashtable m in Mods()) Ui.KeyValue((string)m["title"], (string)m["version"], Ui.Chalk);
            Ui.EndCard();
            Ui.Note(T("Drag the round button to move it."), Ui.Dust);
        }
    }
}
