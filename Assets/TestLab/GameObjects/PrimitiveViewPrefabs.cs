namespace TestLab.GameObjects
{
    using System.Collections.Generic;
    using Cuvara.Netcode.GameObjects.Entities;
    using Cuvara.Netcode.GameObjects.Pooling;
    using UnityEngine;

    /// <summary>
    /// The primitive entity views of the GameObject TestLab scene, defined in code: one row per
    /// server entity type (<c>player</c>, <c>mob</c>, <c>npc</c>, <c>projectile</c>, <c>item</c>).
    /// The Editor builder (<c>TestLab.Editor.GameObjectTestLabSceneBuilder</c>) saves these
    /// templates as prefab assets plus a <see cref="NetworkPrefabLibrary"/> asset; the scene scope
    /// falls back to <see cref="CreateRuntimeLibrary"/> when that asset is not assigned, so the
    /// scene still presents the world if the generated assets are missing.
    /// </summary>
    /// <remarks>
    /// <para><b>Pivot.</b> <c>GameObjectTransformSink</c> places the view root at
    /// <c>(x, z + PivotHeight, y)</c> with its default <c>PivotHeight</c> of 1, so the root sits one
    /// unit above the feet. Each template puts its visual child at <see cref="Spec.VisualOffsetY"/>
    /// below the root, so the visual's bottom rests on the feet. A projectile's wire point is the
    /// centre of the ball, so its visual is offset by exactly -1, which cancels the pivot.</para>
    /// <para><b>Identity.</b> Each template carries a <see cref="NetworkEntity"/> (the component
    /// <c>NetworkEntityViews</c> would otherwise add) and a <see cref="LabEntityTint"/>. Colliders
    /// are removed: the server collides, the client draws.</para>
    /// </remarks>
    public static class PrimitiveViewPrefabs
    {
        /// <summary>One primitive view.</summary>
        public readonly struct Spec
        {
            public readonly string EntityType;
            public readonly PrimitiveType Shape;
            public readonly Vector3 Scale;
            public readonly float VisualOffsetY;
            public readonly Color RemoteColor;
            public readonly Color LocalColor;
            public readonly int PrewarmCount;

            public Spec(string entityType, PrimitiveType shape, Vector3 scale, float visualOffsetY,
                Color remoteColor, Color localColor, int prewarmCount)
            {
                this.EntityType = entityType;
                this.Shape = shape;
                this.Scale = scale;
                this.VisualOffsetY = visualOffsetY;
                this.RemoteColor = remoteColor;
                this.LocalColor = localColor;
                this.PrewarmCount = prewarmCount;
            }

            /// <summary>The prefab asset name and the template object's name.</summary>
            public string PrefabName => "Lab_" + this.EntityType;
        }

        public const string Player = "player";
        public const string Mob = "mob";
        public const string Npc = "npc";
        public const string Projectile = "projectile";
        public const string Item = "item";

        /// <summary>Local player green, remote players blue: the one contrast a capture must show.</summary>
        public static readonly Color LocalPlayerColor = new Color(0.30f, 0.90f, 0.40f);
        public static readonly Color RemotePlayerColor = new Color(0.25f, 0.55f, 1.00f);

        /// <summary>Every view row, in library order. The entity types are the wire's spelling.</summary>
        public static readonly Spec[] All =
        {
            // Capsule: height 2 at scale 1, centre at the root (feet + 1).
            new Spec(Player, PrimitiveType.Capsule, Vector3.one, 0f, RemotePlayerColor, LocalPlayerColor, 4),
            // Cube 1.2: bottom on the feet -> centre at -1 + 0.6.
            new Spec(Mob, PrimitiveType.Cube, new Vector3(1.2f, 1.2f, 1.2f), -0.4f,
                new Color(0.90f, 0.25f, 0.20f), new Color(0.90f, 0.25f, 0.20f), 8),
            // Cylinder: height 2 at scale y 1, centre at the root.
            new Spec(Npc, PrimitiveType.Cylinder, new Vector3(0.9f, 1f, 0.9f), 0f,
                new Color(0.95f, 0.80f, 0.20f), new Color(0.95f, 0.80f, 0.20f), 2),
            // The wire point is the ball's centre: cancel the sink's pivot exactly.
            new Spec(Projectile, PrimitiveType.Sphere, new Vector3(0.4f, 0.4f, 0.4f), -1f,
                new Color(1.00f, 0.55f, 0.10f), new Color(1.00f, 0.55f, 0.10f), 8),
            // A small crate lying on the ground: -1 + 0.15.
            new Spec(Item, PrimitiveType.Cube, new Vector3(0.3f, 0.3f, 0.3f), -0.85f,
                new Color(0.70f, 0.35f, 0.95f), new Color(0.70f, 0.35f, 0.95f), 4),
        };

        /// <summary>
        /// Builds one view template: an empty root (the networked transform) with a
        /// <see cref="NetworkEntity"/> and a <see cref="LabEntityTint"/>, and a collider-free
        /// primitive child as the visual.
        /// </summary>
        public static GameObject CreateTemplate(in Spec spec, Transform parent = null)
        {
            var root = new GameObject(spec.PrefabName);
            if (parent != null)
            {
                root.transform.SetParent(parent, false);
            }

            var visual = GameObject.CreatePrimitive(spec.Shape);
            visual.name = "Visual";
            visual.transform.SetParent(root.transform, false);
            visual.transform.localPosition = new Vector3(0f, spec.VisualOffsetY, 0f);
            visual.transform.localScale = spec.Scale;
            var collider = visual.GetComponent<Collider>();
            if (collider != null)
            {
                Object.DestroyImmediate(collider);
            }

            root.AddComponent<NetworkEntity>();
            var tint = root.AddComponent<LabEntityTint>();
            tint.RemoteColor = spec.RemoteColor;
            tint.LocalColor = spec.LocalColor;
            return root;
        }

        /// <summary>
        /// The fallback library, built at runtime: the templates live under an inactive holder (so
        /// they never render or tick) parented to <paramref name="holderParent"/>, and the library
        /// is an in-memory <see cref="NetworkPrefabLibrary"/>.
        /// </summary>
        public static NetworkPrefabLibrary CreateRuntimeLibrary(Transform holderParent)
        {
            var holder = new GameObject("GameObjectLabTemplates");
            holder.SetActive(false);
            if (holderParent != null)
            {
                holder.transform.SetParent(holderParent, false);
            }

            var library = ScriptableObject.CreateInstance<NetworkPrefabLibrary>();
            library.name = "GameObjectLabRuntimeLibrary";
            var entries = new List<NetworkPrefabLibrary.Entry>(All.Length);
            for (int i = 0; i < All.Length; i++)
            {
                var template = CreateTemplate(All[i], holder.transform);
                entries.Add(new NetworkPrefabLibrary.Entry(All[i].EntityType, null, template, All[i].PrewarmCount));
            }

            library.SetEntries(entries);
            return library;
        }
    }
}
