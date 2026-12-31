# Meitou API audit

**Audit baseline:** 2026-12-30. **API audit target:** MeitouClient v0.59.2, commit `cf63cf3f47c19ec39e05084fe582a2054b59a82e`. **Current integration branch pin:** MeitouClientSandbox v0.57.0, commit `9614fd64cf9e648db4dda4f26b1c0890e371f54f`; every API member used by the perception adapter was cross-checked against this pin. **Data phase availability:** introduced in the engine on 2026-11-18 and included in Meitou 0.56.0 (released 2026-12-28); therefore the manifest floor `>=0.56.0` covers it. **Manifest floor:** `>=0.56.0`.

This audit separates confirmed engine contracts from features that still lack a supported hook. The v0.59.2 links below document the target release; the perception adapter's used APIs were also checked in the current v0.57.0 integration pin.

## Confirmed contracts usable by the first vertical slice

| API/data surface | Confirmed capability | Boundary |
|---|---|---|
| `ModContext.AddSystem` | Registers an `ITickSystem` at a chosen `SystemAnchor`. A system may implement multiple observer/save interfaces. | Observers run in their documented serial phases; do not mutate world state in a read-only observer. |
| `IModSaveData.Write/Read` | Persists a system's own byte format in the mod save sidecar under the system name. | Read occurs only when a save contains this system's entry; fresh worlds start from the constructor state. |
| `SightSystem` / `SightCrimes` | The native sight pass can identify specific player-faction trespassers in closed/restricted towns/buildings. A trespass can set pending `CrimeCode.Trespassing`; intruder-found behavior also stores native squad memory. | This is a specific native trespass path, not a general callback for every guard perception, lighting, distance or sneak-probability calculation. |
| `ICrimeObserver.CrimeNoted` | Reports pending, witnessed, booked, lapsed, expired and cleared crime/bounty transitions. Payload includes culprit, code, faction, witness, victim, victim faction, victim building/site and end reason/town. | Reports a crime-ledger transition after it happens. It is not a live perception sensor and does not expose every failed attempt. |
| `IGoodsTakenObserver.GoodsTaken` | Reports a player's character taking goods by hand from another character, owned container or town machine, including units moved and whether the take was caught. | Does not cover take-all looting, NPCs' own looting or money. A take event does not prove that anyone witnessed it or that it was criminal. |
| `ItemInstance.Mark` / `StolenMark` / `IsStolenFor` | Native item provenance records the owner faction, robbed character and squad; the game uses it for stolen-item/fence rules. | Prefer this over building a duplicate stolen-item ledger. |
| `ItemInstance.SetTag(modId, value)` | Adds a mod-specific per-item mark beside the shared mark. It is saved, copied with the item and items with different marks do not stack. | Use only for extra Stealth Rebalanced metadata the native stolen mark cannot express. Set it from a system outside parallel phases. |
| `world.CharacterTags` | Persists a separate string tag per mod on a character's lasting ID across loads and off-screen squad storage. | Use for extra per-character memory not already represented by native squad memory. Avoid scans of all tags per tick. |
| `ITradePriceFilter.Price` | Reads each price request and the `TradeDeal`, including the item instance, direction, customer and shop squad; returns a price. | Pure read only. It can adjust price, not cancel/reject a sale or mutate the item. The answer must be deterministic from the world and deal. |
| `ITradeObserver.Traded` | Reports completed trades after money and goods have moved: item record, units, paid price, buyer/seller, site, delivery and buy-back status. | It cannot veto a transaction. A refused/caught fence sale is instead visible through its crime event, not a completed sale. |
| `IModDataPhase.EditData/EditLateData` | The code-mod entry can edit/add/remove merged FCS records before runtime systems are built. | Appropriate for static Trader, lock, shop/AI and equipment record changes; exact target records and compatibility must be audited before editing. |

### Important native behavior discovered

**Trespass and intruder memory.** The sight pass runs on a character's update turns over its sensed list. `SightCrimes.React` checks player-faction intruders in specific closed-town/home conditions. For its town-trespass branch it sets a pending trespassing crime against the observer's faction, with the observer as victim, and fires the native Intruder Found reaction; the looker's squad remembers the target with the native intruder memory tag. A mod can observe the pending crime, but it does not receive the underlying sight geometry or every suspicion update.

**Theft and item provenance.** The native theft system sets pending Theft/Looting crimes on defined owner/holder paths and the item carries a `StolenMark`. `GoodsTaken` is useful to track actual player-hand transfers, including transfers vanilla does not classify as crimes, but it is not proof of a witness. Native crime events supply the evidence/attribution side when the game records one.

**Fences already exist.** The native `TradeSystem` checks `ItemInstance.IsStolenFor`, the item's stolen owner/squad mark and the trader's `BuysStolen` setting. A trader configured to buy stolen goods skips the ordinary fence-risk roll for goods stolen outside its own squad; goods stolen from its own squad remain subject to the check. A normal shop can catch the sale, refuse it, and set/book a Fencing crime witnessed by the shopkeeper. The system also checks faction-culture illegal goods through `BuysIllegal`. Therefore the mod should configure the native Trader data first, not replace fencing with a separate parallel economy.

**Trade hooks.** Use `ITradePriceFilter` for a contextual price adjustment based on the actual item and shop/customer context. Use `ITradeObserver` for completed-sale history/analytics. Use `ICrimeObserver` to detect the native Fencing crime when a fence sale is caught. Do not expect `ITradeObserver` to report refused sales.

## Guard perception in Meitou v0.59.2

The earlier assumption that there was no supported way to read guard perception was too broad. There is no dedicated observer callback for every perception transition, but Meitou exposes a supported read surface for a player's recent stealth exposure.

| API/data surface | Confirmed capability | Boundary |
|---|---|---|
| `AggroSystem.SensesOf(int slot)` | Returns the observer's current `SenseBlock` after its look pass. | Read serially after the Aggro act/commit. The block is capped at 40 entries and may be absent before the first look. |
| `CharacterFacts.Senses(World, int)` | Public helper to obtain the same sense block. | It does not enumerate observers; the caller must already know the observer slot. |
| `SenseBlock.Entries`, `TryGet`, `Sees`, `Knows` | Exposes recent sensed characters, last known position/tick, and whether the last look saw or heard the target. | Entries fade; absence is not proof that no perception ever occurred. `Faded` means the observer's senses are decaying while carried or knocked out. |
| `AggroSystem.Spotted(int, CharacterId)` | Reports whether the observer's native sneaker spot meter is full. | Serial-phase read only. It is a boolean, not the numeric progress of the meter, and does not by itself prove that the target is currently in view. |
| `CharacterCold.Watchers` / `StealthWatcher` | A player-side sneaking character retains the recent observers with exposure level and tick. | Presentation-oriented, not saved or hashed by Meitou; the native window is four seconds. It is not a general event stream. |
| `CharacterCold.StealthExposure` / `StealthExposureTick` | The most exposed level the player-side sneaker received in a tick. | Aggregated across observers; it cannot attribute a level to a specific guard. |
| `StealthExposure` | Distinguishes `Unobserved`, `Near`, `Noticed` and `Detected`. | `Watchers` stores Noticed/Detected entries; it does not provide per-observer Near records. |

### Confidence and approximations in the engine research

Meitou's `docs/game/perception.md` is a reverse-engineering research document, not a promise of perfect parity. I did not find an `Experimental` marker on the perception APIs themselves. The document instead distinguishes Verified binary literals from Observed/Unknown interpretations and explicitly says simulation senses/leash remain approximations. The `AggroSystem` source describes its implementation as an engine stand-in for the original sense system. That is a warning about parity, not a reason to replace the native algorithm inside this mod. The used public members (`SensesOf`, `Spotted`, `WatcherSeconds`, `SenseBlock.TryGet/Faded`, `StealthExposure`, `StealthWatcher`, and `CharacterCold.Watchers`) are present in both the current v0.57.0 integration pin and the v0.59.2 audit target.

For Stealth Rebalanced, the practical contract is:

- Reuse Meitou's already-computed visibility, light, sight ray, sneak modifiers and spot meter. Do not run a second vision formula in the mod.
- Treat `StealthWatcher.Level` as a native exposure result, not proof of a crime or of a shop-guard role.
- Do not assume every `Detected` watcher is a normal visual spot-meter completion. `AggroSystem.Notice` can force a sense and add a Detected watcher for alarms, dialogue/attack events and other engine actions.
- The Watchers list is sight/exposure-oriented. Hearing is represented in `SenseEntry.Heard`, but hearing alone does not create a Watcher; the watcher list cannot provide a complete sound-only observer feed.
- `SenseBlock` has a 40-entry cap. A missing entry is not a reliable negative result in a crowded scene.
- The exact numeric spot-meter progress is private to `AggroSystem`; the public surface supplies the exposure level and the `Spotted` boolean.

### Native civilian intruder alarm bridge

Meitou v0.57.0's native `SightCrimes.Intruder` path fires dialogue event 17 (`INTRUDER_FOUND`) and, when the witness has a squad, writes `MemoryTag.Intruder` to that squad's memory for the target. The Stealth Rebalanced response adapter uses this specific native memory mark as the alarm signal for a positively classified local civilian job. It does not treat generic `Noticed`/`Detected` exposure as an alarm.

When a fresh event-17 memory mark is observed (within the native four-second watcher window), the adapter calls `AlertNearbyGuards` at the civilian's position. That method only orders nearby eligible local guards (30 world units, matching town faction and guard-job allow-list) to move to the incident position. The civilian's native dialogue event remains responsible for its own speech and any alarm action configured in the dialogue data. Civilians do not receive the mod's staged guard-warning phrases.

This bridge depends on the native event-17 memory write, not on parsing dialogue text or guessing which line was selected. A witness without a squad cannot provide this memory signal and is intentionally not promoted by generic perception alone.

### Adapter implemented in this repository

`GuardPerceptionSystem` is anchored at `SystemAnchor.End` and reads in serial `SlowWorld`, after commit and all standard systems. It scans only player-side characters and each character's short watcher list; it does not sweep all NPCs, inventories or world objects.

It stores the latest record for each observer-target pair, keyed by `LastingId`, with the native exposure, faction IDs, sense-entry presence/fade/seen/heard values, sense tick/place and spot-meter-full flag. The journal is bounded to 256 pairs, expires records outside the same native four-second window, participates in state hashing and persists without world-local `CharacterId` values.

The adapter does not modify or reimplement native perception. The response layer classifies local guards using the active AI job row plus the observer faction matching `PopulationData.FactionOfSite(PopulationData.TownAt(position))`. For a previously eligible guard/player pair, a recent last-known-position record permits the system to retain eligibility while the mod's own `MoveCusOrdered` approach order replaces the native guard job row. This continuation is scoped to that recorded pair and the native watcher window; `MoveCusOrdered` alone never makes an NPC a guard. Civilians, visitors, unknown jobs, Shinobi and combatants remain excluded from guard orders. The `Detected` source remains ambiguous when the native forced-notice path and spot-meter path overlap.

## Remaining gaps that still block parts of runtime implementation

- A per-transition perception event callback has not been established. The read-only Watchers/SenseBlock adapter is available, but it is limited to recent stealth exposure and cannot enumerate sound-only observers. The native trespass path is narrower.
- A public observer for every vanilla lockpick attempt, progress step, success and failure has not been established. The engine exposes operations used by custom goals/jobs, but that is not the same as an observer of all vanilla attempts.
- The exact FCS record chain that supplies each shop's `Trader.BuysStolen`, `BuysIllegal`, AI package and restock profile still needs to be mapped for the targeted factions.
- The exact FCS records and stacking rules for clothing/armour stealth and assassination modifiers still need a complete audit.
- The exact supported way to adjust vanilla guard routines and request reinforcements without replacing unrelated AI remains to be established.
- A supported override for the specific sneak-detection indicator UI element has not been established.

## Integration rules

1. Reuse native trespass, crime, stolen marks, fence acceptance and trade handling wherever they already implement the desired rule.
2. Use a mod-owned incident ledger only for information absent from the native crime ledger/item mark; persist it with `IModSaveData` and stable character identity where needed.
3. Use `IModDataPhase` for static FCS balance and explicit records; use code systems only for dynamic logic that needs them.
4. Keep observers read-only; queue gameplay mutations through documented commands/inputs.
5. Do not turn a GoodsTaken event into a witness claim; do not turn suspicion into a crime; do not assume a post-trade observer can reject a completed sale.
6. When a desired callback does not exist, keep that mechanic behind a research gate. Do not invent a hook or poll every NPC/item globally.

## Pinned source references

- [Modding docs v0.59.2](https://github.com/VlcekM/MeitouClient/blob/v0.59.2/docs/modding.md)
- [Perception research v0.59.2](https://github.com/VlcekM/MeitouClient/blob/v0.59.2/docs/game/perception.md)
- [AggroSystem v0.59.2](https://github.com/VlcekM/MeitouClient/blob/v0.59.2/src/Meitou.Simulation/Aggro/AggroSystem.cs)
- [SenseBlock v0.59.2](https://github.com/VlcekM/MeitouClient/blob/v0.59.2/src/Meitou.Simulation/Perception/Senses.cs)
- [StealthWatcher and StealthExposure v0.59.2](https://github.com/VlcekM/MeitouClient/blob/v0.59.2/src/Meitou.Simulation/Player/Orders.cs)
- [CharacterCold and Watchers v0.59.2](https://github.com/VlcekM/MeitouClient/blob/v0.59.2/src/Meitou.Simulation/CharacterTable.cs)
- [Mod contracts and save data](https://github.com/VlcekM/MeitouClient/blob/v0.59.2/src/Meitou.Simulation/Mods/ModContracts.cs)
- [Trespass sight reactions](https://github.com/VlcekM/MeitouClient/blob/v0.59.2/src/Meitou.Simulation/Perception/SightCrimes.cs)
- [Crime event contracts](https://github.com/VlcekM/MeitouClient/blob/v0.59.2/src/Meitou.Simulation/Crime/CrimeObserver.cs)
- [Goods-taken contract](https://github.com/VlcekM/MeitouClient/blob/v0.59.2/src/Meitou.Simulation/Crime/GoodsTaken.cs)
- [Trade price filter](https://github.com/VlcekM/MeitouClient/blob/v0.59.2/src/Meitou.Simulation/Trading/TradePriceFilter.cs)
- [Trade sale observer](https://github.com/VlcekM/MeitouClient/blob/v0.59.2/src/Meitou.Simulation/Trading/TradeSale.cs)
- [Native fence and smuggling implementation](https://github.com/VlcekM/MeitouClient/blob/v0.59.2/src/Meitou.Simulation/Trading/TradeSystem.cs)
- [FCS data-edit context](https://github.com/VlcekM/MeitouClient/blob/v0.59.2/src/Meitou.Simulation/Mods/ModDataContext.cs)


## Primera integración runtime implementada: ShopIncidentSystem

La rama `setup/stealth-rebalanced` registra `ShopIncidentSystem` mediante `ModContext.AddSystem("ShopIncidents", ..., SystemAnchor.AfterPart(StandardParts.Trade))`. El sistema implementa `ICrimeObserver`, `IGoodsTakenObserver`, `ITradeObserver`, `IModSaveData` e `IStateHashed`.

- Los callbacks solo agregan una instantánea de los datos nativos recibidos. No cambian personajes, inventarios, crímenes ni comercio.
- Mantiene un anillo de los últimos 256 eventos (crimen, toma de bienes o trato completado) y limita los campos de texto.
- La instantánea registra autor, testigo cuando el motor lo informa, otro personaje, facciones, squads, código/etapa, objeto, unidades, precio, localización de comercio y flags caught/delivered/buyback.
- Los `CharacterId` son IDs locales de un mundo. No se usan tras cargar. `Schedule` promueve referencias disponibles a `LastingId` usando `world.LastingIds.GetOrGive` fuera de los observer callbacks, en una fase serial permitida. El sidecar guarda los LastingIds; los CharacterIds transitorios se descartan al leer. Si se guarda antes del siguiente `Schedule`, el evento persiste pero sus referencias de personaje quedan sin resolver.
- El registro es una **bitácora acotada de eventos**, no una correlación probada de una instancia de objeto: `GoodsTaken` y `TradeSale` exponen record/units pero no un ID común de instancia. No se debe afirmar que un objeto específico robado es el que luego se vendió solo por coincidir su record.
- La bitácora no crea testigos ni delitos; el motor sigue siendo la autoridad para procedencia y fencing.

El formato de sidecar tiene versión propia, se incluye en el state hash y cuenta con pruebas de round-trip, capacidad máxima y rechazo de versiones desconocidas.
