namespace ShopInventory.Infrastructure.Persistence;

/// <summary>
/// Named monotonic sequence counter stored in SQLite (e.g. SKU and RCP receipt sequences).
/// </summary>
public sealed class CodeSequence
{
    public string Key { get; set; } = string.Empty;

    public int LastNumber { get; set; }
}
