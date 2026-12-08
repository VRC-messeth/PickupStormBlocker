using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.SDK3.Components;
using VRC.Udon;

namespace AfterDarkClub
{
    /// <summary>
    /// VRChat Pickup Storm Blocker, from After Dark Club
    /// (https://afterdarkclub.vip). MIT license.
    ///
    /// A modified client ("item mover") takes network ownership of every pickup
    /// in an instance and swarms them around one player or area, to lag people
    /// out. This behaviour runs on EVERY client and watches for many objects
    /// that suddenly move to the same place within the same second, and for
    /// many objects that sit packed together away from their homes. When it
    /// sees either, each client sends every bound object home and pins it
    /// there, ungrabbable, for a few minutes.
    ///
    /// NOTHING IS SENT OVER THE NETWORK: there is no event an attacker could
    /// fake to lock your world, and a detector that runs on everyone else's
    /// machine cannot be switched off by the attacker. One honest client (the
    /// lowest player id that is not the suspect) also takes ownership of what
    /// was displaced and respawns it, so the network state is home again when
    /// the lock lifts.
    ///
    /// Do not fill the arrays by hand: use Tools > Pickup Storm Blocker > Set
    /// up or rebind in this scene.
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class PickupStormBlocker : UdonSharpBehaviour
    {
        [Header("Setup options (read by Tools > Pickup Storm Blocker > Set up or rebind)")]
        [Tooltip("Also guard objects that have a VRC Object Sync but no VRC Pickup. Item movers can take those too.")]
        public bool includeSyncedNonPickups = true;
        [Tooltip("Anything under these objects is left alone (for example a vehicle system that moves its own synced parts fast).")]
        public Transform[] ignoreRoots;
        [Tooltip("Rebind automatically every time the world is built, so new or moved pickups are never missed.")]
        public bool rebindOnBuild = true;

        [Header("Detection: objects that jump")]
        [Tooltip("Untick to switch the whole guard off. From a script, call _SetGuardEnabled(true or false).")]
        public bool guardEnabled = true;
        [Tooltip("This many objects landing in one cluster confirms an attack. Keep it above the largest group of pickups your world moves together on purpose.")]
        public int minObjects = 20;
        [Tooltip("An object that moves at least this far over one window, unheld and not onto its home, counts.")]
        public float jumpMeters = 2f;
        public float windowSeconds = 1f;
        [Tooltip("Moves from this long ago still count towards one cluster.")]
        public float recentSeconds = 1.2f;
        [Tooltip("Radius of the cluster the objects must land in.")]
        public float clusterMeters = 5f;
        [Tooltip("A landing this close to the object's home is a return (a reset button, a respawn), never an attack.")]
        public float homeMeters = .75f;
        [Tooltip("Late-join sync settles first: no detection for this long after the local player joins.")]
        public float warmupSeconds = 30f;
        [Tooltip("How many objects are checked per frame. 32 costs very little; raise it for worlds with many hundreds of pickups.")]
        public int samplesPerFrame = 32;
        public float evalPeriod = .25f;

        [Header("Detection: objects packed together")]
        [Tooltip("Also catch a storm that is already sitting in one spot (you joined late, or the objects were moved slowly). It looks for many unheld objects, away from their homes, packed into a small space, that keep fidgeting or sit on top of each other.")]
        public bool pileDetection = true;
        [Tooltip("This many packed objects confirm it.")]
        public int pileObjects = 20;
        [Tooltip("Radius they must be packed into. Keep it small: real storms sit in about a meter.")]
        public float pileMeters = 1.25f;
        [Tooltip("The pile must stay this long before it counts.")]
        public float pileSeconds = 3f;

        [Header("Hardening")]
        [Tooltip("Each client becomes more sensitive than the numbers above by a random amount up to this fraction (0.15 = up to 15%), and every client rolls its own. An attacker who reads the defaults cannot aim just under them.")]
        [Range(0f, .4f)]
        public float sensitivityJitter = .15f;

        [Header("Lock")]
        [Tooltip("How long everything stays home and ungrabbable after an attack.")]
        public float lockSeconds = 180f;
        [Tooltip("A new attack within Repeat Window Seconds of the last unlock multiplies the lock time by this, again for each repeat. 1 turns it off.")]
        public float repeatMultiplier = 2f;
        public float repeatWindowSeconds = 600f;
        [Tooltip("The longest a repeated lock can get.")]
        public float maxLockSeconds = 900f;
        [Tooltip("How many objects the resetting client takes back per frame.")]
        public int sweepPerFrame = 8;

        [Header("Watch only (try it out first)")]
        [Tooltip("On: the guard only watches. When it would have blocked an attack it writes a log line, tells your staff and your listeners, and locks nothing. Run a new world like this for a week or two. If the log stays empty on busy nights, untick it.")]
        public bool watchOnly;
        [Tooltip("After a watch-only report, detection pauses for this long, so one attack is one report.")]
        public float watchQuietSeconds = 30f;

        [Header("Lock mode")]
        [Tooltip("Off: during a lock every guarded object is pinned home and nobody can grab anything. On: only the objects the suspect owns are pinned. Everyone else keeps using pickups; picking one up takes it away from the suspect. Falls back to the full lock when no suspect can be named.")]
        public bool lockSuspectOnly;

        [Header("Optional: tell your players")]
        [Tooltip("Shown while the lock is on, hidden otherwise (for example a sign: 'Pickups are locked for a few minutes').")]
        public GameObject[] showWhileLocked;
        [Tooltip("A UI Text that gets the notice below while the lock is on, and is emptied when it lifts.")]
        public Text lockNoticeText;
        [Tooltip("{0} is replaced by the time left, like 2:31.")]
        public string lockNoticeFormat = "A pickup storm was blocked. Pickups unlock in {0}.";
        [Tooltip("The notice used instead while only the suspect's objects are pinned.")]
        public string suspectOnlyNoticeFormat = "A pickup storm was blocked. One player's objects are held back for {0}.";

        [Header("Optional: tell your staff")]
        [Tooltip("Display names, spelled exactly. These players also get the staff objects and the staff notice.")]
        public string[] staffNames;
        [Tooltip("Shown while the lock is on, for staff only.")]
        public GameObject[] showForStaffWhileLocked;
        [Tooltip("A UI Text that names the suspect and the nearest player, for staff only.")]
        public Text staffNoticeText;

        [Header("Optional: tell your own scripts")]
        [Tooltip("These behaviours get a local custom event when an attack is stopped and when the lock lifts. Read lastSuspectName, lastVictimName, lastObjectCount and lastCenter from this component.")]
        public UdonBehaviour[] listeners;
        public string stormEvent = "_OnPickupStorm";
        public string unlockEvent = "_OnPickupStormUnlocked";
        [Tooltip("Sent instead of the storm event while Watch Only is on.")]
        public string watchEvent = "_OnPickupStormWatched";
        [Tooltip("_SuppressDetection() pauses detection for this long. Call it from your own script right before it moves many pickups to one place on purpose.")]
        public float suppressSeconds = 5f;
        [Tooltip("Write one line to the log when an attack is stopped and when the lock lifts.")]
        public bool logToConsole = true;

        [Header("Bound by the setup menu (aligned arrays, one entry per object). Do not edit by hand.")]
        public Transform[] objects;
        [Tooltip("Null for an object that has a VRC Object Sync but no pickup.")]
        public VRC_Pickup[] pickups;
        [Tooltip("Null for a pickup without VRC Object Sync: pinned and locked locally, never respawned over the network.")]
        public VRCObjectSync[] syncs;
        [Tooltip("Non-kinematic at setup time: its velocity is zeroed while pinned.")]
        public Rigidbody[] bodies;
        public Vector3[] homeLocalPositions;
        public Quaternion[] homeLocalRotations;

        // Results of the last detection, for listeners.
        [HideInInspector] public string lastSuspectName = "";
        [HideInInspector] public int lastSuspectId = -1;
        [HideInInspector] public string lastVictimName = "";
        [HideInInspector] public int lastObjectCount;
        [HideInInspector] public Vector3 lastCenter;
        [Tooltip("\"jump\", \"pile\" or \"manual\": what set off the last lock.")]
        [HideInInspector] public string lastReason = "";
        [HideInInspector] public bool lastLockSuspectOnly;
        [Tooltip("How many attacks Watch Only has reported since this client joined.")]
        [HideInInspector] public int watchCount;

        private const int Ring = 512;
        private int _n;
        private Vector3[] _basePos;
        private Vector3[] _lastPos;
        private float[] _baseTime;
        private bool[] _baseValid;
        private bool[] _away;       // unheld and not at home, as of the last visit
        private bool[] _restless;   // moved a little between the last two visits
        private int[] _seen;
        private int _stamp;
        private int[] _jumpIdx = new int[Ring];
        private float[] _jumpTime = new float[Ring];
        private Vector3[] _jumpPos = new Vector3[Ring];
        // Who owned the object when the jump was sampled (-1: nobody valid).
        // Ownership changes once the resetter takes objects back, so a report
        // must name the owner seen at the time, not the owner now.
        private int[] _jumpOwner = new int[Ring];
        private int _jumpWrite, _jumpFilled;
        private int[] _cIdx = new int[Ring];
        private Vector3[] _cPos = new Vector3[Ring];
        private int[] _cOwner = new int[Ring];
        // Evidence already used by a report: jump records of object i up to
        // _spentAt[i], and an object that was in a reported pile and has not
        // left it since. One incident gives one report; new movement after it
        // is new evidence.
        private float[] _spentAt;
        private bool[] _pileSpent;
        private int[] _awayOwner;   // owner when last sampled away from home
        private Vector3 _bestCenter;
        private int _cursor;
        private float _nextEval, _nextPileEval, _armedAt, _nextDrop;
        private int _pileStreak;
        // The pile seen at the last check: its members (_pileMark[i] ==
        // _pileStamp), how many, and its middle. Only the same pile, still
        // there, adds to _pileStreak.
        private int[] _pileMark;
        private int _pileStamp = 1, _pileMembers;
        private Vector3 _pileCenter;
        private bool _locked;
        private float _lockUntil, _currentLock;
        private float _lastUnlockAt = -100000f;
        private int _repeats;
        private bool[] _flipped;
        private bool[] _sweep;
        private bool _sweeping;
        private int _sweepCursor;
        private int[] _tallyIds = new int[128];
        private int[] _tallyCounts = new int[128];
        private bool _ok;
        // Suspect-only lock: who is held back, and which objects are pinned
        // this frame.
        private bool _quarantine;
        private int[] _suspectIds = new int[8];
        private int _suspectCount;
        private bool[] _pinned;
        // The thresholds this client really uses (the Inspector numbers, made a
        // little more sensitive).
        private int _minObjects, _pileObjects;
        private float _jumpMeters, _clusterMeters, _pileMeters;

        /// <summary>True while everything is pinned home.</summary>
        public bool IsLocked() { return _locked; }

        /// <summary>True while a lock is on that only pins the suspect's
        /// objects.</summary>
        public bool IsSuspectOnlyLock() { return _locked && _quarantine; }

        /// <summary>True once the guard is watching: it is on and the join
        /// warmup is over.</summary>
        public bool IsArmed() { return _ok && guardEnabled && Time.time >= _armedAt; }

        /// <summary>Seconds until the lock lifts; 0 when nothing is
        /// locked.</summary>
        public float LockSecondsLeft() { return _locked ? Mathf.Max(0f, _lockUntil - Time.time) : 0f; }

        /// <summary>True when the local player's display name is in Staff
        /// Names.</summary>
        public bool LocalIsStaff()
        {
            VRCPlayerApi local = Networking.LocalPlayer;
            if (staffNames == null || !Utilities.IsValid(local)) return false;
            string name = local.displayName;
            for (int i = 0; i < staffNames.Length; i++) if (staffNames[i] == name) return true;
            return false;
        }

        /// <summary>Pause detection for suppressSeconds. Local only; the
        /// underscore keeps it off the network.</summary>
        public void _SuppressDetection()
        {
            float until = Time.time + suppressSeconds;
            if (until > _armedAt) _armedAt = until;
            _pileStreak = 0;
        }

        /// <summary>Switch the guard on or off on this client. Turning it off
        /// also lifts a running lock. Local only; the underscore keeps it off
        /// the network.</summary>
        public void _SetGuardEnabled(bool on)
        {
            guardEnabled = on;
            if (!_ok) return;
            if (!on && _locked) _Unlock();
            // Forget old samples, so nothing that moved while the guard was off
            // counts later.
            _jumpFilled = 0; _pileStreak = 0;
            for (int i = 0; i < _n; i++) { _baseValid[i] = false; _away[i] = false; _restless[i] = false; }
        }

        /// <summary>Lock and reset everything now, on this client, as if a
        /// storm had been detected. For a staff "panic button" in your own UI.
        /// Local only: to lock it for everyone, your own script has to call
        /// this on every client (and then it is your script that decides who
        /// may press it).</summary>
        public void _LockNow()
        {
            if (!_ok || _locked) return;
            VRCPlayerApi local = Networking.LocalPlayer;
            _Trigger(Utilities.IsValid(local) ? local.GetPosition() : transform.position, 0, 0, "manual");
        }

        /// <summary>Lift a running lock now, on this client. Local
        /// only.</summary>
        public void _UnlockNow()
        {
            if (_ok && _locked) _Unlock();
        }

        private void Start()
        {
            _ShowLocked(false);
            _n = objects == null ? 0 : objects.Length;
            if (_n == 0 || pickups == null || syncs == null || bodies == null || homeLocalPositions == null || homeLocalRotations == null ||
                pickups.Length != _n || syncs.Length != _n || bodies.Length != _n || homeLocalPositions.Length != _n || homeLocalRotations.Length != _n)
            {
                Debug.LogError("[PickupStormBlocker] nothing is bound, or the arrays are not aligned. Run Tools > Pickup Storm Blocker > Set up or rebind in this scene.");
                return;
            }
            _basePos = new Vector3[_n]; _lastPos = new Vector3[_n]; _baseTime = new float[_n]; _baseValid = new bool[_n];
            _away = new bool[_n]; _restless = new bool[_n]; _pinned = new bool[_n];
            _seen = new int[_n]; _flipped = new bool[_n]; _sweep = new bool[_n];
            _spentAt = new float[_n]; _pileSpent = new bool[_n]; _awayOwner = new int[_n]; _pileMark = new int[_n];
            for (int i = 0; i < _n; i++) { _spentAt[i] = -1f; _awayOwner[i] = -1; }

            // Every client rolls its own, slightly more sensitive thresholds.
            float jitter = Mathf.Clamp(sensitivityJitter, 0f, .4f);
            _minObjects = Mathf.Max(2, Mathf.FloorToInt(minObjects * (1f - Random.value * jitter)));
            _pileObjects = Mathf.Max(2, Mathf.FloorToInt(pileObjects * (1f - Random.value * jitter)));
            _jumpMeters = jumpMeters * (1f - Random.value * jitter);
            _clusterMeters = clusterMeters * (1f + Random.value * jitter);
            _pileMeters = pileMeters * (1f + Random.value * jitter);

            _armedAt = Time.time + warmupSeconds;
            _ok = true;
        }

        private void Update()
        {
            if (!_ok) return;
            float now = Time.time;
            if (_locked)
            {
                if (_sweeping) _SweepStep();
                if (now >= _nextDrop) { _nextDrop = now + .5f; if (!_quarantine) _DropLocal(); _PaintNotices(); }
                if (now >= _lockUntil) { _Unlock(); return; }
                // A full lock needs no detection: everything is pinned. A
                // suspect-only lock keeps watching the objects that are still
                // free, so a second account is caught too.
                if (!_quarantine) return;
            }
            if (!guardEnabled) return;
            _SampleSlice();
            if (now >= _nextEval) { _nextEval = now + evalPeriod; _Evaluate(); }
            if (_locked && !_quarantine) return;
            if (pileDetection && now >= _nextPileEval) { _nextPileEval = now + 1f; _EvaluatePile(); }
        }

        // Last write before the frame renders: whatever the network or another
        // script did this frame, a locked object is drawn at home.
        public override void PostLateUpdate()
        {
            if (!_locked) return;
            for (int i = 0; i < _n; i++)
            {
                Transform t = objects[i];
                if (t == null) continue;
                GameObject go = t.gameObject;
                if (!go.activeInHierarchy) continue;
                if (_quarantine)
                {
                    // Suspect-only lock: pin what a suspect owns right now,
                    // leave the rest alone. An object without VRC Object Sync
                    // cannot be moved for others at all, so it is free.
                    bool pin = false;
                    if (syncs[i] != null)
                    {
                        VRCPlayerApi o = Networking.GetOwner(go);
                        pin = Utilities.IsValid(o) && _IsSuspect(o.playerId);
                    }
                    _pinned[i] = pin;
                    if (!pin) continue;
                }
                t.localPosition = homeLocalPositions[i];
                t.localRotation = homeLocalRotations[i];
                Rigidbody b = bodies[i];
                if (b != null && !b.isKinematic) { b.velocity = Vector3.zero; b.angularVelocity = Vector3.zero; }
                if (_quarantine) continue;      // stays grabbable: grabbing it takes it from the suspect
                VRC_Pickup p = pickups[i];
                if (p != null && p.pickupable) { p.pickupable = false; _flipped[i] = true; }
            }
        }

        private bool _IsSuspect(int playerId)
        {
            for (int k = 0; k < _suspectCount; k++) if (_suspectIds[k] == playerId) return true;
            return false;
        }

        private Vector3 _Home(int i)
        {
            Transform parent = objects[i].parent;
            return parent != null ? parent.TransformPoint(homeLocalPositions[i]) : homeLocalPositions[i];
        }

        private void _SampleSlice()
        {
            float now = Time.time;
            float jump2 = _jumpMeters * _jumpMeters, home2 = homeMeters * homeMeters;
            int count = samplesPerFrame < _n ? samplesPerFrame : _n;
            for (int k = 0; k < count; k++)
            {
                int i = _cursor; _cursor = (_cursor + 1) % _n;
                Transform t = objects[i];
                if (t == null) continue;
                if (!t.gameObject.activeInHierarchy || (_quarantine && _pinned[i])) { _baseValid[i] = false; _away[i] = false; continue; }
                Vector3 p = t.position;
                if (!_baseValid[i])
                {
                    _basePos[i] = p; _lastPos[i] = p; _baseTime[i] = now; _baseValid[i] = true;
                    _away[i] = false; _restless[i] = false;
                    continue;
                }
                // Two tests: a teleport shows between two visits (a few frames
                // apart), so it registers at once instead of waiting out each
                // object's own window; a smooth flight that moves less per
                // visit still shows over the window.
                float step2 = (p - _lastPos[i]).sqrMagnitude;
                bool jumped = step2 >= jump2;
                _lastPos[i] = p;
                if (now - _baseTime[i] >= windowSeconds)
                {
                    if ((p - _basePos[i]).sqrMagnitude >= jump2) jumped = true;
                    _basePos[i] = p; _baseTime[i] = now;
                }
                VRC_Pickup pk = pickups[i];
                bool held = pk != null && pk.IsHeld;
                if (!pileDetection && !jumped) continue;
                bool away = !held && (p - _Home(i)).sqrMagnitude >= home2;
                _away[i] = away;
                _restless[i] = step2 > .0004f;      // more than 2 cm since the last visit
                // A reported pile stops counting once its object goes home, is
                // held, or jumps somewhere new.
                if (!away || jumped) _pileSpent[i] = false;
                int owner = -1;
                if (away)
                {
                    VRCPlayerApi o = Networking.GetOwner(t.gameObject);
                    if (Utilities.IsValid(o)) owner = o.playerId;
                }
                _awayOwner[i] = owner;
                if (!jumped || !away) continue;
                _jumpIdx[_jumpWrite] = i; _jumpTime[_jumpWrite] = now; _jumpPos[_jumpWrite] = p; _jumpOwner[_jumpWrite] = owner;
                _jumpWrite = (_jumpWrite + 1) % Ring;
                if (_jumpFilled < Ring) _jumpFilled++;
            }
        }

        private void _Evaluate()
        {
            if (_jumpFilled < _minObjects) return;
            float cutoff = Time.time - recentSeconds;
            _stamp++;
            int m = 0;
            // Pushes are in time order: walk back from the newest and stop at
            // the first stale entry.
            for (int k = 0; k < _jumpFilled; k++)
            {
                int slot = (_jumpWrite - 1 - k + Ring) % Ring;
                if (_jumpTime[slot] < cutoff) break;
                int i = _jumpIdx[slot];
                if (_seen[i] == _stamp || _jumpTime[slot] <= _spentAt[i]) continue;
                _seen[i] = _stamp; _cIdx[m] = i; _cPos[m] = _jumpPos[slot]; _cOwner[m] = _jumpOwner[slot]; m++;
            }
            if (m < _minObjects) return;
            if (Time.time < _armedAt) return;
            int best = _BestCluster(m, _clusterMeters, _minObjects);
            if (best < _minObjects) return;
            _Trigger(_bestCenter, best, m, "jump");
        }

        // The slower watch: many unheld objects, away from home, packed into a
        // small space, that keep fidgeting (they are being rewritten, or
        // shoving each other) or sit inside each other (nothing real rests like
        // that). A full table of cups is still and spread out, so it does not
        // count.
        private void _EvaluatePile()
        {
            if (Time.time < _armedAt) { _pileStreak = 0; return; }
            int m = 0;
            for (int i = 0; i < _n && m < Ring; i++)
                if (_away[i] && !_pileSpent[i]) { _cIdx[m] = i; _cPos[m] = _lastPos[i]; _cOwner[m] = _awayOwner[i]; m++; }
            if (m < _pileObjects) { _pileStreak = 0; return; }
            int best = _BestCluster(m, _pileMeters, _pileObjects);
            if (best < _pileObjects) { _pileStreak = 0; return; }
            float r2 = _pileMeters * _pileMeters;
            int restless = 0, inside = 0;
            for (int j = 0; j < m; j++)
            {
                float d2 = (_cPos[j] - _bestCenter).sqrMagnitude;
                if (d2 > r2) continue;
                if (_restless[_cIdx[j]]) restless++;
                if (d2 <= .04f) inside++;       // within 20 cm of the middle
            }
            if (restless * 2 < best && inside < _pileObjects) { _pileStreak = 0; return; }
            // Is it the pile from the last check? It may drift a little and
            // trade a few members, but at least half of the smaller of the two
            // must be the same objects, and its middle must be within two pile
            // radii of where it was. A short pile by the bar and then another
            // by the stage are two piles, not one long one.
            int same = 0, members = 0;
            for (int j = 0; j < m; j++)
            {
                if ((_cPos[j] - _bestCenter).sqrMagnitude > r2) continue;
                members++;
                if (_pileMark[_cIdx[j]] == _pileStamp) same++;
            }
            float reach = 2f * _pileMeters;
            int smaller = members < _pileMembers ? members : _pileMembers;
            bool continuing = _pileStreak > 0 && same * 2 >= smaller &&
                              (_bestCenter - _pileCenter).sqrMagnitude <= reach * reach;
            _pileStamp++;
            for (int j = 0; j < m; j++)
                if ((_cPos[j] - _bestCenter).sqrMagnitude <= r2) _pileMark[_cIdx[j]] = _pileStamp;
            _pileMembers = members; _pileCenter = _bestCenter;
            _pileStreak = continuing ? _pileStreak + 1 : 1;
            if (_pileStreak < pileSeconds) return;
            _Trigger(_bestCenter, best, m, "pile");
        }

        // Cluster the first m entries of _cPos: try the centroid and eight
        // members as seeds; re-center on the members within 2 x radius of each
        // seed, then count those within radius. Returns the best count and
        // leaves its center in _bestCenter.
        private int _BestCluster(int m, float radius, int need)
        {
            float r2 = radius * radius, wide2 = 4f * r2;
            Vector3 centroid = Vector3.zero;
            for (int j = 0; j < m; j++) centroid += _cPos[j];
            centroid /= m;
            int best = 0; _bestCenter = centroid;
            for (int s = 0; s < 9; s++)
            {
                Vector3 seed = s == 0 ? centroid : _cPos[((s - 1) * m) / 8];
                Vector3 sum = Vector3.zero; int near = 0;
                for (int j = 0; j < m; j++) if ((_cPos[j] - seed).sqrMagnitude <= wide2) { sum += _cPos[j]; near++; }
                if (near < need) continue;
                Vector3 center = sum / near;
                int hits = 0;
                for (int j = 0; j < m; j++) if ((_cPos[j] - center).sqrMagnitude <= r2) hits++;
                if (hits > best) { best = hits; _bestCenter = center; }
            }
            return best;
        }

        // candidates = how many entries of _cIdx / _cPos are filled (0 for a
        // manual lock).
        private void _Trigger(Vector3 center, int hits, int candidates, string reason)
        {
            VRCPlayerApi local = Networking.LocalPlayer;
            float now = Time.time;
            float r2 = (reason == "pile" ? _pileMeters : _clusterMeters);
            r2 *= r2;

            // Suspect: the network owner of most clustered objects, as seen
            // when each was sampled. The report uses up this evidence, so the
            // same records never make a second report.
            int tallies = 0;
            bool pile = reason == "pile";
            for (int j = 0; j < candidates; j++)
            {
                if ((_cPos[j] - center).sqrMagnitude > r2) continue;
                int i = _cIdx[j];
                if (pile) _pileSpent[i] = true;
                else _spentAt[i] = now;
                int id = _cOwner[j], slot = -1;
                if (id < 0) continue;
                for (int k = 0; k < tallies; k++) if (_tallyIds[k] == id) { slot = k; break; }
                if (slot < 0 && tallies < _tallyIds.Length) { slot = tallies; _tallyIds[slot] = id; _tallyCounts[slot] = 0; tallies++; }
                if (slot >= 0) _tallyCounts[slot]++;
            }
            int suspectId = -1, top = 0;
            for (int k = 0; k < tallies; k++) if (_tallyCounts[k] > top) { top = _tallyCounts[k]; suspectId = _tallyIds[k]; }

            // Victim: the player nearest the cluster. Resetter: the lowest
            // player id that is not the suspect.
            int playerCount = VRCPlayerApi.GetPlayerCount();
            VRCPlayerApi[] players = new VRCPlayerApi[playerCount < 1 ? 1 : playerCount];
            VRCPlayerApi.GetPlayers(players);
            VRCPlayerApi victim = null, suspect = null; float nearest = float.MaxValue; int resetterId = int.MaxValue;
            for (int k = 0; k < players.Length; k++)
            {
                VRCPlayerApi pl = players[k];
                if (!Utilities.IsValid(pl)) continue;
                if (pl.playerId == suspectId) suspect = pl;
                else if (pl.playerId < resetterId) resetterId = pl.playerId;
                float d = (pl.GetPosition() - center).sqrMagnitude;
                if (d < nearest) { nearest = d; victim = pl; }
            }
            bool isResetter = Utilities.IsValid(local) && local.playerId == resetterId;

            // Watch only: report what would have been blocked, lock nothing.
            if (watchOnly && reason != "manual")
            {
                lastVictimName = Utilities.IsValid(victim) ? victim.displayName : "";
                lastSuspectName = Utilities.IsValid(suspect) ? suspect.displayName : "";
                lastSuspectId = suspectId; lastObjectCount = hits; lastCenter = center; lastReason = reason;
                lastLockSuspectOnly = false;
                watchCount++;
                if (now + watchQuietSeconds > _armedAt) _armedAt = now + watchQuietSeconds;
                _jumpFilled = 0; _pileStreak = 0;
                if (logToConsole)
                    Debug.Log("[PickupStormBlocker] WATCH ONLY, would have blocked (" + reason + "): " + hits + " of " + candidates +
                              " objects within " + (reason == "pile" ? _pileMeters : _clusterMeters).ToString("0.0") + " m of " + center.ToString() +
                              "; nearest player " + (lastVictimName == "" ? "nobody" : lastVictimName) +
                              "; owner " + (lastSuspectName == "" ? "unknown" : lastSuspectName) + " (" + top + "); report " + watchCount);
                if (staffNoticeText != null)
                    staffNoticeText.text = LocalIsStaff()
                        ? "Watch only: a pickup storm would have been blocked (" + watchCount + " so far). Suspect: " +
                          (lastSuspectName == "" ? "unknown" : lastSuspectName) + " (owned " + top + " of " + hits +
                          " objects). Nearest player: " + (lastVictimName == "" ? "nobody" : lastVictimName) + "."
                        : "";
                _Notify(watchEvent);
                return;
            }

            // A repeat soon after the last unlock earns a longer lock.
            bool wasLocked = _locked;       // only a suspect-only lock can be triggered again
            if (!wasLocked)
            {
                if (reason != "manual" && now - _lastUnlockAt <= repeatWindowSeconds) _repeats++;
                else _repeats = 0;
                _currentLock = lockSeconds;
                if (repeatMultiplier > 1f)
                    for (int k = 0; k < _repeats && _currentLock < maxLockSeconds; k++) _currentLock *= repeatMultiplier;
                if (_currentLock > maxLockSeconds && maxLockSeconds >= lockSeconds) _currentLock = maxLockSeconds;
            }

            // Suspect-only needs a suspect. Without one, or for a manual lock,
            // everything is locked.
            _quarantine = lockSuspectOnly && reason != "manual" && suspectId >= 0;
            if (_quarantine && !_IsSuspect(suspectId) && _suspectCount < _suspectIds.Length)
            {
                _suspectIds[_suspectCount] = suspectId; _suspectCount++;
            }
            lastLockSuspectOnly = _quarantine;

            // Lock, locally, on this client.
            _locked = true; _lockUntil = now + _currentLock; _nextDrop = 0f; _pileStreak = 0;
            float home2 = homeMeters * homeMeters;
            for (int i = 0; i < _n; i++)
            {
                _sweep[i] = false;
                if (!wasLocked) _flipped[i] = false;
                Transform t = objects[i];
                if (t == null) continue;
                VRC_Pickup p = pickups[i];
                if (p != null && !_quarantine)
                {
                    if (p.IsHeld && Utilities.IsValid(local) && p.currentPlayer == local) p.Drop();
                    if (p.pickupable) { p.pickupable = false; _flipped[i] = true; }
                }
                if (syncs[i] == null || !t.gameObject.activeInHierarchy) continue;
                bool displaced = (t.position - _Home(i)).sqrMagnitude > home2;
                VRCPlayerApi o = Networking.GetOwner(t.gameObject);
                bool valid = Utilities.IsValid(o);
                bool suspectOwned = suspectId >= 0 && valid && o.playerId == suspectId;
                // A full lock sends home everything that is out of place. A
                // suspect-only lock only takes back what a suspect owns (this
                // one or an earlier one): a cup in an honest player's hand
                // stays there.
                _sweep[i] = _quarantine ? valid && _IsSuspect(o.playerId) : (displaced || suspectOwned);
            }
            _sweeping = isResetter; _sweepCursor = 0;

            lastVictimName = reason != "manual" && Utilities.IsValid(victim) ? victim.displayName : "";
            lastSuspectName = Utilities.IsValid(suspect) ? suspect.displayName : "";
            lastSuspectId = suspectId; lastObjectCount = hits; lastCenter = center; lastReason = reason;
            if (logToConsole)
                Debug.Log("[PickupStormBlocker] ATTACK STOPPED (" + reason + "): " + hits + " of " + candidates + " objects within " +
                          (reason == "pile" ? _pileMeters : _clusterMeters).ToString("0.0") + " m of " + center.ToString() +
                          "; nearest player " + (lastVictimName == "" ? "nobody" : lastVictimName) +
                          "; owner " + (lastSuspectName == "" ? "unknown" : lastSuspectName) + " (" + top + "); resetter id " + resetterId +
                          (isResetter ? " (this client)" : "") + "; " + (_quarantine ? "suspect's objects held " : "locked ") + _currentLock + " s" +
                          (_repeats > 0 ? " (repeat " + _repeats + ")" : ""));
            if (staffNoticeText != null)
                staffNoticeText.text = LocalIsStaff()
                    ? (reason == "manual" ? "Pickups were locked by hand."
                        : "Pickup storm blocked. Suspect: " + (lastSuspectName == "" ? "unknown" : lastSuspectName) + " (owned " + top + " of " + hits +
                          " objects). Nearest player: " + (lastVictimName == "" ? "nobody" : lastVictimName) + ".")
                    : "";
            _ShowLocked(true);
            _PaintNotices();
            _Notify(stormEvent);
        }

        private void _SweepStep()
        {
            VRCPlayerApi local = Networking.LocalPlayer;
            if (!Utilities.IsValid(local)) { _sweeping = false; return; }
            int budget = sweepPerFrame;
            while (budget > 0 && _sweepCursor < _n)
            {
                int i = _sweepCursor++;
                if (!_sweep[i] || objects[i] == null || syncs[i] == null) continue;
                budget--;
                _sweep[i] = false;
                GameObject go = objects[i].gameObject;
                // The queue was made at the trigger, frames ago. In a
                // suspect-only lock, only take what a suspect still has: a
                // player who picked it up in the meantime keeps it.
                if (_quarantine && !_SuspectStillHas(i, go)) continue;
                if (!Networking.IsOwner(go)) Networking.SetOwner(local, go);
                syncs[i].Respawn();
            }
            if (_sweepCursor >= _n) _sweeping = false;
        }

        private bool _SuspectStillHas(int i, GameObject go)
        {
            VRCPlayerApi o = Networking.GetOwner(go);
            if (!Utilities.IsValid(o) || !_IsSuspect(o.playerId)) return false;
            VRC_Pickup p = pickups[i];
            if (p != null && p.IsHeld)
            {
                VRCPlayerApi h = p.currentPlayer;
                if (Utilities.IsValid(h) && !_IsSuspect(h.playerId)) return false;
            }
            return true;
        }

        private void _DropLocal()
        {
            VRCPlayerApi local = Networking.LocalPlayer;
            if (!Utilities.IsValid(local)) return;
            for (int i = 0; i < _n; i++)
            {
                VRC_Pickup p = pickups[i];
                if (p != null && p.IsHeld && p.currentPlayer == local) p.Drop();
            }
        }

        private void _Unlock()
        {
            bool quarantine = _quarantine;
            _locked = false; _sweeping = false; _quarantine = false; _suspectCount = 0;
            float now = Time.time;
            _lastUnlockAt = now;
            for (int i = 0; i < _n; i++)
            {
                if (_flipped[i] && pickups[i] != null) pickups[i].pickupable = true;
                _flipped[i] = false;
                // A full lock pinned every object; a suspect-only lock pinned
                // the ones a suspect owned at the last pin.
                bool wasPinned = !quarantine || _pinned[i];
                _away[i] = false; _restless[i] = false; _pinned[i] = false; _pileSpent[i] = false;
                // Rebase a pinned object on its home: if the attacker still
                // holds a cluster, the snap back to it reads as a fresh attack
                // and the lock starts again. This runs in Update, before this
                // frame's pin, so physics or object sync may already have moved
                // it: read the stored home, not where it is now. An object that
                // stayed free keeps the place it really is.
                Transform t = objects[i];
                if (t != null && t.gameObject.activeInHierarchy)
                {
                    _basePos[i] = wasPinned ? _Home(i) : t.position;
                    _lastPos[i] = _basePos[i]; _baseTime[i] = now; _baseValid[i] = true;
                }
                else _baseValid[i] = false;
            }
            _jumpFilled = 0; _pileStreak = 0; _armedAt = now;
            if (logToConsole) Debug.Log("[PickupStormBlocker] UNLOCKED after " + _currentLock + " s");
            _ShowLocked(false);
            if (lockNoticeText != null) lockNoticeText.text = "";
            if (staffNoticeText != null) staffNoticeText.text = "";
            _Notify(unlockEvent);
        }

        private void _ShowLocked(bool on)
        {
            if (showWhileLocked != null)
                for (int i = 0; i < showWhileLocked.Length; i++)
                    if (showWhileLocked[i] != null) showWhileLocked[i].SetActive(on);
            if (showForStaffWhileLocked != null && showForStaffWhileLocked.Length > 0)
            {
                bool staff = on && LocalIsStaff();
                for (int i = 0; i < showForStaffWhileLocked.Length; i++)
                    if (showForStaffWhileLocked[i] != null) showForStaffWhileLocked[i].SetActive(staff);
            }
        }

        private void _PaintNotices()
        {
            string format = _quarantine ? suspectOnlyNoticeFormat : lockNoticeFormat;
            if (lockNoticeText == null || format == null) return;
            int left = Mathf.CeilToInt(Mathf.Max(0f, _lockUntil - Time.time));
            int seconds = left % 60;
            string time = (left / 60) + ":" + (seconds < 10 ? "0" : "") + seconds;
            lockNoticeText.text = format.Replace("{0}", time);
        }

        private void _Notify(string eventName)
        {
            if (listeners == null || string.IsNullOrEmpty(eventName)) return;
            for (int i = 0; i < listeners.Length; i++)
                if (listeners[i] != null) listeners[i].SendCustomEvent(eventName);
        }
    }
}
