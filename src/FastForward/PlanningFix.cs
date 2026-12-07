using System;
using System.Reflection;
using HarmonyLib;
using MelonLoader;
using UnityEngine;

namespace AcademiaMods
{
    public partial class AcademiaMod
    {
        private static MethodInfo _mDomainExecute, _mTwaFinish, _mActionGetOwner, _mStateGetName;
        private static FieldInfo _fDonePlanning;
        private static bool _inExtraPlanning;
        private static bool _planFixBroken;
        private static int _planExtraSteps, _replanWaitsSkipped;

        private void InitPlanningFix()
        {
            try
            {
                Type domain = AccessTools.TypeByName("GoapBrain.GoapDomain");
                _mDomainExecute = domain == null ? null : AccessTools.Method(domain, "ExecuteUpdate");
                _fDonePlanning = domain == null ? null : AccessTools.Field(domain, "donePlanning");
                if (_mDomainExecute != null && _fDonePlanning != null)
                {
                    BuildPlanAccessors(true);
                    HarmonyInstance.Patch(_mDomainExecute, null, new HarmonyMethod(typeof(AcademiaMod), "DomainExecutePostfix"));
                }
                else LoggerInstance.Warning("Planning fix unavailable (game code differs).");

                Type twa = AccessTools.TypeByName("Common.Fsm.Action.TimedWaitAction");
                MethodInfo onEnter = twa == null ? null : AccessTools.Method(twa, "OnEnter");
                _mTwaFinish = twa == null ? null : AccessTools.Method(twa, "Finish");
                _mActionGetOwner = twa == null ? null : AccessTools.Method(twa, "GetOwner");
                _mStateGetName = _mActionGetOwner == null ? null : AccessTools.Method(_mActionGetOwner.ReturnType, "GetName");
                if (onEnter != null && _mTwaFinish != null && _mStateGetName != null)
                {
                    HarmonyInstance.Patch(onEnter, new HarmonyMethod(typeof(AcademiaMod), "TimedWaitEnterPrefix"));
                }
                else LoggerInstance.Warning("Replan fix unavailable (game code differs).");
            }
            catch (Exception e)
            {
                LoggerInstance.Warning("Planning fix failed: " + e.Message);
            }
        }

        private static int _planFixErrors;

        private static void PlanFixError(string what, Exception e)
        {
            _planFixErrors++;
            Exception inner = e.InnerException ?? e;
            if (_instance != null && _planFixErrors <= 3)
                _instance.LoggerInstance.Warning(what + " error " + _planFixErrors + ": " + inner);
            if (_planFixErrors >= 20)
            {
                _planFixBroken = true;
                if (_instance != null) _instance.LoggerInstance.Error(what + ": too many errors, planning fixes turned off.");
            }
        }

        private static Func<object, bool> _gDonePlanning;
        private static Action<object> _cDomainExecute;
        private static bool _planFastMode;

        private static void BuildPlanAccessors(bool fast)
        {
            _planFastMode = fast;
            _gDonePlanning = Fast.Getter<bool>(_fDonePlanning, fast);
            _cDomainExecute = Fast.Caller(_mDomainExecute, fast);
        }

        private static bool PlanningBoostActive()
        {
            return HighSpeedFixesLive() && !_fpsThrottled && !_planFixBroken;
        }

        private static void DomainExecutePostfix(object __instance)
        {
            if (_inExtraPlanning || !PlanningBoostActive()) return;
            int extra = (int)(_aiFactor * 4f) - 1;
            if (extra < 1) return;
            _inExtraPlanning = true;
            try
            {
                for (int i = 0; i < extra; i++)
                {
                    if (_gDonePlanning(__instance)) break;
                    _cDomainExecute(__instance);
                    _planExtraSteps++;
                }
            }
            catch (Exception e)
            {
                if (_planFastMode && IsAccessProblem(e))
                {
                    BuildPlanAccessors(false);
                    if (_instance != null) _instance.LoggerInstance.Warning("Planning fix: using slower access (" + e.GetType().Name + ")");
                }
                else PlanFixError("Planungs-Fix", e);
            }
            finally { _inExtraPlanning = false; }
        }

        private static bool TimedWaitEnterPrefix(object __instance, float ___waitTime)
        {
            if (!PlanningBoostActive() && !(SpareSkipsReplanWait() && !_planFixBroken)) return true;
            if (___waitTime < 0.03f || ___waitTime > 0.04f) return true;
            try
            {
                object state = _mActionGetOwner.Invoke(__instance, null);
                if (state == null || (string)_mStateGetName.Invoke(state, null) != "ReplanWait") return true;
                _replanWaitsSkipped++;
                _mTwaFinish.Invoke(__instance, null);
                return false;
            }
            catch (Exception e)
            {
                PlanFixError("Replan-Pause-Fix", e);
                return true;
            }
        }
    }
}
