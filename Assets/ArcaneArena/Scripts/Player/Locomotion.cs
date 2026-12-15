using UnityEngine;

namespace ArcaneArena.Player
{
    public enum SprintMode
    {
        /// <summary>Tap the sprint key to latch sprint; it stays on until something breaks it.</summary>
        Toggle,
        /// <summary>Sprint only while the key is held.</summary>
        Hold,
    }

    /// <summary>What the rest of the kit forbids this tick (charging, sigils...). Filled by the driver.</summary>
    public struct MoveRestrictions
    {
        public bool NoSprint;
        public bool NoJump;
    }

    /// <summary>
    /// Coyote time + jump buffering. Plain data and pure logic so it is unit-testable and, with Fusion,
    /// the two floats become [Networked] (or TickTimers) on the player.
    /// </summary>
    public struct JumpState
    {
        public float CoyoteLeft;  // time left to jump after walking/blinking off an edge
        public float BufferLeft;  // time left on a jump press that came too early (still in the air)

        /// <summary>Returns true on the tick the jump should fire.</summary>
        public bool Tick(bool pressed, bool grounded, bool blocked, float dt, float coyoteTime, float bufferTime)
        {
            if (grounded) CoyoteLeft = coyoteTime;
            else CoyoteLeft = Mathf.Max(0f, CoyoteLeft - dt);

            if (pressed) BufferLeft = bufferTime;
            else BufferLeft = Mathf.Max(0f, BufferLeft - dt);

            if (blocked || BufferLeft <= 0f || CoyoteLeft <= 0f) return false;

            // Consume both so a single press can't fire twice and a jump can't be chained off coyote time.
            BufferLeft = 0f;
            CoyoteLeft = 0f;
            return true;
        }

        public void Reset()
        {
            CoyoteLeft = 0f;
            BufferLeft = 0f;
        }
    }

    /// <summary>
    /// Sprint latch / hold logic. Sprint needs forward input (no backpedal or pure strafe sprint),
    /// drops while restricted (charge, sigil), and is broken by casting for a short delay.
    /// </summary>
    public struct SprintState
    {
        public bool Latched;          // toggle mode: sprint is "on"
        public float InterruptLeft;   // after a cast: no sprint until this runs out
        public float NotForwardFor;   // how long forward input has been missing

        /// <summary>Forward input may drop for this long (e.g. tapping sprint just before W) without cancelling the latch.</summary>
        public const float LatchGrace = 0.15f;

        public bool Tick(SprintMode mode, bool held, bool pressed, Vector2 move, bool restricted, float dt, float minForward)
        {
            InterruptLeft = Mathf.Max(0f, InterruptLeft - dt);
            bool forward = move.y >= minForward;
            NotForwardFor = forward ? 0f : NotForwardFor + dt;

            if (mode == SprintMode.Toggle)
            {
                if (pressed) { Latched = !Latched; NotForwardFor = 0f; }
                // Stopping or turning back cancels the latch so you don't burst off at sprint speed next time.
                if (NotForwardFor > LatchGrace) Latched = false;
                if (restricted) Latched = false;
                if (!forward) return false;
                return Latched && InterruptLeft <= 0f;
            }

            Latched = false;
            return held && forward && !restricted && InterruptLeft <= 0f;
        }

        /// <summary>A cast broke sprint. Toggle mode has to be tapped again; hold mode resumes after <paramref name="delay"/>.</summary>
        public void Interrupt(float delay)
        {
            Latched = false;
            InterruptLeft = Mathf.Max(InterruptLeft, delay);
        }

        public void Reset()
        {
            Latched = false;
            InterruptLeft = 0f;
            NotForwardFor = 0f;
        }
    }

    public static class Locomotion
    {
        /// <summary>Initial upward speed to reach <paramref name="height"/> under <paramref name="gravity"/> (negative).</summary>
        public static float JumpVelocity(float height, float gravity) => Mathf.Sqrt(2f * Mathf.Abs(gravity) * Mathf.Max(0f, height));

        /// <summary>
        /// Velocity right after a Teleport. Horizontal speed is kept but pointed along the blink, so you come
        /// out moving the way you went (at least <paramref name="minExitSpeed"/>). In the air the fall is reset to
        /// <paramref name="airExitVertical"/> so an air blink has a readable, consistent arc instead of
        /// inheriting whatever fall speed you had.
        /// </summary>
        public static Vector3 BlinkExitVelocity(Vector3 velocity, Vector3 blinkDir, float minExitSpeed, bool airborne, float airExitVertical)
        {
            blinkDir.y = 0f;
            float speed = new Vector3(velocity.x, 0f, velocity.z).magnitude;
            Vector3 result = Vector3.zero;
            if (blinkDir.sqrMagnitude > 1e-4f)
                result = blinkDir.normalized * Mathf.Max(speed, minExitSpeed);
            result.y = airborne ? airExitVertical : velocity.y;
            return result;
        }
    }
}
