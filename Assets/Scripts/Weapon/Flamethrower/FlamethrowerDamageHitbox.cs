using Enemies;
using UnityEngine;

// Mirrors HarpoonSpear's collision contract: the trigger and Rigidbody2D live
// together, and enemies are resolved directly from the collider's GameObject.
[DisallowMultipleComponent]
public sealed class FlamethrowerDamageHitbox : MonoBehaviour {
    private Flamethrower flamethrower;

    public void Initialize(Flamethrower weapon) => flamethrower = weapon;

    private void OnTriggerEnter2D(Collider2D other) => Track(other);
    private void OnTriggerStay2D(Collider2D other) => Track(other);

    private void OnTriggerExit2D(Collider2D other) {
        if (flamethrower == null) return;
        flamethrower.UntrackDamageTarget(other.GetComponent<Enemy>());
    }

    private void Track(Collider2D other) {
        if (flamethrower == null) return;
        flamethrower.TrackDamageTarget(other.GetComponent<Enemy>());
    }
}
