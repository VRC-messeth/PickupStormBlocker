# Security

This package is a defense, so a way around it is worth reporting carefully.

## Reporting a bypass

If you find a way for a pickup storm to get past the guard, or a way to make the guard lock a world that is not under attack, please do not open a public issue first.

Use **Security > Report a vulnerability** on this repository (GitHub's private reporting). Include:

- the package version and the VRChat SDK version;
- the component settings, if you changed any defaults;
- what the objects did (how many, how far, how fast, where they ended up);
- whether you saw it in a live instance or only in Play Mode.

Public issues are fine for false positives in ordinary play, for bugs, and for anything already covered under "Limits" in the README.

## What is in scope

- Storms that the detector does not confirm although they meet the documented thresholds.
- Ways for one player to trigger or extend a lock for others without moving objects.
- Ways to stop the reset from completing on honest clients.

## What is not

- The attacker's own view. Their client can ignore any world script.
- Attacks that stay under the documented thresholds; these are listed as limits. Suggestions for catching them without false positives are welcome as normal issues.
- Client crashers and exploits that do not involve moving objects.
