#nullable enable

using System.Collections.Generic;
using Omnia.State;
using UnityEngine;

namespace Enemies.RockGolem {
    public sealed class RockGolem : Enemy {
        private enum State {
            Idle,
            Split,
            Recombining
        }

        [SerializeField] private Rigidbody2D rb = null!;
        [SerializeField] private BoxCollider2D hitbox = null!;
        [SerializeField] private SpriteRenderer completeSprite = null!;
        [SerializeField] private SpriteRenderer coreSprite = null!;
        [SerializeField] private GameObject? coreDeathExplosion;
        [SerializeField] private Golemite smallGolemite = null!;
        [SerializeField] private Golemite tallGolemite = null!;
        [SerializeField] private int golemiteCount;
        [SerializeField] private Vector2 golemiteLaunchSpeed;
        [SerializeField] private Vector2 coreLaunchSpeed;
        [SerializeField] private Vector2 coreHitboxSize;
        [SerializeField] private float coreMaximumHealth;
        [SerializeField] private float coreStunEffectOffset;
        [SerializeField] private float outwardRunTime;
        [SerializeField] private float panicTime;
        [SerializeField] private float recombineTime;
        [SerializeField] private Vector2 recombineRange;

        private readonly List<Golemite> golemites = new();
        private State state;
        private double stateEndsAt;
        private int returnedCount;
        private int splitFrame;
        private bool coreLanded;
        private float intactMaximumHealth;
        private Vector2 intactHitboxSize;
        private Vector2 intactHitboxOffset;
        private RigidbodyConstraints2D intactConstraints;
        private Vector3 intactStunEffectPosition;
        private ContactFilter2D coreGroundContacts;

        public override EnemyWeightType WeightType => EnemyWeightType.Heavy;
        private bool IsSplit => state is State.Split or State.Recombining;
        private bool SplitThisFrame => IsSplit && splitFrame == Time.frameCount;

        private void Awake() {
            intactMaximumHealth = maximumHealth;
            intactHitboxSize = hitbox.size;
            intactHitboxOffset = hitbox.offset;
            intactConstraints = rb.constraints;
            if (stunEffect) intactStunEffectPosition = stunEffect.transform.localPosition;
            coreGroundContacts.SetLayerMask(LayerMask.GetMask("Ground", "Semisolid", "Destructable"));
            coreGroundContacts.SetNormalAngle(45f, 135f);
            Enter(State.Idle);
        }

        public override void Start() {
            var wasSplit = IsSplit;
            var healthBeforeStart = currentHealth;
            base.Start();
            if (wasSplit && hitbox.enabled) currentHealth = healthBeforeStart;
        }

        public override void FixedUpdate() {
            base.FixedUpdate();
            switch (state) {
                case State.Split when !coreLanded && rb.linearVelocityY <= 0f && hitbox.IsTouching(coreGroundContacts):
                    rb.linearVelocity = Vector2.zero;
                    rb.constraints = RigidbodyConstraints2D.FreezeAll;
                    coreLanded = true;
                    break;
                case State.Recombining when Time.fixedTimeAsDouble >= stateEndsAt:
                    FinishRecombination();
                    break;
            }
        }

        public override void Hurt(float damage, bool stagger = true, bool crit = false) {
            if (!hitbox.enabled || SplitThisFrame) return;

            base.Hurt(damage, stagger: false, crit: crit);
        }

        public override void Stun(float duration) {
            if (hitbox.enabled && !IsSplit) base.Stun(duration);
        }

        public override void Die() {
            if (!hitbox.enabled || SplitThisFrame) return;

            if (!IsSplit) {
                Split();
                return;
            }

            hitbox.enabled = false;
            rb.simulated = false;
            enabled = false;
            currentHealth = 0f;
            ReleaseGolemites(startWandering: false);
            if (coreDeathExplosion) {
                Instantiate(coreDeathExplosion, coreSprite.transform.position, Quaternion.identity,
                    new InstantiateParameters { scene = gameObject.scene });
            }
            base.Die();
        }

        private void Split() {
            var burstOrigin = (Vector2)hitbox.bounds.center;
            maximumHealth = coreMaximumHealth;
            currentHealth = coreMaximumHealth;
            splitFrame = Time.frameCount;
            returnedCount = 0;
            coreLanded = false;

            var primaryPrefab = Random.value < 0.5f ? smallGolemite : tallGolemite;
            var alternatePrefab = primaryPrefab == smallGolemite ? tallGolemite : smallGolemite;
            var side = Random.value < 0.5f ? -1f : 1f;
            UseBehaviour(null);
            Enter(State.Split);
            rb.position += burstOrigin - (Vector2)transform.TransformPoint(hitbox.offset);
            rb.linearVelocity = new Vector2(-side * coreLaunchSpeed.x, coreLaunchSpeed.y);

            for (var i = 0; i < golemiteCount; i++) {
                var prefab = i > 0 && i % 2 == 0 ? alternatePrefab : primaryPrefab;
                var speedMultiplier = 1f - 0.15f * Mathf.Min(i, 2);
                SpawnGolemite(prefab, burstOrigin, side, speedMultiplier);
                side = -side;
            }
        }

        internal bool IsBelowRecombineRange(Vector2 position) {
            var offset = position - rb.position;
            return Mathf.Abs(offset.x) <= recombineRange.x && offset.y < -recombineRange.y;
        }

        internal bool TryRecombine(Golemite golemite, Vector2 position) {
            var offset = position - rb.position;
            if (Mathf.Abs(offset.x) > recombineRange.x || Mathf.Abs(offset.y) > recombineRange.y) return false;
            if (!hitbox.enabled || !coreLanded || state is not (State.Split or State.Recombining)) return false;
            if (state == State.Recombining && Time.fixedTimeAsDouble >= stateEndsAt) return false;
            if (!golemites.Contains(golemite)) return false;

            if (state == State.Split) {
                stateEndsAt = Time.fixedTimeAsDouble + recombineTime;
                Enter(State.Recombining);
            }

            returnedCount++;
            golemite.RejoinCore();
            return true;
        }

        protected override void UseAnimation(StateMachine _) { }

        private void Enter(State next) {
            state = next;
            completeSprite.enabled = !IsSplit;
            coreSprite.enabled = IsSplit;
            hitbox.size = IsSplit ? coreHitboxSize : intactHitboxSize;
            hitbox.offset = IsSplit ? new Vector2(intactHitboxOffset.x, coreHitboxSize.y / 2f) : intactHitboxOffset;
            rb.constraints = next switch {
                State.Split => RigidbodyConstraints2D.FreezeRotation,
                State.Recombining => RigidbodyConstraints2D.FreezeAll,
                _ => intactConstraints
            };
            if (stunEffect) {
                var effectPosition = intactStunEffectPosition;
                if (IsSplit) effectPosition.y = coreHitboxSize.y + coreStunEffectOffset;
                stunEffect.transform.localPosition = effectPosition;
                stunEffect.SetActive(IsSplit);
            }
        }

        private void SpawnGolemite(Golemite prefab, Vector2 burstOrigin, float direction, float speedMultiplier) {
            var golemite = Instantiate(prefab, burstOrigin, Quaternion.identity,
                new InstantiateParameters { parent = transform.parent, scene = gameObject.scene });
            golemites.Add(golemite);
            golemite.OnDeath += RemoveGolemite;
            var velocity = new Vector2(direction * golemiteLaunchSpeed.x, golemiteLaunchSpeed.y) * speedMultiplier;
            golemite.Launch(this, burstOrigin, velocity, speedMultiplier, outwardRunTime, panicTime);
        }

        private void RemoveGolemite(Enemy enemy) {
            enemy.OnDeath -= RemoveGolemite;
            golemites.Remove((Golemite)enemy);
        }

        private void ReleaseGolemites(bool startWandering) {
            foreach (var golemite in golemites) {
                if (!golemite) continue;
                golemite.OnDeath -= RemoveGolemite;
                golemite.ReleaseFromCore(startWandering);
            }
            golemites.Clear();
        }

        private void FinishRecombination() {
            ReleaseGolemites(startWandering: true);
            maximumHealth = intactMaximumHealth;
            currentHealth = maximumHealth * ((1f + returnedCount) / (1f + golemiteCount));
            Enter(State.Idle);
        }
    }
}
