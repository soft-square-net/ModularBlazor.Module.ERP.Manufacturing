using ModularBlazor.Module.ERP.Manufacturing.Core.CompanyAggregate;

namespace ModularBlazor.Module.ERP.Manufacturing.UnitTests;

public sealed class CompanyCopyRules
{
    [Fact]
    public void ACopyKeepsWhatItWasMadeFrom()
    {
        var c = CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1);

        (c.Code, c.NameEn, c.NameAr, c.BaseCurrency, c.IsActive, c.SourceVersion).ShouldBe(("HQ", "Nile Press", "دار النيل", "EGP", true, 1));
    }

    [Fact]
    public void ANewerVersionReplacesTheValues()
    {
        var c = CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1);

        c.Apply("Nile Media", "النيل للإعلام", "USD", false, 2);

        (c.NameEn, c.NameAr, c.BaseCurrency, c.IsActive, c.SourceVersion).ShouldBe(("Nile Media", "النيل للإعلام", "USD", false, 2));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void AnOlderOrTheSameVersionChangesNothing(int version)
    {
        var c = CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 2);

        c.Apply("Old", "قديم", "USD", false, version);

        (c.NameEn, c.NameAr, c.BaseCurrency, c.IsActive, c.SourceVersion).ShouldBe(("Nile Press", "دار النيل", "EGP", true, 2));
    }
}
