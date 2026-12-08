// A frame loop around one guard: builds the objects, owns the clock and
// calls Update and PostLateUpdate in Unity's order.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AfterDarkClub;
using UnityEngine;
using VRC.SDK3.Components;
using VRC.SDKBase;
using VRC.Udon;

namespace GuardTests
{
    public sealed class Sim
    {
        public const float Dt = 0.02f;              // 50 frames a second
        public readonly PickupStormBlocker Guard;
        public readonly GameObject[] Objects;
        public readonly VRC_Pickup[] Pickups;
        public readonly VRCObjectSync[] Syncs;
        public readonly Transform Root;
        public readonly UdonBehaviour Listener;
        public readonly Dictionary<int, VRCPlayerApi> Players = new Dictionary<int, VRCPlayerApi>();
        /// <summary>Runs at the start of every frame, before the guard's
        /// Update: network writes and player actions go here.</summary>
        public Action BeforeUpdate;

        private static readonly BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        private readonly MethodInfo _update, _start;

        /// <param name="count">number of guarded objects, homes on a 3 m
        /// grid so none start clustered</param>
        /// <param name="playerIds">first id is the local player</param>
        public Sim(int count, int[] playerIds, Action<PickupStormBlocker> configure = null,
                   Vector3? rootPosition = null, float rootYaw = 0f)
        {
            Networking.Reset();
            UnityEngine.Debug.Lines.Clear();
            UnityEngine.Random.Fixed = 0f;
            Time.time = 1f;

            foreach (int id in playerIds)
            {
                var p = new VRCPlayerApi { playerId = id, displayName = "player" + id, position = new Vector3(0, 0, -20 - id) };
                Players[id] = p;
                Networking.Players.Add(p);
            }
            Networking.LocalPlayer = Players[playerIds[0]];
            Networking.DefaultOwner = Players[playerIds.Min()];

            var rootGo = new GameObject("Root");
            Root = rootGo.transform;
            Root.localPosition = rootPosition ?? Vector3.zero;
            Root.localRotation = Quaternion.AngleAxisY(rootYaw);

            Objects = new GameObject[count];
            Pickups = new VRC_Pickup[count];
            Syncs = new VRCObjectSync[count];
            var transforms = new Transform[count];
            var bodies = new Rigidbody[count];
            var homes = new Vector3[count];
            var rots = new Quaternion[count];
            int side = (int)Math.Ceiling(Math.Sqrt(count));
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("obj" + i);
                go.transform.parent = Root;
                Vector3 home = new Vector3((i % side) * 3f, 1f, (i / side) * 3f);
                go.transform.localPosition = home;
                Objects[i] = go;
                transforms[i] = go.transform;
                Pickups[i] = new VRC_Pickup { gameObject = go };
                Syncs[i] = new VRCObjectSync { gameObject = go, spawnLocalPosition = home };
                homes[i] = home;
                rots[i] = Quaternion.identity;
            }

            var guardGo = new GameObject("Guard");
            Guard = new PickupStormBlocker { gameObject = guardGo };
            var listenerGo = new GameObject("Listener");
            Listener = new UdonBehaviour { gameObject = listenerGo };
            Guard.objects = transforms;
            Guard.pickups = Pickups;
            Guard.syncs = Syncs;
            Guard.bodies = bodies;
            Guard.homeLocalPositions = homes;
            Guard.homeLocalRotations = rots;
            Guard.listeners = new[] { Listener };
            Guard.warmupSeconds = 0f;
            Guard.sensitivityJitter = 0f;
            Guard.logToConsole = true;
            configure?.Invoke(Guard);

            _update = typeof(PickupStormBlocker).GetMethod("Update", Any);
            _start = typeof(PickupStormBlocker).GetMethod("Start", Any);
            _start.Invoke(Guard, null);
        }

        public void Frame()
        {
            Time.time += Dt;
            BeforeUpdate?.Invoke();
            _update.Invoke(Guard, null);
            Guard.PostLateUpdate();
        }

        public void Run(float seconds)
        {
            int frames = (int)Math.Round(seconds / Dt);
            for (int f = 0; f < frames; f++) Frame();
        }

        public int StormEvents => Listener.Events.Count(e => e == Guard.stormEvent);

        public T Field<T>(string name) => (T)typeof(PickupStormBlocker).GetField(name, Any).GetValue(Guard);

        public int[] SuspectIds()
        {
            int count = Field<int>("_suspectCount");
            return Field<int[]>("_suspectIds").Take(count).ToArray();
        }

        public Vector3 HomeWorld(int i) => Root.TransformPoint(Guard.homeLocalPositions[i]);

        public void Own(int playerId, int i) => Networking.Owners[Objects[i]] = Players[playerId];

        public int OwnerId(int i) => Networking.GetOwner(Objects[i]).playerId;

        public int CallCount(string call, int i) => Networking.Calls.Count(c => c == call + " obj" + i || c.StartsWith(call + " obj" + i + " "));

        /// <summary>How many unexpired jump records the guard holds for
        /// object i.</summary>
        public int JumpRecords(int i)
        {
            int filled = Field<int>("_jumpFilled");
            int write = Field<int>("_jumpWrite");
            int[] idx = Field<int[]>("_jumpIdx");
            int n = 0;
            for (int k = 0; k < filled; k++) if (idx[(write - 1 - k + 512) % 512] == i) n++;
            return n;
        }
    }

    /// <summary>An item mover: owns a set of objects and keeps writing them
    /// into a flickering cluster around a point, every frame, for as long as
    /// it owns them.</summary>
    public sealed class Mover
    {
        private readonly Sim _sim;
        private readonly int _player;
        private readonly int[] _objects;
        private readonly Vector3 _center;
        private readonly System.Random _rng;
        public bool Active;

        public Mover(Sim sim, int player, IEnumerable<int> objects, Vector3 center, int seed)
        {
            _sim = sim; _player = player; _objects = objects.ToArray(); _center = center;
            _rng = new System.Random(seed);
        }

        public void Start()
        {
            foreach (int i in _objects) _sim.Own(_player, i);
            Active = true;
        }

        public void Tick()
        {
            if (!Active) return;
            foreach (int i in _objects)
            {
                if (_sim.OwnerId(i) != _player) continue;   // taken back: it can no longer write it
                Vector3 jitter = new Vector3((float)_rng.NextDouble() - .5f, (float)_rng.NextDouble() - .5f, (float)_rng.NextDouble() - .5f);
                _sim.Objects[i].transform.position = _center + jitter * 0.8f;
            }
        }
    }
}
