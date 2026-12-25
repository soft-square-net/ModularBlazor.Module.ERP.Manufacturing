# ModularBlazor.Module.ERP.Manufacturing

Manufacturing for the ModularBlazor ERP: bills of materials and work orders, with stock moved through Inventory. See `erp-architecture-plan.md`, phase 14 (slices M0 to M6).

**Status: M0 (module version 0.1.0).** The module itself: its own copies of MasterData's companies (`erp-masterdata.company-changed.v1`) and items (`erp-masterdata.item-changed.v1`), one permission, an empty dashboard and the list of items a bill of materials may name. No bill of materials yet.

- **API** (`/api/erp-manufacturing`): `dashboard/{company}` (header only until M5) and `items?search=&usableOnly=` (up to 500 items, by code). Needs `erp-manufacturing.read`.
- **Items that can be made or used:** stocked and active. A service is not stocked. The item's unit comes with it (`unitCode`); units are not copied on their own, since an item carries its unit's code and a bill only needs that code.
- **A company or item the module has not heard of** (made before Manufacturing was installed): the company is asked of MasterData once, as the caller. Items are not asked for: run MasterData's replay once after installing Manufacturing (`POST /api/erp-masterdata/replay`, needs `erp-masterdata.replay`; it sends every company and item again and a module that holds the version ignores it).
- **Screen** (menu *Manufacturing*): *Dashboard*, MudTail's page header and plain markup for the company picker and the cards (MudTail has no card or form components yet).

## Plan

| Slice | Delivers |
| --- | --- |
| M0 **Built (local)** | This repo: the module, company and item copies, permission, dashboard, added to the Suite as the fourteenth module |
| M1 | Bills of materials: one level, versions, scrap %, operations (minutes x rate), approved by a second person, one active per item |
| M2 | Work orders: copy the active bill scaled to the quantity on release; statuses |
| M3 | Issue and receive through Inventory (request events; Inventory answers with cost); Finance posting |
| M4 | Cost per order, reports, Excel, trace |
| M5 | A tile on Reporting's dashboard through an event; replay |
| M6 | Run in the Suite end to end |

Assumed until answered: one-level bills, no MRP, no subcontracting, no by-products, no standard costing, cost taken from Inventory.

## Layout

Same layers as the other ERP modules: `Core` (company and account copies), `UseCases`, `Infrastructure` (EF Core, migrations for PostgreSQL, SQL Server, MySQL and Oracle, tested on PostgreSQL only, HTTP to MasterData), `Web` (module entry, endpoints), `Client` (NSwag client from `src/openapi/erp-manufacturing.json`), `Admin` (Blazor screen, Arabic and English). Tests: unit, integration (PostgreSQL in a container), Admin (bUnit).
Module id and route `erp-manufacturing`; settings section `Manufacturing` (`ApiBaseUrl`); schema `erp_manufacturing`; API under `/api/erp-manufacturing`.

## Developing

```powershell
dotnet build ModularBlazor.Module.ERP.Manufacturing.slnx
dotnet run --project tests/ModularBlazor.Module.ERP.Manufacturing.UnitTests
dotnet run --project tests/ModularBlazor.Module.ERP.Manufacturing.IntegrationTests   # needs Docker
dotnet run --project tests/ModularBlazor.Module.ERP.Manufacturing.Admin.Tests
```
