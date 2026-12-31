namespace TestLab.GameObjects
{
    using Cuvara.Netcode.GameObjects.Entities;
    using UnityEngine;

    /// <summary>
    /// Colours a primitive entity view through a <see cref="MaterialPropertyBlock"/>, with one
    /// colour for the local player and one for everyone else, so a window capture tells "me" from
    /// "the other client" at a glance. No material asset is created or changed: the shared default
    /// material stays untouched.
    /// </summary>
    /// <remarks>
    /// The tint follows the <see cref="NetworkEntity"/> on the same object: it is re-applied on
    /// every <see cref="NetworkEntity.Spawned"/>, because the pool reuses one view for a different
    /// entity after a despawn and the next entity may be local where the last was not.
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class LabEntityTint : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        [SerializeField] private Color remoteColor = Color.white;
        [SerializeField] private Color localColor = Color.white;

        private NetworkEntity entity;
        private Renderer[] renderers;
        private MaterialPropertyBlock block;

        /// <summary>Colour of a view that is not the local player.</summary>
        public Color RemoteColor
        {
            get => this.remoteColor;
            set => this.remoteColor = value;
        }

        /// <summary>Colour of the local player's view.</summary>
        public Color LocalColor
        {
            get => this.localColor;
            set => this.localColor = value;
        }

        private void Awake()
        {
            this.renderers = this.GetComponentsInChildren<Renderer>(true);
            this.block = new MaterialPropertyBlock();
            this.entity = this.GetComponent<NetworkEntity>();
            if (this.entity != null)
            {
                this.entity.Spawned += this.OnSpawned;
            }

            this.Apply(this.remoteColor);
        }

        private void OnDestroy()
        {
            if (this.entity != null)
            {
                this.entity.Spawned -= this.OnSpawned;
            }
        }

        private void OnSpawned(NetworkEntity spawned) =>
            this.Apply(spawned != null && spawned.IsLocal ? this.localColor : this.remoteColor);

        private void Apply(Color color)
        {
            if (this.renderers == null)
            {
                return;
            }

            for (int i = 0; i < this.renderers.Length; i++)
            {
                var renderer = this.renderers[i];
                if (renderer == null)
                {
                    continue;
                }

                renderer.GetPropertyBlock(this.block);
                this.block.SetColor(BaseColorId, color);
                this.block.SetColor(ColorId, color);
                renderer.SetPropertyBlock(this.block);
            }
        }
    }
}
