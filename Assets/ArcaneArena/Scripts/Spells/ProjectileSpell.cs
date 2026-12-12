using UnityEngine;

namespace ArcaneArena.Spells
{
    /// <summary>Instant projectile (Arcane Bolt).</summary>
    [CreateAssetMenu(menuName = "Arcane Arena/Spells/Projectile", fileName = "ProjectileSpell")]
    public class ProjectileSpell : SpellDefinition
    {
        [Tooltip("Optional. If empty a placeholder glowing sphere is generated.")]
        [SerializeField] Projectile prefab;
        [SerializeField] float speed = 45f;
        [SerializeField] float damage = 8f;
        [SerializeField] float radius = 0.12f;
        [SerializeField] float lifetime = 2.5f;

        public override void Execute(in SpellCastContext ctx)
        {
            Quaternion rot = Quaternion.LookRotation(ctx.Direction);
            Projectile proj = prefab
                ? Instantiate(prefab, ctx.Origin, rot)
                : Projectile.CreatePlaceholder(ctx.Origin, rot, radius, Color);
            proj.Launch(ctx.Caster, ctx.Direction, new ProjectileParams
            {
                Speed = speed, Damage = damage, Radius = radius, Lifetime = lifetime,
            });
        }
    }
}
