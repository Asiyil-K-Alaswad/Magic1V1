using System;
using System.Collections;
using System.Collections.Generic;
using ArcaneArena.Combat;
using UnityEngine;

namespace ArcaneArena.Match
{
    /// <summary>
    /// Endless duel: unlimited lives, +1 per kill, respawn after a delay at the spawn point furthest from
    /// the living opponents, full reset + spawn protection. The match only ends when a player leaves
    /// (handled by the networking layer later).
    /// Fusion port: lives on a host-owned NetworkObject; scores become a [Networked] dictionary/array and
    /// respawn timers TickTimers. Kill/score events fire from a ChangeDetector so every client's HUD updates.
    /// </summary>
    public class MatchManager : MonoBehaviour
    {
        public static MatchManager Instance { get; private set; }

        [SerializeField] float respawnDelay = 3f;
        [SerializeField] float spawnProtection = 1.5f;

        readonly HashSet<ArenaParticipant> registered = new HashSet<ArenaParticipant>();
        readonly Dictionary<ArenaParticipant, int> scores = new Dictionary<ArenaParticipant, int>();
        readonly Dictionary<ArenaParticipant, Action<DamageInfo>> deathHandlers = new Dictionary<ArenaParticipant, Action<DamageInfo>>();
        readonly Dictionary<ArenaParticipant, float> respawnAt = new Dictionary<ArenaParticipant, float>();

        /// <summary>(killer or null, victim).</summary>
        public event Action<ArenaParticipant, ArenaParticipant> Kill;
        public event Action ScoresChanged;

        public float RespawnDelay => respawnDelay;
        public IEnumerable<ArenaParticipant> Participants => registered;

        void Awake()
        {
            if (Instance && Instance != this) { Debug.LogWarning("[Arcane Arena] Second MatchManager ignored.", this); enabled = false; return; }
            Instance = this;
        }

        void OnEnable()
        {
            if (Instance != this) return;
            foreach (var p in ArenaParticipant.All) Register(p);
        }

        void OnDisable()
        {
            foreach (var p in new List<ArenaParticipant>(registered)) Unregister(p);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Register(ArenaParticipant p)
        {
            if (!p || Instance != this || !registered.Add(p)) return;
            if (!scores.ContainsKey(p)) scores[p] = 0;
            p.Health.AutoRespawn = false;
            Action<DamageInfo> handler = info => OnDied(p, info);
            deathHandlers[p] = handler;
            p.Health.Died += handler;
            ScoresChanged?.Invoke();
        }

        public void Unregister(ArenaParticipant p)
        {
            if (!p || !registered.Remove(p)) return;
            if (deathHandlers.TryGetValue(p, out var handler) && p.Health) p.Health.Died -= handler;
            deathHandlers.Remove(p);
            respawnAt.Remove(p);
            scores.Remove(p);
            ScoresChanged?.Invoke();
        }

        public int GetScore(ArenaParticipant p) => p && scores.TryGetValue(p, out int s) ? s : 0;

        /// <summary>Seconds until <paramref name="p"/> respawns, or 0 if alive.</summary>
        public float RespawnRemaining(ArenaParticipant p) =>
            p && respawnAt.TryGetValue(p, out float t) ? Mathf.Max(0f, t - Time.time) : 0f;

        void OnDied(ArenaParticipant victim, DamageInfo info)
        {
            ArenaParticipant killer = info.Instigator ? info.Instigator.GetComponentInParent<ArenaParticipant>() : null;
            if (killer == victim) killer = null;
            if (killer && registered.Contains(killer)) scores[killer] = GetScore(killer) + 1;

            Kill?.Invoke(killer, victim);
            ScoresChanged?.Invoke();
            StartCoroutine(RespawnLater(victim));
        }

        IEnumerator RespawnLater(ArenaParticipant victim)
        {
            respawnAt[victim] = Time.time + respawnDelay;
            yield return new WaitForSeconds(respawnDelay);
            respawnAt.Remove(victim);
            if (!victim || !registered.Contains(victim)) yield break;

            var point = PickSpawnPoint(victim);
            if (point) victim.RespawnAt(point.transform.position, point.transform.rotation, spawnProtection);
            else victim.RespawnAt(victim.transform.position, victim.transform.rotation, spawnProtection);
        }

        /// <summary>The spawn point whose nearest living opponent is furthest away.</summary>
        SpawnPoint PickSpawnPoint(ArenaParticipant victim)
        {
            SpawnPoint best = null;
            float bestScore = float.MinValue;
            foreach (var sp in SpawnPoint.All)
            {
                float nearest = float.MaxValue;
                foreach (var other in registered)
                {
                    if (other == victim || !other || other.Health.IsDead) continue;
                    nearest = Mathf.Min(nearest, Vector3.Distance(sp.transform.position, other.transform.position));
                }
                if (nearest > bestScore) { bestScore = nearest; best = sp; }
            }
            return best;
        }
    }
}
