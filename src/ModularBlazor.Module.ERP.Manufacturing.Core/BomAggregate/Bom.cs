using ModularBlazor.Module.ERP.Manufacturing.Core.ItemAggregate;

namespace ModularBlazor.Module.ERP.Manufacturing.Core.BomAggregate;

public enum BomStatus
{
    /// <summary>Being written; whoever may write bills changes it.</summary>
    Draft,

    /// <summary>Handed in and waiting for a second person.</summary>
    Submitted,

    /// <summary>Approved by someone other than the person who submitted it; locked, and the active bill of its item.</summary>
    Approved,

    /// <summary>Turned down with a reason; may be reopened as a draft.</summary>
    Rejected,

    /// <summary>Was the active bill until a newer version was approved. Kept; never used again.</summary>
    Retired
}

/// <summary>What a component line is as typed: an item, a quantity for one batch and an optional scrap percent.</summary>
public sealed record BomComponentDetails(string ItemCode, decimal Quantity, decimal ScrapPercent);

/// <summary>What an operation is as typed: a name, minutes for one batch and the cost per hour.</summary>
public sealed record BomOperationDetails(string Name, decimal Minutes, decimal RatePerHour);

public sealed class BomComponent
{
    private BomComponent() { } // EF Core

    internal BomComponent(int lineNumber, string itemCode, decimal quantity, decimal scrapPercent) =>
        (LineNumber, ItemCode, Quantity, ScrapPercent) = (lineNumber, itemCode, quantity, scrapPercent);

    public int Id { get; private set; }
    public int LineNumber { get; private set; }
    public string ItemCode { get; private set; } = "";

    /// <summary>For one batch, before scrap.</summary>
    public decimal Quantity { get; private set; }

    /// <summary>The share lost on top of <see cref="Quantity"/>: 5 means 5 more per 100 needed.</summary>
    public decimal ScrapPercent { get; private set; }

    /// <summary>The quantity to take for one batch, scrap included.</summary>
    public decimal QuantityWithScrap => decimal.Round(Quantity * (1 + ScrapPercent / 100m), 4, MidpointRounding.AwayFromZero);
}

public sealed class BomOperation
{
    private BomOperation() { } // EF Core

    internal BomOperation(int lineNumber, string name, decimal minutes, decimal ratePerHour) =>
        (LineNumber, Name, Minutes, RatePerHour) = (lineNumber, name, minutes, ratePerHour);

    public int Id { get; private set; }
    public int LineNumber { get; private set; }
    public string Name { get; private set; } = "";

    /// <summary>For one batch.</summary>
    public decimal Minutes { get; private set; }

    /// <summary>Labour and overhead cost per hour, in the currency of the company that makes the goods.</summary>
    public decimal RatePerHour { get; private set; }

    public decimal Cost => decimal.Round(Minutes / 60m * RatePerHour, 2, MidpointRounding.AwayFromZero);
}

/// <summary>
/// How one item is made: for a batch of <see cref="BatchQuantity"/> the components (with scrap) and the operations (minutes at a rate). One level: a component that is itself made
/// has its own bill. A version has a name. Draft, Submitted, then Approved by someone other than the person who submitted it (or Rejected with a reason, which may be reopened).
/// Approved is locked and is the item's active bill; approving another version retires it. A change to an approved bill is a copy under a new name. The bill belongs to the tenant,
/// like the item; what it costs is asked of a company (that company's last known item costs).
/// </summary>
public sealed class Bom : AggregateRoot<int>, ITenantOwned
{
    public const int MaxLines = 200;

    private readonly List<BomComponent> _components = [];
    private readonly List<BomOperation> _operations = [];

    private Bom() { } // EF Core

    public string TenantId { get; set; } = "";
    public string ItemCode { get; private set; } = "";
    public string Name { get; private set; } = "";

    /// <summary>How much one run of the bill makes, in the item's unit.</summary>
    public decimal BatchQuantity { get; private set; }

    public BomStatus Status { get; private set; }
    public IReadOnlyList<BomComponent> Components => _components;
    public IReadOnlyList<BomOperation> Operations => _operations;

    public DateTimeOffset CreatedAt { get; private set; }
    public string? CreatedBy { get; private set; }
    public DateTimeOffset? SubmittedAt { get; private set; }
    public string? SubmittedBy { get; private set; }
    public DateTimeOffset? DecidedAt { get; private set; }
    public string? DecidedBy { get; private set; }
    public string? RejectedReason { get; private set; }

    /// <summary>The version this one was copied from (for people to read; not a link).</summary>
    public string? CopiedFrom { get; private set; }

    public int Version { get; private set; }

    /// <summary>The bill is made for an item that is stocked and active.</summary>
    public static Bom Create(ItemCopy item, string? name, decimal batchQuantity, string? user, DateTimeOffset at)
    {
        EnsureUsable(item, "The finished item");
        return new()
        {
            ItemCode = item.Code, Name = Rules.BomName(name), BatchQuantity = Rules.Quantity(batchQuantity, "batch quantity"), CreatedAt = at, CreatedBy = Rules.Text(user, 100, "user")
        };
    }

    private static void EnsureUsable(ItemCopy? item, string what)
    {
        if (item is not { CanBeUsed: true }) throw new DomainException($"{what} must be a stocked, active item.");
    }

    /// <summary>A new draft with this bill's batch quantity, components and operations under a new name.</summary>
    public Bom CopyTo(string? name, string? user, DateTimeOffset at)
    {
        var copy = new Bom
        {
            ItemCode = ItemCode, Name = Rules.BomName(name), BatchQuantity = BatchQuantity, CreatedAt = at, CreatedBy = Rules.Text(user, 100, "user"), CopiedFrom = Name
        };
        copy._components.AddRange(_components.Select(c => new BomComponent(c.LineNumber, c.ItemCode, c.Quantity, c.ScrapPercent)));
        copy._operations.AddRange(_operations.Select(o => new BomOperation(o.LineNumber, o.Name, o.Minutes, o.RatePerHour)));
        return copy;
    }

    /// <summary>
    /// Changes a draft: its name, batch quantity and all its lines. Each component must be a stocked, active item among <paramref name="items"/>, not the finished item, and named once.
    /// </summary>
    public void Edit(string? name, decimal batchQuantity, IReadOnlyList<BomComponentDetails> components, IReadOnlyList<BomOperationDetails> operations, IReadOnlyCollection<ItemCopy> items)
    {
        if (Status != BomStatus.Draft) throw new DomainException("Only a draft bill of materials can be changed.");
        if (components.Count > MaxLines || operations.Count > MaxLines) throw new DomainException($"A bill has at most {MaxLines} components and {MaxLines} operations.");
        var nameText = Rules.BomName(name);
        var batch = Rules.Quantity(batchQuantity, "batch quantity");
        var builtComponents = new List<BomComponent>();
        var seen = new HashSet<string>();
        foreach (var (c, index) in components.Select((c, i) => (c, i + 1)))
        {
            var code = Rules.ItemCode(c.ItemCode);
            if (code == ItemCode) throw new DomainException($"Component {index}: an item cannot be a component of itself.");
            if (!seen.Add(code)) throw new DomainException($"Component {index}: the item {code} is there twice.");
            EnsureUsable(items.FirstOrDefault(i => i.Code == code), $"Component {index} ({code})");
            builtComponents.Add(new BomComponent(index, code, Rules.Quantity(c.Quantity, $"quantity of {code}"), Rules.Percent(c.ScrapPercent, $"scrap percent of {code}")));
        }
        var builtOperations = new List<BomOperation>();
        foreach (var (o, index) in operations.Select((o, i) => (o, i + 1)))
        {
            var text = Rules.Text(o.Name, Rules.OperationNameMaxLength, "operation name") ?? throw new DomainException($"Operation {index}: a name is needed.");
            builtOperations.Add(new BomOperation(index, text, Rules.Quantity(o.Minutes, $"minutes of {text}"), Rules.Money(o.RatePerHour, $"rate of {text}")));
        }
        (Name, BatchQuantity) = (nameText, batch);
        _components.Clear();
        _components.AddRange(builtComponents);
        _operations.Clear();
        _operations.AddRange(builtOperations);
        Version++;
    }

    /// <summary>Hands the draft in. The finished item and every component still have to be stocked and active.</summary>
    public void Submit(string? user, DateTimeOffset at, IReadOnlyCollection<ItemCopy> items)
    {
        if (Status != BomStatus.Draft) throw new DomainException("Only a draft bill of materials is submitted.");
        if (_components.Count == 0) throw new DomainException("A bill of materials needs at least one component.");
        EnsureUsable(items.FirstOrDefault(i => i.Code == ItemCode), $"The finished item {ItemCode}");
        foreach (var code in _components.Select(c => c.ItemCode).OrderBy(c => c, StringComparer.Ordinal))
            EnsureUsable(items.FirstOrDefault(i => i.Code == code), $"The component {code}");
        (Status, SubmittedAt, SubmittedBy, RejectedReason) = (BomStatus.Submitted, at, Rules.Text(user, 100, "user"), null);
        Version++;
    }

    /// <summary>The person who submitted the bill cannot approve it.</summary>
    public void Approve(string? user, DateTimeOffset at)
    {
        if (Status != BomStatus.Submitted) throw new DomainException("Only a submitted bill of materials is approved.");
        if (user is not null && user == SubmittedBy) throw new DomainException("The person who submitted the bill cannot approve it.");
        (Status, DecidedAt, DecidedBy) = (BomStatus.Approved, at, Rules.Text(user, 100, "user"));
        Version++;
    }

    public void Reject(string? reason, string? user, DateTimeOffset at)
    {
        if (Status != BomStatus.Submitted) throw new DomainException("Only a submitted bill of materials is rejected.");
        if (user is not null && user == SubmittedBy) throw new DomainException("The person who submitted the bill cannot reject it.");
        var text = Rules.Text(reason, Rules.ReasonMaxLength, "reason") ?? throw new DomainException("A rejection needs a reason.");
        (Status, DecidedAt, DecidedBy, RejectedReason) = (BomStatus.Rejected, at, Rules.Text(user, 100, "user"), text);
        Version++;
    }

    /// <summary>A rejected bill goes back to a draft to be corrected and submitted again.</summary>
    public void Reopen()
    {
        if (Status != BomStatus.Rejected) throw new DomainException("Only a rejected bill of materials is reopened.");
        (Status, SubmittedAt, SubmittedBy, DecidedAt, DecidedBy) = (BomStatus.Draft, null, null, null, null);
        Version++;
    }

    /// <summary>Another version of the item was approved: this one stops being the active bill.</summary>
    public void Retire()
    {
        if (Status != BomStatus.Approved) throw new DomainException("Only an approved bill of materials is retired.");
        Status = BomStatus.Retired;
        Version++;
    }

    public void EnsureDeletable()
    {
        if (Status != BomStatus.Draft) throw new DomainException("Only a draft bill of materials is deleted; a submitted, approved, rejected or retired one is kept.");
    }
}

public sealed class BomByIdSpec : SingleResultSpecification<Bom>
{
    public BomByIdSpec(int id, bool withLines = true)
    {
        Query.Where(b => b.Id == id);
        if (withLines) Query.Include(b => b.Components).Include(b => b.Operations);
    }
}

/// <summary>The bill of an item under a name (names compare without regard to case); for refusing a second one.</summary>
public sealed class BomByNameSpec : SingleResultSpecification<Bom>
{
    public BomByNameSpec(string itemCode, string name)
    {
        var lower = name.Trim().ToLower();
        Query.Where(b => b.ItemCode == itemCode && b.Name.ToLower() == lower).AsNoTracking();
    }
}

/// <summary>The approved bills of an item (there is one; more only while a new approval is being saved).</summary>
public sealed class ApprovedBomsOfItemSpec : Specification<Bom>
{
    public ApprovedBomsOfItemSpec(string itemCode) => Query.Where(b => b.ItemCode == itemCode && b.Status == BomStatus.Approved).Include(b => b.Components).Include(b => b.Operations);
}

public sealed class BomsSpec : Specification<Bom>
{
    public BomsSpec(string? item, BomStatus? status)
    {
        if (!string.IsNullOrWhiteSpace(item)) { var code = Rules.ItemCode(item); Query.Where(b => b.ItemCode == code); }
        if (status is { } s) Query.Where(b => b.Status == s);
        Query.Include(b => b.Components).Include(b => b.Operations).OrderBy(b => b.ItemCode).ThenBy(b => b.Name).AsNoTracking();
    }
}
