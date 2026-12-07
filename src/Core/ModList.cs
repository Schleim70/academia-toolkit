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

        private void DrawModsPage()
        {
            if (_mlList == null || _mlList.Count != MelonBase.RegisteredMelons.Count)
            {
                _mlList = new List<MelonBase>(MelonBase.RegisteredMelons);
                _mlList.Sort(delegate (MelonBase a, MelonBase b) { return string.Compare(a.Info.Name, b.Info.Name, StringComparison.OrdinalIgnoreCase); });
            }
            Ui.BeginList();
            foreach (MelonBase m in _mlList) DrawModRow(m);
            Ui.EndList();
            Ui.Accent = Ui.Gold;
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
            float w = Ui.TextWidth(text, 13) + Ui.S(48), h = Ui.S(32);
            Rect r = new Rect(Mathf.Round((Screen.width - w) / 2f), Screen.height - Ui.S(56), w, h);
            Ui.Fill(r, new Color(Ui.Board.r, Ui.Board.g, Ui.Board.b, 0.92f), h / 2f);
            Ui.Icon(new Vector2(r.x + Ui.S(19), r.center.y), 16, Ic.Check, Ui.Good);
            Ui.Text(new Rect(r.x + Ui.S(30), r.y, w - Ui.S(34), h), text, 13, Ui.Chalk, TextAnchor.MiddleLeft, true);
        }

        private void DrawModRow(MelonBase m)
        {
            string name = m.Info.Name ?? "?", info = string.IsNullOrEmpty(m.Info.Version) ? "" : "v" + m.Info.Version;
            if (!string.IsNullOrEmpty(m.Info.Author)) info += (info.Length > 0 ? "  ·  " : "") + T("by {0}", m.Info.Author);
            foreach (Hashtable b in Mods())
            {
                if (name != "Academia " + (string)b["title"] || !b.ContainsKey("enabled")) continue;
                Ui.Accent = (Color)b["accent"];
                bool on = ((Func<bool>)b["enabled"])(), now = Ui.Toggle(on, name, info);
                if (now != on) { ((Action<bool>)b["setEnabled"])(now); _mlChanged = true; }
                return;
            }
            Ui.KeyValue(name, info, null, Ui.Dust);
        }
    }
}
