# Business Rules

**Project:** Enterprise Supermarket Management System
**Phase:** 1 (rules design). Every rule below is written to be testable, and each one names the module that owns it. Rules marked **(owner)** need the owner's confirmation before implementation, because a wrong reading costs money.

## 1. Selling

| Id | Rule |
| --- | --- |
| BR-S-1 | A sale is one transaction: invoice, lines, payments, stock movements, balances, journal, cash movements and audit row commit together or not at all. |
| BR-S-2 | An issued invoice is never edited or deleted. Cancellation writes a reversal document that references it, and the original stays readable. |
| BR-S-3 | Every sale belongs to an open cashier session, one cashier, one terminal and one warehouse. A sale without an open session is refused. |
| BR-S-4 | Stock is deducted from the selling warehouse only. Other warehouses are untouched. |
| BR-S-5 | A sale cannot take a balance below zero unless `BusinessSettings.AllowNegativeStock` is on **(owner)**, and then the sale is flagged in the stock report. |
| BR-S-6 | Payments plus credit must equal the invoice total exactly. Overpayment becomes change for cash, and is refused for non-cash methods. |
| BR-S-7 | The same idempotency key never creates a second invoice; a retry returns the first one. |
| BR-S-8 | Two terminals selling the last unit at the same moment: one succeeds, the other gets 409 with the available quantity. The database enforces this with a conditional update, not only the application. |
| BR-S-9 | Expired stock cannot be sold. A batch with `ExpiresOn` before the business date is excluded from allocation. |
| BR-S-10 | A sale for a customer with a price list uses that list, even when the sales type says retail. The customer's list wins over the sales type. |
| BR-S-11 | Suspended sales are carts, not invoices: no stock, no number, no accounting. They expire after a configurable time (default 24 hours) and are then discarded with a log line. |

## 2. Pricing precedence

Resolved by one engine, in this order. The first rule that applies wins, and the name of the rule is stored on the invoice line.

| Order | Id | Rule | Example |
| --- | --- | --- | --- |
| 1 | BR-P-1 | An explicit override by a permission holder, recorded with the original price | Manager sets 30.00 on a 32.50 item |
| 2 | BR-P-2 | Active promotion for the product or its category, if the sales type allows promotions | 20% off dairy this week |
| 3 | BR-P-3 | Customer-specific price for the product and unit | VIP customer price 28.00 |
| 4 | BR-P-4 | The customer's price list price for the product and unit | Wholesale list 29.75 |
| 5 | BR-P-5 | Quantity tier that the line quantity reaches, for the applicable sales type | 60+ pieces at 9.00 |
| 6 | BR-P-6 | The sales type's default price on the unit (wholesale, semi-wholesale, retail) | Retail 32.50 |
| 7 | BR-P-7 | The product unit's default price | 32.50 |
| 8 | BR-P-8 | The product's base price converted to the selling unit by the factor | base 1.00 per piece, carton of 24 = 24.00 |
| 9 | BR-P-9 | No price found: the line is refused with `price_missing`, never sold at zero | A new product with no price |

Notes:

- A tier applies to the whole line, not progressively. 60 pieces do not get 11 at the first price and 49 at the second.
- A promotion never applies to wholesale unless the promotion says so.
- Changing a price list never changes an issued invoice or a completed return.
- Discounts: a line or invoice discount reduces the line net before tax. The permission `sales.discount-approve` is required above the configured limit (default 5%), and every discount is attributed to a user in the audit log.
- Worked example: 20 cartons of water, carton factor 24, wholesale customer with a list price of 55.00 per carton and a tier of 50.00 from 10 cartons. The list price wins (BR-P-4 before BR-P-5), so the line is 20 x 55.00 = 1,100.00, and the tier does not apply because the list is more specific. If the customer had no list, the tier would apply.

## 3. Tax and rounding

| Id | Rule |
| --- | --- |
| BR-T-1 | Tax is per line: `round(lineNet x rate / 100, 2)`, then summed. Never tax on the invoice total only, because that produces cent differences against the line detail. |
| BR-T-2 | Rounding is half away from zero at 2 decimals for money, and at 4 decimals for unit prices. One `Money` type in the Domain owns it; nothing else rounds. |
| BR-T-3 | A discount reduces the line net before tax. |
| BR-T-4 | The invoice stores subtotal, discount, tax and total. The total equals the sum of line totals plus tax, and a test asserts this for every generated invoice. |
| BR-T-5 | The tax rate is configuration per tax category, default 14% **(owner)**, copied onto the line at sale time so a later rate change does not rewrite history. |
| BR-T-6 | Prices are entered tax-inclusive or tax-exclusive per setting, and the invoice shows the breakdown either way. The default is tax-inclusive, because that is how Egyptian retail prices are displayed **(owner)**. |
| BR-T-7 | No claim of Tax Authority compliance appears anywhere until the adapter is accepted by the authority. Until then the UI says "not connected". |

## 4. Units and quantities

| Id | Rule |
| --- | --- |
| BR-U-1 | Stock is stored in base units only, as a decimal with 4 places. |
| BR-U-2 | Every selling unit has a factor to the base unit, greater than zero. A unit with no factor cannot be sold. |
| BR-U-3 | Selling a carton of 24 deducts 24 base units; selling 0.75 kg deducts 0.75 kg. |
| BR-U-4 | A product that does not allow fractions refuses a fractional quantity on its count units; weighed products allow them. |
| BR-U-5 | A conversion never produces a negative quantity and never silently rounds: a quantity that does not convert exactly is refused, or rounded only where the unit allows fractions. |
| BR-U-6 | The purchase unit may differ from the selling unit; receiving 10 cartons adds 240 base units. |
| BR-U-7 | Quantity on the invoice is stored in the sold unit, with the factor and the base quantity, so a later unit change cannot rewrite history. |

## 5. Stock, batches and valuation

| Id | Rule |
| --- | --- |
| BR-I-1 | Every quantity change writes exactly one signed stock movement with a reference to its document. |
| BR-I-2 | The balance equals the sum of movements for that warehouse and product. A nightly check reports drift; it never auto-corrects it. |
| BR-I-3 | Batch-tracked products allocate FEFO: earliest expiry first, then earliest received, then lowest id. Expired batches are never allocated. |
| BR-I-4 | An authorised user may override FEFO with a reason; the override is stored on the movement and audited. |
| BR-I-5 | A transfer does not change total business stock when shipped. It moves quantity to in-transit and back on receipt. A discrepancy on receipt is an explicit adjustment with a reason. |
| BR-I-6 | Transfer states: Draft to Approved to Shipped to Received. Any other transition is refused (409 `invalid_state`). Cancellation is allowed only before shipping. |
| BR-I-7 | The person who approves a transfer cannot be the person who requested it. |
| BR-I-8 | A physical count that is approved writes one adjustment movement per differing line, with the variance as the quantity. It refuses to apply if the balance changed since the count started. |
| BR-I-9 | Inventory value is moving weighted average cost per warehouse, and every valuation report names the method. |
| BR-I-10 | Damage and expiry write-offs reduce sellable stock and are reported separately from adjustments. |

## 6. Returns

| Id | Rule |
| --- | --- |
| BR-R-1 | A return always references an original invoice line and cannot exceed sold quantity minus already returned quantity. |
| BR-R-2 | The refund uses the original unit price and the original tax rate, never today's price. |
| BR-R-3 | A partial return refunds the rounded share of the line total, so partial returns add up to the line exactly, with no cent left over. |
| BR-R-4 | The refund method is the original method where it is still usable (cash, card reversal), otherwise cash with a permission and a reason. |
| BR-R-5 | Returned goods re-enter sellable stock only when the line is marked restockable. Damaged, expired or inspection items go to a damage or quarantine adjustment. |
| BR-R-6 | A return after the cashier session closed posts to the current session and is flagged for the accountant. |
| BR-R-7 | A purchase return reduces stock and the supplier balance, and references the receipt or invoice it came from. |

## 7. Customers and credit

| Id | Rule |
| --- | --- |
| BR-C-1 | A retail sale needs no customer record. |
| BR-C-2 | A credit sale needs a customer with `AllowCredit` on its type and a credit limit above zero. |
| BR-C-3 | A sale that would take the balance above the limit is refused unless a holder of `customers.credit-override` approves, and the approval is stored with the invoice. |
| BR-C-4 | The customer balance is derived from ledger entries. No screen edits a balance directly. |
| BR-C-5 | Customer payments reduce the balance and are separate from sales; revenue and cash collected are never the same figure. |
| BR-C-6 | A statement lists invoices, returns and payments in date order with a running balance. |

## 8. Cashier sessions and cashboxes

| Id | Rule |
| --- | --- |
| BR-K-1 | One open session per terminal. A second open request is refused. |
| BR-K-2 | Opening cash is entered by the cashier and is the first movement of the session. |
| BR-K-3 | Expected cash = opening + cash sales + deposits - cash refunds - expenses - withdrawals. It is computed, never typed. |
| BR-K-4 | Closing requires the counted amount. A variance needs a reason and the `pos.session-close-variance` permission. |
| BR-K-5 | Every cash movement records type, amount, method, source, reference, user and time. |
| BR-K-6 | A cashbox balance equals the sum of its movements. A cash transfer between boxes writes both sides in one transaction. |
| BR-K-7 | Non-cash payments (card, wallet, transfer) do not enter the drawer, but they do enter the session summary and the cashbox reconciliation by method. |

## 9. Purchasing

| Id | Rule |
| --- | --- |
| BR-PU-1 | Stock increases at goods receipt only, never at order or invoice. |
| BR-PU-2 | A receipt against an order cannot exceed the ordered quantity plus a configured tolerance (default 0), and cannot include a product that is not on the order. |
| BR-PU-3 | A receipt refuses expired stock and refuses a batch number that already exists with a different expiry. |
| BR-PU-4 | Landed costs (freight, duty, handling) are distributed across receipt lines by value, and each line's share is stored. |
| BR-PU-5 | A purchase invoice references a receipt or stands alone with a reason. Posting it twice is refused by idempotency. |
| BR-PU-6 | A supplier payment reduces the supplier balance; a purchase invoice increases it. Neither changes stock. |
| BR-PU-7 | Purchase returns reference the receipt or invoice line, and cannot exceed what was received and not yet returned. |

## 10. Accounting postings

Every financial event posts balanced journal lines. The chart is fixed; the codes below are the seed.

| Event | Debit | Credit |
| --- | --- | --- |
| Cash sale | Cash on hand (or Card clearing by method) | Sales revenue, and VAT payable for the tax part |
| Credit sale | Accounts receivable (customer) | Sales revenue, and VAT payable |
| Cost of goods sold on a sale | Cost of goods sold | Inventory |
| Sale return | Sales revenue, VAT payable | Cash or accounts receivable, and Inventory to COGS reversal |
| Goods receipt with invoice | Inventory, VAT input | Accounts payable (supplier) |
| Supplier payment | Accounts payable | Cash or bank |
| Customer payment | Cash or bank | Accounts receivable |
| Expense | Expense account | Cash or bank |
| Stock adjustment (shortage) | Inventory loss | Inventory |
| Stock adjustment (surplus) | Inventory | Inventory gain |
| Opening balance | Per account | Per account, balancing against opening equity |

Rules:

- BR-A-1 | Revenue is recognised at invoice issue, not at collection.
- BR-A-2 | COGS uses the cost stored on the sale line (`UnitCostAtSale`), so a later purchase price never rewrites past profit.
- BR-A-3 | Gross profit = revenue - COGS. Net profit = gross profit - expenses for the period. The two are reported separately and never mixed.
- BR-A-4 | A reversal references the original entry and posts the opposite sides; the original stays.
- BR-A-5 | An entry that does not balance is refused by the posting service, and a test asserts balance for every event type.
- BR-A-6 | A closed fiscal period cannot receive new postings; a correction goes to the open period with a reference to the closed one.

## 11. Permissions and audit

| Id | Rule |
| --- | --- |
| BR-X-1 | Every sensitive action is authorised on the server. Hiding a button is a convenience, never the control. |
| BR-X-2 | Permissions are checked against the database on every request, so a revoke takes effect immediately. |
| BR-X-3 | Every change to prices, discounts, stock, credit, permissions, backups and settings writes an audit row in the same transaction. |
| BR-X-4 | The audit log is append-only through the API and hash chained; editing a row breaks verification. |
| BR-X-5 | The last active Owner cannot be disabled, deleted or demoted. |
| BR-X-6 | An Administrator cannot modify an Owner account or the Owner-only settings (backup key, restore, audit retention, business settings). |

### 11.1 Licensing: Super Admin and Owner

| Id | Rule |
| --- | --- |
| BR-L-1 | The Super Admin is the vendor's account and holds no business permission. It never appears on a sale, a report or an approval. |
| BR-L-2 | Only the Super Admin creates, disables or replaces the Owner. The Owner cannot see, edit, disable or demote the Super Admin, and no request from the Owner can change the licence. |
| BR-L-3 | The Owner grants roles and permissions only inside the ceiling the Super Admin set. A key outside the ceiling is refused by the server, not only hidden in the screen. |
| BR-L-4 | Active users cannot exceed the seat count. A refusal names the limit and who to ask. Lowering the count never deletes a user; it blocks new activations and lists who must be deactivated. |
| BR-L-5 | Withdrawing a seat revokes that user's sessions and refuses sign-in; withdrawing a permission refuses the next request that needs it. Neither deletes history: no invoice, movement or journal entry is removed by a licensing change. |
| BR-L-6 | Every licensing change is audited with before and after. The Super Admin's own actions are visible to the Super Admin only. |
| BR-L-7 | A fresh install creates the Super Admin only. Until it creates the Owner, the business screens are empty and refuse to open. |

## 12. Offline rules

| Id | Rule |
| --- | --- |
| BR-O-1 | An internet outage changes nothing for sales, printing or reporting on the LAN. |
| BR-O-2 | Shadow mode is off unless the owner enables it. When off, a terminal that cannot reach the server pauses selling and says so. |
| BR-O-3 | In shadow mode a terminal sells only within its reservation, at snapshot prices, with its own invoice range. |
| BR-O-4 | A shadow sale always posts on reconnect, even if stock went negative meanwhile; the difference becomes a reconciliation conflict, never a silent correction. |
| BR-O-5 | The terminal leaves shadow mode only when its queue is empty and the server confirms. |
| BR-O-6 | Every conflict is reviewed by a manager: accept, adjust with a reason, or convert to a return. |

## 13. Reporting definitions

| Figure | Definition |
| --- | --- |
| Sales | Sum of invoice totals, net of returns, for the period and filter |
| Gross profit | Sales revenue minus COGS of the items sold |
| Net profit | Gross profit minus expenses posted in the period |
| Inventory value | Sum of warehouse balances at moving weighted average cost |
| Cash in hand | Sum of cashbox movements, by box |
| Receivables | Sum of customer ledger debits minus credits |
| Payables | Sum of supplier ledger credits minus debits |
| Low stock | Balance at or below the product's minimum in that warehouse |
| Expiring | Batch expires within the configured horizon (default 90 days) |
| Slow mover | No sale in the configured window (default 60 days) |

Every report states its period, filters, and the definitions above on the page, so a figure can be argued about with the definition in view.

## 14. Decisions this document needs from the owner

| Id | Decision | Why it blocks work |
| --- | --- | --- |
| D-1 | ~~Database engine~~ **Answered 8 Dec 2026: SQL Server Express, with a yearly archive database** | Resolved; the archive job is part of Phase 5 |
| D-2 | VAT: is the shop registered, at 14%, prices tax-inclusive, and is an e-receipt obligation already in force for it | Affects every invoice total and the tax adapter |
| D-3 | Wholesale in the first release: tiers, credit customers, credit limits, statements | Changes the POS and the customer module scope |
| D-4 | Hardware actually owned: scanner, receipt printer width, label printer and language, drawer, scale, customer display | Blocks Phase 8 verification |
| D-5 | Receipt and label sizes and content, including logo, tax number, QR, return policy text | Blocks receipt templates |
| D-6 | Shadow mode on or off, and the reservation percentage | Blocks the offline design's defaults |
| D-7 | Negative stock allowed or refused | Blocks the stock guard's default |
| D-8 | Fiscal year (calendar or July to June) and the business day start (midnight or shift close) | Blocks period reports and closing |
| D-9 | ~~Owner and Super Admin: one account or two~~ **Answered 8 Dec 2026: two.** Super Admin is the vendor, Owner is the supermarket, with seats and a permission ceiling | Resolved, built into FR-LIC-1..7 and BR-L-1..7 |
| D-10 | Terminals and warehouses now, and expected in two years | Sizes the server and the load tests |
| D-11 | Semi-wholesale: a real price level with its own rules, or wholesale with a different discount | Blocks the pricing matrix |
| D-12 | Refund policy: original method only, or cash allowed with approval | Blocks returns |
