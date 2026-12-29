# Mechanics matrix

| Mechanic | Intended direction | Relevant Meitou surface | Status |
|---|---|---|---|
| Sneak detection | Contextual outcomes using distance, visibility, posture, stealth and perception. | `CharacterCold.ContestedSneak` is one-way NPC-to-player detection. | Research; no player-to-guard detection callback verified. |
| Guard suspicion | Investigation should not automatically mean a confirmed crime. | Crime observers and target-score filters have narrower documented purposes. | Design only; no runtime system. |
| Theft | Preserve attribution, witnesses and vanilla consequences. | `IGoodsTakenObserver`, `ICrimeObserver`, `CrimeSystem.StealRoll`. | API surfaces audited; not integrated. |
| Shop intrusion | Consider building ownership and lawful faction context. | Requires ownership, town, faction and dialogue-path audit. | Research. |
| Pickpocket | Distinguish attempt, success and discovery. | `CrimeSystem.Pickpocket` is an operation for custom actions. | No generic vanilla attempt/outcome observer confirmed. |
| Lockpicking | Change difficulty without creating unearned alarms. | `LockSystem.Picking.Step` and `LockSystem.WorkSpot` support custom goals/jobs. | No generic vanilla result observer confirmed. |
| Knockout / assassination | Account for target awareness and actor attribution. | Knockout observers and action/combat paths require call-path review. | Research. |
| Stolen-goods fencing | Apply resale rules based on ownership and shop/faction role. | Trade filters/observers and faction data. | Research; ownership rules not yet verified. |
| Equipment | Let stealth gear help without dominating progression. | Data-driven armour/item records. | FCS audit pending. |
| Detection feedback | Reduce unnecessary visual noise without changing simulation. | UI override surfaces; exact target widget not selected. | Research. |

## Proposed suspicion states

`Unaware` → `Suspicious` → `Investigating` → `IdentifiedIntruder` → `ConfirmedCrime`

These are conceptual states only. Suspicion must not become a crime by implication; crime confirmation must come from a verified crime event or an independently verified rule.
