#nullable enable

using System.Linq;
using Omnia.State;
using Players;
using UnityEngine;

namespace Enemies.Gunflower {
    public sealed class Gunflower : Enemy {
        public override EnemyWeightType WeightType => EnemyWeightType.Heavy;

        private enum State {
            Attack,
            Defense,
            DefenseEnter,
            DefenseExit,
            Idle,
            Reload,
            Staggered,
            Stunned
        }

        [SerializeField] private Animator animator = null!;
        [SerializeField] private Rigidbody2D rb = null!;
        [SerializeField] private SpriteRenderer sprite = null!;

        [Header("Attack")] [SerializeField] private float burstTimeSeconds;
        [SerializeField] private float chargeTimeSeconds;
        [SerializeField] private int projectileCount;
        [SerializeField] private GameObject projectilePrefab = null!;
        [SerializeField] private float projectileSpawnVerticalOffsetUnits;
        [SerializeField] private float projectileSpeed;
        [SerializeField] private float shotSpreadDegrees;

        [Header("Defense")] [SerializeField] private float defenseRangeUnits;
        [SerializeField] private float defenseTransitionTimeSeconds;
        [SerializeField] private float repelForce;

        [Header("Idle")] [SerializeField] private LayerMask groundLayerMask;
        [SerializeField] private LayerMask playerLayerMask;
        [SerializeField] private float visionAngleDegrees;
        [SerializeField] private float visionRangeUnits;

        [Header("Reload")] [SerializeField] private float reloadTimeSeconds;

        private Player? player;

        private State state;
        private float stateTimeSeconds;

        private string? currentClip;
        private int shotsFired;
        private float stunnedTimeSeconds;

        private void Awake() {
            player = FindAnyObjectByType<Player>();
            Enter(State.Idle);
        }

        public override void Update() {
        }

        public override void FixedUpdate() {
            stateTimeSeconds += Time.fixedDeltaTime;

            var playerDistance = float.PositiveInfinity;
            if (player) {
                playerDistance = ((Vector2)player.transform.position - (Vector2)transform.position).magnitude;
            }

            if (state is State.Idle or State.Attack && playerDistance <= defenseRangeUnits) {
                Enter(State.DefenseEnter);
            }

            if (state is not State.Staggered) {
                FacePlayer();
            }

            var playerVisible = false;
            if (state is State.Idle) {
                playerVisible = Sweep(
                    rb.worldCenterOfMass,
                    FacingDirection,
                    visionAngleDegrees,
                    visionRangeUnits,
                    5,
                    groundLayerMask | playerLayerMask
                ).Any(hit => IsOnLayer(hit, playerLayerMask));
            }

            switch (state) {
                case State.Attack: {
                    PlayClip("gunflower-attack", Mathf.Clamp01(stateTimeSeconds / chargeTimeSeconds));

                    if (stateTimeSeconds < chargeTimeSeconds) {
                        return;
                    }

                    var spawnPoint = rb.worldCenterOfMass + Vector2.up * projectileSpawnVerticalOffsetUnits;
                    var shotsDue = Mathf.FloorToInt(Mathf.Min(stateTimeSeconds - chargeTimeSeconds, burstTimeSeconds) / burstTimeSeconds * projectileCount);
                    while (shotsFired < shotsDue) {
                        shotsFired++;

                        var shot = Instantiate(projectilePrefab, spawnPoint, Quaternion.identity);
                        if (shot.TryGetComponent(out GunflowerProjectile gunflowerProjectile)) {
                            gunflowerProjectile.NotifyOnHit = OnProjectileHit;
                        }

                        var aimDirection = player ? ((Vector2)player.Center - spawnPoint).normalized : FacingDirection;

                        if (shot.TryGetComponent(out Rigidbody2D shotBody)) {
                            shotBody.linearVelocity = projectileSpeed * (Vector2)(Quaternion.Euler(0, 0, Random.Range(-shotSpreadDegrees, shotSpreadDegrees)) * aimDirection);
                        }
                    }

                    if (stateTimeSeconds < chargeTimeSeconds + burstTimeSeconds) {
                        return;
                    }

                    Enter(State.Reload);
                    return;
                }
                case State.Defense: {
                    PlayClip("gunflower-defense");

                    if (playerDistance > defenseRangeUnits) {
                        Enter(State.DefenseExit);
                    }

                    return;
                }
                case State.DefenseEnter: {
                    PlayClip("gunflower-defense-enter");

                    if (stateTimeSeconds < defenseTransitionTimeSeconds) {
                        return;
                    }

                    Enter(State.Defense);
                    return;
                }
                case State.DefenseExit: {
                    PlayClip("gunflower-defense-exit");

                    if (stateTimeSeconds < defenseTransitionTimeSeconds) {
                        return;
                    }

                    Enter(State.Idle);
                    return;
                }
                case State.Idle: {
                    PlayClip("gunflower-idle");

                    if (playerVisible) {
                        Enter(State.Attack);
                    }

                    return;
                }
                case State.Reload: {
                    PlayClip("gunflower-reload");

                    if (stateTimeSeconds < reloadTimeSeconds) {
                        return;
                    }

                    Enter(State.Idle);
                    return;
                }
                case State.Staggered: {
                    PlayClip("gunflower-staggered");

                    if (stateTimeSeconds < staggerDurationS) {
                        return;
                    }

                    Enter(State.Idle);
                    return;
                }
                case State.Stunned: {
                    PlayClip("gunflower-stunned");

                    if (stateTimeSeconds < stunnedTimeSeconds) {
                        return;
                    }

                    Enter(State.Idle);
                    return;
                }
                default: {
                    return;
                }
            }
        }

        public override void Hurt(float damage, bool stagger = true, bool crit = false) {
            if (state is State.Defense) {
                if (!player) {
                    return;
                }

                var side = Mathf.Sign(player.transform.position.x - transform.position.x);
                player.UseExternalVelocity(repelForce * new Vector2(side * Mathf.Cos(knockbackAngle * Mathf.Deg2Rad), Mathf.Sin(knockbackAngle * Mathf.Deg2Rad)), 1);
                return;
            }

            base.Hurt(damage, stagger: false, crit: crit);
            if (damage <= 0 || currentHealth <= 0 || !stagger) {
                return;
            }

            if (staggerDurationS <= 0 || state is State.Staggered or State.Stunned) {
                return;
            }

            Enter(State.Staggered);
        }

        public override void Stun(float duration) {
            if (duration <= 0 || currentHealth <= 0 || state is State.Defense) {
                return;
            }

            if (state is State.Stunned) {
                stunnedTimeSeconds = Mathf.Max(stunnedTimeSeconds, stateTimeSeconds + duration);
                return;
            }

            stunnedTimeSeconds = duration;
            Enter(State.Stunned);
        }

        protected override void UseAnimation(StateMachine _) {
        }

        private void Enter(State next) {
            state = next;
            stateTimeSeconds = 0f;
            currentClip = null;
            shotsFired = 0;

            if (!stunEffect || stunEffect.activeSelf == next is State.Stunned) {
                return;
            }

            stunEffect.SetActive(next is State.Stunned);
        }

        private void PlayClip(string clip, float speed = 1f) {
            if (clip != currentClip) {
                currentClip = clip;
                animator.Play(clip);
            }

            animator.speed = speed;
        }

        private Vector2 FacingDirection => sprite.flipX ? Vector2.right : Vector2.left;

        private void FacePlayer() {
            if (!player) {
                return;
            }

            sprite.flipX = player.transform.position.x > transform.position.x;
        }

        private void OnProjectileHit(Player it, GunflowerProjectile by) {
            it.Hurt(attack, knockbackForce * new Vector2(Mathf.Sign(by.Velocity.x) * Mathf.Cos(knockbackAngle * Mathf.Deg2Rad), Mathf.Sin(knockbackAngle * Mathf.Deg2Rad)), 1);
        }
    }
}
