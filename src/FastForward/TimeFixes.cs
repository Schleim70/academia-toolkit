using System;
using System.Reflection;
using HarmonyLib;
using MelonLoader;

namespace AcademiaMods
{
    public partial class AcademiaMod
    {
        private static MelonPreferences_Entry<bool> _timeFixEntry;
        private static bool _timeFixOn = true;
        private static MethodInfo _updateTimeMethod;
        private static PropertyInfo _pDeltaTime;
        private static int _cappedFrames;
        private static int _backlogFrames;
        private static float _nextCapLog;

        private const int MAX_MINUTES_PER_FRAME = 10;

        private const float MAX_BACKLOG_MINUTES = 20f;

        private void InitTimeFixes()
        {
            MelonPreferences_Category cat = MelonPreferences.CreateCategory("AcademiaMegaMod_Fixes", "Academia Mega Mod - Fixes");
            _timeFixEntry = cat.CreateEntry<bool>("FixSkippedMinutes", true, null,
                "At high speed the clock stops at important minutes so learning, teacher traits, relationships, supervision and safety do not get skipped");
            _timeFixOn = _timeFixEntry.Value;
            _learnCompEntry = cat.CreateEntry<bool>("LearningCompensation", true, null,
                "Above 6x: students still walking to class at lesson time learn fully (at high speed many arrive late and would only get 25%)");
            try
            {
                Type ls = AccessTools.TypeByName("Game.LearningSystem");
                MethodInfo venue = ls == null ? null : AccessTools.Method(ls, "IsInsideLearningVenue");
                if (venue != null)
                {
                    HarmonyMethod post = new HarmonyMethod(typeof(AcademiaMod), "LearningVenuePostfix");
                                        HarmonyInstance.Patch(venue, null, post);
                }
                else LoggerInstance.Warning("Learning compensation unavailable (game code differs).");
            }
            catch (Exception e) { LoggerInstance.Warning("Learning compensation failed: " + e.Message); }

            try
            {
                _updateTimeMethod = AccessTools.Method(_dayTimerType, "UpdateTime");
                if (_fTimeReference != null)
                    _pDeltaTime = AccessTools.Property(_fTimeReference.FieldType, "DeltaTime");
                MethodInfo update = AccessTools.Method(_dayTimerType, "Update");
                if (_updateTimeMethod == null || _pDeltaTime == null || update == null
                    || AccessTools.Field(_dayTimerType, "polledTime") == null)
                {
                    LoggerInstance.Warning("Minute fix unavailable (game code differs).");
                    return;
                }
                HarmonyInstance.Patch(update, new HarmonyMethod(typeof(AcademiaMod), "DayTimerUpdatePrefix"));
            }
            catch (Exception e)
            {
                LoggerInstance.Warning("Minute fix failed: " + e.Message);
            }
        }

        private static MelonPreferences_Entry<bool> _learnCompEntry;
        private static int _learnCompensated;

        private static void LearningVenuePostfix(ref bool __result)
        {
            if (__result || _learnCompEntry == null || !_learnCompEntry.Value) return;
            if (CurrentScale() <= 6.5f) return;
            __result = true;
            _learnCompensated++;
        }

        private static bool IsStopMinute(int minutes)
        {
            return minutes % 10 == 0 || minutes % 15 == 0;
        }

        private static bool DayTimerUpdatePrefix(object __instance, bool ___isInGame, ref float ___polledTime,
            float ___scaledSecondsPerGameMinute, object ___timeReference, ref int ___minutes)
        {
            if (!_timeFixOn) return true;
            bool touched = false;
            try
            {
                if (!___isInGame) return false;
                if (___timeReference == null) return true;

                float dt = (float)_pDeltaTime.GetValue(___timeReference, null);
                ___polledTime += dt;
                touched = true;

                float spm = ___scaledSecondsPerGameMinute;
                if (!ValidSpm(spm)) return false;

                int steps = 0;
                while (___polledTime >= spm)
                {
                    ___polledTime -= spm;
                    ___minutes += 1;
                    _updateTimeMethod.Invoke(__instance, null);
                    steps++;
                    if (IsStopMinute(___minutes) || steps >= MAX_MINUTES_PER_FRAME)
                    {
                        _cappedFrames++;
                        break;
                    }

                    if (_fScaledSecPerMin != null) spm = (float)_fScaledSecPerMin.GetValue(__instance);
                    if (!ValidSpm(spm)) return false;
                }

                float maxBacklog = spm * MAX_BACKLOG_MINUTES;
                if (___polledTime > maxBacklog)
                {
                    ___polledTime = maxBacklog;
                    _backlogFrames++;
                }

                if (_backlogFrames > 0 && UnityEngine.Time.unscaledTime >= _nextCapLog)
                {
                    _nextCapLog = UnityEngine.Time.unscaledTime + 30f;
                    _backlogFrames = 0;
                }
                return false;
            }
            catch (Exception e)
            {
                _timeFixOn = false;
                if (_instance != null) _instance.LoggerInstance.Error("Minute fix turned off: " + e);
                return !touched;
            }
        }

        private static bool ValidSpm(float spm)
        {
            return spm > 0f && !float.IsNaN(spm) && !float.IsInfinity(spm);
        }
    }
}
