# Guía de pruebas de usuario — Stealth Rebalanced

## Qué valida esta build

Esta build contiene logging de diagnóstico para el adaptador de percepción nativa. No implementa todavía el sistema completo de sospecha, investigación, atribución ni respuesta de guardias.

El adaptador es de solo lectura: observa la exposición que Meitou ya calculó. No modifica probabilidades de sigilo, visión, spot meter, delitos, relaciones, agresividad ni decisiones de IA.

## Preparación de la sesión

1. Hacer una copia del save que se va a usar. No usar la única partida importante.
2. Activar Stealth Rebalanced y mantener desactivados otros mods que cambien sigilo/percepción/IA durante la primera prueba.
3. Iniciar Meitou y cargar la partida.
4. Localizar el log de la versión ejecutada: `%LOCALAPPDATA%\Meitou\versions\<version>\log.txt`.
5. Buscar el prefijo `[SR][Perception]`.
6. Anotar la versión de Meitou, la build del mod, el save y la zona probada.

No hace falta activar ninguna opción del menú. El logging está habilitado en esta build de diagnóstico.

## Pruebas como usuario

### U01 — El mod carga y el adaptador arranca

- Arrancar el juego con el mod activado.
- Cargar una partida.
- Confirmar que el juego llega al mundo y se puede jugar normalmente.
- Revisar el log.

**Esperado:** una línea `[SR][Perception] Diagnostic adapter initialized... Read-only sampling is ACTIVE` y después líneas `HEARTBEAT`. Si aparece `AggroSystem was not found`, el adaptador no está funcionando y hay que detener la prueba.

### U02 — NPC no observa al jugador

- Mantener al personaje lejos de NPCs y fuera de situaciones de alarma.
- Esperar al menos 20 segundos de juego.

**Esperado:** heartbeat con `playerTargets` mayor que cero, pero `watcherEntries=0` y `activePairs=0` (si no hubo observaciones previas). Esto demuestra que el sistema está ejecutándose sin inventar observaciones.

### U03 — Un NPC nota al jugador

- Acercarse a un NPC hasta que el juego muestre/comunique que lo ha notado, sin atacar ni activar una alarma.
- Alejarse y repetir una vez.

**Esperado:** una línea `[NEW]` con `exposure=Noticed` o el nivel nativo que realmente haya emitido Meitou. No se exige que cada aproximación produzca Noticed: registrar lo que el juego haga.

### U04 — Detección completa

- Repetir la aproximación hasta provocar una detección normal.
- Comprobar la reacción vanilla del NPC.
- Buscar `exposure=Detected` y revisar `spotMeterFull`.

**Esperado:** el log conserva ambos datos por separado. No asumir que Detected siempre significa spot meter completo.

### U05 — Varios NPC observan al mismo personaje

- Acercarse a un grupo de NPCs en condiciones donde más de uno pueda observar al personaje.
- Revisar las líneas NEW/UPDATE.

**Esperado:** pares de IDs de observador distintos para el mismo target. No se deben mezclar observadores.

### U06 — Dos personajes controlados por el jugador

- Si la partida tiene dos personajes del jugador, provocar observaciones sobre ambos.
- Revisar el campo target.

**Esperado:** cada target mantiene pares independientes. Si no se puede provocar de forma fiable, marcar como no verificado.

### U07 — Expiración

- Provocar Noticed o Detected.
- Romper contacto y esperar más de cuatro segundos de tiempo de juego.
- Revisar el log.

**Esperado:** una línea `[EXPIRE]` cuando se elimina una entrada que salió de la ventana nativa. La memoria no debe permanecer indefinidamente.

### U08 — Guardar y cargar

- Provocar una observación.
- Guardar mientras esté reciente.
- Cargar el save.
- Revisar la línea `[LOAD] restoredPairs=...`.

**Esperado:** el mod carga sin error. El número puede ser cero si la observación expiró antes de persistirse o si el guardado ocurrió antes de que se asignara una identidad estable; registrar el caso, no forzar una interpretación.

### U09 — No regresión del juego

Comparar el mismo escenario con Stealth Rebalanced activado y desactivado, usando una copia del save y condiciones lo más iguales posible.

Comprobar:
- El NPC detecta al jugador en las mismas condiciones.
- La reacción vanilla no cambia.
- No aparecen delitos o recompensas nuevos por activar el mod.
- No cambia la hostilidad de facciones.
- No hay caída importante de rendimiento ni spam excesivo de logs.

**Esperado:** ninguna diferencia de gameplay atribuible al adaptador. El cambio debe limitarse al registro de datos.

## Cómo interpretar el log

| Prefijo | Significado |
|---|---|
| `[SR][Perception] Diagnostic adapter initialized` | El sistema se construyó y encontró AggroSystem. |
| `[HEARTBEAT]` | El sistema está ejecutando SlowWorld y muestra un resumen periódico. |
| `[NEW]` | Se almacenó por primera vez una pareja observador-objetivo. |
| `[UPDATE]` | Se actualizó una pareja con una observación más reciente. |
| `[EXPIRE]` | Se quitaron observaciones fuera de la ventana nativa. |
| `[LOAD]` | Se restauró el journal del save. |
| `[ERROR]` | AggroSystem no está disponible; el adaptador no puede muestrear. |

Campos importantes:
- `observer` / `target`: LastingIds estables; sirven para reconocer la misma pareja entre líneas.
- `exposure`: nivel nativo Noticed/Detected.
- `seen` / `heard`: hechos de la SenseEntry actual, no un historial completo.
- `spotMeterFull`: booleano nativo; no es el progreso numérico.
- `activePairs`: cantidad de parejas que conserva el journal dentro de su ventana.
- `missingLastingIds`: muestras omitidas porque no se pudo obtener una identidad persistente en ese tick.
- `unresolvedObservers`: referencias de observador que no se pudieron resolver.

## Qué enviar para revisar una prueba

Enviar:
1. El `log.txt` completo de esa sesión o, como mínimo, todas las líneas `[SR][Perception]` junto con unas 30 líneas anteriores/posteriores a cualquier error.
2. Qué hiciste en el juego, en qué orden y qué esperabas que ocurriera.
3. Versión exacta de Meitou y build/commit del mod.
4. Si el comportamiento observado fue normal, inesperado o produjo un error.

No editar los logs antes de enviarlos. Si compartís el log completo, revisá primero si contiene datos personales o rutas que no quieras compartir.

## Criterio de aprobación de esta build

La build pasa la validación de diagnóstico si:
- Arranca sin errores.
- El heartbeat aparece y sus contadores tienen sentido.
- Las observaciones del log coinciden con las situaciones provocadas.
- Las entradas expiran.
- Save/load no produce errores.
- El comportamiento vanilla permanece igual.

Esta aprobación valida únicamente el adaptador de percepción y su instrumentación. No significa que el overhaul de sigilo esté terminado.
