using System;
using UnityEngine;

namespace AcademiaMods
{
    // Adaptive "spare time" controller.
    //
    // The game does a fixed amount of AI work per frame: 400 planning steps, 200 seat
    // assignments, 1 path search at 1x. On a fast PC most of the frame is then idle while
    // characters stand in line; on a slow PC the same fixed amount is already the limit.
    //
    // This controller watches whether the game reaches its target frame rate (the monitor
    // rate with VSync, otherwise the frame limit, otherwise 60). While it does, the spare
    // factor creeps up and the extra work grows; as soon as frames get slower it drops fast.
    // On a PC that does not reach its target the factor stays at 0, so nothing changes there.
    public partial class AcademiaMod
    {
        private static float _spare;            // 0 = game defaults only, 1 = full extra work
        private static float _boostFrameAvg = 1f / 60f;
        private static float _boostTarget = 60f;
        private static float _nextTargetCheck;
        // Ceiling learned from the last slowdown, so the controller does not swing up into the
        // same limit again and again (that swinging would itself feel like stutter).
        private static float _spareCap = 1f;
        private const float SPARE_CAP_RECOVER_PER_SEC = 0.01f;

        private const float SPARE_RISE_PER_SEC = 0.25f;  // slow up: 4 s from 0 to full
        private const float SPARE_FALL_PER_SEC = 2f;     // fast down: half a second

        private static MelonLoader.MelonPreferences_Entry<bool> _smartAiEntry;

        private void UpdateBoost()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f || dt > 0.5f) return;
            _boostFrameAvg = Mathf.Lerp(_boostFrameAvg, dt, 0.1f);

            if (Time.unscaledTime >= _nextTargetCheck)
            {
                _nextTargetCheck = Time.unscaledTime + 2f;
                _boostTarget = TargetFrameRate();
            }

            bool on = _smartAiEntry == null || _smartAiEntry.Value;
            float fps = 1f / _boostFrameAvg;
            _spareCap = Mathf.Min(1f, _spareCap + SPARE_CAP_RECOVER_PER_SEC * dt);
            if (!on || !InGame()) _spare = 0f;
            else if (fps >= _boostTarget * 0.93f) _spare = Mathf.Min(_spareCap, _spare + SPARE_RISE_PER_SEC * dt);
            else
            {
                if (_spare > 0.05f) _spareCap = Mathf.Max(0f, Mathf.Min(_spareCap, _spare - 0.25f));
                _spare = Mathf.Max(0f, _spare - SPARE_FALL_PER_SEC * dt);
            }
        }

        private static float TargetFrameRate()
        {
            float target = 60f;
            if (QualitySettings.vSyncCount > 0)
            {
                int hz = Screen.currentResolution.refreshRate;
                if (hz > 0) target = (float)hz / QualitySettings.vSyncCount;
            }
            else if (Application.targetFrameRate > 0) target = Application.targetFrameRate;
            // Above 144 FPS there is no visible gain, so the rest of the frame is free for AI.
            return Mathf.Clamp(target, 30f, 144f);
        }

        // Planning steps per frame: the game's 400, up to 3 times that with spare time.
        private static int SpareGoapBudget(int baseBudget)
        {
            return baseBudget + (int)(baseBudget * 2f * _spare);
        }

        // Seat assignments per frame: the game's 200, up to 3 times that with spare time.
        private static int SpareSlotBudget(int baseBudget)
        {
            return baseBudget + (int)(baseBudget * 2f * _spare);
        }

        // The short pause after a failed plan ("ReplanWait") may be skipped only with spare time.
        private static bool SpareSkipsReplanWait()
        {
            return _spare > 0.5f;
        }

        private static string BoostStatus()
        {
            return Mathf.RoundToInt(_spare * 100f) + "%";
        }
    }
}
