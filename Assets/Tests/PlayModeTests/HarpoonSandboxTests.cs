using System.Collections;
using Enemies;
using NUnit.Framework;
using Omnia.State;
using Players;
using UnityEngine;
using UnityEngine.TestTools;

public class HarpoonSandboxTests {
    private const float ShotChargeTime = 0.5f;

    private PlayModeSandboxUtils utils;
    private Player player;
    private HarpoonGun harpoon;

    [UnitySetUp]
    public IEnumerator SetUp() {
        LogAssert.ignoreFailingMessages = true;

        BuildSandbox();

        // let Player and HarpoonGun Start run and Jamie settle on ground
        yield return new WaitForSeconds(0.5f);
        yield return PlayModeHelpers.WaitUntil(
            () => player != null && player.grounded,
            5f,
            "Player never became grounded");
    }

    [UnityTearDown]
    public IEnumerator TearDown() {
        DestroySandbox();
        yield return null;
    }

    [UnityTest]
    public IEnumerator Jamie_Moves_FiresHarpoon_PullsToSpear_AndYanksEnemy() {
        Assert.IsNotNull(harpoon, "Player.weapons[0] should be HarpoonGun");

        // move right
        var startX = player.transform.position.x;
        player.facing = Vector2.right;
        player.moving = Vector2.right;
        yield return PlayModeHelpers.WaitUntil(
            () => player.transform.position.x > startX + 0.25f,
            5f,
            "Player did not move right");
        player.moving = Vector2.zero;

        // fire into the wall and wait for the spear to land
        player.facing = Vector2.right;
        yield return ChargeAndReleaseShot();
        yield return PlayModeHelpers.WaitUntil(
            () => harpoon.CurrentAmmo == 0,
            3f,
            "Harpoon never consumed ammo on fire");

        var spear = GetSpear();
        Assert.IsNotNull(spear, "Harpoon spear was not created");
        Assert.IsTrue(spear.gameObject.activeSelf, "Spear should be active after firing");

        yield return PlayModeHelpers.WaitUntil(
            () => spear.IsLanded,
            5f,
            "Spear never landed on ground/wall");

        // the weapon skill pulls Jamie to the landed spear
        var beforePullX = player.transform.position.x;
        var spearX = spear.transform.position.x;
        player.skill = true;
        yield return PlayModeHelpers.WaitUntil(
            () => player.debugBehaviour == "Pull",
            3f,
            "Player never entered Pull behaviour");

        yield return PlayModeHelpers.WaitUntil(
            () => Mathf.Abs(player.transform.position.x - spearX) < Mathf.Abs(beforePullX - spearX) - 0.5f
                  || Vector2.Distance(player.transform.position, spear.transform.position) < 1.5f,
            5f,
            "Player did not move toward the landed spear");

        // wait until the spear is collected so we can fire again
        yield return PlayModeHelpers.WaitUntil(
            () => harpoon.CurrentAmmo > 0 && !spear.gameObject.activeSelf,
            8f,
            "Spear was never collected after pull");

        // Only light enemies are carried by the spear. Keep this target stationary until hit.
        player.facing = Vector2.left;
        var targetPosition = harpoon.transform.position + Vector3.left * 3f;
        var target = utils.CreateBox("Light Target", "Enemy", targetPosition, Vector2.one).gameObject;
        target.AddComponent<LightTarget>();
        yield return ChargeAndReleaseShot();
        yield return PlayModeHelpers.WaitUntil(
            () => spear.gameObject.activeSelf && target != null && target.transform.parent == spear.transform,
            5f,
            "Spear never skewered the light target");

        // Recalling the spear carries the skewered enemy back and restores ammo on collection.
        harpoon.IntroSkill();
        Assert.IsTrue(spear.IsReturning, "Intro skill did not recall the spear");
        yield return PlayModeHelpers.WaitUntil(
            () => target == null && harpoon.CurrentAmmo > 0 && !spear.gameObject.activeSelf,
            5f,
            "Returning spear did not defeat the skewered target and restore ammo");
    }

    private IEnumerator ChargeAndReleaseShot() {
        player.fireHeld = true;
        player.fire = true;
        yield return PlayModeHelpers.WaitUntil(() => !player.fire, 3f, "Player did not process the fire press");
        yield return new WaitForSeconds(ShotChargeTime);
        player.fireHeld = false;
    }

    private void BuildSandbox() {
        HarpoonSpear.CanPullToGround = false;

        utils = new PlayModeSandboxUtils();
        utils.EnsureManagers();
        utils.CreateBox("Ground", "Ground", new Vector3(0f, -1f, 0f), new Vector2(40f, 2f));
        // Vertical ground surface so a rightward harpoon lands without relying on gravity arc.
        utils.CreateBox("HarpoonWall", "Ground", new Vector3(10f, 2f, 0f), new Vector2(1f, 8f));
        // not testing semi solid collisions
        player = utils.SpawnPlayer(new Vector3(0f, 1f, 0f), disableLayerCollision: true);
        harpoon = player.weapons[0] as HarpoonGun;
    }

    private void DestroySandbox() {
        // spear is spawned by HarpoonGun.Start outside our tracked list; kill it first
        // so Update can't call SpearCollected on a destroyed gun
        foreach (var spear in Object.FindObjectsByType<HarpoonSpear>(FindObjectsInactive.Include)) {
            if (spear != null) Object.Destroy(spear.gameObject);
        }

        utils?.Destroy();
        utils = null;

        player = null;
        harpoon = null;
        HarpoonSpear.CanPullToGround = false;
    }

    private HarpoonSpear GetSpear() => harpoon.GetHarpoonSpearForTesting();

    private sealed class LightTarget : Enemy {
        public override EnemyWeightType WeightType => EnemyWeightType.Light;

        protected override void UseAnimation(StateMachine stateMachine) { }
    }
}
