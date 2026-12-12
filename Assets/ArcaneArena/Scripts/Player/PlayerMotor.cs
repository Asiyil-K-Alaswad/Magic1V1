using ArcaneArena.Combat;
using ArcaneArena.Core;
using UnityEngine;

namespace ArcaneArena.Player
{
    /// <summary>
    /// CharacterController movement. All gameplay lives in Simulate(input, dt) so it can be driven by
    /// OfflinePlayerDriver now and by FixedUpdateNetwork later. (With Fusion, swap CharacterController
    /// for Fusion's NetworkCharacterController / Simple KCC and keep the same input -> velocity logic.)
    /// Shooter-style: the body always faces the look yaw, movement is camera-relative strafing.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerMotor : MonoBehaviour
    {
        [SerializeField] float walkSpeed = 5.5f;
        [SerializeField] float sprintSpeed = 8.5f;
        [SerializeField] float groundAcceleration = 50f;
        [SerializeField] float airAcceleration = 12f;
        [SerializeField] float jumpHeight = 1.3f;
        [SerializeField] float gravity = -25f;
        [SerializeField] float turnSharpness = 25f;

        CharacterController cc;
        Health health;
        Vector3 velocity;
        Vector3 spawnPosition;
        Quaternion spawnRotation;

        /// <summary>Multiplicative speed modifier (e.g. the shield slows you). 1 = normal.</summary>
        public float SpeedMultiplier { get; set; } = 1f;
        public Vector3 Velocity => velocity;
        public bool IsGrounded => cc && cc.isGrounded;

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

        public void Simulate(in PlayerInputState input, float dt)
        {
            if (health && health.IsDead) return;

            Quaternion yawRot = Quaternion.Euler(0f, input.LookYaw, 0f);
            Vector3 wish = yawRot * new Vector3(input.Move.x, 0f, input.Move.y);
            bool sprinting = input.IsDown(InputButton.Sprint) && input.Move.y > 0.1f;
            float speed = (sprinting ? sprintSpeed : walkSpeed) * SpeedMultiplier;

            bool grounded = cc.isGrounded;
            Vector3 horizontal = new Vector3(velocity.x, 0f, velocity.z);
            horizontal = Vector3.MoveTowards(horizontal, wish * speed,
                (grounded ? groundAcceleration : airAcceleration) * dt);

            if (grounded)
            {
                if (velocity.y < 0f) velocity.y = -2f;
                if (input.IsDown(InputButton.Jump)) velocity.y = Mathf.Sqrt(2f * jumpHeight * -gravity);
            }
            velocity.y += gravity * dt;
            velocity.x = horizontal.x;
            velocity.z = horizontal.z;

            cc.Move(velocity * dt);
            transform.rotation = Quaternion.Slerp(transform.rotation, yawRot, 1f - Mathf.Exp(-turnSharpness * dt));
        }

        public void Teleport(Vector3 position, Quaternion rotation)
        {
            cc.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            cc.enabled = true;
            velocity = Vector3.zero;
        }

        void OnRespawned() => Teleport(spawnPosition, spawnRotation);
    }
}
