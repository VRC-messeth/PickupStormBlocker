using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using VRC.SDK3.Components;

namespace AfterDarkClub.Demo
{
    /// <summary>
    /// DEMO ONLY, for the example scene: a button that stages a pickup storm
    /// the way an item mover does it. The player who presses it takes ownership
    /// of the listed objects and rewrites every one of them, every frame, into
    /// a small flame-shaped space just above the target's head. They never
    /// fall: they flicker there, overlapping and shoving each other. The storm
    /// does not end by itself: it runs until the guard blocks it, or until the
    /// same player presses the button again. Do not put this in a real world.
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class StormDemoAttack : UdonSharpBehaviour
    {
        public PickupStormBlocker blocker;
        public VRCObjectSync[] objects;
        [Tooltip("The storm burns above this point (the mannequin's head). Ignored when Target Self is on.")]
        public Transform target;
        [Tooltip("On: the storm burns above the head of the player who pressed the button.")]
        public bool targetSelf;
        [Tooltip("The other attack button, so two storms never run at once.")]
        public StormDemoAttack other;
        [Tooltip("How far above the head the flame starts.")]
        public float aboveHead = .25f;
        public float flameHeight = 1.1f;
        public float flameRadius = .32f;
        [Tooltip("How long each object keeps its spot in the flame before it jumps to a new one. Lower is faster and more frantic.")]
        public float flickerSeconds = .45f;
        [Tooltip("How quickly an object moves to its new spot. Lower is lazier, higher is snappier.")]
        public float glideSpeed = 6f;

        // Synced, owned by the player driving the storm: "a storm from this
        // button is going on". One value that everyone reads, so the lights,
        // the signs and the mannequin cannot get stuck on a storm that has
        // ended.
        [UdonSynced] private bool _stormOn;

        private bool _running;      // this client is driving the storm
        private bool _wasOn;
        private float _showStart;
        private Rigidbody[] _bodies;
        private Vector3[] _spot;
        private float[] _nextSpot;
        private bool _guardWasOn;
        private float _leapUntil = -1f;

        /// <summary>True on the client that is driving the storm.</summary>
        public bool IsRunning() { return _running; }
        /// <summary>True on every client while a storm from this button is
        /// going on.</summary>
        public bool IsShowing() { return _stormOn; }
        public float ShowStartTime() { return _showStart; }

        private void Start()
        {
            int n = objects == null ? 0 : objects.Length;
            _bodies = new Rigidbody[n];
            _spot = new Vector3[n];
            _nextSpot = new float[n];
            for (int i = 0; i < n; i++)
                if (objects[i] != null) _bodies[i] = (Rigidbody)objects[i].GetComponent(typeof(Rigidbody));
        }

        public override void Interact()
        {
            if (_running) _StopAttack(); else _StartAttack();
        }

        public void _StartAttack()
        {
            if (_running || _stormOn || objects == null || _bodies == null) return;
            if (other != null && (other.IsRunning() || other.IsShowing())) return;
            if (blocker != null)
            {
                if (blocker.IsLocked()) return;
                // The guard is on but still in its join warmup: wait, so the
                // demo never shows a storm that an armed guard would have
                // caught.
                if (blocker.guardEnabled && !blocker.IsArmed()) return;
            }
            VRCPlayerApi local = Networking.LocalPlayer;
            if (!Utilities.IsValid(local)) return;
            for (int i = 0; i < objects.Length; i++)
            {
                if (objects[i] == null) continue;
                GameObject go = objects[i].gameObject;
                if (go.activeInHierarchy && !Networking.IsOwner(go)) Networking.SetOwner(local, go);
                _nextSpot[i] = -1f;     // marks "not placed yet": the first move is a teleport
            }
            _running = true; _leapUntil = -1f;
            _guardWasOn = blocker == null || blocker.guardEnabled;
            _SetStormOn(true);
        }

        /// <summary>The same player pressed the button again: call it off and
        /// put everything back.</summary>
        public void _StopAttack()
        {
            if (!_running) return;
            _running = false;
            for (int i = 0; i < objects.Length; i++)
                if (objects[i] != null && Networking.IsOwner(objects[i].gameObject)) objects[i].Respawn();
            _SetStormOn(false);
        }

        private void _SetStormOn(bool on)
        {
            VRCPlayerApi local = Networking.LocalPlayer;
            if (!Utilities.IsValid(local)) return;
            if (!Networking.IsOwner(gameObject)) Networking.SetOwner(local, gameObject);
            _stormOn = on;
            RequestSerialization();
        }

        private void Update()
        {
            // Everyone: remember when the storm started, for the scoreboard.
            if (_stormOn && !_wasOn) _showStart = Time.time;
            _wasOn = _stormOn;

            bool locked = blocker != null && blocker.IsLocked();
            if (_running && locked)
            {
                // Blocked. The guard has the objects now.
                _running = false;
                _SetStormOn(false);
            }
            // Nobody is driving a storm that is marked as on (its player left,
            // or it was blocked on their side): whoever owns the button now
            // clears the mark.
            if (_stormOn && !_running && Networking.IsOwner(gameObject)) _SetStormOn(false);
            if (!_running) return;

            VRCPlayerApi local = Networking.LocalPlayer;
            if (!Utilities.IsValid(local)) { _running = false; return; }
            float now = Time.time;

            // The guard was switched on in the middle of a storm: the flame
            // leaps to the ceiling for a moment and slams back down. An item
            // mover never just hovers either, and the jump makes the block land
            // at once instead of after the slower packed-objects check.
            bool guardOn = blocker == null || blocker.guardEnabled;
            if (guardOn && !_guardWasOn) _leapUntil = now + 1.2f;
            _guardWasOn = guardOn;
            bool leaping = now < _leapUntil;
            bool landing = !leaping && _leapUntil > 0f;
            if (landing) _leapUntil = -1f;

            Vector3 head = targetSelf || target == null
                ? local.GetTrackingData(VRCPlayerApi.TrackingDataType.Head).position
                : target.position;
            Vector3 flameBase = head + Vector3.up * (aboveHead + (leaping ? 3.6f : 0f));
            // The whole flame leans and sways a little, like fire in a draft.
            float swayX = Mathf.Sin(now * 7.3f) * .12f, swayZ = Mathf.Cos(now * 5.1f) * .12f;
            float glide = Mathf.Clamp01(Time.deltaTime * glideSpeed);
            for (int i = 0; i < objects.Length; i++)
            {
                if (objects[i] == null) continue;
                GameObject go = objects[i].gameObject;
                if (!go.activeInHierarchy || !Networking.IsOwner(go)) continue;
                bool first = _nextSpot[i] < 0f;
                if (first || now >= _nextSpot[i])
                {
                    // A new spot inside the flame: wide at the bottom, a thin
                    // tip on top, most objects low. Each object keeps its spot
                    // for a moment, so the flame flickers.
                    float h = Random.value; h = h * h;
                    float r = flameRadius * (1f - h) * Mathf.Sqrt(Random.value);
                    float a = Random.value * Mathf.PI * 2f;
                    _spot[i] = new Vector3(Mathf.Cos(a) * r, h * flameHeight, Mathf.Sin(a) * r);
                    _nextSpot[i] = now + flickerSeconds * (.6f + .8f * Random.value);
                }
                Vector3 spot = _spot[i];
                float lift = spot.y / flameHeight;
                Vector3 goal = flameBase + new Vector3(spot.x + swayX * lift, spot.y, spot.z + swayZ * lift);
                // The first move, a leap and a landing are teleports (that is
                // what an item mover does); otherwise the object glides between
                // spots. It is rewritten every frame, so it never falls.
                bool snap = first || landing || (leaping && go.transform.position.y < flameBase.y - .5f);
                go.transform.position = snap ? goal : Vector3.Lerp(go.transform.position, goal, glide);
                Rigidbody body = _bodies[i];
                if (body != null && !body.isKinematic)
                {
                    body.velocity = Vector3.zero;
                    body.angularVelocity = Vector3.zero;
                }
            }
        }
    }
}
