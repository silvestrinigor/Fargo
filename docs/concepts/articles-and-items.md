# Articles and Items

Fargo separates *what a product is* from *the actual physical units* of it. This
is the single most important distinction in the catalog.

## Articles — the definition

An **article** is a product definition: the description shared by every unit of
that product. It carries attributes such as a name and description, optional
external id, physical dimensions, mass, color, shelf life, and an optional unit value score. An article does not
represent anything physical on a shelf — it is the template.

### External id

An article can have an **external id**: the identifier another system uses for it, such as a barcode or an ERP key.
It is a case-sensitive string of 1 to 128 characters and is unique among articles. It cannot contain `/`, control
characters, or leading and trailing whitespace.

An article is read by its external id with `GET /v1/articles/external-id/{externalId}`, or with `fargo article get-by-external-id`.
Update and delete use the article GUID.

### Mass and dimensions

An article's mass, its three dimensions, and a container's maximum mass and maximum
volume are each written as text: a number and a unit.

```json
{ "mass": "2.5 kg", "dimension": { "lengthX": "10 cm" } }
```

Only these units are accepted, as their abbreviation, in any case:

| Mass | | Length | |
| --- | --- | --- | --- |
| `mg` | milligram | `mm` | millimeter |
| `g` | gram | `cm` | centimeter |
| `kg` | kilogram | `m` | meter |
| `t` | tonne | `in` | inch |
| `oz` | ounce | `ft` | foot |
| `lb` | pound | | |

A volume is given in one of `mm3`, `cm3`, `m3`, `in3` and `ft3` (cubic millimeter,
centimeter, meter, inch and foot).

The space between the number and the unit is optional (`2.5kg`). The number can have a sign, a decimal
point and an exponent (`1e3 kg`). A decimal comma or a thousands separator is rejected.

Any other unit, a missing number or unit, or the old object form (`{ "value": 2.5, "unit": "kg" }`)
is rejected with `400 Bad Request`. The value is kept in the unit it was given in, and responses write the
number as short as possible and the unit in the spelling above (`2.5 KG` comes back as `2.5 kg`). A number
below 0.0001 or from 1e17 up comes back with an exponent (`1E-05 kg`, `1E17 kg`). The lists are also
available from `GET /v1/metadata/mass-units`, `GET /v1/metadata/length-units` and
`GET /v1/metadata/volume-units`.

The **volume** of an article is the space one unit takes: its three dimensions
multiplied (`x` times `y` times `z`). It ignores stacking and rotation, and it is
unknown when any dimension is missing.
Articles come in a few **types**, which capture how one article relates to
others:

| Article type | What it represents |
| --- | --- |
| **Default** | A plain product definition. |
| **Variation** | A variant that derives from another article (e.g. a different color of the same product). |
| **Pack** | A bundle of a given quantity of another article (e.g. a box of 12). |
| **Kit** | A composite made up of several component articles in specific quantities. |
| **Container** | An article whose items can hold other items (a bin, shelf, pallet, …). |

Variations, packs, and kits reference the article(s) they are built from, which
lets the catalog express relationships between products without duplicating
their definitions.

Each type is created by its own endpoint, which takes only the fields that apply
to it: `POST /v1/articles` for a default article, `POST /v1/articles/variation`
for a variation (its `fromArticleGuid`), `POST /v1/articles/pack` for a pack
(`fromArticleGuid` and `quantity`), `POST /v1/articles/kit` for a kit
(`kitComponents`, each an article guid and quantity) and
`POST /v1/articles/container` for a container (optional `maxMass`, `maxVolume`
and `allowedArticles`). All of them need the *create article* permission, share
the common article fields (name, description, shelf life, unit value score,
color, mass, dimension, external id, partitions to add) and return the new
article's identifier. The CLI mirrors them as
`fargo article create default|variation|pack|kit|container`.

### Active and inactive articles

An article is **active** by default. Deactivating it (an operation that needs its
own *activate article* permission) stops new use of the definition: an inactive
article cannot get new items or new stock events, cannot be the source of a
variation, pack, or kit, and cannot be added to a container's allowed articles or
to a supply order. Items and stock that already exist stay and can still be moved
and deleted, so the stock can be drained. Reactivating the article lifts the
restrictions.

### Unit value score

An article can carry a **unit value score**, a whole number from 1 to 10 that
states the relative value of one unit of the article. It is abstract: it can
reflect money or any criterion you choose, and it is not an operational
priority. It is empty by default and can be set, changed, or cleared when the
article is edited.

### Color

An article can have a **color**, the color of the product itself, written as `#` and six
hexadecimal digits (`#1A2B3C`). It is data about the product and does not change how the article
works. It can be given when the article is created, and set, changed (`color`) or cleared
(`removeColor`) when the article is edited.

## Items — the physical units

An **item** is a concrete, physical instance of an article — the thing actually
sitting in the warehouse. If an article is "Widget, blue," an item is "this
particular blue widget." Many items can share one article.

An item knows which article it instantiates and where it currently lives.

An item may also carry its own optional **name** and **description**, separate
from the article's, so a single unit can be labelled ("Front-desk label
printer") without affecting the others. Both are optional: an item without a
name is shown by its article and a short identifier. The name and description
can be set when the item is created and changed later through
`PATCH /v1/items/{itemGuid}` (CLI: `fargo item update`); they are metadata, not
stock or location, so changing them records no item event.

## Tracking mode — entity vs event

Not every kind of stock is best represented as individually numbered units.
Each article therefore chooses a **tracking mode** that decides how its stock is
recorded. The mode is chosen when the article is created and is fixed for the
article's lifetime. (Container articles are always entity-tracked. A variation
or kit takes the mode of the article it is built from — a kit's components must
all share one mode — so you do not set the mode for these types. A pack also
follows its source by default, with one exception described in
[Converting bulk stock into packs](#converting-bulk-stock-into-packs).)

### Entity tracking (the default)

With **entity tracking**, every physical unit is a distinct **item**. This is
the model described above: each unit has its own identity, its own location, its
own movement history, and can be individually fixed in place. Article inventory
is simply the number of item rows.

Use entity tracking when you control and care about each unit — serialized,
high-value, or otherwise individually managed goods — and you have (or want to
maintain) complete information for each one.

### Event tracking

With **event tracking**, no per-unit items exist at all. Instead, stock is
recorded as a stream of **events**, each describing that a *quantity* of the
article entered a container, moved between containers, or left a container. The current stock is
*derived* from those events rather than stored as rows.

Use event tracking when tracking each unit individually is impractical or
unnecessary, for example:

- **No single-unit control.** The goods are fungible or bulk — screws, sand,
  liquids, grain — where there is no meaningful "one unit" to identify and move.
- **Incomplete per-item information.** You do not have, or do not want to
  maintain, full details for each individual unit; you only know *how much*
  moved and *where*.
- **Very high volume or throughput.** The number of units, or the rate of
  movements, is so large that creating and moving one item row per unit would be
  impractical. Recording an aggregate quantity per event is far cheaper.

Event-tracked stock always lives in a container. Each change is a
[stock event](events.md#stock-events) of the container, with a positive
**quantity** and the **instant** it occurred (which may be back-dated, e.g. when
importing historical data). Each operation has its own `POST` under
`/stock-events`:

| Operation | Path | CLI |
| --- | --- | --- |
| Add stock to a container | `POST /stock-events/added` | `fargo stock add` |
| Remove stock from a container for good | `POST /stock-events/removed` | `fargo stock remove` |
| Move stock from one container to another | `POST /stock-events/moved` | `fargo stock move` |
| Mark stock lost in a container | `POST /stock-events/lost` | `fargo stock lost` |
| Mark lost stock found in a container | `POST /stock-events/found` | `fargo stock found` |
| Assemble kits in a container | `POST /stock-events/assembled` | `fargo stock assemble` |
| Disassemble kits in a container | `POST /stock-events/disassembled` | `fargo stock disassemble` |

A move needs both containers, and they must differ. It is two events, one owned
by each container, joined by a `correlationGuid`, which the request returns. The
other requests return the guid of the event they recorded, or the correlation
of an assembly. Moving stock to "no container" is not possible: record a removal
instead. The paths are only for event-tracked articles: creating, moving or
deleting an *entity-tracked* item goes through `/items`, and the item gets its
own [item event](events.md#item-events).

Because event-based stock is not unit-tracked, these are not tied to an item
identity, so one event can cover many units at once. Every stock event counts
toward the inventory: an increase adds its quantity to its container and a
decrease subtracts it.

**Stock events belong to their container.** They are listed at
`GET /stock-events`, filtered by container (`containerGuid`), by article
(`articleGuid`) or by operation (`correlationGuid`), and sorted and filtered by
event type, actor and time period like other events. You can read a
container's stock events only if you can access that container, whatever the
partitions of the article. Deleting a container deletes its stock events, and
the stock inside it is out of the system. Deleting an event-tracked article
deletes its stock events in every container.

**Every event records the actor that caused it.** The actor is stored as a plain
GUID, not a link, so the event stays after the actor is deleted and the GUID may
then name an actor that no longer exists. Events that no authenticated actor
caused, such as those written by a background service, and events recorded
before actors were tracked, carry the well-known system actor
(`00000000-0000-0000-0000-000000000005`), which is not a user or service account.

> Entity-tracked and event-tracked articles coexist in the same catalog and the
> same containers. A container's inventory lists both kinds side by side.

## Shelf life and expiry

An article can have a **shelf life**, a duration, and an item can be created with the
date it was **produced** (`producedAt`). The date is not the time the item is
created in the system: it is when the unit was made or received, and it cannot be
changed afterwards. Together they give the item its **expiry**, the production date
plus the shelf life, shown as `expiresAt`.

- An item created without a production date, or of an article without a shelf life,
  **never expires**. `expiresAt` is `null` and it never matches an expiry filter.
  Items created before this existed, and items created by receiving a supply order,
  have no production date.
- The production date cannot be in the future. When the unit was produced at the
  moment the item is created, `producedNow: true` (CLI: `--produced-now`) sets the
  date to that instant, taken from the server clock, which is also the time of the
  creation event. It cannot be combined with `producedAt`, and is off by default.
- `GET /v1/items?expiresBefore=<instant>` lists the items that expire at or before
  an instant, inclusive (CLI: `fargo item list --expires-before`). Use the current
  time for the items that already expired, or a later one for those that expire soon.
  `sort=expiresat` puts the first to expire first. It combines with the other
  filters, for example `status`.
- Changing the shelf life of an article moves the expiry of all its items that have
  a production date, counted from that date. An item whose expiry was already
  reported stays reported.
- Event-tracked stock has no items, so it does not expire.

When an item expires, the maintenance service records an **Expired**
[item event](events.md#item-events) for it, dated at the instant its shelf life ended, and the event is published as
`item.expired`. It is recorded once per item, up to a few minutes after the expiry.
It moves nothing: the item stays where it is. The list above
does not depend on the service, so it is right even when the service is stopped. See
[Shelf life expiry](../server/operations.md#shelf-life-expiry).

## Containers and location

An item whose article is of type **Container** can hold other items. Because a
container is itself an item, containers can nest: a pallet item can contain box
items, which contain individual product items. This forms an item
**containment hierarchy**.

At any moment an item is either loose (not inside anything) or placed inside
exactly one container item. Its **location** is the chain of containers leading
up to it — for example `Shelf A3 › Box 7 › this item`.

A few rules keep the hierarchy sane:

- An item cannot be its own container.
- An item can only be placed inside an item whose article is a container.
- A **fixed** item cannot be moved or removed from its container until it is
  unfixed.
- An item cannot be placed inside one of its own descendants (that would create
  a cycle).

### Maximum mass

A container article can have a **maximum mass**. It is **not enforced by
default**: an item, a move or stock can make a container heavier than its
maximum, and the container is then simply over-full. A request that should
respect it says so with `enforceMaxMass: true` (CLI: `--enforce-max-mass`), on
item create, item move, stock added, moved and found, and supply order receive.
The request is then refused with `400 Bad Request` when the container would end
up over its maximum, and the error names the container, its maximum and the
projected mass.

How the mass is counted:

- An item counts as the mass of its article. A container that is moved counts
  as its own mass plus everything inside it, at any depth.
- Event-tracked stock counts as its quantity times the article's mass.
- Everything already inside the destination counts, including what is inside
  the containers nested in it, at any depth.
- An article without a mass counts as zero, and the error says how many such
  items or articles were counted.

Two enforced requests into the same container cannot both pass on the same
contents: each takes a lock on that container's capacity until it commits.
Requests without the flag never wait for it. A change made inside a nested
container is not covered by that lock, so a request into an outer container can
still pass on contents that change at the same moment.

### Maximum volume

A container article can also have a **maximum volume**, the space its direct
contents may take. It works like the maximum mass: it is **not enforced by default**,
and a request asks for it with `enforceMaxVolume: true` (CLI: `--enforce-max-volume`) on
the same requests as `enforceMaxMass`. The request is refused with `400 Bad Request`
when the container would end up over its maximum, and the error names the container,
its maximum and the projected volume. A request that asks for both is checked against
both.

How the volume is counted:

- An item counts as the volume of its article. A moved container counts as its
  **own** volume: what is inside it stands in it and takes no volume of its own.
- Event-tracked stock counts as its quantity times the volume of the article.
- Only what is **directly** inside the destination counts. Stock is not stacked or
  packed, so nothing inside a nested container adds to the volume of the container
  that holds it.
- An article without a volume (a dimension is missing) counts as zero, and the error
  says how many such items or articles were counted.

Enforced requests into the same container take the same lock as for the maximum
mass.
### Container usage

A container reports how much of its maximum mass and maximum volume it uses through the
`GET /v1/items/{guid}/usage` endpoint, `fargo item usage <guid>`, or the
`fargo_items_get_usage` MCP tool. It needs the read item permission and access
to the item's partition, and answers `400 Bad Request` for an item that is not a
container.

| Field | Meaning |
| --- | --- |
| `mass.used` | The mass of everything inside, counted as described above, nested containers included. In the unit of the maximum, or in kilograms when there is none. |
| `mass.maximum` | The maximum mass of the container article. `null` when it has none. |
| `mass.utilizationPercentage` | `used` as a percentage of `maximum`. Above 100 when the container is over its maximum. `null` without a maximum. |
| `volume.used` | The volume of what is directly inside, counted as described above. In the unit of the maximum volume, or in cubic meters when there is none. |
| `volume.maximum` | The maximum volume of the container article. `null` when it has none. |
| `volume.utilizationPercentage` | `volume.used` as a percentage of `volume.maximum`. Above 100 when the container is over it. `null` without a maximum. |
| `mass.lost`, `volume.lost` | The mass and volume that count as [lost](#lost-and-found-figures), in the same unit as `used`. They take no capacity and are not part of `used`. |
| `containsItemsWithoutMass` | Whether anything inside has no mass and so counts as zero. When `true`, `mass.used` is a lower bound. |
| `containsItemsWithoutVolume` | Whether anything directly inside has no volume and so counts as zero. When `true`, `volume.used` is a lower bound. |
| `calculatedAt` | When the oldest stored figure behind the result was calculated. |

Fargo keeps the mass and the volume of what is directly inside each container up
to date in the background, so a request does not add up every item. A container that is waiting
to be recalculated is calculated on the spot, so the result reflects every change
that was saved. See [Container usage figures](../server/operations.md#container-usage-figures)
for how the figures are kept. A container that moves into another capacity band
against its maximum mass also records a
[item event](events.md#item-events).
### Lost and found

An item that cannot be found is marked **lost**: `PUT /v1/items/{guid}/lost` with
`{ "isLost": true }` (CLI: `fargo item lost`, MCP: `fargo_items_mark_lost`). It
needs the separate **mark item lost** permission, because it adjusts the
inventory.

- A lost item **keeps its container** and stays where it is. It leaves every
  count, usage figure and capacity check, which read an item's status, so the
  figures are right without anything extra to ask for. Asked for a past instant,
  the inventory still shows the item as it was before it was lost.
- A lost item can still be moved, placed in a container or deleted, and a fixed
  item can be marked lost. Moving or deleting a lost item records the change in
  its history but does not touch the stock of its article, because the item has
  already left the inventory.

`{ "isLost": false }` marks the item **found** (CLI: `fargo item found`). It
keeps its current container; finding takes no destination. Marking an item lost
or found twice does nothing and records nothing.

When the lost item is a **container**, everything inside it, nested containers
included, counts as lost while the container is lost, even though each item keeps
its own active status. Placing an item or event-tracked stock into a lost
container is allowed, directly or into a container nested in one; it then counts
as lost like the rest of its contents, until the container is found or the item
is taken out. A container's lost status only matters *below* the container a
query starts from: querying a lost container, or a container nested in one,
counts its contents as active, because it is the scope; counting a container
above a lost one stops at the lost container, so its subtree drops out. An item
that sits inside a lost container is hidden from the default item list and
carries `insideLostContainer` in its item response, so stock put there by mistake
can be spotted (`GET /v1/items?status=1` lists active items without the hiding).

Each change records an item event, published as `item.lost` and `item.found`,
and a `StockLost` or `StockFound` [stock event](events.md#stock-events) of its
container.
The lost items are listed with `GET /v1/items?status=2`;
the container each was lost in is read from its `Lost` event, which keeps the
container at the time.

Stock of an **event-tracked** article has no item to mark. Its lost and found
quantities are `StockLost` and `StockFound` events of the container, recorded with
`POST /stock-events/lost` and `POST /stock-events/found` (CLI:
`fargo stock lost|found`). Lost stock leaves the container's stock like a
removal does, and found stock enters it like an addition, so the inventory and
the container figures follow. They need the same permission.

### Fixing items

An item can be **fixed** in place so it does not move by mistake:
`PUT /v1/items/{guid}/fixed` with `{ "isFixed": true }`
(MCP: `fargo_items_fix`). It needs the separate **fix item** permission.

- A fixed item **keeps its container** and position. While fixed it cannot be
  moved into another container or removed from its container; those requests are
  refused.
- Fixing changes nothing else: the item still counts as stock, takes capacity,
  and can be marked lost, repartitioned or deleted.
- `{ "isFixed": false }` **releases** it (MCP: `fargo_items_unfix`), leaving it
  where it is. Asking for the state the item already has does nothing.
- A **consumed** kit component cannot be fixed or unfixed until its kit is
  disassembled.
- Each change records a `Fixed` or `Unfixed` item event, and the item response
  carries `isFixed`.

### Assembling and disassembling kits and packs

A kit or pack is defined by its components, but nothing turns stock of the
components into stock of the kit until it is **assembled**. A pack is a kit with
one component, so the same operations pack and unpack. Assembly and disassembly
always happen inside **one container**, and both need the **assemble article**
permission and access to the article, its components and that container. The way
you call them depends on the kit's tracking mode.

- **Entity-tracked kits** are assembled with `POST /v1/items/assemble`
  (CLI: `fargo item assemble`). The body gives the `kitArticleGuid` and the
  `componentItemGuids` — exactly the items the kit definition requires, with as
  many items of each component article as the kit needs, no duplicates and nothing
  extra. All component items must be active and sit directly inside one and the
  same container. One request builds one kit item (there is no quantity), created
  in that same container, and the call returns its guid. The component items are
  consumed into the kit item: a consumed item has the status `Consumed`, lives
  inside the kit item, counts as no stock and cannot be moved, edited or deleted.
  `POST /v1/items/disassemble` (CLI: `fargo item disassemble`) takes one active
  kit item apart in the container it sits in, given its `kitItemGuid`. The
  components — restored if Fargo assembled the kit, otherwise newly created — are
  placed in that same container, the kit item is deleted, and the call returns the
  list of component item guids. Deleting a kit item deletes its consumed
  components with it.
- **Event-tracked kits** are assembled with `POST /v1/stock-events/assembled` and
  disassembled with `POST /v1/stock-events/disassembled` (CLI:
  `fargo stock assemble` / `fargo stock disassemble`). The request
  gives the kit's `articleGuid`, a `quantity` of kits (which may be many) and the
  one `itemContainerGuid` the operation happens in. The server records, in that
  container, a `StockConsumed` event for each component and one `StockProduced`
  event for the kit on assembly, and the reverse on disassembly, all with one
  `correlationGuid`, which the request returns. Assembly is rejected when the
  container holds too little of a component.
- `enforceMaxMass` and `enforceMaxVolume` check the container, and an
  `Idempotency-Key` makes a retry safe. Disassembly is rejected when a component
  article is inactive. Assembly and disassembly leave no separate record: their
  history is the `StockConsumed` and `StockProduced` events (and, for
  entity-tracked kits, the `Consumed`/`Restored` item events) they write.

### Converting bulk stock into packs

A pack normally shares its source's tracking mode, with one exception: a pack may
be **entity-tracked even though its source is event-tracked**. Create it with
`POST /v1/articles/pack` (CLI: `fargo article create pack --tracking-mode entity`)
giving a `trackingMode` of entity for an event-tracked source. The reverse, an
event-tracked pack of an entity-tracked source, is rejected. Such a pack turns
bulk event stock into a countable pack item, for example a pallet of 10 000
loose units handled as one entity-tracked pack.

Because the pack item is entity-tracked, both directions use the item endpoints:

- **Assemble** (`POST /v1/items/assemble`) builds one pack item. Instead of
  `componentItemGuids`, give the `containerGuid` holding the source's event stock;
  the pack's worth of that stock (the pack `quantity`) is consumed as a
  `StockConsumed` event and one pack item is produced in that container. Give
  `restoreItemGuid` to bring back a pack item that an earlier disassembly left
  consumed, rather than create a new one.
- **Disassemble** (`POST /v1/items/disassemble`) takes one pack item apart in the
  container it sits in: the pack's worth of source stock is produced there as a
  `StockProduced` event, and the pack item becomes a `Consumed` item that a later
  assembly can restore. The call returns an empty list, since event stock has no
  item guids.

## Movement and history

Whenever an item changes containers, the move is recorded. Fargo keeps a
**containment history** so you can ask not only "where is this item now?" but
also "where was this item at a given point in time?" — the location can be
reconstructed for any past instant.

**Item events are append-only.** Once recorded, an item event is never edited or
deleted through the API. To correct stock, record a new event that moves or
removes the quantity. Recording that stock left (a *removed event*) adds an
event; it does not remove an earlier one.

## Inventory

Because items reference articles and live in containers, Fargo can answer
inventory questions:

- **Article inventory** — how many physical units of a given article exist,
  optionally limited to specific containers (and, optionally, everything nested
  inside them).
- **Container inventory** — what a container holds, counted per article.

Both can also be evaluated **as of a past instant**, reconstructed from the
containment history.

### Lost and found figures

The inventory of an article reports two stock figures, `active` and `lost`, and the
mass and volume of each (`activeMass`, `lostMass`, `activeVolume`, `lostVolume`;
they are `null` when the article has no mass or no dimensions). A container's usage
reports `lost` next to `used` for its mass and its volume. The figures are available
now and, for the stock counts, as of a past instant, using the status each item and
container had then.

- **Entity-tracked:** `lost` is the items with their own lost status, plus the
  active items inside a lost container below the container you ask about.
- **Event-tracked:** `lost` is the lost balance (the `Lost` quantities minus the
  `Found` quantities) plus the net stock inside lost containers below the scope.
- A container's lost status only matters *below* the container a query starts
  from. Asking about a lost container shows its contents as active and nothing as
  lost; asking about the container above it shows them as lost. An item that is
  lost on its own and sits inside a lost container is counted once, as lost.
- A lost container drops out of the active mass of the containers above it, with
  everything inside it, and that mass moves to the lost figure. Lost mass and
  lost volume never count against a maximum.
- Consumed kit components are in neither figure.
### How event-tracked stock is counted

For an event-tracked article there are no item rows to count. Its inventory is
instead the **net of signed movement quantities**: the total quantity moved
*into* a container minus the total quantity moved *out* of it. A transfer
between two containers that are both inside the queried scope nets to zero, as
expected. Because every event is timestamped, an event-based inventory can also
be evaluated as of a past instant by considering only the events that occurred
at or before it — exactly like the point-in-time view of entity-tracked stock.
Event-derived quantities may be fractional (for bulk goods), whereas
entity-tracked counts are always whole numbers of items.

## Partitions apply here too

Every item and article belongs to one or more [partitions](partitions.md), which
determine who can see and change it. Creating, moving, or deleting an item
requires both the right [permission](permissions.md) and partition access to the
item.
