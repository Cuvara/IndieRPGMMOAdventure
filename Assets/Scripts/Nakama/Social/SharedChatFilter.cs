using Cuvara.Netcode.Social;
using Shared.GameLogic.EngineHooks;

namespace Scripts.Nakama.Social
{
    /// <summary>Adapts the shared game logic chat hook to Netcode's social filter seam.</summary>
    public sealed class SharedChatFilter : IChatFilter
    {
        public ChatFilterResult Filter(string text)
        {
            string filtered;
            var outcome = ChatHooks.Filter(text, out filtered);
            switch (outcome)
            {
                case Shared.GameLogic.Chat.ChatFilterOutcome.Clean:
                    return new ChatFilterResult(ChatFilterVerdict.Allowed, text);
                case Shared.GameLogic.Chat.ChatFilterOutcome.Modified:
                    return filtered != null && filtered.Length == (text?.Length ?? 0)
                        ? new ChatFilterResult(ChatFilterVerdict.Masked, filtered)
                        : new ChatFilterResult(ChatFilterVerdict.Allowed, text);
                default:
                    return new ChatFilterResult(ChatFilterVerdict.Rejected, text);
            }
        }
    }
}
