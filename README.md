# Stealth Rebalanced

Una revisión integral e independiente del sigilo, la infiltración y los sistemas criminales de Kenshi sobre MeitouClient.

El principio central es que un personaje experto en sigilo debe seguir siendo poderoso, pero nunca omnipotente. El objetivo no es subir todas las dificultades sin criterio: es eliminar ventajas acumulables, intentos gratuitos y exploits que permiten robar, asesinar o infiltrarse sin consecuencias.

El proyecto no depende de UWE ni de otros mods. UWE, Realistic Thieving, Sneaking is Sus y No Sneak Detection Arrows son referencias de diseño, no dependencias ni fuentes de assets copiados.

## Especificación aprobada

El alcance funcional queda organizado en nueve áreas:

1. Detección y visibilidad.
2. Infiltración en ciudades y edificios.
3. Robo y hurto.
4. Asesinato y noqueos.
5. Cerraduras e infiltración.
6. Comportamiento de los guardias.
7. Equipamiento y progresión.
8. Interfaz e información de detección.
9. Consecuencias y persistencia.

La especificación completa y sus reglas de equilibrio están en [docs/DESIGN_SPEC.md](docs/DESIGN_SPEC.md). La matriz de implementación está en [docs/MECHANICS_MATRIX.md](docs/MECHANICS_MATRIX.md). La primera cadena integrada —del comercio al fence— está descrita en [docs/VERTICAL_SLICE_SHOP_INFILTRATION.md](docs/VERTICAL_SLICE_SHOP_INFILTRATION.md); el orden de trabajo está en [docs/FEATURE_BACKLOG.md](docs/FEATURE_BACKLOG.md). El análisis de los mods de referencia está en [docs/REFERENCE_MOD_ANALYSIS.md](docs/REFERENCE_MOD_ANALYSIS.md), los perfiles FCS en [docs/DATA_PROFILE_AUDIT.md](docs/DATA_PROFILE_AUDIT.md) y sus tareas en [docs/FEATURE_BACKLOG.md](docs/FEATURE_BACKLOG.md).

## Estado técnico actual

Este repositorio todavía es un prototipo técnico, no una revisión jugable completa.

- El punto de entrada registra las traducciones, aplica perfiles FCS comerciales concretos y registra un observador de eventos nativos de crimen, toma de bienes y ventas.
- `GuardPerceptionSystem` lee, después de los sistemas nativos del tick, los `StealthWatcher` recientes de personajes del jugador y los datos públicos de `SenseBlock`/`Spotted`. Mantiene evidencia acotada por pareja observador-objetivo con `LastingId`. La percepción nativa no se modifica ni se recalcula. Para guardias locales ya elegibles, el sistema puede emitir órdenes de aproximación/advertencia/investigación; si la orden cambia el job a `MoveCusOrdered`, solo conserva la elegibilidad cuando existe un registro reciente de esa misma pareja guardia-jugador. Civiles, visitantes, facciones ajenas y jobs desconocidos no se promueven a guardias. `Detected` por sí solo no se considera prueba de visión actual.
- `SuspicionModel` y `SuspicionTracker` siguen siendo reglas deterministas aisladas. Sus coeficientes y umbrales son provisionales; el modelo no debe duplicar el cálculo nativo de visión, luz o sigilo. La integración de consecuencias queda pendiente de filtrar autoridad, rol y contexto.
- Los tipos `DetectionOutcome`, `CrimeAttribution` y `GuardResponse` representan conceptos separados para evitar confundir sospecha, delito y agresión.
- La fase FCS ajusta reposición/stock de algunos templates comerciales y desactiva la compra de robados en dos bares concretos. `ShopIncidentSystem` guarda los últimos 256 eventos nativos y promueve los `CharacterId` disponibles a `LastingId` en `Schedule`. Si se guarda antes de esa fase, persiste el evento pero no una identidad de personaje aún no resuelta. Todavía no enlaza una instancia concreta de objeto entre robo y venta ni implementa la política de sospecha/autoridad, respuesta de guardias, ganzúas, noqueos o UI.
- Las limitaciones de integración conocidas están documentadas en [docs/API_AUDIT.md](docs/API_AUDIT.md).

La lista de tareas y criterios de aceptación está en [docs/TEST_PLAN.md](docs/TEST_PLAN.md). No se debe describir una mecánica como implementada hasta que tenga integración comprobada, CI aprobada y pruebas dentro del juego.

## Desarrollo

Clonar con submódulos:

```powershell
git clone --recurse-submodules https://github.com/DYLAN216/StealthRebalanced.git
```

Abrir `StealthRebalanced.slnx` en Visual Studio o compilar y probar con .NET 11:

```powershell
dotnet build StealthRebalanced.slnx
dotnet test StealthRebalanced.Tests/StealthRebalanced.Tests.csproj
```

Para despliegue y actualización del submódulo del engine, seguir [docs/play.md](docs/play.md) y [docs/local-development.md](docs/local-development.md). Se conservan los workflows oficiales del template para CI, RefCheck, paquetes beta y releases.

## Ramas

Los cambios se trabajan en ramas propias y se integran mediante PR hacia `beta`. La promoción a `main` y luego a `release` requiere validación dentro del juego y autorización del responsable del repositorio.

## Numbers

Este mod no reclama actualmente números de task types ni dialogue codes.
