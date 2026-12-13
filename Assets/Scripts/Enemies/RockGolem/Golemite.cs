#nullable enable

using Omnia.State;
using Omnia.Utils;
using Players;
using StudioLilac.StatusEffects;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Enemies.RockGolem {
    public sealed class Golemite : Enemy {
        private enum State {
            Dormant,
            Panic,
            Returning,
            Wandering
        }

        private const float WallProbeSkin = 0.05f;
        private const int MaxWallJumpAttempts = 2;
        private const float PanicWallTurnDuration = 2f;

        [SerializeField] private Rigidbody2D rb = null!;
        [SerializeField] private Collider2D hitbox = null!;
        [SerializeField] private SpriteRenderer sprite = null!;
        [SerializeField] private GameObject? deathExplosion;
        [SerializeField] private LayerMask terrain;
        [SerializeField] private float spawnInvulnerabilityTime;
        [SerializeField] private float panicSpeed;
        [SerializeField] private float returnSpeed;
        [SerializeField] private Vector2 panicTurnInterval;
        [SerializeField] private float jumpHeight;
        [SerializeField] private float wanderSpeed;

        private RockGolem? core;
        private State state;
        private double invulnerableUntil;
        private float stateTime;
        private float panicTime;
        private float outwardDirection;
        private float panicDirection;
        private float nextPanicTurn;
        private float panicWallTurnUntil;
        private float speedMultiplier;
        private float wanderDirection;
        private float wallJumpVelocity;
        private float wallJumpStartX;
        private int failedWallJumps;
        private ContactFilter2D groundContacts;
        private ContactFilter2D solidTerrain;
        private LayerMask playerLayer;
        private readonly RaycastHit2D[] terrainHits = new RaycastHit2D[1];

        private bool CanJump => rb.linearVelocityY <= 0f && hitbox.IsTouching(groundContacts);
        private bool IsSpawnInvulnerable => Time.timeAsDouble < invulnerableUntil;
        private float TerrainJumpVelocity => Mathf.Sqrt(-2f * Physics2D.gravity.y * rb.gravityScale * jumpHeight);

        private void Awake() {
            groundContacts.SetLayerMask(terrain);
            groundContacts.SetNormalAngle(45f, 135f);
            solidTerrain.SetLayerMask(terrain & ~LayerMask.GetMask("Semisolid"));
            playerLayer = LayerMask.GetMask("Player");
        }

        internal void Launch(RockGolem owner, Vector2 origin, Vector2 velocity, float speedScale, float outwardDuration, float panicDuration) {
            core = owner;
            invulnerableUntil = Time.timeAsDouble + spawnInvulnerabilityTime;
            outwardDirection = Mathf.Sign(velocity.x);
            panicDirection = outwardDirection;
            speedMultiplier = speedScale;
            panicTime = panicDuration;
            nextPanicTurn = outwardDuration;
            panicWallTurnUntil = 0f;
            sprite.flipX = outwardDirection < 0f;
            state = State.Panic;
            stateTime = 0f;
            rb.position += origin - (Vector2)hitbox.bounds.center;
            rb.linearVelocity = velocity;
        }

        public override void FixedUpdate() {
            base.FixedUpdate();
            if (state == State.Dormant) return;

            if (state != State.Wandering) {
                stateTime += Time.fixedDeltaTime;
                state = core && stateTime >= panicTime ? State.Returning : State.Panic;
            }

            if (state == State.Returning) {
                RunBack(core!);
                return;
            }

            if (ContinueWallJump()) {
                if (state == State.Panic && stateTime >= panicWallTurnUntil) nextPanicTurn += Time.fixedDeltaTime;
                return;
            }

            if (state == State.Wandering) Run(wanderDirection * wanderSpeed);
            else RunAway();
        }

        public override void Hurt(float damage, bool stagger = true, bool crit = false) {
            if (hitbox.enabled && !IsSpawnInvulnerable) base.Hurt(damage, stagger: false, crit: crit);
        }

        public override void Die() {
            Despawn(playDeathEffect: true);
        }

        internal void RejoinCore() {
            Despawn(playDeathEffect: false);
        }

        internal void ReleaseFromCore(bool startWandering) {
            core = null;
            if (startWandering && state != State.Wandering) {
                StartWandering(sprite.flipX ? -1f : 1f);
            }
        }

        private void StartWandering(float direction) {
            state = State.Wandering;
            wallJumpVelocity = 0f;
            failedWallJumps = 0;
            wanderDirection = direction;
            SetHorizontalVelocity(wanderDirection * wanderSpeed);
        }

        private void Despawn(bool playDeathEffect) {
            if (!hitbox.enabled) return;

            var deathPosition = rb.worldCenterOfMass;
            hitbox.enabled = false;
            rb.simulated = false;
            enabled = false;
            if (playDeathEffect && deathExplosion) Instantiate(deathExplosion, deathPosition, Quaternion.identity);
            base.Die();
        }

        protected override void UseAnimation(StateMachine _) { }

        private void RunAway() {
            if (!CanJump) return;

            if (stateTime >= nextPanicTurn) TurnDuringPanic();

            var speed = panicSpeed;
            if (core && panicDirection != outwardDirection) {
                speed = (rb.position.x - core.transform.position.x) * outwardDirection < 0.15f ? 0f : 0.65f * panicSpeed;
            }

            Run(panicDirection * speed * speedMultiplier);
        }

        private void TurnDuringPanic() {
            panicDirection = -panicDirection;
            nextPanicTurn = stateTime + Random.Range(panicTurnInterval.x, panicTurnInterval.y);
        }

        private bool HasWallAhead(float direction) {
            var bounds = hitbox.bounds;
            var ahead = Vector2.right * direction;
            var foot = new Vector2(bounds.center.x, bounds.min.y + WallProbeSkin);
            var distance = bounds.extents.x + WallProbeSkin;

            return gameObject.scene.GetPhysicsScene2D().Raycast(foot, ahead, distance, solidTerrain, terrainHits) > 0
                && terrainHits[0].normal.x * direction < -0.7f;
        }

        private bool ContinueWallJump() {
            if (wallJumpVelocity == 0f) return false;

            if (!CanJump) {
                SetHorizontalVelocity(wallJumpVelocity);
                return true;
            }

            var direction = Mathf.Sign(wallJumpVelocity);
            var forwardProgress = (rb.position.x - wallJumpStartX) * direction;
            if (state == State.Returning || forwardProgress > WallProbeSkin || !HasWallAhead(direction)) {
                wallJumpVelocity = 0f;
                failedWallJumps = 0;
                return false;
            }

            if (++failedWallJumps < MaxWallJumpAttempts) {
                SetHorizontalVelocity(wallJumpVelocity);
                rb.linearVelocityY = TerrainJumpVelocity;
                return true;
            }

            if (state == State.Panic) {
                wallJumpVelocity = 0f;
                failedWallJumps = 0;
                if (stateTime >= panicWallTurnUntil) {
                    panicDirection = -direction;
                    panicWallTurnUntil = stateTime + PanicWallTurnDuration;
                    nextPanicTurn = panicWallTurnUntil;
                }
                return false;
            }

            StartWandering(-direction);
            return true;
        }

        private void RunBack(RockGolem target) {
            var offset = (Vector2)target.transform.position - rb.position;
            var risingTowardCore = offset.y > 0f && rb.linearVelocityY > 0f;
            if ((risingTowardCore || hitbox.IsTouching(groundContacts)) && target.TryRecombine(this, rb.position)) return;
            if (ContinueWallJump()) return;

            var speed = returnSpeed * speedMultiplier;
            Run(Mathf.Clamp(offset.x / Time.fixedDeltaTime, -speed, speed));
            if (target.IsBelowRecombineRange(rb.position) && jumpHeight > 0f && CanJump) {
                rb.linearVelocityY = TerrainJumpVelocity;
            }
        }

        private void Run(float velocity) {
            SetHorizontalVelocity(velocity);
            if (velocity == 0f || jumpHeight <= 0f || !CanJump || !HasWallAhead(Mathf.Sign(velocity))) return;

            wallJumpVelocity = velocity;
            wallJumpStartX = rb.position.x;
            rb.linearVelocityY = TerrainJumpVelocity;
        }

        private void SetHorizontalVelocity(float velocity) {
            rb.linearVelocityX = velocity;
            if (velocity != 0f) sprite.flipX = velocity < 0f;
        }

        private void OnTriggerEnter2D(Collider2D other) => AttackOnContact(other);

        private void OnTriggerStay2D(Collider2D other) => AttackOnContact(other);

        private void AttackOnContact(Collider2D other) {
            if (!isActiveAndEnabled || !hitbox.enabled || IsSpawnInvulnerable || other.isTrigger) return;
            if (!CollisionUtils.IsLayerInMask(other.gameObject.layer, playerLayer)) return;

            var body = other.attachedRigidbody;
            if (!body || !body.TryGetComponent<Player>(out var player)) return;

            var angle = knockbackAngle * Mathf.Deg2Rad;
            var direction = Mathf.Sign(player.Center.x - rb.position.x);
            StatusEffects.ChainAction(
                damage => player.Hurt(damage.Amount, damage.Velocity, damage.Lockout),
                effect => effect.OnAttack,
                new Damage {
                    Amount = attack,
                    Lockout = 0.15f,
                    Velocity = knockbackForce * new Vector2(direction * Mathf.Cos(angle), Mathf.Sin(angle))
                }
            );
        }
    }
}
