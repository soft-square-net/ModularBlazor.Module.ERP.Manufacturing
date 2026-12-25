using Microsoft.EntityFrameworkCore;
using ModularBlazor.Module.ERP.Manufacturing.Core.WorkOrderAggregate;
using ModularBlazor.Module.ERP.Manufacturing.UseCases;

namespace ModularBlazor.Module.ERP.Manufacturing.Infrastructure.Data;

public sealed class Transactions(ManufacturingDbContext db) : ITransactions
{
    public Task<T> RunAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken ct) where T : Ardalis.Result.IResult =>
        db.Database.CreateExecutionStrategy().ExecuteAsync(async token =>
        {
            db.ChangeTracker.Clear(); // a retry reads everything again
            await using var transaction = await db.Database.BeginTransactionAsync(token);
            var result = await work(token);
            if (result.Status is Ardalis.Result.ResultStatus.Ok or Ardalis.Result.ResultStatus.Created) await transaction.CommitAsync(token);
            return result;
        }, ct);
}

/// <summary>
/// The increment is one UPDATE, which locks the counter's row until the caller's transaction ends, on every engine.
/// A second caller waits there, so two orders never get one number.
/// </summary>
public sealed class WorkOrderNumbers(ManufacturingDbContext db) : IWorkOrderNumbers
{
    public async Task EnsureAsync(string companyCode, int year, CancellationToken ct)
    {
        if (await Counter(companyCode, year).AnyAsync(ct)) return;
        try
        {
            db.Add(new WorkOrderCounter(companyCode, year));
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            if (!await Counter(companyCode, year).AnyAsync(ct)) throw; // anything but a lost race
        }
        finally
        {
            db.ChangeTracker.Clear();
        }
    }

    public async Task<string> NextAsync(string companyCode, DateOnly date, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("A number is taken inside the transaction that saves its order.");
        var counter = Counter(companyCode, date.Year);
        if (await counter.ExecuteUpdateAsync(s => s.SetProperty(c => c.LastNumber, c => c.LastNumber + 1), ct) == 0)
            throw new InvalidOperationException($"The counter of {date.Year} was not made before the transaction.");
        return WorkOrderCounter.Format(date.Year, await counter.Select(c => c.LastNumber).SingleAsync(ct));
    }

    private IQueryable<WorkOrderCounter> Counter(string companyCode, int year) => db.WorkOrderCounters.Where(c => c.CompanyCode == companyCode && c.Year == year);
}
