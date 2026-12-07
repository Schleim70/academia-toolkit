using System;
using System.Collections;
using System.Collections.Generic;
using MelonLoader;
using UnityEngine;

namespace AcademiaMods
{
    public partial class AcademiaMod
    {
        private string _bindId;
        private float _bindQuiet;   // hotkeys stay silent until then, so the new key does not act at once

        // Keys do not always reach the window, so both the frame update and the GUI events report here.
        private void CaptureKey(KeyCode k)
        {
            if (_bindId == null || k == KeyCode.None || k >= KeyCode.Mouse0) return;
            string[] id = _bindId.Split('|');
            _bindId = null;
            _bindQuiet = Time.unscaledTime + 0.4f;
            if (k == KeyCode.Escape) { Input.ResetInputAxes(); return; }
            MelonPreferences_Entry<string> en = KeyEntry(id[0], id[1]);
            if (en == null) return;
            en.Value = k == KeyCode.Backspace || k == KeyCode.Delete ? "None" : k.ToString();
            en.Category.SaveToFile(false);
        }

        private void CaptureFromInput()
        {
            if (_bindId == null) return;
            if (!_menuOpen || CurrentPage() != KeysPage) { _bindId = null; return; }
            if (!Input.anyKeyDown) return;
            for (KeyCode k = KeyCode.Backspace; k < KeyCode.Mouse0; k++)
                if (Input.GetKeyDown(k)) { CaptureKey(k); return; }
        }


        private static MelonPreferences_Entry<string> KeyEntry(string category, string name)
        {
            try { return MelonPreferences.GetEntry<string>(category, name); }
            catch { return null; }
        }

        private static string KeyLabel(string v)
        {
            return string.IsNullOrEmpty(v) || v.Trim().ToLowerInvariant() == "none" ? T("Off") : v.Trim();
        }

        private List<string[]> HotkeyRows()
        {
            List<string[]> rows = new List<string[]>();
            rows.Add(new string[] { "Open menu", "AcademiaModMenu", "MenuKey", "F8" });
            foreach (Hashtable m in Mods())
            {
                string[][] hk = m.ContainsKey("hotkeys") ? m["hotkeys"] as string[][] : null;
                if (hk != null) rows.AddRange(hk);
            }
            return rows;
        }

        private void DrawKeysPage()
        {
            List<string[]> rows = HotkeyRows();
            Dictionary<string, int> used = new Dictionary<string, int>();
            foreach (string[] r in rows)
            {
                MelonPreferences_Entry<string> en = KeyEntry(r[1], r[2]);
                string v = en == null ? "none" : (en.Value ?? "none").Trim().ToLowerInvariant();
                if (v == "none") continue;
                int n;
                used.TryGetValue(v, out n);
                used[v] = n + 1;
            }

            Ui.BeginList();
            bool duplicate = false;
            foreach (string[] r in rows)
            {
                MelonPreferences_Entry<string> en = KeyEntry(r[1], r[2]);
                if (en == null) continue;
                string id = r[1] + "|" + r[2];
                bool capturing = _bindId == id;
                string cur = (en.Value ?? "none").Trim().ToLowerInvariant();
                bool twice = cur != "none" && used.ContainsKey(cur) && used[cur] > 1;
                if (twice) duplicate = true;

                if (Ui.KeyCap(T(r[0]), capturing ? T("Press a key…") : KeyLabel(en.Value), capturing, twice))
                    _bindId = capturing ? null : id;
                if (capturing) Ui.Typing = true;
            }
            Ui.EndList();

            Ui.Note(T("Click a key, then press the new key. Backspace turns it off, Esc cancels."), Ui.Dust);
            if (duplicate) Ui.Note(T("A key is used twice."), Ui.Warn);
            Ui.Note(T("Speed keys 1–9 and 0 stay fixed."), Ui.Dust);
            Ui.Space(4);
            if (Ui.Button(Ui.Line(38), T("Reset to defaults"), false))
            {
                foreach (string[] r in rows)
                {
                    MelonPreferences_Entry<string> en = KeyEntry(r[1], r[2]);
                    if (en == null) continue;
                    en.Value = r[3];
                    en.Category.SaveToFile(false);
                }
                _bindId = null;
            }
        }
    }
}
