#nullable enable

using System;
using StudioLilac.StatusEffects;
using UnityEngine;

namespace StatusEffects {
    public class StrengthStatusEffect : BaseStatusEffect {
        public const float PerStack = 0.1f;

        private readonly float expiredAt;

        public StrengthStatusEffect(StatusEffectConfig config, int stacks, float duration) : base(config) {
            StackCount = stacks;
            expiredAt = Time.time + duration;
        }

        public override void OnAttack(Damage damage, Action<Damage> next) {
            damage.Amount *= 1 + PerStack * StackCount;
            next(damage);
        }

        public override string Description {
            get {
                int percent = Mathf.RoundToInt(PerStack * StackCount * 100f);
                return $"Your attacks deal {percent}% more damage.";
            }
        }

        public override int StackCount { get; }
        public override bool IsExpired => Time.time > expiredAt;
    }
}
