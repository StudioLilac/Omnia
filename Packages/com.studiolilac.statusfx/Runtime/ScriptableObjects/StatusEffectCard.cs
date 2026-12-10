#nullable enable

using UnityEngine;

namespace StudioLilac.StatusEffects {
    public abstract class StatusEffectCard : ScriptableObject {
        [SerializeField] protected StatusEffectConfig config = null!;

        [SerializeField, Min(0), Tooltip("Duration (seconds; 0 = permanent)")]
        private float durationSeconds;

        public bool IsValid => config != null;
        public string Name => config.Name;
        public Sprite Icon => config.Icon;
        public float DurationSeconds => durationSeconds;
        public bool IsTimed => durationSeconds > 0;

        protected float EffectDuration => IsTimed ? durationSeconds : float.PositiveInfinity;

        public abstract IStatusEffect Create();
    }
}
