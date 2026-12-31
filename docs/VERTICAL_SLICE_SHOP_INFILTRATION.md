# Primera cadena vertical: infiltración comercial hasta la venta del botín

## Objetivo

Implementar una sola experiencia coherente que una los sistemas inspirados en Realistic Thieving, Sneaking is Sus y Realistic Trading:

**entrar en un comercio restringido → levantar sospecha → intentar abrir una protección → robar → generar evidencia y atribución → provocar una respuesta apropiada → escapar → vender el objeto robado.**

La cadena es el primer objetivo de integración. No se debe terminar una mecánica aislada si el siguiente paso de la misma experiencia no puede consumir su resultado.

## Principio de arquitectura: un incidente, varios ejes

La unidad que conecta el flujo es un **incidente** asociado a una ubicación/establecimiento, un actor y una acción. El incidente conserva hechos observables y referencias, no una única etiqueta de “alerta”.

Debe incluir, solo la información que no conserve ya el motor:

- Identidad estable del actor implicado, cuando esté disponible.
- Establecimiento/zona y facción con autoridad.
- Acción relevante (intrusión, ganzuado, robo, intento de noqueo/asesinato).
- Momento y contexto del evento.
- Objetivo u objeto afectado, cuando corresponda.
- Observadores/testigos que realmente pudieron percibir el hecho.
- Evidencia disponible y grado de atribución.
- Estado de detección, estado de delito y respuesta del guardia por separado.
- Estado de persistencia/expiración.

No duplicar el delito nativo, las marcas nativas de objeto robado ni el historial de comercio. Solo conservar correlación y memoria adicionales que el engine no mantenga.

## Ejes independientes

| Eje | Qué responde | No debe significar |
|---|---|---|
| `DetectionOutcome` | ¿Qué sabe el observador sobre el intruso? | Que el jugador cometió un delito. |
| `CrimeAttribution` | ¿Se conoce un delito y se puede atribuir al jugador? | Que todos los guardias o comerciantes lo saben. |
| `GuardResponse` | ¿Qué hace la autoridad local? | Que toda la facción se vuelve hostil automáticamente. |

No crear una cuarta “mega state machine” que mezcle estas dimensiones. Un intruso puede ser identificado sin delito; un testigo puede conocer un robo sin identificar al ladrón; y una agresión requiere una decisión de autoridad separada.

## Flujo funcional y contratos nativos

### 1. Aproximación e intrusión

- Reutilizar primero la ruta nativa de intrusos en `SightSystem/SightCrimes`: para ciertas entradas de jugador en ciudades cerradas o edificios protegidos, Meitou ya genera el delito de Trespassing y memoria de intruso en la squad del observador.
- Observar las transiciones `Pending`/ `Witnessed` de `ICrimeObserver` para enterarse de esa intrusión cuando el motor la reconoce.
- No tratar el evento de trespassing como sustituto de percepción general: no da un score completo de distancia, luz, línea de visión, cobertura ni todos los estados de sospecha.
- La proximidad, postura, oscuridad y visibilidad solo alimentan un modelo propio cuando exista una fuente de percepción soportada.
- Entrar en una zona restringida puede producir sospecha/investigación, pero por sí solo no crea delito adicional ni recompensa.
- Un guardia comercial solo protege el comercio/área que le corresponde.

### 2. Cerradura y obstáculo

- Usar los perfiles de dificultad nativos de puertas, contenedores y jaulas como punto de partida y modificar los registros FCS pertinentes.
- Escalar dificultad según tipo, facción, función y valor protegido; la habilidad debe importar más que las prendas.
- Si existe variabilidad, debe quedar fijada para el desafío/partida y no permitir rerolls triviales al guardar/cargar.
- Verificar si los intentos fallidos, progreso y éxitos de ganzúa vanilla generan eventos observables suficientes. No asumir que `CrimeCode.Burglary` informa cada fallo.
- Un intento fallido solo genera la consecuencia que el motor y los testigos permitan justificar.
- Abrir una cerradura no debe crear varios delitos o avisos por un mismo evento.

### 3. Robo y evidencia

Meitou ya ofrece dos fuentes distintas:

- `IGoodsTakenObserver`: informa las unidades que realmente se movieron o que el robo fue detenido (`Caught`). Incluye transferencias que vanilla no considera delitos.
- `ICrimeObserver`: informa si se registró un delito, si un testigo reaccionó y si se reservó/limpió la recompensa.

Distinguir estos cuatro hechos:

1. El objeto cambió de inventario/contenedor.
2. La acción estaba prohibida por la propiedad o reglas locales.
3. Un observador pudo presenciar el hecho.
4. El observador pudo identificar al actor.

Una toma de objeto no prueba que existiera testigo. Combinar solo evidencias verificadas; nunca inferir culpabilidad por el simple hecho de que un objeto se transfirió.

**Procedencia:** reutilizar `ItemInstance.Mark`/`StolenMark` y `IsStolenFor`, que ya guardan la facción, el personaje y la squad de origen para los controles nativos de robo/venta. `ItemInstance.SetTag(modId, value)` permite un dato adicional por mod, persistente y copiado con el objeto; usarlo solo si hace falta información que el mark nativo no representa. No crear un segundo sistema completo de procedencia.

### 4. Respuesta de la autoridad local

La respuesta utiliza evidencia, autoridad, gravedad y contexto:

- Sin evidencia suficiente: no inventar una persecución.
- Sospecha: investigar o emitir advertencia si existe un camino soportado.
- Delito observado pero no atribuido: responder al incidente sin asignar culpabilidad falsa.
- Delito atribuido: aplicar la consecuencia que corresponda a la autoridad/facción y a la ruta de crimen vanilla.
- Pedir refuerzos solo cuando exista un mecanismo real que lo permita.
- No convertir un incidente de tienda en hostilidad entre facciones ajenas.

### 5. Escape y persistencia

- Salir del edificio no debe borrar automáticamente el conocimiento que conserva un testigo.
- No duplicar la memoria nativa de intruso que ya mantiene la squad del observador.
- Para memoria propia adicional, usar `world.CharacterTags` cuando se trate de un NPC/actor estable o `IModSaveData` cuando se trate de un incidente/ledger del mod.
- La persistencia debe responder: quién sabe el hecho, qué sabe, a quién atribuye, qué autoridad puede actuar y cuándo expira.
- La expiración de sospecha local no limpia automáticamente un delito atribuido, una recompensa o una relación que ya cambió.
- Pagar una recompensa tampoco borra hechos distintos que sigan vigentes.

### 6. Venta del objeto

**Reutilizar el fence nativo antes de crear reglas propias.**

- El motor ya distingue bienes robados mediante `StolenMark` y los evalúa con `Trader.BuysStolen`, el perfil de la tienda y el squad de origen.
- Un comerciante configurado como comprador de robados evita el roll normal para bienes robados fuera de su propia squad; el robo de sus propios miembros sigue siendo arriesgado.
- `Trader.BuysIllegal` gestiona una regla distinta: mercancía ilegal según la cultura local.
- Usar `IModDataPhase.EditData/EditLateData` para ajustar los registros de los fences seleccionados; primero hay que mapear qué registro FCS proporciona el Trader a cada tienda/facción.
- `ITradePriceFilter` puede ajustar el precio con una regla pura basada en el item, cliente y shop squad; no puede rechazar la venta.
- `ITradeObserver` registra deals completados después de que se movieron dinero y mercancía. Una venta rechazada por ser descubierto no produce un deal completado: su señal es el evento de crimen Fencing en `ICrimeObserver`.
- No dar a un comerciante conocimiento global de robos remotos. La regla de aceptación debe surgir de los perfiles nativos de comprador y de las evidencias/contexto que sí posee.

**Bloqueo técnico:** identificar la cadena de registros FCS que configura Trader, compras de robados/ilegales, liquidez y reposición por tienda/facción. No asumir que el flag está directamente en el registro de la facción.

## Escenarios de aceptación de extremo a extremo

| Escenario | Resultado requerido |
|---|---|
| A. Intrusión en área protegida | El sight pass nativo puede generar trespassing/memoria en los casos que cubre; no se inventa una alerta en casos que no cubre. |
| B. Robo no observado | El mark nativo conserva el origen del objeto; no se asigna un testigo ni culpabilidad pública por el hecho de moverlo. |
| C. Robo observado, actor no identificado | Existe conocimiento de que ocurrió un delito; no se atribuye automáticamente al jugador. La autoridad local puede investigar. |
| D. Robo observado y atribuido | Se conserva actor/testigo/facción en el ledger nativo y la respuesta se aplica una sola vez. |
| E. Ganzúa fallida sin testigo | No se inventa una alerta ni un bounty. El comportamiento real debe provenir del resultado observable del motor o permanecer como investigación. |
| F. Venta a fence | El perfil nativo permite comprar robados que no procedan de miembros de su propia squad; el precio/liquidez/repo se balancean sin duplicar el sistema de fencing. |
| G. Venta a comerciante ordinario | Se aplica el roll nativo de fencing; si descubre al vendedor, la venta se rechaza y se observa el crimen Fencing. |
| H. Venta de contrabando | `BuysIllegal` y la cultura del lugar controlan la regla de smuggling por separado del robo. |
| I. Escape y regreso/guardado/carga | Se conserva lo que el motor y el ledger del mod deben recordar; no aparecen testigos, delitos o robos duplicados. |
| J. Facciones ajenas | Guardias y compradores no provocan agresión contra NPC/facciones sin autoridad, relación o participación en el incidente. |

## Orden de implementación

### Gate 0 — Viabilidad técnica

**Confirmado en el engine fijado:**
- [x] Observer de delitos con eventos Pending/Witnessed/Booked/Lapsed/Expired/Cleared.
- [x] Observer de bienes tomados con actor, dueño, facción, site, item record, units y Caught.
- [x] Ruta nativa de trespassing/intruder memory en SightCrimes para ciertos accesos protegidos.
- [x] Marca nativa de objeto robado con owner faction/character/squad y método IsStolenFor.
- [x] Tags adicionales persistentes por item y por character.
- [x] Save sidecar de sistema mediante IModSaveData.
- [x] Filtro de precio pre-venta y observer de transacciones completadas.
- [x] Fences/Smuggling nativos configurados por Trader.BuysStolen y Trader.BuysIllegal.

**Todavía pendiente:**
- [ ] Mapear qué registros FCS proporcionan el Trader a cada tienda/facción objetivo.
- [ ] Verificar qué eventos de delito se emiten por cada tipo de ganzúa vanilla, en especial los fallos.
- [ ] Verificar el pipeline de sospecha/detección que va más allá del trespassing nativo.
- [ ] Auditar AI packages y horarios reales de guardias comerciales.
- [ ] Auditar el widget concreto de las flechas de detección.
- [ ] Auditar stacking de multiplicadores de equipo por slot.

### Gate 1 — Dominio propio mínimo

- [ ] Definir un ledger de incidentes solo para correlación/estado que el juego no conserve; no duplicar el crimen nativo.
- [ ] Usar los eventos nativos de crimen/tomas/ventas para reconstruir la cadena sin inventar testigos.
- [ ] Mantener IDs persistentes para actores y observadores que deban sobrevivir a save/load.
- [ ] Definir perfiles de fences usando Trader.BuysStolen y Trader.BuysIllegal como base, sin reemplazar el sistema nativo.
- [ ] Definir reglas puras para precio, repetición y expiración solo donde el motor no cubra el comportamiento.
- [ ] Probar deduplicación, serialización y restauración del ledger.

### Gate 2 — Adaptadores Meitou

**Primer adaptador incorporado:** `ModEntry` implementa `IModDataPhase` y delega en `ShopTradeDataPhase`. Ajusta seis StringIds candidatos con guardas por existencia, tipo `SQUAD_TEMPLATE`, `is trader` y `vendors`. No fuerza `buys stolen` en Thieves Guild; solo lo desactiva en los dos bares seleccionados. `vendor money` se aplica únicamente a templates con referencia `building`. CI y prueba in-game pendientes.

- [x] Añadir `IModDataPhase` para los primeros perfiles Trader de stock/reposición y dos reglas de bares.
- [ ] Ampliar los cambios FCS a perfiles de cerraduras, guardias y equipo tras auditar sus registros.
- [ ] Registrar un sistema con `ICrimeObserver`, `IGoodsTakenObserver`, `ITradeObserver` y `IModSaveData` solo para correlación y persistencia necesaria.
- [ ] Añadir `ITradePriceFilter` solo cuando un balance de precio requiera lógica contextual.
- [ ] Mantener observadores read-only y aplicar mutaciones por commands/inputs documentados.
- [ ] No implementar un loop de polling sobre todos los NPC o items.

### Gate 3 — Datos y balance

- [ ] Configurar fences seleccionados por perfil/facción y mantener riesgo por bienes robados a su propia squad.
- [ ] Diferenciar seguridad por dueño, guardia comercial, guardia de ciudad y objetivo importante.
- [ ] Configurar perfiles de cerradura por facción, tipo y valor.
- [ ] Auditar multiplicadores de ropa y asesinato en conjunto.
- [ ] Balancear liquidez, reposición y valor del botín contra crafting y progresión.

### Gate 4 — Validación en juego

- [ ] Ejecutar todos los escenarios A–J con guardado/carga.
- [ ] Probar UWE apagado y encendido; no debe ser dependencia.
- [ ] Probar ciudades/facciones neutrales y load orders con otros mods.
- [ ] Exigir CI, RefCheck, package validation y evidencia in-game antes de marcar el slice como terminado.

## Fuera de la primera cadena

El overhaul completo de salarios, viviendas, demanda de todos los NPC y economía de fabricación sigue en backlog opcional. No debe retrasar la primera cadena de robo comercial hasta fence.


## Configuración de datos del comercio

Meitou deriva el perfil de una tienda desde su `SQUAD_TEMPLATE` o `UNIQUE_SQUAD_TEMPLATE`. Un template comercial requiere `is trader` y una o más referencias `vendors`. Los campos relevantes son `vendor money`, `vendors fill total amount`, `vendors refresh time`, `buy mult`, `buys stolen` y `buys illegal`. La composición `squad/leader` y `AI packages` define qué guardias/personajes y rutinas participan.

Esto significa que el fence se debe configurar en el template comercial que realmente crea/abastece a la tienda; no en un supuesto flag global de facción. Las tiendas de edificio y las de squad tienen rutas distintas de stock y dinero.

Los IDs y ejemplos concretos de los ZIP están en [DATA_PROFILE_AUDIT.md](DATA_PROFILE_AUDIT.md). No se aplicarán directamente: primero se comprueba si cada ID existe, su tipo, carga/compatibilidad, ciudad/facción y vínculos de vendor/guardia en el conjunto de datos objetivo.


## Registro nativo de eventos implementado

`ShopIncidentSystem` observa `ICrimeObserver`, `IGoodsTakenObserver` e `ITradeObserver` en un sistema añadido después de la parte de comercio. Conserva los últimos 256 eventos en una bitácora propia, con sidecar `IModSaveData` y `IStateHashed`.

El callback no altera el mundo: solo copia el evento que entrega Meitou. La asignación de `LastingId` se realiza después en `Schedule`, fuera del callback de observador. Los `CharacterId` son referencias locales al mundo actual y se descartan al cargar; se conserva el `LastingId` cuando pudo asignarse antes del guardado. Si el usuario guarda antes del siguiente `Schedule`, el evento permanece en el sidecar, pero esa referencia de personaje queda sin resolver.

**Límite actual:** esto registra la secuencia de eventos, pero todavía no asocia de forma inequívoca una instancia de objeto robada con la venta posterior: `GoodsTaken` y `TradeSale` exponen el ID del record y las unidades, no un identificador de instancia común. La sospecha, la respuesta de guardias y el matching fiable de procedencia siguen pendientes.
