using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Impostor.Api.Games;
using Impostor.Api.Games.Managers;
using Impostor.Api.Innersloth;
using Impostor.Api.Net;
using Impostor.Api.Net.Manager;
using Microsoft.Extensions.Logging;

namespace Impostor.Plugins.CalagopusAdmin.Http
{
    /// <summary>
    ///     Routes and handlers for the admin API. Every response is JSON; every request must carry
    ///     <c>Authorization: Bearer &lt;token&gt;</c> matching the token in <c>calagopus/admin.json</c>.
    /// </summary>
    internal sealed class AdminApi
    {
        private static readonly DateTimeOffset StartTime = DateTimeOffset.UtcNow;

        private readonly ILogger _logger;
        private readonly IGameManager _gameManager;
        private readonly IClientManager _clientManager;
        private readonly BanStore _bans;
        private readonly byte[] _expectedToken;

        public AdminApi(
            ILogger logger,
            IGameManager gameManager,
            IClientManager clientManager,
            BanStore bans,
            string token)
        {
            _logger = logger;
            _gameManager = gameManager;
            _clientManager = clientManager;
            _bans = bans;
            _expectedToken = Encoding.UTF8.GetBytes(token);
        }

        public async Task<HttpResponse> HandleAsync(HttpRequest request)
        {
            if (!IsAuthorized(request))
            {
                return HttpResponse.Error(401, "invalid or missing bearer token");
            }

            try
            {
                return (request.Method, request.Path) switch
                {
                    ("GET", "/v1/state") => State(),
                    ("POST", "/v1/broadcast") => await BroadcastAsync(request).ConfigureAwait(false),
                    ("POST", "/v1/game/message") => await GameMessageAsync(request).ConfigureAwait(false),
                    ("POST", "/v1/game/close") => await CloseGameAsync(request).ConfigureAwait(false),
                    ("POST", "/v1/game/privacy") => await SetPrivacyAsync(request).ConfigureAwait(false),
                    ("POST", "/v1/player/kick") => await KickAsync(request).ConfigureAwait(false),
                    ("POST", "/v1/player/ban") => await BanPlayerAsync(request).ConfigureAwait(false),
                    ("POST", "/v1/ban/ip") => await BanIpAsync(request).ConfigureAwait(false),
                    ("POST", "/v1/unban/ip") => UnbanIp(request),
                    (_, "/v1/state") => HttpResponse.Error(405, "method not allowed"),
                    _ => HttpResponse.Error(404, "unknown endpoint"),
                };
            }
            catch (AdminApiException err)
            {
                return HttpResponse.Error(err.Status, err.Message);
            }
            catch (JsonException err)
            {
                return HttpResponse.Error(400, "malformed JSON body: " + err.Message);
            }
            catch (Exception err)
            {
                _logger.LogError(err, "[CalagopusAdmin] unhandled error serving {Method} {Path}", request.Method, request.Path);
                return HttpResponse.Error(500, "internal error");
            }
        }

        private bool IsAuthorized(HttpRequest request)
        {
            var header = request.Header("Authorization");
            if (string.IsNullOrEmpty(header) || !header.StartsWith("Bearer ", StringComparison.Ordinal))
            {
                return false;
            }

            var provided = Encoding.UTF8.GetBytes(header.Substring("Bearer ".Length).Trim());
            return CryptographicOperations.FixedTimeEquals(provided, _expectedToken);
        }

        // ---------------------------------------------------------------- state

        private HttpResponse State()
        {
            var games = _gameManager.Games.ToList();
            var clients = _clientManager.Clients.ToList();
            var uptime = DateTimeOffset.UtcNow - StartTime;

            var response = new StateResponse
            {
                Server = new ServerInfo
                {
                    UptimeSeconds = (long)uptime.TotalSeconds,
                    StartedAt = StartTime.ToString("o"),
                    Runtime = RuntimeInformation.FrameworkDescription,
                    Os = RuntimeInformation.OSDescription,
                    Pid = Environment.ProcessId,
                    PluginVersion = typeof(AdminApi).Assembly.GetName().Version?.ToString() ?? "unknown",
                },
                Totals = new Totals
                {
                    Games = games.Count,
                    Players = clients.Count,
                    PublicGames = games.Count(g => g.IsPublic),
                    ActiveGames = games.Count(g => g.GameState == GameStates.Started),
                    BannedIps = _bans.Count,
                },
                Games = games.Select(MapGame).ToList(),
                Clients = clients.Select(MapClient).ToList(),
                Bans = _bans.All(),
            };

            return HttpResponse.Json(200, JsonWriter.Serialize(response));
        }

        private static GameInfo MapGame(IGame game)
        {
            var host = game.Host;

            return new GameInfo
            {
                Code = game.Code.Code,
                DisplayName = game.DisplayName,
                State = game.GameState.ToString(),
                IsPublic = game.IsPublic,
                PlayerCount = game.PlayerCount,
                MaxPlayers = game.Options.MaxPlayers,
                ImpostorCount = game.Options.NumImpostors,
                Map = game.Options.Map.ToString(),
                GameMode = game.Options.GameMode.ToString(),
                HostClientId = host?.Client.Id,
                HostName = host == null ? null : DisplayNameOf(host),
                Players = game.Players.Select(MapGamePlayer).ToList(),
            };
        }

        private static GamePlayerInfo MapGamePlayer(IClientPlayer player)
        {
            var info = player.Character?.PlayerInfo;

            return new GamePlayerInfo
            {
                ClientId = player.Client.Id,
                Name = DisplayNameOf(player),
                IsHost = player.IsHost,
                IsImpostor = info?.IsImpostor ?? false,
                IsDead = info?.IsDead ?? false,
                Ip = AddressOf(player.Client),
                Ping = PingOf(player.Client),
            };
        }

        private static ClientInfo MapClient(IClient client)
        {
            return new ClientInfo
            {
                ClientId = client.Id,
                Name = client.Name,
                Ip = AddressOf(client),
                Ping = PingOf(client),
                GameCode = client.Player?.Game.Code.Code,
                Platform = client.PlatformSpecificData.Platform.ToString(),
                GameVersion = client.GameVersion.ToString(),
                Language = client.Language.ToString(),
                IsConnected = client.Connection?.IsConnected ?? false,
            };
        }

        private static string DisplayNameOf(IClientPlayer player)
        {
            var name = player.Character?.PlayerInfo?.PlayerName;
            return string.IsNullOrEmpty(name) ? player.Client.Name : name;
        }

        private static string? AddressOf(IClient client)
        {
            var address = client.Connection?.EndPoint.Address;
            if (address == null)
            {
                return null;
            }

            return address.IsIPv4MappedToIPv6 ? address.MapToIPv4().ToString() : address.ToString();
        }

        private static int? PingOf(IClient client)
        {
            var connection = client.Connection;
            return connection == null ? null : (int)Math.Round(connection.AveragePing);
        }

        // -------------------------------------------------------------- actions

        private async Task<HttpResponse> BroadcastAsync(HttpRequest request)
        {
            var body = Parse(request);
            var message = RequireString(body, "message");

            var sent = 0;
            foreach (var game in _gameManager.Games)
            {
                if (await SendChatAsync(game, message).ConfigureAwait(false))
                {
                    sent++;
                }
            }

            _logger.LogInformation("[CalagopusAdmin] broadcast delivered to {Count} game(s)", sent);
            return Ok("{\"delivered\":" + sent + "}");
        }

        private async Task<HttpResponse> GameMessageAsync(HttpRequest request)
        {
            var body = Parse(request);
            var message = RequireString(body, "message");

            if (!TryFindGame(body, out var game, out var failure))
            {
                return failure;
            }

            if (!await SendChatAsync(game, message).ConfigureAwait(false))
            {
                return HttpResponse.Error(409, "the game has no spawned host to relay chat through");
            }

            return Ok("{\"delivered\":1}");
        }

        /// <summary>
        ///     Impostor has no "end this game" primitive - a game exists as long as players are in it. Closing a
        ///     room therefore means disconnecting everyone in it, which lets the server tear the game down.
        /// </summary>
        private async Task<HttpResponse> CloseGameAsync(HttpRequest request)
        {
            var body = Parse(request);
            var reason = OptionalString(body, "reason");

            if (!TryFindGame(body, out var game, out var failure))
            {
                return failure;
            }

            var code = game.Code.Code;
            var closed = 0;

            foreach (var player in game.Players.ToList())
            {
                await player.Client
                    .DisconnectAsync(DisconnectReason.Custom, reason ?? "This lobby was closed by an administrator.")
                    .ConfigureAwait(false);
                closed++;
            }

            _logger.LogInformation("[CalagopusAdmin] closed game {Code}, disconnected {Count} player(s)", code, closed);
            return Ok("{\"disconnected\":" + closed + "}");
        }

        private async Task<HttpResponse> SetPrivacyAsync(HttpRequest request)
        {
            var body = Parse(request);

            if (!body.TryGetValue("is_public", out var isPublicElement) ||
                (isPublicElement.ValueKind != JsonValueKind.True && isPublicElement.ValueKind != JsonValueKind.False))
            {
                return HttpResponse.Error(400, "'is_public' must be a boolean");
            }

            if (!TryFindGame(body, out var game, out var failure))
            {
                return failure;
            }

            var isPublic = isPublicElement.GetBoolean();
            await game.SetPrivacyAsync(isPublic).ConfigureAwait(false);

            _logger.LogInformation("[CalagopusAdmin] set game {Code} to {Privacy}", game.Code.Code, isPublic ? "public" : "private");
            return Ok("{\"is_public\":" + (isPublic ? "true" : "false") + "}");
        }

        private async Task<HttpResponse> KickAsync(HttpRequest request)
        {
            var body = Parse(request);
            var reason = OptionalString(body, "reason");

            if (!TryFindClient(body, out var client, out var failure))
            {
                return failure;
            }

            await client.DisconnectAsync(DisconnectReason.Custom, reason ?? "You were kicked by an administrator.")
                .ConfigureAwait(false);

            _logger.LogInformation("[CalagopusAdmin] kicked client {Id} ({Name})", client.Id, client.Name);
            return Ok("{\"kicked\":true}");
        }

        private async Task<HttpResponse> BanPlayerAsync(HttpRequest request)
        {
            var body = Parse(request);
            var reason = OptionalString(body, "reason");

            if (!TryFindClient(body, out var client, out var failure))
            {
                return failure;
            }

            var address = client.Connection?.EndPoint.Address;
            if (address == null)
            {
                return HttpResponse.Error(409, "that client has no active connection to take an address from");
            }

            _bans.Ban(address, reason);
            await client.DisconnectAsync(DisconnectReason.Banned).ConfigureAwait(false);

            _logger.LogInformation("[CalagopusAdmin] banned client {Id} ({Name})", client.Id, client.Name);
            return Ok("{\"banned\":true,\"ip\":" + JsonWriter.String(address.ToString()) + "}");
        }

        private async Task<HttpResponse> BanIpAsync(HttpRequest request)
        {
            var body = Parse(request);
            var reason = OptionalString(body, "reason");
            var raw = RequireString(body, "ip");

            if (!IPAddress.TryParse(raw, out var address))
            {
                return HttpResponse.Error(400, "'ip' is not a valid IP address");
            }

            var added = _bans.Ban(address, reason);

            // Kick anyone currently connected from that address.
            var affected = _clientManager.Clients
                .Where(c => c.Connection != null && _bans.IsBanned(c.Connection.EndPoint.Address))
                .ToList();

            foreach (var client in affected)
            {
                await client.DisconnectAsync(DisconnectReason.Banned).ConfigureAwait(false);
            }

            _logger.LogInformation("[CalagopusAdmin] banned ip {Ip}, disconnected {Count} client(s)", raw, affected.Count);
            return Ok("{\"added\":" + (added ? "true" : "false") + ",\"disconnected\":" + affected.Count + "}");
        }

        private HttpResponse UnbanIp(HttpRequest request)
        {
            var body = Parse(request);
            var raw = RequireString(body, "ip");

            var removed = _bans.Unban(raw);
            _logger.LogInformation("[CalagopusAdmin] unban ip {Ip} -> {Removed}", raw, removed);

            return Ok("{\"removed\":" + (removed ? "true" : "false") + "}");
        }

        // -------------------------------------------------------------- helpers

        private static async Task<bool> SendChatAsync(IGame game, string message)
        {
            // Chat is relayed through the host's player object, which only exists once the host has spawned.
            var character = game.Host?.Character;
            if (character == null)
            {
                return false;
            }

            await character.SendChatAsync(message).ConfigureAwait(false);
            return true;
        }

        private bool TryFindGame(Dictionary<string, JsonElement> body, out IGame game, out HttpResponse failure)
        {
            game = null!;

            var raw = OptionalString(body, "game_code");
            if (string.IsNullOrWhiteSpace(raw))
            {
                failure = HttpResponse.Error(400, "'game_code' is required");
                return false;
            }

            var code = GameCode.From(raw.ToUpperInvariant());
            if (code.IsInvalid)
            {
                failure = HttpResponse.Error(400, "'game_code' is not a valid game code");
                return false;
            }

            var found = _gameManager.Find(code);
            if (found == null)
            {
                failure = HttpResponse.Error(404, "no game with code " + raw.ToUpperInvariant());
                return false;
            }

            game = found;
            failure = default;
            return true;
        }

        private bool TryFindClient(Dictionary<string, JsonElement> body, out IClient client, out HttpResponse failure)
        {
            client = null!;

            if (!body.TryGetValue("client_id", out var element) ||
                element.ValueKind != JsonValueKind.Number ||
                !element.TryGetInt32(out var clientId))
            {
                failure = HttpResponse.Error(400, "'client_id' must be a number");
                return false;
            }

            var found = _clientManager.Clients.FirstOrDefault(c => c.Id == clientId);
            if (found == null)
            {
                failure = HttpResponse.Error(404, "no connected client with id " + clientId);
                return false;
            }

            client = found;
            failure = default;
            return true;
        }

        private static Dictionary<string, JsonElement> Parse(HttpRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Body))
            {
                return new Dictionary<string, JsonElement>();
            }

            return JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(request.Body)
                   ?? new Dictionary<string, JsonElement>();
        }

        private static string RequireString(Dictionary<string, JsonElement> body, string key)
        {
            var value = OptionalString(body, key);
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new AdminApiException(400, "'" + key + "' is required");
            }

            return value;
        }

        private static string? OptionalString(Dictionary<string, JsonElement> body, string key)
        {
            if (body.TryGetValue(key, out var element) && element.ValueKind == JsonValueKind.String)
            {
                return element.GetString();
            }

            return null;
        }

        private static HttpResponse Ok(string json) => HttpResponse.Json(200, json);
    }

    internal sealed class AdminApiException : Exception
    {
        public AdminApiException(int status, string message)
            : base(message)
        {
            Status = status;
        }

        public int Status { get; }
    }
}
