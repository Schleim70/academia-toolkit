using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using MelonLoader;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AcademiaMods
{
    public partial class AcademiaMod
    {
        private GameObject _mlTarget;
        private float _mlNextFind;
        private bool _mlChanged;
        private List<MelonBase> _mlList;

        private static string TextOf(Component c)
        {
            PropertyInfo p = c.GetType().GetProperty("text", BindingFlags.Public | BindingFlags.Instance);
            if (p == null || p.PropertyType != typeof(string)) return null;
            try { return p.GetValue(c, null) as string; }
            catch { return null; }
        }

        private static bool HasLabel(Component root, string label)
        {
            foreach (Component c in root.GetComponentsInChildren<Component>(false))
            {
                if (c == null) continue;
                string n = c.GetType().Name;
                if (n != "Text" && n != "TextMeshProUGUI" && n != "TextMeshPro") continue;
                string t = TextOf(c);
                if (t != null && string.Equals(t.Trim(), label, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        private void FindModsButton()
        {
            _mlNextFind = Time.unscaledTime + 0.5f;
            foreach (UnityEngine.Object o in Resources.FindObjectsOfTypeAll(typeof(Selectable)))
            {
                Selectable s = o as Selectable;
                if (s == null || !s.gameObject.scene.IsValid() || !s.gameObject.activeInHierarchy) continue;
                if (HasLabel(s, "Mods")) { _mlTarget = s.gameObject; return; }
            }
        }

        private void UpdateTitleState()
        {
            if (_mlTarget != null && !_mlTarget.activeInHierarchy) _mlTarget = null;
            if (_mlTarget == null && !InGame() && Time.unscaledTime >= _mlNextFind) FindModsButton();
        }

        private static void DrawGridIcon(Rect cell, Color c)
        {
            float q = Ui.S(8), g = Ui.S(3), x0 = cell.center.x - q - g / 2f, y0 = cell.center.y - q - g / 2f;
            for (int i = 0; i < 4; i++)
                Ui.Fill(new Rect(Mathf.Round(x0 + (i % 2) * (q + g)), Mathf.Round(y0 + (i / 2) * (q + g)), q, q), c, Ui.S(2));
        }

        private void DrawModsPage()
        {
            Ui.Accent = new Color32(0x5F, 0xA8, 0x92, 0xFF);
            if (_mlList == null || _mlList.Count != MelonBase.RegisteredMelons.Count)
            {
                _mlList = new List<MelonBase>(MelonBase.RegisteredMelons);
                _mlList.Sort(delegate (MelonBase a, MelonBase b) { return string.Compare(a.Info.Name, b.Info.Name, StringComparison.OrdinalIgnoreCase); });
            }
            Ui.Section(Ic.Check, T("{0} mods loaded", _mlList.Count));
            foreach (MelonBase m in _mlList)
            {
                Rect r = Ui.Line(52);
                DrawModRow(r, m);
                Ui.Space(6);
            }
            if (_mlChanged) Ui.Note(T("Restart the game to apply"), Ui.Warn);
        }

        private void DrawLoadedLabel()
        {
            if (Event.current.type != EventType.Repaint) return;
            string names = "";
            int n = 0;
            foreach (Hashtable m in Mods())
            {
                bool on = !m.ContainsKey("enabled") || ((Func<bool>)m["enabled"])();
                if (on) n++;
                names += (names.Length > 0 ? "  ·  " : "") + (string)m["title"] + (on ? "" : " (" + T("Off") + ")");
            }
            string text = T("{0} mods loaded", n) + "   " + names;
            float w = Ui.TextWidth(text, 13) + Ui.S(34), h = Ui.S(30);
            Rect r = new Rect(Mathf.Round((Screen.width - w) / 2f), Screen.height - Ui.S(56), w, h);
            Ui.Fill(r, new Color(Ui.Board.r, Ui.Board.g, Ui.Board.b, 0.92f), h / 2f);
            Ui.Icon(new Rect(r.x + Ui.S(12), r.y + Ui.S(8), Ui.S(14), Ui.S(14)), Ic.Check, Ui.Good);
            Ui.Text(new Rect(r.x + Ui.S(30), r.y, w - Ui.S(34), h), text, 13, Ui.Chalk, TextAnchor.MiddleLeft, true);
        }

        private void DrawModRow(Rect r, MelonBase m)
        {
            Ui.Fill(r, Ui.Card, Ui.S(9));
            string name = m.Info.Name, ver = m.Info.Version, author = m.Info.Author;
            bool ours = false;
            Color accent = Ui.Key;
            Hashtable mine = null;
            foreach (Hashtable b in Mods())
                if (name != null && name.StartsWith("Academia ") && (string)b["title"] == name.Substring(9) && b.ContainsKey("enabled")) { ours = true; accent = (Color)b["accent"]; mine = b; }
            float x = r.x + Ui.S(14);
            Ui.Text(new Rect(x, r.y + Ui.S(5), r.width - Ui.S(120), Ui.S(22)), name, 14, Ui.Chalk, TextAnchor.MiddleLeft, true);
            Ui.Text(new Rect(x, r.y + Ui.S(25), r.width - Ui.S(120), Ui.S(18)),
                string.IsNullOrEmpty(author) ? "" : T("by {0}", author), 11, Ui.Dust, TextAnchor.MiddleLeft, false);
            float right = r.xMax - Ui.S(14);
            if (ours)
            {
                bool on = (bool)((Func<bool>)mine["enabled"])();
                float sw = Ui.S(38), sh = Ui.S(22);
                Rect pill = new Rect(right - sw, Mathf.Round(r.center.y - sh / 2f), sw, sh);
                Ui.Fill(pill, on ? accent : Ui.Key, sh / 2f);
                float gap = Ui.S(3), k = sh - gap * 2f;
                Ui.Fill(new Rect(on ? pill.xMax - k - gap : pill.x + gap, pill.y + gap, k, k), on ? Color.white : Ui.Dust, k / 2f);
                if (Ui.Click(pill))
                {
                    ((Action<bool>)mine["setEnabled"])(!on);
                    _mlChanged = true;
                }
                right = pill.x - Ui.S(10);
            }
            if (!string.IsNullOrEmpty(ver))
            {
                string v = "v" + ver;
                float pw = Ui.TextWidth(v, 11) + Ui.S(14);
                Rect pr = new Rect(right - pw, r.center.y - Ui.S(10), pw, Ui.S(20));
                Ui.Fill(pr, accent, pr.height / 2f);
                Ui.Text(pr, v, 11, ours ? Color.white : Ui.Dust, TextAnchor.MiddleCenter, true);
            }
        }
    }
}
