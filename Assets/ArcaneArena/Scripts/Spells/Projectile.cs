using System;
using ArcaneArena.Combat;
using ArcaneArena.Core;
using UnityEngine;

namespace ArcaneArena.Spells
{
    [Serializable]
    public struct ProjectileParams
    {
        public float Speed;
        public float Damage;
        public float Radius;
        public float Lifetime;
        [Tooltip("0 = no splash.")]
        public float SplashRadius;
        [Range(0f, 1f)] public float SplashFraction;
    }

    /// <summary>
    /// Kinematic sphere-cast projectile (no Rigidbody, no tunnelling). Ignores its caster's hierarchy.
    /// Hitting a Ward: reflected during the parry window, otherwise absorbed (overflow goes to the Ward's owner).
    /// Then damages any IDamageable (players, Mud Wall) and optionally splashes.
    /// Fusion port: run the hit test on the host with Runner.LagCompensation.SphereCast / Raycast and
    /// replicate projectiles as tick-stamped data (or NetworkObjects for a first pass).
    /// </summary>
    public class Projectile : MonoBehaviour
    {
        [SerializeField] GameObject impactPrefab;

        /// <summary>A Ward parried this projectile (projectile, new owner). For SFX.</summary>
        public static event Action<Projectile, GameObject> Reflected;

        GameObject owner;
        Transform ownerTransform;
        Vector3 velocity;
        ProjectileParams p;
        float dieAt;
        Color color = Color.white;
        bool launched;
        static readonly RaycastHit[] hits = new RaycastHit[16];

        public GameObject Owner => owner;

        public void Launch(GameObject caster, Vector3 direction, in ProjectileParams parameters)
        {
            owner = caster;
            ownerTransform = caster ? caster.transform : null;
            p = parameters;
            velocity = direction.normalized * p.Speed;
            dieAt = Time.time + p.Lifetime;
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
            int n = Physics.SphereCastNonAlloc(origin, p.Radius, dir, hits, dist, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                var col = h.collider;
                if (ownerTransform && col.transform.IsChildOf(ownerTransform)) continue;
                if (col.transform.IsChildOf(transform)) continue;
                if (col.isTrigger && !col.GetComponentInParent<Shield>()) continue; // only Ward triggers block
                if (h.distance < bestDist) { best = h; bestDist = h.distance; found = true; }
            }
            return found;
        }

        void OnHit(Collider col, Vector3 point, Vector3 dir)
        {
            float remaining = p.Damage;
            IDamageable victim = null;

            Shield shield = col.isTrigger ? col.GetComponentInParent<Shield>() : null;
            if (shield && shield.IsActive)
            {
                if (shield.CanParry) { Reflect(shield, point, dir); return; }
                victim = shield.OwnerDamageable; // read first: a Ward that breaks below clears its owner
                remaining = shield.Absorb(remaining); // overflow from a breaking Ward reaches its owner; splash skips them
            }
            else
            {
                victim = col.GetComponentInParent<IDamageable>();
            }

            if (remaining > 0f && victim != null && !victim.IsDead)
            {
                float taken = victim.ApplyDamage(new DamageInfo(remaining, owner, point, dir));
                CombatEvents.RaiseHit(owner, victim, taken);
            }

            if (p.SplashRadius > 0f && p.SplashFraction > 0f)
                AreaDamage.Apply(point - dir * 0.1f, p.SplashRadius, p.Damage * p.SplashFraction, owner, exclude: victim);

            float flashSize = p.SplashRadius > 0f ? p.SplashRadius * 2f : p.Radius * 4f;
            if (impactPrefab) Destroy(Instantiate(impactPrefab, point, Quaternion.LookRotation(-dir)), 2f);
            else ImpactFlash.Spawn(point, color, flashSize);
            Destroy(gameObject);
        }

        /// <summary>Parry: the projectile now belongs to the Ward's owner and flies back at whoever cast it.</summary>
        void Reflect(Shield shield, Vector3 point, Vector3 dir)
        {
            GameObject originalOwner = owner;
            owner = shield.OwnerObject;
            ownerTransform = owner ? owner.transform : null;

            Vector3 newDir = -dir;
            if (originalOwner && originalOwner.activeInHierarchy)
            {
                var targetHealth = originalOwner.GetComponent<Health>();
                if (!targetHealth || !targetHealth.IsDead)
                {
                    var body = originalOwner.GetComponent<Collider>();
                    Vector3 targetPoint = body && body.enabled ? body.bounds.center : originalOwner.transform.position + Vector3.up * 1.1f;
                    Vector3 aim = targetPoint - point;
                    if (aim.sqrMagnitude > 0.01f) newDir = aim.normalized;
                }
            }
            velocity = newDir * p.Speed;
            transform.position = point + newDir * (p.Radius + 0.05f);
            dieAt = Time.time + p.Lifetime;

            ImpactFlash.Spawn(point, Color.white, 1.2f);
            Reflected?.Invoke(this, owner);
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

            var proj = go.AddComponent<Projectile>();
            proj.color = color;
            return proj;
        }
    }
}
