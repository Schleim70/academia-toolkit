
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
using UnityEngine.EventSystems;

[assembly: MelonInfo(typeof(AcademiaMods.AcademiaMod), "Academia Fast Forward", "1.2.0", "Louis")]

namespace AcademiaMods
{
    public partial class AcademiaMod : MelonMod
    {
        private MelonPreferences_Category _cat;
        private MelonPreferences_Entry<string> _speedsEntry;
        private MelonPreferences_Entry<int> _maxSpeedEntry;
        private MelonPreferences_Entry<string> _pauseKeyEntry;
        private MelonPreferences_Entry<string> _modifierEntry;
        private MelonPreferences_Entry<bool> _blockEntry;

        private int[] _speeds = new int[] { 1, 2, 3, 4, 5, 10, 25, 50, 100 };
        private static int _maxSpeed = 100;
        private KeyCode _pauseKey = KeyCode.Pause;
        private string _modifier = "none";

        private static Type _pauseResumeType;
        private static FieldInfo _fPausedWhenOpened;

        private static int _targetSpeed;
        private static bool _inResume;
        private static int _lastUserActionFrame = -100;
        private static int _lastNonZeroScale = 1;

        private static int _pendingVanillaScale;

        private static bool _playFromPause;

        private static bool _blockGameSpeed = true;

        private const string ModId = "fastforward";
        private const string ModTitle = "Fast Forward";
        private const int ModOrder = 10;
        private static readonly Color ModAccent = new Color32(0xFF, 0x96, 0x3A, 0xFF);

        private void ModInit()
        {
            LoadPrefs();
            _pauseResumeType = AccessTools.TypeByName("Game.PauseResumeHandler");
            if (_pauseResumeType != null) _fPausedWhenOpened = AccessTools.Field(_pauseResumeType, "pausedWhenOpened");
            ApplyPatches();
            InitPerf();
            InitTimeFixes();
            InitAiScaling();
        }

        private static string[][] ModHotkeys()
        {
            return new string[][] { new string[] { "Pause or resume", "AcademiaSpeedMod", "PauseKey", "Pause" } };
        }

        private string _pauseKeyName;

        private void ModWarm() { }

        private void ModOff()
        {
            ResetHighSpeedFixes();
            _blockGameSpeed = false;
            SetTarget(0);
            if (GameReady() && CurrentScale() > 1.001f) Apply(1);
            _spare = 0f;
            _nextPathSync = 0f;
            try { SyncPathfinding(); } catch { }
        }

        private void ModQuit()
        {
            SavePrefs();
        }

        private void ModGuiEvent(Event e)
        {
            HandleGuiKeyEvent(e);
        }

        private void LoadPrefs()
        {
            _cat = MelonPreferences.CreateCategory("AcademiaSpeedMod", "Academia Speed Mod");
            _speedsEntry = _cat.CreateEntry<string>("Speeds", "1,2,3,4,5,10,25,50,100", null,
                "Speeds for keys 1-9 (comma separated)");
            _maxSpeedEntry = _cat.CreateEntry<int>("MaxSpeed", 100, null,
                "Highest allowed speed (1-100). Above ~25x the simulation can get inaccurate.");

            if (_speedsEntry.Value == "1,2,3,4,5,6,8,10,15") _speedsEntry.Value = "1,2,3,4,5,10,25,50,100";
            if (_maxSpeedEntry.Value == 30) _maxSpeedEntry.Value = 100;
            _modifierEntry = _cat.CreateEntry<string>("HotkeyModifier", "None", null,
                "Extra key for 1-9/0/+/-: None, Ctrl, Shift or Alt (if the number keys clash with the game)");
            _pauseKeyEntry = _cat.CreateEntry<string>("PauseKey", "Pause", null,
                "Pause key of the mod (Unity KeyCode name, 'None' = off)");
            _blockEntry = _cat.CreateEntry<bool>("BlockGameSpeed", true, null,
                "Block the game's own speed buttons/keys so only the mod sets the speed (pause stays with the game)");
            _blockGameSpeed = _blockEntry.Value;
            _smartAiEntry = _cat.CreateEntry<bool>("UseSpareFrameTime", true, null,
                "Use spare frame time for more AI planning, seat assignment and path searches (only while the frame rate holds)");
            _pathBoostEntry = _smartAiEntry;

            List<int> list = new List<int>();
            foreach (string part in _speedsEntry.Value.Split(','))
            {
                int v;
                if (int.TryParse(part.Trim(), out v) && v > 0) list.Add(v);
                if (list.Count == 9) break;
            }
            if (list.Count > 0) _speeds = list.ToArray();

            _maxSpeed = Mathf.Clamp(_maxSpeedEntry.Value, 1, 100);
            for (int i = 0; i < _speeds.Length; i++) _speeds[i] = Mathf.Min(_speeds[i], _maxSpeed);
            _pauseKey = ParseKey(_pauseKeyEntry.Value, KeyCode.Pause);
            _modifier = (_modifierEntry.Value ?? "none").Trim().ToLowerInvariant();
        }

        private void SavePrefs()
        {
            if (_cat == null) return;
            _blockEntry.Value = _blockGameSpeed;
            _cat.SaveToFile(false);
        }

        private void ApplyPatches()
        {
            HarmonyMethod userSpeedPrefix = new HarmonyMethod(typeof(AcademiaMod), "UserSpeedButtonPrefix");
            HarmonyMethod userSpeedPostfix = new HarmonyMethod(typeof(AcademiaMod), "UserSpeedButtonPostfix");
            foreach (string name in new string[] { "Play", "PlayForward", "PlayFasterForward" })
            {
                MethodInfo m = AccessTools.Method(_dayTimerType, name);
                if (m != null) HarmonyInstance.Patch(m, userSpeedPrefix, userSpeedPostfix);
            }

            HarmonyMethod resumePrefix = new HarmonyMethod(typeof(AcademiaMod), "ResumePrefix");
            HarmonyMethod resumePostfix = new HarmonyMethod(typeof(AcademiaMod), "ResumePostfix");
            MethodInfo rpt = AccessTools.Method(_dayTimerType, "ResumePreviousTimeScale");
            if (rpt != null) HarmonyInstance.Patch(rpt, resumePrefix, resumePostfix);
            if (_pauseResumeType != null)
            {
                MethodInfo res = AccessTools.Method(_pauseResumeType, "Resume");
                if (res != null) HarmonyInstance.Patch(res, resumePrefix, resumePostfix);
            }
        }

        private static bool UserSpeedButtonPrefix(object __instance)
        {
            _playFromPause = false;
            if (__instance == null) return true;
            object tr = _fTimeReference.GetValue(__instance);
            if (tr != null) _playFromPause = (float)_pTimeScale.GetValue(tr, null) < 0.001f;

            if (!_blockGameSpeed || _applying) return true;
            if (_fLocked != null && (bool)_fLocked.GetValue(__instance)) return true;
            if (_fInGame != null && !(bool)_fInGame.GetValue(__instance)) return true;

            int s = EffectiveTarget();
            if (s <= 0) s = _pendingVanillaScale > 0 ? _pendingVanillaScale : Mathf.Max(1, _lastNonZeroScale);
            _pendingVanillaScale = 0;
            _applying = true;
            try { _setTimeScale.Invoke(__instance, new object[] { s }); }
            catch (Exception e) { MelonLogger.Error("SetTimeScale failed: " + e); return true; }
            finally { _applying = false; }
            if (Input.anyKeyDown || RecentMouseClick())
                Toast(T("Speed is set by the mod: {0}x", s), Color.white);
            return false;
        }

        private static void UserSpeedButtonPostfix(object __instance)
        {
            if (_blockGameSpeed) return;
            if (_applying || _inResume) return;

            if (_playFromPause) return;
            if (Time.frameCount - _lastUserActionFrame <= 2) return;
            if (_fLocked != null && __instance != null && (bool)_fLocked.GetValue(__instance)) return;

            bool userInput = Input.anyKeyDown || RecentMouseClick();
            if (!userInput) return;
            if (_targetSpeed != 0)
            {
                SetTarget(0);
                Toast(T("Game controls speed"), Color.white);
            }
        }

        private static void ResumePrefix()
        {
            _inResume = true;
        }

        private static void ResumePostfix(object __instance)
        {
            _inResume = false;
            int eff = EffectiveTarget();
            if (eff <= 0 || !GameReady()) return;

            if (__instance != null && _fPausedWhenOpened != null
                && __instance.GetType() == _pauseResumeType
                && (bool)_fPausedWhenOpened.GetValue(__instance))
                return;

            if (CurrentScale() < 0.001f) Apply(eff);
        }

        private static void SetTarget(int speed)
        {
            _targetSpeed = speed;
        }

        private static int EffectiveTarget()
        {
            return _targetSpeed;
        }

        private void ModUpdate()
        {
            _inResume = false;
            if (_pauseKeyEntry != null && _pauseKeyEntry.Value != _pauseKeyName)
            {
                _pauseKeyName = _pauseKeyEntry.Value;
                _pauseKey = ParseKey(_pauseKeyName, KeyCode.Pause);
            }
            float cur = CurrentScale();
            if (cur > 0.5f) _lastNonZeroScale = Mathf.RoundToInt(cur);

            if (_pendingVanillaScale > 0 && _targetSpeed == 0 && GameReady() && cur > 0.001f)
            {
                Apply(_pendingVanillaScale);
                _lastNonZeroScale = _pendingVanillaScale;
                _pendingVanillaScale = 0;
            }

            WatchHitches();
            UpdateBoost();
            HandleInput();
            UpdatePerf();
            Enforce();
            SyncPathfinding();
            UpdateAiScaling();
        }


        private static readonly KeyCode[] SpeedKeys = new KeyCode[]
        {
            KeyCode.Alpha0, KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3, KeyCode.Alpha4,
            KeyCode.Alpha5, KeyCode.Alpha6, KeyCode.Alpha7, KeyCode.Alpha8, KeyCode.Alpha9,
            KeyCode.Keypad0, KeyCode.Keypad1, KeyCode.Keypad2, KeyCode.Keypad3, KeyCode.Keypad4,
            KeyCode.Keypad5, KeyCode.Keypad6, KeyCode.Keypad7, KeyCode.Keypad8, KeyCode.Keypad9,
            KeyCode.KeypadPlus, KeyCode.KeypadMinus, KeyCode.Plus, KeyCode.Equals, KeyCode.Minus
        };

        private bool ModifierOk(bool ctrl, bool shift, bool alt)
        {
            switch (_modifier)
            {
                case "ctrl": case "control": return ctrl;
                case "shift": return shift;
                case "alt": return alt;
                default: return !ctrl && !alt;
            }
        }

        private void HandleInput()
        {
            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            bool alt = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt) || Input.GetKey(KeyCode.AltGr);

            if (_pauseKey != KeyCode.None && Input.GetKeyDown(_pauseKey)) ProcessKey(_pauseKey, ctrl, shift, alt, "Input");
            for (int i = 0; i < SpeedKeys.Length; i++)
                if (Input.GetKeyDown(SpeedKeys[i])) ProcessKey(SpeedKeys[i], ctrl, shift, alt, "Input");
        }

        private void HandleGuiKeyEvent(Event e)
        {
            if (e == null || !IsWatchedKey(e.keyCode) || !GuiKeyDown(e, e.keyCode)) return;
            ProcessKey(e.keyCode, e.control, e.shift, e.alt, "GUI");
        }

        private bool IsWatchedKey(KeyCode k)
        {
            if (k == KeyCode.None) return false;
            if (k == _pauseKey) return true;
            return Array.IndexOf(SpeedKeys, k) >= 0;
        }

        private void ProcessKey(KeyCode k, bool ctrl, bool shift, bool alt, string source)
        {
            if (!IsWatchedKey(k)) return;
            if (!FirstReport(k)) return;

            if (TypingTarget() != null) return;

            if (k == _pauseKey) { TogglePause(); return; }
            if (!ModifierOk(ctrl, shift, alt)) return;

            if (k == KeyCode.Alpha0 || k == KeyCode.Keypad0) { ResetToNormal(); return; }
            if (k == KeyCode.KeypadPlus || k == KeyCode.Plus || k == KeyCode.Equals) { StepSpeed(+1); return; }
            if (k == KeyCode.KeypadMinus || k == KeyCode.Minus) { StepSpeed(-1); return; }

            int idx = -1;
            if (k >= KeyCode.Alpha1 && k <= KeyCode.Alpha9) idx = k - KeyCode.Alpha1;
            else if (k >= KeyCode.Keypad1 && k <= KeyCode.Keypad9) idx = k - KeyCode.Keypad1;
            if (idx >= 0 && idx < _speeds.Length) SetSpeed(_speeds[idx]);
        }

        private void MarkUserAction()
        {
            _lastUserActionFrame = Time.frameCount;
        }

        private void SetSpeed(int speed)
        {
            speed = Mathf.Clamp(speed, 1, _maxSpeed);
            MarkUserAction();
            _pendingVanillaScale = 0;
            SetTarget(speed);
            if (GameReady()) Apply(speed);
            Toast(speed + "x", SpeedColor(speed));
        }

        private void StepSpeed(int delta)
        {
            int baseSpeed = _targetSpeed > 0 ? _targetSpeed : Mathf.Max(1, _lastNonZeroScale);
            SetSpeed(StepValue(baseSpeed, delta));
        }

        private static int StepValue(int v, int dir)
        {
            int step;
            if (dir > 0) step = v < 10 ? 1 : (v < 50 ? 5 : 10);
            else step = v <= 10 ? 1 : (v <= 50 ? 5 : 10);
            int n = v + dir * step;
            if (step > 1) n = (n / step) * step;
            if (dir > 0 && n <= v) n = v + step;
            return Mathf.Clamp(n, 1, _maxSpeed);
        }

        private void ResetToNormal()
        {
            MarkUserAction();
            SetTarget(0);
            _lastNonZeroScale = 1;
            if (GameReady() && CurrentScale() > 0.001f) { Apply(1); _pendingVanillaScale = 0; }
            else _pendingVanillaScale = 1;
            Toast(T("Normal") + " (1x)", Color.white);
        }

        private void TogglePause()
        {
            if (!GameReady()) return;
            MarkUserAction();
            if (CurrentScale() > 0.001f)
            {
                Apply(0);
                Toast(T("Pause"), new Color(0.6f, 0.75f, 1f));
            }
            else
            {
                int eff = EffectiveTarget();
                int s = eff > 0 ? eff : Mathf.Max(1, _lastNonZeroScale);
                Apply(s);
                Toast(T("Resume: {0}x", s), SpeedColor(s));
            }
        }

        private static Type _aStarHandlerType;
        private static FieldInfo _fAStarOnlyInstance, _fAStarSystem, _fJobQueue, _fExecCount, _fNormalExecCount;
        private static UnityEngine.Object _aStarHandler;
        private static float _nextPathSync;
        private static bool _pathReflectionTried, _pathReflectionOk;

        // Writes a line to the log when a frame takes far longer than usual, with the GC count,
        // so stutter can be traced. At most one line every 10 seconds.
        private static float _hitchAvg = 1f / 60f, _hitchMax, _nextHitchLog;
        private static int _hitchCount, _hitchGc = -1;

        private void WatchHitches()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f || !InGame()) return;
            int gc = GC.CollectionCount(0);
            if (_hitchGc < 0) _hitchGc = gc;
            if (dt > 0.08f && dt > _hitchAvg * 4f) { _hitchCount++; if (dt > _hitchMax) _hitchMax = dt; }
            else _hitchAvg = Mathf.Lerp(_hitchAvg, dt, 0.05f);
            if (_hitchCount == 0 || Time.unscaledTime < _nextHitchLog) return;
            LoggerInstance.Msg("Stutter: " + _hitchCount + " long frame(s), longest " + Mathf.RoundToInt(_hitchMax * 1000f)
                + " ms, normal " + Mathf.RoundToInt(_hitchAvg * 1000f) + " ms, GC runs " + (gc - _hitchGc)
                + ", VSync " + QualitySettings.vSyncCount + ", limit " + Application.targetFrameRate + ", speed " + CurrentScale() + "x");
            _nextHitchLog = Time.unscaledTime + 10f;
            _hitchCount = 0; _hitchMax = 0f; _hitchGc = gc;
        }

        private const int MAX_PATH_MULT = 16;
        private static bool _pathLow;

        private void SyncPathfinding()
        {
            if (!_pathReflectionTried)
            {
                _pathReflectionTried = true;
                _aStarHandlerType = AccessTools.TypeByName("Game.TileAStarThreadHandler");
                Type sysType = AccessTools.TypeByName("Game.AStarExecutionSystem");
                if (_aStarHandlerType != null && sysType != null)
                {
                    _fAStarOnlyInstance = AccessTools.Field(_aStarHandlerType, "ONLY_INSTANCE");
                    _fAStarSystem = AccessTools.Field(_aStarHandlerType, "aStarExecutionSystem");
                    _fJobQueue = AccessTools.Field(_aStarHandlerType, "jobQueue");
                    _fExecCount = AccessTools.Field(sysType, "executeCount");
                    _fNormalExecCount = AccessTools.Field(sysType, "normalExecuteCount");
                }
                _pathReflectionOk = _fAStarSystem != null && _fExecCount != null && _fNormalExecCount != null;
                InitPathBoost(_aStarHandlerType, sysType);
                if (!_pathReflectionOk) LoggerInstance.Warning("Pathfinding classes not found; budget is not adjusted.");
            }
            if (!_pathReflectionOk || Time.unscaledTime < _nextPathSync) return;
            _nextPathSync = Time.unscaledTime + 0.1f;

            float cur = CurrentScale();
            if (cur < 0.001f) return;
            int s = Mathf.Max(1, Mathf.RoundToInt(cur));

            // The game itself uses 1 / 3 / 6 path jobs per frame for its three speeds.
            // Above that more jobs keep walkers moving, but each job costs frame time, so the
            // extra is capped and dropped back to the game's maximum when the frame rate sinks.
            if (_fpsSmoothed < 40f) _pathLow = true;
            else if (_fpsSmoothed > 55f) _pathLow = false;
            int mult = s <= 1 ? 1 : s <= 2 ? 3 : s <= 6 || _pathLow ? 6 : Mathf.Min(s, MAX_PATH_MULT);

            try
            {
                if (_aStarHandler == null)
                {
                    if (_fAStarOnlyInstance != null) _aStarHandler = _fAStarOnlyInstance.GetValue(null) as UnityEngine.Object;
                    if (_aStarHandler == null) _aStarHandler = UnityEngine.Object.FindObjectOfType(_aStarHandlerType);
                    if (_aStarHandler == null) return;
                }

                object sys = _fAStarSystem.GetValue(_aStarHandler);
                if (sys != null)
                {
                    int normal = Mathf.Max(1, (int)_fNormalExecCount.GetValue(sys));
                    int want = normal * BoostedEcsMultiplier(sys, normal, mult);
                    if ((int)_fExecCount.GetValue(sys) != want) _fExecCount.SetValue(sys, want);
                }

                object queue = _fJobQueue != null ? _fJobQueue.GetValue(_aStarHandler) : null;
                if (queue != null)
                {
                    PropertyInfo p = queue.GetType().GetProperty("ExecuteCount",
                        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (p != null && p.CanWrite)
                    {
                        int jobs = BoostedThreadSearches(queue, mult);
                        object curVal = p.CanRead ? p.GetValue(queue, null) : null;
                        if (!(curVal is int) || (int)curVal != jobs) p.SetValue(queue, jobs, null);
                    }
                }
            }
            catch (Exception e)
            {
                _pathReflectionOk = false;
                LoggerInstance.Error("Pathfinding adjustment failed: " + e.Message);
            }
        }

        private void Enforce()
        {
            int eff = EffectiveTarget();
            if (eff <= 0 || !GameReady()) return;
            float cur = CurrentScale();
            if (cur > 0.001f && Mathf.Abs(cur - eff) > 0.01f) Apply(eff);
        }
    }
}
