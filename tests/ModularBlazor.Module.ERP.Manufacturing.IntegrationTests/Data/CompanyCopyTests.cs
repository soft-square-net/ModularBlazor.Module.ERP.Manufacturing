using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.Manufacturing.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Manufacturing.UseCases;
using ModularBlazor.Module.ERP.Manufacturing.UseCases.Companies;
using ModularBlazor.Module.ERP.Manufacturing.UseCases.Dashboard;

namespace ModularBlazor.Module.ERP.Manufacturing.IntegrationTests.Data;

/// <summary>The company copy and the dashboard query on a real PostgreSQL built by the module's migrations.</summary>
public sealed class CompanyCopyTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class NoCompanies : ICompanyLookup
    {
        public Task<CompanyInfo?> FindAsync(string code, CancellationToken ct) => Task.FromResult<CompanyInfo?>(null);
    }

    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2027, 3, 15, 9, 0, 0, TimeSpan.Zero);
    }

    private static IntegrationEnvelope Envelope(CompanyChanged company) =>
        new(Guid.NewGuid(), ManufacturingEvents.CompanyChanged, "copy", "company:" + company.Code, DateTimeOffset.UnixEpoch, "test", "erp-masterdata",
            System.Text.Json.JsonSerializer.SerializeToElement(company, IntegrationEnvelope.JsonOptions));

    private async Task HandleAsync(Infrastructure.Data.ManufacturingDbContext context, CompanyChanged company)
    {
        // The platform saves with the inbox row; the test saves in its place.
        await new CompanyChangedHandler(new EfRepository<CompanyCopy>(context)).HandleAsync(Envelope(company), Ct);
        await context.SaveChangesAsync(Ct);
    }

    [Fact]
    public async Task TheHandlerUpdatesAKnownCompanyAndIgnoresAnOlderVersion()
    {
        await using var context = database.For("copy1");
        context.Add(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1));
        await context.SaveChangesAsync(Ct);

        await HandleAsync(context, new CompanyChanged("HQ", "Nile Media", "النيل للإعلام", "USD", true, 3));
        await HandleAsync(context, new CompanyChanged("HQ", "Old", "قديم", "EUR", false, 2));

        await using var read = database.For("copy1");
        var copy = await read.Companies.SingleAsync(Ct);
        (copy.NameEn, copy.NameAr, copy.BaseCurrency, copy.IsActive, copy.SourceVersion).ShouldBe(("Nile Media", "النيل للإعلام", "USD", true, 3));
    }

    [Fact]
    public async Task ACompanyTheCopyDoesNotHoldIsNotMadeByAnEvent()
    {
        await using var context = database.For("copy2");

        await HandleAsync(context, new CompanyChanged("HQ", "Nile Press", "دار النيل", "EGP", true, 1));

        (await context.Companies.CountAsync(Ct)).ShouldBe(0);
    }

    [Fact]
    public async Task TenantsDoNotSeeEachOthersCopies()
    {
        await using (var a = database.For("copy3a"))
        {
            a.Add(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1));
            await a.SaveChangesAsync(Ct);
        }

        await using var b = database.For("copy3b");
        (await b.Companies.CountAsync(Ct)).ShouldBe(0);
    }

    [Fact]
    public async Task TheDashboardOfAKnownCompanyIsEmptyAndOfAnUnknownOneNotFound()
    {
        await using var context = database.For("dash1");
        context.Add(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1));
        await context.SaveChangesAsync(Ct);
        var handler = new GetDashboardHandler(new CompanyDirectory(new EfRepository<CompanyCopy>(context), new NoCompanies()), new Clock());

        var known = await handler.Handle(new GetDashboardQuery("hq"), Ct);
        var unknown = await handler.Handle(new GetDashboardQuery("NOPE"), Ct);

        known.IsSuccess.ShouldBeTrue();
        (known.Value.CompanyCode, known.Value.BaseCurrency, known.Value.Tiles.Count).ShouldBe(("HQ", "EGP", 0));
        unknown.Status.ShouldBe(Ardalis.Result.ResultStatus.NotFound);
    }
}
