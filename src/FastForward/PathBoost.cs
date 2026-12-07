using System;
using System.Reflection;
using UnityEngine;

namespace AcademiaMods
{
    // Faster pathfinding without changing a single path.
    //
    // The game queues path requests and starts only a fixed number of them per frame:
    // the thread queue (TileAStarThreadHandler.jobQueue) starts 1 / 3 / 6 searches per frame
    // at its three speeds, the ECS search (AStarExecutionSystem) handles normalExecuteCount
    // times 1 / 3 / 6 requests. When many characters ask for a path at once (bell, lunch,
    // end of day) the rest wait in line, and stand still until their turn comes.
    //
    // The thread searches run on worker threads, so starting more of them per frame costs the
    // main thread almost nothing. This starts as many as are waiting (up to a cap) while the
    // frame rate is fine, and falls back to the game's own numbers when it is not.
    // Paths are computed by the game's own code, they are only computed earlier.
    public partial class AcademiaMod
    {
        private const int PATH_BOOST_THREAD_CAP = 48;
        private const int PATH_BOOST_ECS_CAP = 8;

        private static PropertyInfo _pQueueCount;
        private static FieldInfo _fJobQueueQueue, _fEcsQuery;
        private static MethodInfo _mEcsCount;
        private static bool _pathBoostTried, _pathBoostBroken;
        private static int _pathBoostRaised;

        private static void InitPathBoost(Type handlerType, Type systemType)
        {
            if (_pathBoostTried) return;
            _pathBoostTried = true;
            try
            {
                FieldInfo jq = handlerType == null ? null : handlerType.GetField("jobQueue", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                Type qt = jq == null ? null : jq.FieldType;
                _fJobQueueQueue = qt == null ? null : qt.GetField("queue", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                _pQueueCount = _fJobQueueQueue == null ? null : _fJobQueueQueue.FieldType.GetProperty("Count");
                _fEcsQuery = systemType == null ? null : systemType.GetField("query", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                _mEcsCount = _fEcsQuery == null ? null : _fEcsQuery.FieldType.GetMethod("CalculateEntityCount", Type.EmptyTypes);
            }
            catch (Exception e)
            {
                _pathBoostBroken = true;
                MelonLoader.MelonLogger.Warning("Path boost unavailable: " + e.Message);
            }
        }

        // The game's own number of thread searches per frame for a speed.
        private static int VanillaThreadSearches(int speed)
        {
            return speed <= 1 ? 1 : speed <= 2 ? 3 : 6;
        }

        // Thread searches to start per frame: at least what the game (or the speed fix) wants,
        // more while requests are waiting and the frame rate allows it.
        private static int BoostedThreadSearches(object jobQueue, int wanted)
        {
            if (!PathBoostOn() || jobQueue == null || _pQueueCount == null) return wanted;
            try
            {
                object q = _fJobQueueQueue.GetValue(jobQueue);
                int waiting = q == null ? 0 : (int)_pQueueCount.GetValue(q, null);
                if (waiting <= wanted) return wanted;
                _pathBoostRaised++;
                int cap = wanted + (int)((PATH_BOOST_THREAD_CAP - wanted) * _spare);
                return Mathf.Min(waiting, Mathf.Max(wanted, cap));
            }
            catch { _pathBoostBroken = true; return wanted; }
        }

        // ECS search multiplier (times normalExecuteCount): raised only while requests are waiting.
        private static int BoostedEcsMultiplier(object system, int normal, int wanted)
        {
            if (!PathBoostOn() || system == null || _mEcsCount == null || normal <= 0) return wanted;
            try
            {
                object query = _fEcsQuery.GetValue(system);
                if (query == null) return wanted;
                int waiting = (int)_mEcsCount.Invoke(query, null);
                int need = (waiting + normal - 1) / normal;
                if (need <= wanted) return wanted;
                int cap = wanted + (int)((PATH_BOOST_ECS_CAP - wanted) * _spare);
                return Mathf.Min(need, Mathf.Max(wanted, cap));
            }
            catch { _pathBoostBroken = true; return wanted; }
        }

        private static bool PathBoostOn()
        {
            if (_pathBoostBroken || _pathLow) return false;
            if (_pathBoostEntry != null && !_pathBoostEntry.Value) return false;
            return _spare > 0.1f;
        }

        private static MelonLoader.MelonPreferences_Entry<bool> _pathBoostEntry;
    }
}
