using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using soft.square.net.WebApi.Contracts;
using ModularBlazor.Module.ERP.Manufacturing.Web.Configurations;

namespace ModularBlazor.Module.ERP.Manufacturing.Web;

public sealed class ManufacturingModule : IRuntimeModule
{
    public ModuleManifest Manifest { get; } = new("erp-manufacturing", "Manufacturing", "0.3.0", "erp-manufacturing")
    {
        Description = "ERP manufacturing: bills of materials and work orders, stock moves through Inventory. M2: bills of materials and work orders, with company, item, item-cost and warehouse copies.",
        DefaultSettings = new Dictionary<string, string?> { ["Manufacturing:ApiBaseUrl"] = "" },
        Permissions = ManufacturingPermissions.All,
        Subscriptions = ManufacturingEvents.Subscriptions
    };

    public void ConfigureServices(IServiceCollection services, IConfiguration settings) => services.AddServiceConfigs(settings);
}
