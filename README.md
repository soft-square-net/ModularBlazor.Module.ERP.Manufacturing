# ModularBlazor.Module.ERP.Manufacturing

Manufacturing for the ModularBlazor ERP: bills of materials and work orders, with stock moved through Inventory. See `erp-architecture-plan.md`, phase 14 (slices M0 to M6).

**Status: M2 (module version 0.3.0).** Bills of materials and work orders: its own copies of MasterData's companies and items and of Inventory's last cost per item (`erp-inventory.stock-posted.v1`) and warehouses (`erp-inventory.warehouse-changed.v1`), six permissions, the dashboard (header only), the bills and the orders. Nothing moves stock yet (M3).

- **API** (`/api/erp-manufacturing`): `dashboard/{company}` (header only until M5) and `items?search=&usableOnly=` (up to 500 items, by code) need `erp-manufacturing.read`. The bills (`boms`) need `erp-manufacturing.boms.read` to look, `.write` to write, copy, submit, reopen and delete, and `.approve` to approve or reject:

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
- **Cancel:** a draft or released order, with a reason; the order is kept. (Once materials are issued, M3 will refuse it.)
- **Planned cost of an order:** the scaled components at the company's last item cost plus the operations, as for a bill; components with no cost known are counted as missing.
- **Warehouses:** copied from Inventory's `warehouse-changed` event. Inventory's replay does not send warehouses yet, so a module added after the warehouses were made learns each one when it next changes (M3 asks Inventory to replay them).
- **A bill:** belongs to the tenant, like the item. For one finished item, a version name (once per item), a batch quantity (what one run makes) and lines: components (an item, a quantity for the batch, a scrap percent 0 to 100) and operations (a name, minutes for the batch, a cost per hour). One level: a component that is itself made has its own bill. The finished item and every component must be stocked and active; a component is named once and is never the finished item.
- **Approval:** draft, submitted, then approved by someone other than the person who submitted it, or rejected with a reason (a rejected bill may be reopened). Approved is locked and is the item's **active** bill; approving another version of the item retires the earlier one (retired bills are kept). A stale version in a change, a move the state does not allow and a broken rule (a service as a component, a bill without components) are all 409; an unknown item or bill is 404.
- **Planned cost:** for a company, each component's quantity with scrap (quantity times 1 plus scrap/100) at the item's **last cost** in that company, plus each operation's minutes over 60 times its rate. The last cost comes from Inventory's posted stock documents: the value of a move over its quantity (a receipt gives the price paid, an issue the average cost then; a reversal and a move with no value are skipped; an older document than the one held changes nothing). A component with no cost yet is counted (`missingCosts`) and adds nothing, so the total is then a floor. It is a planning figure; Inventory's stock value is the book value.
- **Items that can be made or used:** stocked and active. A service is not stocked. The item's unit comes with it (`unitCode`); units are not copied on their own, since an item carries its unit's code and a bill only needs that code.
- **A company or item the module has not heard of** (made before Manufacturing was installed): the company is asked of MasterData once, as the caller. Items are not asked for: run MasterData's replay once after installing Manufacturing (`POST /api/erp-masterdata/replay`, needs `erp-masterdata.replay`; it sends every company and item again and a module that holds the version ignores it).
- **Screens** (menu *Manufacturing*): *Dashboard*, *Bills of materials* and *Work orders*. All use MudTail's page header; the bills and orders lists are MudTail data tables. The cards, the line tables, the cost panel and the forms are plain markup (MudTail has no card, editable grid or form components yet).
- **Costs for a module added later:** run Inventory's replay once after installing Manufacturing (`POST /api/erp-inventory/replay/{company}`, needs `erp-inventory.replay`): it sends the posted documents again and the last cost fills. Until then a cost shows missing.

## Plan

| Slice | Delivers |
| --- | --- |
| M0 **Built (local)** | This repo: the module, company and item copies, permission, dashboard, added to the Suite as the fourteenth module |
| M1 **Built (local)** | Bills of materials: one level, versions, scrap %, operations (minutes x rate), approved by a second person, one active per item, copy to a new version, planned cost |
| M2 **Built (local)** | Work orders: copy the active bill scaled to the quantity on release; statuses |
| M3 | Issue and receive through Inventory (request events; Inventory answers with cost); Finance posting |
| M4 | Cost per order, reports, Excel, trace |
| M5 | A tile on Reporting's dashboard through an event; replay |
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
