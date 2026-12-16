#nullable enable

using System;
using StudioLilac.StatusEffects;
using UnityEngine;

namespace StatusEffects {
    public class WeaknessStatusEffect : BaseStatusEffect {
        public const float PerStack = 0.1f;

        private readonly float expiredAt;

        public WeaknessStatusEffect(StatusEffectConfig config, int stacks, float duration) : base(config) {
            StackCount = stacks;
            expiredAt = Time.time + duration;
        }

        public override void OnAttack(Damage damage, Action<Damage> next) {
            damage.Amount *= Mathf.Max(0, 1 - PerStack * StackCount);
            next(damage);
        }

        public override string Description {
            get {
                float reduction = Mathf.Min(1f, PerStack * StackCount);
                if (reduction >= 1f) return "Your attacks deal no damage.";
                int percent = Mathf.RoundToInt(reduction * 100f);
                return $"Your attacks deal {percent}% less damage.";
            }
        }

        public override int StackCount { get; }
        public override bool IsExpired => Time.time > expiredAt;
    }
}
