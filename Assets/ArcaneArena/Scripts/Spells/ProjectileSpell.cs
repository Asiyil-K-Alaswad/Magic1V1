using UnityEngine;

namespace ArcaneArena.Spells
{
    [CreateAssetMenu(menuName = "Arcane Arena/Spells/Projectile", fileName = "ProjectileSpell")]
    public class ProjectileSpell : SpellDefinition
    {
        [Tooltip("Optional. If empty a placeholder glowing sphere is generated.")]
        [SerializeField] Projectile prefab;
        [SerializeField] float speed = 35f;
        [SerializeField] float damage = 15f;
        [SerializeField] float radius = 0.2f;
        [SerializeField] float lifetime = 3f;

        public override void Execute(in SpellCastContext ctx)
        {
            Quaternion rot = Quaternion.LookRotation(ctx.Direction);
            Projectile p = prefab
                ? Instantiate(prefab, ctx.Origin, rot)
                : Projectile.CreatePlaceholder(ctx.Origin, rot, radius, Color);
            p.Launch(ctx.Caster, ctx.Direction * speed, damage, radius, lifetime);
        }
    }
}
