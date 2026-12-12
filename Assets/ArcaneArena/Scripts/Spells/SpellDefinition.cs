using UnityEngine;

namespace ArcaneArena.Spells
{
    public struct SpellCastContext
    {
        public GameObject Caster;
        public Vector3 Origin;     // where the spell leaves the caster (cast point / hand)
        public Vector3 Direction;  // normalized, origin -> aim point
        public Vector3 AimPoint;   // world point under the crosshair
    }

    /// <summary>
    /// Data + behaviour for one spell. Add a new spell by subclassing and overriding Execute.
    /// Keep Execute free of local-only state (camera, input) so the host can run it from network input.
    /// </summary>
    public abstract class SpellDefinition : ScriptableObject
    {
        [SerializeField] string displayName = "Spell";
        [SerializeField] Color color = Color.white;
        [SerializeField, Min(0f)] float cooldown = 1f;
        [Tooltip("Keep casting while the button is held (each cast still respects the cooldown).")]
        [SerializeField] bool repeatWhileHeld;

        public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;
        public Color Color => color;
        public float Cooldown => cooldown;
        public bool RepeatWhileHeld => repeatWhileHeld;

        public abstract void Execute(in SpellCastContext ctx);
    }
}
