using System;
using NUnit.Framework;
using Cuvara.Netcode.Social;
using Scripts.Nakama.Social;
using Shared.GameLogic.Chat;

namespace Tests.Editor.Social
{
    public sealed class SharedChatFilterTests
    {
        readonly SharedChatFilter _filter = new SharedChatFilter();

        [Test]
        public void CleanIsAllowedWithSameTextInstance()
        {
            var text = new string(new[] { 'h', 'e', 'l', 'l', 'o' });
            var result = _filter.Filter(text);
            Assert.AreEqual(ChatFilterVerdict.Allowed, result.Verdict);
            Assert.AreSame(text, result.Text);
        }

        [Test]
        public void DefaultsHaveNoBlockedWords()
        {
            Assert.AreEqual(0, ChatFilterRules.Default.BlockedWords.Count);
            Assert.AreEqual(ChatFilterVerdict.Allowed, _filter.Filter("ordinary text").Verdict);
        }

        [Test]
        public void RejectedEmptyIsRejected()
        {
            Assert.AreEqual(ChatFilterVerdict.Rejected, _filter.Filter("   ").Verdict);
        }

        [Test]
        public void RejectedTooLongIsRejected()
        {
            Assert.AreEqual(ChatFilterVerdict.Rejected,
                _filter.Filter(new string('x', ChatFilterRules.DefaultMaxLength + 1)).Verdict);
        }

        [Test]
        public void ModifiedLengthChangeIsAllowedWithOriginalText()
        {
            const string text = "  hello  ";
            var result = _filter.Filter(text);
            Assert.AreEqual(ChatFilterVerdict.Allowed, result.Verdict);
            Assert.AreSame(text, result.Text);
        }
    }
}
