# Meitou API audit

**Audit baseline:** 2026-12-29. **Engine submodule:** MeitouClientSandbox commit `9614fd64cf9e648db4dda4f26b1c0890e371f54f` (v0.57.0). **Manifest floor:** `>=0.56.0`.

This audit records potential integration surfaces. It does not mean the mod currently registers or uses them.

## Confirmed contracts relevant to the design

| API surface | Verified purpose | Important boundary |
|---|---|---|
| `IMod.Initialize(ModContext)` | Entry point for a C# code mod. | Current entry only registers localization and What's New settings. |
| `ModContext.AddSystem` | Registers a per-world simulation system. Observer interfaces are implemented by a registered system. | No system is currently registered by this mod. |
| `ICrimeObserver.CrimeNoted(World, in CrimeEvent)` | Observes crime and bounty state transitions, including pending, witnessed, booked, lapsed, expired and cleared states. | Not a continuous stealth or guard-perception callback. |
| `IGoodsTakenObserver.GoodsTaken(World, in GoodsTaken)` | Observes item-take events, including some transfers vanilla does not classify as crime. | Does not prove that a guard witnessed the action. |
| `CrimeSystem.StealRoll(World, CharacterId, CharacterId, float, int, CharacterId)` | Reuses vanilla's theft roll for a custom theft action. The chance argument is the probability the watcher misses; caught theft follows vanilla reaction, crime and Thievery XP. | Serial simulation phases only; not a generic observer and does not establish a pending crime before the roll. |
| `CharacterCold.ContestedSneak` | Enables player characters to spot-check sneaking NPCs using NPC stealth rules. | Direction is NPC sneaking versus player observers, not player sneaking versus guards. |
| `CharacterOrders.Sneak`, `LockSystem.Picking.Step`, `CrimeSystem.Pickpocket` | Operations available when driving custom character goals/jobs. | Not general observers for every vanilla sneak, lockpick or pickpocket attempt. |
| `ITargetScoreFilter` | Changes target scoring and includes law-enforcer context. | Not established as the initial detection signal or complete suspicion system. |

## Gaps that block direct implementation

- A supported general callback reporting a guard's live perception/detection result for a player character has not been established.
- The complete vanilla path from spotting a player to suspicion accumulation, investigation, law-enforcement dialogue and arrest has not been established.
- A public observer for vanilla lockpick attempt/success/failure has not been established.
- A supported override for the specific sneak-detection indicator UI element has not been established.
- Exact FCS records and stacking rules for stealth/assassination equipment have not been audited.
- Ownership, restricted-area and commercial-security data rules need verification.
- Persistence semantics for guard memory, witness knowledge, crime attribution and faction consequences need verification.
- Reinforcement requests and warning-before-aggression need a verified vanilla path or a documented custom behavior design.

## Design implications

The nine-area specification deliberately separates three axes:

1. **Detection:** whether an observer is unaware, suspicious, investigating or has identified an intruder.
2. **Crime attribution:** whether no crime is known, a crime was witnessed but not attributed, or the crime was attributed to the player.
3. **Guard response:** no response, warning, request for reinforcements or aggression.

Do not merge these into one linear state. Crime observers report crime/bounty state changes, not live perception. Goods-taken observers report item events, not proof of witnessing or attribution. A suspicious intruder is not automatically a criminal, and detection is not automatically aggression.

## Integration rules

Before enabling a runtime feature, verify its exact member and signature against the source matching the engine pin. Record the API version, registration phase, callback threading, mutation constraints, vanilla call path and a test proving the intended event fires. Observers/filters must remain read-only; queue simulation changes and apply them through the documented input phase. Do not use crime events as a substitute for guard detection.

When the required engine hook does not exist, stop at a documented research boundary. Do not invent a callback name, infer behavior from an unrelated observer, or claim the feature works.
