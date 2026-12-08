using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

namespace AfterDarkClub.Demo
{
    /// <summary>
    /// DEMO ONLY, for the example scene: a button that switches the guard
    /// between its two lock modes for everyone in the instance. "Everything":
    /// every pickup is pinned and nobody can grab anything. "Suspect only":
    /// only the suspect's objects are pinned and everyone else keeps playing.
    /// In a real world this is a checkbox on the blocker (Lock Suspect Only),
    /// not a button.
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class StormDemoLockModeToggle : UdonSharpBehaviour
    {
        public PickupStormBlocker blocker;
        public GameObject[] showWhenEverything;
        public GameObject[] showWhenSuspectOnly;

        [UdonSynced] private bool _suspectOnly;

        private void Start() { _Apply(); }

        public override void Interact()
        {
            VRCPlayerApi local = Networking.LocalPlayer;
            if (!Utilities.IsValid(local)) return;
            if (!Networking.IsOwner(gameObject)) Networking.SetOwner(local, gameObject);
            _suspectOnly = !_suspectOnly;
            RequestSerialization();
            _Apply();
        }

        public override void OnDeserialization() { _Apply(); }

        private void _Apply()
        {
            if (blocker != null) blocker.lockSuspectOnly = _suspectOnly;
            if (showWhenEverything != null)
                for (int i = 0; i < showWhenEverything.Length; i++)
                    if (showWhenEverything[i] != null) showWhenEverything[i].SetActive(!_suspectOnly);
            if (showWhenSuspectOnly != null)
                for (int i = 0; i < showWhenSuspectOnly.Length; i++)
                    if (showWhenSuspectOnly[i] != null) showWhenSuspectOnly[i].SetActive(_suspectOnly);
        }
    }
}
