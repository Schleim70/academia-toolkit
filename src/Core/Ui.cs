using System;
using System.Collections.Generic;
using UnityEngine;

namespace AcademiaMods
{
    internal enum Ic { None, Grid, Keys, Sliders, Close, Chevron, Check, Plus, Minus, Play, Pause, Warn, Link, Copy, School }

    // Drawing and controls for the menu. Colours follow the game's own navy interface.
    // Everything multiplies with GUI.color, so the menu can fade a whole page at once.
    internal static class Ui
    {
        public static readonly Color Board = new Color32(0x0E, 0x18, 0x42, 0xFF);
        public static readonly Color Rail = new Color32(0x08, 0x10, 0x30, 0xFF);
        public static readonly Color Card = new Color32(0x17, 0x23, 0x55, 0xFF);
        public static readonly Color Key = new Color32(0x27, 0x35, 0x70, 0xFF);
        public static readonly Color KeyHover = new Color32(0x37, 0x48, 0x8E, 0xFF);
        public static readonly Color Hairline = new Color32(0x25, 0x32, 0x69, 0xFF);
        public static readonly Color Chalk = new Color32(0xF6, 0xF7, 0xFC, 0xFF);
        public static readonly Color Dust = new Color32(0xAD, 0xB8, 0xDE, 0xFF);
        public static readonly Color Good = new Color32(0x6F, 0xDD, 0x93, 0xFF);
        public static readonly Color Bad = new Color32(0xFF, 0x7A, 0x70, 0xFF);
        public static readonly Color Warn = new Color32(0xFF, 0xBE, 0x5C, 0xFF);
        public static readonly Color Gold = new Color32(0xF2, 0xC1, 0x3D, 0xFF);
        public static Color Accent = Gold;

        public static bool Typing;
        public static bool Motion = true;   // animations on or off
        public static bool Block;           // a popup is open: nothing below it reacts to the mouse
        public static float WindowHeight = 500f;

        private static float _scale = -1f;
        private static Font _font;
        private static GUIStyle _text, _note, _card, _list, _page, _field, _shadow;
        private static string _focusName;
        private static int _rows;
        private static Texture2D _cardTex, _shadowTex, _fadeTex;
        private static readonly Dictionary<int, GUIStyle> _round = new Dictionary<int, GUIStyle>();

        // ---------------------------------------------------------------- setup

        public static int S(float v) { return Mathf.Max(1, Mathf.RoundToInt(v * _scale)); }

        private static Font OsFont(params string[] names)
        {
            try
            {
                Font f = Font.CreateDynamicFontFromOSFont(names, 14);
                if (f != null) f.hideFlags = HideFlags.HideAndDontSave;
                return f;
            }
            catch { return null; }
        }

        public static void Begin(float scale)
        {
            if (Mathf.Abs(scale - _scale) < 0.001f && _cardTex != null) return;
            _scale = scale;
            _fits.Clear();
            _widths.Clear();
            foreach (GUIStyle s in _round.Values)
                if (s.normal.background != null) UnityEngine.Object.Destroy(s.normal.background);
            _round.Clear();
            if (_cardTex != null) UnityEngine.Object.Destroy(_cardTex);
            if (_font == null) _font = OsFont("Segoe UI", "Arial");

            _text = new GUIStyle();
            _text.clipping = TextClipping.Overflow;

            _note = new GUIStyle();
            _note.font = _font;
            _note.fontSize = S(13);
            _note.wordWrap = true;
            _note.margin = new RectOffset(S(2), S(2), S(2), S(10));

            int r = S(12);
            _cardTex = RoundTex(Card, r);
            _card = new GUIStyle();
            _card.normal.background = _cardTex;
            _card.border = new RectOffset(r, r, r, r);
            _card.padding = new RectOffset(S(16), S(16), S(14), S(14));
            _card.margin = new RectOffset(0, 0, 0, S(12));
            _list = new GUIStyle(_card);
            _list.padding = new RectOffset(S(16), S(16), S(4), S(4));

            _field = new GUIStyle();
            _field.font = _font;
            _field.fontStyle = FontStyle.Bold;
            _field.fontSize = S(16);
            _field.alignment = TextAnchor.MiddleLeft;
            _field.clipping = TextClipping.Clip;
            _field.padding = new RectOffset(S(12), S(12), 0, S(3));
            _field.normal.textColor = Chalk;
            _field.focused.textColor = Chalk;

            _page = new GUIStyle();
            _page.padding = new RectOffset(S(22), S(22), S(16), S(14));
        }

        // ---------------------------------------------------------------- animation

        private class AnimState { public float Value, Seen; }
        private static readonly Dictionary<int, AnimState> _anims = new Dictionary<int, AnimState>();

        public static float Approach(float value, float target, float speed)
        {
            if (!Motion) return target;
            value = Mathf.Lerp(value, target, 1f - Mathf.Exp(-speed * Mathf.Min(Time.unscaledDeltaTime, 0.05f)));
            return Mathf.Abs(value - target) < 0.002f ? target : value;
        }

        // Moves towards the target a bit every frame. A control that was not on screen a moment
        // ago starts at its target, so opening a page does not set off every switch on it.
        public static float Anim(int key, float target, float speed)
        {
            AnimState a;
            if (!_anims.TryGetValue(key, out a))
            {
                if (_anims.Count > 600) _anims.Clear();
                a = new AnimState();
                a.Value = target;
                _anims[key] = a;
            }
            else if (Time.unscaledTime - a.Seen > 0.3f) a.Value = target;
            if (Event.current.type == EventType.Repaint) a.Value = Approach(a.Value, target, speed);
            a.Seen = Time.unscaledTime;
            return a.Value;
        }

        public static int Id(int kind, string label, Rect r)
        {
            unchecked { return ((kind * 397 ^ (label == null ? 0 : label.GetHashCode())) * 397 ^ (int)r.x) * 397 ^ (int)r.y; }
        }

        // ---------------------------------------------------------------- shapes

        private static Texture2D NewTex(int w, int h, bool mip)
        {
            Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, mip);
            t.hideFlags = HideFlags.HideAndDontSave;
            t.wrapMode = TextureWrapMode.Clamp;
            return t;
        }

        private static Texture2D RoundTex(Color c, int r)
        {
            int n = r * 2 + 2;
            Texture2D t = NewTex(n, n, false);
            Color[] px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Max(r - (x + 0.5f), x + 0.5f - (n - r)));
                    float dy = Mathf.Max(0f, Mathf.Max(r - (y + 0.5f), y + 0.5f - (n - r)));
                    px[y * n + x] = new Color(c.r, c.g, c.b, c.a * Mathf.Clamp01(r - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f));
                }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        public static void Fill(Rect rect, Color color, float radius)
        {
            if (Event.current.type != EventType.Repaint || rect.width < 1f || rect.height < 1f || color.a <= 0.003f) return;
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
            GUI.color = old * color;
            st.Draw(rect, false, false, false, false);
            GUI.color = old;
        }

        // Soft shadow around a rounded rectangle.
        public static void Shadow(Rect rect, float spread, float alpha)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (_shadowTex == null)
            {
                const int n = 50, e = 24;
                _shadowTex = NewTex(n, n, false);
                Color[] px = new Color[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float dx = Mathf.Max(0f, Mathf.Max(e - (x + 0.5f), x + 0.5f - (n - e)));
                        float dy = Mathf.Max(0f, Mathf.Max(e - (y + 0.5f), y + 0.5f - (n - e)));
                        float v = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) / e);
                        px[y * n + x] = new Color(0f, 0f, 0f, v * v * (3f - 2f * v));
                    }
                _shadowTex.SetPixels(px);
                _shadowTex.Apply();
                _shadow = new GUIStyle();
                _shadow.normal.background = _shadowTex;
                _shadow.border = new RectOffset(e, e, e, e);
            }
            Color old = GUI.color;
            GUI.color = old * new Color(1f, 1f, 1f, alpha);
            _shadow.Draw(new Rect(rect.x - spread, rect.y - spread * 0.6f, rect.width + spread * 2f, rect.height + spread * 2f), false, false, false, false);
            GUI.color = old;
        }

        // Fades the content out at the upper or lower edge of a scrolling page.
        public static void EdgeFade(Rect r, Color c, bool top)
        {
            if (Event.current.type != EventType.Repaint || c.a <= 0.003f) return;
            if (_fadeTex == null)
            {
                _fadeTex = NewTex(1, 32, false);
                for (int y = 0; y < 32; y++) _fadeTex.SetPixel(0, y, new Color(1f, 1f, 1f, 1f - y / 31f));
                _fadeTex.Apply();
            }
            Color old = GUI.color;
            GUI.color = old * c;
            GUI.DrawTextureWithTexCoords(r, _fadeTex, top ? new Rect(0f, 1f, 1f, -1f) : new Rect(0f, 0f, 1f, 1f), true);
            GUI.color = old;
        }

        // ---------------------------------------------------------------- icons

        // One set of line icons on a 24 x 24 grid: each entry is a polyline (x y x y ...),
        // a single point is a dot.
        private static float[][] Strokes(Ic ic)
        {
            switch (ic)
            {
                case Ic.Grid: return new[] { Box(4, 4, 10, 10), Box(14, 4, 20, 10), Box(4, 14, 10, 20), Box(14, 14, 20, 20) };
                case Ic.Keys: return new[] { Box(2, 6, 22, 18), new[] { 6f, 10f }, new[] { 10f, 10f }, new[] { 14f, 10f }, new[] { 18f, 10f }, new[] { 8f, 14f, 16f, 14f } };
                case Ic.Sliders: return new[] { new[] { 3f, 7f, 13f, 7f }, new[] { 19f, 7f, 21f, 7f }, Circle(16, 7, 2.6f), new[] { 3f, 17f, 5f, 17f }, new[] { 11f, 17f, 21f, 17f }, Circle(8, 17, 2.6f) };
                case Ic.Close: return new[] { new[] { 6f, 6f, 18f, 18f }, new[] { 18f, 6f, 6f, 18f } };
                case Ic.Chevron: return new[] { new[] { 6f, 9f, 12f, 15f, 18f, 9f } };
                case Ic.Check: return new[] { new[] { 5f, 12.5f, 10f, 17.5f, 19f, 7f } };
                case Ic.Plus: return new[] { new[] { 12f, 5f, 12f, 19f }, new[] { 5f, 12f, 19f, 12f } };
                case Ic.Minus: return new[] { new[] { 5f, 12f, 19f, 12f } };
                case Ic.Play: return new[] { new[] { 8f, 5f, 19f, 12f, 8f, 19f, 8f, 5f } };
                case Ic.Pause: return new[] { new[] { 8.5f, 6f, 8.5f, 18f }, new[] { 15.5f, 6f, 15.5f, 18f } };
                case Ic.Warn: return new[] { new[] { 12f, 4f, 22f, 20f, 2f, 20f, 12f, 4f }, new[] { 12f, 10f, 12f, 14f }, new[] { 12f, 17f } };
                case Ic.Link: return new[] { new[] { 7f, 17f, 17f, 7f }, new[] { 9f, 7f, 17f, 7f, 17f, 15f } };
                case Ic.School: return new[] { new[] { 2f, 9.5f, 12f, 5f, 22f, 9.5f, 12f, 14f, 2f, 9.5f }, new[] { 6f, 11.5f, 6f, 16.5f, 12f, 19f, 18f, 16.5f, 18f, 11.5f }, new[] { 22f, 9.5f, 22f, 16f } };
                case Ic.Copy: return new[] { Box(8, 8, 20, 20), new[] { 4f, 15f, 4f, 4f, 15f, 4f } };
            }
            return new float[0][];
        }

        private static float[] Box(float x0, float y0, float x1, float y1) { return new[] { x0, y0, x1, y0, x1, y1, x0, y1, x0, y0 }; }

        private static float[] Circle(float cx, float cy, float r)
        {
            float[] p = new float[34];
            for (int i = 0; i <= 16; i++)
            {
                p[i * 2] = cx + Mathf.Cos(i * Mathf.PI / 8f) * r;
                p[i * 2 + 1] = cy + Mathf.Sin(i * Mathf.PI / 8f) * r;
            }
            return p;
        }

        private static readonly Dictionary<Ic, Texture2D> _icons = new Dictionary<Ic, Texture2D>();

        private static Texture2D IconTex(Ic ic)
        {
            Texture2D t;
            if (_icons.TryGetValue(ic, out t) && t != null) return t;
            const int n = 64;
            const float half = 1.05f, u = 24f / n;
            float[][] strokes = Strokes(ic);
            t = NewTex(n, n, true);
            t.filterMode = FilterMode.Trilinear;
            Color[] px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    Vector2 p = new Vector2((x + 0.5f) * u, 24f - (y + 0.5f) * u);
                    float d = 99f;
                    foreach (float[] s in strokes)
                    {
                        if (s.Length == 2) { d = Mathf.Min(d, (p - new Vector2(s[0], s[1])).magnitude - 0.25f); continue; }
                        for (int i = 0; i + 3 < s.Length; i += 2)
                        {
                            Vector2 a = new Vector2(s[i], s[i + 1]), ab = new Vector2(s[i + 2], s[i + 3]) - a;
                            float k = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
                            d = Mathf.Min(d, (p - a - ab * k).magnitude);
                        }
                    }
                    px[y * n + x] = new Color(1f, 1f, 1f, Mathf.Clamp01((half - d) / u + 0.5f));
                }
            t.SetPixels(px);
            t.Apply();
            _icons[ic] = t;
            return t;
        }

        public static int IconCount { get { return Enum.GetValues(typeof(Ic)).Length - 1; } }
        public static void WarmIcon(int i) { IconTex((Ic)(i + 1)); }

        public static void Icon(Vector2 center, float size, Ic ic, Color color)
        {
            if (Event.current.type != EventType.Repaint || ic == Ic.None) return;
            float s = S(size);
            Picture(new Rect(Mathf.Round(center.x - s / 2f), Mathf.Round(center.y - s / 2f), s, s), IconTex(ic), color);
        }

        public static void Picture(Rect r, Texture2D tex, Color color)
        {
            if (Event.current.type != EventType.Repaint || tex == null) return;
            Color old = GUI.color;
            GUI.color = old * color;
            GUI.DrawTexture(r, tex, ScaleMode.ScaleToFit, true);
            GUI.color = old;
        }

        // ---------------------------------------------------------------- text

        private struct TextKey : IEquatable<TextKey>
        {
            public string Text;
            public int Px, Width;
            public bool Bold;
            public bool Equals(TextKey o) { return Px == o.Px && Width == o.Width && Bold == o.Bold && Text == o.Text; }
            public override bool Equals(object o) { return o is TextKey && Equals((TextKey)o); }
            public override int GetHashCode() { unchecked { return (Text.GetHashCode() * 31 + Px) * 31 + Width * 2 + (Bold ? 1 : 0); } }
        }
        private struct Fitted { public string Text; public int Px; }
        private static readonly Dictionary<TextKey, float> _widths = new Dictionary<TextKey, float>();
        private static readonly Dictionary<TextKey, Fitted> _fits = new Dictionary<TextKey, Fitted>();

        private static float Measure(string s, int px, bool bold)
        {
            TextKey k = new TextKey { Text = s, Px = px, Bold = bold };
            float w;
            if (_widths.TryGetValue(k, out w)) return w;
            _text.font = _font;
            _text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            _text.fontSize = px;
            w = _text.CalcSize(new GUIContent(s)).x;
            if (_widths.Count > 2000) _widths.Clear();
            _widths[k] = w;
            return w;
        }

        // Long translations get a little smaller first and end with "…" only if that is not enough.
        private static Fitted Fit(string s, int px, int width, bool bold)
        {
            TextKey key = new TextKey { Text = s, Px = px, Width = width, Bold = bold };
            Fitted f;
            if (_fits.TryGetValue(key, out f)) return f;
            f.Px = px;
            f.Text = s;
            int min = Mathf.Max(S(10), Mathf.RoundToInt(px * 0.8f));
            while (f.Px > min && Measure(s, f.Px, bold) > width) f.Px--;
            if (Measure(s, f.Px, bold) > width)
            {
                int lo = 0, hi = s.Length;
                while (lo < hi)
                {
                    int mid = (lo + hi + 1) / 2;
                    if (Measure(s.Substring(0, mid).TrimEnd() + "…", f.Px, bold) <= width) lo = mid; else hi = mid - 1;
                }
                f.Text = s.Substring(0, lo).TrimEnd() + "…";
            }
            if (_fits.Count > 1000) _fits.Clear();
            _fits[key] = f;
            return f;
        }

        public static void Text(Rect r, string s, int size, Color color, TextAnchor anchor, bool bold)
        {
            if (Event.current.type != EventType.Repaint || string.IsNullOrEmpty(s) || r.width < 2f) return;
            Fitted f = Fit(s, S(size), Mathf.CeilToInt(r.width), bold);
            _text.font = _font;
            _text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            _text.fontSize = f.Px;
            _text.alignment = anchor;
            _text.normal.textColor = color;
            r.y -= Mathf.Round(f.Px * 0.11f);   // Unity centres the line box, which puts Segoe UI too low
            _text.Draw(r, f.Text, false, false, false, false);
        }

        public static float TextWidth(string s, int size) { return TextWidth(s, size, true); }
        public static float TextWidth(string s, int size, bool bold) { return Mathf.Ceil(Measure(s ?? "", S(size), bold)) + 1f; }

        // ---------------------------------------------------------------- input

        public static bool Click(Rect r)
        {
            if (!GUI.Button(r, GUIContent.none, GUIStyle.none)) return false;
            GUI.FocusControl("");
            return true;
        }

        public static bool Hover(Rect r)
        {
            return !Block && GUIUtility.hotControl == 0 && r.Contains(Event.current.mousePosition);
        }

        private static bool Pressed(Rect r)
        {
            return !Block && GUIUtility.hotControl != 0 && Input.GetMouseButton(0) && r.Contains(Event.current.mousePosition);
        }

        // ---------------------------------------------------------------- layout

        public static void BeginPage() { GUILayout.BeginVertical(_page); }
        public static void EndPage() { GUILayout.EndVertical(); }

        // A card holds free content, a list holds setting rows with thin lines in between.
        public static void BeginCard() { GUILayout.BeginVertical(_card); _rows = 0; }
        public static void EndCard() { GUILayout.EndVertical(); }
        public static void BeginList() { GUILayout.BeginVertical(_list); _rows = 0; }
        public static void EndList() { GUILayout.EndVertical(); }
        public static void Space(float v) { GUILayout.Space(S(v)); }

        public static Rect Line(float height)
        {
            return GUILayoutUtility.GetRect(S(10), S(height), GUILayout.ExpandWidth(true));
        }

        public static Rect[] Row(float height, params float[] parts)
        {
            Rect line = Line(height);
            float gap = S(8), sum = 0f;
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

        public static void Section(string title)
        {
            Rect r = Line(30);
            Text(new Rect(r.x + S(2), r.y, r.width, r.height - S(4)), title, 14, Chalk, TextAnchor.MiddleLeft, true);
        }

        public static void Note(string s, Color color)
        {
            _note.normal.textColor = color;
            GUILayout.Label(s, _note, GUILayout.ExpandWidth(true));
        }

        // Shown instead of a page that has nothing to offer yet.
        public static void Empty(string s)
        {
            Rect r = Line(150);
            Icon(new Vector2(r.center.x, r.y + S(62)), 34, Ic.School, KeyHover);
            Text(new Rect(r.x, r.y + S(92), r.width, S(26)), s, 15, Dust, TextAnchor.MiddleCenter, false);
        }

        // A setting row: label, optional second line, room for a control on the right.
        private static Rect SettingRow(string label, string hint, float controlWidth, bool clickable)
        {
            Rect r = Line(hint == null ? 46 : 58);
            if (_rows++ > 0) Fill(new Rect(r.x, r.y, r.width, 1f), Hairline, 1);
            if (clickable)
            {
                float h = Anim(Id(1, label, r), Hover(r) ? 1f : 0f, 18f);
                Fill(new Rect(r.x - S(10), r.y + S(4), r.width + S(20), r.height - S(7)), new Color(Key.r, Key.g, Key.b, 0.45f * h), S(8));
            }
            float w = r.width - controlWidth - S(16);
            if (hint == null) Text(new Rect(r.x, r.y, w, r.height), label, 15, Chalk, TextAnchor.MiddleLeft, false);
            else
            {
                Text(new Rect(r.x, r.y + S(9), w, S(21)), label, 15, Chalk, TextAnchor.MiddleLeft, false);
                Text(new Rect(r.x, r.y + S(30), w, S(18)), hint, 13, Dust, TextAnchor.MiddleLeft, false);
            }
            return r;
        }

        // ---------------------------------------------------------------- controls

        public static void KeyValue(string label, string value, Color color)
        {
            KeyValue(label, null, value, color);
        }

        public static void KeyValue(string label, string hint, string value, Color color)
        {
            float vw = string.IsNullOrEmpty(value) ? 0f : TextWidth(value, 15);
            Rect r = SettingRow(label, hint, vw, false);
            Text(new Rect(r.xMax - vw, r.y, vw, r.height), value, 15, color, TextAnchor.MiddleRight, true);
        }

        public static bool Toggle(bool value, string label, string hint)
        {
            float w = S(42), h = S(24), gap = S(3);
            Rect r = SettingRow(label, hint, w, true);
            float t = Anim(Id(2, label, r), value ? 1f : 0f, 16f);
            Rect pill = new Rect(r.xMax - w, Mathf.Round(r.center.y - h / 2f), w, h);
            Fill(pill, Color.Lerp(Key, Accent, t), h / 2f);
            float k = h - gap * 2f, stretch = k * 0.35f * (1f - Mathf.Abs(t * 2f - 1f));
            Fill(new Rect(Mathf.Lerp(pill.x + gap, pill.xMax - gap - k - stretch, t), pill.y + gap, k + stretch, k), Color.Lerp(Dust, Color.white, t), k / 2f);
            return Click(r) ? !value : value;
        }

        public static bool Button(Rect r, string label, bool active) { return Button(r, Ic.None, label, active, true); }
        public static bool Button(Rect r, string label, bool active, bool enabled) { return Button(r, Ic.None, label, active, enabled); }

        // active = the main action of a page (filled with the accent colour)
        public static bool Button(Rect r, Ic icon, string label, bool active, bool enabled)
        {
            int id = Id(30 + (int)icon, null, r);
            float hot = Anim(id, enabled && (Hover(r) || Pressed(r)) ? 1f : 0f, 18f);
            float down = Anim(id + 100003, enabled && Pressed(r) ? 1f : 0f, 30f);
            float on = Anim(id + 200003, active && enabled ? 1f : 0f, 14f);
            Color bg = Color.Lerp(Color.Lerp(Key, KeyHover, hot), Color.Lerp(Accent, Color.white, hot * 0.18f), on);
            Color fg = Color.Lerp(Chalk, Rail, on);
            if (!enabled) { bg = Key; bg.a = 0.5f; fg = Dust; fg.a = 0.65f; }
            float d = down * S(2);
            Rect b = new Rect(r.x + d, r.y + d, r.width - d * 2f, r.height - d * 2f);
            Fill(b, bg, S(9));
            if (icon == Ic.None) Text(new Rect(b.x + S(8), b.y, b.width - S(16), b.height), label, 14, fg, TextAnchor.MiddleCenter, true);
            else if (string.IsNullOrEmpty(label)) Icon(b.center, 18, icon, fg);
            else
            {
                float iw = S(24), tw = Mathf.Min(TextWidth(label, 14), b.width - S(16) - iw), x = Mathf.Round(b.center.x - (tw + iw) / 2f);
                Icon(new Vector2(x + S(8), b.center.y), 17, icon, fg);
                Text(new Rect(x + iw, b.y, tw, b.height), label, 14, fg, TextAnchor.MiddleLeft, true);
            }
            return Click(r) && enabled;
        }

        // Choices side by side with a marker that slides to the chosen one.
        // Returns the clicked index or -1.
        public static int Segment(Rect r, string[] labels, string[] subs, int selected)
        {
            int id = Id(4, null, r), clicked = -1;
            float pad = S(3), cw = (r.width - pad * 2f) / labels.Length;
            Fill(r, Rail, S(10));
            float shown = Anim(id + 100003, selected >= 0 ? 1f : 0f, 16f);
            float pos = Anim(id, Mathf.Max(0, selected), 16f);
            Fill(new Rect(r.x + pad + pos * cw, r.y + pad, cw, r.height - pad * 2f), new Color(Accent.r, Accent.g, Accent.b, shown), S(8));
            for (int i = 0; i < labels.Length; i++)
            {
                Rect c = new Rect(r.x + pad + i * cw, r.y + pad, cw, r.height - pad * 2f);
                float near = shown * Mathf.Clamp01(1f - Mathf.Abs(pos - i));
                float hot = Anim(id + 200003 + i, i != selected && Hover(c) ? 1f : 0f, 18f);
                Fill(c, new Color(Key.r, Key.g, Key.b, hot * 0.8f * (1f - near)), S(8));
                Color fg = Color.Lerp(Chalk, Rail, near);
                if (subs == null) Text(new Rect(c.x + S(4), c.y, c.width - S(8), c.height), labels[i], 14, fg, TextAnchor.MiddleCenter, true);
                else
                {
                    Text(new Rect(c.x, c.y + S(5), c.width, S(20)), labels[i], 15, fg, TextAnchor.MiddleCenter, true);
                    Text(new Rect(c.x, c.y + S(25), c.width, S(15)), subs[i], 11, Color.Lerp(Dust, Rail, near), TextAnchor.MiddleCenter, false);
                }
                if (Click(c)) clicked = i;
            }
            return clicked;
        }

        public static int Stepper(string label, string hint, string value)
        {
            float b = S(34), v = S(62), h = S(32);
            Rect r = SettingRow(label, hint, b * 2f + v, false);
            float y = Mathf.Round(r.center.y - h / 2f);
            int d = 0;
            if (Button(new Rect(r.xMax - b * 2f - v, y, b, h), Ic.Minus, null, false, true)) d = -1;
            Text(new Rect(r.xMax - b - v, r.y, v, r.height), value, 15, Chalk, TextAnchor.MiddleCenter, true);
            if (Button(new Rect(r.xMax - b, y, b, h), Ic.Plus, null, false, true)) d = 1;
            return d;
        }

        // A row whose control looks like a key on a keyboard.
        public static bool KeyCap(string label, string key, bool waiting, bool problem)
        {
            float w = S(132), h = S(34);
            Rect r = SettingRow(label, null, w, false);
            Rect b = new Rect(r.xMax - w, Mathf.Round(r.center.y - h / 2f), w, h);
            int id = Id(5, label, r);
            float hot = Anim(id, Hover(b) ? 1f : 0f, 18f), down = Anim(id + 100003, waiting || Pressed(b) ? 1f : 0f, 26f);
            Color top = Color.Lerp(Key, KeyHover, hot), fg = problem ? Bad : Chalk;
            if (waiting)
            {
                top = Color.Lerp(Accent, Color.white, Motion ? 0.12f + 0.12f * Mathf.Sin(Time.unscaledTime * 5f) : 0f);
                fg = Rail;
            }
            Fill(b, Rail, S(8));
            Rect cap = new Rect(b.x, b.y + down * S(2), b.width, b.height - S(3));
            Fill(cap, top, S(8));
            Text(new Rect(cap.x + S(8), cap.y, cap.width - S(16), cap.height), key, 14, fg, TextAnchor.MiddleCenter, true);
            return Click(b);
        }

        public static float Slider(float value, float min, float max)
        {
            Rect r = Line(28);
            int id = GUIUtility.GetControlID(FocusType.Passive);
            Event e = Event.current;
            EventType t = e.GetTypeForControl(id);
            float pad = S(10), from = r.x + pad, to = r.xMax - pad;
            if (t == EventType.MouseDown && e.button == 0 && r.Contains(e.mousePosition)) GUIUtility.hotControl = id;
            bool held = GUIUtility.hotControl == id;
            if (held)
            {
                if (t == EventType.MouseDown || t == EventType.MouseDrag)
                {
                    value = Mathf.Lerp(min, max, Mathf.InverseLerp(from, to, e.mousePosition.x));
                    e.Use();
                }
                else if (t == EventType.MouseUp) { GUIUtility.hotControl = 0; e.Use(); }
            }
            int aid = Id(6, null, r);
            float shown = Anim(aid, Mathf.InverseLerp(min, max, value), held ? 60f : 16f);
            float grow = Anim(aid + 100003, held || Hover(r) ? 1f : 0f, 18f);
            float x = Mathf.Lerp(from, to, shown), th = S(6), ty = Mathf.Round(r.center.y - th / 2f), k = S(18) + S(4) * grow;
            Fill(new Rect(r.x, ty, r.width, th), Rail, th / 2f);
            Fill(new Rect(r.x, ty, x - r.x, th), Accent, th / 2f);
            Fill(new Rect(x - k / 2f, r.center.y - k / 2f, k, k), Color.white, k / 2f);
            return value;
        }

        public static string AmountField(Rect r, string value, string name, out bool enter)
        {
            enter = false;
            Event e = Event.current;
            bool focused = GUI.GetNameOfFocusedControl() == name;
            float f = Anim(Id(7, name, r), focused ? 1f : 0f, 16f), b = S(2);
            Fill(r, Color.Lerp(Key, Accent, f), S(9));
            Fill(new Rect(r.x + b, r.y + b, r.width - b * 2f, r.height - b * 2f), Rail, S(8));
            if (focused && e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)) enter = true;
            GUI.SetNextControlName(name);
            Color oldSelection = GUI.skin.settings.selectionColor, oldCursor = GUI.skin.settings.cursorColor;
            GUI.skin.settings.selectionColor = KeyHover;
            GUI.skin.settings.cursorColor = Chalk;
            string v = GUI.TextField(r, value ?? "", 14, _field);
            GUI.skin.settings.selectionColor = oldSelection;
            GUI.skin.settings.cursorColor = oldCursor;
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

        // ---------------------------------------------------------------- dropdown

        // The list floats above the page. The page only remembers that it is open; the menu calls
        // Popup() before the page for mouse events and after the page for drawing.
        private static int _popKey, _popResultKey, _popSelected, _popResult;
        private static string[] _popOptions;
        private static Rect _popAnchor;   // the button, in screen coordinates
        private static float _popT, _popSeen;

        public static bool PopupOpen { get { return _popKey != 0 && Time.unscaledTime - _popSeen < 0.3f; } }

        public static int Dropdown(string label, string hint, string[] options, int selected)
        {
            float w = S(168), h = S(34);
            Rect r = SettingRow(label, hint, w, false);
            Rect b = new Rect(r.xMax - w, Mathf.Round(r.center.y - h / 2f), w, h);
            int key = Id(8, label, new Rect());
            if (key == 0) key = 1;
            bool open = _popKey == key && PopupOpen;
            float hot = Anim(key + 100003, Hover(b) || open ? 1f : 0f, 18f);
            Fill(b, Color.Lerp(Key, KeyHover, hot), S(9));
            Text(new Rect(b.x + S(12), b.y, b.width - S(42), b.height), selected >= 0 && selected < options.Length ? options[selected] : "", 14, Chalk, TextAnchor.MiddleLeft, true);
            Icon(new Vector2(b.xMax - S(18), b.center.y), 16, Ic.Chevron, Dust);
            if (Click(b))
            {
                _popKey = key;
                _popT = 0f;
                _popAnchor = new Rect();
                _popSeen = Time.unscaledTime;
                open = true;
            }
            if (open)
            {
                _popOptions = options;
                _popSelected = selected;
                _popSeen = Time.unscaledTime;
                if (Event.current.type == EventType.Repaint)
                {
                    Vector2 p = GUIUtility.GUIToScreenPoint(new Vector2(b.x, b.y));
                    _popAnchor = new Rect(p.x, p.y, b.width, b.height);
                }
            }
            if (_popResultKey != key) return selected;
            _popResultKey = 0;
            return _popResult;
        }

        public static void Popup()
        {
            if (!PopupOpen || _popOptions == null || _popAnchor.width < 1f) return;
            Event e = Event.current;
            Vector2 at = GUIUtility.ScreenToGUIPoint(new Vector2(_popAnchor.x, _popAnchor.y));
            float ih = S(34), pad = S(5), h = _popOptions.Length * ih + pad * 2f;
            float y = Mathf.Max(S(10), Mathf.Min(at.y + _popAnchor.height + S(6), WindowHeight - S(10) - h));
            Rect box = new Rect(at.x, y, _popAnchor.width, h);

            if (e.type == EventType.Repaint)
            {
                _popT = Approach(_popT, 1f, 22f);
                Color old = GUI.color;
                GUI.color = new Color(old.r, old.g, old.b, old.a * _popT);
                box.y -= (1f - _popT) * S(8);
                Shadow(box, S(22), 0.6f);
                Fill(box, KeyHover, S(11));
                Fill(new Rect(box.x + 1f, box.y + 1f, box.width - 2f, box.height - 2f), Card, S(10));
                for (int i = 0; i < _popOptions.Length; i++)
                {
                    Rect o = new Rect(box.x + pad, box.y + pad + i * ih, box.width - pad * 2f, ih);
                    if (o.Contains(e.mousePosition)) Fill(o, Key, S(7));
                    Text(new Rect(o.x + S(9), o.y, o.width - S(36), o.height), _popOptions[i], 14, Chalk, TextAnchor.MiddleLeft, i == _popSelected);
                    if (i == _popSelected) Icon(new Vector2(o.xMax - S(14), o.center.y), 16, Ic.Check, Accent);
                }
                GUI.color = old;
            }
            else if (e.type == EventType.MouseDown)
            {
                if (box.Contains(e.mousePosition))
                {
                    _popResult = Mathf.Clamp(Mathf.FloorToInt((e.mousePosition.y - box.y - pad) / ih), 0, _popOptions.Length - 1);
                    _popResultKey = _popKey;
                }
                _popKey = 0;
                e.Use();
            }
            else if (e.type == EventType.ScrollWheel || e.type == EventType.MouseUp || e.type == EventType.MouseDrag) e.Use();
        }
    }
}
