#nullable enable

using System;
using System.Collections.Generic;
using StudioLilac.StatusEffects;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Utils;

namespace UI {
    public class CardChoiceMenu : MonoBehaviour {
        [SerializeField] private GameObject panel = null!;
        [SerializeField] private Button cardPrefab = null!;
        [SerializeField] private RectTransform cardsRoot = null!;

        private readonly List<Button> spawned = new();
        private Action<IStatusEffect>? onSelected;
        // Kept so teardown can unfreeze without looking the manager up again; the controls lock it releases is static.
        private TimeManager? frozenTimeManager;

        public bool IsOpen => onSelected != null;

        public bool Open(IReadOnlyList<StatusEffectCard> cards, Action<IStatusEffect> onSelected) {
            if (IsOpen || cards.Count == 0) return false;

            frozenTimeManager = this.Inject<TimeManager>();
            frozenTimeManager.Freeze(this);
            this.onSelected = onSelected;

            try {
                foreach (var card in cards) {
                    var effect = card.Create();
                    var button = Instantiate(cardPrefab, cardsRoot);
                    spawned.Add(button);
                    button.transform.Find("Content/Icon")!.GetComponent<Image>().sprite = card.Icon;
                    button.transform.Find("Content/Name")!.GetComponent<TMP_Text>().text = card.Name;
                    button.transform.Find("Content/Description")!.GetComponent<TMP_Text>().text =
                        $"{effect.Description}\n{LifetimeText(card)}";
                    button.onClick.AddListener(() => Select(effect));
                }

                panel.SetActive(true);
                return true;
            } catch {
                Close();
                throw;
            }
        }

        private void Select(IStatusEffect effect) {
            var callback = onSelected;
            if (callback == null) return;
            Close();
            callback(effect);
        }

        private void Close() {
            onSelected = null;
            foreach (var button in spawned) {
                if (button == null) continue;
                button.onClick.RemoveAllListeners();
                Destroy(button.gameObject);
            }
            spawned.Clear();
            if (panel != null) panel.SetActive(false);

            if (frozenTimeManager != null) {
                frozenTimeManager.Unfreeze(this);
                frozenTimeManager = null;
            }
        }

        private void OnDisable() => Close();

        private static string LifetimeText(StatusEffectCard card) =>
            card.IsTimed ? $"Lasts {card.DurationSeconds:0.#}s" : "Until you leave this scene";
    }
}
