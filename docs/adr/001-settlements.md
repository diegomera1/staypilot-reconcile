# ADR 001 · Reconcile every movement before considering the net

**Accepted for the isolated simulator.**

## Inputs and authority

A statement may include the same transport row twice or two distinct refund postings. A single net amount cannot distinguish them. The service accepts a bounded snapshot in [ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/minimal-apis/overview?view=aspnetcore-10.0) on an isolated Linux container. The operator must supply a property credential. There is no durable balance, bank integration, payment transport or automatic recovery action.

The request is limited to 256 KiB, 500 ledger entries and 500 statement lines. Allow only the simulator and USD. An amount is a positive integer magnitude in cents, up to 1,000,000,000 per input, with a negative sign applied only for a refund. Totals use checked integral arithmetic. [Unknown fields](https://learn.microsoft.com/en-us/dotnet/standard/serialization/system-text-json/missing-members) and [duplicate JSON properties](https://learn.microsoft.com/en-us/dotnet/api/system.text.json.jsonserializeroptions.allowduplicateproperties?view=net-10.0) are rejected. The grammar excludes customer names, notes and card data.

## Algorithm

1. Verify that every ledger reference, parent and external line identifier has the authenticated property prefix. Reject duplicate ledger references. Validate the ledger in two passes so a refund may precede its parent.
2. Match the StayPilot rules. A paid or review-state payment contributes its amount. A refund contributes a negative amount only after success. Review-state movements always need human attention. Each refund must match a single captured payment in full.
3. Index statement lines by line ID. The same ID and content is a replay. The same ID with different content is a conflict and aborts the comparison. Distinct IDs for one reference are all counted and marked for investigation.
4. Group by movement reference and take the union of ledger and statement keys. Classify omissions, orphans, amount and type differences, unsettled postings, repeated postings and manual review cases. Sort keys and line IDs with ordinal comparison. The same inputs in any order give the same report.
5. Sum reported minus expected. Any flagged row forces review even when the net is zero. An empty or fully excluded batch gets `no_postings`. A clear batch with at least one matched row gets `balanced`.

Indexing is linear in the number of rows before sorting. Sorting is bounded by O(n log n). The in-memory data is proportional to the batch. The alternative of streaming postings would need a scope-specific idempotency store, batch closure semantics and an explicit retention policy. Reusing that design for actual financial data would need a different assurance boundary, a bank or processor contract and explicit approval.

## Fixture mapping

The original Rails fixtures generate random UUIDs. To compare independently computed controls, the read-only adapter sorts stays by unit and check-in for the known seed. Units in order are `101, 102, 103, 104, C1, C2, C3, T1, T2, T3`. Starting at one, compute `unit × 100 + stay × 10 + purpose`. A deposit uses purpose zero and a balance uses one. Prefix this with the property and P, or R for its refund. Never treat these labels as a stable identifier outside the fixed fixtures. Adding or moving a booking can change the ordinal.

The CSV is calculated from the StayPilot seed itinerary and unit prices, independently of the response returned by Rails. Unit 101 has a four-night stay at 8,400 cents per night. The 30 percent deposit is 10,080 cents and the balance 23,520. The third stay in 103 has two nights at 9,800 cents. The refund control is 5,880 cents. [Initial controls](../../fixtures/settlements.csv) and [supplement](../../fixtures/refunds.csv) are versioned separately.

The browser uses a smaller, separate teaching set, including a refund example for Río Claro. It does not claim the seeded Río Claro ledger actually contains that refund. The JSON endpoint never populates the browser examples. Local follow-up flags select only printed training references and never mark an exception as resolved.
