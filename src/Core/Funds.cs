
using System;
using System.Reflection;
using HarmonyLib;
using MelonLoader;
using UnityEngine;

namespace AcademiaMods
{
    public partial class AcademiaMod
    {
        private const int NoFunds = int.MinValue;
        private const int MaxFunds = 1000000000;

        private static object _getFundsQuery, _setFundsSignal;
        private static MethodInfo _getFundsExecute, _setFundsDispatch;
        private static bool _fundsApiOk;

        private static bool _fundsInitDone;

        private void EnsureFunds()
        {
            if (_fundsInitDone) return;
            _fundsInitDone = true;
            Type queries = AccessTools.TypeByName("Game.GameQueries");
            Type signals = AccessTools.TypeByName("Game.GameSignals");
            FieldInfo q = queries == null ? null : AccessTools.Field(queries, "GET_FUNDS");
            FieldInfo s = signals == null ? null : AccessTools.Field(signals, "SET_FUNDS");
            _getFundsQuery = q == null ? null : q.GetValue(null);
            _setFundsSignal = s == null ? null : s.GetValue(null);
            if (_getFundsQuery != null) _getFundsExecute = AccessTools.Method(_getFundsQuery.GetType(), "Execute", Type.EmptyTypes);
            if (_setFundsSignal != null) _setFundsDispatch = AccessTools.Method(_setFundsSignal.GetType(), "Dispatch", new Type[] { typeof(int) });
            _fundsApiOk = _getFundsExecute != null && _setFundsDispatch != null;
            if (!_fundsApiOk) LoggerInstance.Warning("Money API not found. Money cannot be changed.");
        }

        private static int GetFunds()
        {
            if (!_fundsApiOk || !InGame()) return NoFunds;
            try { return (int)_getFundsExecute.Invoke(_getFundsQuery, null); }
            catch { return NoFunds; }
        }

        private static bool SetFunds(int amount)
        {
            if (!_fundsApiOk || !InGame()) return false;
            try
            {
                _setFundsDispatch.Invoke(_setFundsSignal, new object[] { Mathf.Clamp(amount, -MaxFunds, MaxFunds) });
                return true;
            }
            catch (Exception e)
            {
                MelonLogger.Error("Setting money failed: " + e);
                return false;
            }
        }

        private static string FormatMoney(long v)
        {
            return v.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture).Replace(",", ThousandsSeparator());
        }
    }
}
