using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace AcademiaMods
{
    public partial class AcademiaMod
    {
        private static FieldInfo _fTwTimer;
        private static MethodInfo _mTwTimeRefName, _mTwWaitDuration, _mTimerReset;
        private static PropertyInfo _pNamedStringValue;
        private static bool _waitFixBroken;

        private void InitWaitFix()
        {
            try
            {
                Type tw = AccessTools.TypeByName("GoapBrain.GoapTimedWait");
                MethodInfo start = tw == null ? null : AccessTools.Method(tw, "Start");
                _fTwTimer = tw == null ? null : AccessTools.Field(tw, "timer");
                _mTwTimeRefName = tw == null ? null : AccessTools.Method(tw, "get_timeReferenceName");
                _mTwWaitDuration = tw == null ? null : AccessTools.Method(tw, "get_WaitDuration");
                _mTimerReset = _fTwTimer == null ? null : AccessTools.Method(_fTwTimer.FieldType, "Reset", new Type[] { typeof(float) });
                _pNamedStringValue = _mTwTimeRefName == null ? null : AccessTools.Property(_mTwTimeRefName.ReturnType, "Value");
                if (start == null || _fTwTimer == null || _mTwTimeRefName == null || _mTwWaitDuration == null
                    || _mTimerReset == null || _pNamedStringValue == null)
                {
                    LoggerInstance.Warning("Wait fix unavailable (game code differs).");
                    return;
                }
                HarmonyInstance.Patch(start, null, new HarmonyMethod(typeof(AcademiaMod), "TimedWaitStartPostfix"));
            }
            catch (Exception e) { LoggerInstance.Warning("Wait fix failed: " + e.Message); }
        }

        private static bool IsRealTimeTimeline(string name)
        {
            return string.IsNullOrEmpty(name) || name == "RootTimeline" || name == "UiTimeline";
        }

        private static void TimedWaitStartPostfix(object __instance, Component __0)
        {
            if (_waitFixBroken) return;
            try
            {
                object named = _mTwTimeRefName.Invoke(__instance, null);
                string tl = named == null ? null : _pNamedStringValue.GetValue(named, null) as string;
                float dur = (float)_mTwWaitDuration.Invoke(__instance, null);
                if (IsRealTimeTimeline(tl) && dur > 0f && HighSpeedFixesLive() && _curScale > 1f)
                {
                    object timer = _fTwTimer.GetValue(__instance);
                    if (timer != null) _mTimerReset.Invoke(timer, new object[] { dur / _curScale });
                }
            }
            catch (Exception e)
            {
                _waitFixBroken = true;
                if (_instance != null) _instance.LoggerInstance.Warning("Wait fix turned off: " + (e.InnerException ?? e).Message);
            }
        }
    }
}
