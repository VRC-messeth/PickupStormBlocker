using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UdonSharpEditor;
using VRC.SDK3.Components;
using VRC.SDKBase;
using VRC.SDKBase.Editor.BuildPipeline;

namespace AfterDarkClub.PickupStormBlockerEditor
{
    /// <summary>
    /// Tools > Pickup Storm Blocker. One click creates the PickupStormBlocker
    /// object (if the scene has none) and binds every VRC Pickup, and
    /// optionally every VRC Object Sync, with its current position as "home".
    /// Running it again rebinds from scratch, and it runs by itself before
    /// every world build.
    /// </summary>
    public static class PickupStormBlockerSetup
    {
        const string SetupMenu = "Tools/Pickup Storm Blocker/Set up or rebind in this scene";
        const string TestMenu = "Tools/Pickup Storm Blocker/Simulate an attack (Play Mode)";

        [MenuItem(SetupMenu, false, 2000)]
        public static void SetUpFromMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
            {
                EditorUtility.DisplayDialog("Pickup Storm Blocker", "Leave Play Mode and wait for scripts to finish compiling, then try again.", "OK");
                return;
            }
            var scene = EditorSceneManager.GetActiveScene();
            var guard = FindGuards().FirstOrDefault(g => g.gameObject.scene == scene);
            if (!guard)
            {
                var go = new GameObject("PickupStormBlocker");
                Undo.RegisterCreatedObjectUndo(go, "Add Pickup Storm Blocker");
                guard = go.AddUdonSharpComponent<PickupStormBlocker>();
            }
            string summary = Bind(guard);
            Selection.activeGameObject = guard.gameObject;
            EditorUtility.DisplayDialog("Pickup Storm Blocker", summary + "\n\nSave the scene. The binding refreshes by itself on every world build.", "OK");
        }

        // ---- Sensitivity presets: three starting points, all still editable on the component

        [MenuItem("Tools/Pickup Storm Blocker/Sensitivity/Strict (few pickups, catch more)", false, 2020)]
        static void PresetStrict() { ApplyPreset("Strict", 12, 1.5f, 6f, true, 12); }

        [MenuItem("Tools/Pickup Storm Blocker/Sensitivity/Balanced (the defaults)", false, 2021)]
        static void PresetBalanced() { ApplyPreset("Balanced", 20, 2f, 5f, true, 20); }

        [MenuItem("Tools/Pickup Storm Blocker/Sensitivity/Relaxed (busy game worlds, fewer false alarms)", false, 2022)]
        static void PresetRelaxed() { ApplyPreset("Relaxed", 30, 2.5f, 4f, false, 30); }

        static void ApplyPreset(string name, int minObjects, float jumpMeters, float clusterMeters, bool pileDetection, int pileObjects)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var scene = EditorSceneManager.GetActiveScene();
            var guard = FindGuards().FirstOrDefault(g => g.gameObject.scene == scene);
            if (!guard)
            {
                EditorUtility.DisplayDialog("Pickup Storm Blocker", "This scene has no blocker yet. Run 'Set up or rebind in this scene' first.", "OK");
                return;
            }
            UdonSharpEditorUtility.CopyUdonToProxy(guard);
            Undo.RecordObject(guard, "Pickup Storm Blocker preset");
            guard.minObjects = minObjects;
            guard.jumpMeters = jumpMeters;
            guard.clusterMeters = clusterMeters;
            guard.pileDetection = pileDetection;
            guard.pileObjects = pileObjects;
            UdonSharpEditorUtility.CopyProxyToUdon(guard, ProxySerializationPolicy.RootOnly);
            EditorUtility.SetDirty(guard);
            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = guard.gameObject;
            string note = guard.objects != null && guard.objects.Length < minObjects
                ? "\n\nNOTE: this scene only has " + guard.objects.Length + " guarded objects, fewer than Min Objects. Pick a stricter preset or lower Min Objects."
                : "";
            EditorUtility.DisplayDialog("Pickup Storm Blocker",
                name + " applied:\n\nMin Objects " + minObjects + "\nJump Meters " + jumpMeters + "\nCluster Meters " + clusterMeters +
                "\nPile Detection " + (pileDetection ? "on (" + pileObjects + " objects)" : "off") + note, "OK");
        }

        public static PickupStormBlocker[] FindGuards()
        {
            return UnityEngine.Object.FindObjectsOfType<PickupStormBlocker>(true);
        }

        /// <summary>Fill the guard's aligned arrays from its scene. Returns a
        /// one-paragraph summary.</summary>
        public static string Bind(PickupStormBlocker guard)
        {
            UdonSharpEditorUtility.CopyUdonToProxy(guard);
            var scene = guard.gameObject.scene;
            var ignore = (guard.ignoreRoots ?? new Transform[0]).Where(r => r).ToArray();

            var found = new List<Transform>();
            foreach (var p in UnityEngine.Object.FindObjectsOfType<VRC_Pickup>(true))
                if (p.gameObject.scene == scene && !Ignored(p.transform, ignore)) found.Add(p.transform);
            int pickupCount = found.Count;
            if (guard.includeSyncedNonPickups)
                foreach (var s in UnityEngine.Object.FindObjectsOfType<VRCObjectSync>(true))
                    if (s.gameObject.scene == scene && !s.GetComponent<VRC_Pickup>() && !Ignored(s.transform, ignore)) found.Add(s.transform);

            var ts = found.Distinct().OrderBy(t => PathOf(t), StringComparer.Ordinal).ToArray();
            guard.objects = ts;
            guard.pickups = ts.Select(t => t.GetComponent<VRC_Pickup>()).ToArray();
            guard.syncs = ts.Select(t => t.GetComponent<VRCObjectSync>()).ToArray();
            guard.bodies = ts.Select(t => { var b = t.GetComponent<Rigidbody>(); return b && !b.isKinematic ? b : null; }).ToArray();
            guard.homeLocalPositions = ts.Select(t => t.localPosition).ToArray();
            guard.homeLocalRotations = ts.Select(t => t.localRotation).ToArray();
            UdonSharpEditorUtility.CopyProxyToUdon(guard, ProxySerializationPolicy.RootOnly);

            // A freshly added component can start as a synced behaviour; the
            // guard sends nothing.
            var backing = UdonSharpEditorUtility.GetBackingUdonBehaviour(guard);
            if (backing)
            {
                backing.SyncMethod = Networking.SyncType.None;
                EditorUtility.SetDirty(backing);
            }
            EditorUtility.SetDirty(guard);
            EditorSceneManager.MarkSceneDirty(scene);

            int localOnly = guard.syncs.Count(s => s == null);
            string summary = $"Guarding {ts.Length} objects: {pickupCount} pickups and {ts.Length - pickupCount} other synced objects. " +
                             $"{localOnly} have no VRC Object Sync (pinned locally only).";
            if (ts.Length < guard.minObjects)
                summary += $"\n\nNOTE: the scene has fewer objects than Min Objects ({guard.minObjects}), so an attack can never be confirmed. Lower Min Objects on the component.";
            Debug.Log("[PickupStormBlocker] " + summary, guard);
            return summary;
        }

        static bool Ignored(Transform t, Transform[] roots)
        {
            for (int i = 0; i < roots.Length; i++) if (t == roots[i] || t.IsChildOf(roots[i])) return true;
            return false;
        }

        static string PathOf(Transform t) { return t.parent ? PathOf(t.parent) + "/" + t.name : t.name; }

        /// <summary>Play Mode only (ClientSim): stage the attack in one click.
        /// Teleports guarded, unheld, synced objects from more than 8 m away
        /// into a ring 2.5 m around the local player, all in one frame.
        /// Expected within about 1.5 s: "ATTACK STOPPED" in the Console,
        /// everything snaps home and stays locked for Lock Seconds.</summary>
        [MenuItem(TestMenu, false, 2001)]
        public static void SimulateAttack()
        {
            if (!EditorApplication.isPlaying) return;
            // By program name: in Play Mode the proxy is not the running
            // behaviour.
            VRC.Udon.UdonBehaviour guard = null;
            foreach (var ub in UnityEngine.Object.FindObjectsOfType<VRC.Udon.UdonBehaviour>(true))
                if (ub.programSource != null && ub.programSource.name == "PickupStormBlocker") { guard = ub; break; }
            if (guard == null) { Debug.LogWarning("[PickupStormBlocker test] no running PickupStormBlocker: run the setup menu before entering Play Mode"); return; }
            if (guard.GetProgramVariable("_locked") is bool locked && locked)
            { Debug.LogWarning("[PickupStormBlocker test] already locked; wait for UNLOCKED, then try again"); return; }
            if (guard.GetProgramVariable("_armedAt") is float armedAt && Time.time < armedAt)
            { Debug.LogWarning($"[PickupStormBlocker test] still in the join warmup: try again in {Mathf.CeilToInt(armedAt - Time.time)} s"); return; }
            int need = guard.GetProgramVariable("minObjects") is int mo ? mo : 20;
            var local = Networking.LocalPlayer;
            Vector3 center = local != null && local.IsValid() ? local.GetPosition() : (Camera.main ? Camera.main.transform.position : Vector3.zero);
            var bound = guard.GetProgramVariable("objects") as Transform[];
            if (bound == null) { Debug.LogWarning("[PickupStormBlocker test] the running guard has nothing bound"); return; }
            var chosen = bound.Where(t =>
            {
                if (!t || !t.gameObject.activeInHierarchy || !t.GetComponent<VRCObjectSync>()) return false;
                var p = t.GetComponent<VRC_Pickup>();
                return (!p || !p.IsHeld) && (t.position - center).sqrMagnitude > 64f;
            }).Take(need + 10).ToArray();
            for (int i = 0; i < chosen.Length; i++)
            {
                float a = i * Mathf.PI * 2f / chosen.Length;
                chosen[i].position = center + new Vector3(Mathf.Cos(a) * 2.5f, 1f + (i % 3) * .4f, Mathf.Sin(a) * 2.5f);
            }
            Debug.Log($"[PickupStormBlocker test] threw {chosen.Length} objects into a 2.5 m ring around {center}; expect ATTACK STOPPED within about 1.5 s" +
                      (chosen.Length < need ? $" -- FEWER THAN Min Objects ({need}): the guard will not fire. Stand more than 8 m from your pickups, or lower Min Objects." : ""));
        }

        [MenuItem(TestMenu, true, 2001)]
        static bool SimulateAttackValid() { return EditorApplication.isPlaying; }
    }

    /// <summary>Rebinds every guard right before a world build, so a pickup
    /// that was added or moved since the last setup is never missed and never
    /// pinned to a stale home.</summary>
    public class PickupStormBlockerBuildHook : IVRCSDKBuildRequestedCallback
    {
        public int callbackOrder => 0;

        public bool OnBuildRequested(VRCSDKRequestedBuildType requestedBuildType)
        {
            if (requestedBuildType != VRCSDKRequestedBuildType.Scene) return true;
            foreach (var guard in PickupStormBlockerSetup.FindGuards())
            {
                try
                {
                    UdonSharpEditorUtility.CopyUdonToProxy(guard);
                    if (guard.rebindOnBuild) PickupStormBlockerSetup.Bind(guard);
                }
                catch (Exception e)
                {
                    // Never block someone's upload over this; the last manual
                    // binding still stands.
                    Debug.LogWarning("[PickupStormBlocker] could not rebind before the build: " + e.Message, guard);
                }
            }
            return true;
        }
    }
}
