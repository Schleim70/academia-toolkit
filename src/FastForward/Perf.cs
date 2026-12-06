
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Text;
using HarmonyLib;
using MelonLoader;
using UnityEngine;

namespace AcademiaMods
{
    public partial class AcademiaMod
    {
        private MelonPreferences_Entry<bool> _perfEntry;

        private void InitPerf()
        {
            _perfEntry = _cat.CreateEntry<bool>("PerfProfile", false, null, "Log how much time the main game loops take per frame (for troubleshooting)");
            if (!_perfEntry.Value) return;
            string[][] targets = {
                new[] { "GoapBrain.GoapAgentUpdateManager", "Update" }, new[] { "GoapBrain.GoapDomainManager", "Update" },
                new[] { "GoapBrain.GoapDomainManager", "SinglePass" }, new[] { "GoapBrain.GoapAgentPlanningLimiter", "Update" },
                new[] { "Game.CharacterNeedsManager", "Update" }, new[] { "Game.DayTimer", "PerformDailyProcesses" } };
            foreach (string[] t in targets)
            {
                try
                {
                    Type type = AccessTools.TypeByName(t[0]);
                    MethodInfo m = type == null ? null : AccessTools.Method(type, t[1]);
                    if (m == null) { LoggerInstance.Warning("Profiler: not found " + t[0] + "." + t[1]); continue; }
                    HarmonyInstance.Patch(m, new HarmonyMethod(typeof(AcademiaMod), "PerfPrefix"), new HarmonyMethod(typeof(AcademiaMod), "PerfPostfix"));
                    _perf[m] = new PerfStat { Name = type.Name + "." + t[1] };
                }
                catch (Exception e) { LoggerInstance.Warning("Profiler patch failed: " + e.Message); }
            }
        }

        private void UpdatePerf()
        {
            if (_perfEntry.Value) PerfFrame();
        }

        private class PerfStat { public string Name; public long Start; public double Sum, Max; public int Calls; }
        private static readonly Dictionary<MethodBase, PerfStat> _perf = new Dictionary<MethodBase, PerfStat>();
        private static int _perfFrames;
        private static float _perfSince;

        private static void PerfPrefix(MethodBase __originalMethod) { _perf[__originalMethod].Start = Stopwatch.GetTimestamp(); }
        private static void PerfPostfix(MethodBase __originalMethod)
        {
            PerfStat s = _perf[__originalMethod];
            double ms = (Stopwatch.GetTimestamp() - s.Start) * 1000.0 / Stopwatch.Frequency;
            s.Sum += ms; s.Calls++;
            if (ms > s.Max) s.Max = ms;
        }

        private void PerfFrame()
        {
            _perfFrames++;
            if (_perfSince == 0f) _perfSince = Time.unscaledTime;
            float span = Time.unscaledTime - _perfSince;
            if (span < 10f) return;
            StringBuilder sb = new StringBuilder("Perf " + Mathf.RoundToInt(CurrentScale()) + "x " + (_perfFrames / span).ToString("0") + " FPS (target " + Application.targetFrameRate + ", vsync " + QualitySettings.vSyncCount + ") |");
            foreach (PerfStat s in _perf.Values)
            {
                sb.Append(' ').Append(s.Name).Append(' ').Append((s.Sum / _perfFrames).ToString("0.00")).Append("ms (max ").Append(s.Max.ToString("0.0")).Append(')');
                s.Sum = 0; s.Max = 0; s.Calls = 0;
            }
            LoggerInstance.Msg(sb.ToString());
            _perfFrames = 0; _perfSince = Time.unscaledTime;
        }
    }
}
