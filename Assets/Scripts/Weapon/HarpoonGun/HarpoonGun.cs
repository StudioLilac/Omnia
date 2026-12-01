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

    [Header("Charge")]
    [SerializeField] private float minimumChargeDuration;
    [SerializeField] private float chargeDuration = 1f;
    [SerializeField] private float minLaunchSpeed = 5f;
    [SerializeField] private float maxLaunchSpeed = 40f;
    [SerializeField] private AnimationCurve damageBonusByCharge;

    [Header("Full Charge Feedback")]
    [SerializeField] private float fullChargeShakeFrequency;
    [SerializeField] private float fullChargeShakeAngle;
    [SerializeField] private float indicatorFadeDuration;
    [SerializeField] private float indicatorHeightAboveCenter;

    [Header("Trajectory")]
    [SerializeField, Min(1)] private int maxTrajectorySteps;
    [SerializeField] private float noGravityAngleFromDown;
    [SerializeField] private float fullGravityAngleFromDown;

    [Header("HarpoonGun References")]
    public GameObject harpoonSpearPrefab;
    [SerializeField] internal GameObject muzzleFlash;
    [SerializeField] internal GameObject barrelPosition;
    [SerializeField] private Transform gunGraphics;
    [SerializeField] private LineRenderer trajectoryLine;
    [SerializeField] private TextMeshPro fullChargeIndicator;

    private enum ChargeState { Idle, Retracted, Charging, Released }

    private HarpoonSpear harpoonSpear;
    private ChargeState chargeState;
    private double chargeStartedAt;
    private float releasedChargeProgress;
    private bool showedFullCharge;
    private double shakeStartedAt;
    private Quaternion gunRestRotation;
    private Vector3[] trajectoryPoints;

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
        harpoonSpear.InitializeRope(trajectoryLine.sharedMaterial);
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
    }

    private float GetChargeProgress(float chargeSeconds)
    {
        float duration = Mathf.Max(chargeDuration, minimumChargeDuration);
        return chargeSeconds >= duration || Mathf.Approximately(chargeSeconds, duration)
            ? 1f : Mathf.Clamp01(chargeSeconds / duration);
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
        showedFullCharge = false;
        HideChargePreview();
    }

    private void HideChargePreview()
    {
        if (trajectoryLine != null) trajectoryLine.enabled = false;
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
        if (chargeState == ChargeState.Charging) {
            float chargeProgress = GetChargeProgress(ChargeSeconds);
            if (chargeProgress >= 1f) UpdateFullChargeFeedback();
            if (playerComponent.IsRolling()) trajectoryLine.enabled = false;
            else UpdateTrajectoryLine(chargeProgress);
        }

        if (!fullChargeIndicator.gameObject.activeSelf) return;
        Vector3 position = playerComponent.Center + Vector3.up * indicatorHeightAboveCenter;
        fullChargeIndicator.transform.SetPositionAndRotation(position, Quaternion.identity);
        fullChargeIndicator.alpha = Mathf.MoveTowards(fullChargeIndicator.alpha, 0f, Time.deltaTime / indicatorFadeDuration);
        if (fullChargeIndicator.alpha <= 0f) fullChargeIndicator.gameObject.SetActive(false);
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

    private void UpdateTrajectoryLine(float chargeProgress)
    {
        int steps = Mathf.Max(1, maxTrajectorySteps);
        if (trajectoryPoints == null || trajectoryPoints.Length != steps + 1)
            trajectoryPoints = new Vector3[steps + 1];

        float step = Time.fixedDeltaTime;
        Transform barrel = barrelPosition.transform;
        Vector3 barrelTip = barrel.position;
        Vector3 forward = barrel.right;
        float gravityScale = GetFlightGravityScale(forward);
        Vector3 origin = transform.position;
        if (gravityScale == 0f) {
            RaycastHit2D straightHit = harpoonSpear.CastTerrain(origin, forward, Mathf.Infinity);
            float distance = straightHit ? straightHit.distance : steps * step * maxLaunchSpeed;
            float muzzleDistance = Vector3.Dot(barrelTip - origin, forward);
            trajectoryPoints[0] = barrelTip;
            trajectoryPoints[1] = origin + forward * distance;
            ShowTrajectory(distance > muzzleDistance ? 2 : 0);
            return;
        }

        Vector2 velocity = (Vector2)forward * GetLaunchSpeed(chargeProgress);
        Vector2 position = origin;
        trajectoryPoints[0] = origin;
        int pointCount = 1;
        float stepFraction = 1f;
        RaycastHit2D hit = default;

        // Bound the work when the trajectory leaves the level without hitting anything.
        for (int i = 0; i < steps; i++) {
            hit = harpoonSpear.TraceFlightStep(ref position, ref velocity, gravityScale, step, out stepFraction);
            trajectoryPoints[pointCount++] = new Vector3(position.x, position.y, origin.z);
            if (hit) break;
        }

        Vector2 contact = hit ? hit.point : position;
        Vector3 endpoint = new Vector3(contact.x, contact.y, origin.z);
        ShowTrajectory(FitTrajectoryToBarrel(pointCount, barrelTip, forward, endpoint, stepFraction));
    }

    private void ShowTrajectory(int pointCount)
    {
        trajectoryLine.positionCount = pointCount;
        trajectoryLine.enabled = pointCount > 1;
        if (trajectoryLine.enabled) trajectoryLine.SetPositions(trajectoryPoints);
    }

    private int FitTrajectoryToBarrel(int pointCount, Vector3 barrelTip, Vector3 forward, Vector3 contact, float finalStepFraction)
    {
        int last = pointCount - 1;
        int firstVisible = 1;
        while (firstVisible < last && Vector3.Dot(trajectoryPoints[firstVisible] - barrelTip, forward) <= 0f) {
            firstVisible++;
        }
        // An impact inside the gun leaves no visible arc beyond the barrel.
        if (firstVisible == last && Vector3.Dot(contact - barrelTip, forward) <= 0f) return 0;

        Vector3 before = trajectoryPoints[firstVisible - 1];
        Vector3 after = trajectoryPoints[firstVisible];
        float forwardSpan = Vector3.Dot(after - before, forward);
        float fraction = forwardSpan > 0f ? Mathf.Clamp01(Vector3.Dot(barrelTip - before, forward) / forwardSpan) : 0f;
        float startStep = firstVisible - 1 + fraction;
        float endStep = last - 1 + finalStepFraction;
        Vector3 startOffset = barrelTip - Vector3.Lerp(before, after, fraction);
        Vector3 endOffset = contact - trajectoryPoints[last];

        // Distribute the endpoint offsets over flight time, so there is no seam in the curve.
        int visibleCount = 1;
        for (int i = firstVisible; i < last && i < endStep; i++) {
            float progress = (i - startStep) / (endStep - startStep);
            trajectoryPoints[visibleCount++] = trajectoryPoints[i] + Vector3.Lerp(startOffset, endOffset, progress);
        }

        trajectoryPoints[0] = barrelTip;
        trajectoryPoints[visibleCount++] = contact;
        return visibleCount;
    }

    private void UpdateFullChargeFeedback()
    {
        if (!showedFullCharge) {
            showedFullCharge = true;
            shakeStartedAt = Time.timeAsDouble;
            fullChargeIndicator.alpha = 1f;
            fullChargeIndicator.gameObject.SetActive(true);
        }

        double phase = (Time.timeAsDouble - shakeStartedAt) * fullChargeShakeFrequency % 1.0;
        float angle = Mathf.Sin((float)phase * (2f * Mathf.PI)) * fullChargeShakeAngle;
        gunGraphics.localRotation = gunRestRotation * Quaternion.Euler(0f, 0f, angle);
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
