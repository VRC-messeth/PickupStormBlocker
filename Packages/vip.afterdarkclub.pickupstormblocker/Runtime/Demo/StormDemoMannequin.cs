using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.Udon.Common.Interfaces;

namespace AfterDarkClub.Demo
{
    /// <summary>
    /// DEMO ONLY, for the example scene: the mannequin's acting. It idles, gets
    /// nervous when the guard is off, panics under a storm, laughs when the
    /// storm hits the player instead, and cheers when the guard blocks one.
    /// Players can poke it (everyone sees that) and throw things at it (it
    /// keeps count).
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class StormDemoMannequin : UdonSharpBehaviour
    {
        public PickupStormBlocker blocker;
        [Tooltip("The attack button that targets the mannequin.")]
        public StormDemoAttack attackOnMe;
        [Tooltip("The attack button that targets the player.")]
        public StormDemoAttack attackOnPlayer;

        [Header("Body parts")]
        [Tooltip("Everything that shakes and jumps (not the stage).")]
        public Transform body;
        public Transform head;
        [Tooltip("Shoulder pivots: the arm hangs below each one.")]
        public Transform armLeft;
        public Transform armRight;
        public Transform eyeLeft;
        public Transform eyeRight;
        public Transform mouth;

        [Header("Speech bubble")]
        public GameObject bubble;
        public Text bubbleText;

        private const int Idle = 0, Nervous = 1, Panic = 2, Watching = 3, Cheering = 4;
        private int _state = -1;
        private float _stateSince, _nextLine;
        private int _line;
        private Vector3 _bodyHome, _eyeScale, _mouthScale;
        private bool _ok;
        private float _reactStart = -1000f, _reactUntil = -1000f, _nextHit;
        private int _hits, _pokes;

        private string[] _idleLines;
        private string[] _nervousLines;
        private string[] _panicLines;
        private string[] _watchingLines;
        private string[] _cheerLines;
        private string[] _pokeLines;
        private string[] _hitLines;

        private void Start()
        {
            if (blocker == null || body == null || head == null || armLeft == null || armRight == null) return;
            _bodyHome = body.localPosition;
            if (eyeLeft != null) _eyeScale = eyeLeft.localScale;
            if (mouth != null) _mouthScale = mouth.localScale;
            _idleLines = new string[]
            {
                "Just standing here.", "I love my job.", "Nobody has thrown a burger at me all day.",
                "Go on. Press the red one. I dare you.", "Is it lunch yet?", "The guard has my back.",
                "You can poke me. I won't tell.",
            };
            _nervousLines = new string[]
            {
                "Wait. Who turned the guard off?", "I have a bad feeling about this.", "Please don't press the red one.",
                "Turn it back on. Please.", "I can feel the pizza looking at me.",
            };
            _panicLines = new string[]
            {
                "AAAAAAAH!", "MY FRAMES!", "WHY IS IT ALWAYS PIZZA?!", "I CAN'T SEE!", "MAKE IT STOP!",
                "5 FPS... 4... 3...", "NOT THE WATERMELON!", "WHO BROUGHT A TURKEY?!", "TURN THE GUARD ON!",
            };
            _watchingLines = new string[]
            {
                "Ha! Better you than me.", "Oh, that looks annoying.", "Nice hat.", "Now you know how I feel.",
            };
            _cheerLines = new string[]
            {
                "BLOCKED! Thank you, guard.", "Not today, item mover.", "Phew. I can see again.", "That's what I'm talking about!",
            };
            _pokeLines = new string[]
            {
                "Hey! Personal space.", "That tickles!", "I'm working here.", "Do I poke YOU?",
                "Careful, I bruise like a banana.", "Boop yourself.", "Okay, that one was funny.",
            };
            _hitLines = new string[]
            {
                "Ow! Who threw that?", "Was that a donut?!", "Food fight? Really?", "I felt that.",
                "Right in the face!", "My mother was a bowling pin, you know.",
            };
            _ok = true;
        }

        public override void Interact()
        {
            SendCustomNetworkEvent(NetworkEventTarget.All, nameof(Poked));
        }

        /// <summary>Someone poked the mannequin. Sent to everyone, so the whole
        /// room sees the wobble.</summary>
        public void Poked()
        {
            if (!_ok) return;
            _pokes++;
            _React(_state == Panic ? "NOT NOW!" : _pokeLines[_pokes % _pokeLines.Length]);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!_ok || Time.time < _nextHit || collision == null || collision.rigidbody == null) return;
            if (_state == Panic || _state == Cheering) return;      // storm props and the snap home do not count
            _nextHit = Time.time + .6f;
            _hits++;
            _React(_hitLines[_hits % _hitLines.Length] + "\n(hits so far: " + _hits + ")");
        }

        private void _React(string line)
        {
            _reactStart = Time.time; _reactUntil = _reactStart + 1.8f;
            _nextLine = _reactUntil;
            if (bubbleText != null) bubbleText.text = line;
        }

        private void Update()
        {
            if (!_ok) return;
            float now = Time.time;
            bool locked = blocker.IsLocked();
            int state;
            if (locked) state = Cheering;
            else if (attackOnMe != null && attackOnMe.IsShowing()) state = Panic;
            else if (attackOnPlayer != null && attackOnPlayer.IsShowing()) state = Watching;
            else state = blocker.guardEnabled ? Idle : Nervous;
            if (state != _state)
            {
                _state = state; _stateSince = now; _nextLine = 0f; _reactUntil = -1000f;
                _line = Random.Range(0, 8);
            }
            float t = now - _stateSince;

            // ---- What it says -----------------------------------------------
            if (now >= _nextLine)
            {
                string[] lines = _idleLines; float hold = 7f;
                if (state == Nervous) { lines = _nervousLines; hold = 4f; }
                else if (state == Panic) { lines = _panicLines; hold = 1.3f; }
                else if (state == Watching) { lines = _watchingLines; hold = 3f; }
                else if (state == Cheering) { lines = _cheerLines; hold = 4.5f; }
                _line = (_line + 1) % lines.Length;
                if (bubbleText != null) bubbleText.text = lines[_line];
                _nextLine = now + hold;
            }

            // ---- How it moves -----------------------------------------------
            Vector3 offset = Vector3.zero;
            float armL = 8f, armR = -8f;        // degrees out from the body; 180 is straight up
            float headYaw = 0f, headTilt = 0f, eye = 1f, mouthOpen = .25f, lean = 0f;
            if (state == Idle)
            {
                offset.y = Mathf.Sin(now * 1.6f) * .012f;
                headTilt = Mathf.Sin(now * .7f) * 5f;
                armL = 8f + Mathf.Sin(now * 1.6f) * 2f; armR = -armL;
            }
            else if (state == Nervous)
            {
                offset.x = Mathf.Sin(now * 31f) * .006f;
                headYaw = Mathf.Sin(now * 2.2f) * 35f;       // looking around for trouble
                armL = 35f + Mathf.Sin(now * 9f) * 6f; armR = -armL;
                eye = 1.25f; mouthOpen = .5f;
            }
            else if (state == Panic)
            {
                offset = new Vector3(Mathf.Sin(now * 47f) * .03f, Mathf.Abs(Mathf.Sin(now * 9f)) * .06f, Mathf.Cos(now * 39f) * .03f);
                headYaw = Mathf.Sin(now * 17f) * 30f;
                headTilt = Mathf.Sin(now * 13f) * 12f;
                armL = 150f + Mathf.Sin(now * 19f) * 35f;    // flailing overhead, out of step
                armR = -(150f + Mathf.Sin(now * 23f + 1.3f) * 35f);
                eye = 1.9f; mouthOpen = 1.6f + Mathf.Sin(now * 21f) * .3f;
                lean = Mathf.Sin(now * 5f) * 8f;
            }
            else if (state == Watching)
            {
                // Laughing: shoulders bounce, one arm out.
                offset.y = Mathf.Abs(Mathf.Sin(now * 8f)) * .025f;
                headTilt = 12f;
                armL = 12f; armR = -95f + Mathf.Sin(now * 8f) * 6f;
                eye = .7f; mouthOpen = 1.1f + Mathf.Sin(now * 16f) * .4f;
            }
            else
            {
                // Cheering: two seconds of jumping with both arms in a V, then
                // it stands proud.
                float cheer = Mathf.Clamp01(1f - (t - 1.4f) / .6f);
                offset.y = Mathf.Abs(Mathf.Sin(now * 7f)) * .18f * cheer;
                armL = Mathf.Lerp(14f, 145f + Mathf.Sin(now * 12f) * 10f, cheer); armR = -armL;
                headTilt = -8f * cheer;
                eye = 1.1f; mouthOpen = Mathf.Lerp(.5f, .9f, cheer);
            }

            // A poke or a hit: a quick wobble on top of whatever it was doing.
            if (now < _reactUntil)
            {
                float k = 1f - (now - _reactStart) / (_reactUntil - _reactStart);
                lean += Mathf.Sin((now - _reactStart) * 24f) * 20f * k * k;
                eye = Mathf.Max(eye, 1f + .6f * k);
                mouthOpen = Mathf.Max(mouthOpen, 1.2f * k);
                armL = Mathf.Max(armL, 60f * k); armR = Mathf.Min(armR, -60f * k);
            }

            body.localPosition = _bodyHome + offset;
            body.localRotation = Quaternion.Euler(0f, 0f, lean);
            head.localRotation = Quaternion.Euler(headTilt, headYaw, 0f);
            armLeft.localRotation = Quaternion.Euler(0f, 0f, -armL);
            armRight.localRotation = Quaternion.Euler(0f, 0f, -armR);
            if (eyeLeft != null) eyeLeft.localScale = _eyeScale * eye;
            if (eyeRight != null) eyeRight.localScale = _eyeScale * eye;
            if (mouth != null) mouth.localScale = new Vector3(_mouthScale.x, _mouthScale.y * mouthOpen, _mouthScale.z);
        }
    }
}
