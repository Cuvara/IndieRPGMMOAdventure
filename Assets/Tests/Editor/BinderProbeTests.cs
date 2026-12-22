using System.Reflection;
using Cuvara.Netcode.View;
using NUnit.Framework;
using Scripts.DI.Dots;
using TestLab;

namespace Tests.Editor
{
    public sealed class BinderProbeTests
    {
        [Test]
        public void BridgeType_IsTheCompiledDotsWorldBridge()
        {
            Assert.That(BinderProbe.BridgeType, Is.EqualTo(typeof(DotsWorldBridge)));
        }

        [Test]
        public void DotsWorldBridge_HasExactlyOnePrivateWorldViewBinderField()
        {
            var fields = typeof(DotsWorldBridge).GetFields(BindingFlags.Instance | BindingFlags.NonPublic);
            var binderFields = System.Array.FindAll(fields, field => field.FieldType == typeof(WorldViewBinder));

            Assert.That(binderFields, Has.Length.EqualTo(1),
                "DotsWorldBridge must have exactly one non-public instance WorldViewBinder field");
            // Pinned by name as well as by type: DotsWorldBridge documents this field as the one the
            // testlab reads, so a rename is a contract change this test should surface.
            Assert.That(binderFields[0].Name, Is.EqualTo("binder"),
                "DotsWorldBridge's WorldViewBinder field was renamed; update BinderProbe and this test together");
            Assert.That(BinderProbe.FindBinderField(BinderProbe.BridgeType), Is.EqualTo(binderFields[0]),
                "BinderProbe must resolve the private WorldViewBinder field named " + binderFields[0].Name);
        }
    }
}
