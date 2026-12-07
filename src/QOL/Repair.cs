
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using MelonLoader;
using UnityEngine;

namespace AcademiaMods
{
    public partial class AcademiaMod
    {
        private void RepairPage()
        {
            int damaged = CountDamaged();
            if (damaged < 0)
            {
                if (_repairInitDone && !_repairApiOk) Ui.Note(T("Repairing doesn't work with this game version. See the MelonLoader log."), Ui.Warn);
                else Ui.Empty(T("Load a save first."));
                return;
            }
            Ui.BeginCard();
            Ui.Text(Ui.Line(54), damaged.ToString(), 44, damaged > 0 ? Ui.Warn : Ui.Good, TextAnchor.MiddleLeft, true);
            Ui.Text(Ui.Line(22), T("Broken or nearly broken"), 14, Ui.Dust, TextAnchor.MiddleLeft, false);
            Ui.Space(14);
            string label = T("Repair everything") + (damaged > 0 ? "  ·  $" + FormatMoney(_cachedCost) : "");
            if (Ui.Button(Ui.Line(44), label, true, damaged > 0)) RepairAll();
            Ui.EndCard();
        }

        private static bool _repairInitDone;
        private static bool _repairApiOk;
        private static Type _durabilityManagerType;
        private static MethodInfo _dmInstances;
        private static MethodInfo _durBrokenState;
        private static MethodInfo _durRepairCost;
        private static MethodInfo _durObjectData;
        private static MethodInfo _durView;
        private static MethodInfo _durRepair;
        private static FieldInfo _durTask;
        private static FieldInfo _durTaskManager;
        private static object _stateIntact;
        private static object _repairedSignal;
        private static MethodInfo _sigClear;
        private static MethodInfo _sigAdd;
        private static MethodInfo _sigDispatch;
        private static UnityEngine.Object _durabilityManager;

        private static void InitRepair()
        {
            if (_repairInitDone) return;
            _repairInitDone = true;
            try
            {
                _durabilityManagerType = AccessTools.TypeByName("Game.DurabilityManager");
                Type dur = AccessTools.TypeByName("Game.Durability");
                Type state = AccessTools.TypeByName("Game.DurabilityState");
                Type signals = AccessTools.TypeByName("Game.GameSignals");
                if (_durabilityManagerType == null || dur == null || state == null || signals == null)
                {
                    MelonLogger.Warning("Repair: game types not found.");
                    return;
                }
                _dmInstances = AccessTools.Method(_durabilityManagerType, "get_Instances");
                _durBrokenState = AccessTools.Method(dur, "get_BrokenState");
                _durRepairCost = AccessTools.Method(dur, "get_RepairCost");
                _durObjectData = AccessTools.Method(dur, "get_ObjectData");
                _durView = AccessTools.Method(dur, "get_DurabilityView");
                _durRepair = AccessTools.Method(dur, "Repair");
                _durTask = AccessTools.Field(dur, "task");
                _durTaskManager = AccessTools.Field(dur, "taskManager");
                FieldInfo intact = AccessTools.Field(state, "INTACT");
                _stateIntact = intact != null ? intact.GetValue(null) : null;
                FieldInfo sig = AccessTools.Field(signals, "REPAIRED_OBJECT");
                _repairedSignal = sig != null ? sig.GetValue(null) : null;
                if (_repairedSignal != null)
                {
                    Type st = _repairedSignal.GetType();
                    _sigClear = AccessTools.Method(st, "ClearParameters");
                    _sigAdd = AccessTools.Method(st, "AddParameter", new Type[] { typeof(string), typeof(object) });
                    _sigDispatch = AccessTools.Method(st, "Dispatch", Type.EmptyTypes);
                }
                _repairApiOk = _dmInstances != null && _durBrokenState != null && _durObjectData != null
                    && _durView != null && _durRepair != null && _stateIntact != null
                    && _sigClear != null && _sigAdd != null && _sigDispatch != null;
                if (!_repairApiOk) MelonLogger.Warning("Repair: game API incomplete, repair is off.");
            }
            catch (Exception e)
            {
                _repairApiOk = false;
                MelonLogger.Error("Repair setup failed: " + e);
            }
        }

        private static List<object> GetDurabilities()
        {
            List<object> list = new List<object>();
            if (_durabilityManager == null)
                _durabilityManager = UnityEngine.Object.FindObjectOfType(_durabilityManagerType);
            if (_durabilityManager == null) return list;
            IEnumerable inst = _dmInstances.Invoke(_durabilityManager, null) as IEnumerable;
            if (inst == null) return list;
            foreach (object d in inst) if (d != null) list.Add(d);
            return list;
        }

        private static bool IsIntact(object d)
        {
            object s = _durBrokenState.Invoke(d, null);
            return s == null || ReferenceEquals(s, _stateIntact) || s.Equals(_stateIntact);
        }

        private static int _cachedDamaged = -1;
        private static long _cachedCost;
        private static float _nextDamagedCount;
        private static List<object> _scanList;
        private static int _scanPos, _scanCount, _scanFrame = -1;
        private static long _scanCost;

        private static int CountDamaged()
        {
            InitRepair();
            if (!_repairApiOk || !InGame()) return -1;
            if (_scanList == null)
            {
                if (Time.unscaledTime < _nextDamagedCount) return _cachedDamaged;
                try { _scanList = GetDurabilities(); }
                catch { _nextDamagedCount = Time.unscaledTime + 2f; return _cachedDamaged; }
                _scanPos = 0;
                _scanCount = 0;
                _scanCost = 0;
            }
            if (_scanFrame == Time.frameCount) return _cachedDamaged < 0 ? 0 : _cachedDamaged;
            _scanFrame = Time.frameCount;
            long end = System.Diagnostics.Stopwatch.GetTimestamp() + System.Diagnostics.Stopwatch.Frequency * 2 / 1000;
            try
            {
                while (_scanPos < _scanList.Count)
                {
                    object d = _scanList[_scanPos++];
                    if (IsIntact(d)) continue;
                    _scanCount++;
                    if (_durRepairCost != null) _scanCost += (int)_durRepairCost.Invoke(d, null);
                    if ((_scanPos & 15) == 0 && System.Diagnostics.Stopwatch.GetTimestamp() > end) return _cachedDamaged < 0 ? 0 : _cachedDamaged;
                }
                _cachedDamaged = _scanCount;
                _cachedCost = _scanCost;
            }
            catch { _cachedDamaged = -1; }
            _scanList = null;
            _nextDamagedCount = Time.unscaledTime + 2f;
            return _cachedDamaged;
        }

        // Same steps as the game's Durability.RemoveTask (release the worker, drop the job), but
        // without its Repair() call, which would skip the bookkeeping of the REPAIRED_OBJECT signal.
        // Returns false if the job could not be removed; the object is then left for a worker.
        private static bool RemoveRepairTask(object d)
        {
            if (_durTask == null) return true;
            object task = _durTask.GetValue(d);
            if (task == null) return true;
            try
            {
                MethodInfo getDoer = AccessTools.Method(task.GetType(), "get_Doer");
                object doer = getDoer != null ? getDoer.Invoke(task, null) : null;

                bool alive = doer != null && (!(doer is UnityEngine.Object) || (UnityEngine.Object)doer);
                if (alive)
                {
                    MethodInfo release = AccessTools.Method(doer.GetType(), "ReleaseTask");
                    if (release != null && release.GetParameters().Length == 0) release.Invoke(doer, null);
                }
                object tm = _durTaskManager != null ? _durTaskManager.GetValue(d) : null;
                if (tm != null)
                {
                    MethodInfo remove = AccessTools.Method(tm.GetType(), "RemoveTask", new Type[] { task.GetType() });
                    if (remove == null)
                        foreach (MethodInfo mi in tm.GetType().GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
                            if (mi.Name == "RemoveTask" && mi.GetParameters().Length == 1
                                && mi.GetParameters()[0].ParameterType.IsAssignableFrom(task.GetType())) { remove = mi; break; }
                    if (remove == null) { MelonLogger.Warning("Repair: RemoveTask not found, object skipped."); return false; }
                    remove.Invoke(tm, new object[] { task });
                }
            }
            catch (Exception e)
            {
                MelonLogger.Warning("Repair: could not remove a repair job: " + (e.InnerException ?? e).Message);
                return false;
            }
            _durTask.SetValue(d, null);
            return true;
        }

        private void RepairAll()
        {
            InitRepair();
            if (!_repairApiOk) { Toast(T("Repair unavailable, see log"), Ui.Dust); return; }
            if (!InGame()) { Toast(T("Load a save first"), Ui.Dust); return; }

            int funds = GetFunds();
            int repaired = 0, skippedMoney = 0, failed = 0;
            long cost = 0, unbooked = 0;

            List<object> all;
            try { all = GetDurabilities(); }
            catch (Exception e) { MelonLogger.Error("Repair: could not read objects: " + e); Toast(T("Repair failed"), Ui.Dust); return; }

            foreach (object d in all)
            {
                try
                {
                    if (IsIntact(d)) continue;
                    int c = _durRepairCost != null ? (int)_durRepairCost.Invoke(d, null) : 0;
                    if (funds != NoFunds && c > 0 && funds < c) { skippedMoney++; continue; }

                    if (!RemoveRepairTask(d)) { failed++; continue; }
                    object view = _durView.Invoke(d, null);
                    if (view as UnityEngine.Object)
                    {
                        object od = _durObjectData.Invoke(d, null);
                        _sigClear.Invoke(_repairedSignal, null);
                        _sigAdd.Invoke(_repairedSignal, new object[] { "RepairedData", od });
                        _sigDispatch.Invoke(_repairedSignal, null);
                        cost += c;
                        if (funds != NoFunds) funds -= c;
                    }
                    else
                    {
                        _durRepair.Invoke(d, null);
                        cost += c;
                        unbooked += c;
                        if (funds != NoFunds) funds -= c;
                    }
                    repaired++;
                }
                catch (Exception e)
                {
                    failed++;
                    if (failed <= 3) MelonLogger.Warning("Repair: object failed: " + e.Message);
                }
            }
            if (unbooked > 0)
            {
                int now = GetFunds();
                if (now != NoFunds) SetFunds((int)Math.Max(int.MinValue + 1L, now - unbooked));
            }
            _nextDamagedCount = 0f;

            string msg;
            if (repaired == 0 && skippedMoney == 0 && failed == 0) msg = T("Nothing is broken");
            else
            {
                msg = T("{0} repaired", repaired);
                if (repaired > 0) msg += " ($" + FormatMoney(cost) + ")";
                if (skippedMoney > 0) msg += ", " + T("{0} too expensive", skippedMoney);
                if (failed > 0) msg += ", " + T("{0} failed", failed);
            }
            Toast(msg, repaired > 0 ? Ui.Good : Ui.Dust);
        }
    }
}
