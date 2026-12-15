using UnityEngine;

namespace ArcaneArena.Spells
{
    public struct SpellCastContext
    {
        public GameObject Caster;
        public Vector3 Origin;        // where the spell leaves the caster (cast point / hand)
        public Vector3 Direction;     // normalized, origin -> aim point
        public Vector3 AimPoint;      // world point under the crosshair
        public Vector3 MoveDirection; // world-space movement intent (normalized, or zero when standing still)
        public float LookYaw;         // degrees
        public int Tier;              // charge tier (0 for non-charged spells)
    }

    public enum CastMode
    {
        /// <summary>Fires on press (or repeatedly while held if RepeatWhileHeld).</summary>
        Instant,
        /// <summary>Hold to build tiers, release to fire. See ChargedProjectileSpell.</summary>
        Charge,
    }

    /// <summary>
    /// Data + behaviour for one spell. Add a new spell by subclassing and overriding Execute.
    /// Keep Execute free of local-only state (camera, input) so the host can run it from network input.
    /// Sigil spells are ordinary SpellDefinitions listed in SpellCaster's sigil table with a stroke sequence.
    /// </summary>
    public abstract class SpellDefinition : ScriptableObject
    {
        [SerializeField] string displayName = "Spell";
        [SerializeField] Color color = Color.white;
        [SerializeField, Min(0f)] float manaCost;
        [Tooltip("Seconds. Starts when the cast resolves. With several charges, this is the time per charge.")]
        [SerializeField, Min(0f)] float cooldown = 1f;
        [SerializeField, Min(1)] int charges = 1;
        [Tooltip("Keep casting while the button is held (each cast still respects the cooldown).")]
        [SerializeField] bool repeatWhileHeld;

        public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;
        public Color Color => color;
        public float Cooldown => cooldown;
        public int Charges => Mathf.Max(1, charges);
        public bool RepeatWhileHeld => repeatWhileHeld;

        public virtual CastMode Mode => CastMode.Instant;
        /// <summary>Casting this drops the caster out of sprint. Mobility spells (Teleport) override to false.</summary>
        public virtual bool BreaksSprint => true;
        /// <summary>Mana for a given charge tier. Non-charged spells ignore the tier.</summary>
        public virtual float ManaCost(int tier) => manaCost;
        /// <summary>Charge spells: tier reached after holding for <paramref name="held"/> seconds.</summary>
        public virtual int TierForHold(float held) => 0;
        public virtual int TierCount => 1;
        /// <summary>Charge spells: auto-release after this many seconds of holding.</summary>
        public virtual float MaxHold => float.PositiveInfinity;

        public abstract void Execute(in SpellCastContext ctx);
    }
}
