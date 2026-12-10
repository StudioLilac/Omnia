using System.Collections;
using System.Collections.Generic;
using Enemies.Sundew.Behaviour;
using Enemies.Sundew.Animation;
using Enemies.Common.Behaviour;
using Omnia.State;
using Players;
using StudioLilac.StatusEffects;
using UnityEngine;

namespace Enemies.Sundew {
    public class Sundew : Enemy {
        public override EnemyWeightType WeightType => EnemyWeightType.Heavy;
        internal override IBehaviour PostStunBehaviour => new Idle(this);

        [SerializeField] internal float windup;
        [SerializeField] internal float reload;
        [SerializeField] internal float projectileSpeed;
        [SerializeField] private int volleySize;
        [SerializeField] private float launchSpacing;
        [SerializeField] private float maxLaunchAngle;
        [SerializeField] private float projectileVelocityMultiplier;
        [SerializeField] private float upwardFlightDuration;
        [SerializeField] private float curveDuration;
        [SerializeField] private float fallSpeed;

        [SerializeField] internal Animator animator;
        [SerializeField] internal Rigidbody2D rb;
        [SerializeField] internal LayerMask ground;
        [SerializeField] internal GameObject projectile;

        [SerializeField] internal GameObject deathExplosion;

        private readonly List<SundewProjectile> activeProjectiles = new();
        private Player targetPlayer;
        private bool volleyActive;
        private bool cancelPendingLaunches;

        private struct ShotPath {
            public Vector2 FallStart;
            public Vector2 Direction;
            public Vector2 GroundCheckStart;
        }

        internal bool VolleyActive => volleyActive;

        public void Awake() {
            UseBehaviour(new Idle(this));
        }

        public override void Die() {
            base.Die();
            Instantiate(deathExplosion, rb.worldCenterOfMass, Quaternion.identity);
        }

        public override void OnDestroy() {
            foreach (var shot in activeProjectiles) {
                if (shot != null) Destroy(shot.gameObject);
            }
            base.OnDestroy();
        }

        internal override void OnStunned() {
            cancelPendingLaunches = true;
        }

        public void FireProjectiles() {
            if (volleyActive || behaviour is Stunned) return;
            StartCoroutine(FireVolley());
        }

        private IEnumerator FireVolley() {
            volleyActive = true;
            cancelPendingLaunches = false;
            activeProjectiles.RemoveAll(shot => shot == null);
            var shots = new (SundewProjectile projectile, float launchOffset)[Mathf.Max(1, volleySize)];
            var firstLaunchTime = Time.time;
            var centerIndex = (shots.Length - 1) * 0.5f;
            AudioManager.Instance.PlaySFX(AudioTracks.PlantShoot);
            for (var i = 0; i < shots.Length; i++) {
                if (i > 0) yield return new WaitForSeconds(Random.Range(0.04f, 0.12f));
                if (cancelPendingLaunches) break;
                var launchPosition = rb.worldCenterOfMass + new Vector2((i - centerIndex) * launchSpacing, 0f);
                var angle = Random.Range(maxLaunchAngle * 0.5f, maxLaunchAngle) * (Random.value < 0.5f ? -1f : 1f);
                var rotation = Quaternion.Euler(0f, 0f, angle + 90f);
                var velocity = (Vector2)(rotation * Vector3.right) * projectileSpeed * projectileVelocityMultiplier;
                var shot = Instantiate(projectile, launchPosition, rotation).GetComponent<SundewProjectile>();
                shot.NotifyOnHit = Attack;
                shot.Launch(velocity, ground);
                shots[i] = (shot, Time.time - firstLaunchTime);
                activeProjectiles.Add(shot);
            }

            yield return new WaitForSeconds(upwardFlightDuration);

            if (targetPlayer == null || !targetPlayer.gameObject.activeInHierarchy) {
                targetPlayer = FindAnyObjectByType<Player>();
            }
            var camera = Camera.main;
            if (targetPlayer == null || camera == null) {
                foreach (var (shot, _) in shots) {
                    if (shot != null) Destroy(shot.gameObject);
                }
                volleyActive = false;
                yield break;
            }

            var targetBounds = targetPlayer.hitbox.bounds;
            var cameraTop = camera.ViewportToWorldPoint(new Vector3(0.5f, 1f, 1f)).y;
            Coroutine lastCurve = null;
            foreach (var (shot, launchOffset) in shots) {
                if (shot == null) continue;
                shot.rb.simulated = false;
                var path = AimShot(targetBounds.center, targetBounds.size.x, cameraTop);
                lastCurve = StartCoroutine(CurveAndFall(shot, path, curveDuration + launchOffset));
            }
            if (lastCurve != null) yield return lastCurve;
            volleyActive = false;
        }

        private static ShotPath AimShot(Vector2 aimPoint, float radius, float cameraTop) {
            var targetPoint = aimPoint + Random.insideUnitCircle * radius;
            var startY = Mathf.Max(cameraTop + 6f, targetPoint.y + 7.5f) + Random.Range(0f, 2f);
            var fallStart = new Vector2(targetPoint.x + (startY - targetPoint.y) * Mathf.Tan(Random.Range(-15f, 15f) * Mathf.Deg2Rad), startY);
            var direction = (targetPoint - fallStart).normalized;
            var groundCheckStart = fallStart + direction * ((aimPoint.y - fallStart.y) / direction.y);
            return new ShotPath { FallStart = fallStart, Direction = direction, GroundCheckStart = groundCheckStart };
        }

        private IEnumerator CurveAndFall(SundewProjectile shot, ShotPath path, float duration) {
            var origin = shot.rb.position;
            var control1 = origin + Vector2.up * (projectileSpeed * projectileVelocityMultiplier * duration / 3f);
            var control2 = path.FallStart - path.Direction * (fallSpeed * projectileVelocityMultiplier * duration / 3f);
            for (var t = 0f; t < duration && shot != null; t += Time.deltaTime) {
                shot.FollowCurve(origin, control1, control2, path.FallStart, t / duration, duration);
                yield return null;
            }
            if (shot == null) yield break;
            shot.FollowCurve(origin, control1, control2, path.FallStart, 1f, duration);
            shot.BeginFall(path.Direction, fallSpeed * projectileVelocityMultiplier, path.GroundCheckStart);
        }

        private void Attack(Player it, SundewProjectile by) {
            StatusEffects.ChainAction(
                d => it.Hurt(d.Amount, d.Velocity, d.Lockout),
                e => e.OnAttack,
                new Damage {
                    Amount = attack,
                    Lockout = 1,
                    Velocity = knockbackForce * new Vector2(Mathf.Sign(by.rb.linearVelocity.x) * Mathf.Cos(knockbackAngle * Mathf.Deg2Rad), Mathf.Sin(knockbackAngle * Mathf.Deg2Rad))
                }
            );
        }

        protected override void UseAnimation(StateMachine stateMachine) {
            var idleAnim = new IdleAnimation(animator);
            stateMachine.AddAnyTransition(idleAnim, new FuncPredicate(() => behaviour is Idle));
            stateMachine.AddAnyTransition(new AttackAnimation(animator), new FuncPredicate(() => behaviour is Attack));
            stateMachine.AddAnyTransition(new StunnedAnimation(animator), new FuncPredicate(() => behaviour is Stunned));

            stateMachine.SetState(idleAnim);
            animationStateMachine = stateMachine;
        }
    }
}
