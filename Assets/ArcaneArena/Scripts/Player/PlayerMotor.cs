using System.Collections.Generic;
using ArcaneArena.Combat;
using ArcaneArena.Core;
using UnityEngine;

namespace ArcaneArena.Player
{
    /// <summary>
    /// CharacterController movement: walk, sprint (Left Shift, hold or toggle) and jump (Space, with coyote time and
    /// a jump buffer). All gameplay lives in Simulate(input, restrictions, dt) so it can be driven by
    /// OfflinePlayerDriver now and by FixedUpdateNetwork later. (With Fusion, swap CharacterController for
    /// Fusion's NetworkCharacterController / Simple KCC, keep the same input -> velocity logic, and make
    /// velocity, previousButtons, jump, sprint and airSpeed [Networked].)
    /// Shooter-style: the body always faces the look yaw, movement is camera-relative strafing.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerMotor : MonoBehaviour
    {
        [Header("Ground")]
        [SerializeField] float walkSpeed = 5.5f;
        [SerializeField] float acceleration = 50f;
        [SerializeField] float turnSharpness = 25f;

        [Header("Sprint")]
        [SerializeField] SprintMode sprintMode = SprintMode.Hold;
        [SerializeField] float sprintMultiplier = 1.55f;
        [Tooltip("Forward input needed to sprint (1 = straight forward). 0.5 allows forward diagonals, not pure strafe.")]
        [SerializeField, Range(0f, 1f)] float sprintMinForward = 0.5f;
        [Tooltip("Hold mode: after a cast breaks sprint, it resumes after this delay. Toggle mode must be tapped again.")]
        [SerializeField] float sprintResumeDelay = 0.35f;

        [Header("Jump")]
        [SerializeField] float jumpHeight = 1.3f;
        [SerializeField] float gravity = -25f;
        [Tooltip("Can still jump this long after leaving the ground (or blinking off a ledge).")]
        [SerializeField] float coyoteTime = 0.1f;
        [Tooltip("A jump pressed this long before landing still fires on landing.")]
        [SerializeField] float jumpBuffer = 0.12f;
        [Tooltip("Horizontal acceleration in the air. Lower = more committed jumps.")]
        [SerializeField] float airAcceleration = 14f;

        [Header("Teleport interplay")]
        [Tooltip("Vertical speed right after a mid-air Teleport. 0 cancels the fall so air blinks have a consistent arc.")]
        [SerializeField] float airBlinkVerticalSpeed = 0f;

        CharacterController cc;
        Health health;
        Vector3 velocity;
        Vector3 spawnPosition;
        Quaternion spawnRotation;
        readonly Dictionary<object, float> speedModifiers = new Dictionary<object, float>();
        float speedMultiplier = 1f;

        uint previousButtons;
        JumpState jump;
        SprintState sprint;
        bool isSprinting;
        bool grounded;
        float airSpeed; // base (unslowed) horizontal speed while airborne, set at takeoff so a sprint jump keeps its speed
        bool airBlinkUsed; // only the first Teleport per airtime resets the fall, so 2 charges can't make you hover

        /// <summary>Product of all active speed modifiers (charging, sigil, mud...). 1 = normal.</summary>
        public float SpeedMultiplier => speedMultiplier;
        public Vector3 Velocity => velocity;
        public bool IsGrounded => grounded;
        public bool IsSprinting => isSprinting;
        public CharacterController Controller => cc;
        public float WalkSpeed => walkSpeed;
        public float SprintSpeed => walkSpeed * sprintMultiplier;

        /// <summary>Fired on the tick a jump leaves the ground. Hook animation/SFX here.</summary>
        public event System.Action Jumped;
        /// <summary>Fired when touching down after being airborne. Arg = downward speed at impact.</summary>
        public event System.Action<float> Landed;

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            airSpeed = walkSpeed;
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

        public void Simulate(in PlayerInputState input, float dt) => Simulate(input, default, dt);

        public void Simulate(in PlayerInputState input, MoveRestrictions restrictions, float dt)
        {
            uint pressed = input.PressedSince(previousButtons);
            previousButtons = input.Buttons;

            if (health && health.IsDead) return;
            if (!cc.enabled) return;

            grounded = cc.isGrounded;
            if (grounded) airBlinkUsed = false;

            // ---- Sprint ----
            isSprinting = sprint.Tick(sprintMode, input.IsDown(InputButton.Sprint),
                PlayerInputState.Has(pressed, InputButton.Sprint), input.Move, restrictions.NoSprint, dt, sprintMinForward);

            // ---- Horizontal ----
            Quaternion yawRot = Quaternion.Euler(0f, input.LookYaw, 0f);
            Vector3 wish = yawRot * new Vector3(input.Move.x, 0f, input.Move.y);
            float baseSpeed = walkSpeed * (isSprinting ? sprintMultiplier : 1f);
            // In the air you keep your takeoff speed (sprint jumps carry); slows (charge, mud) still apply.
            float speed = (grounded ? baseSpeed : Mathf.Max(airSpeed, baseSpeed)) * speedMultiplier;
            float accel = grounded ? acceleration : airAcceleration;

            Vector3 horizontal = new Vector3(velocity.x, 0f, velocity.z);
            horizontal = Vector3.MoveTowards(horizontal, wish * speed, accel * dt);

            // ---- Vertical ----
            if (grounded && velocity.y < 0f) velocity.y = -2f;

            bool jumpPressed = PlayerInputState.Has(pressed, InputButton.Jump);
            if (jump.Tick(jumpPressed, grounded, restrictions.NoJump, dt, coyoteTime, jumpBuffer))
            {
                velocity.y = Locomotion.JumpVelocity(jumpHeight, gravity);
                airSpeed = baseSpeed;
                grounded = false;
                Jumped?.Invoke();
            }
            else if (grounded)
            {
                airSpeed = baseSpeed;
            }

            velocity.y += gravity * dt;
            velocity.x = horizontal.x;
            velocity.z = horizontal.z;

            float fallSpeed = -velocity.y;
            bool wasGrounded = grounded;
            CollisionFlags flags = cc.Move(velocity * dt);
            if ((flags & CollisionFlags.Above) != 0 && velocity.y > 0f) velocity.y = 0f; // bonk
            grounded = cc.isGrounded;
            if (grounded && !wasGrounded && fallSpeed > 0f) Landed?.Invoke(fallSpeed);

            transform.rotation = Quaternion.Slerp(transform.rotation, yawRot, 1f - Mathf.Exp(-turnSharpness * dt));
        }

        /// <summary>A cast broke sprint (see SpellDefinition.BreaksSprint).</summary>
        public void InterruptSprint()
        {
            sprint.Interrupt(sprintResumeDelay);
            isSprinting = false;
        }

        public void Teleport(Vector3 position, Quaternion rotation)
        {
            bool wasEnabled = cc.enabled;
            cc.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            cc.enabled = wasEnabled;
            velocity = Vector3.zero;
            jump.Reset();
            sprint.Reset();
            isSprinting = false;
            airBlinkUsed = false;
            airSpeed = walkSpeed;
        }

        /// <summary>
        /// Teleport spell: moves without touching rotation. Momentum is redirected along the blink (you exit
        /// moving the way you went, at least at walk speed), sprint is kept, and a mid-air blink resets the fall.
        /// Jump state is untouched: blinking doesn't refund or consume a jump, so no infinite air chains.
        /// </summary>
        public void Blink(Vector3 position, Vector3 direction)
        {
            bool airborne = !grounded;
            bool resetFall = airborne && !airBlinkUsed;
            if (airborne) airBlinkUsed = true;
            bool wasEnabled = cc.enabled;
            cc.enabled = false;
            transform.position = position;
            cc.enabled = wasEnabled;

            velocity = Locomotion.BlinkExitVelocity(velocity, direction, walkSpeed * speedMultiplier, resetFall, airBlinkVerticalSpeed);
            if (airborne && speedMultiplier > 0.01f)
                airSpeed = Mathf.Max(airSpeed, new Vector3(velocity.x, 0f, velocity.z).magnitude / speedMultiplier);
        }

        /// <summary>Moves without touching rotation or velocity (kept for callers that don't want momentum changes).</summary>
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
