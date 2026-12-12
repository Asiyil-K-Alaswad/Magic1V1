using System.Collections.Generic;
using ArcaneArena.Combat;
using ArcaneArena.Core;
using ArcaneArena.Player;
using UnityEngine;

namespace ArcaneArena.Spells
{
    /// <summary>
    /// Solid earth wall with HP. Blocks movement, spells and line of sight for both players.
    /// Collapses when its HP or lifetime runs out and leaves a slowing MudPatch behind.
    /// Fusion port: a NetworkObject spawned by the host with [Networked] HP + despawn TickTimer.
    /// </summary>
    public class MudWall : MonoBehaviour, IDamageable
    {
        float maxHp, hp, collapseAt, patchDuration, patchSlow;
        Vector3 patchSize;
        Material material;
        Color baseColor;
        bool collapsed;

        public bool IsDead => collapsed;

        public void Init(float hitPoints, float lifetime, Vector3 mudPatchSize, float mudDuration, float mudSlowMultiplier)
        {
            maxHp = hp = hitPoints;
            collapseAt = Time.time + lifetime;
            patchSize = mudPatchSize;
            patchDuration = mudDuration;
            patchSlow = mudSlowMultiplier;

            var r = GetComponent<Renderer>();
            if (r)
            {
                material = r.material;
                baseColor = material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : material.color;
            }
            PushOutOverlappingCharacters();
        }

        public float ApplyDamage(in DamageInfo info)
        {
            if (collapsed || info.Amount <= 0f) return 0f;
            float taken = Mathf.Min(hp, info.Amount);
            hp -= taken;
            if (material)
                RuntimeVisuals.SetColor(material, Color.Lerp(baseColor * 0.45f, baseColor, maxHp > 0f ? hp / maxHp : 0f));
            if (hp <= 0f) Collapse();
            return taken;
        }

        void Update()
        {
            if (!collapsed && Time.time >= collapseAt) Collapse();
        }

        void Collapse()
        {
            if (collapsed) return;
            collapsed = true;
            Vector3 floor = transform.position - Vector3.up * (transform.localScale.y * 0.5f);
            MudPatch.Create(floor, transform.rotation, patchSize, patchDuration, patchSlow, baseColor);
            ImpactFlash.Spawn(transform.position, baseColor, 3f);
            Destroy(gameObject);
        }

        /// <summary>Anyone standing where the wall appears is shoved out of the nearer face, so nobody gets stuck inside.</summary>
        void PushOutOverlappingCharacters()
        {
            var cols = Physics.OverlapBox(transform.position, transform.localScale * 0.5f, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            var moved = new HashSet<CharacterController>();
            foreach (var c in cols)
            {
                if (!(c is CharacterController cc) || !moved.Add(cc)) continue;
                Vector3 local = transform.InverseTransformPoint(cc.transform.position);
                float halfDepth = 0.5f; // local box spans -0.5..0.5 before scale
                float side = local.z >= 0f ? 1f : -1f;
                float worldPush = (halfDepth * transform.localScale.z + cc.radius + 0.05f) * side - local.z * transform.localScale.z;
                Vector3 target = cc.transform.position + transform.forward * worldPush;
                var motor = cc.GetComponent<PlayerMotor>();
                if (motor) motor.Blink(target);
                else { cc.enabled = false; cc.transform.position = target; cc.enabled = true; }
            }
        }

        void OnDestroy()
        {
            if (material) Destroy(material);
        }

        public static MudWall CreatePlaceholder(Vector3 groundCenter, Quaternion rotation, Vector3 size, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Mud Wall";
            go.transform.SetPositionAndRotation(groundCenter + Vector3.up * (size.y * 0.5f), rotation);
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = RuntimeVisuals.GetUnlit(color);
            return go.AddComponent<MudWall>();
        }
    }

    /// <summary>Flat ground patch that slows any PlayerMotor standing on it. No collider: it polls an overlap box.</summary>
    public class MudPatch : MonoBehaviour
    {
        static readonly Collider[] overlaps = new Collider[16];
        readonly HashSet<PlayerMotor> inside = new HashSet<PlayerMotor>();
        readonly HashSet<PlayerMotor> frame = new HashSet<PlayerMotor>();
        readonly List<PlayerMotor> scratch = new List<PlayerMotor>();
        Vector3 halfExtents;
        float endAt, slow;

        public static MudPatch Create(Vector3 floorCenter, Quaternion rotation, Vector3 size, float duration, float slowMultiplier, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Mud Patch";
            Destroy(go.GetComponent<Collider>());
            go.transform.SetPositionAndRotation(floorCenter + Vector3.up * 0.02f, rotation);
            go.transform.localScale = new Vector3(size.x, 0.04f, size.z);
            var c = color * 0.6f; c.a = 0.85f;
            go.GetComponent<Renderer>().sharedMaterial = RuntimeVisuals.GetUnlit(c, transparent: true);

            var patch = go.AddComponent<MudPatch>();
            patch.halfExtents = new Vector3(size.x * 0.5f, 1f, size.z * 0.5f); // tall enough to catch capsules
            patch.endAt = Time.time + duration;
            patch.slow = slowMultiplier;
            return patch;
        }

        void Update()
        {
            if (Time.time >= endAt) { Destroy(gameObject); return; }

            frame.Clear();
            Vector3 center = transform.position + Vector3.up * halfExtents.y;
            int n = Physics.OverlapBoxNonAlloc(center, halfExtents, overlaps, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var motor = overlaps[i].GetComponentInParent<PlayerMotor>();
                if (motor && frame.Add(motor) && inside.Add(motor)) motor.SetSpeedModifier(this, slow);
            }

            scratch.Clear();
            foreach (var m in inside) if (!frame.Contains(m)) scratch.Add(m);
            foreach (var m in scratch) { inside.Remove(m); if (m) m.ClearSpeedModifier(this); }
        }

        void OnDestroy()
        {
            foreach (var m in inside) if (m) m.ClearSpeedModifier(this);
            inside.Clear();
        }
    }
}
