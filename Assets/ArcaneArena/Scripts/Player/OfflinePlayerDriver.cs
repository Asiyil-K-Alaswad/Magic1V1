using ArcaneArena.Core;
using ArcaneArena.Spells;
using UnityEngine;

namespace ArcaneArena.Player
{
    /// <summary>
    /// The single seam between "where input comes from" and "what the player does with it".
    /// Offline: reads the local input source every frame and steps the simulation with Time.deltaTime.
    /// With Fusion: delete this component and add a NetworkBehaviour whose FixedUpdateNetwork does
    ///   if (GetInput(out PlayerInputState input)) { motor.Simulate(input, Runner.DeltaTime); caster.Simulate(input, ...); }
    /// </summary>
    public class OfflinePlayerDriver : MonoBehaviour
    {
        PlayerMotor motor;
        SpellCaster caster;
        IPlayerInputSource input;

        void Awake()
        {
            motor = GetComponent<PlayerMotor>();
            caster = GetComponent<SpellCaster>();
            input = GetComponent<IPlayerInputSource>();
        }

        void Update()
        {
            if (input == null) return;
            PlayerInputState state = input.Current;
            if (motor) motor.Simulate(state, Time.deltaTime);
            if (caster) caster.Simulate(state, Time.time);
        }
    }
}
