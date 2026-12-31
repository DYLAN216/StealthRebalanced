# Plan de pruebas y criterios de aceptación

La especificación de [DESIGN_SPEC.md](DESIGN_SPEC.md) define el resultado deseado. Este plan define qué debe demostrarse antes de considerar cada área terminada.

## Pruebas automatizadas actuales

- El manifiesto identifica la clase de entrada, ID, API y versión mínima.
- La primera entrada de novedades coincide con la versión del manifiesto.
- El modelo puro de sospecha limita sus resultados, es determinista y responde de forma monotónica a habilidad, cobertura y distancia.
- La descripción del Workshop cumple las restricciones VDF del template.
- No se reclaman números de task types o dialogue codes sin bloque asignado.
- Los tipos conceptuales separan detección, atribución del delito y respuesta del guardia.
- El journal de percepción conserva una única lectura reciente por pareja con LastingIds, limita su capacidad, expira fuera de la ventana nativa y valida el formato de guardado.

## Criterios de aceptación por área

### 1. Detección y visibilidad

- Comparar la misma situación con distinta distancia, iluminación, oscuridad y cobertura.
- Comparar de pie, agachado, quieto y en movimiento.
- Verificar que los obstáculos reducen visibilidad sin garantizar invisibilidad absoluta.
- Comprobar que la habilidad experta mejora opciones sin hacer imposible la detección.

### 2. Infiltración en ciudades y edificios

- Comparar áreas públicas, restringidas, comerciales, residenciales e importantes.
- Comprobar que entrar furtivamente no vuelve automáticamente seguro un comercio.
- Verificar que la seguridad sea proporcional al tipo/valor del edificio.
- Comprobar que permanecer en una zona restringida pueda generar investigación y consecuencias.

### 3. Robo y hurto

- Comparar robo delante de cero, uno o varios observadores.
- Comparar inventarios, contenedores protegidos y objetos de distinto valor.
- Confirmar qué evento representa un objeto tomado y qué evento representa un delito.
- Verificar penalización de intentos fallidos y límites de repetición en un establecimiento.
- Verificar actor, víctima, testigos y atribución sin falsos positivos.

### 4. Asesinato y noqueos

- Comparar objetivos comunes, importantes, comerciantes y guardias.
- Comparar habilidad, awareness, protección y equipo del atacante/objetivo.
- Verificar reacción ante intento fallido y límites de repetición sobre el mismo objetivo.
- Confirmar que el fallo no produce consecuencias globales sin testigo ni atribución.

### 5. Cerraduras e infiltración

- Comparar cerraduras simples, contenedores valiosos, jaulas, celdas y ruinas.
- Comparar personajes con diferente habilidad y equipamiento.
- Confirmar variabilidad controlada y que los intentos no sean idénticos en todos los casos.
- Verificar que un personaje de bajo nivel no pueda resolver todo solo por equipamiento.

### 6. Comportamiento de los guardias

- Comprobar secuencia de sospecha, investigación, advertencia y posible agresión.
- Verificar que puedan solicitar refuerzos solo cuando la autoridad/contexto lo permita.
- Verificar que guardias comerciales atiendan a intrusos en su establecimiento.
- Comprobar que no persigan NPC aleatorios ni ataquen a facciones no implicadas.
- Probar facciones neutrales, aliadas y hostiles.

### 7. Equipamiento y progresión

- Auditar objetos que añaden bonos de sigilo o asesinato.
- Probar acumulación de ropa, armadura y otros modificadores.
- Confirmar que los objetos especializados sigan siendo útiles.
- Confirmar que el equipo complemente, pero no reemplace, la habilidad.

### 8. Interfaz e información de detección

- Confirmar que desaparece el indicador/flecha explícita seleccionada.
- Confirmar que el nuevo indicador sea discreto.
- Confirmar que no cambian probabilidades, eventos, detección real ni reacciones.
- Confirmar que el resto de la interfaz permanece intacto.

### 9. Consecuencias y persistencia

- Comprobar que entrar/salir de edificios no borra sospecha activa por sí solo.
- Comprobar memoria temporal del intruso y expiración razonable.
- Diferenciar crimen presenciado, crimen atribuido y delito sin atribución al jugador.
- Verificar persistencia tras guardar/cargar.
- Comprobar consecuencias de intentos fallidos de asesinato según testigo, objetivo y facción.
- Comprobar que pagar recompensa o escapar no elimine consecuencias que deben persistir.

## Pruebas transversales

- Ningún delito se genera únicamente por sospecha.
- Ninguna agresión se inicia únicamente por proximidad o entrada en una zona sin regla de autoridad.
- Los cambios de interfaz no alteran la simulación.
- No se persiguen NPC aleatorios ni se provocan conflictos entre facciones ajenas.
- La misma situación es reproducible con iguales condiciones y estado guardado.
- Probar con UWE desactivado y activado; Stealth Rebalanced no debe depender de él.
- Probar guardado/carga y, cuando haya soporte, multijugador.

## Condición de release

Una mecánica no se considera terminada por compilar. Requiere pruebas automatizadas, RefCheck, validación de paquete y escenarios in-game de su área. Las áreas sin una API o ruta FCS verificada deben permanecer marcadas como investigación, no simularse con callbacks inventados.


## Pruebas derivadas de Realistic Trading y Realistic Thieving

### Mercado de objetos robados

- Un objeto robado se vende a fences/compradores autorizados y se rechaza o penaliza según política de comerciante.
- Tech Hunters y outlaws se prueban como compradores clandestinos cuando la política los clasifique así.
- Un comerciante distante no conoce automáticamente el robo sin motivo de conocimiento, facción o testigo.
- El dinero y stock de fences se reponen según su perfil.
- Vender repetidamente botín de alto valor no crea una economía infinita.
- La economía de fabricación permanece viable y no recibe nerfs generales sin pruebas.

### Tiendas y noqueos

- Comparar dueño, guardia comercial, guardia de ciudad, NPC común y objetivo importante.
- Verificar resistencia al noqueo por rol y estadísticas, con equipo comparable.
- Probar horarios distintos, cambios de turno y guardias que protegen el interior del comercio.
- Asegurar que no haya una ventana universal de sueño ni rutinas bloqueadas.

### Cerraduras y equipo

- Probar perfiles de contenedor, puerta, jaula/celda y ruina por facción y valor.
- Verificar variación estable ante save/load y que no se pueda rerollear gratuitamente.
- Comparar personajes con baja/alta habilidad de lockpicking.
- Auditar acumulación de bonos de sigilo y asesinato de prendas y comprobar que el experto siga siendo vulnerable.
- Confirmar que abrir una cerradura no duplique eventos de delito ni mensajes de infracción.


## Pruebas automatizadas de la bitácora nativa

- Round-trip del sidecar con LastingIds persistentes.
- La bitácora conserva solo los últimos 256 eventos.
- Rechazo explícito de versiones de formato desconocidas.
- Los eventos guardados no dependen de CharacterIds del mundo anterior; esos IDs se descartan al leer.



## Adaptador de percepción nativa de guardias

- El adaptador lee en `SlowWorld`, después de commit y de los sistemas estándar; no lee `AggroSystem` desde una fase paralela.
- Solo recorre personajes `IsPlayer` y sus listas `Watchers`; no barre NPCs, inventarios ni entidades del mundo.
- Una lectura más antigua no reemplaza una más nueva para la misma pareja observador-objetivo.
- Las entradas se descartan al superar la ventana de cuatro segundos del watcher nativo.
- El sidecar persiste LastingIds y hechos nativos, nunca CharacterIds de un mundo anterior.
- `SenseBlock` ausente o sin entrada no se interpreta como prueba de que el guardia no percibió al jugador (límite de 40 y fade).
- `Detected` se conserva como nivel nativo, sin inferir si vino del spot meter o de `AggroSystem.Notice`.
- La integración in-game debe verificar Noticed, Detected, desaparición por expiración, forced Notice, save/load y no alteración del comportamiento vanilla.
