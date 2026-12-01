using System;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.SceneManagement;
using Enemies;
using Omnia.Utils;
using Omnia.Rendering;
using Players;
using System.Collections;
using System.Collections.Generic;
using Random = UnityEngine.Random;

/*
    The projectile for HarpoonGun
    This class should only be interacted upon by its prefabs and HarpoonGun
*/
public class HarpoonSpear : MonoBehaviour {
    private SpriteOutlineManager outlineManager;

    public LayerMask hittableLayerMask;
    public LayerMask playerLayer;
    public LayerMask groundLayer;
    public LayerMask semisolidLayer;

    public BoxCollider2D Collider2D;
    public Rigidbody2D Rigidbody2D;

    private PhysicsScene2D flightScene;
    private int terrainLayers;
    private float tipReach;
    private bool dropped;
    private bool collectable;
    private IEnumerator cooldown;
    private HarpoonGun gun;
    private float shotDamageBonus;
    private bool shotIsFullyCharged;
    private Player player;
    private bool playerAbsorb;
    private IEnumerator absorbCooldown;
    private SpriteRenderer spearSprite;
    private LineRenderer rope;

    // Tracking enemy
    public List<Enemy> TaggedEnemies { get; private set; }
    public Transform PullTo { get; private set; }

    public bool IsCollectable => collectable;
    public bool IsLanded => dropped;
    public bool IsReturning => playerAbsorb;

    public static bool CanPullToGround;

    public static event Action<Transform> OnHitEnemy;

    public void Awake() {
        dropped = false;
        TaggedEnemies = new List<Enemy>();
        PullTo = null;
        playerAbsorb = false;

        flightScene = gameObject.scene.GetPhysicsScene2D();
        terrainLayers = (groundLayer | semisolidLayer) & Physics2D.GetLayerCollisionMask(gameObject.layer);
        tipReach = (Collider2D.size.x * 0.5f + Collider2D.offset.x) * Mathf.Abs(transform.lossyScale.x);

        player = GameObject.Find("Player")?.GetComponent<Player>();
        if (player == null) {
            Debug.LogWarning("Player not found or Player script is not attached to the GameObject.");
        }
    }

    // Runs on first Fire(), since the gun spawns the spear inactive
    public void Start() {
        outlineManager = this.Inject<SpriteOutlineManager>();
        outlineManager.PushColor(this);
    }

    public void OnDestroy() {
        if (outlineManager != null) outlineManager.OnEntityDestroyed(this);
    }

    public void OnEnable() {
        Enemy.Death += HandleEnemyDeath;
    }

    public void OnDisable() {
        Enemy.Death -= HandleEnemyDeath;
        absorbCooldown = null;
        cooldown = null;
        if (rope != null) rope.enabled = false;
    }

    internal void InitializeRope(Material material) {
        spearSprite = GetComponentInChildren<SpriteRenderer>(true);
        rope = gameObject.AddComponent<LineRenderer>();
        rope.sharedMaterial = material;
        rope.useWorldSpace = true;
        rope.positionCount = 2;
        rope.startWidth = rope.endWidth = 0.0625f;
        rope.startColor = rope.endColor = new Color32(143, 89, 51, 255);
        rope.sortingLayerID = spearSprite.sortingLayerID;
        rope.sortingOrder = spearSprite.sortingOrder - 1;
        rope.enabled = false;
    }

    public void Fire(HarpoonGun gun, Vector2 launchVelocity, float gravityScale, float damageBonus, bool isFullyCharged) {
        AudioManager.Instance.PlaySFX(AudioTracks.HarpoonLaunch);
        this.gun = gun;
        shotDamageBonus = damageBonus;
        shotIsFullyCharged = isFullyCharged;
        TaggedEnemies.Clear();

        gameObject.SetActive(true);

        // Temporary fire from center of player until idea consolidated
        transform.position = gun.transform.position;
        transform.rotation = gun.transform.rotation;

        Rigidbody2D.gravityScale = gravityScale;
        Rigidbody2D.linearVelocity = launchVelocity;
        // A shot activated during FixedUpdate may enter physics before its own first FixedUpdate.
        if (Time.inFixedTimeStep) SweepTerrain(gun.transform.position);
    }

    internal RaycastHit2D TraceFlightStep(ref Vector2 position, ref Vector2 velocity, float gravityScale, float step,
        out float stepFraction) {
        Vector2 accelerated = velocity + Physics2D.gravity * (gravityScale * step);
        Vector2 damped = accelerated / (1f + Rigidbody2D.linearDamping * step);
        velocity = Vector2.ClampMagnitude(damped, Physics2D.maxTranslationSpeed);

        Vector2 displacement = velocity * step;
        float distance = displacement.magnitude;
        RaycastHit2D hit = CastTerrain(position, velocity.normalized, distance);
        stepFraction = hit ? Mathf.Clamp01((hit.distance - tipReach) / distance) : 1f;
        position += displacement * stepFraction;
        return hit;
    }

    // Check from the spear's center through where its tip will be at the end of the step.
    internal RaycastHit2D CastTerrain(Vector2 position, Vector2 direction, float travelDistance) {
        if (direction == Vector2.zero) return default;
        return flightScene.Raycast(position, direction, travelDistance + tipReach, terrainLayers);
    }

    private void FixedUpdate() {
        if (!dropped && !playerAbsorb) SweepTerrain(Rigidbody2D.position);
    }

    private void SweepTerrain(Vector2 position) {
        Vector2 velocity = Rigidbody2D.linearVelocity;
        RaycastHit2D hit = TraceFlightStep(ref position, ref velocity, Rigidbody2D.gravityScale, Time.fixedDeltaTime, out _);
        if (velocity == Vector2.zero) return;

        Rigidbody2D.rotation = Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg;
        if (!hit) return;

        Rigidbody2D.position = position;
        LandOnTerrain(hit.collider);
    }

    public void PullEnemy() {
        if (TaggedEnemies.Count == 0) {
            return;
        }

        Vector2 difference = (player.Center - transform.position).normalized;
        foreach (var enemy in TaggedEnemies) {
            enemy.GetComponent<Rigidbody2D>().AddForce(difference * gun.pullPower);
            DoDamage(enemy);
        }
        AudioManager.Instance.PlaySFX(AudioTracks.HarpoonRetract);
    }

    public void ReturnToPlayer() {
        if (playerAbsorb) return;

        collectable = true;
        playerAbsorb = true;
        PullTo = null;
        Rigidbody2D.linearVelocity = Vector2.zero;
        Rigidbody2D.gravityScale = 0;
        Destroy(GetComponent<HingeJoint2D>());
    }

    public void Update() {
        if (playerAbsorb) {
            transform.position = Vector2
                .MoveTowards(transform.position, player.Center, gun.spearReturnSpeed * Time.deltaTime);

            // Rotate over Z axis to face away from Player
            Vector3 difference = transform.position - player.Center;
            float rotationZ = Mathf.Atan2(difference.y, difference.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0.0f, 0.0f, rotationZ);

            if (collectable && Vector3.Distance(transform.position, player.Center) <= 0.1f) {
                HandlePlayerCollision();
            }
        }
    }

    private void LateUpdate() {
        if (rope == null) return;
        rope.enabled = gun != null;
        if (!rope.enabled) return;

        Bounds bounds = spearSprite.localBounds;
        Vector3 tail = bounds.center;
        tail.x = bounds.min.x;
        rope.SetPosition(0, gun.RopeOrigin);
        rope.SetPosition(1, spearSprite.transform.TransformPoint(tail));
    }

    void OnTriggerEnter2D(Collider2D other) {
        if (other.GetComponent<Player>() != null && collectable) {
            HandlePlayerCollision();
            return;
        }

        if (playerAbsorb || dropped) return;

        if (other.TryGetComponent<Enemy>(out var enemy)) {
            AudioManager.Instance.PlaySFX(AudioTracks.HarpoonHit);
            HandleEnemyCollision(enemy);
        }
    }

    private void OnTriggerStay2D(Collider2D other) {
        // Prevents edge cases of the player already being in the harpoon as it is set to collectable
        // Having both OnTriggerEnter2D and OnTriggerStay2D should be okay as we check the `collectable`
        // condition, which is set to false if HandlePlayerCollision() was already called
        if (Collider2D.IsTouchingLayers(playerLayer) && collectable) {
            HandlePlayerCollision();
        }
    }

    private void HandlePlayerCollision() {
        bool wasReturning = playerAbsorb;
        KillSkeweredEnemies();
        Unfreeze();
        playerAbsorb = false;
        collectable = false;
        PullTo = null;
        TaggedEnemies.Clear();

        // Tell gun to mark this spear as available
        gun.SpearCollected(this, wasReturning);
    }

    private void HandleEnemyCollision(Enemy enemy) {
        TaggedEnemies.Add(enemy);

        switch(enemy.WeightType) {
            case EnemyWeightType.Light:
                SkewerLightEnemy(enemy);
                return;
            case EnemyWeightType.Heavy when shotIsFullyCharged:
                enemy.Stun(gun.stunDuration);
                break;
        }

        DoDamage(enemy, shotDamageBonus);
        OnHitEnemy?.Invoke(transform);
    }

    private void DoDamage(Enemy enemy, float damageBonus = 0f) {
        bool isCrit = Random.Range(0f, 1f) < player.critChance;

        float damageAmount = (gun.damage + damageBonus) * player.damageMultiplier * (isCrit ? player.critMultiplier : 1);
        enemy.Hurt(damageAmount, crit: isCrit);

        player?.OnHit(damageAmount, enemy);
    }

    private void LandOnTerrain(Collider2D terrain) {
        AudioManager.Instance.PlaySFX(AudioTracks.HarpoonHit);
        Freeze();
        AttachToRigidBody(terrain.attachedRigidbody);
        KillSkeweredEnemies();
        if (CanPullToGround || (semisolidLayer & (1 << terrain.gameObject.layer)) != 0) {
            PullTo = transform;
        }
        StartCooldown();
        StartHarpoonTimer();
    }

    private void SkewerLightEnemy(Enemy enemy) {
        enemy.transform.SetParent(transform, true);
        enemy.enabled = false;

        Rigidbody2D enemyRigidbody = enemy.GetComponent<Rigidbody2D>();
        if (enemyRigidbody != null) {
            enemyRigidbody.linearVelocity = Vector2.zero;
            enemyRigidbody.angularVelocity = 0;
            enemyRigidbody.simulated = false;
        }

        foreach (UnityEngine.Collider2D collider in enemy.GetComponentsInChildren<UnityEngine.Collider2D>()) {
            collider.enabled = false;
        }
    }

    private void KillSkeweredEnemies() {
        List<Enemy> skeweredEnemies = TaggedEnemies.FindAll(enemy => enemy != null && enemy.WeightType == EnemyWeightType.Light);

        foreach (Enemy enemy in skeweredEnemies) {
            TaggedEnemies.Remove(enemy);
            enemy.transform.SetParent(null, true);
            enemy.Die();
        }
    }

    // To make the spear move, the hit object should have a rigidbody
    private void AttachToRigidBody(Rigidbody2D rb) {
        if (!rb) return;
        // HingeJoints are created during runtime as it can't be disabled
        HingeJoint2D hj = this.AddComponent<HingeJoint2D>();
        hj.connectedBody = rb;
    }

    private void HandleEnemyDeath(Enemy enemy) {
        TaggedEnemies.Remove(enemy);
    }

    // Unfreezes the spear
    private void Unfreeze() {
        if (cooldown != null) {
            StopCoroutine(cooldown);
        }


        Rigidbody2D.freezeRotation = false;
        dropped = false;

        Destroy(GetComponent<HingeJoint2D>());
    }

    // Freezes the spear and marks as collectable
    private void Freeze() {
        if (cooldown != null) {
            StopCoroutine(cooldown);
        }

        Rigidbody2D.gravityScale = 0;
        Rigidbody2D.linearVelocity = Vector2.zero;
        Rigidbody2D.freezeRotation = true;
        dropped = true;
    }

    // Begin pickup cooldown when the spear embeds in a surface.
    private void StartCooldown() {
        if (collectable) return;

        if (cooldown != null) {
            StopCoroutine(cooldown);
        }

        cooldown = DropCooldown();
        if (!gameObject.activeInHierarchy) {
            Debug.LogWarning("HarpoonSpear is inactive! StartCooldown Coroutine will not start.");
            return;
        }
        StartCoroutine(cooldown);
    }

    private IEnumerator DropCooldown() {
        yield return new WaitForSeconds(gun.harpoonSpearPickupCooldown);
        collectable = true;
    }

    private void StartHarpoonTimer() {
        if (playerAbsorb) return;

        if (absorbCooldown != null) {
            StopCoroutine(absorbCooldown);
        }

        absorbCooldown = DropHarpoonTimer();
        if (!gameObject.activeInHierarchy) {
            Debug.LogWarning("HarpoonSpear is inactive! StartHarpoonTimer Coroutine will not start.");
            return;
        }
        StartCoroutine(absorbCooldown);
    }

    private IEnumerator DropHarpoonTimer() {
        yield return new WaitForSeconds(gun.harpoonTimer);
        ReturnToPlayer();
    }
}
