using Ardalis.Specification;
using ModularBlazor.Module.ERP.Manufacturing.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Manufacturing.UseCases;
using ModularBlazor.Module.ERP.Manufacturing.UseCases.Companies;
using ModularBlazor.Module.ERP.Manufacturing.UseCases.Dashboard;

namespace ModularBlazor.Module.ERP.Manufacturing.UnitTests;

public sealed class DashboardQuery
{
    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2027, 3, 15, 9, 0, 0, TimeSpan.Zero);
    }

    private static GetDashboardHandler Handler(CompanyCopy? known, CompanyInfo? atMasterData = null)
    {
        var copies = Substitute.For<IRepository<CompanyCopy>>();
        copies.FirstOrDefaultAsync(Arg.Any<ISpecification<CompanyCopy>>(), Arg.Any<CancellationToken>()).Returns(known);
        var lookup = Substitute.For<ICompanyLookup>();
        lookup.FindAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(atMasterData);
        return new GetDashboardHandler(new CompanyDirectory(copies, lookup), new Clock());
    }

    [Fact]
    public async Task AKnownCompanyGivesItsHeaderAndNoTiles()
    {
        var result = await Handler(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1)).Handle(new GetDashboardQuery("hq"), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        (result.Value.CompanyCode, result.Value.NameEn, result.Value.BaseCurrency, result.Value.Tiles.Count).ShouldBe(("HQ", "Nile Press", "EGP", 0));
        result.Value.GeneratedAt.ShouldBe(new DateTimeOffset(2027, 3, 15, 9, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public async Task AnUnknownCompanyIsNotFound()
    {
        var result = await Handler(null).Handle(new GetDashboardQuery("NOPE"), CancellationToken.None);

        result.Status.ShouldBe(ResultStatus.NotFound);
    }
}
