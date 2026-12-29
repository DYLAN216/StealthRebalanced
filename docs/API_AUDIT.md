# Meitou API audit

**Audit baseline:** 2026-12-29. **Data phase availability:** introduced in the engine on 2026-11-18 and included in Meitou 0.56.0 (released 2026-12-28); therefore the manifest floor `>=0.56.0` covers it. **Engine submodule:** MeitouClientSandbox commit `9614fd64cf9e648db4dda4f26b1c0890e371f54f` (v0.57.0). **Manifest floor:** `>=0.56.0`.

This audit separates confirmed engine contracts from features that still lack a supported hook. The source links below are pinned to the engine commit used by this repository.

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

## Remaining gaps that still block parts of runtime implementation

- A general callback for every guard's live perception/suspicion of a player character, including distance, line of sight, light and cover, has not been established. The native trespass path is narrower.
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

- [Modding docs](https://github.com/Meitou-Modding-Ecosystem/MeitouClientSandbox/blob/9614fd64cf9e648db4dda4f26b1c0890e371f54f/docs/modding.md)
- [Mod contracts and save data](https://github.com/Meitou-Modding-Ecosystem/MeitouClientSandbox/blob/9614fd64cf9e648db4dda4f26b1c0890e371f54f/src/Meitou.Simulation/Mods/ModContracts.cs)
- [Trespass sight reactions](https://github.com/Meitou-Modding-Ecosystem/MeitouClientSandbox/blob/9614fd64cf9e648db4dda4f26b1c0890e371f54f/src/Meitou.Simulation/Perception/SightCrimes.cs)
- [Crime event contracts](https://github.com/Meitou-Modding-Ecosystem/MeitouClientSandbox/blob/9614fd64cf9e648db4dda4f26b1c0890e371f54f/src/Meitou.Simulation/Crime/CrimeObserver.cs)
- [Goods-taken contract](https://github.com/Meitou-Modding-Ecosystem/MeitouClientSandbox/blob/9614fd64cf9e648db4dda4f26b1c0890e371f54f/src/Meitou.Simulation/Crime/GoodsTaken.cs)
- [Crime event payload and codes](https://github.com/Meitou-Modding-Ecosystem/MeitouClientSandbox/blob/9614fd64cf9e648db4dda4f26b1c0890e371f54f/src/Meitou.Simulation/Crime/CrimeTypes.cs)
- [Native stolen marks and item tags](https://github.com/Meitou-Modding-Ecosystem/MeitouClientSandbox/blob/9614fd64cf9e648db4dda4f26b1c0890e371f54f/src/Meitou.Simulation/Items/ItemInstance.cs)
- [Trade price filter](https://github.com/Meitou-Modding-Ecosystem/MeitouClientSandbox/blob/9614fd64cf9e648db4dda4f26b1c0890e371f54f/src/Meitou.Simulation/Trading/TradePriceFilter.cs)
- [Trade sale observer](https://github.com/Meitou-Modding-Ecosystem/MeitouClientSandbox/blob/9614fd64cf9e648db4dda4f26b1c0890e371f54f/src/Meitou.Simulation/Trading/TradeSale.cs)
- [Native fence and smuggling implementation](https://github.com/Meitou-Modding-Ecosystem/MeitouClientSandbox/blob/9614fd64cf9e648db4dda4f26b1c0890e371f54f/src/Meitou.Simulation/Trading/TradeSystem.cs)
- [FCS data-edit context](https://github.com/Meitou-Modding-Ecosystem/MeitouClientSandbox/blob/9614fd64cf9e648db4dda4f26b1c0890e371f54f/src/Meitou.Simulation/Mods/ModDataContext.cs)


## Primera integración runtime implementada: ShopIncidentSystem

La rama `setup/stealth-rebalanced` registra `ShopIncidentSystem` mediante `ModContext.AddSystem("ShopIncidents", ..., SystemAnchor.AfterPart(StandardParts.Trade))`. El sistema implementa `ICrimeObserver`, `IGoodsTakenObserver`, `ITradeObserver`, `IModSaveData` e `IStateHashed`.

- Los callbacks solo agregan una instantánea de los datos nativos recibidos. No cambian personajes, inventarios, crímenes ni comercio.
- Mantiene un anillo de los últimos 256 eventos (crimen, toma de bienes o trato completado) y limita los campos de texto.
- La instantánea registra autor, testigo cuando el motor lo informa, otro personaje, facciones, squads, código/etapa, objeto, unidades, precio, localización de comercio y flags caught/delivered/buyback.
- Los `CharacterId` son IDs locales de un mundo. No se usan tras cargar. `Schedule` promueve referencias disponibles a `LastingId` usando `world.LastingIds.GetOrGive` fuera de los observer callbacks, en una fase serial permitida. El sidecar guarda los LastingIds; los CharacterIds transitorios se descartan al leer. Si se guarda antes del siguiente `Schedule`, el evento persiste pero sus referencias de personaje quedan sin resolver.
- El registro es una **bitácora acotada de eventos**, no una correlación probada de una instancia de objeto: `GoodsTaken` y `TradeSale` exponen record/units pero no un ID común de instancia. No se debe afirmar que un objeto específico robado es el que luego se vendió solo por coincidir su record.
- La bitácora no crea testigos ni delitos; el motor sigue siendo la autoridad para procedencia y fencing.

El formato de sidecar tiene versión propia, se incluye en el state hash y cuenta con pruebas de round-trip, capacidad máxima y rechazo de versiones desconocidas.
