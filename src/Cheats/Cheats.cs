
using System;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
using MelonLoader;
using UnityEngine;

[assembly: MelonInfo(typeof(AcademiaMods.AcademiaMod), "Academia Cheats", "1.2.0", "Louis")]

namespace AcademiaMods
{
    public partial class AcademiaMod
    {
        private const string ModId = "cheats";
        private const string ModTitle = "Cheats";
        private const int ModOrder = 30;
        private static readonly Color ModAccent = new Color32(0x4F, 0xD0, 0x80, 0xFF);

        private static readonly int[] Amounts = { 10000, 100000, 1000000, 10000000 };
        private static readonly string[] AmountNames = { "10k", "100k", "1M", "10M" };

        private MelonPreferences_Category _cheatCat;
        private MelonPreferences_Entry<string> _cheatKeyEntry;
        private MelonPreferences_Entry<bool> _infiniteMoneyEntry;
        private MelonPreferences_Entry<int> _infiniteMoneyMinEntry;
        private KeyCode _cheatKey;
        private float _nextMoneyCheck;

        private string _amountText = "100000";
        private string _prestigeText = "";
        private bool _researchConfirm;
        private float _researchConfirmUntil;

        private bool _freezeMoney;
        private int _frozenAmount;

        private static bool _cheatApiTried;
        private static object _qPrestige, _qResearchDone, _sPrestige, _sResearch;
        private static MethodInfo _qPrestigeRun, _qResearchDoneRun, _sPrestigeDispatch, _sResearchDispatch;

        private void ModInit()
        {
            _cheatCat = MelonPreferences.CreateCategory("AcademiaMegaMod_Cheats", "Academia Cheats");
            _cheatKeyEntry = _cheatCat.CreateEntry<string>("CheatMenuKey", "F9", null, "Key that opens the Cheats page (Unity KeyCode name, 'None' = off)");
            _infiniteMoneyEntry = _cheatCat.CreateEntry<bool>("InfiniteMoney", false, null, "Money never falls below InfiniteMoneyMin");
            _infiniteMoneyMinEntry = _cheatCat.CreateEntry<int>("InfiniteMoneyMin", 1000000, null, "Minimum for InfiniteMoney");
            _cheatKey = ParseKey(_cheatKeyEntry.Value, KeyCode.F9);
        }

        private static string[][] ModHotkeys()
        {
            return new string[][] { new string[] { "Open the Cheats page", "AcademiaMegaMod_Cheats", "CheatMenuKey", "F9" } };
        }

        private string _cheatKeyName;

        private void ModWarm() { if (_problem == null) FindCheatApi(); }
        private void ModOff() { _freezeMoney = false; }
        private void ModQuit() { }
        private string ModBadge() { return null; }

        private void CheatKeyPressed()
        {
            if (FirstReport(_cheatKey) && !KeyIsTyping(_cheatKey)) RequestMyPage();
        }

        private void ModGuiEvent(Event e)
        {
            if (GuiKeyDown(e, _cheatKey)) CheatKeyPressed();
        }

        private void ModUpdate()
        {
            EnsureFunds();
            if (_cheatKeyEntry != null && _cheatKeyEntry.Value != _cheatKeyName)
            {
                _cheatKeyName = _cheatKeyEntry.Value;
                _cheatKey = ParseKey(_cheatKeyName, KeyCode.F9);
            }
            if (_cheatKey != KeyCode.None && Input.GetKeyDown(_cheatKey)) CheatKeyPressed();
            if (_researchConfirm && Time.unscaledTime > _researchConfirmUntil) _researchConfirm = false;

            if (!_freezeMoney && !_infiniteMoneyEntry.Value) return;
            if (Time.unscaledTime < _nextMoneyCheck) return;
            _nextMoneyCheck = Time.unscaledTime + 0.5f;
            int cur = GetFunds();
            if (cur == NoFunds) { _freezeMoney = false; return; }
            int min = int.MinValue;
            if (_freezeMoney) min = _frozenAmount;
            if (_infiniteMoneyEntry.Value) min = Mathf.Max(min, Mathf.Clamp(_infiniteMoneyMinEntry.Value, 0, MaxFunds));
            if (cur < min) SetFunds(min);
        }

        private static bool ParseAmount(string text, out long value)
        {
            value = 0;
            string s = (text ?? "").Trim().ToLowerInvariant();
            if (s.Length == 0) return false;
            double mult = 1;
            char last = s[s.Length - 1];
            if (last == 'k') mult = 1e3;
            else if (last == 'm') mult = 1e6;
            else if (last == 'b') mult = 1e9;
            if (mult > 1) s = s.Substring(0, s.Length - 1);
            if (s.Length == 0) return false;
            double d;
            if (mult > 1) s = s.Replace(',', '.');
            else s = s.Replace(".", "").Replace(",", "");
            if (!double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out d) || d < 0) return false;
            d *= mult;
            value = d > MaxFunds ? MaxFunds : (long)Math.Round(d);
            return true;
        }

        private void ChangeFunds(string mode)
        {
            long amount;
            if (!ParseAmount(_amountText, out amount)) { Toast(T("Enter an amount"), Ui.Warn); return; }
            int cur = GetFunds();
            if (cur == NoFunds) return;
            long target = mode == "set" ? amount : cur + (mode == "add" ? amount : -amount);
            target = Math.Max(-(long)MaxFunds, Math.Min((long)MaxFunds, target));
            if (!SetFunds((int)target)) return;
            if (_freezeMoney) _frozenAmount = (int)target;
            if (mode == "set") Toast("$" + FormatMoney(target), Ui.Good);
            else Toast((mode == "add" ? "+$" : "-$") + FormatMoney(amount), mode == "add" ? Ui.Good : Ui.Warn);
        }

        private void AddFunds(long delta)
        {
            int cur = GetFunds();
            if (cur == NoFunds) return;
            long target = Math.Max(-(long)MaxFunds, Math.Min((long)MaxFunds, cur + delta));
            if (!SetFunds((int)target)) return;
            if (_freezeMoney) _frozenAmount = (int)target;
            Toast("+$" + FormatMoney(delta), Ui.Good);
        }

        private static void FindCheatApi()
        {
            if (_cheatApiTried) return;
            _cheatApiTried = true;
            try
            {
                Type queries = AccessTools.TypeByName("Game.GameQueries");
                Type signals = AccessTools.TypeByName("Game.GameSignals");
                _qPrestige = StaticField(queries, "GET_CURRENT_PRESTIGE_VALUE");
                _qResearchDone = StaticField(queries, "IS_ALL_RESEARCH_COMPLETED");
                _sPrestige = StaticField(signals, "SET_PRESTIGE");
                _sResearch = StaticField(signals, "COMPLETE_ALL_RESEARCH");
                if (_qPrestige != null) _qPrestigeRun = FindMethod(_qPrestige, "Execute", -1);
                if (_qResearchDone != null) _qResearchDoneRun = FindMethod(_qResearchDone, "Execute", -1);
                if (_sPrestige != null) _sPrestigeDispatch = FindMethod(_sPrestige, "Dispatch", 1);
                if (_sResearch != null) _sResearchDispatch = FindMethod(_sResearch, "Dispatch", 0);
            }
            catch (Exception e) { MelonLogger.Warning("Cheats: game API lookup failed: " + e.Message); }
        }

        private static object StaticField(Type t, string name)
        {
            FieldInfo f = t == null ? null : AccessTools.Field(t, name);
            return f == null ? null : f.GetValue(null);
        }

        private static MethodInfo FindMethod(object target, string name, int paramCount)
        {
            MethodInfo best = null;
            foreach (MethodInfo m in target.GetType().GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
            {
                if (m.Name != name) continue;
                int n = m.GetParameters().Length;
                if (paramCount >= 0 ? n != paramCount : (best != null && n >= best.GetParameters().Length)) continue;
                best = m;
            }
            return best;
        }

        private static object RunQuery(object query, MethodInfo run)
        {
            object[] args = new object[run.GetParameters().Length];
            return run.Invoke(query, args);
        }

        private static int GetPrestige()
        {
            FindCheatApi();
            if (_qPrestigeRun == null || !InGame()) return NoFunds;
            try { return Convert.ToInt32(RunQuery(_qPrestige, _qPrestigeRun)); }
            catch { return NoFunds; }
        }

        private static bool ResearchDone()
        {
            FindCheatApi();
            if (_qResearchDoneRun == null || !InGame()) return false;
            try { return (bool)RunQuery(_qResearchDone, _qResearchDoneRun); }
            catch { return false; }
        }

        private void SetPrestigeValue()
        {
            long v;
            FindCheatApi();
            if (_sPrestigeDispatch == null) return;
            if (!ParseAmount(_prestigeText, out v)) { Toast(T("Enter an amount"), Ui.Warn); return; }
            try
            {
                _sPrestigeDispatch.Invoke(_sPrestige, new object[] { (int)Math.Min(v, 100000000L) });
                Toast(T("Prestige: {0}", v), Ui.Good);
            }
            catch (Exception e) { MelonLogger.Error("Set prestige failed: " + e); Toast(T("Failed, see log"), Ui.Warn); }
        }

        private void CompleteResearch()
        {
            FindCheatApi();
            if (_sResearchDispatch == null) return;
            try
            {
                _sResearchDispatch.Invoke(_sResearch, null);
                Toast(T("All research completed"), Ui.Good);
            }
            catch (Exception e) { MelonLogger.Error("Complete research failed: " + e); Toast(T("Failed, see log"), Ui.Warn); }
        }

        private static string[] ModTabs()
        {
            return new string[] { T("Money"), T("School") };
        }

        private void ModPage(int tab)
        {
            if (!_fundsApiOk)
            {
                Ui.Note(T("Changing money doesn't work with this game version. See the MelonLoader log."), Ui.Warn);
                return;
            }
            FindCheatApi();
            int funds = GetFunds();
            if (tab == 1) SchoolTab(funds != NoFunds); else MoneyTab(funds, funds != NoFunds);
            Ui.Note(T("Changes apply to your save.")
                + (_cheatKey != KeyCode.None ? " " + T("{0} opens this page.", _cheatKey) : ""), Ui.Dust);
        }

        private void MoneyTab(int funds, bool loaded)
        {
            bool enter;
            Ui.BeginCard();
            Ui.Text(Ui.Line(54), loaded ? "$" + FormatMoney(funds) : T("No save loaded"),
                loaded ? 38 : 20, loaded ? Ui.Chalk : Ui.Dust, TextAnchor.MiddleLeft, true);
            Ui.Space(6);
            Rect[] quick = Ui.Row(38, 1, 1, 1, 1);
            for (int i = 0; i < Amounts.Length; i++)
                if (Ui.Button(quick[i], "+" + AmountNames[i], false, loaded)) AddFunds(Amounts[i]);
            Ui.EndCard();

            Ui.BeginCard();
            _amountText = Ui.AmountField(Ui.Line(42), _amountText, "AcademiaAmount", out enter);
            if (enter && loaded) ChangeFunds("add");
            Ui.Space(8);
            Rect[] m = Ui.Row(38, 1, 1, 1);
            if (Ui.Button(m[0], T("Add"), true, loaded)) ChangeFunds("add");
            if (Ui.Button(m[1], T("Remove"), false, loaded)) ChangeFunds("remove");
            if (Ui.Button(m[2], T("Set"), false, loaded)) ChangeFunds("set");
            Ui.Space(8);
            Ui.Note(T("Type an amount like 250000, 1.5m or 20k."), Ui.Dust);
            Ui.EndCard();

            Ui.BeginList();
            bool frz = Ui.Toggle(_freezeMoney, T("Freeze money"),
                _freezeMoney ? T("Never below ${0}", FormatMoney(_frozenAmount)) : T("Nothing costs money anymore"));
            if (frz != _freezeMoney && loaded)
            {
                _freezeMoney = frz;
                _frozenAmount = funds;
            }
            SaveToggle(_infiniteMoneyEntry, _cheatCat, T("Keep a minimum"),
                T("Never below ${0}", FormatMoney(_infiniteMoneyMinEntry.Value)));
            if (_infiniteMoneyEntry.Value)
            {
                long min;
                if (Ui.Button(Ui.Line(36), T("Use the amount above as the minimum"), false, ParseAmount(_amountText, out min) && min > 0))
                {
                    _infiniteMoneyMinEntry.Value = (int)min;
                    _cheatCat.SaveToFile(false);
                }
                Ui.Space(10);
            }
            Ui.EndList();
        }

        private void SchoolTab(bool loaded)
        {
            bool enter;
            if (_sPrestigeDispatch != null)
            {
                int prestige = GetPrestige();
                Ui.Section(T("Prestige"));
                Ui.BeginCard();
                Ui.Text(Ui.Line(40), prestige == NoFunds ? "–" : prestige.ToString(), 30, Ui.Chalk, TextAnchor.MiddleLeft, true);
                Ui.Space(6);
                Rect[] p = Ui.Row(42, 1.2f, 1);
                _prestigeText = Ui.AmountField(p[0], _prestigeText, "AcademiaPrestige", out enter);
                if (Ui.Button(p[1], T("Set prestige"), false, loaded) || (enter && loaded)) SetPrestigeValue();
                Ui.EndCard();
            }

            if (_sResearchDispatch != null)
            {
                Ui.Section(T("Research"));
                Ui.BeginCard();
                bool done = ResearchDone();
                string label = done ? T("All research completed") : _researchConfirm ? T("Click again to confirm") : T("Complete all research");
                if (Ui.Button(Ui.Line(40), done ? Ic.Check : Ic.None, label, _researchConfirm, loaded && !done))
                {
                    if (_researchConfirm) { _researchConfirm = false; CompleteResearch(); }
                    else { _researchConfirm = true; _researchConfirmUntil = Time.unscaledTime + 8f; }
                }
                Ui.EndCard();
            }

            CleanPage();
        }
    }
}
