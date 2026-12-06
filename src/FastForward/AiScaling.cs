using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using MelonLoader;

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
                HarmonyInstance.Patch(m, null, null, new HarmonyMethod(typeof(AcademiaMod), transpiler));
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
                    if (_fpsSmoothed < 20f) _fpsThrottled = true;
                    else if (_fpsSmoothed > 35f) _fpsThrottled = false;
                    float target = Math.Min(scale / 6f, _lightAiEntry.Value ? 1.5f : 4f);
                    if (_fpsThrottled) target = 1f;

                    float step = 0.5f * UnityEngine.Time.unscaledDeltaTime;
                    f = _aiFactor < target ? Math.Min(target, _aiFactor + step) : Math.Max(target, _aiFactor - step);
                }
            }
            _aiFactor = f;
            _curScale = scale;
            _walkFixOn = _aiScaleEntry != null && _aiScaleEntry.Value && scale > 6.5f;
            _goapBudget = (int)(GOAP_BASE * f);
            _slotBudget = (int)(SLOT_BASE * f);

            _busDelay = scale > 6.5f ? Math.Max(0.3f, BUS_BASE_DELAY * 6f / scale) : BUS_BASE_DELAY;
        }

        private static int GoapBudget() { return _goapBudget; }
        private static int SlotBudget() { return _slotBudget; }
        private static float BusDelay() { return _busDelay; }

        private static IEnumerable<CodeInstruction> ReplaceIntConst(IEnumerable<CodeInstruction> instructions, int value, string getter)
        {
            MethodInfo g = AccessTools.Method(typeof(AcademiaMod), getter);
            int n = 0;
            foreach (CodeInstruction ins in instructions)
            {
                if (ins.opcode == OpCodes.Ldc_I4 && ins.operand is int && (int)ins.operand == value)
                {
                    ins.opcode = OpCodes.Call;
                    ins.operand = g;
                    n++;
                }
                yield return ins;
            }
        }

        private static IEnumerable<CodeInstruction> GoapSinglePassTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            return ReplaceIntConst(instructions, GOAP_BASE, "GoapBudget");
        }

        private static IEnumerable<CodeInstruction> SlotUpdateTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            return ReplaceIntConst(instructions, SLOT_BASE, "SlotBudget");
        }

        private static IEnumerable<CodeInstruction> BusCheckTimeTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo g = AccessTools.Method(typeof(AcademiaMod), "BusDelay");
            int n = 0;
            foreach (CodeInstruction ins in instructions)
            {
                if (ins.opcode == OpCodes.Ldc_R4 && ins.operand is float && (float)ins.operand == BUS_BASE_DELAY)
                {
                    ins.opcode = OpCodes.Call;
                    ins.operand = g;
                    n++;
                }
                yield return ins;
            }
        }
    }
}
