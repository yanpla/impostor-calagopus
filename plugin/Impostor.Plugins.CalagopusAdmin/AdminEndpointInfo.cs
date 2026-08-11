using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Impostor.Plugins.CalagopusAdmin
{
    /// <summary>
    ///     The handshake between this plugin and the Calagopus panel extension.
    ///
    ///     The plugin writes <c>calagopus/admin.json</c> into the server's working directory containing the
    ///     port it listens on and a randomly generated bearer token. The panel reads that file through the
    ///     Wings file API, so an operator never has to configure a port or copy a secret by hand.
    /// </summary>
    public sealed class AdminEndpointInfo
    {
        public const string DirectoryName = "calagopus";
        public const string FileName = "admin.json";

        /// <summary>Default listen port. Deliberately not a published allocation - see <see cref="Load"/>.</summary>
        private const int DefaultPort = 22042;

        private AdminEndpointInfo(int port, string token)
        {
            Port = port;
            Token = token;
        }

        public int Port { get; }

        public string Token { get; }

        /// <summary>
        ///     Loads the existing handshake file, or creates one with a fresh token.
        /// </summary>
        /// <remarks>
        ///     <para>
        ///         The port may be overridden with the <c>CALAGOPUS_ADMIN_PORT</c> environment variable. It does
        ///         <em>not</em> need to be an allocated/published port: Wings reaches it over the container's
        ///         address on the Docker network, so leaving it unpublished keeps the admin API unreachable from
        ///         the internet while still letting the panel talk to it.
        ///     </para>
        ///     <para>
        ///         Setting <c>CALAGOPUS_ADMIN_TOKEN</c> pins the token instead of generating one, for operators
        ///         who would rather manage the secret themselves.
        ///     </para>
        /// </remarks>
        public static AdminEndpointInfo Load()
        {
            var directory = Path.Combine(Directory.GetCurrentDirectory(), DirectoryName);
            Directory.CreateDirectory(directory);
            var path = Path.Combine(directory, FileName);

            var port = DefaultPort;
            var portOverride = Environment.GetEnvironmentVariable("CALAGOPUS_ADMIN_PORT");
            if (!string.IsNullOrWhiteSpace(portOverride) &&
                int.TryParse(portOverride, out var parsedPort) &&
                parsedPort > 0 &&
                parsedPort <= 65535)
            {
                port = parsedPort;
            }

            var token = Environment.GetEnvironmentVariable("CALAGOPUS_ADMIN_TOKEN");

            if (string.IsNullOrWhiteSpace(token) && File.Exists(path))
            {
                try
                {
                    using var document = JsonDocument.Parse(File.ReadAllText(path));
                    if (document.RootElement.TryGetProperty("token", out var existing) &&
                        existing.ValueKind == JsonValueKind.String)
                    {
                        var value = existing.GetString();
                        if (!string.IsNullOrWhiteSpace(value))
                        {
                            token = value;
                        }
                    }
                }
                catch (JsonException)
                {
                    // Corrupt handshake file - fall through and rewrite it with a new token.
                }
            }

            if (string.IsNullOrWhiteSpace(token))
            {
                token = GenerateToken();
            }

            var info = new AdminEndpointInfo(port, token!);
            info.Write(path);
            return info;
        }

        private static string GenerateToken()
        {
            var bytes = RandomNumberGenerator.GetBytes(32);
            var builder = new StringBuilder(bytes.Length * 2);
            foreach (var b in bytes)
            {
                builder.Append(b.ToString("x2"));
            }

            return builder.ToString();
        }

        private void Write(string path)
        {
            var payload = JsonSerializer.Serialize(new AdminEndpointFile
            {
                Version = 1,
                Port = Port,
                Token = Token,
            });

            File.WriteAllText(path, payload);

            // Best-effort: keep the token out of reach of other users on the host.
            if (!OperatingSystem.IsWindows())
            {
                try
                {
                    File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
                }
                catch (Exception)
                {
                    // Not fatal - the port is unpublished and the token still gates the API.
                }
            }
        }

        private sealed class AdminEndpointFile
        {
            [System.Text.Json.Serialization.JsonPropertyName("version")]
            public int Version { get; set; }

            [System.Text.Json.Serialization.JsonPropertyName("port")]
            public int Port { get; set; }

            [System.Text.Json.Serialization.JsonPropertyName("token")]
            public string Token { get; set; } = string.Empty;
        }
    }
}
