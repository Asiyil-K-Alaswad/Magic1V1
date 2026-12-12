using UnityEngine;

namespace ArcaneArena.Spells
{
    /// <summary>Mud Wall: raises a wall a fixed distance ahead (along the look yaw), facing the caster.</summary>
    [CreateAssetMenu(menuName = "Arcane Arena/Spells/Mud Wall", fileName = "MudWallSpell")]
    public class MudWallSpell : SpellDefinition
    {
        [Tooltip("Optional. Needs a solid collider and a MudWall component. If empty a placeholder box is generated.")]
        [SerializeField] MudWall prefab;
        [SerializeField] float distance = 6f;
        [Tooltip("Width, height, thickness.")]
        [SerializeField] Vector3 size = new Vector3(4f, 3f, 0.8f);
        [SerializeField] float hitPoints = 60f;
        [SerializeField] float lifetime = 4f;
        [Header("Mud patch left when it collapses")]
        [Tooltip("Width, (unused), depth.")]
        [SerializeField] Vector3 mudPatchSize = new Vector3(4f, 0f, 3f);
        [SerializeField] float mudDuration = 2f;
        [SerializeField, Range(0f, 1f)] float mudSpeedMultiplier = 0.75f;

        public override void Execute(in SpellCastContext ctx)
        {
            Quaternion yaw = Quaternion.Euler(0f, ctx.LookYaw, 0f);
            Vector3 feet = ctx.Caster.transform.position; // flat arena: the caster's feet are floor height
            Vector3 groundCenter = feet + yaw * Vector3.forward * distance;

            MudWall wall;
            if (prefab)
            {
                wall = Instantiate(prefab, groundCenter + Vector3.up * (size.y * 0.5f), yaw);
                wall.transform.localScale = size;
            }
            else wall = MudWall.CreatePlaceholder(groundCenter, yaw, size, Color);
            wall.Init(hitPoints, lifetime, mudPatchSize, mudDuration, mudSpeedMultiplier);
        }
    }
}
