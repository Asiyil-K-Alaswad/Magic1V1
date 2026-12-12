using ArcaneArena.Combat;
using ArcaneArena.Core;
using ArcaneArena.Spells;
using UnityEngine;

namespace ArcaneArena.Player
{
    /// <summary>
    /// The single seam between "where input comes from" and "what the player does with it".
    /// Offline: reads the local input source every frame and steps the simulation with Time.deltaTime.
    /// With Fusion: delete this component and add a NetworkBehaviour whose FixedUpdateNetwork does the
    /// same three calls from GetInput(out PlayerInputState input) with Runner.DeltaTime / tick time.
    /// </summary>
    public class OfflinePlayerDriver : MonoBehaviour
    {
        PlayerMotor motor;
        SpellCaster caster;
        Mana mana;
        IPlayerInputSource input;

        void Awake()
        {
            motor = GetComponent<PlayerMotor>();
            caster = GetComponent<SpellCaster>();
            mana = GetComponent<Mana>();
            input = GetComponent<IPlayerInputSource>();
        }

        void Update()
        {
            if (input == null) return;
            PlayerInputState state = input.Current;
            float dt = Time.deltaTime, time = Time.time;

            if (mana) mana.Simulate(dt, time);
            // Caster first: it decides whether WASD are movement or sigil strokes this tick.
            if (caster) caster.Simulate(state, time);
            if (motor)
            {
                if (caster && caster.SuppressesMovement) state.Move = Vector2.zero;
                motor.Simulate(state, dt);
            }
        }
    }
}
