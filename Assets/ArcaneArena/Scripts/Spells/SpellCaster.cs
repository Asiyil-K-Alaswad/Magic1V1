using System;
using ArcaneArena.Combat;
using ArcaneArena.Core;
using UnityEngine;

namespace ArcaneArena.Spells
{
    /// <summary>
    /// Spell slots (LMB, RMB, Q, E), cooldowns and casting from a PlayerInputState.
    /// Networking seam: Simulate() only reads input, so on the Fusion host it runs from GetInput().
    /// Replace readyAt floats with [Networked, Capacity(4)] NetworkArray&lt;TickTimer&gt; and the previous
    /// buttons with a [Networked] NetworkButtons when porting.
    /// </summary>
    public class SpellCaster : MonoBehaviour
    {
        public const int MaxSlots = 4;

        [Serializable]
        public class SpellSlot
        {
            public SpellDefinition spell;
        }

        [SerializeField] SpellSlot[] slots = new SpellSlot[MaxSlots];
        [SerializeField] Transform castPoint;

        readonly float[] readyAt = new float[MaxSlots];
        uint previousButtons;
        float lastTime;
        Health health;

        /// <summary>Raised after a spell is executed (slot index, spell). Hook VFX/SFX/animation here.</summary>
        public event Action<int, SpellDefinition> SpellCast;

        public int SlotCount => Mathf.Min(slots.Length, MaxSlots);
        public Transform CastPoint => castPoint ? castPoint : transform;

        void Awake() => health = GetComponent<Health>();

        public SpellDefinition GetSpell(int slot) =>
            slot >= 0 && slot < SlotCount && slots[slot] != null ? slots[slot].spell : null;

        public float CooldownRemaining(int slot) =>
            slot >= 0 && slot < MaxSlots ? Mathf.Max(0f, readyAt[slot] - lastTime) : 0f;

        public float CooldownFraction(int slot)
        {
            var spell = GetSpell(slot);
            if (!spell || spell.Cooldown <= 0f) return 0f;
            return Mathf.Clamp01(CooldownRemaining(slot) / spell.Cooldown);
        }

        public void Simulate(in PlayerInputState input, float time)
        {
            lastTime = time;
            uint pressed = input.PressedSince(previousButtons);
            previousButtons = input.Buttons;
            if (health && health.IsDead) return;

            for (int i = 0; i < SlotCount; i++)
            {
                var spell = GetSpell(i);
                if (!spell) continue;
                InputButton b = PlayerInputState.CastButton(i);
                bool trigger = PlayerInputState.Has(pressed, b) || (spell.RepeatWhileHeld && input.IsDown(b));
                if (trigger) TryCast(i, input.AimPoint, time);
            }
        }

        public bool TryCast(int slot, Vector3 aimPoint, float time)
        {
            var spell = GetSpell(slot);
            if (!spell || time < readyAt[slot]) return false;

            Vector3 origin = CastPoint.position;
            Vector3 dir = aimPoint - origin;
            // Aim point behind or right on top of the hand (hugging a wall): fall back to body forward.
            if (dir.sqrMagnitude < 0.25f || Vector3.Dot(dir, transform.forward) < 0f)
                dir = transform.forward;
            dir.Normalize();

            readyAt[slot] = time + spell.Cooldown;
            spell.Execute(new SpellCastContext
            {
                Caster = gameObject,
                Origin = origin,
                Direction = dir,
                AimPoint = aimPoint,
            });
            SpellCast?.Invoke(slot, spell);
            return true;
        }
    }
}
