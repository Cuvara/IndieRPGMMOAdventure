namespace Scripts.Benchmark.EntityCap
{
    using UnityEngine;

    /// <summary>
    /// The primitive each streamed kind is drawn with in the GameObject arm. It mirrors, value for
    /// value, what the client's <c>Scripts.DI.Dots.PrimitiveViewAssetProvider</c> builds for the DOTS
    /// arm, so both arms draw the same meshes at the same scale with one material instance each.
    /// </summary>
    /// <remarks>
    /// The provider keeps its table private, so it cannot be shared by reference; the EditMode test
    /// <c>EntityCapPrimitivesTests</c> reads the provider's table and fails when the two drift.
    /// </remarks>
    public static class EntityCapPrimitives
    {
        /// <summary>One kind's primitive.</summary>
        public readonly struct Spec
        {
            public readonly string WireType;
            public readonly string DotsArchetype;
            public readonly PrimitiveType Shape;
            public readonly Color Colour;
            public readonly float Scale;

            public Spec(string wireType, string dotsArchetype, PrimitiveType shape, Color colour, float scale)
            {
                this.WireType = wireType;
                this.DotsArchetype = dotsArchetype;
                this.Shape = shape;
                this.Colour = colour;
                this.Scale = scale;
            }
        }

        /// <summary>Remote player: the provider's <c>player-remote</c> row.</summary>
        public static readonly Spec Player = new Spec(
            "player", "player-remote", PrimitiveType.Capsule, new Color(0.9f, 0.9f, 0.9f), 1f);

        /// <summary>Mob: the provider's <c>mob</c> row.</summary>
        public static readonly Spec Mob = new Spec(
            "mob", "mob", PrimitiveType.Sphere, new Color(0.9f, 0.15f, 0.1f), 0.8f);

        /// <summary>Both streamed kinds.</summary>
        public static readonly Spec[] Streamed = { Player, Mob };

        /// <summary>
        /// Builds a view template the way the provider builds an instance: the primitive itself as the
        /// root, scaled, collider removed. The material colour is applied per instance on first use
        /// (see the GameObject arm), as the provider does in its <c>Create</c>.
        /// </summary>
        public static GameObject CreateTemplate(in Spec spec, Transform parent)
        {
            var instance = GameObject.CreatePrimitive(spec.Shape);
            instance.name = "EntityCap_" + spec.WireType;
            if (parent != null)
            {
                instance.transform.SetParent(parent, false);
            }

            instance.transform.localScale = Vector3.one * spec.Scale;
            var collider = instance.GetComponent<Collider>();
            if (collider != null)
            {
                Object.DestroyImmediate(collider);
            }

            return instance;
        }
    }
}
