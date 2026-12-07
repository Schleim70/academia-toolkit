
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
using UnityEngine.EventSystems;

[assembly: MelonGame("Squeaky Wheel", "Academia")]

namespace AcademiaMods
{
    public partial class AcademiaMod : MelonMod
    {
        private static AcademiaMod _instance;
        private static string _problem;

        private static Type _dayTimerType;
        private static MethodInfo _setTimeScale;
        private static FieldInfo _fTimeReference, _fLocked, _fInGame, _fHour, _fMinutes, _fDay, _fScaledSecPerMin;
        private static PropertyInfo _pTimeScale;
        private static bool _reflectionOk;
        private static UnityEngine.Object _dayTimer;
        private float _nextSearch;
#pragma warning disable 0414
        private static bool _applying;
#pragma warning restore 0414
        private float _fpsSmoothed = 60f;
        private static MelonPreferences_Entry<bool> _enabledEntry;

        public override void OnInitializeMelon()
        {
            _instance = this;
            MelonPreferences_Category sw = MelonPreferences.GetCategory("AcademiaModSwitches")
                ?? MelonPreferences.CreateCategory("AcademiaModSwitches", "Academia Mods - On/Off");
            _enabledEntry = sw.CreateEntry<bool>(ModId, true, null, "Turn this mod on or off (needs a restart)");
            if (!_enabledEntry.Value) _problem = "off";
            else if (OldModPresent())
            {
                _problem = "old";
                LoggerInstance.Error("An old AcademiaMegaMod.dll / AcademiaSpeedMod.dll is in the Mods folder. Delete it, otherwise everything would run twice. This mod stays off until then.");
            }
            else if (!SetupReflection())
            {
                _problem = "game";
                LoggerInstance.Error("Game classes not found. This mod is off (unsupported game version?).");
            }
            else
            {
                try { ModInit(); }
                catch (Exception e) { _problem = "game"; LoggerInstance.Error("Start failed: " + e); }
            }
            RegisterInMenu();
        }

        private void DisableNow()
        {
            if (_problem != null) return;
            try { ModOff(); }
            catch (Exception e) { LoggerInstance.Warning("Turning off failed: " + e.Message); }
            HarmonyInstance.UnpatchSelf();
            _problem = "off";
        }

        private int _warmStep;

        private void WarmUp()
        {
            if (Time.realtimeSinceStartup < 4f) return;
            int icons = Ui.IconCount;
            try
            {
                if (_warmStep < icons) Ui.WarmIcon(_warmStep);
                else if (_warmStep == icons) ModWarm();
            }
            catch (Exception e) { LoggerInstance.Warning("Preparing the menu failed: " + e.Message); }
            _warmStep++;
        }

        public override void OnUpdate()
        {
            if (_warmStep <= Ui.IconCount) WarmUp();
            if (_problem == null)
            {
                FindDayTimer();
                ModUpdate();
                float dt = Time.unscaledDeltaTime;
                if (dt > 0f) _fpsSmoothed = Mathf.Lerp(_fpsSmoothed, 1f / dt, 0.05f);
            }
            MenuUpdate();
        }

        public override void OnGUI()
        {
            TrackGuiMouse(Event.current);
            if (_problem == null) ModGuiEvent(Event.current);
            MenuGui();
        }

        public override void OnApplicationQuit()
        {
            if (_problem == null) ModQuit();
        }

        private static bool OldModPresent()
        {
            string[] old = { "AcademiaMegaMod", "AcademiaSpeedMod" };
            foreach (string n in old)
            {
                try { if (File.Exists(Path.Combine(MelonLoader.Utils.MelonEnvironment.ModsDirectory, n + ".dll"))) return true; }
                catch { }
            }
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
                if (Array.IndexOf(old, a.GetName().Name) >= 0) return true;
            return false;
        }

        private static bool SetupReflection()
        {
            _dayTimerType = AccessTools.TypeByName("Game.DayTimer");
            if (_dayTimerType == null) return false;
            _setTimeScale = AccessTools.Method(_dayTimerType, "SetTimeScale", new Type[] { typeof(int) });
            _fTimeReference = AccessTools.Field(_dayTimerType, "timeReference");
            _fLocked = AccessTools.Field(_dayTimerType, "timeControlsLocked");
            _fInGame = AccessTools.Field(_dayTimerType, "isInGame");
            _fHour = AccessTools.Field(_dayTimerType, "hour");
            _fMinutes = AccessTools.Field(_dayTimerType, "minutes");
            _fDay = AccessTools.Field(_dayTimerType, "day");
            _fScaledSecPerMin = AccessTools.Field(_dayTimerType, "scaledSecondsPerGameMinute");
            if (_fTimeReference != null) _pTimeScale = AccessTools.Property(_fTimeReference.FieldType, "TimeScale");
            _reflectionOk = _setTimeScale != null && _fTimeReference != null && _pTimeScale != null;
            return _reflectionOk;
        }

        private void FindDayTimer()
        {
            if (_dayTimer != null || Time.unscaledTime < _nextSearch) return;
            _nextSearch = Time.unscaledTime + 1f;
            _dayTimer = UnityEngine.Object.FindObjectOfType(_dayTimerType);
        }

        private static bool InGame()
        {
            if (!_reflectionOk || _dayTimer == null) return false;
            return _fInGame == null || (bool)_fInGame.GetValue(_dayTimer);
        }

        private static bool Locked()
        {
            return _dayTimer != null && _fLocked != null && (bool)_fLocked.GetValue(_dayTimer);
        }

        private static bool GameReady()
        {
            return InGame() && !Locked();
        }

        private static float CurrentScale()
        {
            if (_dayTimer == null) return 0f;
            object tr = _fTimeReference.GetValue(_dayTimer);
            return tr == null ? 0f : (float)_pTimeScale.GetValue(tr, null);
        }

        private static int GetInt(FieldInfo f)
        {
            return f == null || _dayTimer == null ? 0 : (int)f.GetValue(_dayTimer);
        }

        private static void Apply(int speed)
        {
            if (_dayTimer == null) return;
            _applying = true;
            try { _setTimeScale.Invoke(_dayTimer, new object[] { speed }); }
            catch (Exception e) { MelonLogger.Error("SetTimeScale failed: " + e); }
            finally { _applying = false; }
        }

        private int PatchSafe(string typeName, string method, string prefix, string postfix)
        {
            return PatchSafe(typeName, method, prefix, postfix, null);
        }

        private int PatchSafe(string typeName, string method, string prefix, string postfix, Type[] args)
        {
            try
            {
                Type t = AccessTools.TypeByName(typeName);
                MethodInfo m = t == null ? null : (args == null ? AccessTools.Method(t, method) : AccessTools.Method(t, method, args));
                if (m == null) { LoggerInstance.Warning("Not found: " + typeName + "." + method); return 0; }
                HarmonyInstance.Patch(m,
                    prefix == null ? null : new HarmonyMethod(typeof(AcademiaMod), prefix),
                    postfix == null ? null : new HarmonyMethod(typeof(AcademiaMod), postfix));
                return 1;
            }
            catch (Exception e)
            {
                LoggerInstance.Warning("Patch failed: " + typeName + "." + method + " (" + e.Message + ")");
                return 0;
            }
        }

        private static KeyCode ParseKey(string name, KeyCode fallback)
        {
            if (string.IsNullOrEmpty(name)) return fallback;
            try { return (KeyCode)Enum.Parse(typeof(KeyCode), name.Trim(), true); }
            catch { return fallback; }
        }

        private static readonly Dictionary<KeyCode, KeyValuePair<int, float>> _keySeen = new Dictionary<KeyCode, KeyValuePair<int, float>>();
        private static readonly HashSet<KeyCode> _guiKeysHeld = new HashSet<KeyCode>();

        private static bool FirstReport(KeyCode k)
        {
            KeyValuePair<int, float> last;
            float now = Time.realtimeSinceStartup;
            if (_keySeen.TryGetValue(k, out last) && (Time.frameCount - last.Key <= 1 || now - last.Value < 0.08f)) return false;
            _keySeen[k] = new KeyValuePair<int, float>(Time.frameCount, now);
            return true;
        }

        private static bool GuiKeyDown(Event e, KeyCode k)
        {
            if (k == KeyCode.None || e.keyCode != k) return false;
            if (e.rawType == EventType.KeyUp) { _guiKeysHeld.Remove(k); return false; }
            return e.rawType == EventType.KeyDown && _guiKeysHeld.Add(k);
        }

        private static string TypingTarget()
        {
            if (_bus != null && _bus["typing"] is bool && (bool)_bus["typing"]) return "mod field";
            EventSystem es = EventSystem.current;
            if (es == null) return null;
            GameObject go = es.currentSelectedGameObject;
            if (go == null || !go.activeInHierarchy) return null;
            Component c = go.GetComponent("InputField");
            if (c == null) c = go.GetComponent("TMP_InputField");
            if (c == null) return null;
            Behaviour b = c as Behaviour;
            if (b != null && !b.isActiveAndEnabled) return null;
            PropertyInfo focused = c.GetType().GetProperty("isFocused");
            if (focused != null && !(bool)focused.GetValue(c, null)) return null;
            return go.name;
        }

        // The game keeps a hidden name field focused in its main menu. F keys never write text,
        // so a text field of the game does not block them.
        private static bool KeyIsTyping(KeyCode k)
        {
            string target = TypingTarget();
            return target != null && (target == "mod field" || k < KeyCode.F1 || k > KeyCode.F15);
        }

        private static Vector2 _guiMouse;
        private static bool _guiMouseKnown;
        private static int _lastGuiClickFrame = -100;

        private static void TrackGuiMouse(Event e)
        {
            if (e == null) return;
            if (e.isMouse || e.type == EventType.Repaint || e.type == EventType.Layout)
            {
                _guiMouse = e.mousePosition;
                _guiMouseKnown = true;
            }

            if (e.rawType == EventType.MouseDown || e.rawType == EventType.MouseUp) _lastGuiClickFrame = Time.frameCount;
        }

        private static Vector2 CurrentGuiMouse()
        {
            if (_guiMouseKnown) return _guiMouse;
            Vector3 m = Input.mousePosition;
            return new Vector2(m.x, Screen.height - m.y);
        }

        private static bool RecentMouseClick()
        {
            if (Time.frameCount - _lastGuiClickFrame <= 2) return true;
            try { return Input.GetMouseButtonDown(0) || Input.GetMouseButtonUp(0); } catch { return false; }
        }
    }
}
