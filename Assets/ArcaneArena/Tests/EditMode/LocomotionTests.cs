using ArcaneArena.Player;
using NUnit.Framework;
using UnityEngine;

namespace ArcaneArena.Tests
{
    public class JumpStateTests
    {
        const float Dt = 1f / 60f, Coyote = 0.1f, Buffer = 0.12f;

        [Test]
        public void PressOnGround_Jumps()
        {
            var j = new JumpState();
            Assert.IsTrue(j.Tick(true, true, false, Dt, Coyote, Buffer));
        }

        [Test]
        public void HoldingDoesNotRepeat()
        {
            var j = new JumpState();
            Assert.IsTrue(j.Tick(true, true, false, Dt, Coyote, Buffer));
            // Press edge is false while held; still grounded next tick (e.g. stale isGrounded) must not re-fire.
            Assert.IsFalse(j.Tick(false, true, false, Dt, Coyote, Buffer));
        }

        [Test]
        public void CoyoteTime_AllowsJumpShortlyAfterLeavingGround()
        {
            var j = new JumpState();
            j.Tick(false, true, false, Dt, Coyote, Buffer);
            j.Tick(false, false, false, 0.05f, Coyote, Buffer);
            Assert.IsTrue(j.Tick(true, false, false, Dt, Coyote, Buffer));
        }

        [Test]
        public void CoyoteTime_Expires()
        {
            var j = new JumpState();
            j.Tick(false, true, false, Dt, Coyote, Buffer);
            j.Tick(false, false, false, 0.2f, Coyote, Buffer);
            Assert.IsFalse(j.Tick(true, false, false, Dt, Coyote, Buffer));
        }

        [Test]
        public void NoDoubleJumpOffCoyote()
        {
            var j = new JumpState();
            j.Tick(false, true, false, Dt, Coyote, Buffer);
            Assert.IsTrue(j.Tick(true, true, false, Dt, Coyote, Buffer));
            Assert.IsFalse(j.Tick(true, false, false, Dt, Coyote, Buffer));
        }

        [Test]
        public void Buffer_EarlyPressFiresOnLanding()
        {
            var j = new JumpState();
            Assert.IsFalse(j.Tick(true, false, false, Dt, Coyote, Buffer));
            j.Tick(false, false, false, 0.05f, Coyote, Buffer);
            Assert.IsTrue(j.Tick(false, true, false, Dt, Coyote, Buffer));
        }

        [Test]
        public void Buffer_Expires()
        {
            var j = new JumpState();
            j.Tick(true, false, false, Dt, Coyote, Buffer);
            j.Tick(false, false, false, 0.2f, Coyote, Buffer);
            Assert.IsFalse(j.Tick(false, true, false, Dt, Coyote, Buffer));
        }

        [Test]
        public void Blocked_DoesNotJump()
        {
            var j = new JumpState();
            Assert.IsFalse(j.Tick(true, true, true, Dt, Coyote, Buffer));
        }

        [Test]
        public void JumpVelocity_ReachesHeight()
        {
            float v = Locomotion.JumpVelocity(1.3f, -25f);
            Assert.AreEqual(1.3f, v * v / (2f * 25f), 1e-4f);
        }
    }

    public class SprintStateTests
    {
        const float Dt = 1f / 60f, MinFwd = 0.5f;
        static readonly Vector2 Fwd = new Vector2(0f, 1f), Back = new Vector2(0f, -1f), Strafe = new Vector2(1f, 0f);

        [Test]
        public void Hold_SprintsOnlyWhileHeldAndForward()
        {
            var s = new SprintState();
            Assert.IsTrue(s.Tick(SprintMode.Hold, true, true, Fwd, false, Dt, MinFwd));
            Assert.IsFalse(s.Tick(SprintMode.Hold, false, false, Fwd, false, Dt, MinFwd));
            Assert.IsFalse(s.Tick(SprintMode.Hold, true, false, Back, false, Dt, MinFwd));
            Assert.IsFalse(s.Tick(SprintMode.Hold, true, false, Strafe, false, Dt, MinFwd));
            Assert.IsTrue(s.Tick(SprintMode.Hold, true, false, new Vector2(0.7f, 0.7f), false, Dt, MinFwd));
        }

        [Test]
        public void Hold_RestrictedBlocks()
        {
            var s = new SprintState();
            Assert.IsFalse(s.Tick(SprintMode.Hold, true, true, Fwd, true, Dt, MinFwd));
        }

        [Test]
        public void Hold_ResumesAfterInterruptDelay()
        {
            var s = new SprintState();
            s.Tick(SprintMode.Hold, true, true, Fwd, false, Dt, MinFwd);
            s.Interrupt(0.3f);
            Assert.IsFalse(s.Tick(SprintMode.Hold, true, false, Fwd, false, 0.1f, MinFwd));
            Assert.IsTrue(s.Tick(SprintMode.Hold, true, false, Fwd, false, 0.25f, MinFwd));
        }

        [Test]
        public void Toggle_LatchesAndCancelsOnStop()
        {
            var s = new SprintState();
            Assert.IsTrue(s.Tick(SprintMode.Toggle, true, true, Fwd, false, Dt, MinFwd));
            Assert.IsTrue(s.Tick(SprintMode.Toggle, false, false, Fwd, false, Dt, MinFwd));
            s.Tick(SprintMode.Toggle, false, false, Vector2.zero, false, 0.2f, MinFwd);
            Assert.IsFalse(s.Tick(SprintMode.Toggle, false, false, Fwd, false, Dt, MinFwd));
        }

        [Test]
        public void Toggle_TapBeforeMovingStillLatches()
        {
            var s = new SprintState();
            Assert.IsFalse(s.Tick(SprintMode.Toggle, true, true, Vector2.zero, false, Dt, MinFwd));
            Assert.IsTrue(s.Tick(SprintMode.Toggle, false, false, Fwd, false, Dt, MinFwd));
        }

        [Test]
        public void Toggle_InterruptNeedsRetap()
        {
            var s = new SprintState();
            s.Tick(SprintMode.Toggle, true, true, Fwd, false, Dt, MinFwd);
            s.Interrupt(0.3f);
            Assert.IsFalse(s.Tick(SprintMode.Toggle, false, false, Fwd, false, 1f, MinFwd));
        }
    }

    public class BlinkExitVelocityTests
    {
        [Test]
        public void RedirectsHorizontalSpeedAlongBlink()
        {
            var v = Locomotion.BlinkExitVelocity(new Vector3(8.5f, -2f, 0f), Vector3.forward, 5.5f, false, 0f);
            Assert.AreEqual(0f, v.x, 1e-4f);
            Assert.AreEqual(8.5f, v.z, 1e-4f);
            Assert.AreEqual(-2f, v.y, 1e-4f, "grounded blink keeps vertical (ground snap)");
        }

        [Test]
        public void StandingBlinkExitsAtMinSpeed()
        {
            var v = Locomotion.BlinkExitVelocity(Vector3.zero, Vector3.right, 5.5f, false, 0f);
            Assert.AreEqual(5.5f, v.x, 1e-4f);
        }

        [Test]
        public void AirBlinkResetsFall()
        {
            var v = Locomotion.BlinkExitVelocity(new Vector3(0f, -12f, 5f), Vector3.forward, 5.5f, true, 0f);
            Assert.AreEqual(0f, v.y, 1e-4f);
            Assert.AreEqual(5.5f, v.z, 1e-4f);
        }

        [Test]
        public void IgnoresVerticalComponentOfDirection()
        {
            var v = Locomotion.BlinkExitVelocity(Vector3.zero, new Vector3(0f, 5f, 1f), 5.5f, false, 0f);
            Assert.AreEqual(5.5f, new Vector3(v.x, 0f, v.z).magnitude, 1e-4f);
        }
    }
}
