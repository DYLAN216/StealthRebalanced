# Auditoría de perfiles FCS: comercios, fences y guardias

**Base del engine:** MeitouClientSandbox `9614fd64cf9e648db4dda4f26b1c0890e371f54f` (v0.57.0).  
**Fuentes de contraste:** los ZIP entregados de Realistic Trading y Realistic Thieving. Son snapshots históricos, no las versiones actuales de Workshop.

## 1. Dónde vive realmente la configuración comercial

Meitou lee el comercio desde los registros `SQUAD_TEMPLATE` y `UNIQUE_SQUAD_TEMPLATE`, que se convierten en `SquadTemplate`.

Un template solo crea una tienda de squad si:

- `is trader = true`
- Tiene al menos una referencia en `vendors`.

Los campos comerciales que lee Meitou son:

| Campo FCS | Tipo | Significado en el engine |
|---|---|---|
| `is trader` | bool | Habilita el rol de comerciante. |
| `vendors` | referencias a `VENDOR_LIST` | Catálogo/stock; v0 es peso de la lista y v1 es cantidad de items (o el valor interno de la lista). |
| `vendors fill total amount` | int | Cantidad total para el llenado; valores menores que 1 se interpretan como 100. |
| `vendor money` | int | Bolsa inicial de una tienda de edificio; 0 o menos deriva el dinero del stock. El llenado de una tienda de squad no usa este campo como bolsa. |
| `vendors refresh time` | float | Horas de juego entre reposiciones; 0 o menos se interpreta como 24000. |
| `buy mult` | float | Multiplicador de precio del comerciante en ambas direcciones. |
| `buys stolen` | bool | Define el comerciante que compra bienes robados bajo las reglas nativas de fence. |
| `buys illegal` | bool | Define el comerciante que acepta bienes ilegales/contrabando según la cultura local. |
| `squad` / `leader` | referencias a `CHARACTER` | Composición o líder de la tienda; puede determinar quién atiende/guarda. |
| `AI packages` | referencias a `AI_PACKAGE` | Paquetes de comportamiento asignados al escuadrón. |
| `building` / `building designation` | referencia/campo | Relaciona el template con su edificio y función. |

El engine diferencia tiendas alojadas en un edificio (inventario en contenedores del edificio) de tiendas de squad sin edificio (stock en los miembros/bolsos). Por eso, ajustar `vendor money` por sí solo no garantiza que una tienda de squad tenga más liquidez.

### Consecuencia para el diseño

No debemos buscar un supuesto flag global de “facción fence”. La unidad concreta que hay que auditar es el **template comercial que abastece al squad/tienda**, junto con su `VENDOR_LIST`, sitio, facción y tipo de stock.

La facción y la cultura local siguen siendo datos relevantes para precios y contrabando; no sustituyen el perfil Trader del template.

## 2. Fencing nativo: qué debemos conservar

El motor ya utiliza:

- `ItemInstance.Mark` / `StolenMark` para la facción, el personaje y la squad de origen.
- `ItemInstance.IsStolenFor` para decidir si un objeto cuenta como robado para la facción que lo lleva.
- `Trader.BuysStolen` y el squad de origen para decidir si la tienda actúa como fence.
- `Trader.BuysIllegal` y la cultura del lugar para comprobar contrabando.

Un fence nativo no es una aceptación universal sin riesgo: bienes robados a miembros de su propia squad siguen sujetos al control de riesgo. Una tienda ordinaria puede detectar la venta, rechazarla y generar el delito `Fencing` con el comerciante como testigo.

**Regla del proyecto:** configurar estos campos y conservar el algoritmo nativo. Solo añadir lógica propia si las pruebas demuestran una necesidad que los perfiles nativos no pueden cubrir.

## 3. Qué muestran exactamente los ZIP entregados

### Realistic Trading — snapshot 2023-01-31

El ZIP contiene 205 registros. En los registros `SQUAD_TEMPLATE` identificados en el archivo aparecen, entre otros:

| String ID en el ZIP | Nombre del registro | Campos cambiados en ese snapshot |
|---|---|---|
| `14494-rebirth.mod` | Thief Group | `vendor money = 30000`, `vendors fill total amount = 6`, `vendors refresh time = 72`. |
| `51709-rebirth.mod` | Thieves Guild | `vendor money = 20000`, `vendors refresh time = 100`. |
| `51794-rebirth.mod` | Thieves Guild smuggler | `vendor money = 30000`, `vendors refresh time = 72`. |
| `51814-rebirth.mod` | Thieves Guild human | `vendor money = 50000`, `vendors refresh time = 100`. |
| `44856-rebirth.mod` | Adventurer Waystation Bar | `buys stolen = false`, `vendor money = 1000`, `vendors refresh time = 72`. |
| `95581-__Mourn.mod` | Adventurer Lagoon Bar | `buys stolen = false`, `vendor money = 1000`. |

El archivo también modifica presupuestos, reposición y otras tiendas. Lo que **no** aparece en los registros cambiados de este snapshot es un `buys stolen = true` nuevo para esos templates de Thieves Guild. Eso no permite deducir su valor heredado en la base de datos: solo demuestra que este ZIP no lo cambia.

**Interpretación prudente:** el snapshot aumenta la liquidez/reposición de varios comerciantes del entorno Thieves Guild y quita la compra de robados a dos bares de aventureros. No debemos afirmar que creó desde cero los fences del juego ni copiar estos montos como valores de balance definitivos.

### Realistic Thieving — snapshot 2021-01-28

El ZIP contiene 92 registros. Entre los registros de tiendas y guardias aparecen:

| String ID | Registro | Cambio |
|---|---|---|
| `2253-gamedata.base` | shop hats holy | Añade AI package `2824-gamedata.base` (Shop). |
| `2238-gamedata.base` | Shop weapons Holy | Añade AI package Shop. |
| `1174-gamedata.base` | Shop trade adv | Añade AI package Shop. |
| `56131-rebirth.mod` | weapon vendor UC big | Añade AI package Shop. |
| `50357-rebirth.mod` | Adventure shop adv w/repair | Ajusta la composición de squad. |
| `44855-rebirth.mod` | Adventurer Mechanical Shop | Ajusta la composición de squad. |
| `40547-rebirth.mod` | holy armour shop | Ajusta su leader. |
| `95787-rebirth.mod` | Shop Crossbow Adv | Ajusta la composición de squad. |
| `1533850-rebirth.mod` | Shop armor tech hunter | Usa el registro Shop Guard como parte de su squad. |

Además:

- El registro `CHARACTER` `1189-gamedata.base` (Shop Guard) recibe mejoras de armadura y estadísticas de combate/stealth.
- El ZIP crea un perfil `STATS` llamado Shopguard, con valores altos en Assassin, Perception, Stealth, Thievery y Toughness y valores intermedios en varias habilidades de combate.
- Ajusta 17 multiplicadores de sigilo de prendas. Son valores del snapshot, no un objetivo de balance.
- El paquete `AI_PACKAGE` Shop recibe goals adicionales. El ZIP muestra asignación de ese paquete a algunos templates de tienda; no demuestra que todos los horarios de sueño de todas las tiendas hayan sido cambiados.

**Interpretación prudente:** Realistic Thieving combina cuatro capas: configuración de templates de tienda, AI packages, plantilla/composición de guardias y modificadores de ropa. No es simplemente aumentar el nivel de cerradura.

## 4. Qué implementaremos en Stealth Rebalanced

### Perfiles comerciales

- Una tabla de perfiles para fences, comercios ordinarios, bares y comercios de alto valor.
- Para cada perfil: `BuysStolen`, `BuysIllegal`, `BuyMult`, presupuesto, reposición y vendor lists cuando corresponda.
- Mantener el riesgo nativo de venta de objetos robados a la propia squad.
- No convertir todos los bares/comercios en fences.
- No modificar todos los precios ni todos los salarios del mundo como parte de la primera cadena.

### Seguridad de comercios

- Separar propietario, comerciante, guardia de tienda y guardia de ciudad.
- Revisar la composición de squad y la referencia de AI package en el template comercial.
- Ajustar Stats, armadura y habilidades del guardia por perfil; no aplicar el mismo bloque de estadísticas a todos.
- Mantener posibilidad de infiltración para especialistas, sin convertir a los guardias en invulnerables.
- Auditar locks por tipo/valor/facción junto con la tienda que los contiene.

### Reglas de selección de registros

- Usar `StringId` exacto y tipo de registro, no nombres traducidos.
- Antes de editar, confirmar que el registro existe y sigue siendo `SQUAD_TEMPLATE` o `UNIQUE_SQUAD_TEMPLATE`.
- Evitar modificar records pertenecientes a mods opcionales o dependencias no declaradas.
- Si una tienda relevante solo existe en un mod externo, no crear una dependencia silenciosa: documentar compatibilidad opcional o dejarla sin tocar.
- Aplicar overrides acotados por `IModDataPhase`; no usar polling de la simulación para cambios estáticos de FCS.

## 5. Fuentes

- [SquadTemplate.cs en el engine fijado](https://github.com/Meitou-Modding-Ecosystem/MeitouClientSandbox/blob/9614fd64cf9e648db4dda4f26b1c0890e371f54f/src/Meitou.Data/Gameplay/SquadTemplate.cs)
- [TradeSystem.cs en el engine fijado](https://github.com/Meitou-Modding-Ecosystem/MeitouClientSandbox/blob/9614fd64cf9e648db4dda4f26b1c0890e371f54f/src/Meitou.Simulation/Trading/TradeSystem.cs)
- [FCS mod format](https://github.com/Meitou-Modding-Ecosystem/MeitouClientSandbox/blob/9614fd64cf9e648db4dda4f26b1c0890e371f54f/docs/formats/fcs-mod.md)
- [Realistic Trading Workshop](https://steamcommunity.com/workshop/filedetails/?id=2367464067)
- [Realistic Thieving Workshop](https://steamcommunity.com/workshop/filedetails/?id=2367542476)

Los String IDs de las tablas son los observados en los ZIP aportados; son evidencia del snapshot, no una lista de registros que debamos editar automáticamente.


## 6. Primera implementación de Stealth Rebalanced

La rama de desarrollo añade `IModDataPhase.EditData` con seis targets basados en los StringIds exactos del ZIP de Realistic Trading:

| StringId | Política inicial |
|---|---|
| `14494-rebirth.mod` — Thief Group | `vendors fill total amount = 6`, reposición cada 72 horas; `vendor money = 30000` solo si el template es una tienda de edificio. |
| `51709-rebirth.mod` — Thieves Guild | Reposición cada 100 horas; `vendor money = 20000` solo para tienda de edificio. |
| `51794-rebirth.mod` — Thieves Guild smuggler | Reposición cada 72 horas; `vendor money = 30000` solo para tienda de edificio. |
| `51814-rebirth.mod` — Thieves Guild human | Reposición cada 100 horas; `vendor money = 50000` solo para tienda de edificio. |
| `44856-rebirth.mod` — Adventurer Waystation Bar | Reposición cada 72 horas; `buys stolen = false`; dinero de edificio 1000 si aplica. |
| `95581-__Mourn.mod` — Adventurer Lagoon Bar (opcional) | `buys stolen = false`; dinero de edificio 1000 si aplica; se omite si el registro/mod opcional no está cargado. |

### Guardas de seguridad

- Solo modifica un registro si existe, es `SQUAD_TEMPLATE`, tiene `is trader = true` y contiene al menos una referencia `vendors`.
- Usa `StringId` exacto. No busca por nombre traducido ni crea registros faltantes.
- No fuerza `buys stolen = true` en Thieves Guild: ese valor pertenece a los datos nativos/heredados y el ZIP no lo cambia explícitamente. El log registra el estado efectivo para poder auditarlo.
- Solo establece `vendor money` cuando hay una referencia `building`. El motor deriva el dinero de las tiendas de squad desde el stock y no lee ese campo para ellas.
- Conserva el algoritmo nativo de fencing y los riesgos de vender a la propia squad.
- Si un record no está cargado o no cumple el tipo/rol esperado, se omite y se escribe una línea de log; no se añade una dependencia externa.

**Estado:** código incorporado en `ShopTradeDataPhase`; pendiente de CI y comprobación dentro de una partida con y sin el mod opcional que aporta el record de Lagoon Bar.
