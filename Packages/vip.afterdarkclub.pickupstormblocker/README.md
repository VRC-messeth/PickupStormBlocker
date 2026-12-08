# VRChat Pickup Storm Blocker

**Stops "item mover" attacks, also known as item bombs, in VRChat worlds.** When a modified client swarms every pickup around a player to lag the instance, each client notices within about a second, sends the pickups home and locks them for a few minutes.

[![Release](https://img.shields.io/github/v/release/VRC-messeth/PickupStormBlocker?label=release)](https://github.com/VRC-messeth/PickupStormBlocker/releases)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](LICENSE)
![Unity 2022.3](https://img.shields.io/badge/Unity-2022.3-lightgrey)
![Built with VRChat SDK Worlds 3.10](https://img.shields.io/badge/VRChat%20SDK%20Worlds-built%20with%203.10-lightgrey)

<p align="center"><img src="docs/media/demo.gif" width="720" alt="A mannequin on a calm day, then a storm of pickups swarms above its head, then the storm is blocked and every pickup is back in its place"></p>

One UdonSharp behaviour, one setup click, nothing sent over the network. Written for [After Dark Club](https://afterdarkclub.vip), released for every world creator.

> **Beta (0.6).** The detection has run in After Dark Club since October 2026. The packaged version, its newer options and the example scene are still being tested. Try it with [Watch Only](#try-it-first-watch-only) first, and [report](https://github.com/VRC-messeth/PickupStormBlocker/issues/new/choose) what you see.

## The attack

A modified client (an "item mover"; players also call the result an "item bomb" or a pickup storm) takes network ownership of every synced pickup in the instance and rewrites their positions every frame into one spot, usually just above a player's head. The objects overlap, collide and flicker there. Everyone nearby drops frames, and the room is unusable until the attacker leaves or is removed.

Worlds cannot kick players and cannot stop ownership transfers. What a world can do is refuse to show the result.

## What it does

| Step | What happens | Where |
|---|---|---|
| Detect | 20 or more objects land inside one 5 m cluster within about a second, or sit packed into about a meter while fidgeting or overlapping | every client, on its own |
| Lock | every guarded object is written back to its editor position at the end of every frame, and made ungrabbable | every client, on its own |
| Reset | displaced and attacker-owned objects are taken back and respawned through VRC Object Sync | one client: the lowest player id that is not the suspect |
| Report | the suspect (owner of most swarming objects) and the nearest player are logged and exposed to your scripts | every client |
| Unlock | after 180 seconds; if the swarm is still held, the snap back to it counts as a new attack and the lock restarts, twice as long each time (up to 15 minutes) | every client |

```mermaid
flowchart LR
    S[Sample object positions<br/>32 per frame] --> Q{20+ objects jumped into one<br/>5 m cluster, or sit packed<br/>and restless in ~1 m?}
    Q -- no --> S
    Q -- yes --> L[Drop held items<br/>Disable pickup<br/>Pin everything home]
    L --> R[Lowest non-suspect player<br/>takes ownership and respawns]
    R --> U[Unlock after 180 s]
    U --> S
```

### Design choices

- **No network traffic.** The behaviour is `BehaviourSyncMode.None`. There is no "lock the world" event for an attacker to fake or spam, and no single detector to switch off: every other client runs its own.
- **Normal play does not trigger it.** Held objects are ignored. An object that lands within 0.75 m of its home is ignored, so reset buttons and respawns are safe. A few thrown objects are far below the threshold.
- **Cheap while idle.** 32 position reads per frame, a cluster check four times a second. The per-frame pinning runs only during a lock.
- **Thresholds are not fixed targets.** Every client makes its own thresholds up to 15% more sensitive by a random amount, so there is no exact number to stay under.
- **Self-maintaining.** The object list is rebuilt before every world build, so pickups added or moved later are covered without another setup pass.

## Install

Requires Unity 2022.3 and VRChat SDK - Worlds (which includes UdonSharp). Developed and tested against SDK 3.10.4 and 3.10.6; it uses nothing newer than 3.5.

**Creator Companion (recommended)**

1. Settings > Packages > Add Repository:
   ```
   https://raw.githubusercontent.com/VRC-messeth/PickupStormBlocker/main/index.json
   ```
2. Open your world project in the Creator Companion and add **VRChat Pickup Storm Blocker**.

**Unity package**

Download `PickupStormBlocker-x.y.z.unitypackage` from [Releases](https://github.com/VRC-messeth/PickupStormBlocker/releases) and drag it into Unity. It lands in `Assets/PickupStormBlocker` and holds the guard and its setup menu, nothing else. Use one install method, not both.

## Setup

1. Open your world scene.
2. **Tools > Pickup Storm Blocker > Set up or rebind in this scene.**
3. Save and upload.

This adds a `PickupStormBlocker` object and binds every VRC Pickup, and every other object with a VRC Object Sync, with its current position as home.

To test in your own world: enter Play Mode, wait out the 30 second join warmup, stand more than 8 m from most pickups, and run **Tools > Pickup Storm Blocker > Simulate an attack (Play Mode)**. The Console prints `[PickupStormBlocker] ATTACK STOPPED`, then `UNLOCKED` when the lock lifts.

## Settings

All on the `PickupStormBlocker` component.

| Setting | Default | Meaning |
|---|---|---|
| Guard Enabled | on | Master switch. From a script: `_SetGuardEnabled(bool)`. |
| Min Objects | 20 | Objects in one cluster that confirm an attack. Keep it above the largest group your world moves together on purpose. Lower it if your world has fewer pickups than this. |
| Jump Meters | 2 | Distance an object must move within one window to count. |
| Window Seconds | 1 | Length of that window. |
| Cluster Meters | 5 | Radius the objects must land in. |
| Pile Detection | on | Second detector: catches a storm that is already sitting in one spot, or was moved slowly. |
| Pile Objects | 20 | Unheld objects, away from home, packed together, that confirm it. |
| Pile Meters | 1.25 | Radius they must be packed into. |
| Pile Seconds | 3 | How long the pile must last. |
| Sensitivity Jitter | 0.15 | Each client becomes up to this fraction more sensitive, by its own random amount. 0 turns it off. |
| Home Meters | 0.75 | A landing this close to home is a return, never an attack. |
| Warmup Seconds | 30 | No detection right after joining, while late-join sync settles. |
| Lock Seconds | 180 | How long everything stays home and locked. |
| Watch Only | off | Detect and report, lock nothing. See [Try it first](#try-it-first-watch-only). |
| Lock Suspect Only | off | Lock mode. Off: every guarded object is pinned and nobody can grab anything. On: only the objects the suspect owns are pinned, and everyone else keeps using pickups. See below. |
| Repeat Multiplier | 2 | A new attack within Repeat Window Seconds (600) of the last unlock multiplies the lock time, again for each repeat, up to Max Lock Seconds (900). 1 turns it off. |
| Samples Per Frame | 32 | Objects checked per frame. Raise it for worlds with many hundreds of pickups. |
| Include Synced Non Pickups | on | Also guard objects with VRC Object Sync but no VRC Pickup. |
| Ignore Roots | empty | Objects under these are left alone: vehicles, minigames that deal out pieces. |
| Rebind On Build | on | Refresh the binding before every world build. |

**Presets.** `Tools > Pickup Storm Blocker > Sensitivity` sets the detection numbers in one click: *Strict* for worlds with few pickups, *Balanced* (the defaults), *Relaxed* for busy game worlds. Everything stays editable afterwards.

**Pile detection and false alarms.** A full table of cups does not trigger it: the objects are still and spread out. A pit of loose synced balls that players wade through might. Put such systems under `Ignore Roots`, raise `Pile Objects`, or turn `Pile Detection` off.

## Try it first: watch only

Worried about a false alarm locking your pickups on a busy night? Tick **Watch Only** and upload. The guard runs its full detection and locks nothing. When it would have blocked an attack it:

- writes one line to the log: `[PickupStormBlocker] WATCH ONLY, would have blocked (jump): ...` with the object count, the place, the nearest player and the owner of the objects;
- fills the staff notice for the names in `Staff Names`;
- sends `_OnPickupStormWatched` to your listeners, and counts the report in `watchCount`.

After a report, detection pauses for `Watch Quiet Seconds` (30), so one attack is one report. Run a week or two like this. If the only reports are real attacks, untick it. If normal play sets it off, pick the *Relaxed* preset or add the busy system to `Ignore Roots`, and [tell us](https://github.com/VRC-messeth/PickupStormBlocker/issues/new/choose).

## Lock modes

**Everything (default).** During a lock every guarded object is pinned home and made ungrabbable for everyone. Simple, and it holds even when the suspect cannot be named.

**Suspect only** (`Lock Suspect Only`). An attacker can only move a synced object while their client owns it. In this mode the guard pins just the objects the suspect owns, checked every frame, and leaves everything else alone:

- other players keep picking up, carrying and using pickups;
- picking up a pinned object takes ownership of it, which frees it;
- if the suspect takes an object back, it snaps home again on everyone else's screen, so the storm never becomes visible;
- detection keeps running on the free objects, so a second account is caught and added;
- only what the suspect owns is respawned, so a cup in an honest player's hand stays there.

It falls back to the full lock when no suspect can be named. The cost of being wrong is different: a false alarm holds back one innocent player's objects for the lock time, where the full lock inconveniences everyone equally. Pickups without VRC Object Sync are left alone in this mode, since they cannot be moved for other players at all.

## Use it from your own scripts

| Hook | Type | Use |
|---|---|---|
| `Show While Locked` | `GameObject[]` | Shown during a lock, hidden otherwise. A sign, a UI panel. |
| `Lock Notice Text` | `UI Text` | Filled with a notice and a countdown while locked ("...unlock in 2:31"), emptied after. The wording is the `Lock Notice Format` field. |
| `Staff Names` | `string[]` | Display names of your moderators. |
| `Show For Staff While Locked`, `Staff Notice Text` | `GameObject[]`, `UI Text` | Shown and filled for staff only: the suspect, how many of the objects they owned, and the nearest player. |
| `Listeners` | `UdonBehaviour[]` | Receive the local events `_OnPickupStorm` and `_OnPickupStormUnlocked`. |
| `lastSuspectName`, `lastSuspectId` | `string`, `int` | Owner of most of the swarming objects. |
| `lastVictimName` | `string` | Player nearest the swarm. |
| `lastObjectCount`, `lastCenter` | `int`, `Vector3` | Size and position of the cluster. |
| `lastReason` | `string` | `"jump"`, `"pile"` or `"manual"`. |
| `IsLocked()`, `LockSecondsLeft()` | `bool`, `float` | Lock state and time remaining. |
| `IsSuspectOnlyLock()`, `lastLockSuspectOnly` | `bool` | Whether the current / last lock only held the suspect's objects. |
| `watchCount` | `int` | Reports made by Watch Only on this client. The event is `_OnPickupStormWatched`. |
| `IsArmed()` | `bool` | True once the guard is on and the join warmup is over. |
| `LocalIsStaff()` | `bool` | True when the local player is in `Staff Names`. |
| `_LockNow()`, `_UnlockNow()` | methods | Lock and reset everything, or lift the lock, on this client. For a staff panel in your own UI. |
| `_SuppressDetection()` | method | Pauses detection for 5 seconds. Call it before your own script moves many pickups to one place on purpose. |
| `_SetGuardEnabled(bool)` | method | Master switch. Turning it off lifts a running lock. |

`_LockNow()` is local, like everything else in the guard. A panic button that locks the world for everyone needs your own script to call it on every client, and then your script decides who may press it.

```csharp
using UdonSharp;
using UnityEngine;

public class StormNotice : UdonSharpBehaviour
{
    public AfterDarkClub.PickupStormBlocker blocker;

    // Add this behaviour to the blocker's Listeners list.
    public void _OnPickupStorm()
    {
        Debug.Log("Pickup storm blocked. Suspect: " + blocker.lastSuspectName);
    }
}
```

The events are local and every client decides for itself. Treat the suspect name as a strong hint for a human moderator, not as proof.

## Limits

| It does not | Because |
|---|---|
| change what the attacker sees | their client can ignore any world script; the goal is that nobody else sees or feels the attack |
| remove the attacker | worlds have no kick; use the suspect name with VRChat's own moderation |
| catch every swarm that is already in place when you join | pile detection catches it when the objects are packed into about a meter and fidgeting or overlapping; a perfectly still, spread-out cluster looks like a full table and is caught when it next moves |
| catch fewer objects than the thresholds | staying under them also makes the attack much weaker |
| respawn pickups that have no VRC Object Sync | there is no network state to reset; they are still pinned and locked on each client |
| guard objects spawned at runtime | only objects in the scene at build time are bound |
| stop crashers or other exploits | it only handles objects being moved |

In the default lock mode every guarded pickup is frozen during a lock, including pickup-based games. Tell players with `Show While Locked`, or use the suspect-only lock mode.

## Example scene

An optional demo room comes with the package: 40 pickups, a mannequin, the blocker already set up, and buttons that work in the world itself.

| Button | Effect |
|---|---|
| ATTACK THE MANNEQUIN | Stages a storm the way an item mover does it: every pickup rewritten each frame into a flickering mass above the mannequin's head. Runs until blocked, or until pressed again. |
| ATTACK YOURSELF | The same, above your own head. |
| GUARD | Switches the blocker for everyone in the instance, to compare with and without. |
| LOCKS | Switches between the two lock modes, everything or attacker only. Needs two players to see the difference. |
| MIRROR | A wall mirror, to watch the storm over your own head. |
| GET IT ON GITHUB | This page's address as a QR code and a copyable field. |

- Creator Companion install: Window > Package Manager > VRChat Pickup Storm Blocker > Samples > Import.
- Unity package install: also drag in `PickupStormBlocker-Example-x.y.z.unitypackage` from the same release, then open `Assets/PickupStormBlocker/Samples/ExampleScene/PickupStormBlockerExample.unity`.

The scripts in `Runtime/Demo` exist for this scene. Do not ship them in a real world: `StormDemoGuardToggle` is a networked off-switch, which is exactly what the blocker itself avoids, and `StormDemoAttack` is the attack.

<details>
<summary><b>How detection works, in detail</b></summary>

Each frame the behaviour visits a slice of the bound objects (`Samples Per Frame`). For each active object it keeps the position from the previous visit and a baseline that is refreshed every `Window Seconds`.

An object is recorded as a *jumper* when all of these hold:

- it moved `Jump Meters` or more since the previous visit (a teleport), or since its baseline (a fast flight);
- it is not held;
- it did not land within `Home Meters` of its home.

Jumpers go into a 512-entry ring buffer. Every `Eval Period` (0.25 s) the entries from the last `Recent Seconds` (1.2 s) are de-duplicated per object and clustered: the centroid and eight members are tried as seeds, each seed is re-centered on the members within twice `Cluster Meters`, and the members within `Cluster Meters` of that center are counted. If the best count reaches `Min Objects`, the attack is confirmed.

A second, slower check runs once a second when `Pile Detection` is on. It takes every unheld object that is away from its home, clusters them with `Pile Meters`, and counts how many of the clustered objects moved more than 2 cm between their last two visits (*restless*) and how many sit within 20 cm of the cluster's center (*inside each other*). If the cluster has `Pile Objects` members and either half of them are restless or `Pile Objects` of them are inside each other, a counter goes up; after `Pile Seconds` in a row the attack is confirmed. Objects resting on a table are neither restless nor inside each other.

At start, each client scales its own thresholds by a random factor (`Sensitivity Jitter`): fewer objects needed, a shorter jump, a wider cluster.

On confirmation, each client independently:

1. tallies the network owners of the clustered objects; the most frequent is the suspect;
2. picks the resetter, the lowest player id that is not the suspect;
3. drops anything the local player holds, clears `pickupable` on every pickup it found grabbable, and remembers which ones it changed;
4. from then on, in `PostLateUpdate`, writes every active object's parent-local position and rotation back to the values baked at setup, and zeroes the velocity of non-kinematic bodies.

The resetter additionally walks the displaced and suspect-owned objects, a few per frame, takes ownership and calls `VRCObjectSync.Respawn()`.

At unlock, the changed `pickupable` flags are restored and all baselines are reset to the home positions. If the attacker still holds a cluster, the objects snap back to it, which registers as a fresh set of jumps.

</details>

## Repository layout

```
Packages/vip.afterdarkclub.pickupstormblocker/   the package (this is what ships)
  Runtime/PickupStormBlocker.cs                  the guard
  Runtime/Demo/                                  example-scene scripts only
  Editor/PickupStormBlockerSetup.cs              setup menu, Play Mode test, rebind on build
  Samples/ExampleScene/                          demo scene, CC0 props
Assets/Editor/                                   builds the example scene (not shipped)
Tools/make_release.py                            builds the VCC zip and the .unitypackage
index.json                                       Creator Companion listing
```

The repository is itself a small Unity world project: open it with the Creator Companion to work on the package. `python Tools/make_release.py` writes both release files into `dist/`.

## Contributing and reporting

Bug reports and false-positive reports are welcome through [Issues](https://github.com/VRC-messeth/PickupStormBlocker/issues); the templates ask for the numbers that matter. If you find a way around the guard, please report it privately first: see [SECURITY.md](SECURITY.md). See [CONTRIBUTING.md](CONTRIBUTING.md) for how changes are tested.

## Credits and license

The artworks behind the demo at the top of this page are *South Wind, Clear Sky* and *Under the Wave off Kanagawa* by Katsushika Hokusai (c. 1830–32), public domain, from [The Metropolitan Museum of Art's Open Access collection](https://www.metmuseum.org/about-the-met/policies-and-documents/open-access).

Made by [After Dark Club](https://afterdarkclub.vip). MIT licensed: use it in any world, free or paid.

The food models in the example scene are from [Kenney's Food Kit](https://kenney.nl/assets/food-kit) (CC0).
