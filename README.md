# ModularBlazor.Module.ERP.Manufacturing

Manufacturing for the ModularBlazor ERP: bills of materials and work orders, with stock moved through Inventory. See `erp-architecture-plan.md`, phase 14 (slices M0 to M6).

**Status: M5 (module version 0.6.0): orders are published to Reporting (`erp-manufacturing.order-changed.v1`) for its production tile, and `POST replay/{company}` sends them again.** M4: Bills of materials and work orders, the stock moves through Inventory, and costing (time worked, variance, the completion entry in Finance, the batch trace, Excel): its own copies of MasterData's companies and items and of Inventory's last cost per item (`erp-inventory.stock-posted.v1`) and warehouses (`erp-inventory.warehouse-changed.v1`), nine permissions, the dashboard (header only), the bills, the orders and the reports. **Needs Inventory 0.3.0** (it makes the stock documents).

- **API** (`/api/erp-manufacturing`): `dashboard/{company}` (header only) and `items?search=&usableOnly=` (up to 500 items, by code) need `erp-manufacturing.read`. The bills (`boms`) need `erp-manufacturing.boms.read` to look, `.write` to write, copy, submit, reopen and delete, and `.approve` to approve or reject:

  | Call | Does |
  | --- | --- |
  | `GET boms?item=&status=` | the bills, by item and version name |
  | `GET boms/{id}` | one bill with its components and operations |
  | `POST boms`, `PUT boms/{id}` | make a draft; change a draft (all its lines, with the version the caller saw) |
  | `DELETE boms/{id}` | delete a draft |
  | `POST boms/{id}/copy` | a new draft with the same lines under a new version name (the way to change an approved bill) |
  | `POST boms/{id}/submit`, `reopen`, `approve`, `reject` | the moves; reject needs a reason |
  | `GET boms/{id}/cost/{company}` | what one batch costs in that company today |

- **Work orders** (`orders`, needs `erp-manufacturing.orders.read` to look and `.write` to make, change, release, cancel and delete):

  | Call | Does |
  | --- | --- |
  | `GET orders/{company}?status=&item=` | the company's orders, newest number first |
  | `GET orders/{company}/{id}` | one order with its lines and planned cost |
  | `POST orders/{company}`, `PUT orders/{company}/{id}` | make a draft; change a draft (bill, quantity, warehouse, dates; with the version the caller saw) |
  | `DELETE orders/{company}/{id}` | delete a draft |
  | `POST orders/{company}/{id}/release`, `cancel` | release; cancel with a reason |
  | `GET orders/warehouses/{company}?activeOnly=` | the company's warehouses from the copy, to pick from |

- **An order:** a company, an approved bill (so the item), a quantity to make, one active warehouse of the company and a start date (an end date is optional, not before the start). It is numbered `WO-<year>-<six digits>` per company and year, in the transaction that saves it, so a refused order takes no number and there are no gaps. Statuses: draft, released, in-progress, completed, cancelled; M2 moves an order from draft to released or cancelled (in-progress and completed come with the stock moves in M3).
- **Release:** the bill must still be the approved one (if a newer version was approved meanwhile, change the draft to the item's active bill first; otherwise the release is a 409). The bill's lines are copied onto the order scaled by quantity over batch quantity: each component's quantity with scrap included, each operation's minutes. A later change of the bill never alters a released order. While a draft, the card shows a *preview* of the same scaling.
- **Cancel:** a draft or released order that nothing was issued for, with a reason; the order is kept.
- **Planned cost of an order:** the scaled components at the company's last item cost plus the operations, as for a bill; components with no cost known are counted as missing.
- **Warehouses:** copied from Inventory's `warehouse-changed` event. A module added after the warehouses were made gets them from Inventory's replay (`POST /api/erp-inventory/replay/{company}` sends every warehouse on its first page).
- **Production through Inventory (M3)** (needs `erp-manufacturing.orders.produce`). Manufacturing keeps no stock; it *asks* and Inventory makes its own stock document, which it posts at once:

  | Call | Does |
  | --- | --- |
  | `POST orders/{company}/{id}/issue` `{ version, lines: [{ itemCode, quantity }], date? }` | asks Inventory to take components out of the order's warehouse (`MAIN` location) at its average cost |
  | `POST orders/{company}/{id}/receive` `{ version, quantity, batch?, expiry?, serials?, date? }` | asks Inventory to receive finished goods at the order's unit cost |
  | `POST orders/{company}/{id}/complete` `{ version }` | closes an in-progress order with some goods received, even if less than the order's quantity |

  - **Requests and answers.** The request is an event (`erp-manufacturing.issue-requested.v1`, `receipt-requested.v1`) published in the same save as the order's new pending request; its id is the order's number and the request's number (`WO-2027-000001:3`). Inventory answers with `erp-inventory.production-answered.v1`: posted (its stock document's number and what each move was worth, with batch or serial number) or refused (the reason). The order keeps each request: *pending*, *posted* or *refused* with the reason, which the order card shows. A refused request moved nothing and can be asked again. **One request waits at a time**, so a second is refused (409) until the answer arrives; the card has a *Refresh* button.
  - **Issue.** The order is released or in progress; each line is a component of the order and at most what is still to issue; a **partial issue** is allowed. The first posted issue makes the order *in progress*. The order keeps the quantity and value issued per component (Inventory's average cost at the time), and the moves (item, batch or serial, quantity, value) for tracing in M4. Components of a tracked item are taken by Inventory's rule: the batches that expire first, the oldest serial numbers.
  - **Receive.** The order is in progress; at most what is still to make; and **no more finished goods than the materials issued so far cover** (the share received, times each component's quantity, must be issued). The unit cost is *the value issued so far spread over the units it makes (with everything issued, over the order's quantity), plus the operations' planned cost per unit*, rounded to six decimals, so a first partial receipt is not cheaper than the last; Inventory books the goods in at that cost (so Inventory's last cost of the finished item follows). A finished item tracked by batch needs a batch (and an expiry date if it expires); one tracked by serial number needs its serial numbers, one per unit. When the received quantity reaches the order's quantity the order is **completed**; to stop short, *Complete* it once some goods are received.
  - **Cancel** is only for an order nothing was issued for and with no request waiting; once materials are issued the order goes on or is completed.
  - **Still not built:** giving unused components back (a reversal of Inventory's issue document on its screen does it, but Manufacturing does not hear of it yet) and locations other than `MAIN`.
- **Order events and replay (M5).** After each move that changes an order (release, cancel, complete, an answer from Inventory, time booked) the module publishes `erp-manufacturing.order-changed.v1`, in the same save: company, order number, item, quantity, status, received quantity, materials issued, operations worked, currency, completion day and the order's version. Totals only: never a line, a lot or a person; a draft publishes nothing. Reporting keeps one row per order (a newer version replaces it) for its *Production* tile. `POST /api/erp-manufacturing/replay/{company}` (needs `erp-manufacturing.replay`) sends every order that has left draft again, for a Reporting added later; it changes nothing here.
- **Costing (M4).**
  - **Time worked.** `POST orders/{company}/{id}/time` `{ version, lines: [{ lineNumber, minutes }] }` (needs `orders.produce`) books the minutes really worked per operation on a released or in-progress order, replacing what was typed before; the cost is the minutes at the order's rate per hour. Nothing typed in is nothing booked (the plan is not assumed).
  - **The plan is frozen when the order is released:** the components' quantity at each item's average cost then (`plannedMaterials`; unknown if some item had no cost yet) and the operations as copied from the bill. A later cost change never alters it.
  - **Variance** (materials and operations, positive costs more than planned): actual (issued, and time worked) against the plan *for the share made* (received over ordered), so an order closed short is not shown as a saving.
  - **The completion entry.** When the order completes (the last goods received, or *Complete* by hand) it publishes `erp-manufacturing.posting-requested.v1` for Finance: document type `production-completion`, id `{company}:{order number}`, dated the completion day, in the company's currency. Lines: `work-in-progress` (received value less issued, so work in progress closes), `labour-absorbed` (the time worked, at the rate) and `production-variance` (issued less received plus the time worked, which is what is left over); negative amounts take back, and a zero line is left out. They balance. An order with nothing to book sends nothing. Finance answers (`entry-posted`, `posting-rejected`); the order card shows the entry number or the refusal and *Send to Finance* sends it again (`POST orders/{company}/{id}/ledger`). **The accountant adds the posting rules** for `production-completion`: `work-in-progress` debit, `labour-absorbed` credit, `production-variance` debit (a negative variance flips to credit); until then the card shows Finance's refusal.
  - **Reports** (`reports.read`; Excel with `reports.export`, English or Arabic by `arabic=true`): `GET reports/{company}/variance?from=&to=` (orders completed in the period, default the year so far: planned and actual materials and operations, variances, percent, totals) and `GET reports/{company}/trace?item=&lot=` (a finished batch or serial number and the orders that made it with the component lots they used, or a component lot and the orders that used it with the lots they made). Each has `/export`. The trace is per order, not per unit: an order's whole issue is shown against each lot it made. The page *Production reports* shows both with the *Export to Excel* button.
  - **Finance.** Inventory posts its documents to Finance under the document types `production-issue` (roles `stock` out, `work-in-progress`) and `production-receipt` (`stock` in, `work-in-progress` against it). The accountant adds those posting rules (Finance's *Posting* screen); until then Inventory shows the documents as *Rejected* by Finance and *Send to Finance again* sends them once the rule is there. The stock stands either way.
- **A bill:** belongs to the tenant, like the item. For one finished item, a version name (once per item), a batch quantity (what one run makes) and lines: components (an item, a quantity for the batch, a scrap percent 0 to 100) and operations (a name, minutes for the batch, a cost per hour). One level: a component that is itself made has its own bill. The finished item and every component must be stocked and active; a component is named once and is never the finished item.
- **Approval:** draft, submitted, then approved by someone other than the person who submitted it, or rejected with a reason (a rejected bill may be reopened). Approved is locked and is the item's **active** bill; approving another version of the item retires the earlier one (retired bills are kept). A stale version in a change, a move the state does not allow and a broken rule (a service as a component, a bill without components) are all 409; an unknown item or bill is 404.
- **Planned cost:** for a company, each component's quantity with scrap (quantity times 1 plus scrap/100) at the item's **last cost** in that company, plus each operation's minutes over 60 times its rate. The last cost comes from Inventory's posted stock documents: the value of a move over its quantity (a receipt gives the price paid, an issue the average cost then; a reversal and a move with no value are skipped; an older document than the one held changes nothing). A component with no cost yet is counted (`missingCosts`) and adds nothing, so the total is then a floor. It is a planning figure; Inventory's stock value is the book value.
- **Items that can be made or used:** stocked and active. A service is not stocked. The item's unit comes with it (`unitCode`); units are not copied on their own, since an item carries its unit's code and a bill only needs that code.
- **A company or item the module has not heard of** (made before Manufacturing was installed): the company is asked of MasterData once, as the caller. Items are not asked for: run MasterData's replay once after installing Manufacturing (`POST /api/erp-masterdata/replay`, needs `erp-masterdata.replay`; it sends every company and item again and a module that holds the version ignores it).
- **Screens** (menu *Manufacturing*): *Dashboard*, *Bills of materials*, *Work orders* and *Production reports*. All use MudTail's page header; the bills and orders lists are MudTail data tables. The cards, the line tables, the cost panel and the forms are plain markup (MudTail has no card, editable grid or form components yet).
- **Costs for a module added later:** run Inventory's replay once after installing Manufacturing (`POST /api/erp-inventory/replay/{company}`, needs `erp-inventory.replay`): it sends the posted documents again and the last cost fills. Until then a cost shows missing.

## Plan

| Slice | Delivers |
| --- | --- |
| M0 **Built (local)** | This repo: the module, company and item copies, permission, dashboard, added to the Suite as the fourteenth module |
| M1 **Built (local)** | Bills of materials: one level, versions, scrap %, operations (minutes x rate), approved by a second person, one active per item, copy to a new version, planned cost |
| M2 **Built (local)** | Work orders: copy the active bill scaled to the quantity on release; statuses |
| M3 **Done** | Issue and receive through Inventory (request events; Inventory answers with cost); Finance posting |
| M4 **Built (local)** | Cost per order, time worked, variance, the completion entry, trace, Excel |
| M5 **Built (local)** | A tile on Reporting's dashboard through an event; replay |
| M6 | Run in the Suite end to end |

Assumed until answered: one-level bills, no MRP, no subcontracting, no by-products, no standard costing, cost taken from Inventory.

## Layout

Same layers as the other ERP modules: `Core` (company, item and item-cost copies, the bill), `UseCases`, `Infrastructure` (EF Core, migrations for PostgreSQL, SQL Server, MySQL and Oracle, tested on PostgreSQL only, HTTP to MasterData), `Web` (module entry, endpoints), `Client` (NSwag client from `src/openapi/erp-manufacturing.json`), `Admin` (Blazor screen, Arabic and English). Tests: unit, integration (PostgreSQL in a container), Admin (bUnit).
Module id and route `erp-manufacturing`; settings section `Manufacturing` (`ApiBaseUrl`); schema `erp_manufacturing`; API under `/api/erp-manufacturing`.

## Developing

```powershell
dotnet build ModularBlazor.Module.ERP.Manufacturing.slnx
dotnet run --project tests/ModularBlazor.Module.ERP.Manufacturing.UnitTests
dotnet run --project tests/ModularBlazor.Module.ERP.Manufacturing.IntegrationTests   # needs Docker
dotnet run --project tests/ModularBlazor.Module.ERP.Manufacturing.Admin.Tests
```
