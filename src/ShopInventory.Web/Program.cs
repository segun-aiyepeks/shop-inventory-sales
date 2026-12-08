using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MudBlazor.Services;
using ShopInventory.Application;
using ShopInventory.Application.Abstractions;
using ShopInventory.Application.Models;
using ShopInventory.Infrastructure;
using ShopInventory.Infrastructure.Persistence;
using ShopInventory.Web.Components;
using ShopInventory.Web.Services;
using ShopInventory.Web.ViewModels;

var builder = WebApplication.CreateBuilder(args);

string rawConnectionString = builder.Configuration.GetConnectionString("ShopInventory")
    ?? "Data Source=../../data/shopinventory.db";

var connectionBuilder = new SqliteConnectionStringBuilder(rawConnectionString);
if (!Path.IsPathRooted(connectionBuilder.DataSource))
{
    connectionBuilder.DataSource = Path.GetFullPath(
        Path.Combine(builder.Environment.ContentRootPath, connectionBuilder.DataSource));
}

string? dbDirectory = Path.GetDirectoryName(connectionBuilder.DataSource);
if (!string.IsNullOrWhiteSpace(dbDirectory))
{
    Directory.CreateDirectory(dbDirectory);
}

string resolvedConnectionString = connectionBuilder.ConnectionString;

IConfigurationSection shopSection = builder.Configuration.GetSection("ShopProfile");
var storeProfile = new ShopStoreProfile(
    string.IsNullOrWhiteSpace(shopSection["AppBrandName"]) ? ShopStoreProfile.Default.AppBrandName : shopSection["AppBrandName"]!,
    string.IsNullOrWhiteSpace(shopSection["ShopName"]) ? ShopStoreProfile.Default.ShopName : shopSection["ShopName"]!,
    string.IsNullOrWhiteSpace(shopSection["ShopBranch"]) ? ShopStoreProfile.Default.ShopBranch : shopSection["ShopBranch"]!);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddMudServices();
builder.Services.AddInfrastructure(resolvedConnectionString);
builder.Services.AddApplication();
builder.Services.AddSingleton(storeProfile);

// Scoped per Blazor Interactive Server circuit so each browser tab keeps an isolated POS basket,
// while ScopedInventoryService / ScopedSalesService open short-lived DbContext scopes per DB operation.
builder.Services.AddScoped(sp =>
    new ShopWorkspaceViewModel(
        new ScopedInventoryService(sp.GetRequiredService<IServiceScopeFactory>()),
        new ScopedSalesService(
            sp.GetRequiredService<IServiceScopeFactory>(),
            sp.GetRequiredService<IDiscountStrategyResolver>()),
        sp.GetRequiredService<ShopStoreProfile>(),
        sp.GetRequiredService<ILogger<ShopWorkspaceViewModel>>()));

var app = builder.Build();

await using (AsyncServiceScope scope = app.Services.CreateAsyncScope())
{
    ShopInventoryDbContext db = scope.ServiceProvider.GetRequiredService<ShopInventoryDbContext>();
    await db.Database.MigrateAsync();
    await ShopInventorySeeder.SeedIfEmptyAsync(db);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
