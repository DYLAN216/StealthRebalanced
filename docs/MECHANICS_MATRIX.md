# Matriz de mecánicas

Este documento convierte la especificación aprobada en áreas de trabajo verificables. Los objetivos describen el comportamiento deseado; no significan que la mecánica ya esté implementada.

| Área | Objetivos principales | Dependencias técnicas por verificar | Estado |
|---|---|---|---|
| 1. Detección y visibilidad | Distancia, iluminación, oscuridad, postura, movimiento, obstáculos y sospecha en zonas restringidas. | Ruta real de percepción guardia-jugador, visibilidad y consultas espaciales. | Investigación; no hay callback general de detección jugador-guardia confirmado. |
| 2. Ciudades y edificios | Intrusión en comercios, edificios y zonas restringidas; seguridad proporcional al valor; permanencia limitada. | Propiedad, edificios, interiores, facciones, autoridad y zonas restringidas. | Investigación de datos y rutas de juego. |
| 3. Robo y hurto | Probabilidades según testigos, inventarios, contenedores, valor, repetición y consecuencias por fallos. | `IGoodsTakenObserver`, `ICrimeObserver`, `CrimeSystem.StealRoll` y atribución de víctima/actor. | Contratos parciales auditados; integración pendiente. |
| 4. Asesinato y noqueos | Reducir éxito furtivo, proteger objetivos importantes, reaccionar a fallos y evitar intentos infinitos. | Ruta de knockout/asassinato, awareness del objetivo, reacción y relaciones. | Investigación; falta verificar el flujo completo de acciones vanilla. |
| 5. Cerraduras e infiltración | Dificultad por cerradura/valor, variabilidad controlada, jaulas, celdas y ruinas. | `LockSystem.Picking.Step`, `LockSystem.WorkSpot`, registros FCS y progreso vanilla. | Operaciones para acciones personalizadas conocidas; observador general de resultados no confirmado. |
| 6. Guardias | Sospechar, investigar, advertir, pedir refuerzos y escalar sin conflictos entre facciones. | Percepción, objetivos, diálogos, autoridad, refuerzos, facciones y persistencia. | No hay un pipeline completo de guardia confirmado. |
| 7. Equipamiento y progresión | Reducir acumulación excesiva de bonos y mantener valor de especialización y habilidad. | Registros FCS de ropa/armaduras/armas, acumulación de modificadores y límites de estadísticas. | Auditoría de registros pendiente. |
| 8. Interfaz | Quitar flechas obvias y usar indicadores discretos, sin cambiar la detección real. | Widget exacto, datos que consume y extensión visual soportada. | Override del indicador concreto no confirmado. |
| 9. Consecuencias y persistencia | Memoria temporal del intruso, atribución, testigos, consecuencias y relaciones. | Guardado/carga, propiedad de estado, facciones, recompensas y expiración. | Diseño definido; sistema de persistencia y autoridad pendientes de verificar. |

## Modelo conceptual: tres ejes independientes

La implementación debe mantener separados estos conceptos:

### Detección del intruso

`Unaware` → `Suspicious` → `Investigating` → `IdentifiedIntruder`

### Conocimiento y atribución del delito

- `NoCrimeKnown`: no hay un delito conocido.
- `WitnessedButUnattributed`: se conoce un delito, pero no se atribuyó al jugador.
- `AttributedToPlayer`: existe fundamento para atribuirlo al jugador.

### Respuesta del guardia

- `None`: no hay respuesta activa.
- `Warning`: advertencia.
- `CallingForReinforcements`: solicitud de refuerzos.
- `Aggression`: respuesta agresiva.

Estos ejes no son una única máquina de estados lineal. Un personaje puede ser identificado como intruso sin que exista un delito confirmado; un delito puede haber sido presenciado sin que se atribuya al jugador; y la agresión requiere una regla de respuesta independiente.

## Reglas de facción y autoridad

- Solo deben reaccionar los NPC que tengan una razón de autoridad, relación o testimonio para hacerlo.
- Un guardia comercial debe proteger el establecimiento que le corresponde, no perseguir NPC ajenos aleatoriamente.
- La detección no debe generar hostilidad entre facciones sin una transición de crimen/relación válida.
- Las consecuencias deben conservar quién observó el hecho y a quién se atribuyó.
- La expiración de sospecha no debe borrar automáticamente un delito persistente, una recompensa o una relación ya modificada.

## Orden de investigación

1. Confirmar la ruta vanilla de percepción del jugador por guardias y el punto exacto de extensión disponible.
2. Auditar registros FCS de sigilo, asesinato, cerraduras, contenedores y protección de objetivos.
3. Confirmar cómo se crean, atribuyen, presencian y expiran los delitos.
4. Confirmar persistencia segura por personaje, objetivo, facción y guardado.
5. Auditar el widget/indicador de detección sin tocar la simulación.
6. Solo entonces dividir las áreas en PRs pequeños con tests y escenarios in-game.


## Funciones incorporadas desde las referencias

| Función a desarrollar | Referencia | Área del diseño | Requisito de aceptación |
|---|---|---|---|
| Vender objetos robados a compradores clandestinos según perfil/facción | Realistic Trading | 3. Robo y hurto / 9. Consecuencias | Los fences compran; comerciantes ordinarios aplican reglas contextuales sin conocimiento global. |
| Liquidez y reposición distinta para fences y tiendas | Realistic Trading | 3. Robo y hurto | Dinero, categorías de compra y reposición impiden tanto el bloqueo como el farmeo infinito. |
| Reequilibrar valor del botín saqueado frente al crafting | Realistic Trading | 3. Robo y hurto / 7. Equipamiento y progresión | El botín de alto valor no destruye la progresión y el crafting conserva viabilidad. |
| Aumentar resistencia al noqueo de dueños y guardias comerciales | Realistic Thieving | 4. Asesinato y noqueos | Protección por rol, no invulnerabilidad universal. |
| Mejorar rutinas y AI de guardias comerciales | Realistic Thieving | 2. Infiltración / 6. Guardias | Las tiendas no tienen ventanas de sueño triviales ni guardias con rutinas rotas. |
| Perfiles de cerradura por facción, tipo y valor | Realistic Thieving | 5. Cerraduras e infiltración | Diferenciar contenedores, puertas, jaulas y ruinas; skill relevante y variación estable. |
| Auditar acumulación de bonos de sigilo/asesinato en ropa | Realistic Thieving | 7. Equipamiento y progresión | Equipo especializado útil, pero sin hacer infalible al personaje. |
| Evitar duplicación de delito/avisos al forzar cerraduras | Lección de compatibilidad/reportes de Realistic Thieving | 5 / 6 / 9 | Un evento de apertura no genera alertas duplicadas ni spam. |

Detalle y evidencia por versión: [REFERENCE_MOD_ANALYSIS.md](REFERENCE_MOD_ANALYSIS.md). Tareas ejecutables: [FEATURE_BACKLOG.md](FEATURE_BACKLOG.md).
