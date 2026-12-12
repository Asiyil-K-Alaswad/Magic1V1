using ArcaneArena.Combat;
using ArcaneArena.Spells;
using UnityEngine;

namespace ArcaneArena.Dev
{
    /// <summary>Offline stand-in for the second player: turns to face the target and casts on a timer.
    /// Defaults to a half-charge Fireball, slow enough to practise Ward parries. Untick "Cast Enabled" for a passive target.
    /// Bypasses mana and cooldowns on purpose.</summary>
    public class TrainingDummyCaster : MonoBehaviour
    {
        [SerializeField] SpellDefinition spell;
        [Tooltip("Charge tier for charge spells (0 = tap).")]
        [SerializeField] int tier = 1;
        [SerializeField] Transform target;
        [SerializeField] bool castEnabled = true;
        [SerializeField] float interval = 2.5f;
        [SerializeField] float range = 40f;
        [SerializeField] float castHeight = 0.4f;   // relative to this transform's position
        [SerializeField] float targetHeight = 1.1f; // relative to the target's position

        Health health;
        Health targetHealth;
        float nextCast;

        void Awake()
        {
            health = GetComponent<Health>();
            nextCast = Time.time + interval;
        }

        void Start()
        {
            if (target) targetHealth = target.GetComponent<Health>();
        }

        void Update()
        {
            if (!target || (health && health.IsDead)) return;

            Vector3 flat = target.position - transform.position; flat.y = 0f;
            if (flat.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flat), 1f - Mathf.Exp(-8f * Time.deltaTime));

            if (!castEnabled || !spell || Time.time < nextCast) return;
            if (targetHealth && targetHealth.IsDead) return;
            nextCast = Time.time + interval;

            Vector3 origin = transform.position + Vector3.up * castHeight + transform.forward * 0.6f;
            Vector3 aim = target.position + Vector3.up * targetHeight;
            if ((aim - origin).sqrMagnitude > range * range) return;

            spell.Execute(new SpellCastContext
            {
                Caster = gameObject,
                Origin = origin,
                Direction = (aim - origin).normalized,
                AimPoint = aim,
                LookYaw = transform.eulerAngles.y,
                Tier = tier,
            });
        }
    }
}
