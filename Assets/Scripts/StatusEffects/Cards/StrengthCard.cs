#nullable enable

using StudioLilac.StatusEffects;
using UnityEngine;
using StatusEffects;

namespace StatusEffects.Cards {
    [CreateAssetMenu(fileName = "StrengthCard", menuName = "StudioLilac.StatusEffects/Cards/Strength")]
    public class StrengthCard : StatusEffectCard {
        [SerializeField, Min(1)] private int stacks = 1;

        public override IStatusEffect Create() => new StrengthStatusEffect(config, stacks, EffectDuration);
    }
}
