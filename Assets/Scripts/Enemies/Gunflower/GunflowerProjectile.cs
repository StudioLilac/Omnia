#nullable enable

using System;
using Omnia.Rendering;
using Omnia.Utils;
using Players;
using UnityEngine;

namespace Enemies.Gunflower {
    public sealed class GunflowerProjectile : MonoBehaviour {
        private const float SpriteFacingOffsetDegrees = 180f;

        [SerializeField] private Rigidbody2D rb = null!;
        [SerializeField] private SpriteRenderer sprite = null!;

        [SerializeField] private LayerMask layerMask;
        [SerializeField] private float timeSeconds;

        public Action<Player, GunflowerProjectile>? NotifyOnHit;
        public Vector2 Velocity => rb.linearVelocity;

        private SpriteOutlineManager outlineManager = null!;

        public void Start() {
            outlineManager = this.Inject<SpriteOutlineManager>();
            outlineManager.PushColor(this);
            Destroy(gameObject, timeSeconds);
        }

        public void Update() {
            var velocity = rb.linearVelocity;
            var headingDegrees = Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg;
            sprite.transform.rotation = Quaternion.Euler(0, 0, headingDegrees + SpriteFacingOffsetDegrees);
        }

        public void OnTriggerEnter2D(Collider2D other) {
            if (!CollisionUtils.IsLayerInMask(other.gameObject.layer, layerMask)) {
                return;
            }

            Destroy(gameObject);

            if (other.TryGetComponent(out Player player)) {
                NotifyOnHit?.Invoke(player, this);
            }
        }

        public void OnDestroy() {
            if (!outlineManager) {
                return;
            }

            outlineManager.OnEntityDestroyed(this);
        }
    }
}
