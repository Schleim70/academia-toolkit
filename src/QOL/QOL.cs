
using System;
using MelonLoader;
using UnityEngine;

[assembly: MelonInfo(typeof(AcademiaMods.AcademiaMod), "Academia QOL", "1.1.0", "Louis")]

namespace AcademiaMods
{
    public partial class AcademiaMod
    {
        private const string ModId = "qol";
        private const string ModTitle = "QOL";
        private const int ModOrder = 20;
        private static readonly Color ModAccent = new Color32(0x2E, 0x8F, 0xE0, 0xFF);

        private void ModInit()
        {
            InitEvents();
            InitTransitions();
            InitWelcome();
        }

        private void ModUpdate()
        {
            EnsureFunds();
            UpdateEvents();
            UpdateFastLoading();
            UpdateWelcome();
        }

        private void ModGuiEvent(Event e) { }
        private static string[][] ModHotkeys() { return null; }

        private void ModWarm() { if (_problem == null) InitRepair(); }
        private void ModOff() { }
        private void ModQuit() { }
        private string ModBadge() { return null; }

        private void ModPage()
        {
            Ui.Section(Ic.Repair, T("Repair"));
            RepairPage();
            Ui.Section(Ic.Events, T("Events"));
            EventsPage();
            Ui.Section(Ic.Loading, T("Loading and menus"));
            LoadingPage();
            Ui.BeginCard();
            SaveToggle(_hideWelcomeEntry, _qolCat, T("Hide the welcome message"), T("The popup in the main menu"));
            Ui.EndCard();
        }
    }
}
