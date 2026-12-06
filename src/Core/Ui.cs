
using System;
using System.Collections.Generic;
using UnityEngine;

namespace AcademiaMods
{
    internal enum Ic { None, Speed, Repair, Events, Loading, Money, Star, Flask, Warn, Check, Clock, Lock }

    internal static class Ui
    {
        public static readonly Color Board = new Color32(0x1D, 0x2F, 0x2A, 0xFA);
        public static readonly Color Rail = new Color32(0x16, 0x25, 0x21, 0xFF);
        public static readonly Color Card = new Color32(0x28, 0x40, 0x39, 0xFF);
        public static readonly Color Key = new Color32(0x3A, 0x56, 0x4D, 0xFF);
        public static readonly Color KeyHover = new Color32(0x4E, 0x73, 0x67, 0xFF);
        public static readonly Color Chalk = new Color32(0xF4, 0xF1, 0xE6, 0xFF);
        public static readonly Color Dust = new Color32(0xA9, 0xBD, 0xB4, 0xFF);
        public static readonly Color Good = new Color32(0x7B, 0xDB, 0x97, 0xFF);
        public static readonly Color Bad = new Color32(0xFF, 0x6B, 0x61, 0xFF);
        public static readonly Color Warn = new Color32(0xFF, 0xB3, 0x5C, 0xFF);
        public static Color Accent = Color.white;

        private static float _scale = -1f;
        private static Font _font;
        private static GUIStyle _text, _note, _card, _page, _field;
        private static string _focusName;
        public static bool Typing;
        private static Texture2D _cardTex;
        private static readonly Dictionary<int, GUIStyle> _round = new Dictionary<int, GUIStyle>();


        private static readonly Dictionary<Ic, Texture2D> _icons = new Dictionary<Ic, Texture2D>();

        private static bool InPoly(float[] p, float x, float y)
        {
            bool inside = false;
            for (int i = 0, j = p.Length - 2; i < p.Length; j = i, i += 2)
                if ((p[i + 1] > y) != (p[j + 1] > y) && x < (p[j] - p[i]) * (y - p[i + 1]) / (p[j + 1] - p[i + 1]) + p[i])
                    inside = !inside;
            return inside;
        }
        private static bool InBox(float x, float y, float x0, float y0, float x1, float y1) { return x >= x0 && x <= x1 && y >= y0 && y <= y1; }
        private static bool InRing(float x, float y, float cx, float cy, float ro, float ri)
        {
            float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
            return d <= ro && d >= ri;
        }

        private static readonly float[] PolySpeedA = { 0.10f, 0.20f, 0.10f, 0.80f, 0.50f, 0.50f };
        private static readonly float[] PolySpeedB = { 0.48f, 0.20f, 0.48f, 0.80f, 0.90f, 0.50f };
        private static readonly float[] PolyArrow = { 0.24f, 0.44f, 0.76f, 0.44f, 0.50f, 0.74f };
        private static readonly float[] PolyFlask = { 0.40f, 0.14f, 0.60f, 0.14f, 0.60f, 0.42f, 0.88f, 0.84f, 0.12f, 0.84f, 0.40f, 0.42f };
        private static readonly float[] PolyWarn = { 0.50f, 0.08f, 0.96f, 0.88f, 0.04f, 0.88f };
        private static readonly float[] PolyCheck = { 0.12f, 0.54f, 0.24f, 0.42f, 0.42f, 0.60f, 0.78f, 0.22f, 0.90f, 0.34f, 0.42f, 0.84f };
        private static readonly float[] PolyBolt = { 0.58f, 0.04f, 0.22f, 0.56f, 0.46f, 0.56f, 0.38f, 0.96f, 0.80f, 0.40f, 0.54f, 0.40f };
        private static float[] _star;

        private static bool IconShape(Ic ic, float x, float y)
        {
            switch (ic)
            {
                case Ic.Speed: return InPoly(PolySpeedA, x, y) || InPoly(PolySpeedB, x, y);
                case Ic.Repair:
                    return InRing(x, y, 0.5f, 0.5f, 0.44f, 0.34f) || InBox(x, y, 0.44f, 0.24f, 0.56f, 0.76f) || InBox(x, y, 0.24f, 0.44f, 0.76f, 0.56f);
                case Ic.Events:
                    if (InBox(x, y, 0.40f, 0.52f, 0.60f, 0.72f)) return true;
                    if (InBox(x, y, 0.26f, 0.08f, 0.36f, 0.30f) || InBox(x, y, 0.64f, 0.08f, 0.74f, 0.30f)) return true;
                    return InBox(x, y, 0.10f, 0.20f, 0.90f, 0.90f) && !InBox(x, y, 0.20f, 0.40f, 0.80f, 0.80f);
                case Ic.Loading:
                    return InBox(x, y, 0.43f, 0.08f, 0.57f, 0.48f) || InPoly(PolyArrow, x, y) || InBox(x, y, 0.14f, 0.82f, 0.86f, 0.92f);
                case Ic.Money:
                    if (InRing(x, y, 0.5f, 0.5f, 0.17f, 0f)) return true;
                    return InBox(x, y, 0.06f, 0.24f, 0.94f, 0.76f) && !InBox(x, y, 0.14f, 0.32f, 0.86f, 0.68f);
                case Ic.Star:
                    if (_star == null)
                    {
                        _star = new float[20];
                        for (int i = 0; i < 10; i++)
                        {
                            float a = Mathf.PI * i / 5f - Mathf.PI / 2f, r = i % 2 == 0 ? 0.48f : 0.2f;
                            _star[i * 2] = 0.5f + Mathf.Cos(a) * r;
                            _star[i * 2 + 1] = 0.54f + Mathf.Sin(a) * r;
                        }
                    }
                    return InPoly(_star, x, y);
                case Ic.Flask:
                    return InPoly(PolyFlask, x, y) || InBox(x, y, 0.32f, 0.06f, 0.68f, 0.16f);
                case Ic.Warn:
                    if (InBox(x, y, 0.46f, 0.38f, 0.54f, 0.64f) || InBox(x, y, 0.46f, 0.70f, 0.54f, 0.78f)) return false;
                    return InPoly(PolyWarn, x, y);
                case Ic.Check: return InPoly(PolyCheck, x, y);
                case Ic.Clock:
                    return InRing(x, y, 0.5f, 0.5f, 0.46f, 0.36f) || InBox(x, y, 0.46f, 0.24f, 0.54f, 0.54f) || InBox(x, y, 0.46f, 0.46f, 0.70f, 0.54f);
                case Ic.Lock:
                    if (InBox(x, y, 0.20f, 0.46f, 0.80f, 0.92f)) return true;
                    return y < 0.5f && InRing(x, y, 0.5f, 0.36f, 0.27f, 0.17f);
            }
            return false;
        }

        private static Texture2D IconTex(Ic ic)
        {
            Texture2D t;
            if (_icons.TryGetValue(ic, out t) && t != null) return t;
            const int n = 64, ss = 3;
            t = new Texture2D(n, n, TextureFormat.RGBA32, true);
            t.hideFlags = HideFlags.HideAndDontSave;
            t.wrapMode = TextureWrapMode.Clamp;
            Color[] px = new Color[n * n];
            for (int py = 0; py < n; py++)
                for (int pxl = 0; pxl < n; pxl++)
                {
                    int hit = 0;
                    for (int sy = 0; sy < ss; sy++)
                        for (int sx = 0; sx < ss; sx++)
                            if (IconShape(ic, (pxl + (sx + 0.5f) / ss) / n, 1f - (py + (sy + 0.5f) / ss) / n)) hit++;
                    px[py * n + pxl] = new Color(1f, 1f, 1f, hit / (float)(ss * ss));
                }
            t.SetPixels(px);
            t.Apply();
            _icons[ic] = t;
            return t;
        }

        public static int IconCount { get { return Enum.GetValues(typeof(Ic)).Length - 1; } }

        public static void WarmIcon(int i) { IconTex((Ic)(i + 1)); }

        public static void Icon(Rect r, Ic ic, Color color)
        {
            if (Event.current.type != EventType.Repaint || ic == Ic.None) return;
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(r, IconTex(ic), ScaleMode.ScaleToFit, true);
            GUI.color = old;
        }

        public static void Section(Ic ic, string title)
        {
            Rect r = Line(26);
            float i = S(14), y = r.y + S(5);
            Icon(new Rect(r.x + S(2), y, i, i), ic, Accent);
            string up = title.ToUpperInvariant();
            float tx = r.x + S(2) + i + S(7), tw = TextWidth(up, 11) + S(2);
            Text(new Rect(tx, r.y + S(3), tw, S(18)), up, 11, Dust, TextAnchor.MiddleLeft, true);
            Fill(new Rect(tx + tw + S(8), r.y + S(12), Mathf.Max(0f, r.xMax - tx - tw - S(8)), Mathf.Max(1, S(1))), Key, 1);
        }

        public static int S(float v) { return Mathf.Max(1, Mathf.RoundToInt(v * _scale)); }

        public static void Begin(float scale)
        {
            if (Mathf.Abs(scale - _scale) < 0.001f && _cardTex != null) return;
            _scale = scale;
            foreach (GUIStyle s in _round.Values)
                if (s.normal.background != null) UnityEngine.Object.Destroy(s.normal.background);
            _round.Clear();
            if (_cardTex != null) UnityEngine.Object.Destroy(_cardTex);
            if (_font == null)
            {
                try { _font = Font.CreateDynamicFontFromOSFont(new string[] { "Segoe UI", "Microsoft YaHei", "Noto Sans", "Arial" }, 14); }
                catch { _font = null; }
                if (_font != null) _font.hideFlags = HideFlags.HideAndDontSave;
            }

            _text = new GUIStyle();
            _text.font = _font;
            _text.clipping = TextClipping.Overflow;

            _note = new GUIStyle();
            _note.font = _font;
            _note.fontSize = S(12);
            _note.wordWrap = true;
            _note.margin = new RectOffset(0, 0, S(2), S(4));

            int r = S(10);
            _cardTex = RoundTex(Card, r);
            _card = new GUIStyle();
            _card.normal.background = _cardTex;
            _card.border = new RectOffset(r, r, r, r);
            _card.padding = new RectOffset(S(12), S(12), S(10), S(10));
            _card.margin = new RectOffset(0, 0, 0, S(8));

            _field = new GUIStyle();
            _field.font = _font;
            _field.fontSize = S(15);
            _field.fontStyle = FontStyle.Bold;
            _field.alignment = TextAnchor.MiddleLeft;
            _field.clipping = TextClipping.Clip;
            _field.padding = new RectOffset(S(10), S(10), 0, 0);
            _field.normal.textColor = Chalk;
            _field.focused.textColor = Chalk;

            _page = new GUIStyle();
            _page.padding = new RectOffset(S(12), S(12), S(2), S(4));
        }

        private static Texture2D RoundTex(Color c, int r)
        {
            int n = r * 2 + 2;
            Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            t.hideFlags = HideFlags.HideAndDontSave;
            t.wrapMode = TextureWrapMode.Clamp;
            Color[] px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Max(r - (x + 0.5f), x + 0.5f - (n - r)));
                    float dy = Mathf.Max(0f, Mathf.Max(r - (y + 0.5f), y + 0.5f - (n - r)));
                    float a = Mathf.Clamp01(r - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
                    px[y * n + x] = new Color(c.r, c.g, c.b, c.a * a);
                }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        public static void Fill(Rect rect, Color color, float radius)
        {
            if (Event.current.type != EventType.Repaint || rect.width < 1f || rect.height < 1f) return;
            int r = Mathf.Max(1, Mathf.Min(Mathf.RoundToInt(radius), Mathf.FloorToInt(Mathf.Min(rect.width, rect.height) / 2f)));
            GUIStyle st;
            if (!_round.TryGetValue(r, out st) || st.normal.background == null)
            {
                st = new GUIStyle();
                st.normal.background = RoundTex(Color.white, r);
                st.border = new RectOffset(r, r, r, r);
                _round[r] = st;
            }
            Color old = GUI.color;
            GUI.color = color;
            st.Draw(rect, false, false, false, false);
            GUI.color = old;
        }

        public static void Text(Rect r, string s, int size, Color color, TextAnchor anchor, bool bold)
        {
            _text.fontSize = S(size);
            _text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            _text.alignment = anchor;
            _text.normal.textColor = color;
            GUI.Label(r, s, _text);
        }

        public static float TextWidth(string s, int size)
        {
            _text.fontSize = S(size);
            _text.fontStyle = FontStyle.Bold;
            return Mathf.Ceil(_text.CalcSize(new GUIContent(s)).x);
        }

        public static bool Click(Rect r)
        {
            if (!GUI.Button(r, GUIContent.none, GUIStyle.none)) return false;
            GUI.FocusControl("");
            return true;
        }

        public static bool Hover(Rect r)
        {
            return GUIUtility.hotControl == 0 && r.Contains(Event.current.mousePosition);
        }

        public static void BeginPage() { GUILayout.BeginVertical(_page); }
        public static void EndPage() { GUILayout.EndVertical(); }
        public static void BeginCard() { GUILayout.BeginVertical(_card); }
        public static void EndCard() { GUILayout.EndVertical(); }
        public static void Space(float v) { GUILayout.Space(S(v)); }

        public static Rect Line(float height)
        {
            return GUILayoutUtility.GetRect(S(10), S(height), GUILayout.ExpandWidth(true));
        }

        public static Rect[] Row(float height, params float[] parts)
        {
            Rect line = Line(height);
            float gap = S(6), sum = 0f;
            foreach (float p in parts) sum += p;
            float free = line.width - gap * (parts.Length - 1), x = line.x;
            Rect[] cells = new Rect[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                float w = free * parts[i] / sum;
                cells[i] = new Rect(Mathf.Round(x), line.y, Mathf.Round(w), line.height);
                x += w + gap;
            }
            return cells;
        }

        public static void Note(string s, Color color)
        {
            _note.normal.textColor = color;
            GUILayout.Label(s, _note, GUILayout.ExpandWidth(true));
        }

        public static void Heading(string s)
        {
            Rect r = Line(22);
            Text(r, s, 12, Dust, TextAnchor.MiddleLeft, true);
        }

        public static string AmountField(Rect r, string value, string name, out bool enter)
        {
            enter = false;
            Event e = Event.current;
            bool focused = GUI.GetNameOfFocusedControl() == name;
            Fill(r, focused ? Accent : Key, S(7));
            Fill(new Rect(r.x + S(2), r.y + S(2), r.width - S(4), r.height - S(4)), Rail, S(6));
            if (focused && e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)) enter = true;
            GUI.SetNextControlName(name);
            string v = GUI.TextField(r, value ?? "", 14, _field);
            bool nowFocused = GUI.GetNameOfFocusedControl() == name;
            if (nowFocused && _focusName != name)
            {
                TextEditor te = GUIUtility.GetStateObject(typeof(TextEditor), GUIUtility.keyboardControl) as TextEditor;
                if (te != null) te.SelectAll();
            }
            if (e.type == EventType.Repaint)
            {
                if (nowFocused) _focusName = name;
                else if (_focusName == name) _focusName = null;
            }
            if (nowFocused) Typing = true;
            if (v != value)
            {
                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                foreach (char c in v)
                    if (char.IsDigit(c) || c == '.' || c == ',' || c == 'k' || c == 'K' || c == 'm' || c == 'M' || c == 'b' || c == 'B') sb.Append(c);
                v = sb.ToString();
            }
            return v;
        }

        public static void KeyValue(string label, string value, Color color)
        {
            Rect r = Line(24);
            Text(r, label, 13, Dust, TextAnchor.MiddleLeft, false);
            Text(r, value, 14, color, TextAnchor.MiddleRight, true);
        }

        public static bool Button(Rect r, string label, bool active, bool enabled)
        {
            bool hot = enabled && Hover(r);
            Color bg = active ? Accent : (hot ? KeyHover : Key);
            if (active && hot) bg = Color.Lerp(bg, Color.white, 0.12f);
            Color fg = active ? Color.white : Chalk;
            if (!enabled) { bg.a *= 0.45f; fg.a *= 0.45f; }
            Fill(r, bg, S(7));
            Text(r, label, 13, fg, TextAnchor.MiddleCenter, true);
            return Click(r) && enabled;
        }

        public static bool Button(Rect r, string label, bool active)
        {
            return Button(r, label, active, true);
        }

        public static bool Toggle(bool value, string label, string hint)
        {
            return Toggle(value, label, hint, Ic.None, Dust);
        }

        public static bool Toggle(bool value, string label, string hint, Ic ic, Color iconColor)
        {
            Rect r = Line(hint == null ? 32 : 44);
            if (ic != Ic.None)
            {
                float isz = S(16);
                Icon(new Rect(r.x, Mathf.Round(r.center.y - isz / 2f), isz, isz), ic, iconColor);
                r.x += S(26);
                r.width -= S(26);
            }
            float w = S(38), h = S(22);
            Rect pill = new Rect(r.xMax - w, Mathf.Round(r.center.y - h / 2f), w, h);
            if (hint == null) Text(r, label, 13, Chalk, TextAnchor.MiddleLeft, false);
            else
            {
                Text(new Rect(r.x, r.y + S(4), r.width, S(19)), label, 13, Chalk, TextAnchor.MiddleLeft, false);
                Text(new Rect(r.x, r.y + S(22), r.width, S(17)), hint, 11, Dust, TextAnchor.MiddleLeft, false);
            }
            Color track = value ? Accent : Key;
            Fill(pill, Hover(r) ? Color.Lerp(track, Color.white, 0.12f) : track, h / 2f);
            float gap = S(3), k = h - gap * 2f;
            Fill(new Rect(value ? pill.xMax - k - gap : pill.x + gap, pill.y + gap, k, k), value ? Color.white : Dust, k / 2f);
            return Click(r) ? !value : value;
        }

        public static int Stepper(string label, string value)
        {
            Rect r = Line(32);
            float b = S(32), v = S(62), h = S(28), y = r.y + S(2);
            int d = 0;
            Text(r, label, 13, Chalk, TextAnchor.MiddleLeft, false);
            if (Button(new Rect(r.xMax - b * 2 - v, y, b, h), "–", false)) d = -1;
            Text(new Rect(r.xMax - b - v, r.y, v, r.height), value, 14, Chalk, TextAnchor.MiddleCenter, true);
            if (Button(new Rect(r.xMax - b, y, b, h), "+", false)) d = 1;
            return d;
        }

        public static float Slider(float value, float min, float max)
        {
            Rect r = Line(26);
            float k = S(18), from = r.x + k / 2f, to = r.xMax - k / 2f;
            int id = GUIUtility.GetControlID(FocusType.Passive);
            Event e = Event.current;
            EventType t = e.GetTypeForControl(id);
            if (t == EventType.MouseDown && e.button == 0 && r.Contains(e.mousePosition)) GUIUtility.hotControl = id;
            if (GUIUtility.hotControl == id)
            {
                if (t == EventType.MouseDown || t == EventType.MouseDrag)
                {
                    value = Mathf.Lerp(min, max, Mathf.InverseLerp(from, to, e.mousePosition.x));
                    e.Use();
                }
                else if (t == EventType.MouseUp) { GUIUtility.hotControl = 0; e.Use(); }
            }

            float x = Mathf.Lerp(from, to, Mathf.InverseLerp(min, max, value));
            float th = S(6), ty = Mathf.Round(r.center.y - th / 2f);
            Fill(new Rect(r.x, ty, r.width, th), Key, th / 2f);
            Fill(new Rect(r.x, ty, x - r.x, th), Accent, th / 2f);
            Fill(new Rect(Mathf.Round(x - k / 2f), Mathf.Round(r.center.y - k / 2f), k, k), Color.white, k / 2f);
            return value;
        }
    }
}
