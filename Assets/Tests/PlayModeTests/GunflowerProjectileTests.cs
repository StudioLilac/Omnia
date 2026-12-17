using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public class GunflowerProjectileTests {
    private PlayModeSandboxUtils sandbox;

    [UnityTest]
    public IEnumerator ProjectileHitsTerrainCrossedBetweenPhysicsSteps() {
        sandbox = new PlayModeSandboxUtils();
        sandbox.EnsureManagers();
        var start = new Vector3(1000f, 1000f, 0f);
        const float speed = 15f;
        float step = speed * Time.fixedDeltaTime;
        sandbox.CreateBox("Thin terrain", "Ground", start + Vector3.right * (step / 2f), new Vector2(0.01f, 1f));

        var prefab = PlayModeSandboxUtils.LoadPrefab("Assets/Prefabs/Enemies/GunflowerProjectile.prefab");
        var projectile = Object.Instantiate(prefab, start, Quaternion.identity);
        sandbox.Track(projectile);
        projectile.GetComponent<Rigidbody2D>().linearVelocity = Vector2.right * speed;
        Physics2D.SyncTransforms();

        yield return new WaitForFixedUpdate();
        yield return null;

        Assert.That(projectile == null, Is.True, "The projectile should hit the terrain during its first step.");
    }

    [TearDown]
    public void TearDown() {
        sandbox?.Destroy();
    }
}
