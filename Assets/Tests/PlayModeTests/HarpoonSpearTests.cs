using System.Collections;
using System.Linq;
using Enemies.Bird;
using FX;
using Initializers;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public class HarpoonSpearTests {
    private PlayModeSandboxUtils sandbox;

    [UnityTest]
    public IEnumerator SkeweredBirdExplodesAtTheHarpoonsLandingPosition() {
        sandbox = new PlayModeSandboxUtils();
        sandbox.EnsureManagers();
        var managers = SceneInitializer.Instance.CachedManagers;
        if (!managers.TryGetValue(typeof(ScreenShakeManager), out var manager) || !manager) {
            var shake = new GameObject("ScreenShakeManager").AddComponent<ScreenShakeManager>();
            sandbox.Track(shake.gameObject);
            managers[typeof(ScreenShakeManager)] = shake;
        }

        var player = sandbox.SpawnPlayer(new Vector3(1000f, 1000f, 0f), disableLayerCollision: true);
        player.rb.gravityScale = 0f;
        yield return null;

        var gun = player.GetComponentInChildren<HarpoonGun>();
        gun.transform.rotation = Quaternion.identity;
        Vector3 launch = gun.transform.position;
        Vector3 skewerPosition = launch + Vector3.right * 3f;
        var birdPrefab = PlayModeSandboxUtils.LoadPrefab("Assets/Prefabs/Enemies/Bird.prefab");
        var bird = Object.Instantiate(birdPrefab, skewerPosition, Quaternion.identity).GetComponent<Bird>();
        sandbox.Track(bird.gameObject);
        bird.enabled = false; // Keep the target stationary before impact.
        var wall = sandbox.CreateBox("Landing wall", "Ground", launch + Vector3.right * 9f, new Vector2(1f, 6f));

        string explosionName = bird.explosion.name + "(Clone)";
        Vector3 deathPosition = default;
        bird.OnDeath += enemy => deathPosition = enemy.transform.position;

        var spear = gun.GetHarpoonSpearForTesting();
        sandbox.Track(spear.gameObject);
        spear.Fire(Vector2.right * 20f, 0f, 0f, false);
        Physics2D.SyncTransforms();

        yield return PlayModeHelpers.WaitUntil(
            () => bird != null && bird.transform.parent == spear.transform, 2f, "The spear never skewered the bird.");
        Assert.That(bird.rb.simulated, Is.False);
        yield return PlayModeHelpers.WaitUntil(() => spear.IsLanded, 2f, "The spear never hit the wall.");

        var explosion = Object.FindObjectsByType<TransientVisualEffect>().Single(effect => effect.name == explosionName);
        sandbox.Track(explosion.gameObject);
        Assert.That(Mathf.Abs(deathPosition.x - wall.bounds.min.x), Is.LessThan(1.5f));
        Assert.That(Vector2.Distance(explosion.transform.position, deathPosition), Is.LessThan(0.01f));
        Assert.That(Vector2.Distance(explosion.transform.position, skewerPosition), Is.GreaterThan(3f));
    }

    [TearDown]
    public void TearDown() {
        sandbox?.Destroy();
    }
}
