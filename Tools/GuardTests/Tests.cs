// Regression tests for the guard, run as a console program:
//   dotnet run --project Tools/GuardTests
// Exit code 0 when every test passes.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using VRC.SDKBase;

namespace GuardTests
{
    public static class Program
    {
        private static int _failed, _passed;
        private static string _current;

        public static int Main(string[] args)
        {
            var tests = new (string name, Action body)[]
            {
                ("one incident gives one report, keeps the suspect, and does not extend the lock", OneIncidentOneReport),
                ("a second player's attack during a suspect-only lock is still caught", SecondIncidentDuringLock),
                ("a queued pickup grabbed by a third player stays with them", QueuedPickupKeptByNewHolder),
                ("a full lock still resets a displaced object whose owner changed", FullLockStillResetsEverything),
                ("two unrelated short piles do not add up to a lock", UnrelatedPilesDoNotTrigger),
                ("one persistent pile that drifts and swaps members still locks", PersistentPileTriggers),
                ("full unlock rebases a displaced object on its home", FullUnlockRebasesOnHome),
                ("suspect-only unlock: pinned objects rebase on home, free ones keep their place", SuspectOnlyUnlockBaselines),
            };
            string filter = args.Length > 0 ? args[0] : null;
            foreach (var (name, body) in tests)
            {
                if (filter != null && !name.Contains(filter)) continue;
                _current = name;
                int before = _failed;
                try { body(); }
                catch (CheckFailed e) { Fail(e.Message); }
                catch (Exception e) { Fail("threw " + (e.InnerException ?? e)); }
                if (_failed == before) { _passed++; Console.WriteLine("PASS  " + name); }
            }
            Console.WriteLine();
            Console.WriteLine(_passed + " passed, " + _failed + " failed");
            return _failed == 0 ? 0 : 1;
        }

        private static void Fail(string message)
        {
            _failed++;
            Console.WriteLine("FAIL  " + _current + "\n      " + message);
        }

        private static void Check(bool ok, string message)
        {
            if (!ok) throw new CheckFailed(message);
        }

        private sealed class CheckFailed : Exception
        {
            public CheckFailed(string m) : base(m) { }
            public override string ToString() => Message;
        }

        private static void Near(Vector3 a, Vector3 b, string what)
        {
            Check((a - b).magnitude < 1e-3f, what + ": expected " + b + ", got " + a);
        }

        // Player 1 is local and the lowest id, so it is the resetter.
        // Player 2 is the item mover. Player 3 is an honest bystander.
        private static Sim SuspectOnlySim(int sweepPerFrame = 8)
        {
            return new Sim(80, new[] { 1, 2, 3 }, g =>
            {
                g.lockSuspectOnly = true;
                g.pileDetection = false;
                g.sweepPerFrame = sweepPerFrame;
            });
        }

        // ---- 1. Evidence is consumed by the report that used it ----

        private static void OneIncidentOneReport()
        {
            var sim = SuspectOnlySim();
            sim.Run(1f);
            var mover = new Mover(sim, 2, Enumerable.Range(0, 25), new Vector3(60, 1, 60), 1);
            sim.BeforeUpdate = mover.Tick;
            mover.Start();

            float lockUntil = -1f;
            for (int f = 0; f < 150; f++)          // 3 seconds
            {
                sim.Frame();
                if (lockUntil < 0f && sim.Guard.IsLocked()) lockUntil = sim.Field<float>("_lockUntil");
            }
            Check(lockUntil > 0f, "the attack was never detected");
            Check(sim.StormEvents == 1, "expected 1 storm event, got " + sim.StormEvents);
            Check(sim.Guard.lastSuspectId == 2, "expected suspect 2, got " + sim.Guard.lastSuspectId);
            var suspects = sim.SuspectIds();
            Check(suspects.Length == 1 && suspects[0] == 2, "suspect list should be [2], is [" + string.Join(",", suspects) + "]");
            Check(sim.Field<float>("_lockUntil") == lockUntil, "the lock timer was extended from " + lockUntil + " to " + sim.Field<float>("_lockUntil"));
        }

        private static void SecondIncidentDuringLock()
        {
            var sim = SuspectOnlySim();
            sim.Run(1f);
            var first = new Mover(sim, 2, Enumerable.Range(0, 25), new Vector3(60, 1, 60), 1);
            var second = new Mover(sim, 3, Enumerable.Range(40, 25), new Vector3(-60, 1, -60), 2);
            sim.BeforeUpdate = () => { first.Tick(); second.Tick(); };
            first.Start();
            sim.Run(2f);
            Check(sim.StormEvents == 1, "first incident: expected 1 storm event, got " + sim.StormEvents);
            Check(sim.Guard.IsSuspectOnlyLock(), "first incident should hold a suspect-only lock");

            second.Start();
            sim.Run(2f);
            Check(sim.StormEvents == 2, "expected 2 storm events after the second attack, got " + sim.StormEvents);
            Check(sim.Guard.lastSuspectId == 3, "second report should name player 3, named " + sim.Guard.lastSuspectId);
            var suspects = sim.SuspectIds().OrderBy(x => x).ToArray();
            Check(suspects.SequenceEqual(new[] { 2, 3 }), "suspects should be [2,3], are [" + string.Join(",", suspects) + "]");
        }

        // ---- 2. The sweep rechecks each object before taking it ----

        private static void QueuedPickupKeptByNewHolder()
        {
            var sim = SuspectOnlySim(sweepPerFrame: 1);
            sim.Run(1f);
            var attacked = Enumerable.Range(0, 25).ToArray();
            var mover = new Mover(sim, 2, attacked, new Vector3(60, 1, 60), 1);
            const int grabbed = 24;                 // swept last
            bool stolen = false;
            sim.BeforeUpdate = () =>
            {
                mover.Tick();
                if (!stolen && sim.Guard.IsLocked())
                {
                    // Player 3 picks it up before the resetter gets to it.
                    stolen = true;
                    sim.Own(3, grabbed);
                    sim.Pickups[grabbed].currentPlayer = sim.Players[3];
                    sim.Objects[grabbed].transform.position = new Vector3(0, 1.2f, -23);
                }
            };
            mover.Start();
            sim.Run(3f);

            Check(stolen, "the attack was never detected");
            Check(sim.CallCount("SetOwner", grabbed) == 0, "the resetter took ownership of the held pickup");
            Check(sim.CallCount("Respawn", grabbed) == 0, "the resetter respawned the held pickup");
            Check(sim.OwnerId(grabbed) == 3, "player 3 should still own it, owner is " + sim.OwnerId(grabbed));
            Check(sim.Pickups[grabbed].IsHeld && sim.Pickups[grabbed].currentPlayer.playerId == 3, "player 3 should still hold it");
            foreach (int i in attacked.Where(i => i != grabbed))
            {
                Check(sim.CallCount("SetOwner", i) == 1, "obj" + i + ": expected 1 SetOwner, got " + sim.CallCount("SetOwner", i));
                Check(sim.CallCount("Respawn", i) == 1, "obj" + i + ": expected 1 Respawn, got " + sim.CallCount("Respawn", i));
                Check(sim.OwnerId(i) == 1, "obj" + i + " should belong to the resetter");
            }
        }

        private static void FullLockStillResetsEverything()
        {
            var sim = new Sim(80, new[] { 1, 2, 3 }, g =>
            {
                g.lockSuspectOnly = false;
                g.pileDetection = false;
                g.sweepPerFrame = 1;
            });
            sim.Run(1f);
            var attacked = Enumerable.Range(0, 25).ToArray();
            var mover = new Mover(sim, 2, attacked, new Vector3(60, 1, 60), 1);
            const int grabbed = 24;
            bool stolen = false;
            sim.BeforeUpdate = () =>
            {
                mover.Tick();
                if (!stolen && sim.Guard.IsLocked())
                {
                    stolen = true;
                    sim.Own(3, grabbed);
                    sim.Objects[grabbed].transform.position = new Vector3(0, 1.2f, -23);
                }
            };
            mover.Start();
            sim.Run(3f);
            Check(stolen, "the attack was never detected");
            foreach (int i in attacked)
            {
                Check(sim.CallCount("SetOwner", i) == 1, "obj" + i + ": expected 1 SetOwner, got " + sim.CallCount("SetOwner", i));
                Check(sim.CallCount("Respawn", i) == 1, "obj" + i + ": expected 1 Respawn, got " + sim.CallCount("Respawn", i));
            }
        }

        // ---- 3. Only one continuing pile builds up the pile timer ----

        private static Sim PileSim()
        {
            return new Sim(80, new[] { 1, 2 }, g =>
            {
                g.pileDetection = true;
                g.pileObjects = 20;
                g.pileSeconds = 3f;
                g.minObjects = 100000;              // jump detection off for these tests
            });
        }

        private static void PlacePile(Sim sim, IEnumerable<int> members, Vector3 center)
        {
            int k = 0;
            foreach (int i in members)
            {
                // Stacked inside each other: within 10 cm of the middle.
                float a = k++ * 0.7f;
                sim.Objects[i].transform.position = center + new Vector3((float)Math.Cos(a) * .05f, 0, (float)Math.Sin(a) * .05f);
            }
        }

        private static void SendHome(Sim sim, IEnumerable<int> members)
        {
            foreach (int i in members) sim.Objects[i].transform.position = sim.HomeWorld(i);
        }

        private static void UnrelatedPilesDoNotTrigger()
        {
            var sim = PileSim();
            sim.Run(0.5f);
            var bar = Enumerable.Range(0, 22).ToArray();
            var stage = Enumerable.Range(40, 22).ToArray();
            foreach (int i in bar.Concat(stage)) sim.Own(2, i);

            // About two pile checks by the bar, then about two by the stage.
            PlacePile(sim, bar, new Vector3(-40, 1, 5));
            sim.Run(2f);
            SendHome(sim, bar);
            PlacePile(sim, stage, new Vector3(40, 1, 50));
            sim.Run(2f);
            SendHome(sim, stage);
            sim.Run(3f);
            Check(sim.StormEvents == 0, "two short unrelated piles triggered " + sim.StormEvents + " storm event(s)");
            Check(!sim.Guard.IsLocked(), "the guard is locked");
        }

        private static void PersistentPileTriggers()
        {
            var sim = PileSim();
            sim.Run(0.5f);
            var members = Enumerable.Range(0, 22).ToList();
            foreach (int i in Enumerable.Range(0, 30)) sim.Own(2, i);
            Vector3 center = new Vector3(-40, 1, 5);
            float t = 0f;
            bool swapped = false;
            sim.BeforeUpdate = () =>
            {
                t += Sim.Dt;
                if (!swapped && t > 2.5f)
                {
                    // Two objects leave, two others join.
                    swapped = true;
                    SendHome(sim, new[] { members[0], members[1] });
                    members.RemoveRange(0, 2);
                    members.Add(25); members.Add(26);
                }
                // The pile drifts 0.3 m a second.
                if (!sim.Guard.IsLocked()) PlacePile(sim, members, center + new Vector3(0.3f * t, 0, 0));
            };
            sim.Run(6f);
            Check(sim.StormEvents == 1, "a persistent pile should lock once, got " + sim.StormEvents + " storm event(s)");
            Check(sim.Guard.lastReason == "pile", "expected reason pile, got " + sim.Guard.lastReason);
        }

        // ---- 4. Unlock rebases pinned objects on their home ----

        private static void FullUnlockRebasesOnHome()
        {
            // A rotated, offset parent: the home must be read through it.
            var sim = new Sim(80, new[] { 1, 2 }, g =>
            {
                g.lockSeconds = 1f;
                g.pileDetection = false;
            }, rootPosition: new Vector3(100, 0, 20), rootYaw: 90f);
            sim.Run(1f);
            sim.Guard._LockNow();
            Check(sim.Guard.IsLocked(), "manual lock did not lock");
            const int moved = 5;
            Vector3 displaced = new Vector3(150, 1, 150);
            bool unlockedThisFrame = false;
            sim.BeforeUpdate = () =>
            {
                // Physics or object sync moves it earlier in the frame that
                // unlocks, after last frame's pin.
                if (sim.Guard.IsLocked() && Time.time >= sim.Field<float>("_lockUntil"))
                {
                    sim.Objects[moved].transform.position = displaced;
                    unlockedThisFrame = true;
                }
            };
            while (!unlockedThisFrame) sim.Frame();
            Check(!sim.Guard.IsLocked(), "the lock should have lifted");
            Vector3[] basePos = sim.Field<Vector3[]>("_basePos");
            Near(basePos[moved], sim.HomeWorld(moved), "baseline of the displaced object");
            Near(basePos[6], sim.HomeWorld(6), "baseline of an object at home");

            sim.BeforeUpdate = null;
            sim.Run(0.2f);
            Check(sim.JumpRecords(moved) > 0, "the displacement after unlock was not recorded as a jump");
            Check(sim.JumpRecords(6) == 0, "an object resting at home was recorded as a jump");
        }

        private static void SuspectOnlyUnlockBaselines()
        {
            // Local is player 3, not the resetter (player 1, remote, never
            // sweeps here), so the mover's objects stay pinned until the end.
            var sim = new Sim(80, new[] { 3, 1, 2 }, g =>
            {
                g.lockSuspectOnly = true;
                g.lockSeconds = 1.5f;
                g.pileDetection = false;
            }, rootPosition: new Vector3(-30, 0, 10), rootYaw: 30f);
            const int onTable = 60;                 // a player put it on a table
            Vector3 table = sim.HomeWorld(onTable) + new Vector3(5, 0, 0);
            sim.Own(3, onTable);
            sim.Objects[onTable].transform.position = table;
            sim.Run(1f);

            var attacked = Enumerable.Range(0, 25).ToArray();
            var mover = new Mover(sim, 2, attacked, new Vector3(60, 1, 60), 1);
            bool unlockedThisFrame = false;
            sim.BeforeUpdate = () =>
            {
                mover.Tick();
                if (sim.Guard.IsLocked() && Time.time >= sim.Field<float>("_lockUntil")) unlockedThisFrame = true;
            };
            mover.Start();
            for (int f = 0; f < 500 && !unlockedThisFrame; f++) sim.Frame();
            Check(unlockedThisFrame, "the suspect-only lock never started or never ended");
            Check(sim.StormEvents >= 1 && sim.Field<int>("_suspectCount") == 0, "the lock should have lifted");

            Vector3[] basePos = sim.Field<Vector3[]>("_basePos");
            foreach (int i in attacked)
                Near(basePos[i], sim.HomeWorld(i), "baseline of pinned obj" + i);
            Near(basePos[onTable], table, "baseline of the free object on the table");

            sim.BeforeUpdate = null;
            sim.Run(0.2f);
            Check(sim.JumpRecords(onTable) == 0, "the free object on the table was recorded as a jump");
        }
    }
}
