using UnityEngine;

namespace ArcaneArena.Spells
{
    /// <summary>Ward: front-facing barrier that absorbs damage and parries projectiles in its first moments.</summary>
    [CreateAssetMenu(menuName = "Arcane Arena/Spells/Shield", fileName = "ShieldSpell")]
    public class ShieldSpell : SpellDefinition
    {
        [Tooltip("Optional. Needs a trigger collider + renderer. If empty a placeholder slab is generated.")]
        [SerializeField] Shield prefab;
        [Tooltip("Width, height, thickness of the barrier (placeholder only).")]
        [SerializeField] Vector3 size = new Vector3(2f, 2.2f, 0.25f);
        [Tooltip("Barrier centre relative to the caster: up and forward.")]
        [SerializeField] Vector3 offset = new Vector3(0f, 1f, 0.9f);
        [SerializeField] float absorbAmount = 40f;
        [SerializeField] float duration = 1.5f;
        [Tooltip("Projectiles that hit within this many seconds of casting are reflected.")]
        [SerializeField] float parryWindow = 0.2f;
        [SerializeField, Range(0.1f, 1f)] float moveSpeedMultiplier = 1f;

        public override void Execute(in SpellCastContext ctx)
        {
            Transform caster = ctx.Caster.transform;
            var existing = caster.GetComponentInChildren<Shield>();
            if (existing) existing.End();

            Shield s = prefab ? Instantiate(prefab, caster) : Shield.CreatePlaceholder(caster, size, Color);
            s.transform.localPosition = offset;
            s.transform.localRotation = Quaternion.identity;
            s.Activate(ctx.Caster, absorbAmount, duration, parryWindow, moveSpeedMultiplier);
        }
    }
}
