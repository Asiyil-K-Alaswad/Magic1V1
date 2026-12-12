using System.Collections.Generic;
using UnityEngine;

namespace ArcaneArena.Combat
{
    /// <summary>
    /// Radius damage shared by Fireball splash and Meteor. Optional cover check: a ray from the blast
    /// centre to each victim stops at solid geometry (pillars, Mud Wall) and is soaked by any active
    /// IDamageBlocker (Ward) it passes through.
    /// Fusion port: run on the host only.
    /// </summary>
    public static class AreaDamage
    {
        static readonly Collider[] overlaps = new Collider[64];
        static readonly RaycastHit[] rayHits = new RaycastHit[32];
        static readonly HashSet<IDamageable> seen = new HashSet<IDamageable>();

        /// <param name="exclude">Already damaged directly (e.g. Fireball's direct-hit victim); skipped.</param>
        /// <param name="sphere">true: 3D sphere. false: vertical cylinder of <paramref name="height"/> from the centre up (ground circles).</param>
        public static void Apply(Vector3 center, float radius, float damage, GameObject instigator,
            IDamageable exclude = null, bool blockedByCover = true, bool sphere = true, float height = 3f)
        {
            if (radius <= 0f || damage <= 0f) return;
            seen.Clear();
            Transform instigatorRoot = instigator ? instigator.transform : null;

            int n = sphere
                ? Physics.OverlapSphereNonAlloc(center, radius, overlaps, ~0, QueryTriggerInteraction.Ignore)
                : Physics.OverlapCapsuleNonAlloc(center, center + Vector3.up * height, radius, overlaps, ~0, QueryTriggerInteraction.Ignore);

            for (int i = 0; i < n; i++)
            {
                var col = overlaps[i];
                var target = col.GetComponentInParent<IDamageable>();
                if (target == null || target == exclude || target.IsDead || !seen.Add(target)) continue;
                if (instigatorRoot && target is Component tc && tc.transform.IsChildOf(instigatorRoot)) continue; // no self-damage

                Vector3 targetPoint = col.bounds.center;

                float amount = damage;
                if (blockedByCover && !TraceCover(center, targetPoint, col, ref amount)) continue;
                if (amount <= 0f) continue;

                Vector3 dir = targetPoint - center;
                dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector3.up;
                float taken = target.ApplyDamage(new DamageInfo(amount, instigator, targetPoint, dir));
                CombatEvents.RaiseHit(instigator, target, taken);
            }
            seen.Clear();
        }

        /// <summary>false if solid cover fully blocks the blast. Blockers on the way soak from <paramref name="amount"/>.</summary>
        static bool TraceCover(Vector3 from, Vector3 to, Collider targetCollider, ref float amount)
        {
            Vector3 delta = to - from;
            float dist = delta.magnitude;
            if (dist < 0.01f) return true;
            Vector3 dir = delta / dist;

            int n = Physics.RaycastNonAlloc(from, dir, rayHits, dist, ~0, QueryTriggerInteraction.Collide);
            System.Array.Sort(rayHits, 0, n, HitDistanceComparer.Instance);
            Transform targetRoot = (targetCollider.GetComponentInParent<IDamageable>() as Component)?.transform;

            for (int i = 0; i < n; i++)
            {
                var c = rayHits[i].collider;
                if (targetRoot && c.transform.IsChildOf(targetRoot))
                {
                    // A Ward on the target itself still protects it if the blast comes from the front.
                    var ownBlocker = c.GetComponentInParent<IDamageBlocker>();
                    if (c.isTrigger && ownBlocker != null && ownBlocker.IsActive) { amount = ownBlocker.Absorb(amount); if (amount <= 0f) return false; continue; }
                    if (c == targetCollider) return true;
                    continue;
                }
                if (c.isTrigger)
                {
                    var blocker = c.GetComponentInParent<IDamageBlocker>();
                    if (blocker != null && blocker.IsActive) { amount = blocker.Absorb(amount); if (amount <= 0f) return false; }
                    continue;
                }
                return false; // solid cover in the way
            }
            return true;
        }

        sealed class HitDistanceComparer : IComparer<RaycastHit>
        {
            public static readonly HitDistanceComparer Instance = new HitDistanceComparer();
            public int Compare(RaycastHit a, RaycastHit b) => a.distance.CompareTo(b.distance);
        }
    }
}
