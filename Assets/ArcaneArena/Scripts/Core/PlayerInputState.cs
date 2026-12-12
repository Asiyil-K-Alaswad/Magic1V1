using UnityEngine;

namespace ArcaneArena.Core
{
    /// <summary>
    /// One tick of player intent. Plain, blittable data on purpose: when Photon Fusion 2 is added,
    /// this maps 1:1 onto an INetworkInput struct (Buttons -> NetworkButtons, floats/vectors as-is),
    /// and the same Simulate(...) methods run inside FixedUpdateNetwork on the host.
    /// Look is sent as ABSOLUTE yaw/pitch (not mouse delta) so the host never integrates mouse input.
    /// </summary>
    public struct PlayerInputState
    {
        public Vector2 Move;       // WASD, clamped to magnitude 1
        public float LookYaw;      // degrees, world space
        public float LookPitch;    // degrees, + is down
        public Vector3 AimPoint;   // world point under the crosshair (resolved on the client from the camera ray)
        public uint Buttons;       // see InputButton

        public bool IsDown(InputButton b) => (Buttons & (1u << (int)b)) != 0;
        public void Set(InputButton b, bool down)
        {
            if (down) Buttons |= 1u << (int)b;
            else Buttons &= ~(1u << (int)b);
        }

        /// <summary>Buttons that are down now but were not in <paramref name="previous"/>.</summary>
        public uint PressedSince(uint previous) => Buttons & ~previous;

        public static bool Has(uint mask, InputButton b) => (mask & (1u << (int)b)) != 0;
        public static InputButton CastButton(int slot) => (InputButton)((int)InputButton.Cast0 + slot);
    }

    public enum InputButton
    {
        Jump = 0,
        Sprint = 1,
        Cast0 = 8,  // LMB
        Cast1 = 9,  // RMB
        Cast2 = 10, // Q
        Cast3 = 11, // E
    }

    public interface IPlayerInputSource
    {
        PlayerInputState Current { get; }
    }
}
