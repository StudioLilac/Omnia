using TMPro;
using UnityEngine;

public class HarpoonGun : WeaponClass
{
    [Header("HarpoonGun Stats")]
    [SerializeField] public float harpoonSpearGravityScale;
    [SerializeField] public float harpoonSpearPickupCooldown; // seconds
    [SerializeField] public float collectionRadius;
    [SerializeField] public float harpoonTimer; // seconds
    [SerializeField] public float spearReturnSpeed;
    [SerializeField] public float pullPower;
    [SerializeField] public float stunDuration;
    [SerializeField] private float chargeDuration;
    [SerializeField] private float indicatorFadeDuration;
    [SerializeField] private float indicatorHeightAboveCenter;
    [SerializeField] private AnimationCurve launchSpeedByCharge;
    [SerializeField] private AnimationCurve damageBonusByCharge;
    [SerializeField] private Vector2 steamEmissionRange;
    [SerializeField] private Vector2 steamSizeRange;

    [Header("HarpoonGun References")]
    public GameObject harpoonSpearPrefab;

    private enum ChargeState { Idle, Retracted, Charging, Released }

    private HarpoonSpear harpoonSpear;
    private ChargeState chargeState;
    private float chargeSeconds;

    [SerializeField] internal GameObject muzzleFlash;
    [SerializeField] internal GameObject barrelPosition;
    [SerializeField] private ParticleSystem chargeSteam;
    [SerializeField] private TextMeshPro fullChargeIndicator;

    private float ChargeProgress => Mathf.Clamp01(chargeSeconds / chargeDuration);

    override public void Start()
    {
        harpoonSpear = Instantiate(harpoonSpearPrefab, transform.position, transform.rotation)
            .GetComponent<HarpoonSpear>();
        harpoonSpear.gameObject.SetActive(false);
        base.Start();
    }

    internal override void UpdateAttackInput(bool pressed, bool held, bool isRolling)
    {
        if (chargeState == ChargeState.Retracted) {
            chargeState = held ? ChargeState.Charging : ChargeState.Idle;
        } else if (chargeState == ChargeState.Charging) {
            AdvanceCharge();
            if (!held) chargeState = ChargeState.Released;
        }

        if (isRolling) return;

        if (pressed && chargeState == ChargeState.Idle) {
            if (harpoonSpear.gameObject.activeSelf) {
                Attack();
            } else if (CurrentAmmo > 0) {
                chargeState = held ? ChargeState.Charging : ChargeState.Released;
            }
        }

        if (chargeState == ChargeState.Released) {
            Attack();
            StopCharging();
        }
    }

    private void AdvanceCharge()
    {
        if (chargeSeconds >= chargeDuration) return;

        chargeSeconds += Time.fixedDeltaTime;
        if (chargeSeconds < chargeDuration && !Mathf.Approximately(chargeSeconds, chargeDuration)) return;

        chargeSeconds = chargeDuration;
        fullChargeIndicator.alpha = 1f;
        fullChargeIndicator.gameObject.SetActive(true);
    }

    internal override void CancelAttackInput()
    {
        StopCharging();
        if (fullChargeIndicator != null) fullChargeIndicator.gameObject.SetActive(false);
    }

    private void OnDisable() => CancelAttackInput();

    private void StopCharging()
    {
        chargeState = ChargeState.Idle;
        chargeSeconds = 0;
        StopChargeSteam();
    }

    protected override void HandleAttack()
    {
        if (harpoonSpear.gameObject.activeSelf) {
            if (harpoonSpear.IsLanded && !harpoonSpear.IsReturning) {
                harpoonSpear.ReturnToPlayer();
                AudioManager.Instance.PlaySFX(AudioTracks.HarpoonRetract);
            }
            return;
        }

        if (CurrentAmmo <= 0) return;

        float chargeProgress = ChargeProgress;
        bool isFullyCharged = chargeProgress >= 1f;

        float launchSpeed = launchSpeedByCharge.Evaluate(chargeProgress);
        float damageBonus = damageBonusByCharge.Evaluate(chargeProgress);
        HandleWeaponRotation();
        harpoonSpear.Fire(this, launchSpeed, damageBonus, isFullyCharged);
        CurrentAmmo--;
        Instantiate(muzzleFlash, barrelPosition.transform.position, transform.rotation);
    }

    public override bool UseSkill()
    {
        if (!harpoonSpear.gameObject.activeSelf || harpoonSpear.IsReturning) return false;
        Transform target = harpoonSpear.PullTo ??
            (harpoonSpear.IsLanded ? harpoonSpear.transform : null);

        if (target == null) return false;
        playerComponent.UsePull(target);

        AudioManager.Instance.PlaySFX(AudioTracks.HarpoonRetract);
        return true;
    }

    public override void IntroSkill()
    {
        // Pull all enemies
        if (harpoonSpear.gameObject.activeSelf) {
            harpoonSpear.ReturnToPlayer();
            harpoonSpear.PullEnemy();
        }
    }

    void Update()
    {
        HandleWeaponRotation();

        if (harpoonSpear.gameObject.activeSelf && harpoonSpear.IsCollectable &&
                Vector2.Distance(playerComponent.Center, harpoonSpear.transform.position) <= collectionRadius)
        {
            harpoonSpear.ReturnToPlayer();
        }
    }

    private void LateUpdate()
    {
        if (chargeState == ChargeState.Charging && !playerComponent.IsRolling()) {
            UpdateChargeSteam(ChargeProgress);
        } else {
            StopChargeSteam();
        }

        if (!fullChargeIndicator.gameObject.activeSelf) return;

        Vector3 position = playerComponent.Center + Vector3.up * indicatorHeightAboveCenter;
        fullChargeIndicator.transform.SetPositionAndRotation(position, Quaternion.identity);
        fullChargeIndicator.alpha = Mathf.MoveTowards(fullChargeIndicator.alpha, 0f, Time.deltaTime / indicatorFadeDuration);
        if (fullChargeIndicator.alpha <= 0f) fullChargeIndicator.gameObject.SetActive(false);
    }

    private void UpdateChargeSteam(float chargeProgress)
    {
        Transform emitter = chargeSteam.transform;
        Vector3 offset = emitter.localPosition;
        offset.y = transform.right.x < 0f ? -Mathf.Abs(offset.y) : Mathf.Abs(offset.y);
        emitter.localPosition = offset;
        emitter.rotation = Quaternion.identity;

        var emission = chargeSteam.emission;
        emission.rateOverTime = Mathf.Lerp(steamEmissionRange.x, steamEmissionRange.y, chargeProgress);
        float size = Mathf.Lerp(steamSizeRange.x, steamSizeRange.y, chargeProgress);
        var main = chargeSteam.main;
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.65f, size);
        if (!chargeSteam.isPlaying) chargeSteam.Play(false);
    }

    private void StopChargeSteam()
    {
        if (chargeSteam != null && chargeSteam.isPlaying)
            chargeSteam.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    public void SpearCollected(HarpoonSpear spear, bool wasReturning) {
        if (spear != harpoonSpear) return;

        harpoonSpear.gameObject.SetActive(false);
        CurrentAmmo++;
        if (wasReturning && playerComponent.weapons[playerComponent.selectedWeapon] == this)
            chargeState = ChargeState.Retracted;
    }

    private void HandleWeaponRotation() {
        Vector2 facing = playerComponent.facing;

        float angle = Mathf.Atan2(facing.y, facing.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(new Vector3(0, 0, angle));

        SpriteRenderer[] children = GetComponentsInChildren<SpriteRenderer>();
        bool shouldFlip = angle > 90 || angle < -90;
        foreach (SpriteRenderer sr in children)
        {
            sr.flipY = shouldFlip;
        }
    }
}
