# Research notes — Stealth Rebalanced

## Approved direction

The project follows the nine-area specification in [docs/DESIGN_SPEC.md](docs/DESIGN_SPEC.md). The target is a strong but non-omnipotent stealth specialist, not a blanket increase in every difficulty.

The nine areas are:
1. Detection and visibility.
2. City/building infiltration.
3. Theft.
4. Assassination and knockouts.
5. Locks and infiltration.
6. Guard behavior.
7. Equipment and progression.
8. Detection UI feedback.
9. Consequences and persistence.

The last area is an explicit project feature, not an optional later note.

## Design references

- UWE (only stealth nerf): equipment bonuses for stealth and assassination.
- Realistic Thieving: lockpicking, containers and infiltration.
- Sneaking is Sus: suspicion, warnings, investigation and escalation.
- No Sneak Detection Arrows: visual feedback only.

These are research references. The mod must not depend on UWE or copy its assets or records.

## Technical baseline

- Repository generated from the official `Meitou-Modding-Ecosystem/MeitouModTemplate`.
- Engine submodule: `MeitouClientSandbox`, commit `9614fd64cf9e648db4dda4f26b1c0890e371f54f` (v0.57.0).
- Shared build tooling: GutenStructure submodule from the official template.
- SDK: .NET 11.
- Manifest API 2, game floor `>=0.56.0`; `Directory.Build.rsp` stamps references at `0.56.0.0`.
- Build uses engine source and template targets. Local DLL references are not the project build path.

## Current code state

- The entry point loads localization and What's New settings only.
- `SuspicionModel` is a pure deterministic prototype; coefficients are provisional and it is not called from gameplay.
- `DetectionOutcome`, `CrimeAttribution` and `GuardResponse` are separate conceptual axes, not connected to a world system.
- No runtime stealth, theft, lockpicking, knockout, faction or UI mechanic is enabled yet.

## API boundaries already identified

- `ICrimeObserver` reports crime/bounty state transitions; it is not a live perception callback.
- `IGoodsTakenObserver` reports item-take events; it does not prove a guard witnessed the event.
- `CrimeSystem.StealRoll` reuses vanilla's theft roll for custom actions. Its chance parameter is the probability the watcher misses, and it is restricted to serial phases.
- `CharacterCold.ContestedSneak` supports player detection of sneaking NPCs, not guard detection of sneaking players.
- `CharacterOrders.Sneak`, `LockSystem.Picking.Step` and `CrimeSystem.Pickpocket` are action operations, not universal observers of vanilla attempts/outcomes.
- A general player-to-guard detection callback and generic lockpick-result observer have not been verified.

See [docs/API_AUDIT.md](docs/API_AUDIT.md). Unknown hooks must remain unknown until source inspection or a test proves them.
