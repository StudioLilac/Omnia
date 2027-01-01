using Players;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Utils;

namespace FX {
    public class PlayerHealthVignettePPFX : MonoBehaviour {
        [SerializeField] internal Volume volume;
        [SerializeField] internal Color hurtColor;

        [Header("Low HP (persistent)")]
        [SerializeField] internal int hpThreshold;
        [SerializeField] internal float hurtIntensity;
        [SerializeField] internal float fadeSpeed;

        [Header("Damage flash (transient)")]
        [SerializeField] internal float damageFlashIntensity;
        [SerializeField] internal float damageFlashDecay;

        private Vignette vignette;
        private Color normalColor;
        private float normalIntensity;

        // 0..1 weights for each layer; final effect is max() of two.
        private float lowHpWeight;
        private float lowHpTarget;
        private float flashWeight;

        public void Awake() {
            if (volume == null || !volume.profile.TryGet(out vignette)) {
                Debug.LogError("PlayerHealthVignettePPFX: no Vignette override found on the Volume profile.", this);
                return;
            }

            // Values are ignored by the volume system unless the override is enabled.
            vignette.color.overrideState = true;
            vignette.intensity.overrideState = true;
            vignette.active = true;

            normalColor = vignette.color.value;
            normalIntensity = vignette.intensity.value;
        }

        public void OnEnable() {
            Player.OnHealthChanged += OnPlayerHealthChanged;
            Player.OnDamage += OnPlayerDamage;
        }

        public void OnDisable() {
            Player.OnHealthChanged -= OnPlayerHealthChanged;
            Player.OnDamage -= OnPlayerDamage;
        }

        private void OnPlayerHealthChanged(int health) {
            lowHpTarget = health <= hpThreshold ? 1f : 0f;
        }

        private void OnPlayerDamage(Player player, int damage) {
            if (damage > 0) flashWeight = 1f;
        }

        public void Update() {
            if (vignette == null) return;
            if (lowHpWeight == 0f && lowHpTarget == 0f && flashWeight == 0f) return;

            lowHpWeight = MathUtils.Lerpish(lowHpWeight, lowHpTarget, fadeSpeed * Time.deltaTime);
            flashWeight = MathUtils.Lerpish(flashWeight, 0f, damageFlashDecay * Time.deltaTime);

            var lowHpIntensity = Mathf.Lerp(normalIntensity, hurtIntensity, lowHpWeight);
            var flashIntensity = Mathf.Lerp(normalIntensity, damageFlashIntensity, flashWeight);

            vignette.intensity.value = Mathf.Max(lowHpIntensity, flashIntensity);
            vignette.color.value = Color.Lerp(normalColor, hurtColor, Mathf.Max(lowHpWeight, flashWeight));
        }
    }
}
