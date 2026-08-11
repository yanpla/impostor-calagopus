using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Impostor.Plugins.CalagopusAdmin.Http
{
    internal static class JsonWriter
    {
        public static readonly JsonSerializerOptions Options = new()
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        };

        /// <summary>Serializes a bare string as a JSON string literal, escaping as needed.</summary>
        public static string String(string value) => JsonSerializer.Serialize(value, Options);

        public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Options);
    }

    internal sealed class StateResponse
    {
        [JsonPropertyName("server")]
        public ServerInfo Server { get; set; } = new();

        [JsonPropertyName("totals")]
        public Totals Totals { get; set; } = new();

        [JsonPropertyName("games")]
        public List<GameInfo> Games { get; set; } = new();

        [JsonPropertyName("clients")]
        public List<ClientInfo> Clients { get; set; } = new();

        [JsonPropertyName("bans")]
        public IReadOnlyList<BanEntry> Bans { get; set; } = new List<BanEntry>();
    }

    internal sealed class ServerInfo
    {
        [JsonPropertyName("uptime_seconds")]
        public long UptimeSeconds { get; set; }

        [JsonPropertyName("started_at")]
        public string StartedAt { get; set; } = string.Empty;

        [JsonPropertyName("runtime")]
        public string Runtime { get; set; } = string.Empty;

        [JsonPropertyName("os")]
        public string Os { get; set; } = string.Empty;

        [JsonPropertyName("pid")]
        public int Pid { get; set; }

        [JsonPropertyName("plugin_version")]
        public string PluginVersion { get; set; } = string.Empty;
    }

    internal sealed class Totals
    {
        [JsonPropertyName("games")]
        public int Games { get; set; }

        [JsonPropertyName("players")]
        public int Players { get; set; }

        [JsonPropertyName("public_games")]
        public int PublicGames { get; set; }

        [JsonPropertyName("active_games")]
        public int ActiveGames { get; set; }

        [JsonPropertyName("banned_ips")]
        public int BannedIps { get; set; }
    }

    internal sealed class GameInfo
    {
        [JsonPropertyName("code")]
        public string Code { get; set; } = string.Empty;

        [JsonPropertyName("display_name")]
        public string? DisplayName { get; set; }

        [JsonPropertyName("state")]
        public string State { get; set; } = string.Empty;

        [JsonPropertyName("is_public")]
        public bool IsPublic { get; set; }

        [JsonPropertyName("player_count")]
        public int PlayerCount { get; set; }

        [JsonPropertyName("max_players")]
        public int MaxPlayers { get; set; }

        [JsonPropertyName("impostor_count")]
        public int ImpostorCount { get; set; }

        [JsonPropertyName("map")]
        public string Map { get; set; } = string.Empty;

        [JsonPropertyName("game_mode")]
        public string GameMode { get; set; } = string.Empty;

        [JsonPropertyName("host_client_id")]
        public int? HostClientId { get; set; }

        [JsonPropertyName("host_name")]
        public string? HostName { get; set; }

        [JsonPropertyName("players")]
        public List<GamePlayerInfo> Players { get; set; } = new();
    }

    internal sealed class GamePlayerInfo
    {
        [JsonPropertyName("client_id")]
        public int ClientId { get; set; }

        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        [JsonPropertyName("is_host")]
        public bool IsHost { get; set; }

        [JsonPropertyName("is_impostor")]
        public bool IsImpostor { get; set; }

        [JsonPropertyName("is_dead")]
        public bool IsDead { get; set; }

        [JsonPropertyName("ip")]
        public string? Ip { get; set; }

        [JsonPropertyName("ping")]
        public int? Ping { get; set; }
    }

    internal sealed class ClientInfo
    {
        [JsonPropertyName("client_id")]
        public int ClientId { get; set; }

        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        [JsonPropertyName("ip")]
        public string? Ip { get; set; }

        [JsonPropertyName("ping")]
        public int? Ping { get; set; }

        [JsonPropertyName("game_code")]
        public string? GameCode { get; set; }

        [JsonPropertyName("platform")]
        public string Platform { get; set; } = string.Empty;

        [JsonPropertyName("game_version")]
        public string GameVersion { get; set; } = string.Empty;

        [JsonPropertyName("language")]
        public string Language { get; set; } = string.Empty;

        [JsonPropertyName("is_connected")]
        public bool IsConnected { get; set; }
    }
}
