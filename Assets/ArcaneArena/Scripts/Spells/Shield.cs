using System;
using ArcaneArena.Combat;
using ArcaneArena.Core;
using ArcaneArena.Player;
using UnityEngine;

namespace ArcaneArena.Spells
{
    /// <summary>
    /// Bubble that absorbs up to N damage for T seconds and slows its owner. Parented to the caster,
    /// trigger collider so it blocks projectiles but not movement.
    /// Fusion port: absorb remaining + end tick become [Networked] state on the player; the bubble is just visuals.
    /// </summary>
    public class Shield : MonoBehaviour
    {
        float maxAbsorb, absorbRemaining, endTime, speedMultiplier = 1f, flash;
        Health ownerHealth;
        PlayerMotor ownerMotor;
        Material material;
        Color baseColor;
        bool active, ended;

        public bool IsActive => active && !ended && absorbRemaining > 0f && Time.time < endTime;
        public float AbsorbFraction => maxAbsorb > 0f ? absorbRemaining / maxAbsorb : 0f;
        public event Action<Shield> Ended;

        public void Activate(GameObject owner, float absorb, float duration, float moveSpeedMultiplier)
        {
            maxAbsorb = absorbRemaining = absorb;
            endTime = Time.time + duration;
            active = true;

            ownerHealth = owner.GetComponent<Health>();
            if (ownerHealth) ownerHealth.Died += OnOwnerDied;

            ownerMotor = owner.GetComponent<PlayerMotor>();
            speedMultiplier = moveSpeedMultiplier;
            if (ownerMotor) ownerMotor.SpeedMultiplier *= speedMultiplier;

            var r = GetComponentInChildren<Renderer>();
            if (r) { material = r.material; baseColor = material.color; }
        }

        /// <summary>Absorbs what it can; returns the damage that gets through.</summary>
        public float Absorb(float amount)
        {
            if (!IsActive) return amount;
            float taken = Mathf.Min(amount, absorbRemaining);
            absorbRemaining -= taken;
            flash = 1f;
            if (absorbRemaining <= 0f) End();
            return amount - taken;
        }

        void Update()
        {
            if (!active) return;
            if (Time.time >= endTime) { End(); return; }

            flash = Mathf.MoveTowards(flash, 0f, Time.deltaTime * 4f);
            if (material)
            {
                Color c = Color.Lerp(baseColor, Color.white, flash * 0.6f);
                c.a = baseColor.a * (0.5f + 0.5f * AbsorbFraction) + flash * 0.3f;
                RuntimeVisuals.SetColor(material, c);
            }
        }

        public void End()
        {
            if (ended) return;
            Cleanup();
            Ended?.Invoke(this);
            Destroy(gameObject);
        }

        void Cleanup()
        {
            ended = true;
            if (ownerMotor && speedMultiplier > 0f) ownerMotor.SpeedMultiplier /= speedMultiplier;
            if (ownerHealth) ownerHealth.Died -= OnOwnerDied;
            ownerMotor = null;
            ownerHealth = null;
        }

        void OnOwnerDied(DamageInfo _) => End();

        void OnDestroy()
        {
            if (!ended) Cleanup();
            if (material) Destroy(material);
        }

        public static Shield CreatePlaceholder(Transform parent, float radius, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Shield (placeholder)";
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * radius * 2f;
            go.GetComponent<SphereCollider>().isTrigger = true;
            var c = color; c.a = 0.3f;
            go.GetComponent<Renderer>().sharedMaterial = RuntimeVisuals.GetUnlit(c, transparent: true);
            return go.AddComponent<Shield>();
        }
    }
}
