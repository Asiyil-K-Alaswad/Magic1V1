using System;
using ArcaneArena.Combat;
using ArcaneArena.Core;
using ArcaneArena.Player;
using UnityEngine;

namespace ArcaneArena.Spells
{
    /// <summary>
    /// Front-facing barrier (Ward). Parented to the caster so it turns with the body (which faces the aim).
    /// Trigger collider: blocks projectiles and splash but not movement. Absorbs up to N damage for T seconds;
    /// during the first parryWindow seconds it reflects projectiles instead (see Projectile.Reflect).
    /// Fusion port: absorb remaining, start tick and end tick become [Networked] state on the player;
    /// the barrier object is visuals + the host's hit volume.
    /// </summary>
    public class Shield : MonoBehaviour, IDamageBlocker
    {
        float maxAbsorb, absorbRemaining, startTime, endTime, parryWindow, speedMultiplier = 1f, flash;
        GameObject owner;
        Health ownerHealth;
        PlayerMotor ownerMotor;
        Material material;
        Color baseColor;
        bool active, ended;

        public bool IsActive => active && !ended && absorbRemaining > 0f && Time.time < endTime;
        public bool CanParry => IsActive && Time.time - startTime <= parryWindow;
        public float AbsorbFraction => maxAbsorb > 0f ? absorbRemaining / maxAbsorb : 0f;
        public GameObject OwnerObject => owner;
        public IDamageable OwnerDamageable => ownerHealth;
        public event Action<Shield> Ended;

        public void Activate(GameObject caster, float absorb, float duration, float parry, float moveSpeedMultiplier)
        {
            owner = caster;
            maxAbsorb = absorbRemaining = absorb;
            startTime = Time.time;
            endTime = Time.time + duration;
            parryWindow = parry;
            active = true;

            ownerHealth = caster.GetComponent<Health>();
            if (ownerHealth) ownerHealth.Died += OnOwnerDied;

            ownerMotor = caster.GetComponent<PlayerMotor>();
            speedMultiplier = moveSpeedMultiplier;
            if (ownerMotor && !Mathf.Approximately(speedMultiplier, 1f)) ownerMotor.SetSpeedModifier(this, speedMultiplier);

            var r = GetComponentInChildren<Renderer>();
            if (r)
            {
                material = r.material; // instance, so each Ward fades on its own
                baseColor = material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : material.color;
            }
            flash = 1f; // bright during the parry window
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

            if (!CanParry) flash = Mathf.MoveTowards(flash, 0f, Time.deltaTime * 4f);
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
            if (ownerMotor) ownerMotor.ClearSpeedModifier(this);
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

        /// <summary>Placeholder barrier: a thin translucent slab with a box trigger.</summary>
        public static Shield CreatePlaceholder(Transform parent, Vector3 size, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Ward (placeholder)";
            go.transform.SetParent(parent, false);
            go.transform.localScale = size;
            go.GetComponent<BoxCollider>().isTrigger = true;
            var c = color; c.a = 0.35f;
            go.GetComponent<Renderer>().sharedMaterial = RuntimeVisuals.GetUnlit(c, transparent: true);
            return go.AddComponent<Shield>();
        }
    }
}
