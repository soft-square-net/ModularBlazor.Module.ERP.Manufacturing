namespace ModularBlazor.Module.ERP.Manufacturing.UseCases;

public sealed record CompanyInfo(string Code, string NameEn, string NameAr, string BaseCurrency, bool IsActive, int Version);

public interface ICompanyLookup
{
    /// <summary>Null: MasterData has no such company, or the caller may not see it.</summary>
    /// <exception cref="MasterDataUnavailableException">MasterData could not be asked.</exception>
    Task<CompanyInfo?> FindAsync(string code, CancellationToken ct);
}

public sealed class MasterDataUnavailableException(string message, Exception? inner = null) : Exception(message, inner);

public interface ITransactions
{
    /// <summary>Commits when the result is a success; anything else, and any exception, rolls everything back.</summary>
    Task<T> RunAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken ct) where T : Ardalis.Result.IResult;
}

/// <summary>Gives work orders their numbers, per company and year, without gaps.</summary>
public interface IWorkOrderNumbers
{
    /// <summary>Makes sure the counter exists. Call it before the transaction: a counter made in a race is simply found.</summary>
    Task EnsureAsync(string companyCode, int year, CancellationToken ct);

    /// <summary>The next number, such as "WO-2027-000001". Call it inside the transaction that saves the order: the counter stays locked until that commits, and a rollback gives the number back.</summary>
    Task<string> NextAsync(string companyCode, DateOnly date, CancellationToken ct);
}

internal static class Stale
{
    public static string Message(string what) => $"{what} was changed by someone else; reload it and try again.";
}
