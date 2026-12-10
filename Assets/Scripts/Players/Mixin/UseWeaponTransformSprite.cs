using UnityEngine;

namespace Players.Mixin {
    public class UseWeaponTransformSprite : MonoBehaviour {
        [SerializeField] internal Player self;
        [SerializeField] internal Transform weapons;

        /* Controlled by the player animator;
           synced with the current animation. */
        [SerializeField] internal Vector2 weaponsPosition;

        private SpriteRenderer[] weaponSprites;

        private void Awake() {
            weaponSprites = weapons.GetComponentsInChildren<SpriteRenderer>(true);
        }

        public void Update() {
            var facingX = self.SpriteFacingX;
            if (facingX != 0f) self.sprite.flipX = facingX < 0f;

            var flip = self.sprite.flipX ? -1 : 1;
            weapons.localPosition = new Vector3(weaponsPosition.x * flip, weaponsPosition.y, weapons.localPosition.z);
        }

        private void LateUpdate() {
            var hideWeapons = self.IsRolling();
            foreach (var weaponSprite in weaponSprites) {
                weaponSprite.forceRenderingOff = hideWeapons;
            }
        }
    }
}
