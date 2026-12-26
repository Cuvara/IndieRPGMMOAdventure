namespace Scripts.Nakama.Tls
{
    using System;
    using System.IO;
    using System.Net;
    using System.Net.Security;
    using System.Net.Sockets;
    using System.Net.WebSockets;
    using System.Security.Authentication;
    using System.Threading;
    using System.Threading.Tasks;
    using global::Nakama;
    // Nakama declares its own Socket type; the adapter means the BCL one.
    using Socket = System.Net.Sockets.Socket;

    /// <summary>The Nakama social WebSocket transport pinned to the HTTP leaf certificate.</summary>
    /// <remarks>
    /// <para>
    /// <b>Why this adapter owns TCP, TLS and the upgrade.</b> Nakama's default
    /// <c>WebSocketAdapter</c> uses its own TLS transport without exposing certificate
    /// validation, and <c>ClientWebSocket</c> cannot be used instead: Unity's
    /// <c>ClientWebSocket</c> ignores <c>ClientWebSocketOptions.RemoteCertificateValidationCallback</c>.
    /// Measured 2026-12-27 on 6000.6.7f1 by disassembling both class-library profiles
    /// (<c>unityjit</c> for the Editor and Mono players, <c>unityaot</c> for IL2CPP players):
    /// <c>WebSocketHandle.ConnectAsyncCore</c> constructs <c>SslStream(Stream)</c> with no
    /// callback, and nothing in either <c>System.dll</c> reads that option. A self-signed
    /// pinned leaf was therefore always refused with <c>UNITYTLS_X509VERIFY_FLAG_NOT_TRUSTED</c>
    /// and the pin never ran. This adapter resolves and connects TCP itself, authenticates an
    /// <see cref="SslStream"/> whose own validation callback is the leaf pin, performs the
    /// RFC 6455 upgrade, and hands the stream to <see cref="WebSocket.CreateFromStream"/> for
    /// framing. No process-global trust setting (such as <c>ServicePointManager</c>) changes.
    /// </para>
    /// <para>
    /// <b>Only <c>wss</c>.</b> The adapter exists for a pinned TLS hop, so a <c>ws</c> or any
    /// other URI is refused with <see cref="ArgumentException"/> before any network I/O:
    /// plaintext must not read as protected. The URI query carries the Nakama session token,
    /// so no exception message or log written here contains the URI, its path or its query.
    /// </para>
    /// <para>
    /// <b>Every connect needs a fresh connection.</b> Reconnects create new TCP, TLS and
    /// WebSocket instances. Cleanup captures each connection so it cannot dispose a later
    /// reconnect. Connect deadlines and close requests dispose that connection's TCP socket,
    /// TLS stream and WebSocket, which is what ends a stalled handshake; the adapter is
    /// released without waiting for runtime cancellation, which can stall on Mono.
    /// </para>
    /// <para>
    /// <b>The pin is the leaf.</b> Only that certificate's DER bytes are accepted, including
    /// when the platform reports chain, name or expiry errors. Rotating the server leaf
    /// requires updating the client pin. An empty pin is refused (ADR-24 decision 4);
    /// callers without a pin must use the SDK default and its system trust store.
    /// </para>
    /// <para>
    /// <b>Device behaviour still needs the device rerun.</b> EditMode tests drive the real
    /// handshake in the Editor (Mono, UnityTls): a self-signed pinned leaf is accepted and a
    /// same-subject impostor refused. They do not run IL2CPP or Android's TLS backend, so the
    /// Android device rerun must still prove friends/chat connect through this transport.
    /// </para>
    /// <para>
    /// <b>WebGL cannot pin this hop.</b> <c>ClientExtensions.NewSocket</c> selects the browser
    /// adapter in a WebGL player instead of this one. Browser TLS needs a trusted server
    /// certificate; this adapter provides no WebGL pinning guarantee.
    /// </para>
    /// </remarks>
    public sealed class PinnedSocketAdapter : ISocketAdapter
    {
        // Match the defaults disassembled from Nakama 3.9.0's WebSocketStdlibAdapter.
        private const int SendTimeoutSeconds = 10;
        private const int MaxMessageReadSize = 262144;
        private readonly byte[] pin;
        private readonly object gate = new object();
        private PinnedSocketConnection connection;

        /// <param name="pinnedDer">DER bytes of the certificate Nakama must present.</param>
        /// <exception cref="ArgumentException">The pin is null or empty.</exception>
        public PinnedSocketAdapter(byte[] pinnedDer)
        {
            if (pinnedDer == null || pinnedDer.Length == 0)
            {
                throw new ArgumentException(
                    "Refusing to build a socket adapter with an empty certificate pin " +
                    "(ADR-24 decision 4). Use the SDK default adapter for platform trust.",
                    nameof(pinnedDer));
            }

            this.pin = (byte[])pinnedDer.Clone();
        }

        /// <inheritdoc/>
        public event Action Connected;
        /// <inheritdoc/>
        public event Action Closed;
        /// <inheritdoc/>
        public event Action<Exception> ReceivedError;
        /// <inheritdoc/>
        public event Action<ArraySegment<byte>> Received;

        /// <inheritdoc/>
        public bool IsConnected
        {
            get
            {
                lock (this.gate)
                    return this.connection != null && !this.connection.Connecting &&
                        !this.connection.Closing && this.connection.Socket.State == WebSocketState.Open;
            }
        }
        /// <inheritdoc/>
        public bool IsConnecting
        {
            get
            {
                lock (this.gate)
                    return this.connection != null && this.connection.Connecting && !this.connection.Closing;
            }
        }

        /// <inheritdoc/>
        public async Task ConnectAsync(Uri uri, int timeout)
        {
            if (uri == null || !uri.IsAbsoluteUri ||
                !string.Equals(uri.Scheme, "wss", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("The pinned social socket requires an absolute wss URI.", nameof(uri));

            PinnedSocketConnection current;
            lock (this.gate)
            {
                if (this.connection != null)
                    throw new InvalidOperationException("The social socket is already connected, connecting or closing.");

                current = new PinnedSocketConnection();
                this.connection = current;
            }

            using var deadline = new CancellationTokenSource();
            try
            {
                var timedOut = Task.Delay(TimeSpan.FromSeconds(timeout), deadline.Token);
                current.Canceller.ThrowIfCancellationRequested();
                var connecting = this.OpenConnectionAsync(current, uri);
                // Mono may leave the handshake pending after cancellation and disposal.
                // Observe a later failure even when we stop waiting for the runtime task.
                _ = connecting.ContinueWith(task => { _ = task.Exception; }, CancellationToken.None,
                    TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                    TaskScheduler.Default);
                var completed = await Task.WhenAny(connecting, timedOut, current.Stopped.Task)
                    .ConfigureAwait(false);
                if (completed == current.Stopped.Task)
                    throw new OperationCanceledException("The social socket was closed during connect.",
                        current.Canceller);
                current.Canceller.ThrowIfCancellationRequested();
                if (completed == timedOut)
                    throw new TimeoutException("The social socket handshake exceeded its connect deadline.");
                await connecting.ConfigureAwait(false);

                lock (this.gate)
                {
                    if (current.Closing)
                        throw new OperationCanceledException("The social socket was closed during connect.");
                    current.Connecting = false;
                }

                this.Connected?.Invoke();
                _ = this.ReceiveLoopAsync(current);
            }
            catch (Exception error)
            {
                bool cancelled = current.Canceller.IsCancellationRequested;
                this.FinishConnection(current);
                if (cancelled)
                    throw new OperationCanceledException("The social socket was closed during connect.",
                        error, current.Canceller);
                throw;
            }
            finally
            {
                deadline.Cancel();
            }
        }

        private async Task OpenConnectionAsync(PinnedSocketConnection current, Uri uri)
        {
            string host = PinnedWebSocketUpgrade.DnsHost(uri);
            var tcp = await this.ConnectTcpAsync(current, host, uri.Port > 0 ? uri.Port : 443)
                .ConfigureAwait(false);
            SslStream stream;
            lock (this.gate)
            {
                // Close may win before TCP finishes. Never publish a new transport after
                // cleanup has captured the connection's resources for disposal.
                if (current.Closing)
                    throw new OperationCanceledException("The social socket was closed during connect.");
                // The per-stream callback is the only trust decision on this hop. It is
                // consulted for every handshake, including when the platform trusts the chain.
                stream = new SslStream(new NetworkStream(tcp, true), false, (_, certificate, chain, errors) =>
                    PinnedSocketTrust.Accepts(this.pin, certificate, errors));
                current.Stream = stream;
            }

            await stream.AuthenticateAsClientAsync(host, null, SslProtocols.Tls12, false)
                .ConfigureAwait(false);
            await PinnedWebSocketUpgrade.NegotiateAsync(stream, uri, current.Canceller).ConfigureAwait(false);
            lock (this.gate)
            {
                if (current.Closing)
                    throw new OperationCanceledException("The social socket was closed during connect.");
                current.Socket = WebSocket.CreateFromStream(stream, false, null, WebSocket.DefaultKeepAliveInterval);
            }
        }

        private async Task<Socket> ConnectTcpAsync(PinnedSocketConnection current, string host, int port)
        {
            // Resolve and create one socket per address family, as ClientWebSocket did. Mono's
            // TcpClient() binds an IPv4 socket up front and cannot reach an IPv6-only host.
            IPAddress[] addresses = await Dns.GetHostAddressesAsync(host).ConfigureAwait(false);
            Exception last = null;
            foreach (var address in addresses)
            {
                var tcp = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                lock (this.gate)
                {
                    if (current.Closing)
                    {
                        tcp.Dispose();
                        throw new OperationCanceledException("The social socket was closed during connect.");
                    }
                    current.Tcp = tcp;
                }

                try
                {
                    await tcp.ConnectAsync(address, port).ConfigureAwait(false);
                    return tcp;
                }
                catch (Exception error) when (!current.Closing)
                {
                    tcp.Dispose();
                    last = error;
                }
            }

            throw last ?? new SocketException((int)SocketError.HostNotFound);
        }

        /// <inheritdoc/>
        public Task CloseAsync()
        {
            lock (this.gate)
            {
                var current = this.connection;
                if (current == null) return Task.CompletedTask;
                if (current.CloseTask != null) return current.CloseTask;
                current.Closing = true;
                return current.CloseTask = this.CloseConnectionAsync(current);
            }
        }

        private async Task CloseConnectionAsync(PinnedSocketConnection current)
        {
            try
            {
                if (!current.Connecting && (current.Socket.State == WebSocketState.Open ||
                    current.Socket.State == WebSocketState.CloseReceived))
                {
                    using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(SendTimeoutSeconds));
                    await current.Socket.CloseAsync(WebSocketCloseStatus.NormalClosure, string.Empty, deadline.Token)
                        .ConfigureAwait(false);
                }
            }
            finally
            {
                // Dispose TCP and TLS to unblock the handshake, and release this connection
                // without awaiting a potentially stalled runtime connect task.
                this.FinishConnection(current);
                await current.Ended.Task.ConfigureAwait(false);
            }
        }

        /// <inheritdoc/>
        public async Task SendAsync(ArraySegment<byte> buffer, bool reliable, CancellationToken canceller)
        {
            PinnedSocketConnection current;
            lock (this.gate)
            {
                current = this.connection;
                if (current == null || current.Connecting || current.Closing ||
                    current.Socket.State != WebSocketState.Open)
                    throw new SocketException((int)SocketError.NotConnected);
            }

            canceller.ThrowIfCancellationRequested();
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(canceller);
            deadline.CancelAfter(TimeSpan.FromSeconds(SendTimeoutSeconds));
            try
            {
                // Nakama's JSON socket always sends one complete text message; reliable is
                // irrelevant to WebSocket, as it is in the SDK's standard-library adapter.
                await current.Socket.SendAsync(buffer, WebSocketMessageType.Text, true, deadline.Token)
                    .ConfigureAwait(false);
            }
            catch
            {
                current.Socket.Abort();
                throw;
            }
        }

        private async Task ReceiveLoopAsync(PinnedSocketConnection current)
        {
            try
            {
                var buffer = new byte[8192];
                using var message = new MemoryStream();
                while (true)
                {
                    var result = await current.Socket.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None)
                        .ConfigureAwait(false);
                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        if (!current.Closing)
                        {
                            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(SendTimeoutSeconds));
                            await current.Socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, string.Empty,
                                deadline.Token).ConfigureAwait(false);
                        }
                        break;
                    }

                    if (result.MessageType != WebSocketMessageType.Text)
                        throw new InvalidDataException("The Nakama JSON socket requires text messages.");
                    if (message.Length + result.Count > MaxMessageReadSize)
                        throw new InvalidDataException("The Nakama socket message exceeds 256 KiB.");

                    message.Write(buffer, 0, result.Count);
                    if (!result.EndOfMessage) continue;

                    try
                    {
                        this.Received?.Invoke(new ArraySegment<byte>(message.GetBuffer(), 0, (int)message.Length));
                    }
                    catch (Exception error)
                    {
                        // Match the SDK: a consumer's decoding failure is reported without
                        // treating that message as a transport disconnect.
                        this.ReceivedError?.Invoke(error);
                    }
                    message.SetLength(0);
                    message.Position = 0;
                }
            }
            catch (Exception error)
            {
                if (!current.Closing) this.ReceivedError?.Invoke(error);
            }
            finally
            {
                this.FinishConnection(current);
            }
        }

        private void FinishConnection(PinnedSocketConnection current)
        {
            bool notifyClosed;
            lock (this.gate)
            {
                if (current.Finished) return;
                current.Finished = true;
                notifyClosed = ReferenceEquals(this.connection, current) && !current.Connecting;
                if (ReferenceEquals(this.connection, current)) this.connection = null;
                current.Closing = true;
            }

            try
            {
                current.Stopped.TrySetResult(true);
                current.Cancellation.Cancel();
            }
            finally
            {
                try
                {
                    current.Abort();
                }
                finally
                {
                    try
                    {
                        current.Cancellation.Dispose();
                        if (notifyClosed) this.Closed?.Invoke();
                    }
                    finally
                    {
                        current.Ended.TrySetResult(true);
                    }
                }
            }
        }
    }
}
