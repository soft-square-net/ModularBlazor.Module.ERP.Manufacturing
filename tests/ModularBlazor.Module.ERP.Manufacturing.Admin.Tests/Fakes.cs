using System.Net;
using System.Text;
using Microsoft.Extensions.Localization;
using soft.square.net.ModularBlazor.Abstractions.MudTail;
using soft.square.net.ModularBlazor.Abstractions.Shell;
using soft.square.net.Share.All.Localization;

namespace ModularBlazor.Module.ERP.Manufacturing.Admin.Tests;

/// <summary>What every component test registers: the module's texts through the platform's own localizer, a fake API.</summary>
public abstract class ManufacturingTestContext : BunitContext
{
    protected FakeApi Api { get; } = new();

    protected ManufacturingTestContext()
    {
        // The host's localizer: each assembly's embedded i18n/{culture}.json, keys are the English texts.
        Services.AddSingleton<IStringLocalizerFactory>(new EmbeddedJsonStringLocalizerFactory());
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(Api) { BaseAddress = new Uri("http://localhost/") });
        Services.AddSingleton(factory);
        Services.AddScoped<MudTailRuntime>();
        JSInterop.Mode = JSRuntimeMode.Loose;
        ComponentFactories.AddStub<PageHeader>();
    }

    /// <summary>Runs <paramref name="test"/> with the UI in <paramref name="culture"/>, as a user who chose that language.</summary>
    protected static void InCulture(string culture, Action test)
    {
        var before = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = new CultureInfo(culture);
            test();
        }
        finally
        {
            CultureInfo.CurrentUICulture = before;
        }
    }
}

/// <summary>The module's API, answered from memory; every call is recorded.</summary>
public sealed class FakeApi : HttpMessageHandler
{
    /// <summary>A request of order 9 to Inventory, as the API shows it.</summary>
    public static string Request(int number, string kind, string status, string summary, string? document = null, string? reason = null) => $$"""
        { "number": {{number}}, "kind": "{{kind}}", "status": "{{status}}", "quantity": 1, "summary": "{{summary}}", "requestedAt": "2027-03-16T09:00:00+00:00", "requestedBy": "cy", "answeredAt": null,
          "documentNumber": {{(document is null ? "null" : "\"" + document + "\"")}}, "reason": {{(reason is null ? "null" : "\"" + reason + "\"")}}, "value": 0 }
        """;

    /// <summary>Order 9 as the API shows it: 250 books from bill V1, paper and ink, one operation; a draft shows a preview of the bill.</summary>
    public static string Order(string status, int version, bool pending = false, string tracking = "None", decimal issued = 0, decimal received = 0, string requests = "", string ledger = "none", string? ledgerReason = null) => $$"""
        { "id": 9, "companyCode": "HQ", "number": "WO-2027-000001", "itemCode": "BOOK", "nameEn": "Book", "nameAr": "كتاب", "unitCode": "PCS", "quantity": 250, "bomId": 7, "bomName": "V1", "bomBatchQuantity": 100,
          "warehouseCode": "MAIN", "warehouseNameEn": "Main", "warehouseNameAr": "الرئيسي", "plannedStart": "2027-03-20", "plannedEnd": "2027-03-25", "status": "{{status}}", "preview": {{(status == "draft" ? "true" : "false")}}, "currency": "EGP",
          "components": [ { "lineNumber": 1, "itemCode": "PAPER", "nameEn": "Paper ream", "nameAr": "رزمة ورق", "unitCode": "PCS", "quantity": 525, "unitCost": 40, "cost": 21000, "issuedQuantity": {{issued}}, "issuedValue": {{issued * 3}}, "remaining": {{525 - issued}} },
                          { "lineNumber": 2, "itemCode": "INK", "nameEn": "Ink", "nameAr": "حبر", "unitCode": "L", "quantity": 6.25, "unitCost": null, "cost": null, "issuedQuantity": 0, "issuedValue": 0, "remaining": 6.25 } ],
          "operations": [ { "lineNumber": 1, "name": "Print", "minutes": 225, "ratePerHour": 120, "cost": 450, "actualMinutes": {{(status == "draft" ? "null" : "240")}}, "actualCost": {{(status == "draft" ? 0 : 480)}} } ],
          "materialsCost": 21000, "operationsCost": 450, "totalCost": 21450, "missingCosts": 1,
          "createdAt": "2027-03-15T09:00:00+00:00", "createdBy": "ann", "releasedAt": null, "releasedBy": null, "cancelledAt": null, "cancelledBy": null, "cancelledReason": null, "version": {{version}},
          "receivedQuantity": {{received}}, "receivedValue": {{received * 8}}, "issuedMaterialsValue": {{issued * 3}}, "unitCost": 8.3, "hasPendingRequest": {{(pending ? "true" : "false")}}, "tracking": "{{tracking}}",
          "requests": [ {{requests}} ], "completedAt": null, "completedBy": null,
          "plannedMaterials": 21000, "actualOperationsCost": 480, "materialsVariance": -300, "operationsVariance": 30, "ledgerStatus": "{{ledger}}", "ledgerEntry": {{(ledger == "posted" ? "\"JE-1\"" : "null")}}, "ledgerCode": null,
          "ledgerReason": {{(ledgerReason is null ? "null" : "\"" + ledgerReason + "\"")}} }
        """;

    /// <summary>Bill 7 as the API shows it: PAPER with 5 percent scrap and INK, one operation.</summary>
    public static string Bom(string status, int version, bool canDecide) => $$"""
        { "id": 7, "itemCode": "BOOK", "nameEn": "Book", "nameAr": "كتاب", "unitCode": "PCS", "name": "V1", "status": "{{status}}", "isActive": {{(status == "approved" ? "true" : "false")}}, "batchQuantity": 100,
          "components": [ { "lineNumber": 1, "itemCode": "PAPER", "nameEn": "Paper ream", "nameAr": "رزمة ورق", "unitCode": "PCS", "quantity": 200, "scrapPercent": 5, "quantityWithScrap": 210 },
                          { "lineNumber": 2, "itemCode": "INK", "nameEn": "Ink", "nameAr": "حبر", "unitCode": "L", "quantity": 2.5, "scrapPercent": 0, "quantityWithScrap": 2.5 } ],
          "operations": [ { "lineNumber": 1, "name": "Print", "minutes": 90, "ratePerHour": 120, "cost": 180 } ],
          "createdAt": "2027-03-15T09:00:00+00:00", "createdBy": "ann", "submittedAt": null, "submittedBy": null, "decidedAt": null, "decidedBy": null, "rejectedReason": null,
          "copiedFrom": null, "canBeDecidedByMe": {{(canDecide ? "true" : "false")}}, "version": {{version}} }
        """;

    public List<(string Method, string Path)> Calls { get; } = [];

    /// <summary>The paths a POST creates something at: answered 201, as the API does.</summary>
    public HashSet<string> Created { get; } = [];

    /// <summary>The body of each call that had one, by "METHOD path".</summary>
    public Dictionary<string, string> Bodies { get; } = [];

    public Dictionary<string, string> Answers { get; } = new()
    {
        ["/api/erp-masterdata/companies"] = """
            [ { "code": "HQ", "nameEn": "Nile Press", "nameAr": "دار النيل", "baseCurrency": "EGP" } ]
            """,
        ["/api/erp-manufacturing/boms"] = """
            [ { "id": 7, "itemCode": "BOOK", "nameEn": "Book", "nameAr": "كتاب", "name": "V1", "status": "draft", "batchQuantity": 100, "unitCode": "PCS", "components": 2, "operations": 1, "createdAt": "2027-03-15T09:00:00+00:00" } ]
            """,
        ["/api/erp-manufacturing/items"] = """
            [ { "code": "BOOK", "nameEn": "Book", "nameAr": "كتاب", "unitCode": "PCS", "isStockable": true, "tracking": "None", "isActive": true, "canBeUsed": true },
              { "code": "PAPER", "nameEn": "Paper ream", "nameAr": "رزمة ورق", "unitCode": "PCS", "isStockable": true, "tracking": "None", "isActive": true, "canBeUsed": true },
              { "code": "INK", "nameEn": "Ink", "nameAr": "حبر", "unitCode": "L", "isStockable": true, "tracking": "Batch", "isActive": true, "canBeUsed": true } ]
            """,
        ["/api/erp-manufacturing/boms/7"] = Bom("draft", 3, true),
        ["/api/erp-manufacturing/boms/7/cost/HQ"] = """
            { "bomId": 7, "companyCode": "HQ", "currency": "EGP", "itemCode": "BOOK", "name": "V1", "batchQuantity": 100,
              "components": [ { "lineNumber": 1, "itemCode": "PAPER", "nameEn": "Paper ream", "nameAr": "رزمة ورق", "unitCode": "PCS", "quantityWithScrap": 210, "unitCost": 40, "cost": 8400 },
                              { "lineNumber": 2, "itemCode": "INK", "nameEn": "Ink", "nameAr": "حبر", "unitCode": "L", "quantityWithScrap": 2.5, "unitCost": null, "cost": null } ],
              "operations": [ { "lineNumber": 1, "name": "Print", "minutes": 90, "ratePerHour": 120, "cost": 180 } ],
              "materialsCost": 8400, "operationsCost": 180, "totalCost": 8580, "unitCost": 85.8, "missingCosts": 1 }
            """,
        ["/api/erp-manufacturing/orders/HQ"] = """
            [ { "id": 9, "companyCode": "HQ", "number": "WO-2027-000001", "itemCode": "BOOK", "nameEn": "Book", "nameAr": "كتاب", "unitCode": "PCS", "quantity": 250, "status": "draft", "warehouseCode": "MAIN", "plannedStart": "2027-03-20", "plannedEnd": null } ]
            """,
        ["/api/erp-manufacturing/orders/warehouses/HQ"] = """
            [ { "companyCode": "HQ", "code": "MAIN", "nameEn": "Main", "nameAr": "الرئيسي", "isActive": true },
              { "companyCode": "HQ", "code": "ANNEX", "nameEn": "Annex", "nameAr": "الملحق", "isActive": true } ]
            """,
        ["/api/erp-manufacturing/orders/HQ/9"] = Order("draft", 3),
        ["/api/erp-manufacturing/reports/HQ/variance"] = """
            { "companyCode": "HQ", "nameEn": "Nile Press", "nameAr": "دار النيل", "currency": "EGP", "from": "2027-01-01", "to": "2027-03-31",
              "rows": [ { "number": "WO-2027-000001", "itemCode": "BOOK", "nameEn": "Book", "nameAr": "كتاب", "unitCode": "PCS", "quantity": 100, "receivedQuantity": 100, "completedOn": "2027-03-16",
                          "plannedMaterials": 700, "actualMaterials": 650, "materialsVariance": -50, "plannedOperations": 180, "actualOperations": 200, "operationsVariance": 20, "totalVariance": -30, "variancePercent": -3.41, "ledgerStatus": "posted" } ],
              "plannedMaterials": 700, "actualMaterials": 650, "materialsVariance": -50, "plannedOperations": 180, "actualOperations": 200, "operationsVariance": 20, "totalVariance": -30, "withoutPlan": 0 }
            """,
        ["/api/erp-manufacturing/reports/HQ/trace"] = """
            { "companyCode": "HQ", "itemCode": "BOOK", "nameEn": "Book", "nameAr": "كتاب", "lot": "B-100",
              "produced": [ { "number": "WO-2027-000001", "itemCode": "BOOK", "nameEn": "Book", "nameAr": "كتاب", "status": "completed", "completedOn": "2027-03-16",
                              "made": [ { "itemCode": "BOOK", "nameEn": "Book", "nameAr": "كتاب", "lot": "B-100", "quantity": 100, "value": 830 } ],
                              "consumed": [ { "itemCode": "PAPER", "nameEn": "Paper ream", "nameAr": "رزمة ورق", "lot": "P-77", "quantity": 210, "value": 630 } ] } ],
              "usedIn": [] }
            """,
        ["/api/erp-manufacturing/dashboard/HQ"] = """
            { "companyCode": "HQ", "nameEn": "Nile Press", "nameAr": "دار النيل", "baseCurrency": "EGP", "generatedAt": "2027-03-15T09:00:00+00:00", "tiles": [] }
            """,
    };

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.AbsolutePath.TrimEnd('/');
        Calls.Add((request.Method.Method, path));
        if (request.Content is { } content) Bodies[$"{request.Method.Method} {path}"] = await content.ReadAsStringAsync(cancellationToken);
        var json = Answers.TryGetValue($"{request.Method.Method} {path}", out var specific) ? specific : Answers.GetValueOrDefault(path);
        return json is not null
            ? new HttpResponseMessage(request.Method == HttpMethod.Post && Created.Contains(path) ? HttpStatusCode.Created : HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") }
            : new HttpResponseMessage(HttpStatusCode.NotFound);
    }
}
