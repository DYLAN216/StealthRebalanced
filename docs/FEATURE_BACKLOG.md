# Backlog funcional inspirado en Realistic Trading y Realistic Thieving

Estas son tareas de diseño/desarrollo incorporadas a Stealth Rebalanced a partir del análisis de los dos mods. No representan funciones ya implementadas.

Las casillas se marcan solo cuando existe implementación, pruebas y validación in-game. El detalle de origen está en [REFERENCE_MOD_ANALYSIS.md](REFERENCE_MOD_ANALYSIS.md).

## Orden de trabajo: primera cadena vertical

No desarrollar estas mecánicas como sistemas inconexos. La primera cadena jugable objetivo es **infiltración comercial → cerradura → robo → evidencia/atribución → guardias → escape/persistencia → fence**. El diseño de esta cadena, sus escenarios y los bloqueos están en [VERTICAL_SLICE_SHOP_INFILTRATION.md](VERTICAL_SLICE_SHOP_INFILTRATION.md).

### P0 — Gate técnico (bloquea runtime)

- [ ] Auditar si Meitou expone percepción de guardias sobre personajes del jugador.
- [ ] Auditar propiedad, zonas restringidas y autoridad local de guardias/comerciantes.
- [ ] Verificar identidad de objetos, apilamiento, transferencias y persistencia de metadatos por instancia.
- [ ] Verificar la relación entre eventos de toma de objetos, testigos y atribución del crimen.
- [ ] Verificar serialización/save-load de memoria de testigos e incidentes.
- [ ] Inspeccionar los FCS records y AI packages de tiendas, cerraduras, guardias y prendas en la versión objetivo.

### P1 — Dominio puro y contratos

- [ ] Diseñar el registro de incidente comercial como agregado de actor, ubicación, acción, testigos, evidencia, atribución, respuesta y expiración.
- [ ] Mantener detección, atribución del delito y respuesta como ejes independientes.
- [ ] Definir procedencia de objetos robados sin depender de nombres de objetos o flags globales.
- [ ] Definir política de comprador por perfil/facción, conocimiento, categoría de objeto, liquidez y reposición.
- [ ] Definir control de repetición por actor/objetivo/establecimiento/acción sin castigo ilimitado.
- [ ] Escribir pruebas puras para los escenarios A–J del documento de la primera cadena.

### P2 — Integración y datos

- [ ] Conectar únicamente los eventos/sistemas que pasen el P0.
- [ ] Implementar perfiles de seguridad de tiendas y cerraduras en datos FCS si el code mod no es el lugar correcto.
- [ ] Implementar la respuesta de guardias sin polling global ni alteración de facciones ajenas.
- [ ] Implementar venta a fences y rechazo contextual de compradores legítimos.
- [ ] Mantener procedencia y consecuencias correctas tras guardar/cargar.

### P3 — Balance transversal

- [ ] Balancear resistencia al noqueo por rol del NPC.
- [ ] Balancear horarios/AI packages comerciales.
- [ ] Auditar acumulación de bonos de sigilo/asesinato.
- [ ] Balancear rentabilidad de botín sin destruir crafting.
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
