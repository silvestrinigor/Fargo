# Fargo - Feature Gaps / Issues to Fix Later

## Business / domain

### [ ] GAP-01 - Order / transaction flows (Tier 1)
No purchase orders, sales/outbound orders, receiving, put-away, picking, packing, or shipping. You can
only create/move/delete items directly. This is the single biggest gap for real use.

### [ ] GAP-02 - Reservations / allocations / available-to-promise (Tier 1)
`TotalCount` is raw on-hand only; two clients can both claim the same unit. No on-hand vs available vs
allocated concept.

### [ ] GAP-03 - Replenishment signals (Tier 2)
No reorder points, min/max levels, safety stock, or low-stock thresholds; system can't say *when* to
restock.

### [ ] GAP-04 - Lot / batch / serial / expiry tracking (Tier 1)
`ShelfLife` is article-level metadata only; no per-unit expiry date, lot number, or batch. Blocks FEFO
for food/pharma. Entity GUIDs are not managed serial numbers.

### [ ] GAP-05 - Stock adjustments / cycle counting / reconciliation (Tier 1)
Corrections are hard deletes or raw events, not counted-and-approved adjustments with reason codes
(expected vs actual).

### [ ] GAP-06 - Suppliers / customers (Tier 2)
No trading-partner entities to attach to receipts/shipments.

### [ ] GAP-07 - Cost / valuation / pricing (Tier 3)
No money concept, no unit cost, no FIFO/LIFO/average cost, no currency. Can't answer "what is this
inventory worth?"

### [ ] GAP-08 - Real locations + capacity enforcement (Tier 2)
Partitions are authorization boundaries, not physical bins/zones. `ArticleContainer.MaxMass` is defined
but NEVER checked on placement (PlaceInsideContainer / event movement validation ignore it). No
volume/slot/count capacity, no pick paths. (Enforcing MaxMass is a quick win - see below.)

### [ ] GAP-09 - Returns / RMA (Tier 3)
No returns flow: nothing records goods coming back against an outbound order or a customer, with a reason,
inspection and disposition (restock, scrap, return to supplier). Needs outbound orders and customers
(GAP-01 and GAP-06). Kit assembly and disassembly, previously part of this gap, is done.

---

## Platform / non-functional

### [ ] GAP-18 - CI integration tests (Tier 2)
Good domain/handler unit tests exist, but E2E drivers (WorkflowTest, SimulationWorker) need a live
instance; no automated integration tests with a throwaway DB (Testcontainers / WebApplicationFactory).
