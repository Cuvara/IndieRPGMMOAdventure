namespace Tests.Editor.EntityCap
{
    using System.Collections.Generic;
    using System.Reflection;
    using NUnit.Framework;
    using Scripts.Benchmark.EntityCap;
    using UnityEngine;

    /// <summary>Both arms draw the same primitive, at the same scale and colour, per kind.</summary>
    public sealed class EntityCapPrimitivesTests
    {
#if CUVARA_DOTS
        [Test]
        public void GameObjectArmShapes_MatchTheDotsArmProvider()
        {
            // The provider keeps its table private; reading it here is what makes drift fail loudly.
            var provider = new Scripts.DI.Dots.PrimitiveViewAssetProvider(null);
            var field = typeof(Scripts.DI.Dots.PrimitiveViewAssetProvider)
                .GetField("kinds", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, "PrimitiveViewAssetProvider.kinds was renamed; update EntityCapPrimitives and this test");

            var kinds = (Dictionary<string, (PrimitiveType Shape, Color Colour, float Scale)>)field.GetValue(provider);

            foreach (var spec in EntityCapPrimitives.Streamed)
            {
                Assert.That(kinds.TryGetValue(spec.DotsArchetype, out var kind), Is.True, spec.DotsArchetype);
                Assert.That(spec.Shape, Is.EqualTo(kind.Shape), spec.DotsArchetype + " shape");
                Assert.That(spec.Scale, Is.EqualTo(kind.Scale), spec.DotsArchetype + " scale");
                Assert.That(spec.Colour, Is.EqualTo(kind.Colour), spec.DotsArchetype + " colour");
            }
        }

        [Test]
        public void StreamedKinds_MapToTheArchetypesTheirSpecsName()
        {
            var mappings = new Dictionary<string, string>();
            foreach (var pair in Scripts.DI.Dots.DotsViewArchetypes.ServerKindMappings)
            {
                mappings[pair.Key] = pair.Value;
            }

            Assert.That(mappings[SyntheticEntityStreamKinds.Player], Is.EqualTo(EntityCapPrimitives.Player.DotsArchetype));
            Assert.That(mappings[SyntheticEntityStreamKinds.Mob], Is.EqualTo(EntityCapPrimitives.Mob.DotsArchetype));
        }
#endif

        [Test]
        public void Template_IsTheScaledPrimitive_WithoutACollider()
        {
            var template = EntityCapPrimitives.CreateTemplate(EntityCapPrimitives.Mob, null);
            try
            {
                Assert.That(template.GetComponent<MeshFilter>().sharedMesh.name, Does.Contain("Sphere"));
                Assert.That(template.transform.localScale, Is.EqualTo(Vector3.one * 0.8f));
                Assert.That(template.GetComponent<Collider>(), Is.Null);
                Assert.That(template.transform.childCount, Is.Zero, "one object per view, as the provider builds it");
            }
            finally
            {
                Object.DestroyImmediate(template);
            }
        }

        /// <summary>The wire kinds, spelt as the stream spells them.</summary>
        private static class SyntheticEntityStreamKinds
        {
            public const string Player = "player";
            public const string Mob = "mob";
        }
    }
}
