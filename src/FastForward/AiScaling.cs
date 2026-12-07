using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using MelonLoader;
using UnityEngine;

namespace AcademiaMods
{
    public partial class AcademiaMod
    {
        private const int GOAP_BASE = 400;
        private const int SLOT_BASE = 200;
        private const float BUS_BASE_DELAY = 2f;

        private static MelonPreferences_Entry<bool> _aiScaleEntry;
        private static MelonPreferences_Entry<bool> _lightAiEntry;
        private static float _aiFactor = 1f;
        private static bool _fpsThrottled;
        private static int _goapBudget = GOAP_BASE;
        private static int _slotBudget = SLOT_BASE;
        private static float _busDelay = BUS_BASE_DELAY;

        private void InitAiScaling()
        {
            MelonPreferences_Category cat = MelonPreferences.GetCategory("AcademiaMegaMod_Fixes")
                ?? MelonPreferences.CreateCategory("AcademiaMegaMod_Fixes", "Academia Mega Mod - Fixes");
            _aiScaleEntry = cat.CreateEntry<bool>("ScaleAiWithSpeed", true, null,
                "Above 6x: the school bus leaves on time, seats are freed faster, more AI planning per frame");

            _lightAiEntry = cat.CreateEntry<bool>("LightAiAtHighSpeed", false, null,
                "EXPERIMENTAL: less extra AI work above 6x (more FPS at 100x, but students may arrive late or learn less)");
            int ok = 0;
            ok += PatchTranspiler("GoapBrain.GoapDomainManager", "SinglePass", "GoapSinglePassTranspiler");
            ok += PatchTranspiler("Game.CharacterSlotManager+<ExecuteUpdate>d__11", "MoveNext", "SlotUpdateTranspiler");
            ok += PatchTranspiler("Game.SchoolBus", "CheckTime", "BusCheckTimeTranspiler");
            InitWalkFix();
            InitPlanningFix();
            InitAnimFix();
            InitWaitFix();
            if (ok < 3) LoggerInstance.Warning("AI/bus speed patches: only " + ok + " of 3 active.");
        }

        private int PatchTranspiler(string typeName, string method, string transpiler)
        {
            try
            {
                Type t = AccessTools.TypeByName(typeName);
                MethodInfo m = t == null ? null : AccessTools.Method(t, method);
                if (m == null) { LoggerInstance.Warning("Not found: " + typeName + "." + method); return 0; }
                _constSitesReplaced = 0;
                HarmonyInstance.Patch(m, null, null, new HarmonyMethod(typeof(AcademiaMod), transpiler));
                if (_constSitesReplaced == 0)
                {
                    LoggerInstance.Warning("Game code differs, left unchanged: " + typeName + "." + method);
                    return 0;
                }
                return 1;
            }
            catch (Exception e)
            {
                LoggerInstance.Warning("Patch failed: " + typeName + "." + method + " (" + e.Message + ")");
                return 0;
            }
        }

        private void UpdateAiScaling()
        {
            float f = 1f;
            float scale = 1f;
            if (_aiScaleEntry != null && _aiScaleEntry.Value)
            {
                try { scale = CurrentScale(); } catch { scale = 1f; }
                if (scale > 6.5f)
                {
                    if (_fpsSmoothed < 30f) _fpsThrottled = true;
                    else if (_fpsSmoothed > 45f) _fpsThrottled = false;
                    float target = Math.Min(scale / 6f, _lightAiEntry.Value ? 1.5f : 3f);
                    if (_fpsThrottled) target = 1f;

                    float step = 0.5f * UnityEngine.Time.unscaledDeltaTime;
                    f = _aiFactor < target ? Math.Min(target, _aiFactor + step) : Math.Max(target, _aiFactor - step);
                }
            }
            _aiFactor = f;
            _curScale = scale;
            bool walk = _aiScaleEntry != null && _aiScaleEntry.Value && scale > 6.5f;
            if (walk != _walkFixOn) LoggerInstance.Msg(walk ? "High-speed walking fixes on (" + Mathf.RoundToInt(scale) + "x)" : "High-speed walking fixes off");
            _walkFixOn = walk;
            _aiUpdatedFrame = UnityEngine.Time.frameCount;
            _goapBudget = (int)(GOAP_BASE * f);
            _slotBudget = (int)(SLOT_BASE * f);

            _busDelay = scale > 6.5f ? Math.Max(0.3f, BUS_BASE_DELAY * 6f / scale) : BUS_BASE_DELAY;
        }

        private static int _aiUpdatedFrame = -10;

        // The high-speed fixes only count while the speed check above ran in the last frames.
        // If the update stops (error, mod switched off, no save loaded) they switch themselves off.
        private static bool HighSpeedFixesLive()
        {
            return _walkFixOn && UnityEngine.Time.frameCount - _aiUpdatedFrame <= 2;
        }

        private static void ResetHighSpeedFixes()
        {
            _walkFixOn = false;
            _curScale = 1f;
            _aiFactor = 1f;
            _goapBudget = GOAP_BASE;
            _slotBudget = SLOT_BASE;
            _busDelay = BUS_BASE_DELAY;
        }

        private static int GoapBudget() { return Math.Max(HighSpeedFixesLive() ? _goapBudget : GOAP_BASE, SpareGoapBudget(GOAP_BASE)); }
        private static int SlotBudget() { return Math.Max(HighSpeedFixesLive() ? _slotBudget : SLOT_BASE, SpareSlotBudget(SLOT_BASE)); }
        private static float BusDelay() { return HighSpeedFixesLive() ? _busDelay : BUS_BASE_DELAY; }

        private static int _constSitesReplaced;

        // Replaces a constant with a call to the getter, but only when the method contains it
        // exactly as often as expected (game v1.0.42: SinglePass 2x 400, slot update 1x 200,
        // CheckTime 1x 2f). Otherwise the constant may mean something else and nothing is changed.
        private static List<CodeInstruction> ReplaceConst(IEnumerable<CodeInstruction> instructions, OpCode op, object value,
            int expected, string getter)
        {
            List<CodeInstruction> list = new List<CodeInstruction>(instructions);
            int n = 0;
            foreach (CodeInstruction ins in list)
                if (ins.opcode == op && value.Equals(ins.operand)) n++;
            if (n != expected) return list;

            MethodInfo g = AccessTools.Method(typeof(AcademiaMod), getter);
            foreach (CodeInstruction ins in list)
            {
                if (ins.opcode != op || !value.Equals(ins.operand)) continue;
                ins.opcode = OpCodes.Call;
                ins.operand = g;
                _constSitesReplaced++;
            }
            return list;
        }

        private static IEnumerable<CodeInstruction> GoapSinglePassTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            return ReplaceConst(instructions, OpCodes.Ldc_I4, GOAP_BASE, 2, "GoapBudget");
        }

        private static IEnumerable<CodeInstruction> SlotUpdateTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            return ReplaceConst(instructions, OpCodes.Ldc_I4, SLOT_BASE, 1, "SlotBudget");
        }

        private static IEnumerable<CodeInstruction> BusCheckTimeTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            return ReplaceConst(instructions, OpCodes.Ldc_R4, BUS_BASE_DELAY, 1, "BusDelay");
        }
    }
}
