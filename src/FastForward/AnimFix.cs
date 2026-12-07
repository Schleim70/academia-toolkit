using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace AcademiaMods
{
    public partial class AcademiaMod
    {
        private static float _curScale = 1f;
        private static int _animsSpedUp;

        private void InitAnimFix()
        {
            try
            {
                Type ha = AccessTools.TypeByName("Game.HandsAnimator");
                MethodInfo play = ha == null ? null : AccessTools.Method(ha, "Play");
                if (play == null || AccessTools.Field(ha, "cachedAnimation") == null)
                {
                    LoggerInstance.Warning("Animation fix unavailable (game code differs).");
                    return;
                }
                HarmonyInstance.Patch(play, null, new HarmonyMethod(typeof(AcademiaMod), "HandsPlayPostfix"));
            }
            catch (Exception e) { LoggerInstance.Warning("Animation fix failed: " + e.Message); }
        }

        private static void HandsPlayPostfix(Animation ___cachedAnimation)
        {
            try
            {
                if (___cachedAnimation == null) return;
                float speed = HighSpeedFixesLive() ? Mathf.Max(1f, _curScale) : 1f;
                foreach (AnimationState st in ___cachedAnimation)
                    if (st != null && st.speed != speed) st.speed = speed;
                if (speed > 1f) _animsSpedUp++;
            }
            catch { }
        }
    }
}
