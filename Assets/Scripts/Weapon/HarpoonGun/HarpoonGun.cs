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

    [Header("Charge")]
    [SerializeField] private float minimumChargeDuration;
    [SerializeField] private float chargeDuration;
    [SerializeField] private float minLaunchSpeed;
    [SerializeField] private float maxLaunchSpeed;
    [SerializeField] private AnimationCurve damageBonusByCharge;
    [SerializeField] private float gaugeHeightAboveCenter;

    [Header("Full Charge Feedback")]
    [SerializeField] private float fullChargeShakeFrequency;
    [SerializeField] private float fullChargeShakeAngle;
    [SerializeField] private float gaugePressureBounce;

    [Header("Flight")]
    [SerializeField] private float noGravityAngleFromDown;
    [SerializeField] private float fullGravityAngleFromDown;

    [Header("HarpoonGun References")]
    public GameObject harpoonSpearPrefab;
    [SerializeField] internal GameObject muzzleFlash;
    [SerializeField] internal GameObject barrelPosition;
    [SerializeField] private Transform gunGraphics;
    [SerializeField] private Material ropeMaterial;
    [SerializeField] private SpriteRenderer pressureGauge;

    private enum ChargeState { Idle, Retracted, Charging, Released }

    private static readonly int GaugeCharge = Shader.PropertyToID("_Charge");

    private HarpoonSpear harpoonSpear;
    private ChargeState chargeState;
    private double chargeStartedAt;
    private float releasedChargeProgress;
    private bool fullChargeShakeStarted;
    private double shakeStartedAt;
    private Quaternion gunRestRotation;
    private MaterialPropertyBlock gaugeProperties;

    private float ChargeSeconds => (float)(Time.timeAsDouble - chargeStartedAt);

    internal Vector3 RopeOrigin => playerComponent.weapons[playerComponent.selectedWeapon] == this
        ? barrelPosition.transform.position : transform.position;

    private void Awake()
    {
        gunRestRotation = gunGraphics.localRotation;
    }

    override public void Start()
    {
        harpoonSpear = Instantiate(harpoonSpearPrefab, transform.position, transform.rotation)
            .GetComponent<HarpoonSpear>();
        harpoonSpear.gameObject.SetActive(false);
        harpoonSpear.InitializeRope(ropeMaterial);
        base.Start();
    }

    internal override void UpdateAttackInput(bool pressed, bool held, bool isRolling)
    {
        if (chargeState == ChargeState.Retracted) {
            if (held) BeginCharging();
            else chargeState = ChargeState.Idle;
        } else if (chargeState == ChargeState.Charging && !held) {
            float chargeSeconds = ChargeSeconds;
            if (chargeSeconds >= minimumChargeDuration || Mathf.Approximately(chargeSeconds, minimumChargeDuration)) {
                releasedChargeProgress = GetChargeProgress(chargeSeconds);
                chargeState = ChargeState.Released;
                HideChargePreview();
            } else {
                StopCharging();
            }
        }

        if (isRolling) return;

        if (pressed && chargeState == ChargeState.Idle) {
            if (harpoonSpear.gameObject.activeSelf) {
                Attack();
            } else if (held && CurrentAmmo > 0) {
                BeginCharging();
            }
        }

        if (chargeState == ChargeState.Released) {
            Attack();
            StopCharging();
        }
    }

    private void BeginCharging()
    {
        chargeStartedAt = Time.timeAsDouble;
        chargeState = ChargeState.Charging;
        if (pressureGauge != null) pressureGauge.gameObject.SetActive(true);
    }

    private float GetChargeProgress(float chargeSeconds)
    {
        float duration = Mathf.Max(chargeDuration, minimumChargeDuration);
        return chargeSeconds >= duration || Mathf.Approximately(chargeSeconds, duration)
            ? 1f : Mathf.Clamp01(chargeSeconds / duration);
    }

    internal override void CancelAttackInput() => StopCharging();

    private void OnDisable() => CancelAttackInput();

    private void StopCharging()
    {
        chargeState = ChargeState.Idle;
        fullChargeShakeStarted = false;
        HideChargePreview();
    }

    private void HideChargePreview()
    {
        if (pressureGauge != null) pressureGauge.gameObject.SetActive(false);
        if (gunGraphics != null) gunGraphics.localRotation = gunRestRotation;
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

        if (CurrentAmmo <= 0 || chargeState != ChargeState.Released) return;

        float chargeProgress = releasedChargeProgress;
        bool isFullyCharged = chargeProgress >= 1f;

        float damageBonus = damageBonusByCharge.Evaluate(chargeProgress);
        HandleWeaponRotation();
        Transform barrel = barrelPosition.transform;
        Vector2 direction = barrel.right;
        harpoonSpear.Fire(this, direction * GetLaunchSpeed(chargeProgress), GetFlightGravityScale(direction),
            damageBonus, isFullyCharged);
        CurrentAmmo--;
        Instantiate(muzzleFlash, barrel.position, barrel.rotation);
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
        if (chargeState != ChargeState.Charging) return;

        float chargeProgress = GetChargeProgress(ChargeSeconds);
        float pressureBounce = chargeProgress >= 1f ? UpdateFullChargeFeedback() : 0f;
        if (pressureGauge == null) return;

        Vector3 gaugePosition = playerComponent.Center + Vector3.up * gaugeHeightAboveCenter;
        pressureGauge.transform.SetPositionAndRotation(gaugePosition, Quaternion.identity);
        gaugeProperties ??= new MaterialPropertyBlock();
        gaugeProperties.SetFloat(GaugeCharge, chargeProgress + pressureBounce);
        pressureGauge.SetPropertyBlock(gaugeProperties);
    }

    private float GetLaunchSpeed(float chargeProgress) => Mathf.Lerp(minLaunchSpeed, maxLaunchSpeed, chargeProgress);

    private float GetFlightGravityScale(Vector2 direction)
    {
        float angleFromDown = Vector2.Angle(direction, Vector2.down);
        if (angleFromDown <= noGravityAngleFromDown || Mathf.Approximately(angleFromDown, noGravityAngleFromDown)) return 0f;
        if (angleFromDown >= fullGravityAngleFromDown) return harpoonSpearGravityScale;
        float blend = Mathf.InverseLerp(noGravityAngleFromDown, fullGravityAngleFromDown, angleFromDown);
        return Mathf.SmoothStep(0f, harpoonSpearGravityScale, blend);
    }

    private float UpdateFullChargeFeedback()
    {
        if (!fullChargeShakeStarted) {
            fullChargeShakeStarted = true;
            shakeStartedAt = Time.timeAsDouble;
        }

        double cycles = (Time.timeAsDouble - shakeStartedAt) * fullChargeShakeFrequency % 2.0;
        float gunPhase = (float)cycles * (2f * Mathf.PI);
        float gunAngle = Mathf.Sin(gunPhase) * fullChargeShakeAngle;
        gunGraphics.localRotation = gunRestRotation * Quaternion.Euler(0f, 0f, gunAngle);

        float needlePhase = gunPhase * 0.5f;
        return Mathf.Sin(needlePhase) * gaugePressureBounce;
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
        SpriteRenderer[] children = gunGraphics.GetComponentsInChildren<SpriteRenderer>();
        bool shouldFlip = angle > 90 || angle < -90;
        foreach (SpriteRenderer sr in children)
        {
            sr.flipY = shouldFlip;
        }
    }
}
