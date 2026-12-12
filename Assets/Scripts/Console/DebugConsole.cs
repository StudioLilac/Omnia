using IngameDebugConsole;
using Initializers;
using Players;
using UnityEngine;
using Utils;

// Adapts the IngameDebugConsole prefab with our SceneInitializer + PersistentSingleton logic
public class DebugConsole : MonoBehaviour, IPersistentSingleton {
    private DebugLogManager debugLogManager;
    private Player player;

    private void Awake() {
        debugLogManager = GetComponent<DebugLogManager>();
        transform.SetParent(null); // Equivalent to PersistentSingleton L30

        debugLogManager.OnLogWindowShown += () => Player.ControlsLocked.Set(this);
        debugLogManager.OnLogWindowHidden += () => Player.ControlsLocked.Unset(this);
    }

    private void Start() {
        DebugLogConsole.AddCommand("reset", "Resets/reloads the scene", ReloadScene);
        DebugLogConsole.AddCommand<int>("damage", "Damages the player (respects i-frames and damage buffs)", DamagePlayer, "amount");
        DebugLogConsole.AddCommand<int>("heal", "Heals the player", HealPlayer, "amount");
        player = this.Inject<Player>();
    }

    private void DamagePlayer(int amount) {
        if (player == null) return;

        var before = player.CurrentHealth;
        player.Hurt(amount);
        Debug.Log(player.CurrentHealth == before
            ? $"damage: blocked (i-frames, invulnerable, or buff). HP {before}"
            : $"damage: HP {before} -> {player.CurrentHealth}");
    }

    private void HealPlayer(int amount) {
        if (player == null) return;

        player.CurrentHealth += amount;
        Debug.Log($"health: {player.CurrentHealth}");
    }

    private void ReloadScene() {
        debugLogManager.HideLogWindow();
        SceneInitializer.Restart();
    }
}
