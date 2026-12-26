namespace Scripts.Nakama.Tls
{
    using System;
    using System.Net.WebSockets;
    using System.Threading;
    using System.Threading.Tasks;
    using global::Nakama;

    /// <summary>The Nakama social WebSocket transport pinned to the HTTP leaf certificate.</summary>
    /// <remarks>
    /// <para>
    /// <b>Why this adapter exists.</b> Nakama's default <c>WebSocketAdapter</c> uses its own
    /// TLS transport without exposing certificate validation. A <see cref="ClientWebSocket"/>
    /// supplies a per-socket validation callback, and <see cref="WebSocketStdlibAdapter"/>
    /// retains the SDK's framing, receive loop and events. No global trust settings change.
    /// </para>
    /// <para>
    /// <b>Every connect needs a fresh socket.</b> A <c>ClientWebSocket</c> cannot reconnect
    /// after closing or a failed handshake. Social reconnects therefore replace both the
    /// socket and its SDK adapter, removing the previous adapter's event subscriptions.
    /// </para>
    /// <para>
    /// <b>The pin is the leaf.</b> Only that certificate's DER bytes are accepted, including
    /// when the platform reports chain, name or expiry errors. Rotating the server leaf
    /// requires updating the client pin. An empty pin is refused (ADR-24 decision 4);
    /// callers without a pin must use the SDK default and its system trust store.
    /// </para>
    /// <para>
    /// <b>Runtime assumption still to verify on devices.</b> Unity's Mono and Android IL2CPP
    /// <c>ClientWebSocket</c> must honour
    /// <c>ClientWebSocketOptions.RemoteCertificateValidationCallback</c>. EditMode tests
    /// establish the trust decision, not that runtime plumbing; the device rerun must prove it.
    /// </para>
    /// <para>
    /// <b>WebGL cannot pin this hop.</b> <c>ClientExtensions.NewSocket</c> selects the browser
    /// adapter in a WebGL player instead of this one. Browser TLS needs a trusted server
    /// certificate; this adapter provides no WebGL pinning guarantee.
    /// </para>
    /// </remarks>
    public sealed class PinnedSocketAdapter : ISocketAdapter
    {
        private readonly byte[] pin;
        private WebSocketStdlibAdapter inner;
        private ClientWebSocket webSocket;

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
        public bool IsConnected => this.inner != null && this.inner.IsConnected;
        /// <inheritdoc/>
        public bool IsConnecting => this.inner != null && this.inner.IsConnecting;

        /// <inheritdoc/>
        public Task ConnectAsync(Uri uri, int timeout)
        {
            if (this.IsConnected || this.IsConnecting)
                throw new InvalidOperationException("The social socket is already connected or connecting.");

            if (this.inner != null)
            {
                this.inner.Connected -= this.OnConnected;
                this.inner.Closed -= this.OnClosed;
                this.inner.ReceivedError -= this.OnReceivedError;
                this.inner.Received -= this.OnReceived;
            }

            this.webSocket?.Dispose();
            var socket = new ClientWebSocket();
            try
            {
                socket.Options.RemoteCertificateValidationCallback = (_, certificate, chain, errors) =>
                    PinnedSocketTrust.Accepts(this.pin, certificate, errors);
                this.inner = new WebSocketStdlibAdapter(socket);
            }
            catch
            {
                socket.Dispose();
                throw;
            }

            this.webSocket = socket;
            this.inner.Connected += this.OnConnected;
            this.inner.Closed += this.OnClosed;
            this.inner.ReceivedError += this.OnReceivedError;
            this.inner.Received += this.OnReceived;
            return this.inner.ConnectAsync(uri, timeout);
        }

        /// <inheritdoc/>
        public async Task CloseAsync()
        {
            var adapter = this.inner;
            var socket = this.webSocket;
            if (adapter == null) return;

            try
            {
                await adapter.CloseAsync().ConfigureAwait(false);
            }
            finally
            {
                // The SDK closes the connection but does not dispose its ClientWebSocket.
                // Capture this connection so a concurrent reconnect cannot be disposed here.
                socket?.Dispose();
            }
        }

        /// <inheritdoc/>
        public Task SendAsync(ArraySegment<byte> buffer, bool reliable, CancellationToken canceller)
        {
            if (this.inner == null)
                throw new InvalidOperationException("Connect the social socket before sending.");

            return this.inner.SendAsync(buffer, reliable, canceller);
        }

        private void OnConnected() => this.Connected?.Invoke();
        private void OnClosed() => this.Closed?.Invoke();
        private void OnReceivedError(Exception error) => this.ReceivedError?.Invoke(error);
        private void OnReceived(ArraySegment<byte> buffer) => this.Received?.Invoke(buffer);
    }
}
