# Guard perception, pursuit and investigation

Status: implementation gate / research-backed design. This document does not claim that guard AI behavior has been changed.

## Observed problem

In-game testing reports that a guard continues to follow the player while the player is behind houses. The current `GuardPerceptionSystem` is a read-only observer of recent `CharacterCold.Watchers`; it does not issue movement orders or control native target selection. Therefore changing only its journal expiry cannot fix a guard's pursuit.

## Verified Meitou perception constraints

The v0.59.2 perception research documents that the native sight path uses building/location compatibility and a physics ray. For a player-side target or a sneaking target, `SightRay` is applied; terrain and building collision can block the ray. A blocked ray clears the in-view state and lets the sneak spot meter decay. The watcher list is short-lived and can also be populated by forced-notice paths, so `Detected` alone is not proof of current visual contact.

References:
- https://github.com/VlcekM/MeitouClient/blob/v0.59.2/docs/game/perception.md
- https://github.com/VlcekM/MeitouClient/blob/v0.59.2/src/Meitou.Simulation/Aggro/AggroSystem.cs
- https://github.com/VlcekM/MeitouClient/blob/v0.59.2/src/Meitou.Simulation/Perception/Senses.cs
- https://github.com/VlcekM/MeitouClient/blob/v0.59.2/src/Meitou.Simulation/Player/Orders.cs

These contracts suggest two separate possibilities that must not be conflated:
1. Current visual sensing is incorrectly remaining true through an obstruction.
2. Visual sensing has stopped, but native AI continues pursuing a previously selected target using remembered squad/character state.

The supplied diagnostic log does not contain positions, ray results, current AI target, or task transitions, so it cannot distinguish these cases. The next in-game diagnostic must capture those facts around a reproducible house-corner test.

## Required perception contract

- Current visual contact may update a target's last-known position only when the native sense entry is current, `Seen` is true, and the entry is not faded.
- `Detected` without current visual evidence must never update last-known position.
- Hearing may create an imprecise investigation clue, not an exact player position.
- Forced notice may trigger a reaction but must not be treated as visual proof.
- When visual contact is lost, freeze the last-known position. Never refresh it from the player's live transform.
- Keep perception evidence, last-known-position memory, investigation state and AI command execution in separate domains.

## Investigation behavior

1. On valid visual evidence, store the observer-target last-known position and timestamp.
2. On loss of visual evidence, retain the last-known position.
3. Move to that point using a verified Meitou command/task interface.
4. Search a configurable local radius around it, using a bounded number of search points and a finite duration.
5. If no new clue or visual contact appears, decay suspicion and return to the guard's normal routine.
6. A new sound clue may redirect the search to an area, never directly to the player's current position.

Do not implement movement by guessing an API, mutating private AI state, or replacing a guard's unrelated schedule. The exact supported command/task route must be confirmed against the pinned engine source first.

## Commercial security design

The following approved behavior remains a target, not implemented functionality:

- Classify commercial locations by verified vendor budget, stock/value and importance.
- Give higher-value shops stronger baseline security using existing guards first.
- A merchant can raise an alarm only when a player is inside the establishment, stealth mode is active, and the merchant has detected the intrusion.
- The alarm alerts existing guards, who use the last-known-position investigation behavior.
- The building remains in heightened-security state for 24 in-game hours; persist the state and expiry across save/load.
- Do not retrigger an active alarm or spawn duplicate guards. Restore normal security when the timer expires.

## Verbal warnings

Approved warning progression per guard-target pair:
1. "I'm watching you. That's your first warning."
2. "That's your second warning. Don't push your luck."
3. "Go ahead, make my day."

Warnings require a verified way to emit a custom NPC speech bubble. Rate-limit each stage, reset after a defined cool-off/area exit, and do not use `World.Said` as an assumed write API: it is an observation surface unless a supported speech-emission call is confirmed. The third warning requests the normal guard response/capture path; it must not fabricate a crime or faction hostility.

## Validation gates

### House obstruction test
- Place a guard and player on opposite sides of a solid house wall.
- Confirm whether the native sense entry reports `Seen` while the ray should be blocked.
- Record observer/target positions, sense tick/place, watcher tick/level, fade state, current AI target and running task.
- Repeat with the player visible around the corner, inside a different building, and on the same interior floor.

### Loss-of-sight test
- Let a guard see a sneaking player until the spot meter is full.
- Break line of sight behind a solid building.
- Confirm `Seen` stops, the watcher ages/expires, and the AI either stops pursuit or transitions to a bounded search rather than tracking the live player transform.

### Regression tests
- Forced `Notice` with no current `SenseBlock` must not create a visual last-known-position update.
- Hearing-only evidence must not reveal an exact position.
- Save/load must preserve investigation state and shop-alarm expiry deterministically.
- Search timeout must restore the normal guard routine without leaving an NPC stuck.

## Implementation order

1. Add focused diagnostics for native visual evidence versus AI target/task state.
2. Resolve whether the house test is a sight-ray defect or stale AI pursuit.
3. Implement a sight-only last-known-position memory with unit tests.
4. Implement bounded investigation using a confirmed task/command API.
5. Implement warning speech through a confirmed dialogue/speech API.
6. Implement shop value/security profiles, intrusion detection, alarm and 24-hour persistence.
7. Add settings only for tunable values that are actually implemented.
