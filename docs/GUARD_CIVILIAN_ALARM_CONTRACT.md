# Guard and Civilian Alarm Contract

**Status:** Approved functional contract; runtime implementation is pending validation.
**Scope:** All map regions. No faction-specific activation or faction allow-list is permitted for the warning/alarm behavior.

## 1. Observer roles

Classify each observer by role/job, not by faction:

- **Guard:** an NPC whose active job is explicitly recognized as a guard role. Guards use the guard response and may attack after the warning sequence.
- **Civilian / non-guard witness:** an NPC not authorized to act as a guard. A positively classified civilian may warn and call nearby guards, but never attacks through this system.
- **Unknown role:** do not silently promote an unknown job to guard. Whether an unknown non-guard job can participate as a civilian must be decided by a safe role classification; faction is not a substitute for role.

The same behavior must work in every faction and region. Faction may be used by the game to determine which guards are eligible to respond to a local incident, but it must not gate whether the stealth warning/alarm behavior activates.

## 2. Trigger

A response starts when native perception reports that an NPC has visually noticed/detected the player while the player is crouched/in stealth and the observer is a valid guard or civilian witness.

Reuse Meitou's native perception results. Do not implement a second vision, lighting, distance, or sneak-probability calculation. A forced native notice must not automatically be treated as proof of ordinary visual detection unless the source can be distinguished.

## 3. Warning sequence

Each observer-target response has its own state:

1. Warning 1 is issued when the response begins.
2. Wait a per-transition interval of 5–10 seconds.
3. If the player remains in stealth and the response remains active, issue Warning 2.
4. Wait another 5–10 seconds.
5. Issue Warning 3 if the player remains in stealth.
6. Wait another 5–10 seconds.
7. Resolve according to observer role:
   - Guard: issue the focused attack order.
   - Civilian: issue the alarm shout and call nearby eligible guards.

Intervals should be selected once per transition and stored in the response state. Do not roll a new interval every tick.

## 4. Leaving stealth

When the player leaves stealth, pause the escalation timer and preserve the warning count and current stage. If the player re-enters stealth while the same response remains active, resume from the preserved stage. Do not replay warnings already issued.

## 5. Losing visual contact

Losing sight is separate from leaving stealth:

1. Pause the warning timer.
2. Move to the last visually confirmed position.
3. Search there for 5–10 seconds.
4. If the observer reacquires the player in stealth, resume the preserved warning state.
5. If the search expires without reacquisition, abandon the response and discard its warning state.

Only confirmed visual sense data may update the last-known position. Hearing, forced notices, or watcher expiry must not move it.

## 6. Civilian alarm and crowd limits

The alarm is coordinated per incident, not independently per NPC:

- At most **3** NPCs may participate verbally in one incident.
- Other witnesses may detect the player but must not emit repeated dialogue or create additional guard orders.
- The first participant to complete the warning sequence triggers the incident alarm.
- The incident may issue only **one effective guard-alert call**.
- The shout is a dialogue/presentation action. The mod then calls the guard-response routine directly to simulate nearby guards hearing it; actual acoustic propagation is not required.
- Alerted guards receive an investigation order at the incident's last-known position. Existing combat orders must not be overwritten.

A bounded incident record should hold the target, last-known position, participant IDs/count, alarm-triggered flag, guard-alert-issued flag, and expiry/abandonment state. Reuse existing journals where appropriate; do not scan all NPCs or allocate one independent timer per bystander.

## 7. Guard eligibility

Guard response must use a role/job allow-list and must not require the guard faction to match the faction returned by the current town lookup. The town/faction lookup can be invalid outside settlements and must not disable the system across the map. A faction may be used only as a local response policy if the design explicitly requires it, never as the global stealth-detection gate.

## 8. Initial tuning

| Parameter | Initial value |
|---|---:|
| Warning count | 3 |
| Interval between warnings | 5–10 seconds |
| Search after losing sight | 5–10 seconds |
| Verbal civilian participants | 3 per incident |
| Effective guard-alert calls | 1 per incident |
| Guard-alert radius | 30 world units, provisional pending validation |

## 9. Performance requirements

- Continue to use the player-side native watcher list; do not globally sweep every NPC each tick.
- Keep journals/incident records bounded and expire abandoned incidents.
- Rate-limit movement orders and dialogue attempts.
- Deduplicate the alarm at incident level, not merely by observer-target timestamp.
- Avoid one timer/task per NPC when a shared incident record can coordinate the crowd.

## 10. Acceptance tests

- Guard warning progression works without requiring loss and reacquisition of sight between warnings.
- Each warning transition waits its own stored 5–10 second interval.
- Leaving stealth pauses progression and preserves the warning stage.
- Losing sight starts last-known-position investigation and a 5–10 second search.
- Reacquisition resumes; search expiry abandons the response.
- Guards and civilians have different final actions.
- No faction-specific gate prevents detection/response across the map.
- At most three civilians speak per incident and only one effective guard-alert call is issued.
- Civilians do not receive attack orders from this system.
- Existing combat orders are not overwritten by civilian alerts.
- Build, Meitou load, in-game behavior, and regression tests are reported separately.
