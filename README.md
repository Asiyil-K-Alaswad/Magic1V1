# Arcane Arena (Magic1V1)

Third-person 1v1 spell duel for **Unity 6 + URP**, mouse and keyboard. Offline prototype for now: you fight a training dummy. The code is laid out so Photon Fusion 2 (Host Mode) can slot in later.

## Run it

1. Open the project in Unity 6000.x (the repo is the project root).
2. Run **Tools > Arcane Arena > Build Prototype Scene**. It creates any missing spell assets in `Assets/ArcaneArena/Spells/` and regenerates `Assets/ArcaneArena/Scenes/Arena.unity`. Existing spell assets are reused, so your tuning survives a rebuild.
3. Press Play.

## Controls

| Input | Action |
|---|---|
| WASD | Move (camera-relative strafing, body faces aim). No jump, no sprint |
| Mouse | Look / aim |
| LMB (hold) | **Arcane Bolt**: 8 dmg, 45 m/s, auto-fires every 0.4 s, free |
| RMB | **Ward**: front barrier for 1.5 s, absorbs 40. Projectiles that hit it in the first 0.2 s are reflected back at the caster |
| E (hold, release) | **Fireball**: tap / half (0.3 s) / full (0.8 s) = 12 / 22 / 35 dmg for 10 / 20 / 30 mana. Full adds a 3 m splash at 50%. Auto-fires 1 s after full |
| C | **Mud Wall**: 4 m wall 6 m ahead for 4 s, 60 HP, blocks spells, sight and movement. Leaves 2 s of mud (25% slow) |
| Left Shift | **Teleport**: 8 m in your move direction (forward if still), 2 charges, 0.15 s invulnerable on arrival. Stops at walls |
| Hold F, W A D, release F | **Meteor** sigil: 4 m circle at the crosshair, 40 dmg after 1 s. A wrong stroke fizzles it (no mana, 1 s lockout) |
| Tab | Scoreboard |
| V / middle mouse | Swap shoulder |
| Esc | Free the cursor (click to recapture) |

Q, R, X, Z are reserved for the next spells (Frost Snare, Lightning Lance, Mirage, Vanish).

**Rules:** 100 HP, 100 mana (regen 12/s after 1 s without spending, 4/s while spending), 0.25 s global cooldown after any cast (presses during it are buffered for 0.3 s). Taking 15+ damage in one hit cancels a Fireball charge or a sigil. While charging you move at 50%; while drawing a sigil WASD are strokes, so you stand still.

**Match:** endless. Every kill is +1, the dead player respawns after 3 s at the spawn point furthest from the opponent with full HP, mana and cooldowns, plus 1.5 s of spawn protection that ends early if they cast. A kill banner shows the score.

The training dummy throws a half-charge Fireball every 2.5 s, slow enough to practise Ward parries. Untick *Cast Enabled* on its `TrainingDummyCaster` for a passive target.

All numbers come from the design doc's first pass and live on the spell assets (`Assets/ArcaneArena/Spells/*.asset`), `Mana`, `SpellCaster` (casting rules) and `MatchManager`.

## Layout

```
Assets/ArcaneArena/Scripts/
  Core/       PlayerInputState (network-ready input struct), RuntimeVisuals, ImpactFlash
  Controls/   LocalPlayerInput: Input System bindings built in code
  CameraRig/  ThirdPersonCamera
  Player/     PlayerMotor (Simulate(input, dt), stacking speed modifiers), OfflinePlayerDriver (the networking seam)
  Combat/     Health (+ invulnerability, spawn protection), Mana, AreaDamage, CombatEvents
  Spells/     SpellDefinition, SpellCaster (instant / charge / sigil, charges, GCD, buffer),
              ProjectileSpell, ChargedProjectileSpell, ShieldSpell, MudWallSpell, TeleportSpell, MeteorSpell,
              Projectile, Shield, MudWall + MudPatch, MeteorStrike, CastingVisuals
  Match/      MatchManager (score, respawn), ArenaParticipant, SpawnPoint
  UI/         PlayerHUD (builds its own canvas)
  Dev/        TrainingDummyCaster
  Editor/     ArenaPrototypeBuilder (Tools menu scene generator)
```

**Adding a spell:** subclass `SpellDefinition`, override `Execute(in SpellCastContext ctx)`, add a `[CreateAssetMenu]`, create the asset and put it in a `SpellCaster` slot (slot index = `InputButton.CastN`, see `LocalPlayerInput.CastBindings`). For a sigil, add an entry to `SpellCaster`'s sigil list with a stroke sequence like `S-S-W`. Charge spells override `Mode`, `TierForHold`, `ManaCost(tier)` and `MaxHold` (see `ChargedProjectileSpell`).

## Path to Photon Fusion 2

The prototype keeps **input → simulation → presentation** apart. `PlayerInputState` becomes the `INetworkInput` (stroke keys are bits in `Buttons`, so sigils replay from input). `OfflinePlayerDriver.Update` becomes `FixedUpdateNetwork` calling `Mana.Simulate`, `SpellCaster.Simulate` and `PlayerMotor.Simulate` with tick time. Timers, charges, scores and HP become `[Networked]` state, and `CastingVisuals`, `PlayerHUD` and the camera run from replicated state on each client. Each class's summary has its own porting note.

## Known limits

- Not yet compiled in the Unity editor. If anything fails to compile, send the console error.
- Everything is placeholder art (unlit primitives). For player builds, add *URP/Unlit* to *Always Included Shaders* or assign prefabs on the spell assets.
- Meteor and Fireball splash don't hurt the caster. Ward doesn't block Meteor (it comes from above).
- Overcharge, the ultimate and the four later spells are not in yet.
