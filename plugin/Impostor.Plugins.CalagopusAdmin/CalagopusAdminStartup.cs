using Impostor.Api.Plugins;
using Impostor.Plugins.CalagopusAdmin.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Impostor.Plugins.CalagopusAdmin
{
    public sealed class CalagopusAdminStartup : IPluginStartup
    {
        public void ConfigureHost(IHostBuilder host)
        {
        }

        public void ConfigureServices(IServiceCollection services)
        {
            // Reading (and, on first boot, writing) the handshake file here means the port and token are
            // on disk before the listener starts, so the panel can pick them up immediately.
            services.AddSingleton(AdminEndpointInfo.Load());
            services.AddSingleton<BanStore>();
            services.AddHostedService<AdminHttpService>();
        }
    }
}
