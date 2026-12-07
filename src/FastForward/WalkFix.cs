using System;
using System.Reflection;
using HarmonyLib;
using MelonLoader;
using UnityEngine;

namespace AcademiaMods
{
    public partial class AcademiaMod
    {
        // How many tiles one walker may catch up per frame. More keeps walkers in step with
        // the clock at very high speed, but costs frame time with hundreds of characters.
        private const int MAX_TILES_PER_FRAME = 12;
        private const int MAX_TILES_PER_FRAME_LOW_FPS = 4;

        private static bool _walkFixOn;
        private static bool _walkFixBroken;
        private static FieldInfo _fMaTimer, _fMaFrom, _fMaTo, _fTPolled, _fTCountdown;
        private static FieldInfo _fStateOwner, _fFsmCurrent, _fFsmDelayed;
        private static MethodInfo _mMaFinish, _mMaSetPos, _mMaGetOwner, _mTimerUpdate;
        private static int _walkExtraTiles;

        private void InitWalkFix()
        {
            try
            {
                Type ma = AccessTools.TypeByName("Common.Fsm.Action.MoveAction");
                if (ma == null) { LoggerInstance.Warning("Walk fix unavailable (MoveAction missing)."); return; }
                _fMaTimer = AccessTools.Field(ma, "timer");
                _mMaGetOwner = AccessTools.Method(ma, "GetOwner");
                Type timer = _fMaTimer == null ? null : _fMaTimer.FieldType;
                Type state = _mMaGetOwner == null ? null : _mMaGetOwner.ReturnType;
                _fStateOwner = state == null ? null : AccessTools.Field(state, "owner");
                Type fsm = _fStateOwner == null ? null : _fStateOwner.FieldType;
                if (timer == null || state == null || fsm == null)
                {
                    LoggerInstance.Warning("Walk fix unavailable (types missing).");
                    return;
                }
                _fMaFrom = AccessTools.Field(ma, "positionFrom");
                _fMaTo = AccessTools.Field(ma, "positionTo");
                _mMaFinish = AccessTools.Method(ma, "Finish");
                _mMaSetPos = AccessTools.Method(ma, "SetPosition");
                _fTPolled = AccessTools.Field(timer, "polledTime");
                _fTCountdown = AccessTools.Field(timer, "countdownTime");
                _mTimerUpdate = AccessTools.Method(timer, "Update", Type.EmptyTypes);
                _fFsmCurrent = AccessTools.Field(fsm, "currentState");
                _fFsmDelayed = AccessTools.Field(fsm, "delayedTransitionState");
                MethodInfo upd = AccessTools.Method(ma, "OnUpdate");
                if (_fMaTimer == null || _fMaFrom == null || _fMaTo == null || _mMaFinish == null || _mMaSetPos == null
                    || _mMaGetOwner == null || _fTPolled == null || _fTCountdown == null || _mTimerUpdate == null
                    || _fStateOwner == null || _fFsmCurrent == null || upd == null)
                {
                    LoggerInstance.Warning("Walk fix unavailable (game code differs).");
                    return;
                }
                BuildWalkAccessors(true);
                HarmonyInstance.Patch(upd, new HarmonyMethod(typeof(AcademiaMod), "MoveActionUpdatePrefix"));
            }
            catch (Exception e)
            {
                LoggerInstance.Warning("Walk fix failed: " + e.Message);
            }
        }

        private static Func<object, object> _gMaTimer, _cMaGetOwner, _gStateOwner, _gFsmCurrent, _gFsmDelayed;
        private static Func<object, float> _gTPolled, _gTCountdown;
        private static Action<object, float> _sTPolled;
        private static Func<object, Vector3> _gMaFrom, _gMaTo;
        private static Action<object, Vector3> _cMaSetPos;
        private static Action<object> _cTimerUpdate, _cMaFinish;
        private static bool _walkFastMode;

        private static void BuildWalkAccessors(bool fast)
        {
            _walkFastMode = fast;
            _gMaTimer = Fast.Getter<object>(_fMaTimer, fast);
            _cMaGetOwner = Fast.CallerRet(_mMaGetOwner, fast);
            _gStateOwner = Fast.Getter<object>(_fStateOwner, fast);
            _gFsmCurrent = Fast.Getter<object>(_fFsmCurrent, fast);
            _gFsmDelayed = _fFsmDelayed == null ? null : Fast.Getter<object>(_fFsmDelayed, fast);
            _gTPolled = Fast.Getter<float>(_fTPolled, fast);
            _gTCountdown = Fast.Getter<float>(_fTCountdown, fast);
            _sTPolled = Fast.Setter<float>(_fTPolled, fast);
            _gMaFrom = Fast.Getter<Vector3>(_fMaFrom, fast);
            _gMaTo = Fast.Getter<Vector3>(_fMaTo, fast);
            _cMaSetPos = Fast.Caller1<Vector3>(_mMaSetPos, fast);
            _cTimerUpdate = Fast.Caller(_mTimerUpdate, fast);
            _cMaFinish = Fast.Caller(_mMaFinish, fast);
        }

        private static bool MoveActionUpdatePrefix(object __instance)
        {
            if (!HighSpeedFixesLive() || _walkFixBroken) return true;
            bool touched = false;
            try
            {
                object timer = _gMaTimer(__instance);
                if (timer == null) return true;
                _cTimerUpdate(timer);
                touched = true;

                int maxTiles = _fpsThrottled ? MAX_TILES_PER_FRAME_LOW_FPS : MAX_TILES_PER_FRAME;
                for (int i = 0; i < maxTiles; i++)
                {
                    float p = _gTPolled(timer);
                    float c = _gTCountdown(timer);
                    if (c > 0f && p < c - 0.0001f)
                    {
                        _cMaSetPos(__instance, Vector3.Lerp(_gMaFrom(__instance), _gMaTo(__instance), Mathf.Clamp01(p / c)));
                        return false;
                    }
                    float leftover = p - c;
                    object ownerState = _cMaGetOwner(__instance);
                    _cMaFinish(__instance);

                    if (leftover <= 0.0001f) return false;
                    if (_gTPolled(timer) != 0f) return false;
                    if (!IsCurrentState(ownerState)) return false;
                    _sTPolled(timer, leftover);
                    _walkExtraTiles++;
                }
                return false;
            }
            catch (Exception e)
            {
                if (_walkFastMode && IsAccessProblem(e))
                {
                    BuildWalkAccessors(false);
                    if (_instance != null) _instance.LoggerInstance.Warning("Walk fix: using slower access (" + e.GetType().Name + ")");
                    return !touched;
                }
                _walkFixBroken = true;
                if (_instance != null) _instance.LoggerInstance.Error("Walk fix turned off: " + e);
                return !touched;
            }
        }

        private static bool IsAccessProblem(Exception e)
        {
            return e is FieldAccessException || e is MethodAccessException || e is InvalidProgramException
                || e is System.Security.VerificationException || e is InvalidCastException;
        }

        private static bool IsCurrentState(object state)
        {
            if (state == null) return false;
            object fsm = _gStateOwner(state);
            if (fsm == null) return false;
            if (_gFsmDelayed != null && _gFsmDelayed(fsm) != null) return false;
            return ReferenceEquals(_gFsmCurrent(fsm), state);
        }
    }
}
