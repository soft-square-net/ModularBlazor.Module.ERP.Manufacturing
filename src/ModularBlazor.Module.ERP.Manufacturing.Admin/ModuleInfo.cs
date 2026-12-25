using soft.square.net.ModularBlazor.Abstractions;
using soft.square.net.ModularBlazor.Abstractions.Shell;

// Default settings of this client module: read by the WebApi's client-modules core module when the file is uploaded.
// Open to every signed-in user: what each one may do is decided by the API (erp-manufacturing.* permissions in the user's
// tenant), and the page shows its answer.
[assembly: ClientModule(Name = "Manufacturing", Layout = "default", RoutePrefixes = new[] { "erp-manufacturing" },
    Dependencies = new[] { "ModularBlazor.Module.ERP.Manufacturing.Client" }, Styles = new[] { "erp-manufacturing.css" })]

// Its group in the main menu. The title is English; i18n/ar.json translates it.
[assembly: MenuGroup("manufacturing", "Manufacturing", Icon = "chart-bar", Order = 59)]
[assembly: MenuLink("erp-manufacturing-dashboard", "Dashboard", "erp-manufacturing/dashboard", Parent = "manufacturing", Order = 0)]
[assembly: MenuLink("erp-manufacturing-boms", "Bills of materials", "erp-manufacturing/boms", Parent = "manufacturing", Order = 1)]
[assembly: MenuLink("erp-manufacturing-orders", "Work orders", "erp-manufacturing/orders", Parent = "manufacturing", Order = 2)]
[assembly: MenuLink("erp-manufacturing-reports", "Production reports", "erp-manufacturing/reports", Parent = "manufacturing", Order = 3)]
