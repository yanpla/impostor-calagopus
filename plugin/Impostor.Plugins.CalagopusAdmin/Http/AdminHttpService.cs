using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Impostor.Api.Games.Managers;
using Impostor.Api.Net.Manager;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Impostor.Plugins.CalagopusAdmin.Http
{
    /// <summary>
    ///     Runs the admin API listener for the lifetime of the server.
    /// </summary>
    public sealed class AdminHttpService : IHostedService
    {
        private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

        private readonly ILogger<AdminHttpService> _logger;
        private readonly IGameManager _gameManager;
        private readonly IClientManager _clientManager;
        private readonly BanStore _bans;
        private readonly AdminEndpointInfo _endpoint;

        private readonly CancellationTokenSource _shutdown = new();
        private TcpListener? _listener;
        private Task? _acceptLoop;

        public AdminHttpService(
            ILogger<AdminHttpService> logger,
            IGameManager gameManager,
            IClientManager clientManager,
            BanStore bans,
            AdminEndpointInfo endpoint)
        {
            _logger = logger;
            _gameManager = gameManager;
            _clientManager = clientManager;
            _bans = bans;
            _endpoint = endpoint;
        }

        public Task StartAsync(CancellationToken cancellationToken)
        {
            // Bind on all interfaces so Wings can reach us over the container's Docker-network address.
            // The port is intentionally not a published allocation, so this is not exposed to the internet.
            _listener = new TcpListener(IPAddress.Any, _endpoint.Port);

            try
            {
                _listener.Start();
            }
            catch (SocketException err)
            {
                _logger.LogError(
                    err,
                    "[CalagopusAdmin] could not bind admin API to port {Port}. Set CALAGOPUS_ADMIN_PORT to a free port.",
                    _endpoint.Port);
                _listener = null;
                return Task.CompletedTask;
            }

            _logger.LogInformation("[CalagopusAdmin] admin API listening on port {Port}", _endpoint.Port);
            _acceptLoop = Task.Run(() => AcceptLoopAsync(_shutdown.Token));

            return Task.CompletedTask;
        }

        public async Task StopAsync(CancellationToken cancellationToken)
        {
            _shutdown.Cancel();
            _listener?.Stop();

            if (_acceptLoop != null)
            {
                try
                {
                    await _acceptLoop.WaitAsync(cancellationToken).ConfigureAwait(false);
                }
                catch (Exception)
                {
                    // Shutting down anyway.
                }
            }

            _shutdown.Dispose();
        }

        private async Task AcceptLoopAsync(CancellationToken cancellationToken)
        {
            var api = new AdminApi(_logger, _gameManager, _clientManager, _bans, _endpoint.Token);

            while (!cancellationToken.IsCancellationRequested)
            {
                TcpClient client;

                try
                {
                    client = await _listener!.AcceptTcpClientAsync(cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch (ObjectDisposedException)
                {
                    return;
                }
                catch (SocketException err)
                {
                    _logger.LogDebug(err, "[CalagopusAdmin] accept failed");
                    continue;
                }

                // One connection per request; don't let a slow client block the accept loop.
                _ = Task.Run(() => ServeAsync(client, api, cancellationToken), CancellationToken.None);
            }
        }

        private async Task ServeAsync(TcpClient client, AdminApi api, CancellationToken cancellationToken)
        {
            using (client)
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeout.CancelAfter(RequestTimeout);

                try
                {
                    var stream = client.GetStream();

                    HttpResponse response;
                    try
                    {
                        var request = await HttpProtocol.ReadRequestAsync(stream, timeout.Token).ConfigureAwait(false);
                        if (request == null)
                        {
                            return;
                        }

                        response = await api.HandleAsync(request).ConfigureAwait(false);
                    }
                    catch (HttpProtocolException err)
                    {
                        response = HttpResponse.Error(err.Status, err.Message);
                    }

                    await HttpProtocol.WriteResponseAsync(stream, response, timeout.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    // Client went away or we're shutting down.
                }
                catch (System.IO.IOException)
                {
                    // Broken pipe; nothing useful to do.
                }
                catch (Exception err)
                {
                    _logger.LogWarning(err, "[CalagopusAdmin] error while serving admin request");
                }
            }
        }
    }
}
