# Test plan

## Automated tests in this repository

- Verify that `meitou.json` names the assembly entry, stable mod ID, API version and game-version floor.
- Verify that the first What's New entry matches the manifest version and schema.
- Verify that the pure suspicion calculation clamps finite inputs, is deterministic, and responds monotonically to stealth, cover and distance inputs.
- Verify that the Workshop description stays within the template's VDF constraints.
- Verify that no task-type or dialogue-code numbers are listed without an assigned block.

## Future integration tests

- Register a world system once through `ModContext.AddSystem`.
- Confirm event semantics for `IGoodsTakenObserver` and `ICrimeObserver`, including overlap and de-duplication.
- Ensure suspicion does not mark a crime without a verified crime-related event.
- Verify custom theft uses `CrimeSystem.StealRoll` only in allowed serial phases.
- Keep observers read-only and enqueue state changes for the documented input phase.
- Prove deterministic and save/load-safe state handling before persisting suspicion.

## In-game scenarios before release

1. Compare daylight, darkness, open ground and cover at the same guard distance.
2. Repeat with low/high stealth, armour weight, encumbrance and injuries.
3. Enter shops while sneaking; compare owned, public and restricted areas.
4. Test theft with zero, one and multiple potential witnesses.
5. Distinguish item transfer, failed theft, witnessed theft and booked crime.
6. Test pickpocket and lockpicking against sleeping, alert and incapacitated targets.
7. Test knockout/assassination against targets with different awareness and armour.
8. Test neutral, allied and hostile factions; guards must not attack unrelated NPCs.
9. Save/load during investigation and after confirmed crime; ensure state does not leak across targets.
10. Test with UWE disabled and enabled without adding a UWE dependency.
11. Verify identical behavior with the same mod files and load order in multiplayer.

No gameplay feature is releasable until CI, RefCheck, package validation and its relevant in-game scenarios pass.
