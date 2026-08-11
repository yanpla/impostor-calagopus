using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Impostor.Plugins.CalagopusAdmin
{
    public sealed class BanEntry
    {
        [JsonPropertyName("ip")]
        public string Ip { get; set; } = string.Empty;

        [JsonPropertyName("reason")]
        public string? Reason { get; set; }

        [JsonPropertyName("created_at")]
        public DateTimeOffset CreatedAt { get; set; }
    }

    /// <summary>
    ///     IP ban list, persisted to <c>calagopus/bans.json</c> so bans survive a restart.
    /// </summary>
    public sealed class BanStore
    {
        private readonly ConcurrentDictionary<string, BanEntry> _bans = new(StringComparer.OrdinalIgnoreCase);
        private readonly string _path;
        private readonly object _writeLock = new();

        public BanStore()
        {
            var directory = Path.Combine(Directory.GetCurrentDirectory(), AdminEndpointInfo.DirectoryName);
            Directory.CreateDirectory(directory);
            _path = Path.Combine(directory, "bans.json");

            Load();
        }

        public int Count => _bans.Count;

        public IReadOnlyList<BanEntry> All()
        {
            return _bans.Values.OrderByDescending(b => b.CreatedAt).ToList();
        }

        public bool IsBanned(IPAddress? address)
        {
            return address != null && _bans.ContainsKey(Normalize(address));
        }

        /// <returns><c>true</c> if this added a new ban, <c>false</c> if the address was already banned.</returns>
        public bool Ban(IPAddress address, string? reason)
        {
            var key = Normalize(address);
            var added = _bans.TryAdd(key, new BanEntry
            {
                Ip = key,
                Reason = string.IsNullOrWhiteSpace(reason) ? null : reason,
                CreatedAt = DateTimeOffset.UtcNow,
            });

            if (added)
            {
                Save();
            }

            return added;
        }

        /// <returns><c>true</c> if an entry was removed.</returns>
        public bool Unban(string ip)
        {
            if (!IPAddress.TryParse(ip, out var address))
            {
                return false;
            }

            if (_bans.TryRemove(Normalize(address), out _))
            {
                Save();
                return true;
            }

            return false;
        }

        /// <summary>
        ///     Normalizes so that an IPv4-mapped IPv6 address (<c>::ffff:1.2.3.4</c>, which is what a dual-stack
        ///     socket reports) and the plain IPv4 form compare equal. Without this, banning a player by the address
        ///     shown in the panel would silently fail to match them on reconnect.
        /// </summary>
        private static string Normalize(IPAddress address)
        {
            if (address.IsIPv4MappedToIPv6)
            {
                address = address.MapToIPv4();
            }

            return address.ToString();
        }

        private void Load()
        {
            if (!File.Exists(_path))
            {
                return;
            }

            try
            {
                var entries = JsonSerializer.Deserialize<List<BanEntry>>(File.ReadAllText(_path));
                if (entries == null)
                {
                    return;
                }

                foreach (var entry in entries)
                {
                    if (IPAddress.TryParse(entry.Ip, out var address))
                    {
                        entry.Ip = Normalize(address);
                        _bans[entry.Ip] = entry;
                    }
                }
            }
            catch (Exception)
            {
                // A corrupt ban file shouldn't stop the server from booting; start with an empty list.
            }
        }

        private void Save()
        {
            lock (_writeLock)
            {
                try
                {
                    var temporary = _path + ".tmp";
                    File.WriteAllText(temporary, JsonSerializer.Serialize(All()));
                    File.Move(temporary, _path, overwrite: true);
                }
                catch (Exception)
                {
                    // Keep the in-memory list authoritative even if the disk write fails.
                }
            }
        }
    }
}
