#nullable enable

using System.Collections.Generic;
using System.Linq;
using Players;
using StudioLilac.StatusEffects;
using UI;
using UnityEngine;

public class StatusEffectPickup : MonoBehaviour, IInteractable {
    private const int MaxOffers = 3;

    [SerializeField] private CardChoiceMenu choiceMenu = null!;

    [SerializeField, Tooltip("Offered in order. Leave empty to draw from the random pool.")]
    private List<StatusEffectCard> fixedOffers = new();

    [SerializeField] private List<StatusEffectCard> randomPool = new();

    public void Interact() {
        var player = GameObject.FindGameObjectWithTag("Player")?.GetComponent<Player>();
        if (player == null) return;

        var offers = fixedOffers.Count > 0
            ? Valid(fixedOffers).Take(MaxOffers).ToList()
            : Valid(randomPool).OrderBy(_ => Random.value).Take(MaxOffers).ToList();
        if (offers.Count == 0) return;

        choiceMenu.Open(offers, effect => Grant(player, effect));
    }

    private void Grant(Player player, IStatusEffect effect) {
        if (this == null || player == null) return;
        player.ApplyStatusEffect(effect);
        Destroy(gameObject);
    }

    private static IEnumerable<StatusEffectCard> Valid(IEnumerable<StatusEffectCard> cards) =>
        cards.Where(card => card != null && card.IsValid).Distinct();

    private void OnValidate() {
        if (fixedOffers.Count > MaxOffers) {
            Debug.LogWarning($"{name} has {fixedOffers.Count} fixed offers; only the first {MaxOffers} valid cards are shown.", this);
        }
    }
}
