using System;
using UnityEngine;

namespace ArcaneArena.Spells
{
    /// <summary>
    /// Hold to charge, release to fire (Fireball). Tiers snap rather than scale smoothly:
    /// tier 0 = tap, 1 = half, 2 = full. Mana is paid on release, by tier.
    /// Holding past full for <see cref="autoReleaseAfterFull"/> seconds fires automatically.
    /// </summary>
    [CreateAssetMenu(menuName = "Arcane Arena/Spells/Charged Projectile", fileName = "ChargedProjectileSpell")]
    public class ChargedProjectileSpell : SpellDefinition
    {
        [Serializable]
        public struct Tier
        {
            [Tooltip("Seconds of holding needed to reach this tier (tier 0 should be 0).")]
            public float holdTime;
            public float manaCost;
            public float damage;
            public float radius;
            [Tooltip("0 = no splash.")]
            public float splashRadius;
            [Range(0f, 1f)] public float splashFraction;
        }

        [Tooltip("Optional. If empty a placeholder glowing sphere is generated.")]
        [SerializeField] Projectile prefab;
        [SerializeField] float speed = 25f;
        [SerializeField] float lifetime = 3f;
        [SerializeField] float autoReleaseAfterFull = 1f;
        [SerializeField] Tier[] tiers =
        {
            new Tier { holdTime = 0f,   manaCost = 10f, damage = 12f, radius = 0.2f },
            new Tier { holdTime = 0.3f, manaCost = 20f, damage = 22f, radius = 0.3f },
            new Tier { holdTime = 0.8f, manaCost = 30f, damage = 35f, radius = 0.4f, splashRadius = 3f, splashFraction = 0.5f },
        };

        public override CastMode Mode => CastMode.Charge;
        public override int TierCount => Mathf.Max(1, tiers.Length);
        public override float MaxHold => (tiers.Length > 0 ? tiers[tiers.Length - 1].holdTime : 0f) + autoReleaseAfterFull;

        public override int TierForHold(float held)
        {
            int t = 0;
            for (int i = 1; i < tiers.Length; i++) if (held >= tiers[i].holdTime) t = i;
            return t;
        }

        public override float ManaCost(int tier) => tiers.Length == 0 ? 0f : tiers[Mathf.Clamp(tier, 0, tiers.Length - 1)].manaCost;

        /// <summary>Visual size of the charge glow for a tier.</summary>
        public float RadiusForTier(int tier) => tiers.Length == 0 ? 0.2f : tiers[Mathf.Clamp(tier, 0, tiers.Length - 1)].radius;

        public override void Execute(in SpellCastContext ctx)
        {
            if (tiers.Length == 0) return;
            Tier t = tiers[Mathf.Clamp(ctx.Tier, 0, tiers.Length - 1)];
            Quaternion rot = Quaternion.LookRotation(ctx.Direction);
            Projectile proj = prefab
                ? Instantiate(prefab, ctx.Origin, rot)
                : Projectile.CreatePlaceholder(ctx.Origin, rot, t.radius, Color);
            proj.Launch(ctx.Caster, ctx.Direction, new ProjectileParams
            {
                Speed = speed, Damage = t.damage, Radius = t.radius, Lifetime = lifetime,
                SplashRadius = t.splashRadius, SplashFraction = t.splashFraction,
            });
        }
    }
}
