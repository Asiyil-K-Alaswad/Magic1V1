using ArcaneArena.Combat;
using ArcaneArena.Core;
using ArcaneArena.Player;
using UnityEngine;

namespace ArcaneArena.Spells
{
    /// <summary>
    /// Teleport a fixed distance in the movement direction (forward if standing still). Stops short of walls
    /// via a capsule cast, so you can't blink through cover or out of the arena. Brief invulnerability on arrival.
    /// Movement interplay (see PlayerMotor.Blink): keeps sprint, redirects momentum along the blink, works in the
    /// air (always horizontal; the first air blink per jump cancels the fall), and never refunds a jump.
    /// </summary>
    [CreateAssetMenu(menuName = "Arcane Arena/Spells/Teleport", fileName = "TeleportSpell")]
    public class TeleportSpell : SpellDefinition
    {
        [SerializeField] float distance = 8f;
        [SerializeField] float arrivalInvulnerability = 0.15f;
        [SerializeField] float wallPadding = 0.05f;

        static readonly RaycastHit[] hits = new RaycastHit[16];

        public override bool BreaksSprint => false;

        public override void Execute(in SpellCastContext ctx)
        {
            var motor = ctx.Caster.GetComponent<PlayerMotor>();
            var cc = motor ? motor.Controller : ctx.Caster.GetComponent<CharacterController>();
            Transform t = ctx.Caster.transform;

            Vector3 dir = ctx.MoveDirection.sqrMagnitude > 0.01f ? ctx.MoveDirection : Quaternion.Euler(0f, ctx.LookYaw, 0f) * Vector3.forward;
            dir.y = 0f;
            dir.Normalize();

            Vector3 start = t.position;
            float travel = distance;
            if (cc)
            {
                float radius = cc.radius;
                Vector3 center = t.TransformPoint(cc.center);
                float half = Mathf.Max(0f, cc.height * 0.5f - radius);
                Vector3 p1 = center + Vector3.up * half;
                Vector3 p2 = center - Vector3.up * half + Vector3.up * cc.stepOffset; // skim over tiny floor seams
                int n = Physics.CapsuleCastNonAlloc(p1, p2, radius, dir, hits, distance, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    var h = hits[i];
                    if (h.collider.transform.IsChildOf(t)) continue;
                    if (h.distance <= 0f) continue; // already touching: ignore rather than pin
                    travel = Mathf.Min(travel, Mathf.Max(0f, h.distance - wallPadding));
                }
            }
            Vector3 end = start + dir * travel;

            if (motor) motor.Blink(end, dir);
            else t.position = end;

            var health = ctx.Caster.GetComponent<Health>();
            if (health) health.GrantInvulnerability(arrivalInvulnerability);

            Vector3 chest = Vector3.up * 1f;
            ImpactFlash.Spawn(start + chest, Color, 1.4f);
            ImpactFlash.Spawn(end + chest, Color, 1.8f);
        }
    }
}
