using System.Collections;
using System.Collections.Generic;
using Enemies;
using Omnia.Fire;
using Players;
using UnityEngine;

[RequireComponent(typeof(FlameEmitter))]
public class Flamethrower : WeaponClass {
    [Header("Flamethrower")]
    [Tooltip("Enable to restore fuel consumption. Disabled while tuning the fire.")]
    public bool useFuel;
    [SerializeField] public float reloadTime = 1.2f;
    [SerializeField, Min(0.01f)] private float fuelPerSecond = 12;
    [SerializeField, Min(0.01f)] private float refillInterval = 0.08f;
    [SerializeField] internal GameObject barrelPosition;
    [SerializeField] internal float skillForce = 10;
    [SerializeField] private float skillLockDuration = 0.25f;
    [SerializeField] private float introDelayTime = 0.25f;
    [Header("Damage Hitbox")]
    [Tooltip("Damage dealt to every target inside the flame hitbox on each damage tick.")]
    [Min(0)] public float damagePerTick = 3.5f;
    [Tooltip("Seconds between damage ticks while a target remains inside the flame hitbox.")]
    [Min(0.01f)] public float damageTickInterval = 0.05f;
    [Tooltip("World-space height of the rectangular flame damage hitbox.")]
    [Min(0.01f)] public float damageHitboxHeight = 1.5f;
    [Tooltip("Temporary in-game overlay for aligning the flame damage hitbox.")]
    public bool showDamageHitbox = true;
    // Spread upgrades tune the width of the flame stream.
    [HideInInspector] public float blastAngle = 35;
    public FlameEmitter Emitter { get; private set; }
    private SpriteRenderer weaponSprite;
    private bool triggerHeld;
    private bool selected = true;
    private bool gravityLocked;
    private float skillTimer;
    private float burstTimer;
    private float fuelSpent;
    private float refillTimer;
    private float idleTime;
    private float damageTickTimer;
    private int defaultSpread;
    private BoxCollider2D damageHitbox;
    private FlamethrowerDamageHitbox damageHitboxTrigger;
    private SpriteRenderer damageHitboxDebug;
    private Sprite damageHitboxDebugSprite;
    private readonly HashSet<Enemy> damageTargets = new HashSet<Enemy>();
    private Vector3 barrelOffset;
    private readonly System.Random critRandom = new System.Random(1729);

    protected virtual void Awake() {
        weaponSprite = GetComponentInChildren<SpriteRenderer>();
        Emitter = GetComponent<FlameEmitter>();
        Emitter.nozzle = barrelPosition != null ? barrelPosition.transform : transform;
        Emitter.solidLayers = groundLayer;
        defaultSpread = Emitter.spread;
        if (barrelPosition != null) barrelOffset = barrelPosition.transform.localPosition;
        var hitbox = new GameObject("Flamethrower Damage Hitbox") { layer = 0 };
        hitbox.transform.SetParent(transform, false);
        damageHitbox = hitbox.AddComponent<BoxCollider2D>();
        damageHitbox.isTrigger = true;
        damageHitbox.enabled = false;
        var hitboxBody = hitbox.AddComponent<Rigidbody2D>();
        hitboxBody.bodyType = RigidbodyType2D.Kinematic;
        hitboxBody.useFullKinematicContacts = true;
        damageHitboxTrigger = hitbox.AddComponent<FlamethrowerDamageHitbox>();
        damageHitboxTrigger.Initialize(this);
        CreateDamageHitboxDebug();
    }

    public override void SetTriggerHeld(bool held) { triggerHeld = held; }
    protected override void HandleAttack() { /* Continuous input is supplied by SetTriggerHeld. */ }

    public override void SetSpriteActive(bool active) {
        selected = active;
        base.SetSpriteActive(active);
        if (!active && Emitter != null) {
            triggerHeld = false;
            burstTimer = 0;
            Emitter.IsFiring = false;
            UpdateDamageHitbox(false);
        }
    }

    protected virtual void Update() {
        if (player == null) return;
        var character = player.GetComponent<Player>();
        var body = player.GetComponent<Rigidbody2D>();
        if (gravityLocked && body != null && body.linearVelocity.y < 0) {
            gravityLocked = false;
            character.SetGravityLock(false, 3);
        }
        skillTimer = Mathf.Max(0, skillTimer - Time.deltaTime);
        if (skillTimer <= 0) {
            Vector2 facing = character.facing;
            float angle = Mathf.Atan2(facing.y, facing.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0, 0, angle);

        }
        bool flip = transform.right.x < -0.0001f;
        if (weaponSprite != null) weaponSprite.flipY = flip;
        if (barrelPosition != null) barrelPosition.transform.localPosition = new Vector3(barrelOffset.x, flip ? -barrelOffset.y : barrelOffset.y, barrelOffset.z);
        burstTimer = Mathf.Max(0, burstTimer - Time.deltaTime);
        bool firing = selected && (burstTimer > 0 || triggerHeld && (!useFuel || CurrentAmmo > 0));
        Emitter.IsFiring = firing;
        UpdateDamageHitbox(firing);
        Emitter.spread = Mathf.Max(0, Mathf.RoundToInt(defaultSpread * Mathf.Max(0, blastAngle) / 35f));
        if (!useFuel) {
            CurrentAmmo = maxAmmoCount;
            fuelSpent = refillTimer = idleTime = 0;
        } else if (firing) {
            idleTime = refillTimer = 0;
            if (triggerHeld && burstTimer <= 0) {
                fuelSpent += Time.deltaTime * fuelPerSecond;
                int consumed = Mathf.FloorToInt(fuelSpent);
                if (consumed > 0) { CurrentAmmo = Mathf.Max(0, CurrentAmmo - consumed); fuelSpent -= consumed; }
            }
        } else {
            idleTime += Time.deltaTime;
            if (idleTime >= reloadTime) {
                refillTimer += Time.deltaTime;
                while (refillTimer >= refillInterval && CurrentAmmo < maxAmmoCount) {
                    refillTimer -= refillInterval;
                    CurrentAmmo++;
                }
                if (CurrentAmmo >= maxAmmoCount) { refillTimer = 0; fuelSpent = 0; }
            }
        }
    }

    private void UpdateDamageHitbox(bool firing) {
        if (damageHitbox == null) return;
        float range = Emitter != null ? Emitter.range : 0;
        Vector2 barrel = barrelPosition != null ? barrelPosition.transform.localPosition : Vector2.zero;
        damageHitbox.transform.localPosition = barrel + Vector2.right * (range * 0.5f);
        damageHitbox.size = new Vector2(Mathf.Max(0.01f, range), damageHitboxHeight);
        if (damageHitboxDebug != null) {
            damageHitboxDebug.size = damageHitbox.size;
            damageHitboxDebug.enabled = showDamageHitbox;
            damageHitboxDebug.color = firing ? new Color(1, 0.25f, 0, 0.35f) : new Color(1, 0.25f, 0, 0.15f);
        }
        if (damageHitbox.enabled == firing) return;
        damageHitbox.enabled = firing;
        damageTargets.Clear();
        damageTickTimer = 0;
    }

    private void FixedUpdate() {
        if (damageHitbox == null || !damageHitbox.enabled || player == null) return;
        damageTickTimer += Time.fixedDeltaTime;
        if (damageTickTimer < damageTickInterval) return;
        damageTickTimer %= damageTickInterval;
        Player character = player.GetComponent<Player>();
        foreach (Enemy enemy in damageTargets) {
            if (enemy == null) continue;
            bool crit = critRandom.NextDouble() < character.critChance;
            float amount = damagePerTick * character.damageMultiplier;
            if (crit) amount *= character.critMultiplier;
            enemy.Hurt(amount, stagger: false, crit: crit);
            character.OnHit(amount, enemy);
        }
    }

    internal void TrackDamageTarget(Enemy enemy) {
        if (damageHitbox == null || !damageHitbox.enabled) return;
        if (enemy != null) damageTargets.Add(enemy);
    }

    internal void UntrackDamageTarget(Enemy enemy) {
        if (enemy != null) damageTargets.Remove(enemy);
    }

    private void CreateDamageHitboxDebug() {
        damageHitboxDebug = damageHitbox.gameObject.AddComponent<SpriteRenderer>();
        damageHitboxDebugSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.one * 0.5f, 1);
        damageHitboxDebug.sprite = damageHitboxDebugSprite;
        damageHitboxDebug.drawMode = SpriteDrawMode.Tiled;
        damageHitboxDebug.sortingLayerID = weaponSprite != null ? weaponSprite.sortingLayerID : 0;
        damageHitboxDebug.sortingOrder = weaponSprite != null ? weaponSprite.sortingOrder + 10 : 10;
    }

    public override bool UseSkill() {
        transform.rotation = Quaternion.Euler(0, 0, 270);
        skillTimer = skillLockDuration;
        burstTimer = Mathf.Max(burstTimer, 0.6f);
        var body = player.GetComponent<Rigidbody2D>();
        if (body != null) {
            body.linearVelocity = new Vector2(body.linearVelocity.x, skillForce);
            gravityLocked = true;
            player.GetComponent<Player>().SetGravityLock(true, 1);
        }
        return true;
    }

    public override void IntroSkill() {
    }

    protected virtual void OnDisable() {
        triggerHeld = false;
        burstTimer = 0;
        if (Emitter != null) Emitter.IsFiring = false;
        UpdateDamageHitbox(false);
    }

    protected virtual void OnDestroy() {
        if (damageHitboxDebugSprite != null) Destroy(damageHitboxDebugSprite);
    }
}
