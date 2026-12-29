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

## Not established

- A supported general callback reporting a guard's live perception/detection result for a player character.
- The complete vanilla path from spotting a player to suspicion accumulation, investigation, law-enforcement dialogue and arrest.
- A public observer for vanilla lockpick attempt/success/failure.
- A supported override for the specific sneak-detection indicator UI element.
- Exact FCS records and stacking rules for a standalone data rebalance.

## Integration rules

Before enabling a runtime feature, verify its exact member and signature against the source matching the engine pin. Record the API version, registration phase, callback threading, mutation constraints, vanilla call path and a test proving the intended event fires. Observers/filters must remain read-only; queue simulation changes and apply them through the documented input phase. Do not use crime events as a substitute for guard detection.
