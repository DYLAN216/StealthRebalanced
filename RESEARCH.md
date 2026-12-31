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


## Análisis de Realistic Trading y Realistic Thieving

Se analizaron los dos ZIP entregados, incluidos sus archivos binarios `.mod`:

- Realistic Trading: filetype 17, 205 registros, metadato interno de actualización 2023-01-31.
- Realistic Thieving: filetype 17, 92 registros, metadato interno de actualización 2021-01-28.

Los ZIP no son las versiones más recientes de Workshop: las páginas muestran actualizaciones posteriores en 2024. La página de Realistic Thieving registra el 26-10-2024 una reversión de cambios accidentales al multiplicador de knockout. No usar valores antiguos como balance vigente.

Hallazgos y tareas:
- Realistic Trading aborda procedencia/venta de bienes robados, compradores clandestinos, liquidez y reposición de vendedores, valores del botín y demanda de NPC. En el ZIP se observan, entre otros, 37 cambios de reposición, 34 de dinero de vendedores, 87 de salarios y dos registros de bares con `buys stolen = 0`.
- Realistic Thieving aborda resistencia de dueños/guardias, AI de comercios, cerraduras de puertas/contenedores/jaulas y ruinas, además de modificadores de ropa. En el ZIP se observan un mínimo global de lockpick 6.0, 38 perfiles de contenedores, 12 de puertas, 11 de jaulas, 11 de randomización y 17 modificadores de sigilo en prendas.
- La descripción actual promete horarios de sueño menos predecibles, pero el snapshot recibido solo permitió identificar referencias a AI packages de tiendas; el cambio concreto de horario queda pendiente de inspección.
- Los comentarios de Workshop plantean dos riesgos a evitar: restricciones de venta de objetos robados demasiado rígidas y mensajes repetidos de “breaks the law” al abrir cofres. Son reportes/criterios de diseño, no bugs confirmados en Meitou.

El desglose, los valores observados y las limitaciones están en [docs/REFERENCE_MOD_ANALYSIS.md](docs/REFERENCE_MOD_ANALYSIS.md). El backlog accionable está en [docs/FEATURE_BACKLOG.md](docs/FEATURE_BACKLOG.md). No se copian IDs, registros, assets ni dependencias de los mods.


## Primera prioridad de desarrollo: una cadena integrada

La primera cadena objetivo es infiltración comercial → cerradura → robo → testigos/atribución → respuesta de guardias → escape/persistencia → venta en fence. El trabajo se dividirá en gates: (0) auditoría de APIs/FCS/identidad de objetos/save-load, (1) dominio puro y pruebas, (2) adaptadores Meitou, (3) datos/balance, (4) escenarios completos in-game.

El registro de incidente correlaciona hechos de una misma acción/localización, pero mantiene independientes detección, atribución y respuesta. La procedencia del objeto y el conocimiento del comprador son conceptos distintos: un comerciante no obtiene conocimiento global por arte de magia. El backlog prioriza P0 (viabilidad técnica) antes de conectar runtime. Ver [docs/VERTICAL_SLICE_SHOP_INFILTRATION.md](docs/VERTICAL_SLICE_SHOP_INFILTRATION.md).


## Actualización de auditoría Meitou — cadena comercial

La inspección del código fuente fijado a v0.57.0 encontró contratos nativos que cambian la estrategia técnica:

- SightCrimes ya identifica determinadas intrusiones de personajes de la facción del jugador en towns/buildings cerrados, establece trespassing en los casos correspondientes y registra memoria de intruso en la squad del observador. No es un callback general de percepción o sospecha.
- ICrimeObserver reporta las transiciones del ledger criminal, incluida la evidencia de witness/booking y datos de víctima/facción/site.
- IGoodsTakenObserver reporta tomas manuales de bienes por personajes del jugador, unidades y si el take fue caught; también cubre transferencias no criminales y no demuestra testigos.
- ItemInstance.StolenMark/IsStolenFor ya persisten la procedencia nativa. ItemInstance.SetTag permite metadata persistente por mod; CharacterTags persiste etiquetas por LastingId.
- Trader.BuysStolen/BuysIllegal y TradeSystem ya implementan fencing/smuggling. No se debe duplicar esa lógica; configurar perfiles FCS.
- ITradePriceFilter puede cambiar el precio con un cálculo puro, pero no rechazar una venta. ITradeObserver solo ve ventas completadas; una venta caught se observa por CrimeCode.Fencing.
- IModSaveData permite guardar incidentes propios en el sidecar del mod; IModDataPhase permite editar registros FCS antes de construir el mundo.

Ver [docs/API_AUDIT.md](docs/API_AUDIT.md) y [docs/VERTICAL_SLICE_SHOP_INFILTRATION.md](docs/VERTICAL_SLICE_SHOP_INFILTRATION.md). La siguiente auditoría debe identificar registros FCS concretos para los fences/guardias/cerraduras, no inventar adaptadores nuevos.


## Auditoría de datos FCS — perfiles comerciales

La clase `SquadTemplate` del engine confirma que los perfiles de tienda se definen por `SQUAD_TEMPLATE`/`UNIQUE_SQUAD_TEMPLATE`: `is trader`, `vendors`, `vendor money`, `vendors fill total amount`, `vendors refresh time`, `buy mult`, `buys stolen`, `buys illegal`, más `squad`, `leader` y `AI packages`.

El snapshot de Realistic Trading sube la liquidez/reposición de varios templates asociados a Thieves Guild y fija `buys stolen = false` explícitamente en dos barras de aventureros. No se encontró un cambio explícito de `buys stolen = true` en sus templates Thieves Guild; ese valor podría ser heredado del conjunto de datos del juego, por lo que queda sin afirmar.

El snapshot de Realistic Thieving enlaza algunos templates de tiendas a un `AI_PACKAGE` Shop, ajusta composiciones de squads y usa un guardia/perfil Stats especializado. Por tanto, su comportamiento no se reduce a cambiar los niveles de cerradura.

La auditoría de IDs y campos está en [docs/DATA_PROFILE_AUDIT.md](docs/DATA_PROFILE_AUDIT.md). La siguiente tarea concreta es inventariar los templates comerciales presentes en la versión objetivo y validar cada StringId antes de tocar los datos.


## Primera implementación FCS: perfiles comerciales

Se añadió `ShopTradeDataPhase`, invocada por `ModEntry : IMod, IModDataPhase`. Esta primera fase usa los StringIds observados en Realistic Trading como candidatos, pero comprueba que cada record esté cargado, sea `SQUAD_TEMPLATE`, tenga `is trader` y vendor lists antes de editarlo.

- Ajusta `vendors fill total amount` y `vendors refresh time` en los templates seleccionados.
- Aplica `vendor money` solo en shops con una referencia `building`, porque el motor ignora ese campo al llenar la bolsa de tiendas de squad.
- Desactiva `buys stolen` en Adventurer Waystation Bar y, de forma opcional, Adventurer Lagoon Bar.
- No fuerza `buys stolen = true` en Thieves Guild: el valor heredado se informa en el log y se verificará in-game antes de decidirlo.
- Los registros opcionales/missing o con tipo/rol diferente se omiten sin crear dependencias.

Se sube versión del manifiesto a 0.1.1 y se actualiza la descripción/What's New. El resto de las mecánicas de la cadena sigue pendiente.


## Registro de eventos nativos — primer sistema runtime

Se añadió `ShopIncidentSystem` después de `StandardParts.Trade`, escuchando `ICrimeObserver`, `IGoodsTakenObserver` e `ITradeObserver`. Su `ShopIncidentJournal` limita la bitácora a 256 eventos, la guarda por `IModSaveData` y añade sus campos persistentes al state hash.

Los callbacks únicamente guardan los datos entregados por Meitou. Como `CharacterId` es local al mundo, las referencias se promueven a `LastingId` en `ITickSystem.Schedule`, no dentro del observer; durante la carga se descartan los IDs transitorios y se retienen los LastingIds. Si un guardado sucede antes de Schedule, el evento persiste pero su actor no queda enlazado a una identidad estable.

El registro es evidencia de la secuencia de eventos, no una correlación exacta de item instances: los contratos de GoodsTaken y TradeSale exponen record/units pero no un ID de instancia común. No se infiere que el artículo vendido sea el mismo artículo robado. CI de esta incorporación y pruebas dentro del juego están pendientes.
