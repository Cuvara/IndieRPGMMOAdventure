namespace Scripts.Session
{
    /// <summary>
    /// What the player is told about a failed session, and whether Retry could help. Produced by a
    /// mapping the owner of <see cref="SessionRecovery"/> supplies, so this assembly stays free of
    /// any networking type.
    /// </summary>
    public readonly struct SessionFailure
    {
        public SessionFailure(string message, bool canRetry)
        {
            this.Message = message;
            this.CanRetry = canRetry;
        }

        /// <summary>Shown to the player as the cause of the disconnect.</summary>
        public string Message { get; }

        /// <summary>False when asking again can never succeed, so the overlay must not offer Retry.</summary>
        public bool CanRetry { get; }
    }
}
