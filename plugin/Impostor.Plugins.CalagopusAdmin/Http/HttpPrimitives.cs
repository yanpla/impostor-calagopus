using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Impostor.Plugins.CalagopusAdmin.Http
{
    internal sealed class HttpRequest
    {
        public HttpRequest(string method, string path, Dictionary<string, string> headers, string body)
        {
            Method = method;
            Path = path;
            Headers = headers;
            Body = body;
        }

        public string Method { get; }

        public string Path { get; }

        public Dictionary<string, string> Headers { get; }

        public string Body { get; }

        public string? Header(string name)
        {
            return Headers.TryGetValue(name, out var value) ? value : null;
        }
    }

    internal readonly struct HttpResponse
    {
        private HttpResponse(int status, string body)
        {
            Status = status;
            Body = body;
        }

        public int Status { get; }

        public string Body { get; }

        public static HttpResponse Json(int status, string body) => new(status, body);

        public static HttpResponse Error(int status, string message)
        {
            return new HttpResponse(status, "{\"error\":" + JsonWriter.String(message) + "}");
        }

        public string ReasonPhrase => Status switch
        {
            200 => "OK",
            400 => "Bad Request",
            401 => "Unauthorized",
            404 => "Not Found",
            405 => "Method Not Allowed",
            409 => "Conflict",
            413 => "Payload Too Large",
            431 => "Request Header Fields Too Large",
            _ => "Internal Server Error",
        };
    }

    /// <summary>
    ///     A deliberately small HTTP/1.1 reader. This server only ever speaks to the Calagopus panel over a
    ///     Wings tunnel, so it supports exactly what that client sends: one request per connection, with an
    ///     optional <c>Content-Length</c> body. No chunked encoding, no keep-alive, no pipelining.
    /// </summary>
    internal static class HttpProtocol
    {
        private const int MaxRequestLineBytes = 8 * 1024;
        private const int MaxHeaderBytes = 16 * 1024;
        private const int MaxBodyBytes = 1024 * 1024;

        /// <summary>
        ///     Reads a single request. Returns <c>null</c> if the peer closed the connection cleanly before
        ///     sending anything; throws <see cref="HttpProtocolException"/> for a malformed request.
        /// </summary>
        public static async Task<HttpRequest?> ReadRequestAsync(Stream stream, CancellationToken cancellationToken)
        {
            var startLine = await ReadLineAsync(stream, MaxRequestLineBytes, cancellationToken).ConfigureAwait(false);
            if (startLine == null)
            {
                return null;
            }

            var parts = startLine.Split(' ');
            if (parts.Length < 3)
            {
                throw new HttpProtocolException(400, "malformed request line");
            }

            var method = parts[0];
            var target = parts[1];

            // Strip any query string; none of the endpoints take query parameters.
            var queryIndex = target.IndexOf('?');
            if (queryIndex >= 0)
            {
                target = target.Substring(0, queryIndex);
            }

            var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var headerBytes = 0;

            while (true)
            {
                var line = await ReadLineAsync(stream, MaxRequestLineBytes, cancellationToken).ConfigureAwait(false);
                if (line == null)
                {
                    throw new HttpProtocolException(400, "unexpected end of headers");
                }

                if (line.Length == 0)
                {
                    break;
                }

                headerBytes += line.Length;
                if (headerBytes > MaxHeaderBytes)
                {
                    throw new HttpProtocolException(431, "headers too large");
                }

                var separator = line.IndexOf(':');
                if (separator <= 0)
                {
                    throw new HttpProtocolException(400, "malformed header");
                }

                headers[line.Substring(0, separator).Trim()] = line.Substring(separator + 1).Trim();
            }

            var body = string.Empty;
            if (headers.TryGetValue("Content-Length", out var lengthValue))
            {
                if (!int.TryParse(lengthValue, out var length) || length < 0)
                {
                    throw new HttpProtocolException(400, "invalid Content-Length");
                }

                if (length > MaxBodyBytes)
                {
                    throw new HttpProtocolException(413, "body too large");
                }

                if (length > 0)
                {
                    var buffer = new byte[length];
                    await stream.ReadExactlyAsync(buffer, 0, length, cancellationToken).ConfigureAwait(false);
                    body = Encoding.UTF8.GetString(buffer);
                }
            }

            return new HttpRequest(method, target, headers, body);
        }

        public static async Task WriteResponseAsync(Stream stream, HttpResponse response, CancellationToken cancellationToken)
        {
            var body = Encoding.UTF8.GetBytes(response.Body);

            var head = new StringBuilder();
            head.Append("HTTP/1.1 ").Append(response.Status).Append(' ').Append(response.ReasonPhrase).Append("\r\n");
            head.Append("Content-Type: application/json; charset=utf-8\r\n");
            head.Append("Content-Length: ").Append(body.Length).Append("\r\n");
            head.Append("Connection: close\r\n");
            head.Append("\r\n");

            var headBytes = Encoding.ASCII.GetBytes(head.ToString());
            await stream.WriteAsync(headBytes, cancellationToken).ConfigureAwait(false);
            await stream.WriteAsync(body, cancellationToken).ConfigureAwait(false);
            await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
        }

        /// <summary>Reads a CRLF- (or LF-) terminated line, without the terminator.</summary>
        private static async Task<string?> ReadLineAsync(Stream stream, int limit, CancellationToken cancellationToken)
        {
            var buffer = new List<byte>(128);
            var single = new byte[1];

            while (true)
            {
                var read = await stream.ReadAsync(single.AsMemory(0, 1), cancellationToken).ConfigureAwait(false);
                if (read == 0)
                {
                    return buffer.Count == 0 ? null : Encoding.UTF8.GetString(buffer.ToArray());
                }

                if (single[0] == (byte)'\n')
                {
                    if (buffer.Count > 0 && buffer[buffer.Count - 1] == (byte)'\r')
                    {
                        buffer.RemoveAt(buffer.Count - 1);
                    }

                    return Encoding.UTF8.GetString(buffer.ToArray());
                }

                buffer.Add(single[0]);
                if (buffer.Count > limit)
                {
                    throw new HttpProtocolException(431, "line too long");
                }
            }
        }
    }

    internal sealed class HttpProtocolException : Exception
    {
        public HttpProtocolException(int status, string message)
            : base(message)
        {
            Status = status;
        }

        public int Status { get; }
    }
}
