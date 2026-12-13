using UnityEngine;

public class HarpoonGun : WeaponClass
{
    [Header("HarpoonGun Stats")]
    [SerializeField] public float harpoonSpearGravityScale;
    [SerializeField] public float harpoonSpearPickupCooldown; // seconds
    [SerializeField] public float collectionRadius;
    [SerializeField] public float harpoonTimer; // seconds
    [SerializeField] public float spearReturnSpeed;
    [SerializeField] public float stunDuration;

    [Header("Charge")]
    [SerializeField] private float minimumChargeDuration;
    [SerializeField] private float chargeDuration;
    [SerializeField] private float minLaunchSpeed;
    [SerializeField] private float maxLaunchSpeed;
    [SerializeField] private float fullChargeDamageBonus;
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
    private static readonly int GaugeNeedleColor = Shader.PropertyToID("_NeedleColor");

    private HarpoonSpear harpoonSpear;
    private ChargeState chargeState;
    private double chargeStartedAt;
    private float releasedChargeProgress;
    private SpriteRenderer gunSprite;
    private Quaternion gunRestRotation;
    private MaterialPropertyBlock gaugeProperties;

    private float ChargeSeconds => (float)(Time.timeAsDouble - chargeStartedAt);
    private float FullChargeDuration => Mathf.Max(chargeDuration, minimumChargeDuration);
    private bool IsSelected => playerComponent.weapons[playerComponent.selectedWeapon] == this;

    internal Vector3 RopeOrigin {
        get {
            if (playerComponent.IsRolling()) return playerComponent.hitbox.bounds.center;
            return IsSelected ? barrelPosition.transform.position : transform.position;
        }
    }

    private void Awake()
    {
        gunSprite = gunGraphics.GetComponent<SpriteRenderer>();
        gunRestRotation = gunGraphics.localRotation;
    }

    override public void Start()
    {
        harpoonSpear = Instantiate(harpoonSpearPrefab, transform.position, transform.rotation)
            .GetComponent<HarpoonSpear>();
        harpoonSpear.gameObject.SetActive(false);
        base.Start();
        harpoonSpear.Initialize(this, playerComponent, ropeMaterial);
    }

    internal override void UpdateAttackInput(bool pressed, bool held, bool isRolling)
    {
        switch (chargeState) {
            case ChargeState.Retracted:
                if (held) BeginCharging();
                else chargeState = ChargeState.Idle;
                return;

            case ChargeState.Charging:
                if (held) return;
                HideChargePreview();

                float seconds = ChargeSeconds;
                if (!CanReleaseCharge(seconds)) {
                    chargeState = ChargeState.Idle;
                    return;
                }
                releasedChargeProgress = GetChargeProgress(seconds);
                chargeState = ChargeState.Released;
                break;

            case ChargeState.Idle:
                if (!pressed || isRolling) return;
                if (harpoonSpear.gameObject.activeSelf) Attack();
                else if (held && CurrentAmmo > 0) BeginCharging();
                return;
        }

        if (isRolling) return;
        Attack();
        chargeState = ChargeState.Idle;
    }

    private void BeginCharging()
    {
        chargeStartedAt = Time.timeAsDouble;
        chargeState = ChargeState.Charging;
        if (pressureGauge != null) pressureGauge.gameObject.SetActive(true);
    }

    private float GetChargeProgress(float chargeSeconds)
    {
        float duration = FullChargeDuration;
        return chargeSeconds >= duration || Mathf.Approximately(chargeSeconds, duration) ? 1f : chargeSeconds / duration;
    }

    private bool CanReleaseCharge(float chargeSeconds) =>
        chargeSeconds >= minimumChargeDuration || Mathf.Approximately(chargeSeconds, minimumChargeDuration);

    private Color GetNeedleColor(float chargeSeconds, float chargeProgress)
    {
        if (!CanReleaseCharge(chargeSeconds)) return Color.green;
        if (chargeProgress >= 1f) return Color.red;

        float strongShotTime = Mathf.Lerp(minimumChargeDuration, FullChargeDuration, 0.5f);
        return chargeSeconds < strongShotTime ? Color.yellow : new Color(1f, 0.5f, 0f);
    }

    internal override void CancelAttackInput()
    {
        if (chargeState == ChargeState.Charging) HideChargePreview();
        chargeState = ChargeState.Idle;
    }

    private void OnDisable() => CancelAttackInput();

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

        SetWeaponRotation(playerComponent.facing);
        Transform barrel = barrelPosition.transform;
        Vector2 direction = barrel.right;
        float speed = Mathf.Lerp(minLaunchSpeed, maxLaunchSpeed, releasedChargeProgress);
        float damageBonus = releasedChargeProgress * releasedChargeProgress * fullChargeDamageBonus;
        harpoonSpear.Fire(direction * speed, GetFlightGravityScale(direction), damageBonus, releasedChargeProgress >= 1f);
        CurrentAmmo--;
        Instantiate(muzzleFlash, barrel.position, barrel.rotation);
    }

    public override bool UseSkill()
    {
        if (!harpoonSpear.gameObject.activeSelf || !harpoonSpear.CanPullTo) return false;
        playerComponent.UsePull(harpoonSpear.transform);

        AudioManager.Instance.PlaySFX(AudioTracks.HarpoonRetract);
        return true;
    }

    public override void IntroSkill()
    {
        if (harpoonSpear.gameObject.activeSelf) {
            harpoonSpear.ReturnToPlayer();
        }
    }

    void Update()
    {
        SetWeaponRotation(playerComponent.facing);

        if (harpoonSpear.gameObject.activeSelf && harpoonSpear.IsCollectable &&
                Vector2.Distance(playerComponent.Center, harpoonSpear.transform.position) <= collectionRadius)
        {
            harpoonSpear.ReturnToPlayer();
        }
    }

    private void LateUpdate()
    {
        if (chargeState != ChargeState.Charging) return;

        float seconds = ChargeSeconds;
        float chargeProgress = GetChargeProgress(seconds);
        float phase = Mathf.Max(0f, seconds - FullChargeDuration) * fullChargeShakeFrequency * (2f * Mathf.PI);
        gunGraphics.localRotation = gunRestRotation * Quaternion.Euler(0f, 0f, Mathf.Sin(phase) * fullChargeShakeAngle);
        if (pressureGauge == null) return;

        Vector3 gaugePosition = playerComponent.Center + Vector3.up * gaugeHeightAboveCenter;
        pressureGauge.transform.SetPositionAndRotation(gaugePosition, Quaternion.identity);
        gaugeProperties ??= new MaterialPropertyBlock();
        gaugeProperties.SetFloat(GaugeCharge, chargeProgress + Mathf.Sin(phase * 0.5f) * gaugePressureBounce);
        gaugeProperties.SetColor(GaugeNeedleColor, GetNeedleColor(seconds, chargeProgress));
        pressureGauge.SetPropertyBlock(gaugeProperties);
    }

    private float GetFlightGravityScale(Vector2 direction)
    {
        float angleFromDown = Vector2.Angle(direction, Vector2.down);
        float blend = Mathf.InverseLerp(noGravityAngleFromDown, fullGravityAngleFromDown, angleFromDown);
        return Mathf.SmoothStep(0f, harpoonSpearGravityScale, blend);
    }

    internal void SpearCollected(bool wasReturning) {
        harpoonSpear.gameObject.SetActive(false);
        CurrentAmmo++;
        if (wasReturning && IsSelected) chargeState = ChargeState.Retracted;
    }

    internal void AimAtRopeWhilePulling(Vector3 ropeEnd) {
        if (!IsSelected || !playerComponent.IsPulling()) return;

        Vector2 towardRope = ropeEnd - transform.position;
        if (towardRope != Vector2.zero) SetWeaponRotation(towardRope);
    }

    private void SetWeaponRotation(Vector2 facing) {
        float angle = Mathf.Atan2(facing.y, facing.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);
        gunSprite.flipY = angle > 90 || angle < -90;
    }

    // For testing only. Game code must not call this.
    internal HarpoonSpear GetHarpoonSpearForTesting() => harpoonSpear;
}
