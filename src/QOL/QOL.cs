using System;
using MelonLoader;
using UnityEngine;

[assembly: MelonInfo(typeof(AcademiaMods.AcademiaMod), "Academia QOL", "1.2.0", "Louis")]

namespace AcademiaMods
{
    public partial class AcademiaMod
    {
        private const string ModId = "qol";
        private const string ModTitle = "QOL";
        private const int ModOrder = 20;
        private static readonly Color ModAccent = new Color32(0x57, 0xB0, 0xFF, 0xFF);

        private void ModInit()
        {
            InitEvents();
            InitTransitions();
            InitWelcome();
            InitGraphics();
        }

        private void ModUpdate()
        {
            EnsureFunds();
            UpdateEvents();
            UpdateFastLoading();
            UpdateWelcome();
            UpdateGraphics();
        }

        private void ModGuiEvent(Event e) { }
        private static string[][] ModHotkeys() { return null; }

        private void ModWarm() { if (_problem == null) InitRepair(); }
        private void ModOff()
        {
            if (_frameApplied || _bgThrottled)
            {
                QualitySettings.vSyncCount = _gameVSync;
                Application.targetFrameRate = _gameLimit;
                _frameApplied = _bgThrottled = false;
            }
            if (!_fpsUncapped) return;
            QualitySettings.vSyncCount = _savedVSync;
            Application.targetFrameRate = _savedTargetFps;
            _fpsUncapped = false;
        }
        private void ModQuit() { }
        private string ModBadge() { return null; }

        private static string[] ModTabs()
        {
            return new string[] { T("Repair"), T("Events"), T("Loading"), T("Frame rate") };
        }

        private void ModPage(int tab)
        {
            if (tab == 1) EventsPage();
            else if (tab == 2) LoadingPage();
            else if (tab == 3) GraphicsPage();
            else RepairPage();
        }
    }
}
