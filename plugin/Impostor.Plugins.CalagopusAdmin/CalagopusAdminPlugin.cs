using System.Threading.Tasks;
using Impostor.Api.Events;
using Impostor.Api.Events.Client;
using Impostor.Api.Innersloth;
using Impostor.Api.Plugins;
using Microsoft.Extensions.Logging;

namespace Impostor.Plugins.CalagopusAdmin
{
    [ImpostorPlugin("dev.yanpla.calagopus-admin")]
    public sealed class CalagopusAdminPlugin : PluginBase
    {
        private readonly ILogger<CalagopusAdminPlugin> _logger;
        private readonly BanStore _bans;
        private readonly AdminEndpointInfo _endpoint;

        public CalagopusAdminPlugin(
            ILogger<CalagopusAdminPlugin> logger,
            BanStore bans,
            AdminEndpointInfo endpoint)
        {
            _logger = logger;
            _bans = bans;
            _endpoint = endpoint;
        }

        public override ValueTask EnableAsync()
        {
            _logger.LogInformation(
                "[CalagopusAdmin] enabled - admin API on port {Port}, {Bans} IP ban(s) loaded",
                _endpoint.Port,
                _bans.Count);

            return default;
        }

        public override ValueTask DisableAsync()
        {
            _logger.LogInformation("[CalagopusAdmin] disabled");
            return default;
        }

        /// <summary>
        ///     Enforces the IP ban list. <see cref="IGame.BanIp"/> only bans within a single lobby, so a
        ///     server-wide ban has to be applied as clients connect.
        /// </summary>
        [EventListener(EventPriority.Highest)]
        public async ValueTask OnClientConnected(IClientConnectedEvent e)
        {
            var address = e.Client.Connection?.EndPoint.Address;
            if (address == null || !_bans.IsBanned(address))
            {
                return;
            }

            _logger.LogInformation("[CalagopusAdmin] rejected banned address {Address}", address);
            await e.Client.DisconnectAsync(DisconnectReason.Banned).ConfigureAwait(false);
        }
    }
}
