using System;
using MelonLoader;
using UnityEngine;

namespace AcademiaMods
{
    // Frame rate options. The game has none of its own and may run without VSync at several
    // hundred frames per second, which costs CPU that the simulation could use and can make
    // the picture uneven. Shadows and clouds already have switches in the game's own settings.
    public partial class AcademiaMod
    {
        private static readonly int[] FrameModes = { 0, -1, 30, 60, 120, 144, -2 };
        // 0 = leave it to the game, -1 = VSync, -2 = unlimited, otherwise a frame limit
        private static MelonPreferences_Entry<int> _frameModeEntry;
        private static MelonPreferences_Entry<bool> _bgThrottleEntry;
        private static bool _frameApplied, _bgThrottled;
        private static int _gameVSync = -1, _gameLimit;
        private static float _nextFrameApply;

        private const int BACKGROUND_FPS = 15;

        private void InitGraphics()
        {
            MelonPreferences_Category cat = MelonPreferences.CreateCategory("AcademiaQOL_Graphics", "Academia QOL - Frame rate");
            _frameModeEntry = cat.CreateEntry<int>("FrameMode", 0, null,
                "0 = game default, -1 = VSync, -2 = unlimited, or a frame limit like 30, 60, 120, 144");
            _bgThrottleEntry = cat.CreateEntry<bool>("SlowInBackground", false, null,
                "Run at " + BACKGROUND_FPS + " FPS while the game window is not in front (saves CPU and power)");
        }

        private void UpdateGraphics()
        {
            if (_fpsUncapped || Time.unscaledTime < _nextFrameApply) return;  // loading screen owns the limit
            _nextFrameApply = Time.unscaledTime + 0.5f;
            if (_gameVSync < 0) { _gameVSync = QualitySettings.vSyncCount; _gameLimit = Application.targetFrameRate; }

            bool bg = _bgThrottleEntry != null && _bgThrottleEntry.Value && !Application.isFocused
                && (!InGame() || CurrentScale() <= 1.01f);  // fast-forward in the background keeps its full speed
            int mode = _frameModeEntry == null ? 0 : _frameModeEntry.Value;
            int vsync, limit;
            if (bg) { vsync = 0; limit = BACKGROUND_FPS; }
            else if (mode == -1) { vsync = 1; limit = -1; }
            else if (mode == -2) { vsync = 0; limit = -1; }
            else if (mode > 0) { vsync = 0; limit = Mathf.Clamp(mode, 15, 1000); }
            else if (_frameApplied || _bgThrottled) { vsync = _gameVSync; limit = _gameLimit; }
            else return;

            if (QualitySettings.vSyncCount != vsync) QualitySettings.vSyncCount = vsync;
            if (Application.targetFrameRate != limit) Application.targetFrameRate = limit;
            _bgThrottled = bg;
            _frameApplied = bg || mode != 0;
        }

        private static string FrameModeName(int mode)
        {
            if (mode == 0) return T("Game default");
            if (mode == -1) return "VSync";
            if (mode == -2) return T("Unlimited");
            return mode + " FPS";
        }

        private void GraphicsPage()
        {
            Ui.BeginList();
            string[] names = new string[FrameModes.Length];
            int cur = 0;
            for (int i = 0; i < FrameModes.Length; i++)
            {
                names[i] = FrameModeName(FrameModes[i]);
                if (FrameModes[i] == _frameModeEntry.Value) cur = i;
            }
            int pick = Ui.Dropdown(T("Frame rate"), T("VSync or 60 FPS runs smoothest"), names, cur);
            if (pick != cur)
            {
                _frameModeEntry.Value = FrameModes[pick];
                _frameModeEntry.Category.SaveToFile(false);
                _nextFrameApply = 0f;
            }
            SaveToggle(_bgThrottleEntry, _bgThrottleEntry.Category, T("Slow down in the background"),
                T("{0} FPS in another window, not while fast-forwarding", BACKGROUND_FPS));
            Ui.EndList();
            Ui.Note(T("Shadows and clouds can be switched off in the game's own settings."), Ui.Dust);
        }
    }
}
