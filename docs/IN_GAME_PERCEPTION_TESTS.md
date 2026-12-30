# Validación in-game del adaptador de percepción

## Objetivo

Validar que `GuardPerceptionSystem` registra fielmente la exposición nativa de Meitou sin alterar percepción, sigilo, delitos ni comportamiento de los NPC.

Esta prueba es un gate manual. Los tests automatizados del journal no sustituyen la ejecución dentro del juego.

## Preparación

- Usar una build de Stealth Rebalanced que incluya el adaptador de percepción.
- Probar primero en una partida de prueba y conservar un save previo.
- Desactivar otros mods que alteren sigilo, percepción o IA durante la primera pasada.
- Elegir un personaje controlado por el jugador y al menos un NPC observador.
- Si es posible, usar una zona abierta y repetir después dentro de un edificio/comercio.
- Activar logs de Meitou y conservar el log de la sesión.

No cambiar umbrales, coeficientes ni comportamiento vanilla durante estas pruebas.

## Casos

### P01 — Noticed nativo

1. Acercar al personaje del jugador a un NPC hasta que Meitou produzca exposición `Noticed`.
2. Mantener la situación brevemente y alejarse.
3. Revisar la captura del journal.

**Esperado:** aparece una entrada para el par observador-objetivo con exposición `Noticed`, IDs estables y tick de observación válido. El mod no provoca una respuesta nueva del NPC.

### P02 — Detected por percepción normal

1. Repetir la aproximación hasta que el juego complete la detección nativa.
2. Confirmar en el comportamiento/UI nativos que la detección ocurrió.
3. Revisar el journal.

**Esperado:** la entrada conserva `Detected`. Registrar por separado el valor público `SpotMeterFull`; no asumir que ambos datos siempre serán equivalentes.

### P03 — Forced Notice

1. Provocar una situación controlada que genere un `Notice` forzado del motor (por ejemplo, una reacción nativa de alarma, diálogo o ataque).
2. Revisar la exposición registrada.

**Esperado:** si Meitou añade un watcher `Detected`, el adaptador lo conserva como exposición nativa. No lo clasifica por sí solo como detección visual, intrusión ni delito.

### P04 — Expiración

1. Generar una entrada `Noticed` o `Detected`.
2. Romper contacto y esperar más que la ventana nativa del watcher.
3. Revisar el journal después de la expiración.

**Esperado:** la entrada desaparece al superar la ventana calculada a partir de `AggroSystem.WatcherSeconds` y `World.TickSeconds`. No se mantiene como memoria larga de sospecha.

### P05 — Varios observadores

1. Hacer que dos NPC observen al mismo personaje del jugador.
2. Repetir con dos personajes del jugador, si el escenario lo permite.
3. Revisar las entradas.

**Esperado:** cada pareja observador-objetivo se conserva de forma independiente; una observación nueva actualiza solo su pareja. No se mezclan facciones ni identidades.

### P06 — Save/load

1. Generar al menos una observación.
2. Guardar mientras la entrada aún está dentro de su ventana.
3. Cargar y revisar el sidecar/journal.
4. Repetir guardando inmediatamente después de provocar la observación.

**Esperado:** las entradas que llegaron a persistirse conservan LastingIds y hechos nativos. Si el motor no permitió asignar un LastingId durante la captura, el sample se omite y se intenta de nuevo en el siguiente tick serial; no debe producirse una excepción.

### P07 — No regresión vanilla

Repetir un escenario de sigilo con el mod activado y desactivado, manteniendo iguales partida, personajes, equipo y condiciones.

**Esperado:** el mod no cambia el resultado nativo de detección, el movimiento/aggro del NPC, los delitos ni las relaciones entre facciones. La diferencia debe limitarse al registro interno del adaptador.

## Evidencia que conviene guardar

Para cada caso registrar:

- Versión exacta de Meitou y commit/build del mod.
- Save usado y zona del mapa.
- NPC observador y personaje objetivo.
- Resultado visible en el juego.
- Registro del journal: exposición, tick, LastingIds, facciones, SenseEntry, Seen, Heard y SpotMeterFull.
- Extracto del log si hubo error o discrepancia.

## Criterio de aprobación

El adaptador se considera validado solo si P01–P07 pasan y no aparece ninguna excepción ni cambio observable en el comportamiento vanilla.

Si un caso no puede provocarse de forma reproducible, marcarlo como **no verificado**; no convertir una suposición en resultado aprobado.

## Límites de interpretación

- `Detected` no demuestra por sí solo que se completó el spot meter visual: puede proceder de un Notice forzado.
- `SenseBlock` ausente o sin entrada no demuestra que el NPC nunca percibió al objetivo.
- `Watchers` es una superficie temporal de exposición, no un historial completo de percepción ni de sonidos.
- Este adaptador no clasifica roles de guardias, no atribuye delitos y no ordena respuestas de IA.
