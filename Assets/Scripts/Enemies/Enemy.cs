using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Omnia.State;
using Omnia.Rendering;
using Enemies.Common.Behaviour;
using StudioLilac.StatusEffects;

namespace Enemies {
    public enum EnemyWeightType {
        None,
        Light,
        Heavy
    }

    public abstract class Enemy : MonoBehaviour {
        private SpriteOutlineManager outlineManager;

        public static event Action<Enemy> Spawn;
        public static event Action<Enemy> Death;
        public event Action<Enemy> OnDeath;
        /**
         * The Damage event should be reserved for behaviours like UI
         * Any other behaviours dependent on the actual damage and health changes should be handled in the Hurt method
         */
        public static event Action<Enemy, float, bool> Damage;

        [SerializeField] internal float maximumHealth;
        [SerializeField] internal float currentHealth;
        [SerializeField] internal float attack;
        [SerializeField] internal float knockbackForce = 10f;
        [SerializeField] internal float knockbackAngle = 45f;
        [SerializeField] internal float staggerDurationS = 1f;
        [SerializeField] internal GameObject stunEffect;

        protected IBehaviour behaviour;
        public IBehaviour prevBehaviour { get; protected set; }
        internal virtual IBehaviour PostStunBehaviour => null;

        public StateMachine animationStateMachine { get; protected set; }

        public virtual EnemyWeightType WeightType => EnemyWeightType.None;

        public List<IStatusEffect> StatusEffects = new();

        public event Action StatusEffectsChanged;

        public virtual void Start() {
            outlineManager = this.Inject<SpriteOutlineManager>();
            outlineManager.PushColor(this);
            currentHealth = maximumHealth;
            UseAnimation(new StateMachine());
            Spawn?.Invoke(this);
        }

        public virtual void OnDestroy() {
            if (outlineManager != null) outlineManager.OnEntityDestroyed(this);
        }

        /**
         * By default, the enemy will stagger upon taking damage.
         * If the specific enemies behaviour should not stagger or the damage applied should not stagger
         * the stagger parameter should be used
         * The crit parameter is used to determine if the damage was a crit UI purposes
         */
        public virtual void Hurt(float damage, bool stagger = true, bool crit = false) {
            currentHealth = Mathf.Clamp(currentHealth - damage, 0, maximumHealth);
            Damage?.Invoke(this, damage, crit);

            if (currentHealth == 0) Die();

            // Don't stagger if specified
            if (!stagger) return;
            // Currently the enemy just attempts its previous behaviour after stagger
            if (staggerDurationS <= 0) return;
            // Also prevent staggering if damage is 0
            if (damage == 0) return;

            // Previous behavious should be set here to avoid softlocking the enemy;
            if (behaviour is Stagger or Stunned) return;
            prevBehaviour = behaviour;
            UseBehaviour(new Stagger(this));
        }

        public virtual void Stun(float duration) {
            if (currentHealth <= 0 || duration <= 0) return;
            if (behaviour is Stunned stunned) {
                stunned.Refresh(duration);
                return;
            }

            UseBehaviour(new Stunned(this, duration));
        }

        internal virtual void OnStunned() { }

        /**
         * The child inheriting this class must call base.Update()
         */
        public virtual void Update() {
            if (StatusEffects.RemoveAll(e => e.IsExpired) > 0) {
                StatusEffectsChanged?.Invoke();
            }

            behaviour?.OnUpdate();
            animationStateMachine?.Update();
        }

        /**
         * The child inheriting this class must call base.FixedUpdate()
         */
        public virtual void FixedUpdate() {
            behaviour?.OnTick();
            animationStateMachine?.FixedUpdate();
        }

        public virtual void UseBehaviour(IBehaviour it) {
            behaviour?.OnExit();
            behaviour = it;
            behaviour?.OnEnter();
        }

        /**
         * This method should define the animationStateMachine, which is then updated in Update and FixedUpdate.
         */
        protected abstract void UseAnimation(StateMachine stateMachine);

        /* TODO: This could be a coroutine so enemies can play an animation on death...? */
        // REPLY: This should call a coroutine instead of being one
        public virtual void Die() {
            Death?.Invoke(this);
            OnDeath?.Invoke(this);
            Destroy(gameObject);
        }

        public void ApplyStatusEffect(IStatusEffect effect) {
            StatusEffects.Add(effect);
            StatusEffectsChanged?.Invoke();
        }

        /* TODO: These methods can be moved to Utils if needed. */
        public static RaycastHit2D[] Sweep(Vector2 origin, Vector2 direction, float angle, float distance, int count, LayerMask mask) {
            var step = count == 1 ? 0 : angle / (count - 1);
            var initial = angle / 2f;
            return Enumerable.Range(0, count).Select(it => Raycast(origin, direction, initial - step * it, distance, mask)).ToArray();
        }

        public static bool IsOnLayer(RaycastHit2D hit, LayerMask mask) {
            return hit && (mask & 1 << hit.collider.gameObject.layer) != 0;
        }

        private static RaycastHit2D Raycast(Vector2 origin, Vector2 direction, float angle, float distance, LayerMask mask) {
            /* TODO: Remove debug. */
            Debug.DrawRay(origin, Quaternion.Euler(0, 0, angle) * direction.normalized * distance);

            return Physics2D.Raycast(origin, Quaternion.Euler(0, 0, angle) * direction.normalized, distance, mask);
        }
    }
}
