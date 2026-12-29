# Primera cadena vertical: infiltración comercial hasta la venta del botín

## Objetivo

Implementar una sola experiencia coherente que una los sistemas inspirados en Realistic Thieving, Sneaking is Sus y Realistic Trading:

**entrar en un comercio restringido → levantar sospecha → intentar abrir una protección → robar → generar evidencia y atribución → provocar una respuesta apropiada → escapar → vender el objeto robado.**

La cadena es el primer objetivo de integración. No se debe terminar una mecánica aislada si el siguiente paso de la misma experiencia no puede consumir su resultado.

## Principio de arquitectura: un incidente, varios ejes

La unidad que conecta el flujo es un **incidente** asociado a una ubicación/establecimiento, un actor y una acción. El incidente conserva hechos observables y referencias, no una única etiqueta de “alerta”.

Debe incluir, una vez que el motor permita persistirlo:

- Identidad del actor implicado.
- Establecimiento/zona y facción con autoridad.
- Acción relevante (intrusión, ganzuado, robo, intento de noqueo/asesinato).
- Momento y contexto del evento.
- Objetivo u objeto afectado, cuando corresponda.
- Observadores/testigos que realmente pudieron percibir el hecho.
- Evidencia disponible y grado de atribución.
- Estado de detección, estado de delito y respuesta del guardia por separado.
- Estado de persistencia/expiración.

Los tipos conceptuales actuales son los ejes de ese registro:

| Eje | Qué responde | No debe significar |
|---|---|---|
| `DetectionOutcome` | ¿Qué sabe el observador sobre el intruso? | Que el jugador cometió un delito. |
| `CrimeAttribution` | ¿Se conoce un delito y se puede atribuir al jugador? | Que todos los guardias o comerciantes lo saben. |
| `GuardResponse` | ¿Qué hace la autoridad local? | Que toda la facción se vuelve hostil automáticamente. |

No crear una cuarta “mega state machine” que mezcle estas dimensiones. Un intruso puede ser identificado sin delito; un testigo puede conocer un robo sin identificar al ladrón; y una agresión requiere una decisión de autoridad separada.

## Flujo funcional

### 1. Aproximación e intrusión

- Determinar si la zona es pública, restringida o privada y quién tiene autoridad allí.
- La proximidad, postura, oscuridad y visibilidad alimentan la detección solo si la ruta de percepción del engine lo permite.
- Entrar en una zona restringida puede producir sospecha/investigación, pero por sí solo no crea un delito ni una recompensa.
- Un guardia comercial solo protege el comercio/área que le corresponde.

### 2. Cerradura y obstáculo

- Elegir dificultad según tipo (puerta, contenedor, jaula/celda), facción, función y valor protegido.
- La habilidad debe importar más que un conjunto de prendas.
- Si existe variabilidad, debe quedar fijada para el desafío/partida y no permitir rerolls triviales al guardar/cargar.
- Un intento fallido solo genera la consecuencia que el motor y los testigos permitan justificar.
- Abrir una cerradura no debe crear varios delitos o avisos por un mismo evento.

### 3. Robo y evidencia

Distinguir cuatro hechos que no son intercambiables:

1. El objeto cambió de inventario/contenedor.
2. La acción estaba prohibida por la propiedad o reglas locales.
3. Un observador pudo presenciar el hecho.
4. El observador pudo identificar al actor.

`IGoodsTakenObserver` puede informar una toma de objeto, pero no prueba por sí solo que existiera testigo. `ICrimeObserver` informa transiciones de delito/recompensa, pero no es un sensor de percepción en vivo. La integración debe combinar solo evidencias verificadas; nunca inferir testigos o culpabilidad por el simple hecho de que un objeto se transfirió.

### 4. Respuesta de la autoridad local

La respuesta utiliza evidencia, autoridad, gravedad y contexto:

- Sin evidencia suficiente: no inventar una persecución.
- Sospecha: investigar o emitir advertencia si existe un camino soportado.
- Delito observado pero no atribuido: responder al incidente sin asignar culpabilidad falsa.
- Delito atribuido: aplicar la consecuencia que corresponda a la autoridad/facción y a la ruta de crimen vanilla.
- Pedir refuerzos solo cuando exista un mecanismo real que lo permita.
- No convertir un incidente de tienda en hostilidad entre facciones ajenas.

### 5. Escape y persistencia

Salir del edificio no debe borrar automáticamente el conocimiento que conserva un testigo. Tampoco debe existir memoria global e infinita.

La persistencia debe responder:

- ¿Quién sabe del incidente?
- ¿Qué hecho conoce?
- ¿A quién se lo atribuye?
- ¿Qué autoridad puede actuar?
- ¿Cuánto tiempo conserva esa información?
- ¿Qué queda registrado en el guardado y qué expira?

La expiración de sospecha local no debe limpiar automáticamente un delito atribuido, una recompensa o una relación que ya cambió. Pagar una recompensa tampoco debe eliminar hechos distintos que sigan vigentes.

### 6. Venta del objeto

La venta consume la procedencia del objeto y el conocimiento del comprador, no solo su precio:

- Un **fence/mercado negro** puede aceptar categorías de bienes robados según su perfil y política.
- Un comerciante legítimo puede rechazar bienes robados cuando la regla de conocimiento/mercado lo justifique.
- Un vendedor distante no debe conocer mágicamente un robo que nadie le comunicó.
- Liquidez, categorías de compra y reposición varían por perfil de comprador.
- El precio de reventa debe impedir el farmeo infinito y no destruir la economía de objetos fabricados.
- La venta no borra el incidente original ni la evidencia que todavía tenga una autoridad.

**Bloqueo técnico:** antes de elegir cómo se marca un objeto como robado, verificar si Meitou permite adjuntar/persistir procedencia por instancia, si los objetos apilados comparten identidad y qué API de inventario/guardado está soportada. No sustituir esto por una marca global o por el nombre del objeto.

## Escenarios de aceptación de extremo a extremo

| Escenario | Resultado requerido |
|---|---|
| A. Robo no observado | El objeto puede tener procedencia robada, pero no se asigna testigo ni culpabilidad pública. Un fence puede aceptar el objeto; un comerciante ordinario no recibe conocimiento global mágico. |
| B. Robo observado, actor no identificado | Existe conocimiento de que ocurrió un delito; no se atribuye automáticamente al jugador. La autoridad local puede investigar. |
| C. Robo observado y atribuido | Se conserva el actor, testigo, establecimiento y autoridad. La respuesta y las consecuencias se aplican una sola vez. |
| D. Ganzúa fallida sin testigo | No se inventa una alerta ni un bounty. La dificultad y los límites de repetición siguen aplicándose. |
| E. Ganzúa/robo presenciado | La sospecha puede escalar a investigación/advertencia; no se generan eventos criminales duplicados. |
| F. Escape y regreso | Salir no borra los hechos conocidos por testigos; información temporal expira con reglas y límites definidos. |
| G. Venta lejos del comercio | El fence aplica política clandestina; un comprador legítimo solo conoce la procedencia si el modelo de mercado lo justifica. |
| H. Guardado/carga | Incidente, evidencia, atribución y procedencia conservan el estado necesario; no aparecen testigos, delitos o robos duplicados. |
| I. Repetición de intentos | Repetir sobre el mismo objetivo/establecimiento no permite rerolls gratuitos ni castigos globales sin evidencia. |
| J. Facciones ajenas | Guardias y compradores no provocan agresión contra NPC/facciones sin autoridad, relación o participación en el incidente. |

## Orden de implementación

### Gate 0 — Viabilidad técnica (bloqueante)

- [ ] Verificar un camino soportado de percepción guardia → jugador y la información real que expone.
- [ ] Verificar propiedad, zonas restringidas y autoridad de guardias comerciales.
- [ ] Verificar identidad/propiedad de instancias de objetos, apilamiento, transferencia y persistencia.
- [ ] Verificar cómo se obtienen testigos y cómo se atribuye un crimen en vanilla.
- [ ] Verificar save/load para estado de incidentes y conocimiento de NPC/facción.
- [ ] Inspeccionar registros FCS de tiendas, AI packages, cerraduras y equipo para la versión objetivo.
- [ ] Confirmar qué cambios pueden hacerse en un code mod y cuáles requieren registros de datos.

### Gate 1 — Núcleo determinista sin dependencia del engine

- [ ] Definir contratos puros para incidente, evidencia, atribución, decisión de respuesta y procedencia.
- [ ] Implementar deduplicación de un evento cuando exista una identidad estable verificable.
- [ ] Implementar decisiones puras de política de comprador, precios/aceptación y repetición, con datos suministrados por adaptadores.
- [ ] Probar la matriz completa de escenarios A–J sin llamar al engine.

### Gate 2 — Adaptadores Meitou

- [ ] Conectar únicamente observadores y sistemas confirmados en el Gate 0.
- [ ] Mantener los observadores de eventos read-only; aplicar mutaciones mediante la fase documentada.
- [ ] Integrar procedencia y persistencia solo mediante el mecanismo soportado y probado.
- [ ] No simular percepción/AI de guardias con polling global o barridos de todos los NPC.

### Gate 3 — Datos y balance

- [ ] Configurar perfiles FCS para puertas, contenedores, jaulas, ruinas, tiendas y guardias comerciales.
- [ ] Auditar multiplicadores de ropa y asesinato en conjunto.
- [ ] Balancear fences, liquidez y reposición contra crafting y progresión.

### Gate 4 — Validación en juego

- [ ] Ejecutar todos los escenarios A–J con guardado/carga.
- [ ] Probar UWE apagado y encendido; no debe ser dependencia.
- [ ] Probar ciudades/facciones neutrales y load orders con otros mods.
- [ ] Exigir CI, RefCheck, package validation y evidencia in-game antes de marcar el slice como terminado.

## Fuera de la primera cadena

El overhaul completo de salarios, viviendas, demanda de todos los NPC y economía de fabricación sigue en backlog opcional. No debe retrasar la primera cadena de robo comercial hasta fence.
