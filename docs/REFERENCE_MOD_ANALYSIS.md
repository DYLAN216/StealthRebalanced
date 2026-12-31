# Análisis de referencias: Realistic Trading y Realistic Thieving

Este documento registra lo que hacen los dos mods que se entregaron como ZIP, qué evidencia se pudo confirmar en sus archivos `.mod` y qué funciones conviene reproducir —con reglas propias— en Stealth Rebalanced.

No se importan sus registros, assets, IDs ni dependencias. Son referencias funcionales, no componentes del proyecto.

## 1. Versiones analizadas y límites

| Mod | Workshop ID | Archivo recibido | Última actualización indicada en el ZIP | Última actualización indicada por Steam |
|---|---:|---|---|---|
| Realistic Trading | `2367464067` | `realistic finances.mod` | 31 ene 2023 | 6 oct 2024 |
| Realistic Thieving | `2367542476` | `Realistic Thieving and Asassinating.mod` | 28 ene 2021 | 26 oct 2024 |

Los archivos recibidos son snapshots antiguos, no las revisiones más recientes publicadas en Workshop. Por eso se distinguen tres niveles:

- **Confirmado en el ZIP:** campos y registros leídos de los binarios recibidos.
- **Declarado en la página actual:** comportamiento descrito por el autor en Steam.
- **Pendiente de reproducir/verificar:** función que queremos desarrollar, pero cuya ruta técnica o versión actual todavía no está confirmada.

Páginas actuales: [Realistic Trading](https://steamcommunity.com/workshop/filedetails/?id=2367464067) y [Realistic Thieving](https://steamcommunity.com/workshop/filedetails/?id=2367542476).

## 2. Realistic Trading — economía del botín y mercado negro

### Qué busca conseguir

El objetivo es evitar que explorar ruinas, saquear cadáveres y vender objetos genere riqueza excesiva en poco tiempo. El autor también intenta que el mercado tenga compradores especializados y que el comercio legítimo siga siendo viable.

Funciones anunciadas:

- Los objetos robados se venden a comerciantes tipo fence/mercado negro, no indistintamente a cualquier comerciante.
- Los Shinobi Thieves y otros compradores clandestinos disponen de más dinero para absorber ese comercio.
- Los taberneros tienen menos dinero y una selección de compras más limitada.
- Los objetos extremadamente caros y el botín de exploración producen menos ingresos.
- Los bienes comerciales fabricados por el jugador permanecen en gran medida sin cambios; el grog recibe un ajuste específico contra el farmeo.
- Los vendedores ricos tardan más en reponer dinero y existencias.
- El puesto de comerciante recibe más clientes y mayor capacidad de compra.
- También modifica costes de vivienda y economía de distintas facciones.

### Qué se confirmó en el archivo recibido

El ZIP contiene un mod binario filetype 17 con **205 registros**. Entre los campos modificados aparecen:

- Multiplicadores globales: `loot price mult GEAR = 0.17`, `loot price mult player armour = 0.30`, `loot price mult player weapons = 0.30`, `sword price mult = 0.30` y `trade price mult = 0.90`.
- Economía de vendedores: 37 cambios de `vendors refresh time`, 34 de `vendor money` y 6 de `vendors fill total amount`.
- Salarios y listas de compra de NPC: 87 cambios de `wages`, además de listas `shopping` modificadas.
- Costes de construcción de facciones: 14 registros modifican `building cost mult`, con valores 3.0 o 4.0.
- Dos registros de bares establecen `buys stolen = 0`: Adventurer Waystation Bar y Adventurer Lagoon Bar.
- Se añaden nueve registros dummy de categorías de compra (armadura, mochilas, primeros auxilios, comida, narcóticos, objetos sin uso, robótica, splints y armas). Sus descripciones indican que son plantillas para listas de compra de NPC y que no deberían aparecer como objetos reales en el mundo.
- Se modifican valores concretos de objetos y existencias de vendedores. Ejemplos del snapshot: Beak Thing Egg 3000, Cactus Rum 450 y Skeleton Repair Kit 400.

**Lectura importante:** no es simplemente un multiplicador de precio. Combina valor de botín, restricciones de compradores, liquidez, reposición, salarios y categorías de demanda de NPC. El sistema de puesto comercial es un subsistema económico de apoyo, no una mecánica central de sigilo.

### Qué conviene reproducir

1. **Fences con reglas de compra:** los objetos robados necesitan una política de venta distinta de la mercancía legítima.
2. **Compradores por perfil/facción:** no codificar una lista rígida de dos facciones. Los comentarios de la publicación aclaran que el autor considera compradores clandestinos a facciones outlaw y también a Tech Hunters; un usuario cuestiona que cualquier tabernero remoto conozca el origen del objeto. La política debe equilibrar coherencia y jugabilidad.
3. **Liquidez y reposición diferenciadas:** cada tipo de comprador debe tener dinero, existencias y tiempos de reposición adecuados. Los fences tienen que poder sostener el mercado clandestino.
4. **Valor del botín separado del valor de fabricación:** reducir la explotación de botín gratuito o saqueado sin destruir la economía de crafting.
5. **Anti-farmeo por repetición:** vender, robar y volver a vender no debe producir una fuente de ingresos infinita sin presión, límites ni coste.

### Qué no adoptar automáticamente

- No convertir Stealth Rebalanced en un overhaul general de viviendas, salarios y todos los precios del juego.
- No reducir por igual todos los objetos fabricados y saqueados.
- No imponer que todo comerciante sepa mágicamente que un objeto es robado, independientemente de distancia, contexto o facción.
- No copiar los valores 0.17/0.30/0.90 como balance final: son datos del snapshot antiguo y requieren pruebas económicas propias.

## 3. Realistic Thieving — seguridad de comercios y cerraduras

### Qué busca conseguir

La publicación actual declara que:

- Los dueños de tiendas y sus guardias son más difíciles de noquear.
- Sus horarios de sueño son menos predecibles y los guardias cumplen mejor su función dentro de los comercios.
- Los cofres y puertas que protegen botín valioso requieren mayor habilidad y una probabilidad de ganzuado más variable.
- Las ruinas antiguas tienen una distribución de dificultad de cerraduras mucho más amplia, de modo que algunas requieren regresar con más habilidad.

### Qué se confirmó en el archivo recibido

El ZIP contiene un mod binario filetype 17 con **92 registros**:

- 44 registros de facciones, 18 de personajes/NPC, 17 de equipo/ropa, 9 de squads/tiendas y otros registros auxiliares.
- Un cambio global en `minimum lockpick chance = 6.0`.
- 38 cambios de `containers lock level`, 12 de `doors lock level`, 11 de `cages lock level` y 11 de `lock level random`.
- Dificultades distintas por facción. En este snapshot, por ejemplo, Shinobi Thieves tiene contenedores en 90; Traders Guild y Tech Hunters llegan a 80 en determinados contenedores; Holy Nation usa 50 para contenedores y añade randomización; Ancient Ruins aplica niveles a jaulas, contenedores y puertas y una variación de 40.
- El registro de Shop Guard recibe armadura grado 2, mejora de armadura 25, ranged stats 90, stealth stats 89, strength 50 y unarmed stats 30.
- Se añade una plantilla de estadísticas llamada Shopguard con valores altos en assassin, perception, stealth, thievery y toughness, y valores intermedios en varias habilidades de combate.
- Se asignan referencias de AI packages a registros de tiendas y comerciantes.
- Se modifican 17 multiplicadores de sigilo de prendas. La mayoría de los valores están entre 1.01 y 1.05; el Blackened Chain Shirt aparece con 1.40. Assassin's Rags tiene `asassination mult = 1.10` y `stealth mult = 1.05` en el snapshot.

**Límite de la inspección:** la página anuncia horarios de sueño menos predecibles, pero el ZIP antiguo no permite confirmar por sí solo una tabla concreta de horarios. Sí se observan referencias a AI packages de tiendas. La mecánica de horarios deberá verificarse contra los paquetes y la versión actual antes de implementarse.

### Qué conviene reproducir

1. **Seguridad de tiendas:** comerciantes y guardias comerciales deben ser objetivos más difíciles que un NPC corriente, con diferencias por función e importancia.
2. **Guardias de servicio:** los guardias deben proteger realmente la tienda, cubrir accesos y tener ciclos de actividad menos explotables.
3. **Perfiles de cerradura:** dificultad distinta por facción, tipo de acceso (contenedor, puerta, jaula/celda) y valor/criticidad del contenido.
4. **Variabilidad controlada:** no todas las cerraduras de una categoría deben compartir la misma dificultad. La variación no debe permitir rerolls triviales al recargar.
5. **Progresión real de ganzuado:** la habilidad debe abrir posibilidades de forma gradual; el equipamiento no debe sustituirla.
6. **Equipo especializado acotado:** conservar diferencias entre prendas, pero auditar la acumulación de multiplicadores de sigilo y asesinato para evitar resultados extremos.

### Qué no adoptar automáticamente

- No copiar una plantilla fija de estadísticas 80/80 para todos los guardias.
- No hacer invulnerables a los comerciantes ni convertir cada intento fallido en una alarma global.
- No asignar cerraduras máximas a todos los contenedores: la dificultad debe comunicar qué está protegiendo el mundo.
- No copiar multiplicadores de ropa sin medir su efecto combinado.
- No asumir que la modificación de AI packages equivale exactamente a la descripción de horarios sin abrir y probar esos paquetes.

## 4. Problemas y lecciones de compatibilidad

Las páginas y comentarios aportan advertencias útiles:

- En Realistic Trading, un usuario cuestiona que los comerciantes ordinarios no compren objetos robados incluso cuando están lejos del lugar del robo; el autor explica que la categoría de compradores clandestinos incluye outlaws y Tech Hunters. Esto refuerza la necesidad de reglas de compradores con criterio, no una lista simplista.
- En Realistic Thieving, un usuario reporta mensajes repetidos de “breaks the law” al abrir un cofre. Es un reporte de usuario, no un defecto verificado en nuestro análisis; aun así, debemos probar que abrir una cerradura no produzca eventos criminales duplicados ni spam de avisos.
- La nota de cambio de Realistic Thieving del 26 oct 2024 dice que revirtió cambios accidentales en el multiplicador de knockout y otros cambios. Por tanto, el valor de knockout del ZIP de 2021 no debe tratarse como el balance actual.

## 5. Aplicación a Stealth Rebalanced

Las tareas accionables quedan en [FEATURE_BACKLOG.md](FEATURE_BACKLOG.md). La implementación deberá:

- Reproducir la intención funcional con reglas propias, no replicar registros FCS.
- Mantener independencia de UWE y de estos mods.
- Verificar cada contrato de Meitou antes de conectar comportamiento en runtime.
- Mantener separado sospecha, delito observado, atribución, respuesta del guardia y política de venta.
- Medir balance en pruebas automatizadas e in-game antes de afirmar que una mecánica está terminada.


## Precisión adicional: los dos mods actúan sobre perfiles distintos

La lectura campo por campo de los binarios permite afinar la interpretación:

- Realistic Trading modifica templates de tienda con valores de dinero/reposición. En el snapshot sí deja explícitamente `buys stolen = false` en Adventurer Waystation Bar y Adventurer Lagoon Bar. No hay un cambio explícito `buys stolen = true` en los templates Thieves Guild del ZIP; no debe afirmarse que ese archivo crea esas capacidades desde cero.
- Realistic Thieving modifica AI package references en algunos templates concretos (por ejemplo shop hats holy, Shop weapons Holy, Shop trade adv y weapon vendor UC big), composición de guardias en otros y el perfil Shop Guard/Shopguard. Esto confirma que sus cambios cubren la configuración de tienda, el NPC que protege y su rutina.
- Meitou confirma que esos datos comerciales viven en SQUAD_TEMPLATE/UNIQUE_SQUAD_TEMPLATE: `is trader`, `vendors`, `buys stolen`, `buys illegal`, dinero/reposición y referencias a `squad/leader/AI packages`. Los IDs históricos se presentan en [DATA_PROFILE_AUDIT.md](DATA_PROFILE_AUDIT.md).

La conclusión práctica es mantener separados tres niveles: perfil de comprador/fence, stock/precio/reposición y seguridad/AI del comercio.
