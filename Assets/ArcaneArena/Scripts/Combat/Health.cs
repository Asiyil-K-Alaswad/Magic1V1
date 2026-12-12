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
        void ApplyDamage(in DamageInfo info);
    }

    /// <summary>
    /// Health, death and respawn. Networking: only the state authority (Fusion host) may call
    /// ApplyDamage/Respawn; with Fusion, Current/IsDead become [Networked] properties and the
    /// events fire from a ChangeDetector in Render() so clients get the same callbacks.
    /// </summary>
    public class Health : MonoBehaviour, IDamageable
    {
        [SerializeField] float maxHealth = 100f;
        [SerializeField] bool autoRespawn = true;
        [SerializeField] float respawnDelay = 3f;
        [SerializeField] bool hideWhileDead = true;

        float current;
        readonly List<Renderer> hiddenRenderers = new List<Renderer>();
        readonly List<Collider> hiddenColliders = new List<Collider>();

        public float Max => maxHealth;
        public float Current => current;
        public float Normalized => maxHealth > 0f ? current / maxHealth : 0f;
        public bool IsDead { get; private set; }

        public event Action<Health> Changed;
        public event Action<DamageInfo> Damaged;
        public event Action<DamageInfo> Died;
        public event Action Respawned;

        void Awake() => current = maxHealth;

        public void ApplyDamage(in DamageInfo info)
        {
            if (IsDead || info.Amount <= 0f) return;
            current = Mathf.Max(0f, current - info.Amount);
            Damaged?.Invoke(info);
            Changed?.Invoke(this);
            if (current <= 0f) Die(info);
        }

        public void Heal(float amount)
        {
            if (IsDead || amount <= 0f) return;
            current = Mathf.Min(maxHealth, current + amount);
            Changed?.Invoke(this);
        }

        void Die(DamageInfo info)
        {
            IsDead = true;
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
