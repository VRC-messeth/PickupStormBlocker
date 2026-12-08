# Contributing

## Working on the package

The repository is a Unity 2022.3 world project. Open it with the VRChat Creator Companion, which restores the VRChat SDK from `Packages/vpm-manifest.json`. The package is the folder `Packages/vip.afterdarkclub.pickupstormblocker`; everything outside it is development scaffolding and is not shipped.

- `Tools > Pickup Storm Blocker > Dev - Build example scene` rebuilds the example scene from code (`Assets/Editor/PickupStormBlockerExampleBuilder.cs`). Change the builder rather than hand-editing the scene, or the next rebuild loses the edit.
- `dotnet run --project Tools/GuardTests` runs the guard's regression tests without Unity (.NET 8 SDK). They compile `Runtime/PickupStormBlocker.cs` against small stand-ins for the Unity and VRChat types, so they check the guard's logic, not the UdonSharp compile or a real client.
- `python Tools/make_release.py` writes the Creator Companion zip and the `.unitypackage` into `dist/`.

## Before opening a pull request

1. The project compiles with no errors, including the UdonSharp compile.
2. `dotnet run --project Tools/GuardTests` passes. If you fixed a detection bug, add a test that fails without the fix.
3. In the example scene, in Play Mode: an attack with the guard on is blocked and unlocks again; an attack with the guard off runs until stopped.
4. If you touched detection, say what you tested it against: how many objects, how they moved, and whether ordinary play (throwing, resetting, respawning) still does not trigger it.

## Rules the guard must keep

- `PickupStormBlocker` stays `BehaviourSyncMode.None`. No synced variables, no network events. A networked signal is one an attacker can send.
- Nothing in `Runtime/PickupStormBlocker.cs` may depend on the scripts in `Runtime/Demo`.
- UdonSharp only accepts a subset of C#: no generics of your own, no LINQ, no `try`/`catch`, arrays instead of lists.
- Every file inside the package needs its `.meta` file committed; an installed package is read-only and Unity cannot create them there.

## Reporting problems

Use the issue templates. For anything that lets a storm through or lets someone lock a world on purpose, see [SECURITY.md](SECURITY.md).
