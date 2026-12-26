namespace Scripts.Nakama.Tls
{
    using System.Net.Security;
    using System.Net.WebSockets;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>Resources and lifecycle signals belonging to one pinned socket connection.</summary>
    /// <remarks>
    /// <see cref="Tcp"/>, <see cref="Stream"/> and <see cref="Socket"/> are published under
    /// the adapter's lock and only while <see cref="Closing"/> is false. Cleanup sets
    /// <see cref="Closing"/> under the same lock before <see cref="Abort"/>, so a transport
    /// created by a still-running handshake is either disposed here or never published.
    /// </remarks>
    internal sealed class PinnedSocketConnection
    {
        public readonly CancellationTokenSource Cancellation = new CancellationTokenSource();
        public readonly CancellationToken Canceller;
        public readonly TaskCompletionSource<bool> Stopped =
            new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        public readonly TaskCompletionSource<bool> Ended =
            new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        public System.Net.Sockets.Socket Tcp;
        public SslStream Stream;
        public WebSocket Socket;
        public bool Connecting = true;
        public volatile bool Closing;
        public bool Finished;
        public Task CloseTask;

        public PinnedSocketConnection()
        {
            this.Canceller = this.Cancellation.Token;
        }

        public void Abort()
        {
            // Close TCP first: disposing the socket is what ends a pending connect, TLS
            // handshake or upgrade read, none of which honour cancellation reliably on Mono.
            try
            {
                this.Tcp?.Dispose();
            }
            finally
            {
                try
                {
                    this.Socket?.Abort();
                }
                finally
                {
                    try
                    {
                        this.Stream?.Dispose();
                    }
                    finally
                    {
                        this.Socket?.Dispose();
                    }
                }
            }
        }
    }
}
