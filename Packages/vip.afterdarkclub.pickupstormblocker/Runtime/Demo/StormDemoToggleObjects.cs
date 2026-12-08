using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

namespace AfterDarkClub.Demo
{
    /// <summary>
    /// DEMO ONLY, for the example scene: a button that shows one set of objects
    /// and hides another, for the local player only. The example scene uses it
    /// for the mirror and the link panel. With names in Only For Names, the
    /// button (and its label) only exists for those players.
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class StormDemoToggleObjects : UdonSharpBehaviour
    {
        public GameObject[] showWhenOn;
        public GameObject[] hideWhenOn;
        [Tooltip("Renderers switched off while on. The objects themselves stay active, so their colliders keep working.")]
        public Renderer[] hideRenderersWhenOn;
        public bool startOn;
        [Tooltip("Leave empty for everyone. Otherwise only players with one of these display names, spelled exactly, see and can press this button.")]
        public string[] onlyForNames;

        private bool _on;

        private void Start()
        {
            bool allowed = _Allowed();
            _on = startOn && allowed;
            _Apply();
            if (!allowed) gameObject.SetActive(false);
        }

        public override void Interact()
        {
            if (!_Allowed()) return;
            _on = !_on;
            _Apply();
        }

        private bool _Allowed()
        {
            if (onlyForNames == null || onlyForNames.Length == 0) return true;
            VRCPlayerApi local = Networking.LocalPlayer;
            if (!Utilities.IsValid(local)) return false;
            string name = local.displayName;
            for (int i = 0; i < onlyForNames.Length; i++) if (onlyForNames[i] == name) return true;
            return false;
        }

        private void _Apply()
        {
            if (showWhenOn != null)
                for (int i = 0; i < showWhenOn.Length; i++) if (showWhenOn[i] != null) showWhenOn[i].SetActive(_on);
            if (hideWhenOn != null)
                for (int i = 0; i < hideWhenOn.Length; i++) if (hideWhenOn[i] != null) hideWhenOn[i].SetActive(!_on);
            if (hideRenderersWhenOn != null)
                for (int i = 0; i < hideRenderersWhenOn.Length; i++) if (hideRenderersWhenOn[i] != null) hideRenderersWhenOn[i].enabled = !_on;
        }
    }
}
