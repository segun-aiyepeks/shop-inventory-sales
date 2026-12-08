using ShopInventory.Application.Abstractions;
using ShopInventory.Application.Models;
using ShopInventory.Application.Results;

namespace ShopInventory.Web.Services;

/// <summary>
/// Opens a fresh DI scope (and short-lived EF Core <c>DbContext</c>) per inventory operation so Blazor
/// Interactive Server circuits never hold long-lived tracked database contexts.
/// </summary>
public sealed class ScopedInventoryService : IInventoryService
{
    private readonly IServiceScopeFactory _scopeFactory;

    public ScopedInventoryService(IServiceScopeFactory scopeFactory)
    {
        ArgumentNullException.ThrowIfNull(scopeFactory);
        _scopeFactory = scopeFactory;
    }

    public Task<IReadOnlyList<ProductDto>> GetProductsAsync(
        bool includeDiscontinued,
        CancellationToken ct = default) =>
        ExecuteScopedAsync(service => service.GetProductsAsync(includeDiscontinued, ct));

    public Task<ShopResult<ProductDto>> CreateProductAsync(
        CreateProductRequest request,
        CancellationToken ct = default) =>
        ExecuteScopedAsync(service => service.CreateProductAsync(request, ct));

    public Task<ShopResult<ProductDto>> UpdateProductAsync(
        UpdateProductRequest request,
        CancellationToken ct = default) =>
        ExecuteScopedAsync(service => service.UpdateProductAsync(request, ct));

    public Task<ShopResult<ProductDto>> RestockAsync(
        Guid productId,
        int quantityToAdd,
        CancellationToken ct = default) =>
        ExecuteScopedAsync(service => service.RestockAsync(productId, quantityToAdd, ct));

    public Task<ShopResult<ProductDto>> SetActiveAsync(
        Guid productId,
        bool isActive,
        CancellationToken ct = default) =>
        ExecuteScopedAsync(service => service.SetActiveAsync(productId, isActive, ct));

    private async Task<TResult> ExecuteScopedAsync<TResult>(Func<IInventoryService, Task<TResult>> action)
    {
        await using AsyncServiceScope scope = _scopeFactory.CreateAsyncScope();
        IInventoryService service = scope.ServiceProvider.GetRequiredService<IInventoryService>();
        return await action(service);
    }
}
