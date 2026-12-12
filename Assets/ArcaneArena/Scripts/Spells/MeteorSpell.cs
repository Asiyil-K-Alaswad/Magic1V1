using ArcaneArena.Combat;
using ArcaneArena.Core;
using UnityEngine;

namespace ArcaneArena.Spells
{
    /// <summary>
    /// Meteor (sigil spell): marks a ground circle at the crosshair, then after a delay deals damage to
    /// everyone inside. Comes from above, so Ward and cover don't block it; the counter is to leave the circle.
    /// </summary>
    [CreateAssetMenu(menuName = "Arcane Arena/Spells/Meteor", fileName = "MeteorSpell")]
    public class MeteorSpell : SpellDefinition
    {
        [SerializeField] float radius = 4f;
        [SerializeField] float delay = 1f;
        [SerializeField] float damage = 40f;
        [Tooltip("Aim points further than this (horizontally) are pulled back toward the caster.")]
        [SerializeField] float maxRange = 35f;

        static readonly RaycastHit[] hits = new RaycastHit[16];

        public override void Execute(in SpellCastContext ctx)
        {
            Vector3 casterPos = ctx.Caster.transform.position;
            Vector3 target = ctx.AimPoint;
            Vector3 flat = target - casterPos; flat.y = 0f;
            if (flat.magnitude > maxRange) target = casterPos + flat.normalized * maxRange + Vector3.up * (target.y - casterPos.y);

            MeteorStrike.Spawn(FindGround(target, casterPos.y, ctx.Caster.transform), radius, delay, damage, ctx.Caster, Color);
        }

        /// <summary>Drops the aim point onto the floor beneath it, ignoring characters. Falls back to the caster's floor height.</summary>
        static Vector3 FindGround(Vector3 point, float fallbackY, Transform caster)
        {
            Vector3 origin = point + Vector3.up * 0.5f;
            int n = Physics.RaycastNonAlloc(origin, Vector3.down, hits, 50f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            Vector3 ground = new Vector3(point.x, fallbackY, point.z);
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                if (h.collider.transform.IsChildOf(caster)) continue;
                if (h.collider.GetComponentInParent<IDamageable>() != null) continue; // players, dummy, Mud Wall
                if (h.distance < best) { best = h.distance; ground = h.point; }
            }
            return ground;
        }
    }

    /// <summary>The telegraph disc, the falling rock, and the delayed area hit.</summary>
    public class MeteorStrike : MonoBehaviour
    {
        const float FallHeight = 18f;

        float radius, damage, startTime, impactTime;
        GameObject instigator;
        Color color;
        Material discMat;
        Transform rock;

        public static MeteorStrike Spawn(Vector3 ground, float radius, float delay, float damage, GameObject instigator, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "Meteor Telegraph";
            Destroy(go.GetComponent<Collider>());
            go.transform.position = ground + Vector3.up * 0.03f;
            go.transform.localScale = new Vector3(radius * 2f, 0.01f, radius * 2f);

            var strike = go.AddComponent<MeteorStrike>();
            var c = color; c.a = 0.35f;
            strike.discMat = RuntimeVisuals.CreateUnlit(c, transparent: true);
            go.GetComponent<Renderer>().sharedMaterial = strike.discMat;

            var rockGO = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            rockGO.name = "Meteor";
            Destroy(rockGO.GetComponent<Collider>());
            rockGO.transform.position = ground + Vector3.up * FallHeight;
            rockGO.transform.localScale = Vector3.one * 1.2f;
            rockGO.GetComponent<Renderer>().sharedMaterial = RuntimeVisuals.GetUnlit(color);
            var trail = rockGO.AddComponent<TrailRenderer>();
            trail.time = 0.3f; trail.startWidth = 1.1f; trail.endWidth = 0f;
            trail.sharedMaterial = RuntimeVisuals.GetUnlit(color, transparent: true);

            strike.rock = rockGO.transform;
            strike.radius = radius;
            strike.damage = damage;
            strike.instigator = instigator;
            strike.color = color;
            strike.startTime = Time.time;
            strike.impactTime = Time.time + delay;
            return strike;
        }

        void Update()
        {
            float total = Mathf.Max(0.01f, impactTime - startTime);
            float k = Mathf.Clamp01((Time.time - startTime) / total);

            if (discMat)
            {
                var c = color;
                c.a = Mathf.Lerp(0.2f, 0.6f, k) + 0.1f * Mathf.Sin(Time.time * 30f); // pulses faster-feeling as it closes
                RuntimeVisuals.SetColor(discMat, c);
            }
            if (rock) rock.position = transform.position + Vector3.up * (FallHeight * (1f - k * k));

            if (Time.time >= impactTime) Impact();
        }

        void Impact()
        {
            AreaDamage.Apply(transform.position, radius, damage, instigator, blockedByCover: false, sphere: false, height: 3f);
            ImpactFlash.Spawn(transform.position + Vector3.up * 0.5f, color, radius * 2f);
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (rock) Destroy(rock.gameObject);
            if (discMat) Destroy(discMat);
        }
    }
}
