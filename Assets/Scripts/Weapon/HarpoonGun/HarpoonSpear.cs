using System;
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
    private bool landedOnSemisolid;
    private bool collectable;
    private HarpoonGun gun;
    private float shotDamageBonus;
    private bool shotIsFullyCharged;
    private Player player;
    private bool playerAbsorb;
    private SpriteRenderer spearSprite;
    private LineRenderer rope;

    private readonly List<Enemy> taggedEnemies = new();

    public bool IsCollectable => collectable;
    public bool IsLanded => dropped;
    public bool IsReturning => playerAbsorb;
    internal bool CanPullTo => dropped && !playerAbsorb && (landedOnSemisolid || CanPullToGround);

    public static bool CanPullToGround;

    public static event Action<Transform> OnHitEnemy;

    public void Awake() {
        flightScene = gameObject.scene.GetPhysicsScene2D();
        terrainLayers = (groundLayer | semisolidLayer) & Physics2D.GetLayerCollisionMask(gameObject.layer);
        tipReach = (Collider2D.size.x * 0.5f + Collider2D.offset.x) * Mathf.Abs(transform.lossyScale.x);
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
        if (rope != null) rope.enabled = false;
    }

    internal void Initialize(HarpoonGun gun, Player player, Material ropeMaterial) {
        this.gun = gun;
        this.player = player;
        spearSprite = GetComponentInChildren<SpriteRenderer>(true);
        rope = gameObject.AddComponent<LineRenderer>();
        rope.sharedMaterial = ropeMaterial;
        rope.useWorldSpace = true;
        rope.positionCount = 2;
        rope.startWidth = rope.endWidth = 0.0625f;
        rope.startColor = rope.endColor = new Color32(143, 89, 51, 255);
        rope.sortingLayerID = spearSprite.sortingLayerID;
        rope.sortingOrder = spearSprite.sortingOrder - 1;
        rope.enabled = false;
    }

    internal void Fire(Vector2 launchVelocity, float gravityScale, float damageBonus, bool isFullyCharged) {
        AudioManager.Instance.PlaySFX(AudioTracks.HarpoonLaunch);
        shotDamageBonus = damageBonus;
        shotIsFullyCharged = isFullyCharged;

        gameObject.SetActive(true);

        transform.SetPositionAndRotation(gun.transform.position, gun.transform.rotation);

        Rigidbody2D.gravityScale = gravityScale;
        Rigidbody2D.linearVelocity = launchVelocity;
        // A shot activated during FixedUpdate may enter physics before its own first FixedUpdate.
        if (Time.inFixedTimeStep) SweepTerrain(gun.transform.position);
    }

    private void FixedUpdate() {
        if (!dropped && !playerAbsorb) SweepTerrain(Rigidbody2D.position);
    }

    private void SweepTerrain(Vector2 position) {
        float step = Time.fixedDeltaTime;
        Vector2 velocity = Rigidbody2D.linearVelocity + Physics2D.gravity * (Rigidbody2D.gravityScale * step);
        velocity /= 1f + Rigidbody2D.linearDamping * step;
        velocity = Vector2.ClampMagnitude(velocity, Physics2D.maxTranslationSpeed);
        Vector2 direction = velocity.normalized;
        if (direction == Vector2.zero) return;

        Rigidbody2D.rotation = Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg;
        // Include the tip so a fast shot embeds at the surface before it crosses it.
        float travel = velocity.magnitude * step;
        RaycastHit2D hit = flightScene.Raycast(position, direction, travel + tipReach, terrainLayers);
        if (!hit) return;

        Rigidbody2D.position = position + direction * Mathf.Max(0f, hit.distance - tipReach);
        LandOnTerrain(hit.collider);
    }

    public void PullEnemy() {
        if (taggedEnemies.Count == 0) {
            return;
        }

        Vector2 difference = (player.Center - transform.position).normalized;
        foreach (var enemy in taggedEnemies.ToArray()) {
            enemy.GetComponent<Rigidbody2D>().AddForce(difference * gun.pullPower);
            DoDamage(enemy);
        }
        AudioManager.Instance.PlaySFX(AudioTracks.HarpoonRetract);
    }

    public void ReturnToPlayer() {
        if (playerAbsorb) return;

        collectable = true;
        playerAbsorb = true;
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
        Bounds bounds = spearSprite.localBounds;
        Vector3 tail = bounds.center;
        tail.x = bounds.min.x;
        rope.SetPosition(0, gun.RopeOrigin);
        rope.SetPosition(1, spearSprite.transform.TransformPoint(tail));
        rope.enabled = true;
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
        Destroy(GetComponent<HingeJoint2D>());
        Rigidbody2D.freezeRotation = false;
        dropped = false;
        playerAbsorb = false;
        collectable = false;
        taggedEnemies.Clear();

        gun.SpearCollected(wasReturning);
    }

    private void HandleEnemyCollision(Enemy enemy) {
        taggedEnemies.Add(enemy);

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
        Rigidbody2D.gravityScale = 0;
        Rigidbody2D.linearVelocity = Vector2.zero;
        Rigidbody2D.freezeRotation = true;
        dropped = true;
        landedOnSemisolid = (semisolidLayer & (1 << terrain.gameObject.layer)) != 0;

        AttachToRigidBody(terrain.attachedRigidbody);
        KillSkeweredEnemies();
        StartCoroutine(DropCooldown());
        StartCoroutine(DropHarpoonTimer());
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
        List<Enemy> skeweredEnemies = taggedEnemies.FindAll(enemy => enemy != null && enemy.WeightType == EnemyWeightType.Light);

        foreach (Enemy enemy in skeweredEnemies) {
            taggedEnemies.Remove(enemy);
            enemy.transform.SetParent(null, true);
            enemy.Die();
        }
    }

    // To make the spear move, the hit object should have a rigidbody
    private void AttachToRigidBody(Rigidbody2D rb) {
        if (!rb) return;
        // HingeJoints are created during runtime as it can't be disabled
        HingeJoint2D hj = gameObject.AddComponent<HingeJoint2D>();
        hj.connectedBody = rb;
    }

    private void HandleEnemyDeath(Enemy enemy) {
        taggedEnemies.Remove(enemy);
    }

    private IEnumerator DropCooldown() {
        yield return new WaitForSeconds(gun.harpoonSpearPickupCooldown);
        collectable = true;
    }

    private IEnumerator DropHarpoonTimer() {
        yield return new WaitForSeconds(gun.harpoonTimer);
        ReturnToPlayer();
    }
}
