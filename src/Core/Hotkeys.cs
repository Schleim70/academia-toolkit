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

        private static void DrawKeysIcon(Rect cell, Color c)
        {
            float w = Ui.S(24), h = Ui.S(15);
            Rect o = new Rect(Mathf.Round(cell.center.x - w / 2f), Mathf.Round(cell.center.y - h / 2f), w, h);
            Ui.Fill(o, c, Ui.S(3));
            Ui.Fill(new Rect(o.x + Ui.S(2), o.y + Ui.S(2), o.width - Ui.S(4), o.height - Ui.S(4)), Ui.Rail, Ui.S(2));
            float k = Ui.S(3), gx = Ui.S(2), x0 = o.x + Ui.S(5), y0 = o.y + Ui.S(4);
            for (int r = 0; r < 2; r++)
                for (int i = 0; i < 4; i++)
                    Ui.Fill(new Rect(Mathf.Round(x0 + i * (k + gx)), Mathf.Round(y0 + r * (k + gx)), k, k), c, 1);
            Ui.Fill(new Rect(o.x + Ui.S(7), o.yMax - Ui.S(6), o.width - Ui.S(14), Ui.S(2)), c, 1);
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
            Ui.Accent = new Color32(0x5F, 0xA8, 0x92, 0xFF);
            Event e = Event.current;
            List<string[]> rows = HotkeyRows();
            Dictionary<string, int> used = new Dictionary<string, int>();
            foreach (string[] r in rows)
            {
                MelonPreferences_Entry<string> en = MelonPreferences.GetEntry<string>(r[1], r[2]);
                string v = en == null ? "none" : (en.Value ?? "none").Trim().ToLowerInvariant();
                if (v == "none") continue;
                int n;
                used.TryGetValue(v, out n);
                used[v] = n + 1;
            }

            Ui.Section(Ic.None, T("Hotkeys"));
            Ui.BeginCard();
            bool duplicate = false;
            foreach (string[] r in rows)
            {
                MelonPreferences_Entry<string> en = MelonPreferences.GetEntry<string>(r[1], r[2]);
                if (en == null) continue;
                string id = r[1] + "|" + r[2];
                bool capturing = _bindId == id;
                string cur = (en.Value ?? "none").Trim().ToLowerInvariant();
                bool twice = cur != "none" && used.ContainsKey(cur) && used[cur] > 1;
                if (twice) duplicate = true;

                Rect line = Ui.Line(36);
                Ui.Text(new Rect(line.x, line.y, line.width - Ui.S(130), line.height), T(r[0]), 13, Ui.Chalk, TextAnchor.MiddleLeft, false);
                Rect pill = new Rect(line.xMax - Ui.S(120), line.y + Ui.S(3), Ui.S(120), Ui.S(30));
                if (Ui.Button(pill, capturing ? T("Press a key…") : KeyLabel(en.Value), capturing))
                    _bindId = capturing ? null : id;
                if (twice && !capturing) Ui.Fill(new Rect(pill.x, pill.yMax - Ui.S(3), pill.width, Ui.S(3)), Ui.Bad, 1);
                if (capturing)
                {
                    Ui.Typing = true;
                    if (e.type == EventType.KeyDown && e.keyCode != KeyCode.None)
                    {
                        KeyCode k = e.keyCode;
                        e.Use();
                        if (k != KeyCode.Escape)
                        {
                            en.Value = k == KeyCode.Backspace || k == KeyCode.Delete ? "None" : k.ToString();
                            en.Category.SaveToFile(false);
                        }
                        _bindId = null;
                    }
                }
            }
            Ui.EndCard();

            Ui.Note(T("Click a key, then press the new key. Backspace turns it off, Esc cancels."), Ui.Dust);
            if (duplicate) Ui.Note(T("A key is used twice."), Ui.Warn);
            Ui.Space(4);
            if (Ui.Button(Ui.Line(32), T("Reset to defaults"), false))
            {
                foreach (string[] r in rows)
                {
                    MelonPreferences_Entry<string> en = MelonPreferences.GetEntry<string>(r[1], r[2]);
                    if (en == null) continue;
                    en.Value = r[3];
                    en.Category.SaveToFile(false);
                }
                _bindId = null;
            }
            Ui.Note(T("Speed keys 1–9 and 0 stay fixed."), Ui.Dust);
        }
    }
}
