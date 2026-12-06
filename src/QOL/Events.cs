
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;

namespace AcademiaMods
{
    public partial class AcademiaMod
    {
        private MelonPreferences_Category _evCat;
        private MelonPreferences_Entry<bool> _autoAcceptEntry;
        private MelonPreferences_Entry<bool> _autoChooseEntry;
        private MelonPreferences_Entry<bool> _autoCloseEntry;
        private MelonPreferences_Entry<string> _choiceEntry;
        private MelonPreferences_Entry<float> _evDelayEntry;
        private MelonPreferences_Entry<float> _closeDelayEntry;
        private MelonPreferences_Entry<bool> _freezePopupEntry;
        private MelonPreferences_Entry<bool> _pauseDuringEventEntry;
        private MelonPreferences_Entry<int> _evConfigVersion;

        private static bool _pausedForEvent;
        private static object _eventHandlerOpen;
        private static int _scaleBeforeEvent = 1;

        private static bool _eventsOk;
        private static Type _popupType;
        private static Type _uiHandlerType;
        private static FieldInfo _fPopupOpened;
        private static MethodInfo _mPopupAccept;
        private static FieldInfo _fOptionDisplays;
        private static FieldInfo _fCloseButton;
        private static FieldInfo _fHeaderLabel;
        private static FieldInfo _fOptionLabel;
        private static MethodInfo _mSelectEvent;
        private static MethodInfo _mGetOption;

        private struct Scheduled
        {
            public float Time;
            public Action Run;
        }
        private readonly List<Scheduled> _scheduled = new List<Scheduled>();

        private static int _eventsAutoHandled;
        private static string _lastEventText = "";

        private void InitEvents()
        {
            _evCat = MelonPreferences.CreateCategory("AcademiaMegaMod_Events", "Academia QOL - Events");
            _autoAcceptEntry = _evCat.CreateEntry<bool>("AutoAccept", true, null,
                "Accept event popups automatically (instead of letting them expire and losing prestige)");
            _autoChooseEntry = _evCat.CreateEntry<bool>("AutoChooseOption", false, null,
                "Choose an option automatically in the event window");
            _choiceEntry = _evCat.CreateEntry<string>("ChoiceStrategy", "Best", null,
                "Which option: 'Best' = highest success chance, 'First' = first available");
            _autoCloseEntry = _evCat.CreateEntry<bool>("AutoClose", false, null,
                "Close the event window automatically after the result");
            _freezePopupEntry = _evCat.CreateEntry<bool>("FreezePopupTimer", true, null,
                "Stop the countdown in the event popup (it no longer expires)");
            _pauseDuringEventEntry = _evCat.CreateEntry<bool>("PauseDuringEvent", true, null,
                "Pause game time while the event window is open, then continue at the previous speed");
            _evConfigVersion = _evCat.CreateEntry<int>("ConfigVersion", 1, null, "Intern");
            if (_evConfigVersion.Value < 2)
            {
                _autoChooseEntry.Value = false;
                _autoCloseEntry.Value = false;
                _evConfigVersion.Value = 2;
                _evCat.SaveToFile(false);
            }
            _evDelayEntry = _evCat.CreateEntry<float>("Delay", 0.4f, null,
                "Seconds (real time) to wait before accepting/choosing automatically");
            _closeDelayEntry = _evCat.CreateEntry<float>("CloseDelay", 2f, null,
                "Seconds the result stays visible before the window is closed");

            _popupType = AccessTools.TypeByName("Game.GameEventPopupHandler");
            _uiHandlerType = AccessTools.TypeByName("Game.GameEventUiHandler");
            Type optionDisplayType = AccessTools.TypeByName("Game.EventOptionDisplay");
            if (_popupType == null || _uiHandlerType == null || optionDisplayType == null)
            {
                LoggerInstance.Warning("Event classes not found. Auto events are off.");
                return;
            }

            _fPopupOpened = AccessTools.Field(_popupType, "opened");
            _mPopupAccept = AccessTools.Method(_popupType, "Accept");
            _fOptionDisplays = AccessTools.Field(_uiHandlerType, "optionDisplays");
            _fCloseButton = AccessTools.Field(_uiHandlerType, "closeButton");
            _fHeaderLabel = AccessTools.Field(_uiHandlerType, "headerLabel");
            _fOptionLabel = AccessTools.Field(optionDisplayType, "optionLabel");
            _mSelectEvent = AccessTools.Method(optionDisplayType, "SelectEvent");
            _mGetOption = AccessTools.Method(optionDisplayType, "get_Option");

            try
            {
                Patch(_popupType, "Open", null, "PopupOpenPostfix");
                Patch(_popupType, "Ignore", "PopupIgnorePrefix", null);
                Patch(_popupType, "Update", "PopupUpdatePrefix", null);
                Patch(_uiHandlerType, "OnOpen", null, "EventPanelOpenPostfix");
                Patch(_uiHandlerType, "ResolveOption", null, "EventResolvedPostfix");
                _eventsOk = _mPopupAccept != null && _fOptionDisplays != null && _mSelectEvent != null && _mGetOption != null;
            }
            catch (Exception e)
            {
                LoggerInstance.Error("Auto events failed to start: " + e);
                _eventsOk = false;
            }
        }

        private void Patch(Type type, string method, string prefix, string postfix)
        {
            MethodInfo m = AccessTools.Method(type, method);
            if (m == null)
            {
                LoggerInstance.Warning("Not found: " + type.Name + "." + method);
                return;
            }
            HarmonyInstance.Patch(m,
                prefix != null ? new HarmonyMethod(typeof(AcademiaMod), prefix) : null,
                postfix != null ? new HarmonyMethod(typeof(AcademiaMod), postfix) : null);
        }

        private void Schedule(float delay, Action run)
        {
            Scheduled s;
            s.Time = Time.unscaledTime + Mathf.Max(0f, delay);
            s.Run = run;
            _scheduled.Add(s);
        }

        private void UpdateEvents()
        {
            UpdateEventPause();
            if (_scheduled.Count == 0) return;
            float now = Time.unscaledTime;
            for (int i = _scheduled.Count - 1; i >= 0; i--)
            {
                if (_scheduled[i].Time > now) continue;
                Action run = _scheduled[i].Run;
                _scheduled.RemoveAt(i);
                try { run(); }
                catch (Exception e) { LoggerInstance.Error("Auto event error: " + e); }
            }
        }

        private void UpdateEventPause()
        {
            if (!_pausedForEvent) return;
            float cur = CurrentScale();
            if (cur > 0.001f) { _pausedForEvent = false; _eventHandlerOpen = null; return; }

            bool open = false;
            if ((_eventHandlerOpen as UnityEngine.Object) != null && _fCloseButton != null)
            {
                Button btn = _fCloseButton.GetValue(_eventHandlerOpen) as Button;
                open = btn != null && btn.gameObject.activeInHierarchy;
            }
            if (open || Locked()) return;

            _pausedForEvent = false;
            _eventHandlerOpen = null;
            Apply(_scaleBeforeEvent);
        }

        private static void PopupOpenPostfix(object __instance)
        {
            if (!_eventsOk || _instance == null || !_instance._autoAcceptEntry.Value) return;
            object popup = __instance;
            _instance.Schedule(_instance._evDelayEntry.Value, delegate { _instance.AcceptPopup(popup); });
        }

        private void AcceptPopup(object popup)
        {
            UnityEngine.Object uo = popup as UnityEngine.Object;
            if (uo == null) return;
            if (_fPopupOpened != null && !(bool)_fPopupOpened.GetValue(popup)) return;
            _mPopupAccept.Invoke(popup, null);
        }

        private static bool PopupIgnorePrefix(object __instance)
        {
            if (!_eventsOk || _instance == null || !_instance._autoAcceptEntry.Value) return true;
            if (RecentMouseClick()) return true;
            if (_fPopupOpened != null && !(bool)_fPopupOpened.GetValue(__instance)) return true;
            _mPopupAccept.Invoke(__instance, null);
            return false;
        }

        private static bool PopupUpdatePrefix(object __instance)
        {
            if (!_eventsOk || _instance == null || !_instance._freezePopupEntry.Value) return true;
            if (_fPopupOpened != null && !(bool)_fPopupOpened.GetValue(__instance)) return true;
            return false;
        }

        private static void EventPanelOpenPostfix(object __instance)
        {
            if (!_eventsOk || _instance == null) return;
            object handler = __instance;

            if (_instance._pauseDuringEventEntry.Value && InGame())
            {
                _eventHandlerOpen = handler;
                float cur = CurrentScale();
                if (cur > 0.001f)
                {
                    _scaleBeforeEvent = Mathf.Max(1, Mathf.RoundToInt(cur));
                    Apply(0);
                    _pausedForEvent = true;
                }
            }

            if (!_instance._autoChooseEntry.Value) return;
            _instance.Schedule(_instance._evDelayEntry.Value + 0.2f, delegate { _instance.ChooseOption(handler); });
        }

        private void ChooseOption(object handler)
        {
            if ((handler as UnityEngine.Object) == null) return;
            IEnumerable displays = _fOptionDisplays.GetValue(handler) as IEnumerable;
            if (displays == null) return;

            bool best = !"first".Equals((_choiceEntry.Value ?? "").Trim(), StringComparison.OrdinalIgnoreCase);
            object chosen = null;
            int chosenScore = int.MinValue;
            foreach (object d in displays)
            {
                Component comp = d as Component;
                if (comp == null || !comp.gameObject.activeInHierarchy) continue;
                object option = _mGetOption.Invoke(d, null);
                if (option == null || !GetBool(option, "IsSelectable")) continue;
                int score = best ? GetChance(option) : 0;
                if (chosen == null || score > chosenScore)
                {
                    chosen = d;
                    chosenScore = score;
                }
            }

            string evName = LabelText(_fHeaderLabel, handler);
            if (chosen == null)
            {
                Toast(T("Event: no option available"), new Color(1f, 0.6f, 0.3f));
                return;
            }

            string optName = LabelText(_fOptionLabel, chosen);
            _mSelectEvent.Invoke(chosen, null);
            _eventsAutoHandled++;
            _lastEventText = (evName.Length > 0 ? evName + ": " : "") + optName;
            Toast(T("Event: ") + (optName.Length > 0 ? optName : T("option chosen")), new Color(0.5f, 0.85f, 1f));
        }

        private static void EventResolvedPostfix(object __instance)
        {
            if (!_eventsOk || _instance == null || !_instance._autoCloseEntry.Value) return;
            object handler = __instance;
            _instance.Schedule(_instance._closeDelayEntry.Value, delegate { _instance.CloseEventPanel(handler, 0); });
        }

        private void CloseEventPanel(object handler, int attempt)
        {
            if ((handler as UnityEngine.Object) == null || _fCloseButton == null) return;
            Button btn = _fCloseButton.GetValue(handler) as Button;
            if (btn == null || !btn.gameObject.activeInHierarchy) return;
            if (!btn.interactable)
            {
                if (attempt < 10) Schedule(0.5f, delegate { CloseEventPanel(handler, attempt + 1); });
                return;
            }
            btn.onClick.Invoke();
        }

        private static bool GetBool(object o, string prop)
        {
            PropertyInfo p = o.GetType().GetProperty(prop, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (p == null) return true;
            object v = p.GetValue(o, null);
            return v is bool && (bool)v;
        }

        private static int GetChance(object option)
        {
            PropertyInfo pData = option.GetType().GetProperty("Data");
            if (pData == null) return 0;
            object data = pData.GetValue(option, null);
            if (data == null) return 0;
            PropertyInfo pChance = data.GetType().GetProperty("TrueOutcomeProbability");
            if (pChance == null) return 0;
            object v = pChance.GetValue(data, null);
            return v is int ? (int)v : 0;
        }

        private static string LabelText(FieldInfo f, object owner)
        {
            if (f == null || owner == null) return "";
            Text t = f.GetValue(owner) as Text;
            return t != null && t.text != null ? t.text.Replace("\n", " ").Trim() : "";
        }

        private void EventsPage()
        {
            if (!_eventsOk)
            {
                Ui.Note(T("Events weren't found in this game version. See the MelonLoader log."), Ui.Warn);
                return;
            }
            bool choose = _autoChooseEntry.Value;

            Ui.BeginCard();
            SaveToggle(_autoAcceptEntry, _evCat, T("Accept automatically"),
                T("No prestige lost to expired events"), Ic.Check);
            SaveToggle(_freezePopupEntry, _evCat, T("Stop the countdown"),
                T("The popup no longer expires"), Ic.Clock);
            SaveToggle(_pauseDuringEventEntry, _evCat, T("Pause the game meanwhile"),
                T("While the event window is open"), Ic.Lock);
            Ui.EndCard();

            Ui.BeginCard();
            SaveToggle(_autoChooseEntry, _evCat, T("Choose an option for me"), null);
            if (choose)
            {
                bool best = !"first".Equals((_choiceEntry.Value ?? "").Trim(), StringComparison.OrdinalIgnoreCase);
                Rect[] c = Ui.Row(30, 1, 1);
                if (Ui.Button(c[0], T("Best chance"), best)) { _choiceEntry.Value = "Best"; _evCat.SaveToFile(false); }
                if (Ui.Button(c[1], T("First option"), !best)) { _choiceEntry.Value = "First"; _evCat.SaveToFile(false); }
                Ui.Space(4);
            }
            SaveToggle(_autoCloseEntry, _evCat, T("Close the result for me"), null);
            Ui.EndCard();

            if (choose)
            {
                Ui.KeyValue(T("Decided automatically"), _eventsAutoHandled.ToString(), Ui.Chalk);
                if (_lastEventText.Length > 0) Ui.Note(_lastEventText, Ui.Dust);
                Ui.Note(T("If you can't afford any option, the window stays open."), Ui.Dust);
            }
        }
    }
}
