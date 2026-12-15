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
        /// <summary>Buttons that were down in <paramref name="previous"/> but are not now.</summary>
        public uint ReleasedSince(uint previous) => previous & ~Buttons;

        public static bool Has(uint mask, InputButton b) => (mask & (1u << (int)b)) != 0;
        public static InputButton CastButton(int slot) => (InputButton)((int)InputButton.Cast0 + slot);
    }

    /// <summary>
    /// Bit positions in <see cref="PlayerInputState.Buttons"/>. Cast slots are contiguous from Cast0.
    /// Stroke bits mirror the raw W/A/S/D keys so the simulation can read sigil strokes as press edges
    /// (the Move vector alone can't tell a new key press from a held one).
    /// </summary>
    public enum InputButton
    {
        Sigil = 0,       // F (hold)
        StrokeUp = 1,    // W
        StrokeLeft = 2,  // A
        StrokeDown = 3,  // S
        StrokeRight = 4, // D
        Jump = 5,        // Space
        Sprint = 6,      // Left Shift (hold by default, toggle option on PlayerMotor)

        Cast0 = 8,  // LMB         Arcane Bolt
        Cast1 = 9,  // RMB         Ward
        Cast2 = 10, // Q           (later: Frost Snare)
        Cast3 = 11, // E           Fireball
        Cast4 = 12, // C           Mud Wall
        Cast5 = 13, // Middle mouse Teleport
        Cast6 = 14, // R           (later: Lightning Lance)
        Cast7 = 15, // X           (later: Mirage)
        Cast8 = 16, // Z           (later: Vanish)
    }

    public interface IPlayerInputSource
    {
        PlayerInputState Current { get; }
    }
}
