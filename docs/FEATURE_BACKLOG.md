# Backlog funcional inspirado en Realistic Trading y Realistic Thieving

Estas son tareas de diseño/desarrollo incorporadas a Stealth Rebalanced a partir del análisis de los dos mods. No representan funciones ya implementadas.

Las casillas se marcan solo cuando existe implementación, pruebas y validación in-game. El detalle de origen está en [REFERENCE_MOD_ANALYSIS.md](REFERENCE_MOD_ANALYSIS.md).

## Orden de trabajo: primera cadena vertical

La primera experiencia objetivo es **infiltración comercial → cerradura → robo → evidencia/atribución → guardias → escape/persistencia → fence**. El diseño y los contratos nativos confirmados están en [VERTICAL_SLICE_SHOP_INFILTRATION.md](VERTICAL_SLICE_SHOP_INFILTRATION.md) y [API_AUDIT.md](API_AUDIT.md).

### P0 — Auditoría restante

- [ ] Mapear los registros FCS que proporcionan el Trader a cada tienda/facción objetivo y cómo se establece `BuysStolen` / `BuysIllegal`.
- [ ] Confirmar qué eventos de delito se emiten por cada fase de ganzúa vanilla, en especial los fallos.
- [x] Definir y probar un tracker puro con acumulación, decaimiento e histéresis.
- [x] Confirmar la superficie pública de exposición de sigilo de Meitou v0.59.2 (`StealthWatcher`, `StealthExposure`, `SenseBlock`, `AggroSystem.Spotted`).
- [x] Implementar un adaptador read-only de exposición reciente con LastingIds, límite, expiración, hash y sidecar.
- [ ] Clasificar los observadores nativos por rol de seguridad, autoridad, facción y establecimiento.
- [ ] Delimitar e integrar la política de sospecha que excede la percepción nativa de Meitou.
- [ ] Identificar AI packages/horarios y datos de protección de guardias comerciales.
- [ ] Identificar el widget exacto de flechas de detección.
- [ ] Completar auditoría de multiplicadores de equipo/slots y acumulación.

**Ya confirmado y no debe reimplementarse:** ICrimeObserver, IGoodsTakenObserver, SightCrimes para casos específicos de trespassing, ItemInstance.StolenMark/IsStolenFor, ItemInstance.SetTag, CharacterTags, IModSaveData, ITradePriceFilter, ITradeObserver y el fence/smuggling nativo.

### P1 — Dominio propio y correlación

- [x] Añadir una bitácora acotada de eventos nativos para correlación futura, sin duplicar el ledger de delitos ni la procedencia de objetos.
- [x] Registrar los eventos nativos de crimen/tomas/ventas sin inferir testigos; enlazar objetos individuales sigue pendiente porque los eventos no comparten un ID de instancia.
- [x] Promover referencias de personajes a LastingIds en la fase serial Schedule; los CharacterIds transitorios no se reutilizan tras cargar.
- [ ] Definir perfiles de fences usando Trader.BuysStolen y Trader.BuysIllegal como base, sin reemplazar el sistema nativo.
- [ ] Definir reglas puras para precio, repetición y expiración solo donde el motor no cubra el comportamiento.
- [x] Probar serialización/restauración, formato desconocido y límite de 256 eventos; deduplicación semántica de incidentes sigue pendiente.

### P2 — Datos y adaptadores

- [x] Añadir la primera `IModDataPhase` acotada para reposición/stock de templates Thieves Guild y compra de robados en dos bares concretos; guardas por StringId, tipo y rol Trader.
- [ ] Extender `IModDataPhase` a perfiles de cerraduras, guardias y equipo después de auditar esos registros.
- [x] Registrar ShopIncidentSystem con ICrimeObserver, IGoodsTakenObserver, ITradeObserver, IModSaveData e IStateHashed.
- [ ] Usar ITradePriceFilter solo para ajustes de precio; no como bloqueo de venta.
- [ ] Mantener observadores read-only y aplicar cambios de gameplay por commands/inputs.
- [x] No implementar barridos globales de NPC o inventarios: el adaptador solo recorre personajes del jugador y sus listas nativas de Watchers.
- [ ] Conectar la evidencia nativa con el tracker solo después de resolver autoridad, rol y contexto; `Detected` no prueba por sí solo intrusión ni crimen.

### P3 — Balance y validación

- [ ] Confirmar in-game los flags nativos `buys stolen` de cada template Thieves Guild y configurar perfiles de fence por facción si los datos base no los habilitan; mantener la detección de bienes robados de su propia squad.
- [ ] Balancear resistencia al noqueo y rutinas de seguridad por rol.
- [ ] Balancear cerraduras por facción, tipo y valor.
- [ ] Auditar acumulación de bonos de sigilo/asesinato.
- [ ] Balancear botín, liquidez y reposición contra crafting.
- [ ] Validar la cadena completa con UWE activado/desactivado y varios load orders.

## A. Botín robado, fences y economía clandestina

Referencia principal: **Realistic Trading**.

- [ ] Diseñar un modelo de procedencia del objeto: legítimo, robado, saqueado o recuperado, sin asumir que todo objeto transferido es un delito.
- [ ] Definir políticas de comprador por perfil/facción: comercio legítimo, outlaw, fence/mercado negro y compradores especializados.
- [ ] Permitir que compradores clandestinos acepten objetos robados; evaluar Tech Hunters y facciones outlaw mediante reglas explícitas, no excepciones dispersas.
- [ ] Impedir la venta a comerciantes ordinarios cuando exista una razón local para rechazar el objeto, sin darles conocimiento global mágico de robos ocurridos lejos.
- [ ] Dar a los fences liquidez y categorías de compra suficientes para que la venta clandestina sea viable.
- [ ] Balancear dinero, inventario y tiempo de reposición por tipo de vendedor.
- [ ] Reducir la rentabilidad del botín de cuerpos, ruinas y objetos de alto valor cuando el jugador puede obtenerlos sin coste de fabricación.
- [ ] Evitar que la reventa de objetos robados o saqueados sea un bucle infinito de dinero.
- [ ] Mantener separada la economía de objetos fabricados por el jugador, salvo exploits concretos demostrados por pruebas.
- [ ] Evaluar, como subsistema opcional posterior, la demanda de NPC y los presupuestos de compra de puestos comerciales; no bloquear el primer alcance del mod con un overhaul económico general.

**Criterios de aceptación:** el jugador puede vender botín en un mercado clandestino coherente; los comerciantes no actúan con conocimiento imposible; los fences pueden comprar cantidades razonables; el botín no supera de forma absurda la progresión económica; crafting conserva un camino viable.

## B. Protección de comercios y resistencia al noqueo

Referencia principal: **Realistic Thieving**.

- [ ] Identificar roles de seguridad: dueño, comerciante, guardia de tienda, guardia de ciudad y NPC importante.
- [ ] Ajustar la resistencia al noqueo según el rol, experiencia, protección y relevancia del objetivo.
- [ ] Hacer que los comercios importantes cuenten con seguridad suficiente sin volver invulnerables a sus ocupantes.
- [ ] Auditar las estadísticas y equipo que afectan al noqueo/assassination; no copiar un único bloque de estadísticas a todos los guardias.
- [ ] Verificar cuándo un intento fallido es percibido y qué reacción legítima puede producir.

**Criterios de aceptación:** los guardias comerciales son un obstáculo real; un especialista puede superarlos con preparación; los NPC comunes no reciben artificialmente el mismo nivel de protección; un intento fallido no provoca una guerra de facciones sin testigo ni atribución.

## C. Rutinas y AI de guardias de tiendas

Referencia declarada por **Realistic Thieving**; el ZIP analizado muestra referencias a AI packages, pero no permite confirmar una tabla completa de horarios.

- [ ] Inspeccionar los AI packages y horarios reales de tiendas y guardias en la versión objetivo.
- [ ] Hacer menos explotables los ciclos de sueño/ausencia cuando la estructura del juego permita modificarlos.
- [ ] Asegurar que el guardia tenga un rol defensivo claro dentro del comercio y cubra accesos relevantes.
- [ ] Evitar que dos guardias abandonen simultáneamente una zona crítica por una rutina idéntica.
- [ ] Comprobar compatibilidad con cambios de ciudades, tiendas y squads de otros mods.

**Criterios de aceptación:** no existe una ventana horaria universal que convierta todos los comercios en botín gratis; las rutinas siguen siendo legibles y no generan NPC atascados ni guardias omnipresentes.

## D. Cerraduras, puertas, jaulas y ruinas

Referencia principal: **Realistic Thieving**.

- [ ] Crear perfiles de dificultad por facción y contexto: comercio, edificio importante, prisión, facción tecnológica, ruinas y zonas abandonadas.
- [ ] Diferenciar cerraduras de contenedores, puertas y jaulas/celdas.
- [ ] Escalar la seguridad con el valor del botín y la importancia del lugar.
- [ ] Introducir variabilidad acotada en la dificultad de cerraduras, especialmente en ruinas antiguas.
- [ ] Garantizar que la variación sea estable para un mismo registro/partida y no pueda rerollearse gratuitamente mediante save/load.
- [ ] Hacer que la habilidad de ganzuado sea el factor central y que la dificultad extrema pueda requerir volver más tarde.
- [ ] Auditar el significado real de cualquier límite mínimo de probabilidad antes de fijarlo; el valor 6.0 del ZIP es solo una referencia de ese snapshot.
- [ ] Verificar que un fallo no cree delitos duplicados, mensajes infinitos ni alarmas sin testigo.

**Criterios de aceptación:** las cerraduras comunes siguen siendo abordables; botín valioso y ruinas tienen protección superior; la habilidad crea progreso medible; la aleatoriedad no permite exploits de recarga.

## E. Bonificaciones de ropa y especialización

Referencia secundaria: **Realistic Thieving** y la referencia UWE ya aprobada en el diseño.

- [ ] Inventariar prendas con modificadores de sigilo y asesinato.
- [ ] Medir los bonos combinados de todas las ranuras y su acumulación con habilidades.
- [ ] Identificar objetos o combinaciones que vuelven el sigilo prácticamente infalible.
- [ ] Reequilibrar solo los excesos demostrados: no eliminar la identidad de las prendas especializadas.
- [ ] Mantener una diferencia útil entre equipo de sigilo, equipo de asesinato y protección general.
- [ ] Probar personajes de habilidad baja, media y alta con y sin equipo especializado.

**Criterios de aceptación:** el equipo complementa la habilidad, no la reemplaza; especializarse conserva ventajas visibles; ninguna combinación elimina todo riesgo.

## F. Integración con sospecha, crimen y consecuencias

- [ ] Conectar los resultados de robo/noqueo/ganzúa solo a eventos de Meitou verificados.
- [ ] Distinguir actividad sospechosa, delito observado, autor identificado y respuesta del guardia.
- [ ] No crear bounty o agresión global por un evento que nadie presenció ni pudo atribuir.
- [ ] Mantener consecuencias coherentes al salir de la tienda, escapar o volver más tarde.
- [ ] Evitar avisos repetidos al abrir una misma cerradura o procesar varias veces el mismo evento.
- [ ] Probar vendedores, guardias, facciones neutrales, outlaws y Tech Hunters sin hostilidad accidental entre facciones.

## G. Límites de portabilidad

- [ ] Reimplementar la lógica con API y datos documentados de Meitou.
- [ ] No portar los registros FCS ni sus IDs directamente.
- [ ] No copiar assets ni declarar dependencias de Realistic Trading, Realistic Thieving o UWE.
- [ ] Mantener el mod independiente y probarlo con UWE desactivado y activado.
- [ ] Mantener estos elementos como investigación hasta demostrar una ruta Meitou soportada.

## Fuera del alcance inicial

Los cambios generales de coste de vivienda, salarios de todos los NPC y toda la economía de fabricación forman parte del alcance amplio de Realistic Trading, pero no son necesarios para el núcleo de sigilo. Solo se incorporarán si una prueba demuestra que afectan directamente el mercado de objetos robados o la progresión de infiltración.


## H. Perfiles FCS de tiendas y guardias — siguiente entrega de datos

La forma real de los perfiles comerciales está en [DATA_PROFILE_AUDIT.md](DATA_PROFILE_AUDIT.md).

- [ ] Inventariar los `SQUAD_TEMPLATE` y `UNIQUE_SQUAD_TEMPLATE` del juego objetivo que tengan `is trader` y `vendors`.
- [ ] Mapear por `StringId` cada tienda prioritaria, su town/faction, sus vendor lists, su composición `squad/leader` y AI packages.
- [ ] Registrar el estado original de `buys stolen` y `buys illegal` antes de cambiarlo; no asumir su valor a partir del nombre del comerciante.
- [ ] Definir perfiles propios para fence, tienda normal, bar y comercio de alto valor.
- [ ] Configurar liquidez de fences y reposición por perfil; diferenciar tienda de edificio (`vendor money`) de tienda de squad (bolsa derivada del stock).
- [ ] Auditar el coste y la cobertura de cada `VENDOR_LIST`; no ampliar todo el catálogo sin balance.
- [ ] Mapear los guards asociados a cada template, sus Stats, equipo y AI packages.
- [ ] Aplicar solo overrides sobre records existentes y comprobados mediante `IModDataPhase`.
- [ ] Añadir tests que fallen de forma explícita cuando un record esperado no existe o cambió de tipo, sin editar otro registro por coincidencia de nombre.

