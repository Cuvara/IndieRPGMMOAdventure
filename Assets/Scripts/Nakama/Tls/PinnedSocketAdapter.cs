namespace Scripts.Nakama.Tls
{
    using System;
    using System.IO;
    using System.Net.Sockets;
    using System.Net.WebSockets;
    using System.Threading;
    using System.Threading.Tasks;
    using global::Nakama;

    /// <summary>The Nakama social WebSocket transport pinned to the HTTP leaf certificate.</summary>
    /// <remarks>
    /// <para>
    /// <b>Why this adapter exists.</b> Nakama's default <c>WebSocketAdapter</c> uses its own
    /// TLS transport without exposing certificate validation. A <see cref="ClientWebSocket"/>
    /// supplies a per-socket validation callback. This adapter owns the handshake socket,
    /// framing, receive loop and events: Nakama 3.9.0's <c>WebSocketStdlibAdapter.ConnectAsync</c>
    /// replaces a supplied socket and loses its validation callback. No global trust settings change.
    /// </para>
    /// <para>
    /// <b>Every connect needs a fresh socket.</b> A <c>ClientWebSocket</c> cannot reconnect
    /// after closing or a failed handshake. Social reconnects therefore create a new pinned
    /// socket. Cleanup captures each connection so it cannot dispose a later reconnect.
    /// Connect deadlines and close requests release the adapter independently of runtime
    /// handshake cancellation, which can stall on Mono even after socket disposal.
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
    /// cover the trust decision and a loopback TLS handshake in the Editor; the device rerun
    /// must still prove Android IL2CPP runtime behaviour.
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
        private Connection connection;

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
            Connection current;
            lock (this.gate)
            {
                if (this.connection != null)
                    throw new InvalidOperationException("The social socket is already connected, connecting or closing.");

                var socket = new ClientWebSocket();
                try
                {
                    socket.Options.RemoteCertificateValidationCallback = (_, certificate, chain, errors) =>
                        PinnedSocketTrust.Accepts(this.pin, certificate, errors);
                    current = new Connection(socket);
                    this.connection = current;
                }
                catch
                {
                    socket.Dispose();
                    throw;
                }
            }

            using var deadline = new CancellationTokenSource();
            try
            {
                var timedOut = Task.Delay(TimeSpan.FromSeconds(timeout), deadline.Token);
                current.Canceller.ThrowIfCancellationRequested();
                var connecting = current.Socket.ConnectAsync(uri, current.Canceller);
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

        private async Task CloseConnectionAsync(Connection current)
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
                // Cancellation and Dispose alone do not reliably end a Mono handshake.
                // Abort and release this connection without awaiting the runtime connect task.
                this.FinishConnection(current);
                await current.Ended.Task.ConfigureAwait(false);
            }
        }

        /// <inheritdoc/>
        public async Task SendAsync(ArraySegment<byte> buffer, bool reliable, CancellationToken canceller)
        {
            Connection current;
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

        private async Task ReceiveLoopAsync(Connection current)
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

        private void FinishConnection(Connection current)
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
                current.Socket.Abort();
            }
            finally
            {
                try
                {
                    current.Socket.Dispose();
                    current.Cancellation.Dispose();
                    if (notifyClosed) this.Closed?.Invoke();
                }
                finally
                {
                    current.Ended.TrySetResult(true);
                }
            }
        }

        private sealed class Connection
        {
            public readonly ClientWebSocket Socket;
            public readonly CancellationTokenSource Cancellation = new CancellationTokenSource();
            public readonly CancellationToken Canceller;
            public readonly TaskCompletionSource<bool> Stopped =
                new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            public readonly TaskCompletionSource<bool> Ended =
                new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            public bool Connecting = true;
            public volatile bool Closing;
            public bool Finished;
            public Task CloseTask;

            public Connection(ClientWebSocket socket)
            {
                this.Socket = socket;
                this.Canceller = this.Cancellation.Token;
            }
        }
    }
}
