namespace ModularBlazor.Module.ERP.Manufacturing.Core;

/// <summary>The checks the aggregates share.</summary>
public static class Rules
{
    public const int NameMaxLength = 200;
    public const int CompanyCodeMaxLength = 20;
    public const int CodeMaxLength = 20;

    /// <summary>MasterData's item codes, at most 30.</summary>
    public const int ItemCodeMaxLength = 30;

    public const int BomNameMaxLength = 60;
    public const int ReasonMaxLength = 500;
    public const int OperationNameMaxLength = 100;

    /// <summary>A version name of a bill of materials: 1 to 60 characters, trimmed.</summary>
    public static string BomName(string? name)
    {
        var text = name?.Trim() ?? "";
        return text.Length is >= 1 and <= BomNameMaxLength ? text : throw new DomainException($"A version name is 1 to {BomNameMaxLength} characters.");
    }

    /// <summary>A quantity: more than 0, at most 1,000,000,000, four decimals at most.</summary>
    public static decimal Quantity(decimal value, string what) =>
        value > 0 && value <= 1_000_000_000m && decimal.Round(value, 4) == value ? value : throw new DomainException($"The {what} is more than 0, at most 1,000,000,000 and has at most four decimals.");

    /// <summary>A percent: 0 to 100 with at most two decimals.</summary>
    public static decimal Percent(decimal value, string what) =>
        value is >= 0 and <= 100 && decimal.Round(value, 2) == value ? value : throw new DomainException($"The {what} is from 0 to 100 with at most two decimals.");

    /// <summary>An amount of money: not negative, at most 1,000,000,000, two decimals at most.</summary>
    public static decimal Money(decimal value, string what) =>
        value is >= 0 and <= 1_000_000_000m && decimal.Round(value, 2) == value ? value : throw new DomainException($"The {what} is not negative, at most 1,000,000,000 and has at most two decimals.");

    /// <summary>An item code as MasterData sends it: trimmed and in capitals, so the same code from two events is the same code. Never refused (MasterData owns the rule).</summary>
    public static string ItemCode(string? code) => (code ?? "").Trim().ToUpperInvariant();

    /// <summary>A short code people type: English letters, digits and hyphens, upper case.</summary>
    public static string Code(string? code, int maxLength = CodeMaxLength)
    {
        var text = code?.Trim().ToUpperInvariant() ?? "";
        return text.Length > 0 && text.Length <= maxLength && text.All(c => char.IsAsciiLetterOrDigit(c) || c == '-')
            ? text
            : throw new DomainException($"A code is 1 to {maxLength} English letters, digits or hyphens.");
    }

    /// <summary>Optional text: trimmed, null when empty, refused when longer than <paramref name="max"/>.</summary>
    public static string? Text(string? text, int max, string what)
    {
        var value = text?.Trim() ?? "";
        if (value.Length == 0) return null;
        return value.Length <= max ? value : throw new DomainException($"A {what} is at most {max} characters.");
    }

    /// <summary>The English and Arabic names; one of them may be left out and takes the other.</summary>
    public static (string En, string Ar) Names(string? nameEn, string? nameAr)
    {
        var en = nameEn?.Trim() ?? "";
        var ar = nameAr?.Trim() ?? "";
        if (en.Length == 0) en = ar;
        if (ar.Length == 0) ar = en;
        if (en.Length == 0) throw new DomainException("A name is needed, in English or Arabic.");
        if (en.Length > NameMaxLength || ar.Length > NameMaxLength)
            throw new DomainException($"A name is at most {NameMaxLength} characters.");
        return (en, ar);
    }
}
