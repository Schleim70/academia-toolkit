using System;
using System.Reflection;
using HarmonyLib;
using MelonLoader;
using UnityEngine;

namespace AcademiaMods
{
    public partial class AcademiaMod
    {
        private static MelonPreferences_Category _trCat;
        private static MelonPreferences_Entry<bool> _skipIntroEntry;
        private static MelonPreferences_Entry<bool> _skipCalendarEntry;
        private static MelonPreferences_Entry<bool> _fastFadeEntry;
        private static MelonPreferences_Entry<bool> _fastLoadingEntry;
        private static MelonPreferences_Entry<float> _fadeSecondsEntry;
        private static MelonPreferences_Entry<int> _loadingFpsEntry;

        private static UnityEngine.Object _fadeCover;
        private static float _origFadeInDuration = -1f;
        private static MethodInfo _ltDescriptions;
        private static MethodInfo _ltSetTime;

        private static bool _loadingOpen;
        private static float _loadingOpenedAt;
        private static bool _fpsUncapped;
        private static int _savedVSync;
        private static int _savedTargetFps;

        private void InitTransitions()
        {
            _trCat = MelonPreferences.CreateCategory("AcademiaMegaMod_Transitions", "Academia QOL - Intro & Loading");
            _skipIntroEntry = _trCat.CreateEntry<bool>("SkipIntro", true, null, "Skip the studio logo at startup");
            _skipCalendarEntry = _trCat.CreateEntry<bool>("SkipDayAnimation", true, null, "Skip the calendar animation on a new day");
            _fastFadeEntry = _trCat.CreateEntry<bool>("FastFades", true, null, "Shorten fade-outs/fade-ins");
            _fadeSecondsEntry = _trCat.CreateEntry<float>("FadeSeconds", 0.25f, null, "Seconds for a shortened fade");
            _fastLoadingEntry = _trCat.CreateEntry<bool>("FastLoading", true, null, "Lift the FPS limit during loading screens (loads faster)");
            _loadingFpsEntry = _trCat.CreateEntry<int>("LoadingFps", 500, null, "FPS limit while loading");

            int ok = 0;
            ok += PatchSafe("Game.DevSplash", "Start", "DevSplashStartPrefix", null);
            ok += PatchSafe("Game.CalendarTransitionHandler", "Play", "CalendarPlayPrefix", null);
            ok += PatchSafe("Game.CalendarTransitionHandler", "get_Duration", null, "CalendarDurationPostfix");
            ok += PatchSafe("Game.FadeTransitionHandler", "Awake", null, "FadeHandlerAwakePostfix");
            ok += PatchSafe("Game.FadeTransitionHandler", "<PrepareFsm>b__18_2", null, "FadeOutEnterPostfix");
            ok += PatchSafe("Game.InterpolateGraphicColor", "OnEnter", "GraphicColorEnterPrefix", null);

            Type lt = AccessTools.TypeByName("LeanTween");
            Type ltd = AccessTools.TypeByName("LTDescr");
            if (lt != null) _ltDescriptions = AccessTools.Method(lt, "descriptions", new Type[] { typeof(GameObject) });
            if (ltd != null) _ltSetTime = AccessTools.Method(ltd, "setTime", new Type[] { typeof(float) });

            bool sig = HookSignal("OPEN_LOADING_ANIMATION_SCREEN", "OnLoadingScreenOpened")
                     & HookSignal("CLOSE_LOADING_ANIMATION_SCREEN", "OnLoadingScreenClosed");

            if (ok < 6 || !sig) LoggerInstance.Warning("Intro/loading: " + ok + " of 6 patches active" + (sig ? "" : ", loading signals missing") + ".");
            InitLoadBoost();
        }

        private bool HookSignal(string signalName, string handler)
        {
            try
            {
                Type gs = AccessTools.TypeByName("Game.GameSignals");
                FieldInfo f = gs == null ? null : AccessTools.Field(gs, signalName);
                object signal = f == null ? null : f.GetValue(null);
                if (signal == null) return false;
                foreach (MethodInfo m in signal.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (m.Name != "AddListener") continue;
                    ParameterInfo[] ps = m.GetParameters();
                    if (ps.Length != 1 || !typeof(Delegate).IsAssignableFrom(ps[0].ParameterType)) continue;
                    MethodInfo target = typeof(AcademiaMod).GetMethod(handler, BindingFlags.NonPublic | BindingFlags.Static);
                    Delegate d = Delegate.CreateDelegate(ps[0].ParameterType, target);
                    m.Invoke(signal, new object[] { d });
                    return true;
                }
            }
            catch (Exception e)
            {
                LoggerInstance.Warning("Signal " + signalName + " failed: " + e.Message);
            }
            return false;
        }

        private static void OnLoadingScreenOpened(object p)
        {
            if (!_loadingOpen) { _loadingOpenedAt = Time.unscaledTime; LoadScreenOpenedStats(); }
            _loadingOpen = true;
        }

        private static void OnLoadingScreenClosed(object p)
        {
            if (_loadingOpen) LoadScreenClosedStats();
            _loadingOpen = false;
        }

        private static void DevSplashStartPrefix(ref float ___duration)
        {
            if (_skipIntroEntry != null && _skipIntroEntry.Value) ___duration = 0.05f;
        }

        private static bool CalendarPlayPrefix()
        {
            return _skipCalendarEntry == null || !_skipCalendarEntry.Value;
        }

        private static void CalendarDurationPostfix(ref float __result)
        {
            if (_skipCalendarEntry != null && _skipCalendarEntry.Value) __result = 0f;
        }

        private static void FadeHandlerAwakePostfix(object ___fadeCover)
        {
            _fadeCover = ___fadeCover as UnityEngine.Object;
        }

        private static float FadeSeconds()
        {
            return Mathf.Clamp(_fadeSecondsEntry != null ? _fadeSecondsEntry.Value : 0.25f, 0.05f, 2f);
        }

        private static void GraphicColorEnterPrefix(object ___graphic, ref float ___duration)
        {
            if (_fadeCover == null || !ReferenceEquals(___graphic, _fadeCover)) return;
            if (_origFadeInDuration < 0f) _origFadeInDuration = ___duration;
            bool fast = _fastFadeEntry != null && _fastFadeEntry.Value;
            ___duration = fast ? Mathf.Min(_origFadeInDuration, FadeSeconds()) : _origFadeInDuration;
        }

        private static void FadeOutEnterPostfix(object ___fadeCover)
        {
            try
            {
                if (_fastFadeEntry == null || !_fastFadeEntry.Value) return;
                if (_ltDescriptions == null || _ltSetTime == null) return;
                Component c = ___fadeCover as Component;
                if (c == null) return;
                Array tweens = _ltDescriptions.Invoke(null, new object[] { c.gameObject }) as Array;
                if (tweens == null) return;
                float s = FadeSeconds();
                foreach (object d in tweens)
                    if (d != null) _ltSetTime.Invoke(d, new object[] { s });
            }
            catch (Exception e)
            {
                if (_instance != null) _instance.LoggerInstance.Warning("Fade shortening failed: " + e.Message);
            }
        }

        private void UpdateFastLoading()
        {
            // Once the school is running the loading screen is over, even if the game never
            // sent its "loading closed" signal. Otherwise VSync would stay off in the game.
            if (_loadingOpen && InGame() && CurrentScale() > 0.001f && Time.unscaledTime - _loadingOpenedAt > 2f)
                OnLoadingScreenClosed(null);
            bool want = _fastLoadingEntry != null && _fastLoadingEntry.Value && _loadingOpen
                        && Time.unscaledTime - _loadingOpenedAt < 120f;
            if (want && !_fpsUncapped)
            {
                MelonLogger.Msg("Loading: frame limit lifted");
                _savedVSync = QualitySettings.vSyncCount;
                _savedTargetFps = Application.targetFrameRate;
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = Mathf.Clamp(_loadingFpsEntry.Value, 60, 2000);
                _fpsUncapped = true;
            }
            else if (!want && _fpsUncapped)
            {
                QualitySettings.vSyncCount = _savedVSync;
                Application.targetFrameRate = _savedTargetFps;
                _fpsUncapped = false;
                MelonLogger.Msg("Loading: frame limit restored (VSync " + _savedVSync + ", limit " + _savedTargetFps + ")");
            }
        }

        private void LoadingPage()
        {
            Ui.BeginList();
            bool fast = Ui.Toggle(_fastLoadingEntry.Value && _turboLoadEntry.Value, T("Load faster"), T("No FPS limit, more work per frame"));
            if (fast != (_fastLoadingEntry.Value && _turboLoadEntry.Value))
            {
                _fastLoadingEntry.Value = fast;
                _turboLoadEntry.Value = fast;
                _trCat.SaveToFile(false);
            }
            SaveToggle(_skipIntroEntry, _trCat, T("Skip the studio logo"), null);
            SaveToggle(_skipCalendarEntry, _trCat, T("Skip the new-day animation"), null);
            SaveToggle(_fastFadeEntry, _trCat, T("Short fades"), null);
            SaveToggle(_hideWelcomeEntry, _qolCat, T("Hide the welcome message"), T("The popup in the main menu"));
            if (_lastLoadSeconds > 0f)
                Ui.KeyValue(T("Last loading screen"), _lastLoadSeconds.ToString("0.0") + " s", Ui.Chalk);
            Ui.EndList();
        }
    }
}
