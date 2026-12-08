using UdonSharp;
using UnityEngine;
using UnityEngine.UI;

namespace AfterDarkClub.Demo
{
    /// <summary>
    /// DEMO ONLY, for the example scene: the light strips, the status signs,
    /// the scoreboard and the confetti. Runs on every client and only looks at
    /// what that client can see (is the guard locked, is a demo storm going
    /// on), so the counts are per visitor.
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class StormDemoShow : UdonSharpBehaviour
    {
        public PickupStormBlocker blocker;
        public StormDemoAttack[] attacks;

        [Header("Light strips")]
        public Renderer[] strips;
        public Color idleColor = new Color(.1f, .8f, 1f);
        public Color guardOffColor = new Color(1f, .7f, .1f);
        public Color stormColor = new Color(1f, .08f, .08f);
        public Color blockedColor = new Color(1f, .25f, .6f);

        [Header("Signs (one shows at a time; the blocker shows its own while locked)")]
        public GameObject idleSign;
        public GameObject guardOffSign;
        [Tooltip("A storm while the guard is off.")]
        public GameObject stormSign;
        [Tooltip("A storm while the guard is on (it is about to be blocked).")]
        public GameObject stormGuardedSign;
        [Tooltip("The guard is on but still in its join warmup.")]
        public GameObject warmupSign;
        [Tooltip("Blocked, everything locked.")]
        public GameObject lockedSign;
        [Tooltip("Blocked, only the suspect's objects held.")]
        public GameObject lockedSuspectSign;

        [Header("Scoreboard and celebration")]
        public Text scoreboard;
        [Tooltip("Played once each time the guard blocks a storm.")]
        public ParticleSystem confetti;

        private MaterialPropertyBlock _block;
        private int _blocked, _letThrough;
        private float _lastBlockSeconds = -1f;
        private bool _wasLocked, _wasStorm;
        private float _stormStart, _lockedAt = -1000f;

        private void Start()
        {
            _block = new MaterialPropertyBlock();
            _PaintScore();
        }

        private void Update()
        {
            if (blocker == null) return;
            float now = Time.time;
            bool locked = blocker.IsLocked();
            bool storm = false; float start = now;
            if (attacks != null)
                for (int i = 0; i < attacks.Length; i++)
                    if (attacks[i] != null && attacks[i].IsShowing()) { storm = true; start = attacks[i].ShowStartTime(); }
            if (locked) storm = false;

            if (storm && !_wasStorm) _stormStart = start;
            if (locked && !_wasLocked)
            {
                _blocked++; _lockedAt = now;
                _lastBlockSeconds = _wasStorm ? now - _stormStart : -1f;
                if (confetti != null) confetti.Play();
                _PaintScore();
            }
            // A storm that ended without a lock was called off by the player:
            // nothing stopped it.
            if (!storm && _wasStorm && !locked) { _letThrough++; _PaintScore(); }
            _wasLocked = locked; _wasStorm = storm;

            bool guardOn = blocker.guardEnabled;
            bool armed = blocker.IsArmed();
            bool suspectOnly = blocker.IsSuspectOnlyLock();
            if (idleSign != null) idleSign.SetActive(!locked && !storm && guardOn && armed);
            if (warmupSign != null) warmupSign.SetActive(!locked && !storm && guardOn && !armed);
            if (guardOffSign != null) guardOffSign.SetActive(!locked && !storm && !guardOn);
            if (stormSign != null) stormSign.SetActive(storm && !guardOn);
            if (stormGuardedSign != null) stormGuardedSign.SetActive(storm && guardOn);
            if (lockedSign != null) lockedSign.SetActive(locked && !suspectOnly);
            if (lockedSuspectSign != null) lockedSuspectSign.SetActive(locked && suspectOnly);

            Color c;
            if (locked)
            {
                // A bright snap when the lock lands, settling to steady pink.
                float flash = Mathf.Clamp01(1f - (now - _lockedAt) / .8f);
                c = Color.Lerp(blockedColor, Color.white, flash);
            }
            else if (storm) c = stormColor * (.35f + .65f * Mathf.Abs(Mathf.Sin(now * 9f)));
            else c = guardOn ? idleColor : guardOffColor * (.6f + .4f * Mathf.Abs(Mathf.Sin(now * 2f)));
            _block.SetColor("_Color", c);
            if (strips != null)
                for (int i = 0; i < strips.Length; i++) if (strips[i] != null) strips[i].SetPropertyBlock(_block);
        }

        private void _PaintScore()
        {
            if (scoreboard == null) return;
            string line = "STORMS BLOCKED: " + _blocked + "      NOT BLOCKED: " + _letThrough;
            if (_lastBlockSeconds >= 0f) line += "\nLast storm was stopped in " + _lastBlockSeconds.ToString("0.0") + " seconds";
            else line += "\nPress an attack button to test the guard";
            scoreboard.text = line;
        }
    }
}
