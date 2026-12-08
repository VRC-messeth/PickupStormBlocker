using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

namespace AfterDarkClub.Demo
{
    /// <summary>
    /// DEMO ONLY, for the example scene: a button that switches the guard on
    /// and off for everyone in the instance, so visitors can compare a storm
    /// with and without it. This is a networked off-switch, which is exactly
    /// what the guard itself avoids. Do not put this in a real world.
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class StormDemoGuardToggle : UdonSharpBehaviour
    {
        public PickupStormBlocker blocker;
        public GameObject[] showWhenOn;
        public GameObject[] showWhenOff;

        [UdonSynced] private bool _guardOn = true;

        private void Start() { _Apply(); }

        public override void Interact()
        {
            VRCPlayerApi local = Networking.LocalPlayer;
            if (!Utilities.IsValid(local)) return;
            if (!Networking.IsOwner(gameObject)) Networking.SetOwner(local, gameObject);
            _guardOn = !_guardOn;
            RequestSerialization();
            _Apply();
        }

        public override void OnDeserialization() { _Apply(); }

        private void _Apply()
        {
            if (blocker != null) blocker._SetGuardEnabled(_guardOn);
            if (showWhenOn != null)
                for (int i = 0; i < showWhenOn.Length; i++) if (showWhenOn[i] != null) showWhenOn[i].SetActive(_guardOn);
            if (showWhenOff != null)
                for (int i = 0; i < showWhenOff.Length; i++) if (showWhenOff[i] != null) showWhenOff[i].SetActive(!_guardOn);
        }
    }
}
