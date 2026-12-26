namespace Scripts.Nakama.Tls
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Net.WebSockets;
    using System.Security.Cryptography;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>RFC 6455 client upgrade over an already authenticated, pinned TLS stream.</summary>
    internal static class PinnedWebSocketUpgrade
    {
        private const int MaxHeaderBytes = 8192;

        public static async Task NegotiateAsync(Stream stream, Uri uri, CancellationToken canceller)
        {
            var nonce = new byte[16];
            using (var random = RandomNumberGenerator.Create()) random.GetBytes(nonce);
            string key = Convert.ToBase64String(nonce);
            string host = DnsHost(uri);
            if (uri.HostNameType == UriHostNameType.IPv6) host = "[" + host + "]";
            if (uri.Port > 0 && uri.Port != 443) host += ":" + uri.Port;
            byte[] request = Encoding.ASCII.GetBytes("GET " + uri.PathAndQuery + " HTTP/1.1\r\n" +
                "Host: " + host + "\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n" +
                "Sec-WebSocket-Key: " + key + "\r\nSec-WebSocket-Version: 13\r\n\r\n");
            await stream.WriteAsync(request, 0, request.Length, canceller).ConfigureAwait(false);

            var buffer = new byte[MaxHeaderBytes];
            int count = 0;
            while (true)
            {
                if (count == buffer.Length)
                    throw new WebSocketException("The social socket upgrade headers exceed 8 KiB.");
                // Never consume the first frame when the server sends it with the upgrade.
                int read = await stream.ReadAsync(buffer, count, 1, canceller).ConfigureAwait(false);
                if (read == 0)
                    throw new WebSocketException("The social socket closed before its WebSocket upgrade completed.");
                count += read;
                if (count >= 4 && buffer[count - 4] == '\r' && buffer[count - 3] == '\n' &&
                    buffer[count - 2] == '\r' && buffer[count - 1] == '\n') break;
            }

            string[] lines = Encoding.ASCII.GetString(buffer, 0, count).Split(new[] { "\r\n" },
                StringSplitOptions.None);
            string[] status = lines[0].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (status.Length < 2 || status[0] != "HTTP/1.1" || status[1] != "101")
                throw new WebSocketException("The social socket server refused the WebSocket upgrade.");

            var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int index = 1; index < lines.Length - 2; index++)
            {
                int colon = lines[index].IndexOf(':');
                if (colon <= 0 || char.IsWhiteSpace(lines[index][0]))
                    throw new WebSocketException("The social socket returned malformed WebSocket upgrade headers.");
                string name = lines[index].Substring(0, colon);
                string value = lines[index].Substring(colon + 1).Trim();
                if (headers.TryGetValue(name, out string previous)) value = previous + ", " + value;
                headers[name] = value;
            }

            using var sha1 = SHA1.Create();
            string expectedAccept = Convert.ToBase64String(sha1.ComputeHash(
                Encoding.ASCII.GetBytes(key + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
            if (!headers.TryGetValue("Upgrade", out string upgrade) ||
                !string.Equals(upgrade, "websocket", StringComparison.OrdinalIgnoreCase) ||
                !headers.TryGetValue("Connection", out string connection) || !ContainsUpgrade(connection) ||
                !headers.TryGetValue("Sec-WebSocket-Accept", out string accept) ||
                !string.Equals(accept, expectedAccept, StringComparison.Ordinal))
                throw new WebSocketException("The social socket returned an invalid WebSocket upgrade.");
            // All failures use fixed messages: neither the request token nor response text
            // (which could reflect it) belongs in an exception or a log.
        }

        /// <summary>The ASCII (Punycode) host for DNS, SNI and the Host header, without IPv6 brackets.</summary>
        public static string DnsHost(Uri uri)
        {
            string host = uri.IdnHost;
            return host.Length > 1 && host[0] == '[' && host[host.Length - 1] == ']'
                ? host.Substring(1, host.Length - 2)
                : host;
        }

        private static bool ContainsUpgrade(string connection)
        {
            foreach (string token in connection.Split(','))
            {
                if (string.Equals(token.Trim(), "upgrade", StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }
    }
}
