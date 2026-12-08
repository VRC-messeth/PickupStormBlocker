# Changelog

All notable changes to this package are listed here. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow [Semantic Versioning](https://semver.org/).

## [0.6.1]

### Fixed

- One incident now gives one report. In suspect-only mode the same jump records could be evaluated again after the resetter had taken objects back, which sent extra storm events, restarted the lock timer and could add the resetter as a suspect. Each report now uses up the evidence it was based on, and movement is attributed to the owner seen when it was sampled. A new attack by another player during the lock is still caught.
- Suspect-only cleanup no longer takes a pickup from a player who grabbed it while it was waiting in the reset queue. Each object is checked again right before the resetter takes ownership and respawns it. The full lock still resets everything.
- Pile detection only counts time for one continuing pile. A short pile in one place followed by a short pile somewhere else no longer adds up to a lock. A pile that drifts or trades a few objects still counts as the same pile.
- Unlocking rebases each pinned object on its stored home (read through its current parent) instead of where it was at that moment, so an object moved earlier in the unlock frame is still noticed. Objects that stayed free in a suspect-only lock keep their real position.

### Added

- Offline regression tests for the guard: `dotnet run --project Tools/GuardTests` (not shipped in the package).

## [0.6.0]

First public beta. The guard is taken from the pickup storm guard that has run in After Dark Club since October 2026, with its dependencies on other After Dark Club scripts removed.

### Added

- `PickupStormBlocker`: detects many objects jumping into one cluster within about a second, on every client, with nothing sent over the network; sends every guarded object home and locks it for 180 seconds.
- Pile detection: a second detector for a storm that is already sitting in one spot or was moved slowly (objects packed into about a meter, restless or overlapping).
- Watch-only mode: detects and reports (log, staff notice, `_OnPickupStormWatched`) without locking, for trying the guard out in a live world.
- Suspect-only lock mode: pins only the objects the suspect owns, so everyone else keeps using pickups.
- Sensitivity jitter: every client makes its own thresholds a little more sensitive by a random amount.
- Escalating lock: a repeat attack soon after an unlock doubles the lock time, up to a maximum.
- Notices: a countdown text for players, and a staff-only notice naming the suspect, for display names you list.
- Sensitivity presets in the menu: Strict, Balanced, Relaxed.
- Network reset by one honest client (the lowest player id that is not the suspect) through VRC Object Sync.
- One-click setup menu, and an automatic rebind before every world build.
- Guards synced objects that are not pickups, with an `Ignore Roots` list for systems that move many objects on purpose.
- Hooks for world scripts: `Show While Locked`, `Listeners` with `_OnPickupStorm` and `_OnPickupStormUnlocked`, `lastSuspectName`, `lastVictimName`, `lastObjectCount`, `lastCenter`, `lastReason`, `IsLocked()`, `LockSecondsLeft()`, `LocalIsStaff()`, `_SuppressDetection()`, `_SetGuardEnabled(bool)`, `_LockNow()`, `_UnlockNow()`.
- Play Mode test: `Tools > Pickup Storm Blocker > Simulate an attack (Play Mode)`.
- Example scene with in-world buttons: a staged storm on a mannequin or on yourself, a guard switch, a lock mode switch, a mirror and a link panel.

[0.6.1]: https://github.com/VRC-messeth/PickupStormBlocker/releases/tag/v0.6.1
[0.6.0]: https://github.com/VRC-messeth/PickupStormBlocker/releases/tag/v0.6.0
