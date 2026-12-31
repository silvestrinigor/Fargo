# Supply Orders

A **supply order** is a document that records stock you expect to receive. It is
pure intent: creating, editing, or placing an order changes no physical stock.
Stock appears only when goods are **received** against the order, and each
receiving is kept as a **receipt** you can look back at.

## Lifecycle

An order moves through a fixed set of statuses:

| Status | Meaning |
| --- | --- |
| `Draft` | Editable. Lines and the receiving container can be added, changed, or removed. |
| `Placed` | Committed. The lines are frozen and the order is awaiting goods. |
| `PartiallyReceived` | Some, but not all, of the ordered quantity has arrived. |
| `Received` | Every line has received its full ordered quantity, or more. |
| `Closed` | Finalized. No further receiving is allowed. |
| `Cancelled` | Abandoned before full receipt. No further receiving is allowed. |

An order is editable only while it is a `Draft`. Placing it needs at least one
line and a receiving container, because received stock always lands in a
container. An order can be cancelled until it is received or closed, and closed
once at least some goods have been received.

## Lines and tracking modes

Each line names an **article** and the quantity ordered. An article appears on
at most one line. Both tracking modes can be ordered, and a single order may mix
them:

- An **event-tracked** article records an aggregate expected quantity and may be
  fractional (for example `40.5` kilograms of sand).
- An **entity-tracked** article is ordered in whole units and is received as
  individual items, so its ordered quantity must be a whole number.

Receiving more than was ordered is allowed. The surplus is recorded as it
happens and the line is flagged as over-received; the outstanding quantity never
drops below zero.

## Receiving and receipts

Receiving goods against a placed order does two things in one atomic operation:
it effects the physical stock change into the order's receiving container, and it
records a **receipt** of what arrived.

- An **event-tracked** line adds a stock event to the container for the received
  quantity.
- An **entity-tracked** line creates one item per received unit inside the
  container.

A receipt captures what was received, when, by whom, and into which container.
For an entity-tracked line it also lists the identifiers of the items it created.
Receipts are append-only history: they are never edited or removed, and they are
the record behind each line's running received quantity. The stock and item
events a receipt produces share one correlation identifier with it, so the
physical movements can be traced back to the receipt.

Because receiving changes stock, a retried request would be counted again. Send
an idempotency key with the request to make it safe to retry; see
[Idempotency](../web-api/idempotency.md). The full request and response shapes are
in the [REST API reference](~/web-api/reference/fargo.swagger.json).
