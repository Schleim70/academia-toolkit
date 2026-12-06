
using System;
using System.Reflection;
using HarmonyLib;
using MelonLoader;
using UnityEngine;

namespace AcademiaMods
{
    public partial class AcademiaMod
    {
        private MelonPreferences_Category _qolCat;
        private MelonPreferences_Entry<bool> _hideWelcomeEntry;
        private Type _privacyType;
        private GameObject _welcome;
        private float _nextWelcomeCheck;

        private void InitWelcome()
        {
            _qolCat = MelonPreferences.CreateCategory("AcademiaQOL", "Academia QOL");
            _hideWelcomeEntry = _qolCat.CreateEntry<bool>("HideWelcomeMessage", true, null, "Hide the welcome popup in the main menu");
            _privacyType = AccessTools.TypeByName("Game.DataPrivacyHandler");
        }

        private void UpdateWelcome()
        {
            if (_privacyType == null || !_hideWelcomeEntry.Value || Time.unscaledTime < _nextWelcomeCheck) return;
            _nextWelcomeCheck = Time.unscaledTime + 0.25f;
            if (_welcome == null)
            {
                if (InGame()) return;
                foreach (UnityEngine.Object o in Resources.FindObjectsOfTypeAll(_privacyType))
                {
                    Component c = o as Component;
                    if (c == null) continue;
                    for (Transform t = c.transform; t != null; t = t.parent)
                        if (t.name == "WelcomeMessage") { _welcome = t.gameObject; break; }
                    if (_welcome != null) break;
                }
                if (_welcome == null) return;
            }
            if (_welcome != null && _welcome.activeSelf) _welcome.SetActive(false);
        }
    }
}
