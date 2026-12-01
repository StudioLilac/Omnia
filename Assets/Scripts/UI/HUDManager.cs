using System.Collections;
using System.Collections.Generic;
using Players;
using UnityEngine;
using UnityEngine.UI;
using Utils;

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
        [SerializeField] private Image healthBar;
        [SerializeField] private Color damageChunkHoldColor = Color.purple;
        [SerializeField] private Color damageChunkFallColor = Color.white;
        [SerializeField] private float damageChunkHoldTime = 1.0f;
        [SerializeField] private float damageChunkDrainDuration = 0.5f;
        [SerializeField] private float damageChunkFallDuration = 0.5f;
        [SerializeField] private float damageChunkFallDistance = 40f;

        private readonly List<GameObject> damageChunks = new();
        // The chunk still in its hold phase, which later hits extend instead of spawning a new one
        private RectTransform heldChunk;
        private float heldChunkTimer;

        [SerializeField] private Slider skillCooldownSlider;

        [SerializeField] private Transform ammoContainer;
        [SerializeField] private GameObject ammoPrefab;
        [SerializeField] private GameObject emptyAmmoPrefab;

        [SerializeField] private Sprite harpoonGunSprite;
        [SerializeField] private Sprite shotgunSprite;
        [SerializeField] private Image weaponRenderer;

        [SerializeField] private Slider flowSlider;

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
        }

        private void OnDisable() {
            Player.OnFlowChanged -= UpdateFlow;
            Player.OnHealthChanged -= UpdateHealth;
            Player.OnWeaponChanged -= SetWeaponSprites;
            WeaponClass.OnAmmoChanged -= UpdateAmmo;
            Player.OnSkillCooldownUpdated -= UpdateSkillCooldown;
            // Coroutines stop on disable, so remove any chunks mid-animation
            ClearDamageChunks();
        }

        private void UpdateHealth(int currentHealth) {
            float oldHealth = healthSlider.value;
            healthSlider.maxValue = player.maximumHealth;
            healthSlider.value = currentHealth;

            if (currentHealth >= oldHealth) return;

            // Later hits during the hold extend the existing chunk and restart its hold
            heldChunkTimer = 0f;
            if (!heldChunk) {
                SpawnDamageChunk(oldHealth / healthSlider.maxValue);
            }
        }

        // Spawns a purple chunk over the lost portion of the bar. After the hold, a white copy falls away
        // while the purple chunk shrinks left to meet the red fill.
        private void SpawnDamageChunk(float oldFraction) {
            Image chunk = CreateChunk(healthSlider.normalizedValue, Mathf.Clamp01(oldFraction), damageChunkHoldColor);
            heldChunk = chunk.rectTransform;
            StartCoroutine(AnimateHeldChunk(chunk.rectTransform));
        }

        private Image CreateChunk(float left, float right, Color color) {
            RectTransform fill = healthSlider.fillRect;

            GameObject chunk = new GameObject("Damage Chunk", typeof(RectTransform), typeof(Image));
            RectTransform rect = chunk.GetComponent<RectTransform>();
            Image image = chunk.GetComponent<Image>();

            rect.SetParent(fill.parent, false);
            // Draw just before the bar container so the chunk renders underneath it, like the red fill
            rect.SetSiblingIndex(healthBar.transform.GetSiblingIndex());
            rect.anchorMin = new Vector2(left, fill.anchorMin.y);
            rect.anchorMax = new Vector2(right, fill.anchorMax.y);
            // Match the fill's right-edge inset at both ends so the chunk sits flush against the red fill
            rect.offsetMin = new Vector2(fill.offsetMax.x, fill.offsetMin.y);
            rect.offsetMax = new Vector2(fill.offsetMax.x, fill.offsetMax.y);

            image.raycastTarget = false;
            image.color = color;

            damageChunks.Add(chunk);
            return image;
        }

        private void DestroyChunk(GameObject chunk) {
            damageChunks.Remove(chunk);
            Destroy(chunk);
        }

        private IEnumerator AnimateHeldChunk(RectTransform rect) {
            // Hits reset the timer, so the hold lasts until there has been no damage for the hold time
            while (heldChunkTimer < damageChunkHoldTime) {
                // Keep the left edge on the red fill so further hits extend the chunk and theoretical heals trim it
                if (!TrackHealth(rect)) {
                    heldChunk = null;
                    yield break;
                }
                heldChunkTimer += Time.deltaTime;
                yield return null;
            }

            // Later hits now start a new held chunk instead of extending this one
            heldChunk = null;

            Image fallingChunk = CreateChunk(rect.anchorMin.x, rect.anchorMax.x, damageChunkFallColor);
            StartCoroutine(FallChunk(fallingChunk));

            float startRight = rect.anchorMax.x;
            float timeElapsed = 0f;

            while (timeElapsed < damageChunkDrainDuration) {
                if (!TrackHealth(rect)) {
                    yield break;
                }
                float right = Mathf.Lerp(startRight, rect.anchorMin.x, EaseOutQuad(timeElapsed / damageChunkDrainDuration));
                rect.anchorMax = new Vector2(right, rect.anchorMax.y);
                timeElapsed += Time.deltaTime;
                yield return null;
            }

            DestroyChunk(rect.gameObject);
        }

        // Moves the chunk's left edge to the current health. Destroys the chunk and returns false once health reaches its right edge.
        // This is fairly theoretical, since Player doesn't seem to have any healing methods
        private bool TrackHealth(RectTransform rect) {
            float healthFraction = healthSlider.normalizedValue;
            if (healthFraction >= rect.anchorMax.x) {
                DestroyChunk(rect.gameObject);
                return false;
            }
            rect.anchorMin = new Vector2(healthFraction, rect.anchorMin.y);
            return true;
        }

        private IEnumerator FallChunk(Image image) {
            RectTransform rect = image.rectTransform;
            Vector2 startPosition = rect.anchoredPosition;
            float timeElapsed = 0f;

            while (timeElapsed < damageChunkFallDuration) {
                float t = timeElapsed / damageChunkFallDuration;
                rect.anchoredPosition = startPosition + Vector2.down * (damageChunkFallDistance * t * t);
                Color color = damageChunkFallColor;
                color.a *= 1f - t;
                image.color = color;
                timeElapsed += Time.deltaTime;
                yield return null;
            }

            DestroyChunk(image.gameObject);
        }

        private void ClearDamageChunks() {
            foreach (GameObject chunk in damageChunks) {
                if (chunk) {
                    Destroy(chunk);
                }
            }
            damageChunks.Clear();
            heldChunk = null;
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
    }
}
