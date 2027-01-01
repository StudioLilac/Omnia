#nullable enable

using System;
using System.Collections.Generic;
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

        private readonly List<RaycastHit2D> sweepHits = new();
        private SpriteOutlineManager outlineManager = null!;
        private Collider2D hitbox = null!;
        private bool hasHit;

        private void Awake() {
            hitbox = GetComponent<Collider2D>();
        }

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

        private void FixedUpdate() {
            Vector2 step = rb.linearVelocity * Time.fixedDeltaTime;
            if (hasHit || step == Vector2.zero) return;

            // Trigger contacts can miss a collider crossed between simulation steps.
            var filter = new ContactFilter2D { useTriggers = true };
            filter.SetLayerMask(layerMask.value & Physics2D.GetLayerCollisionMask(gameObject.layer));
            hitbox.Cast(step.normalized, filter, sweepHits, step.magnitude);
            foreach (var hit in sweepHits) {
                if (TryHit(hit.collider)) break;
            }
        }

        public void OnTriggerEnter2D(Collider2D other) {
            TryHit(other);
        }

        private bool TryHit(Collider2D other) {
            if (hasHit || !CollisionUtils.IsLayerInMask(other.gameObject.layer, layerMask)
                || Physics2D.GetIgnoreCollision(hitbox, other)) return false;

            hasHit = true;
            Destroy(gameObject);

            if (other.TryGetComponent(out Player player)) {
                NotifyOnHit?.Invoke(player, this);
            }
            return true;
        }

        public void OnDestroy() {
            if (!outlineManager) {
                return;
            }

            outlineManager.OnEntityDestroyed(this);
        }
    }
}
