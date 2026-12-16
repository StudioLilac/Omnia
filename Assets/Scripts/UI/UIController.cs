using System.Collections.Generic;

using Enemies;
using Players;
using UnityEngine;

namespace UI {
    public class UIController : MonoBehaviour {
        public static UIController Instance { get; set; }

        /**
            0: EnemyUI,
            1: DamageMarker,
            2: PlayerDamageMarker,
         */
        private enum UiPrefabs {
            EnemyUI = 0,
            DamageMarker = 1,
            PlayerDamageMarker = 2
        }
        [SerializeField] internal GameObject[] prefabs;
        [SerializeField] internal Canvas canvas;
        private Dictionary<Enemy, EnemyUI> enemies;

        public void Awake() {
            Instance = Instance != null ? Instance : this;
            if (Instance != this) Destroy(gameObject);

            enemies = new Dictionary<Enemy, EnemyUI>();
            canvas = GetComponentInChildren<Canvas>();
            canvas.worldCamera = Camera.main;
        }

        public void OnEnable() {
            Enemy.Spawn += OnEnemySpawn;
            Enemy.Damage += OnEnemyDamage;
            Enemy.Death += OnEnemyDeath;
            Unity.Cinemachine.CinemachineCore.CameraUpdatedEvent.AddListener(OnCameraUpdate);
            Player.OnDamage += OnPlayerDamage;
        }

        public void OnDisable() {
            Enemy.Spawn -= OnEnemySpawn;
            Enemy.Damage -= OnEnemyDamage;
            Enemy.Death -= OnEnemyDeath;
            Unity.Cinemachine.CinemachineCore.CameraUpdatedEvent.RemoveListener(OnCameraUpdate);
            Player.OnDamage -= OnPlayerDamage;
        }

        private void OnCameraUpdate(Unity.Cinemachine.CinemachineBrain it) {
            foreach (var ui in enemies.Values) ui.OnCameraUpdate();
        }

        private void OnEnemyDeath(Enemy enemy) {
            if (enemies.Remove(enemy, out var ui)) Destroy(ui.gameObject);
        }

        private void OnEnemyDamage(Enemy enemy, float damage, bool crit) {
            var marker = Instantiate(prefabs[(int) UiPrefabs.DamageMarker]).GetComponent<DamageMarker>();
            marker.Initialize(enemy.transform.position, damage, crit);

            if (enemies.TryGetValue(enemy, out var ui)) {
                ui.ShowParent(true);
            }
        }


        private void OnEnemySpawn(Enemy enemy) {
            var ui = prefabs[(int) UiPrefabs.EnemyUI];
            var prefab = Instantiate(ui, canvas.transform).GetComponent<EnemyUI>()!.Of(enemy);
            enemies[enemy] = prefab;
        }

        private void OnPlayerDamage(Player player, int damage) {
            var marker = Instantiate(prefabs[(int)
                UiPrefabs.PlayerDamageMarker]).GetComponent<DamageMarker>();
            if (damage == 0) return;
            marker.Initialize(player.hitbox.bounds.center, damage, crit: false);
        }
    }
}
