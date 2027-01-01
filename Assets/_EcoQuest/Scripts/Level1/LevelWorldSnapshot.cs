using System;
using System.Collections.Generic;
using UnityEngine;

namespace EcoQuest
{
    [Serializable]
    public class BushState
    {
        public string path;
        public bool bushActive;
        public bool hiddenTrashActive;
    }

    [Serializable]
    public class CoveredTrashState
    {
        public string path;
        public bool scriptEnabled;
        public bool trashActive;
    }

    [Serializable]
    public class RailLeverState
    {
        public string path;
        public bool lowered;
    }

    [Serializable]
    public class LinkedRailState
    {
        public string path;
        public bool shifted;
    }

    [Serializable]
    public class RailMotionState
    {
        public string path;
        public Vector2 position;
        public bool lowered;
    }

    [Serializable]
    public class RailPlateState
    {
        public string path;
        public bool held;
        public float remaining;
    }

    [Serializable]
    public class RopeState
    {
        public string path;
        public Vector2 position;
        public float angle;
    }

    [Serializable]
    public class TideState
    {
        public string path;
        public float elapsed;
    }

    [Serializable]
    public class LevelWorldSnapshot
    {
        public bool valid;
        public bool lampsConnected;
        public float challengeSeconds;
        public Vector2 playerPosition;
        public Vector2 ashiPosition;
        public List<BushState> bushes = new List<BushState>();
        public List<CoveredTrashState> coveredTrash = new List<CoveredTrashState>();
        public List<RailLeverState> railLevers = new List<RailLeverState>();
        public List<LinkedRailState> linkedRails = new List<LinkedRailState>();
        public List<RailMotionState> rails = new List<RailMotionState>();
        public List<RailPlateState> plates = new List<RailPlateState>();
        public List<RopeState> ropes = new List<RopeState>();
        public List<TideState> tides = new List<TideState>();
    }

    public sealed partial class Level1Game
    {
        private string pendingWorldSnapshot;
        private bool quitSaveDone;

        // Quit / closing the game window is a normal way to leave a level. Commit the same
        // complete snapshot that Save? Yes writes, but do not load any extra scene while quitting.
        public void SaveForQuitIfNeeded()
        {
            if (quitSaveDone || complete || config == null || inventory == null) return;
            if (LoadingScreen.Busy) return;
            quitSaveDone = true;
            if (!LevelSavePrompt.HasPending)
            {
                LevelSavePrompt.Begin(gameObject.scene.name, sorted, inventory.Items,
                    CaptureCratePositions(), Achievements.WrongSortHappened, Achievements.RespawnedHappened,
                    CaptureWorldSnapshot());
            }
            LevelSavePrompt.CommitWithoutLoading();
            savePromptOpen = false;
        }

#if !UNITY_EDITOR
        private void OnApplicationQuit()
        {
            SaveForQuitIfNeeded();
        }
#endif

        static string WorldPath(Transform t)
        {
            var names = new List<string>();
            while (t != null) { names.Add(t.name); t = t.parent; }
            names.Reverse();
            return string.Join("/", names);
        }

        public string CaptureWorldSnapshot()
        {
            var snap = new LevelWorldSnapshot { valid = true };
            if (IsSnowLevel)
            {
                var circuit = FindObjectOfType<SnowLampCircuit>();
                snap.challengeSeconds = snowElapsed;
                snap.lampsConnected = circuit != null && circuit.Connected;
            }
            snap.playerPosition = Player.transform.position;
            snap.ashiPosition = ashi.transform.position;

            foreach (var b in FindObjectsOfType<SearchBush>(true))
            {
                if (b == null) continue;
                snap.bushes.Add(new BushState
                {
                    path = WorldPath(b.transform),
                    bushActive = b.gameObject.activeSelf,
                    hiddenTrashActive = b.HiddenTrash != null && b.HiddenTrash.activeSelf
                });
            }
            foreach (var c in FindObjectsOfType<CrateCoveredTrash>(true))
            {
                if (c == null) continue;
                snap.coveredTrash.Add(new CoveredTrashState
                {
                    path = WorldPath(c.transform),
                    scriptEnabled = c.enabled,
                    trashActive = c.Trash != null && c.Trash.activeSelf
                });
            }
            foreach (var l in FindObjectsOfType<RailLever>(true))
            {
                if (l == null) continue;
                snap.railLevers.Add(new RailLeverState { path = WorldPath(l.transform), lowered = l.Lowered });
            }
            foreach (var l in FindObjectsOfType<LinkedRailControls>(true))
            {
                if (l == null) continue;
                snap.linkedRails.Add(new LinkedRailState { path = WorldPath(l.transform), shifted = l.Shifted });
            }
            foreach (var r in FindObjectsOfType<RailMotion>(true))
            {
                if (r == null) continue;
                snap.rails.Add(new RailMotionState
                {
                    path = WorldPath(r.transform),
                    position = r.CurrentPosition,
                    lowered = r.Lowered
                });
            }
            foreach (var p in FindObjectsOfType<RailPressurePlate>(true))
            {
                if (p == null) continue;
                snap.plates.Add(new RailPlateState
                {
                    path = WorldPath(p.transform),
                    held = p.Held,
                    remaining = p.Remaining
                });
            }
            foreach (var r in FindObjectsOfType<RopeBalance>(true))
            {
                if (r == null) continue;
                snap.ropes.Add(new RopeState
                {
                    path = WorldPath(r.transform),
                    position = r.CurrentPosition,
                    angle = r.CurrentAngle
                });
            }
            foreach (var t in FindObjectsOfType<TidalCavern>(true))
            {
                if (t == null) continue;
                snap.tides.Add(new TideState { path = WorldPath(t.transform), elapsed = t.Elapsed });
            }
            return JsonUtility.ToJson(snap);
        }

        private void RestoreWorldSnapshot(string json)
        {
            LevelWorldSnapshot snap = null;
            if (!string.IsNullOrEmpty(json))
            {
                try { snap = JsonUtility.FromJson<LevelWorldSnapshot>(json); }
                catch (Exception e) { Debug.LogWarning("Could not read level snapshot: " + e.Message); }
            }
            if (snap == null || !snap.valid) return;
            if (IsSnowLevel)
            {
                snowElapsed = snap.challengeSeconds;
                if (snowElapsed <= 0f && snap.tides != null && snap.tides.Count > 0)
                    snowElapsed = snap.tides[0].elapsed;
            }
            if (IsSnowLevel && snap.lampsConnected) FindObjectOfType<SnowLampCircuit>()?.Connect();

            // Components must be looked up while their objects are still active; later
            // snapshots may intentionally hide a searched bush or revealed trash item.
            var bushLookup = Lookup(FindObjectsOfType<SearchBush>(true), b => WorldPath(b.transform));
            var coveredLookup = Lookup(FindObjectsOfType<CrateCoveredTrash>(true), c => WorldPath(c.transform));
            var leverLookup = Lookup(FindObjectsOfType<RailLever>(true), l => WorldPath(l.transform));
            var linkedLookup = Lookup(FindObjectsOfType<LinkedRailControls>(true), l => WorldPath(l.transform));
            var railLookup = Lookup(FindObjectsOfType<RailMotion>(true), r => WorldPath(r.transform));
            var plateLookup = Lookup(FindObjectsOfType<RailPressurePlate>(true), p => WorldPath(p.transform));
            var ropeLookup = Lookup(FindObjectsOfType<RopeBalance>(true), r => WorldPath(r.transform));
            var tideLookup = Lookup(FindObjectsOfType<TidalCavern>(true), t => WorldPath(t.transform));

            Player.ReturnTo(snap.playerPosition);
            ashi.RestorePosition(snap.ashiPosition);

            foreach (var s in snap.railLevers)
                if (s != null && leverLookup.TryGetValue(s.path, out var l)) l.RestoreState(s.lowered);
            foreach (var s in snap.linkedRails)
                if (s != null && linkedLookup.TryGetValue(s.path, out var l)) l.RestoreState(s.shifted);
            foreach (var s in snap.rails)
                if (s != null && railLookup.TryGetValue(s.path, out var r)) r.RestoreState(s.position, s.lowered);
            foreach (var s in snap.plates)
                if (s != null && plateLookup.TryGetValue(s.path, out var p)) p.RestoreState(s.held, s.remaining);
            foreach (var s in snap.ropes)
                if (s != null && ropeLookup.TryGetValue(s.path, out var r)) r.RestoreState(s.position, s.angle);
            foreach (var s in snap.tides)
                if (s != null && tideLookup.TryGetValue(s.path, out var t)) t.RestoreElapsed(s.elapsed);
            foreach (var s in snap.bushes)
            {
                if (s == null || !bushLookup.TryGetValue(s.path, out var b)) continue;
                if (b.HiddenTrash != null) b.HiddenTrash.SetActive(s.hiddenTrashActive);
                b.gameObject.SetActive(s.bushActive);
            }
            foreach (var s in snap.coveredTrash)
            {
                if (s == null || !coveredLookup.TryGetValue(s.path, out var c)) continue;
                if (c.Trash != null) c.Trash.SetActive(s.trashActive);
                c.enabled = s.scriptEnabled;
            }
        }

        static Dictionary<string, T> Lookup<T>(T[] items, Func<T, string> key)
        {
            var result = new Dictionary<string, T>();
            foreach (var item in items)
            {
                if (item == null) continue;
                string k = key(item);
                if (!result.ContainsKey(k)) result.Add(k, item);
            }
            return result;
        }
    }
}
