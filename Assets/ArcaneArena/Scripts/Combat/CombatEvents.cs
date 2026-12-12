using System;
using UnityEngine;

namespace ArcaneArena.Combat
{
    /// <summary>Global combat notifications for presentation (hit markers, kill feed). Never drive gameplay from these.</summary>
    public static class CombatEvents
    {
        /// <summary>(instigator, victim, damage taken). Raised only when a Health actually lost HP.</summary>
        public static event Action<GameObject, Health, float> HitConfirmed;

        public static void RaiseHit(GameObject instigator, IDamageable victim, float taken)
        {
            if (taken > 0f && victim is Health h) HitConfirmed?.Invoke(instigator, h, taken);
        }
    }

    /// <summary>Something that soaks damage before it reaches whoever is behind it (Ward).</summary>
    public interface IDamageBlocker
    {
        bool IsActive { get; }
        /// <summary>Absorbs what it can; returns what gets through.</summary>
        float Absorb(float amount);
    }
}
