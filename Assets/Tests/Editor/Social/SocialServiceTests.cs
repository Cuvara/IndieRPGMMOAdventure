using System;
using NUnit.Framework;
using Scripts.Nakama;
using Scripts.Nakama.Social;

namespace Tests.Editor.Social
{
    public sealed class SocialServiceTests
    {
        [Test]
        public void ConstructionDoesNotConnect()
        {
            using (var session = new NakamaSessionService(new NakamaSettings()))
            using (var service = new SocialService(session, new SharedChatFilter()))
            {
                Assert.IsFalse(service.IsConnected);
            }
        }

        [Test]
        public void ChatBeforeConnectThrows()
        {
            using (var session = new NakamaSessionService(new NakamaSettings()))
            using (var service = new SocialService(session, new SharedChatFilter()))
            {
                Assert.Throws<InvalidOperationException>(() => { var unused = service.Chat; });
            }
        }

        [Test]
        public void ConnectWithoutSessionThrows()
        {
            using (var session = new NakamaSessionService(new NakamaSettings()))
            using (var service = new SocialService(session, new SharedChatFilter()))
            {
                Assert.ThrowsAsync<InvalidOperationException>(async () => await service.ConnectAsync());
            }
        }
    }
}

