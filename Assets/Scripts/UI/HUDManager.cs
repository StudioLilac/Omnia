using System.Collections;
using Players;
using UnityEngine;
using UnityEngine.UI;

namespace UI {
    public class HUDManager: MonoBehaviour {
        private Player _p;
        private Player player {
            get {
                if (!_p) {
                    FindPlayer();
                }
                return _p;
            }
        }

        [SerializeField] private Slider healthSlider;
        [SerializeField] private Slider healthTrailSlider;
        [SerializeField] private float healthTrailDelay = 0.3f;
        [SerializeField] private float healthTrailDrainSpeed = 0.9f;

        private float healthTrailTimer;

        [SerializeField] private Slider skillCooldownSlider;

        [SerializeField] private Transform ammoContainer;
        [SerializeField] private GameObject ammoPrefab;
        [SerializeField] private GameObject emptyAmmoPrefab;

        [SerializeField] private Sprite harpoonGunSprite;
        [SerializeField] private Sprite shotgunSprite;
        [SerializeField] private Image weaponRenderer;

        [SerializeField] private Slider flowSlider;
        [SerializeField] private StatusEffectIcons statusEffectIcons;

        private Coroutine lowHealthCoroutine;
        private Coroutine flowAnimationCoroutine;

        protected void Awake() {
            FindPlayer();
        }

        private void OnEnable() {
            Player.OnFlowChanged += UpdateFlow;
            Player.OnHealthChanged += UpdateHealth;
            Player.OnWeaponChanged += SetWeaponSprites;
            WeaponClass.OnAmmoChanged += UpdateAmmo;
            Player.OnSkillCooldownUpdated += UpdateSkillCooldown;
            _p.StatusEffectsChanged += OnStatusEffectsChanged;
            OnStatusEffectsChanged();
        }

        private void OnDisable() {
            Player.OnFlowChanged -= UpdateFlow;
            Player.OnHealthChanged -= UpdateHealth;
            Player.OnWeaponChanged -= SetWeaponSprites;
            WeaponClass.OnAmmoChanged -= UpdateAmmo;
            Player.OnSkillCooldownUpdated -= UpdateSkillCooldown;
            if (_p) {
                _p.StatusEffectsChanged -= OnStatusEffectsChanged;
            }
        }

        private void Update() {
            DrainHealthTrail();
        }

        private void UpdateHealth(int currentHealth) {
            if (currentHealth < healthSlider.value) healthTrailTimer = healthTrailDelay;

            healthSlider.maxValue = player.maximumHealth;
            healthTrailSlider.maxValue = player.maximumHealth;
            healthSlider.value = currentHealth;

            if (currentHealth > healthTrailSlider.value) healthTrailSlider.value = currentHealth;
        }

        private void DrainHealthTrail() {
            if (healthTrailSlider.value <= healthSlider.value) return;

            if (healthTrailTimer > 0) {
                healthTrailTimer -= Time.deltaTime;
                return;
            }

            float drainPerSecond = healthTrailDrainSpeed * healthTrailSlider.maxValue;
            healthTrailSlider.value = Mathf.MoveTowards(healthTrailSlider.value, healthSlider.value, drainPerSecond * Time.deltaTime);
        }

        private void UpdateFlow(float targetFlow) {
            if (flowAnimationCoroutine != null) {
                StopCoroutine(flowAnimationCoroutine);
            }

            flowAnimationCoroutine = StartCoroutine(SlideFlowValue(targetFlow));
        }

        private void UpdateAmmo(int currentAmmo) {
            FindPlayer();
            if (!player.weapons[player.selectedWeapon]) {
                Debug.LogWarning("HUDManager: No ammo available for selected weapon.");
                return;
            }

            foreach (Transform child in ammoContainer) {
                Destroy(child.gameObject);
            }

            int maxAmmo = player.weapons[player.selectedWeapon].maxAmmoCount;

            for (int i = 0; i < maxAmmo; i++) {
                if (i < currentAmmo) {
                    Instantiate(ammoPrefab, ammoContainer);
                } else {
                    Instantiate(emptyAmmoPrefab, ammoContainer);
                }
            }
        }

        // progress is a float where 0 <= progress <= 1
        private void UpdateSkillCooldown(float progress) {
            skillCooldownSlider.value = progress;
        }


        private IEnumerator SlideFlowValue(float targetFlow) {
            float startValue = flowSlider.value;
            float timeElapsed = 0f;
            float duration = 1f; // Duration of the animation (1 second)

            while (timeElapsed < duration) {
                float easedValue = EaseOutQuad(timeElapsed / duration);
                flowSlider.value = Mathf.Lerp(startValue, targetFlow, easedValue);
                timeElapsed += Time.deltaTime;
                yield return null;
            }

            // Ensure it ends at the exact target value
            flowSlider.value = targetFlow;
        }

        private void SetWeaponSprites(int targetWeapon) {
            UpdateAmmo(player.weapons[player.selectedWeapon].CurrentAmmo);

            switch (targetWeapon) {
                case 0:
                    weaponRenderer.sprite = harpoonGunSprite;
                    break;
                case 1:
                    weaponRenderer.sprite = shotgunSprite;
                    break;
                default:
                    Debug.LogWarning("Tried to update HUD to invalid weapon: " + targetWeapon);
                    break;
            }
        }

        private float EaseOutQuad(float t) {
            return -t * (t - 2f);
        }

        private void FindPlayer() {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null) {
                _p = playerObj.GetComponent<Player>();
            } else {
                Debug.LogWarning("HUDManager: No GameObject with tag 'Player' found!");
            }
        }

        private void OnStatusEffectsChanged() {
            if (_p) {
                statusEffectIcons.Render(_p.StatusEffects);
            }
        }
    }
}
