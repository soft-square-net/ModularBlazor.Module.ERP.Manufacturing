# ModularBlazor.Module.ERP.Manufacturing

Manufacturing for the ModularBlazor ERP: bills of materials and work orders, with stock moved through Inventory. See `erp-architecture-plan.md`, phase 14 (slices M0 to M6).

**Status: M1 (module version 0.2.0).** Bills of materials on top of M0's module: its own copies of MasterData's companies and items and of Inventory's last cost per item (`erp-inventory.stock-posted.v1`), four permissions, the dashboard (header only) and the bills.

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

- **A bill:** belongs to the tenant, like the item. For one finished item, a version name (once per item), a batch quantity (what one run makes) and lines: components (an item, a quantity for the batch, a scrap percent 0 to 100) and operations (a name, minutes for the batch, a cost per hour). One level: a component that is itself made has its own bill. The finished item and every component must be stocked and active; a component is named once and is never the finished item.
- **Approval:** draft, submitted, then approved by someone other than the person who submitted it, or rejected with a reason (a rejected bill may be reopened). Approved is locked and is the item's **active** bill; approving another version of the item retires the earlier one (retired bills are kept). A stale version in a change, a move the state does not allow and a broken rule (a service as a component, a bill without components) are all 409; an unknown item or bill is 404.
- **Planned cost:** for a company, each component's quantity with scrap (quantity times 1 plus scrap/100) at the item's **last cost** in that company, plus each operation's minutes over 60 times its rate. The last cost comes from Inventory's posted stock documents: the value of a move over its quantity (a receipt gives the price paid, an issue the average cost then; a reversal and a move with no value are skipped; an older document than the one held changes nothing). A component with no cost yet is counted (`missingCosts`) and adds nothing, so the total is then a floor. It is a planning figure; Inventory's stock value is the book value.
- **Items that can be made or used:** stocked and active. A service is not stocked. The item's unit comes with it (`unitCode`); units are not copied on their own, since an item carries its unit's code and a bill only needs that code.
- **A company or item the module has not heard of** (made before Manufacturing was installed): the company is asked of MasterData once, as the caller. Items are not asked for: run MasterData's replay once after installing Manufacturing (`POST /api/erp-masterdata/replay`, needs `erp-masterdata.replay`; it sends every company and item again and a module that holds the version ignores it).
- **Screens** (menu *Manufacturing*): *Dashboard* and *Bills of materials*. Both use MudTail's page header; the bills list is a MudTail data table. The cards, the line tables, the cost panel and the forms are plain markup (MudTail has no card, editable grid or form components yet).
- **Costs for a module added later:** Inventory's stock documents are not replayed; the last cost fills as documents are posted. Until then a cost shows missing.

## Plan

| Slice | Delivers |
| --- | --- |
| M0 **Built (local)** | This repo: the module, company and item copies, permission, dashboard, added to the Suite as the fourteenth module |
| M1 **Built (local)** | Bills of materials: one level, versions, scrap %, operations (minutes x rate), approved by a second person, one active per item, copy to a new version, planned cost |
| M2 | Work orders: copy the active bill scaled to the quantity on release; statuses |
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
