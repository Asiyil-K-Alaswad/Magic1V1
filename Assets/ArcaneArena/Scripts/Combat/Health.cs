using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ArcaneArena.Combat
{
    public struct DamageInfo
    {
        public float Amount;
        public GameObject Instigator;
        public Vector3 Point;
        public Vector3 Direction;

        public DamageInfo(float amount, GameObject instigator, Vector3 point, Vector3 direction)
        {
            Amount = amount; Instigator = instigator; Point = point; Direction = direction;
        }
    }

    public interface IDamageable
    {
        bool IsDead { get; }
        /// <summary>Applies damage and returns how much was actually taken (0 if dead or invulnerable).</summary>
        float ApplyDamage(in DamageInfo info);
    }

    /// <summary>
    /// Health, death, respawn and invulnerability windows (teleport arrival, spawn protection).
    /// Networking: only the state authority (Fusion host) may call ApplyDamage/Respawn; with Fusion,
    /// Current/IsDead/invulnerability become [Networked] (TickTimers for the windows) and the
    /// events fire from a ChangeDetector in Render() so clients get the same callbacks.
    /// </summary>
    public class Health : MonoBehaviour, IDamageable
    {
        [SerializeField] float maxHealth = 100f;
        [Tooltip("Respawn in place after a delay. MatchManager turns this off and handles respawns itself.")]
        [SerializeField] bool autoRespawn = true;
        [SerializeField] float respawnDelay = 3f;
        [SerializeField] bool hideWhileDead = true;

        float current;
        float invulnerableUntil = float.NegativeInfinity;
        float spawnProtectedUntil = float.NegativeInfinity;
        readonly List<Renderer> hiddenRenderers = new List<Renderer>();
        readonly List<Collider> hiddenColliders = new List<Collider>();

        public float Max => maxHealth;
        public float Current => current;
        public float Normalized => maxHealth > 0f ? current / maxHealth : 0f;
        public bool IsDead { get; private set; }
        public bool AutoRespawn { get => autoRespawn; set => autoRespawn = value; }
        public bool IsSpawnProtected => Time.time < spawnProtectedUntil;
        public float SpawnProtectionRemaining => Mathf.Max(0f, spawnProtectedUntil - Time.time);
        public bool IsInvulnerable => IsSpawnProtected || Time.time < invulnerableUntil;

        public event Action<Health> Changed;
        public event Action<DamageInfo> Damaged;
        public event Action<DamageInfo> Died;
        public event Action Respawned;

        void Awake() => current = maxHealth;

        public float ApplyDamage(in DamageInfo info)
        {
            if (IsDead || info.Amount <= 0f || IsInvulnerable) return 0f;
            float taken = Mathf.Min(current, info.Amount);
            current -= taken;
            var dealt = info; dealt.Amount = taken;
            Damaged?.Invoke(dealt);
            Changed?.Invoke(this);
            if (current <= 0f) Die(dealt);
            return taken;
        }

        public void Heal(float amount)
        {
            if (IsDead || amount <= 0f) return;
            current = Mathf.Min(maxHealth, current + amount);
            Changed?.Invoke(this);
        }

        /// <summary>Short full-immunity window (e.g. Teleport arrival). Stacks by taking the later end time.</summary>
        public void GrantInvulnerability(float duration) =>
            invulnerableUntil = Mathf.Max(invulnerableUntil, Time.time + duration);

        /// <summary>Spawn protection: immune until it runs out or the player casts (see EndSpawnProtection).</summary>
        public void GrantSpawnProtection(float duration) => spawnProtectedUntil = Time.time + duration;
        public void EndSpawnProtection() => spawnProtectedUntil = float.NegativeInfinity;

        void Die(DamageInfo info)
        {
            IsDead = true;
            spawnProtectedUntil = invulnerableUntil = float.NegativeInfinity;
            if (hideWhileDead) SetHidden(true);
            Died?.Invoke(info);
            if (autoRespawn) StartCoroutine(RespawnAfterDelay());
        }

        IEnumerator RespawnAfterDelay()
        {
            yield return new WaitForSeconds(respawnDelay);
            Respawn();
        }

        public void Respawn()
        {
            current = maxHealth;
            IsDead = false;
            if (hideWhileDead) SetHidden(false);
            Changed?.Invoke(this);
            Respawned?.Invoke();
        }

        void SetHidden(bool hidden)
        {
            if (hidden)
            {
                hiddenRenderers.Clear(); hiddenColliders.Clear();
                foreach (var r in GetComponentsInChildren<Renderer>())
                    if (r.enabled) { r.enabled = false; hiddenRenderers.Add(r); }
                foreach (var c in GetComponentsInChildren<Collider>())
                    if (c.enabled) { c.enabled = false; hiddenColliders.Add(c); }
            }
            else
            {
                foreach (var r in hiddenRenderers) if (r) r.enabled = true;
                foreach (var c in hiddenColliders) if (c) c.enabled = true;
                hiddenRenderers.Clear(); hiddenColliders.Clear();
            }
        }
    }
}
