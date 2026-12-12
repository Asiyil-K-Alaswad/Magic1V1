using System.Collections.Generic;
using ArcaneArena.Combat;
using ArcaneArena.Player;
using ArcaneArena.Spells;
using UnityEngine;

namespace ArcaneArena.Match
{
    /// <summary>
    /// Marks a combatant that scores and respawns through the MatchManager (player or training dummy).
    /// Fusion port: one per NetworkObject player; the name comes from the session/lobby.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class ArenaParticipant : MonoBehaviour
    {
        static readonly List<ArenaParticipant> all = new List<ArenaParticipant>();
        public static IReadOnlyList<ArenaParticipant> All => all;

        [SerializeField] string displayName = "Player";
        [Tooltip("Only for participants without a PlayerMotor (the dummy): pivot height above the spawn point.")]
        [SerializeField] float pivotHeight;

        public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;
        public Health Health { get; private set; }
        public Mana Mana { get; private set; }
        public SpellCaster Caster { get; private set; }
        public PlayerMotor Motor { get; private set; }

        void Awake()
        {
            Health = GetComponent<Health>();
            Mana = GetComponent<Mana>();
            Caster = GetComponent<SpellCaster>();
            Motor = GetComponent<PlayerMotor>();
        }

        void OnEnable()
        {
            if (!all.Contains(this)) all.Add(this);
            if (MatchManager.Instance) MatchManager.Instance.Register(this);
        }

        void OnDisable()
        {
            all.Remove(this);
            if (MatchManager.Instance) MatchManager.Instance.Unregister(this);
        }

        /// <summary>Full reset at a spawn point: HP, mana, cooldowns, plus spawn protection.</summary>
        public void RespawnAt(Vector3 position, Quaternion rotation, float spawnProtection)
        {
            Health.Respawn(); // re-enables colliders first, so the teleport below lands cleanly
            if (Motor) Motor.Teleport(position, rotation);
            else transform.SetPositionAndRotation(position + Vector3.up * pivotHeight, rotation);
            if (Mana) Mana.Refill();
            if (Caster) Caster.ResetState();
            if (spawnProtection > 0f) Health.GrantSpawnProtection(spawnProtection);
        }

    }
}
