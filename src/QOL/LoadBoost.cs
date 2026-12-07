using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using MelonLoader;
using UnityEngine;

namespace AcademiaMods
{
    public partial class AcademiaMod
    {
        private const double LOAD_FRAME_BUDGET_MS = 60.0;

        private static MelonPreferences_Entry<bool> _turboLoadEntry;
        private static readonly Dictionary<MethodBase, KeyValuePair<int, bool>> _loadTargets
            = new Dictionary<MethodBase, KeyValuePair<int, bool>>();
        private static int _budgetFrame = -1;
        private static long _budgetStart;
        private static double _loadYieldsSkipped;
        private static int _loadingOpenedFrame;
        private static float _lastLoadSeconds;

        private void InitLoadBoost()
        {
            _turboLoadEntry = _trCat.CreateEntry<bool>("TurboLoading", true, null,
                "Load in time-based chunks instead of a fixed count (far fewer loading frames)");

            int ok = 0, want = 0;

            string[] managers = {
                "Game.StudentManager", "Game.TeachersManager", "Game.JanitorsManager", "Game.NursesManager",
                "Game.CooksManager", "Game.WorkersManager", "Game.MonitorsManager", "Game.CounselorManager",
                "Game.BakersManager", "Game.BakeSaleCustomersManager", "Game.CareerDayOrganizersManager",
                "Game.LeadershipWorkshopOrganizersManager", "Game.ObjectsManager" };
            foreach (string m in managers) { want++; ok += PatchLoadBatch(m, "DeserializeInMultipleFrames", -1, false); }

            want++; ok += PatchLoadBatch("Game.PackedTextureManager", "CollectTexturesInMultipleFrames", 20, false);

            want++; ok += PatchLoadBatch("Game.StudentManager", "MoveStudentsToNextYearInMultipleFrames", 5, true);
            want++; ok += PatchLoadBatch("Game.ExamResultsHandler", "DoProcessStudentExamResults", 10, true);
            want++; ok += PatchLoadBatch("Game.GraduatePedigreeUniversitiesHandler", "DistributeStudents", 10, true);

            if (ok < want) LoggerInstance.Warning("Fast loading: " + ok + " of " + want + " loading loops patched.");
        }

        private int PatchLoadBatch(string typeName, string coroutine, int size, bool gated)
        {
            try
            {
                Type t = AccessTools.TypeByName(typeName);
                if (t == null) { LoggerInstance.Warning("Not found: " + typeName); return 0; }
                if (size < 0)
                {
                    FieldInfo c = t.GetField("LOAD_COUNT_PER_FRAME", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                               ?? t.GetField("LOAD_OBJECT_COUNT_PER_FRAME", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                    if (c == null || !c.IsLiteral) { LoggerInstance.Warning("Constant missing in " + typeName); return 0; }
                    size = Convert.ToInt32(c.GetRawConstantValue());
                }
                Type nested = null;
                foreach (Type n in t.GetNestedTypes(BindingFlags.NonPublic | BindingFlags.Public))
                    if (n.Name.StartsWith("<" + coroutine + ">")) { nested = n; break; }
                MethodInfo moveNext = nested == null ? null : AccessTools.Method(nested, "MoveNext");
                if (moveNext == null) { LoggerInstance.Warning("Not found: " + typeName + "." + coroutine); return 0; }

                _loadTargets[moveNext] = new KeyValuePair<int, bool>(size, gated);
                _loadPatchedSites = 0;
                HarmonyInstance.Patch(moveNext, null, null,
                    new HarmonyMethod(typeof(AcademiaMod), "LoadBatchTranspiler"));
                if (_loadPatchedSites != 1)
                {
                    LoggerInstance.Warning("No unique matching spot in " + typeName + "." + coroutine + ", left unchanged");
                    return 0;
                }
                return 1;
            }
            catch (Exception e)
            {
                LoggerInstance.Warning("Patch failed: " + typeName + "." + coroutine + " (" + e.Message + ")");
                return 0;
            }
        }

        private static int _loadPatchedSites;

        private static int? LdcInt(CodeInstruction ci)
        {
            OpCode op = ci.opcode;
            if (op == OpCodes.Ldc_I4 || op == OpCodes.Ldc_I4_S) return Convert.ToInt32(ci.operand);
            if (op == OpCodes.Ldc_I4_0) return 0;
            if (op == OpCodes.Ldc_I4_1) return 1;
            if (op == OpCodes.Ldc_I4_2) return 2;
            if (op == OpCodes.Ldc_I4_3) return 3;
            if (op == OpCodes.Ldc_I4_4) return 4;
            if (op == OpCodes.Ldc_I4_5) return 5;
            if (op == OpCodes.Ldc_I4_6) return 6;
            if (op == OpCodes.Ldc_I4_7) return 7;
            if (op == OpCodes.Ldc_I4_8) return 8;
            return null;
        }

        private static IEnumerable<CodeInstruction> LoadBatchTranspiler(IEnumerable<CodeInstruction> instructions, MethodBase original)
        {
            List<CodeInstruction> list = new List<CodeInstruction>(instructions);
            KeyValuePair<int, bool> target;
            if (original == null || !_loadTargets.TryGetValue(original, out target)) return list;
            MethodInfo limit = AccessTools.Method(typeof(AcademiaMod), "LoadBatchLimit");
            MethodInfo divisor = AccessTools.Method(typeof(AcademiaMod), "LoadBatchDivisor");

            // Every loop patched here has exactly one batch check ("count < N" or "i % N").
            // If the game code looks different, the constant could also be game logic, so the
            // method is left untouched instead of guessing which match is the batch counter.
            int found = 0;
            for (int i = 0; i < list.Count - 1; i++)
                if (BatchSite(list, i, target.Key) != null) found++;
            if (found != 1) return list;

            for (int i = 0; i < list.Count - 1; i++)
            {
                OpCode? next = BatchSite(list, i, target.Key);
                if (next == null) continue;
                MethodInfo helper = next.Value == OpCodes.Clt ? limit : divisor;

                list.Insert(i + 1, new CodeInstruction(target.Value ? OpCodes.Ldc_I4_1 : OpCodes.Ldc_I4_0));
                list.Insert(i + 2, new CodeInstruction(OpCodes.Call, helper));
                i += 2;
                _loadPatchedSites++;
            }
            return list;
        }

        private static OpCode? BatchSite(List<CodeInstruction> list, int i, int size)
        {
            int? v = LdcInt(list[i]);
            if (v == null || v.Value != size) return null;
            OpCode next = list[i + 1].opcode;
            if (next == OpCodes.Clt || next == OpCodes.Rem) return next;
            return null;
        }

        private static bool LoadBoostActive(bool gated)
        {
            if (_turboLoadEntry == null || !_turboLoadEntry.Value) return false;
            if (gated && (!_loadingOpen || Time.unscaledTime - _loadingOpenedAt > 600f)) return false;
            return true;
        }

        private static bool LoadBudgetLeft()
        {
            int frame = Time.frameCount;
            long now = Stopwatch.GetTimestamp();
            if (frame != _budgetFrame)
            {
                _budgetFrame = frame;
                _budgetStart = now;
                return true;
            }
            return (now - _budgetStart) * 1000.0 / Stopwatch.Frequency < LOAD_FRAME_BUDGET_MS;
        }

        private static int LoadBatchLimit(int original, bool gated)
        {
            if (!LoadBoostActive(gated) || !LoadBudgetLeft()) return original;
            _loadYieldsSkipped += 1.0 / Math.Max(1, original);
            return int.MaxValue;
        }

        private static int LoadBatchDivisor(int original, bool gated)
        {
            if (!LoadBoostActive(gated) || !LoadBudgetLeft()) return original;
            _loadYieldsSkipped += 1.0 / Math.Max(1, original);
            return int.MaxValue;
        }

        private static void LoadScreenOpenedStats()
        {
            _loadingOpenedFrame = Time.frameCount;
            _loadYieldsSkipped = 0;
        }

        private static void LoadScreenClosedStats()
        {
            if (_instance == null) return;
            float secs = Time.unscaledTime - _loadingOpenedAt;
            _lastLoadSeconds = secs;
            _loadYieldsSkipped = 0;
        }
    }
}
