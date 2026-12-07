using System;
using System.Reflection;
using HarmonyLib;
using MelonLoader;
using UnityEngine;

namespace AcademiaMods
{
    public partial class AcademiaMod
    {
        private static object _cleanSignal;
        private static MethodInfo _cleanDispatch;
        private static bool _cleanLooked;

        private static void FindCleanApi()
        {
            if (_cleanLooked) return;
            _cleanLooked = true;
            try
            {
                Type signals = AccessTools.TypeByName("Game.GameSignals");
                FieldInfo f = signals == null ? null : AccessTools.Field(signals, "REMOVE_ALL_DIRT");
                _cleanSignal = f == null ? null : f.GetValue(null);
                if (_cleanSignal != null) _cleanDispatch = AccessTools.Method(_cleanSignal.GetType(), "Dispatch", Type.EmptyTypes);
            }
            catch (Exception e) { MelonLogger.Warning("Clean: game API lookup failed: " + e.Message); }
        }

        private void CleanPage()
        {
            FindCleanApi();
            if (_cleanDispatch == null) return;
            Ui.Section(T("Cleaning"));
            Ui.BeginCard();
            if (Ui.Button(Ui.Line(40), T("Clean all dirt"), false, InGame()))
            {
                try
                {
                    _cleanDispatch.Invoke(_cleanSignal, null);
                    Toast(T("Dirt removed"), Ui.Good);
                }
                catch (Exception e) { MelonLogger.Error("Clean failed: " + e); Toast(T("Failed, see log"), Ui.Warn); }
            }
            Ui.Space(8);
            Ui.Note(T("Removes all dirt in the school at once. Free."), Ui.Dust);
            Ui.EndCard();
        }
    }
}
