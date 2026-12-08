using ShopInventory.Application.Abstractions;
using ShopInventory.Application.Models;
using ShopInventory.Application.Results;

namespace ShopInventory.Web.Services;

/// <summary>
/// Opens a fresh DI scope (and short-lived EF Core <c>DbContext</c>) per sales operation while exposing
/// stateless <see cref="IDiscountStrategyResolver"/> options directly.
/// </summary>
public sealed class ScopedSalesService : ISalesService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IDiscountStrategyResolver _strategyResolver;

    public ScopedSalesService(
        IServiceScopeFactory scopeFactory,
        IDiscountStrategyResolver strategyResolver)
    {
        ArgumentNullException.ThrowIfNull(scopeFactory);
        ArgumentNullException.ThrowIfNull(strategyResolver);

        _scopeFactory = scopeFactory;
        _strategyResolver = strategyResolver;
    }

    public IReadOnlyList<DiscountStrategyDto> GetDiscountStrategies() =>
        _strategyResolver.GetAvailableStrategies();

    public Task<ShopResult<CartPricingPreviewDto>> PreviewCheckoutAsync(
        IReadOnlyList<CheckoutLineRequest> lines,
        string? discountStrategyCode,
        CancellationToken ct = default) =>
        ExecuteScopedAsync(service => service.PreviewCheckoutAsync(lines, discountStrategyCode, ct));

    public Task<ShopResult<SaleDto>> CompleteCheckoutAsync(
        CheckoutRequest request,
        CancellationToken ct = default) =>
        ExecuteScopedAsync(service => service.CompleteCheckoutAsync(request, ct));

    public Task<IReadOnlyList<SaleDto>> GetSalesAsync(CancellationToken ct = default) =>
        ExecuteScopedAsync(service => service.GetSalesAsync(ct));

    public Task<ShopResult<SaleDto>> VoidSaleAsync(Guid saleId, CancellationToken ct = default) =>
        ExecuteScopedAsync(service => service.VoidSaleAsync(saleId, ct));

    private async Task<TResult> ExecuteScopedAsync<TResult>(Func<ISalesService, Task<TResult>> action)
    {
        await using AsyncServiceScope scope = _scopeFactory.CreateAsyncScope();
        ISalesService service = scope.ServiceProvider.GetRequiredService<ISalesService>();
        return await action(service);
    }
}
