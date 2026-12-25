using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.Manufacturing.Infrastructure;
using ModularBlazor.Module.ERP.Manufacturing.UseCases;
using ModularBlazor.Module.ERP.Manufacturing.UseCases.Companies;
using ModularBlazor.Module.ERP.Manufacturing.UseCases.Items;
using ModularBlazor.Module.ERP.Manufacturing.UseCases.Ledger;
using ModularBlazor.Module.ERP.Manufacturing.UseCases.Warehouses;
using ModularBlazor.Module.ERP.Manufacturing.UseCases.WorkOrders;

namespace ModularBlazor.Module.ERP.Manufacturing.Web.Configurations;

public static class ServiceConfigs
{
    public static IServiceCollection AddServiceConfigs(this IServiceCollection services, IConfiguration settings)
    {
        services.Configure<ManufacturingOptions>(settings.GetSection("Manufacturing"));
        services.AddInfrastructureServices();
        services.AddScoped<CompanyDirectory>();
        services.TryAddSingleton(TimeProvider.System);

        // Integration event handlers, by pattern; the same patterns are the manifest's Subscriptions.
        services.AddIntegrationHandler<CompanyChangedHandler>(ManufacturingEvents.CompanyChanged);
        services.AddIntegrationHandler<ItemChangedHandler>(ManufacturingEvents.ItemChanged);
        services.AddIntegrationHandler<StockPostedHandler>(ManufacturingEvents.StockPosted);
        services.AddIntegrationHandler<ProductionAnsweredHandler>(ManufacturingEvents.ProductionAnswered);
        services.AddIntegrationHandler<WarehouseChangedHandler>(ManufacturingEvents.WarehouseChanged);
        services.AddIntegrationHandler<EntryPostedHandler>(ManufacturingEvents.EntryPosted);
        services.AddIntegrationHandler<PostingRejectedHandler>(ManufacturingEvents.PostingRejected);

        services.AddMediatorSourceGen();
        return services;
    }
}
