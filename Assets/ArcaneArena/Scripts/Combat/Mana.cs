using System;
using UnityEngine;

namespace ArcaneArena.Combat
{
    /// <summary>
    /// Mana pool. Regens fast after a short pause in spending, slowly while you keep spending.
    /// Simulate() is driven by the player driver (FixedUpdateNetwork later); with Fusion,
    /// Current and lastSpendTime become [Networked].
    /// </summary>
    public class Mana : MonoBehaviour
    {
        [SerializeField] float max = 100f;
        [SerializeField] float regenPerSecond = 12f;
        [SerializeField] float regenWhileSpendingPerSecond = 4f;
        [Tooltip("Seconds without spending before full regen kicks in.")]
        [SerializeField] float fullRegenDelay = 1f;

        float current;
        float lastSpendTime = float.NegativeInfinity;

        public float Max => max;
        public float Current => current;
        public float Normalized => max > 0f ? current / max : 0f;
        public event Action<Mana> Changed;

        void Awake() => current = max;

        public bool CanAfford(float amount) => amount <= 0f || current + 0.0001f >= amount;

        public bool TrySpend(float amount, float time)
        {
            if (amount <= 0f) return true;
            if (!CanAfford(amount)) return false;
            current = Mathf.Max(0f, current - amount);
            lastSpendTime = time;
            Changed?.Invoke(this);
            return true;
        }

        public void Refund(float amount)
        {
            if (amount <= 0f) return;
            current = Mathf.Min(max, current + amount);
            Changed?.Invoke(this);
        }

        public void Refill()
        {
            current = max;
            lastSpendTime = float.NegativeInfinity;
            Changed?.Invoke(this);
        }

        public void Simulate(float dt, float time)
        {
            if (current >= max) return;
            float rate = time - lastSpendTime >= fullRegenDelay ? regenPerSecond : regenWhileSpendingPerSecond;
            current = Mathf.Min(max, current + rate * dt);
            Changed?.Invoke(this);
        }
    }
}
