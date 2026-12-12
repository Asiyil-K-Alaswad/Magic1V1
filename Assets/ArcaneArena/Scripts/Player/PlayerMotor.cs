using System.Collections.Generic;
using ArcaneArena.Combat;
using ArcaneArena.Core;
using UnityEngine;

namespace ArcaneArena.Player
{
    /// <summary>
    /// CharacterController movement on a flat arena (no jump, no sprint: Shift is Teleport).
    /// All gameplay lives in Simulate(input, dt) so it can be driven by OfflinePlayerDriver now and by
    /// FixedUpdateNetwork later. (With Fusion, swap CharacterController for Fusion's
    /// NetworkCharacterController / Simple KCC and keep the same input -> velocity logic.)
    /// Shooter-style: the body always faces the look yaw, movement is camera-relative strafing.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerMotor : MonoBehaviour
    {
        [SerializeField] float walkSpeed = 5.5f;
        [SerializeField] float acceleration = 50f;
        [SerializeField] float gravity = -25f;
        [SerializeField] float turnSharpness = 25f;

        CharacterController cc;
        Health health;
        Vector3 velocity;
        Vector3 spawnPosition;
        Quaternion spawnRotation;
        readonly Dictionary<object, float> speedModifiers = new Dictionary<object, float>();
        float speedMultiplier = 1f;

        /// <summary>Product of all active speed modifiers (charging, sigil, mud...). 1 = normal.</summary>
        public float SpeedMultiplier => speedMultiplier;
        public Vector3 Velocity => velocity;
        public bool IsGrounded => cc && cc.isGrounded;
        public CharacterController Controller => cc;

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            health = GetComponent<Health>();
            spawnPosition = transform.position;
            spawnRotation = transform.rotation;
            if (health) health.Respawned += OnRespawned;
        }

        void OnDestroy()
        {
            if (health) health.Respawned -= OnRespawned;
        }

        /// <summary>Adds or replaces the slow/haste from <paramref name="source"/>. Modifiers multiply.</summary>
        public void SetSpeedModifier(object source, float multiplier)
        {
            speedModifiers[source] = Mathf.Max(0f, multiplier);
            Recompute();
        }

        public void ClearSpeedModifier(object source)
        {
            if (speedModifiers.Remove(source)) Recompute();
        }

        public void ClearAllSpeedModifiers()
        {
            speedModifiers.Clear();
            Recompute();
        }

        void Recompute()
        {
            speedMultiplier = 1f;
            foreach (var m in speedModifiers.Values) speedMultiplier *= m;
        }

        public void Simulate(in PlayerInputState input, float dt)
        {
            if (health && health.IsDead) return;
            if (!cc.enabled) return;

            Quaternion yawRot = Quaternion.Euler(0f, input.LookYaw, 0f);
            Vector3 wish = yawRot * new Vector3(input.Move.x, 0f, input.Move.y);
            float speed = walkSpeed * speedMultiplier;

            Vector3 horizontal = new Vector3(velocity.x, 0f, velocity.z);
            horizontal = Vector3.MoveTowards(horizontal, wish * speed, acceleration * dt);

            if (cc.isGrounded && velocity.y < 0f) velocity.y = -2f;
            velocity.y += gravity * dt;
            velocity.x = horizontal.x;
            velocity.z = horizontal.z;

            cc.Move(velocity * dt);
            transform.rotation = Quaternion.Slerp(transform.rotation, yawRot, 1f - Mathf.Exp(-turnSharpness * dt));
        }

        public void Teleport(Vector3 position, Quaternion rotation)
        {
            bool wasEnabled = cc.enabled;
            cc.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            cc.enabled = wasEnabled;
            velocity = Vector3.zero;
        }

        /// <summary>Moves without touching rotation or velocity direction (Teleport spell).</summary>
        public void Blink(Vector3 position)
        {
            bool wasEnabled = cc.enabled;
            cc.enabled = false;
            transform.position = position;
            cc.enabled = wasEnabled;
        }

        void OnRespawned()
        {
            ClearAllSpeedModifiers();
            Teleport(spawnPosition, spawnRotation);
        }
    }
}
