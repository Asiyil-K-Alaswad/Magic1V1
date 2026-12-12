using System;
using ArcaneArena.Combat;
using ArcaneArena.Core;
using UnityEngine;

namespace ArcaneArena.Spells
{
    /// <summary>
    /// Kinematic sphere-cast projectile (no Rigidbody, no tunnelling). Ignores its caster's hierarchy,
    /// gets absorbed by Shields, then damages any IDamageable.
    /// Fusion port: run the hit test on the host with Runner.LagCompensation.SphereCast / Raycast and
    /// replicate projectiles as tick-stamped data (or NetworkObjects for a first pass).
    /// </summary>
    public class Projectile : MonoBehaviour
    {
        [SerializeField] GameObject impactPrefab;

        /// <summary>(instigator, victim, damage dealt) — used by the HUD hit marker.</summary>
        public static event Action<GameObject, IDamageable, float> HitConfirmed;

        GameObject owner;
        Transform ownerTransform;
        Vector3 velocity;
        float damage, radius, dieAt;
        Color color = Color.white;
        bool launched;
        static readonly RaycastHit[] hits = new RaycastHit[16];

        public void Launch(GameObject caster, Vector3 initialVelocity, float dmg, float hitRadius, float lifetime)
        {
            owner = caster;
            ownerTransform = caster ? caster.transform : null;
            velocity = initialVelocity;
            damage = dmg;
            radius = hitRadius;
            dieAt = Time.time + lifetime;
            launched = true;
        }

        void Update()
        {
            if (!launched) return;
            if (Time.time >= dieAt) { Destroy(gameObject); return; }
            Simulate(Time.deltaTime);
        }

        void Simulate(float dt)
        {
            Vector3 step = velocity * dt;
            float dist = step.magnitude;
            if (dist <= 0f) return;
            Vector3 dir = step / dist;

            if (FindHit(transform.position, dir, dist, out RaycastHit hit))
            {
                Vector3 point = hit.distance <= 0f ? transform.position : hit.point;
                transform.position += dir * hit.distance;
                OnHit(hit.collider, point, dir);
                return;
            }
            transform.position += step;
        }

        bool FindHit(Vector3 origin, Vector3 dir, float dist, out RaycastHit best)
        {
            best = default;
            float bestDist = float.MaxValue;
            bool found = false;
            int n = Physics.SphereCastNonAlloc(origin, radius, dir, hits, dist, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                var col = h.collider;
                if (ownerTransform && col.transform.IsChildOf(ownerTransform)) continue;
                if (col.transform.IsChildOf(transform)) continue;
                if (col.isTrigger && !col.GetComponentInParent<Shield>()) continue; // only shield triggers block
                if (h.distance < bestDist) { best = h; bestDist = h.distance; found = true; }
            }
            return found;
        }

        void OnHit(Collider col, Vector3 point, Vector3 dir)
        {
            float remaining = damage;
            var damageable = col.GetComponentInParent<IDamageable>();

            // Shield bubble hit directly, or the body of someone who has a shield up.
            Shield shield = col.GetComponentInParent<Shield>();
            if (!shield && damageable is Component dc) shield = dc.GetComponentInChildren<Shield>();
            if (shield && shield.IsActive) remaining = shield.Absorb(remaining);

            if (remaining > 0f && damageable != null && !damageable.IsDead)
            {
                damageable.ApplyDamage(new DamageInfo(remaining, owner, point, dir));
                HitConfirmed?.Invoke(owner, damageable, remaining);
            }

            if (impactPrefab) Destroy(Instantiate(impactPrefab, point, Quaternion.LookRotation(-dir)), 2f);
            else ImpactFlash.Spawn(point, color, radius * 4f);
            Destroy(gameObject);
        }

        public static Projectile CreatePlaceholder(Vector3 position, Quaternion rotation, float radius, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Projectile (placeholder)";
            Destroy(go.GetComponent<Collider>());
            go.transform.SetPositionAndRotation(position, rotation);
            go.transform.localScale = Vector3.one * radius * 2f;
            go.GetComponent<Renderer>().sharedMaterial = RuntimeVisuals.GetUnlit(color);

            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.range = 4f;
            light.intensity = 2f;

            var trail = go.AddComponent<TrailRenderer>();
            trail.time = 0.15f;
            trail.startWidth = radius * 1.6f;
            trail.endWidth = 0f;
            trail.sharedMaterial = RuntimeVisuals.GetUnlit(color, transparent: true);

            var p = go.AddComponent<Projectile>();
            p.color = color;
            return p;
        }
    }
}
