using UnityEngine;

namespace ArcaneArena.Spells
{
    [CreateAssetMenu(menuName = "Arcane Arena/Spells/Shield", fileName = "ShieldSpell")]
    public class ShieldSpell : SpellDefinition
    {
        [Tooltip("Optional. Needs a trigger collider + renderer. If empty a placeholder bubble is generated.")]
        [SerializeField] Shield prefab;
        [SerializeField] float radius = 1.3f;
        [SerializeField] float centerHeight = 0.95f;
        [SerializeField] float absorbAmount = 60f;
        [SerializeField] float duration = 3f;
        [SerializeField, Range(0.1f, 1f)] float moveSpeedMultiplier = 0.7f;

        public override void Execute(in SpellCastContext ctx)
        {
            Transform caster = ctx.Caster.transform;
            var existing = caster.GetComponentInChildren<Shield>();
            if (existing) existing.End();

            Shield s = prefab ? Instantiate(prefab, caster) : Shield.CreatePlaceholder(caster, radius, Color);
            s.transform.localPosition = Vector3.up * centerHeight;
            s.transform.localRotation = Quaternion.identity;
            s.Activate(ctx.Caster, absorbAmount, duration, moveSpeedMultiplier);
        }
    }
}
