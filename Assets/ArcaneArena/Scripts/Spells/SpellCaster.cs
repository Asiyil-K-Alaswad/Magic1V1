using System;
using System.Text;
using ArcaneArena.Combat;
using ArcaneArena.Core;
using ArcaneArena.Player;
using UnityEngine;

namespace ArcaneArena.Spells
{
    public enum SigilResult { Cast, Fizzled, Cancelled, Failed }

    /// <summary>
    /// Spell slots, sigil table, cooldowns/charges, mana, global cooldown and the three casting
    /// mechanics (instant, charge, sigil), all driven from a PlayerInputState.
    /// Networking seam: Simulate() only reads input + time, so on the Fusion host it runs from GetInput().
    /// When porting, chargesLeft/rechargeAt/gcd/lockout/charge+sigil state become [Networked]
    /// (TickTimers + a small fixed buffer for strokes) and previousButtons a [Networked] NetworkButtons.
    /// </summary>
    public class SpellCaster : MonoBehaviour
    {
        /// <summary>One slot per InputButton.Cast0..Cast8.</summary>
        public const int MaxSlots = 9;
        const int MaxStrokes = 8;

        [Serializable]
        public class SpellSlot
        {
            public SpellDefinition spell;
        }

        [Serializable]
        public class SigilEntry
        {
            [Tooltip("Stroke keys in order, e.g. W-A-D. Only W, A, S, D count; other characters are ignored.")]
            public string sequence = "W-A-D";
            public SpellDefinition spell;
        }

        [SerializeField] SpellSlot[] slots = new SpellSlot[MaxSlots];
        [SerializeField] SigilEntry[] sigils = new SigilEntry[0];
        [SerializeField] Transform castPoint;

        [Header("Casting rules")]
        [SerializeField] float globalCooldown = 0.25f;
        [Tooltip("A press that lands during the global cooldown is retried for this long, so spells don't get eaten while Bolt auto-fires.")]
        [SerializeField] float inputBuffer = 0.3f;
        [Tooltip("A single hit at least this big cancels a charge or a sigil in progress.")]
        [SerializeField] float interruptDamage = 15f;
        [SerializeField, Range(0f, 1f)] float chargeMoveMultiplier = 0.5f;
        [SerializeField, Range(0f, 1f)] float sigilMoveMultiplier = 0.3f;
        [SerializeField] float fizzleLockout = 1f;

        // Per-spell state, indexed 0..MaxSlots-1 for slots, MaxSlots+j for sigil j.
        int[] chargesLeft;
        float[] rechargeAt;
        string[] sigilKeys;

        uint previousButtons;
        float lastTime, gcdUntil, lockedUntil;
        int bufferedIndex = -1;
        float bufferedAt;

        int chargingIndex = -1;
        float chargeStart;

        bool drawingSigil;
        readonly StringBuilder strokes = new StringBuilder(MaxStrokes);

        Health health;
        Mana mana;
        PlayerMotor motor;

        /// <summary>A spell resolved (state index, spell, tier). Hook VFX/SFX/animation here.</summary>
        public event Action<int, SpellDefinition, int> SpellCast;
        public event Action<SpellDefinition> ChargeStarted;
        /// <summary>true if it fired, false if cancelled/interrupted.</summary>
        public event Action<bool> ChargeEnded;
        public event Action SigilStarted;
        public event Action<char> SigilStroke;
        public event Action<SigilResult> SigilEnded;

        public int SlotCount => Mathf.Min(slots.Length, MaxSlots);
        public int SigilCount => sigils.Length;
        public Transform CastPoint => castPoint ? castPoint : transform;

        public bool IsCharging => chargingIndex >= 0;
        public SpellDefinition ChargingSpell => IsCharging ? GetSpell(chargingIndex) : null;
        public float ChargeHeld => IsCharging ? lastTime - chargeStart : 0f;
        public int ChargeTier => IsCharging ? ChargingSpell.TierForHold(ChargeHeld) : 0;
        public bool IsDrawingSigil => drawingSigil;
        public string CurrentStrokes => strokes.ToString();
        public float LockoutRemaining => Mathf.Max(0f, lockedUntil - lastTime);
        /// <summary>WASD are sigil strokes right now, so the motor should ignore Move.</summary>
        public bool SuppressesMovement => drawingSigil;

        void Awake()
        {
            EnsureInitialized();
            if (health) health.Damaged += OnDamaged;

            int assigned = 0;
            for (int i = 0; i < chargesLeft.Length; i++) if (GetSpell(i)) assigned++;
            if (assigned == 0)
                Debug.LogWarning($"[Arcane Arena] {name}: SpellCaster has no spells assigned. " +
                                 "Run Tools > Arcane Arena > Build Prototype Scene, or fill the Slots/Sigils lists.", this);
        }

        /// <summary>Idempotent setup. Called from Awake and from every query, so other components'
        /// Awake (e.g. the HUD) can read the caster no matter which Awake Unity runs first.</summary>
        void EnsureInitialized()
        {
            if (chargesLeft != null) return;
            if (sigils == null) sigils = new SigilEntry[0];
            health = GetComponent<Health>();
            mana = GetComponent<Mana>();
            motor = GetComponent<PlayerMotor>();

            chargesLeft = new int[MaxSlots + sigils.Length];
            rechargeAt = new float[MaxSlots + sigils.Length];
            sigilKeys = new string[sigils.Length];
            for (int j = 0; j < sigils.Length; j++)
                sigilKeys[j] = NormalizeSequence(sigils[j]?.sequence);
            ResetState();
        }

        void OnDestroy()
        {
            if (health) health.Damaged -= OnDamaged;
        }

        // ---------- Queries (HUD) ----------

        public static int SigilIndex(int sigil) => MaxSlots + sigil;

        public SpellDefinition GetSpell(int index)
        {
            if (index >= 0 && index < SlotCount) return slots[index]?.spell;
            int j = index - MaxSlots;
            if (j >= 0 && j < sigils.Length) return sigils[j]?.spell;
            return null;
        }

        public string GetSigilSequence(int sigil)
        {
            EnsureInitialized();
            return sigil >= 0 && sigil < sigils.Length ? sigilKeys[sigil] : "";
        }

        public int ChargesLeft(int index) { EnsureInitialized(); return Valid(index) ? chargesLeft[index] : 0; }

        public float CooldownRemaining(int index)
        {
            EnsureInitialized();
            if (!Valid(index) || chargesLeft[index] > 0) return 0f;
            return Mathf.Max(0f, rechargeAt[index] - lastTime);
        }

        public float CooldownFraction(int index)
        {
            var spell = GetSpell(index);
            if (!spell || spell.Cooldown <= 0f) return 0f;
            return Mathf.Clamp01(CooldownRemaining(index) / spell.Cooldown);
        }

        bool Valid(int index) => chargesLeft != null && index >= 0 && index < chargesLeft.Length && GetSpell(index);

        // ---------- Simulation ----------

        public void Simulate(in PlayerInputState input, float time)
        {
            EnsureInitialized();
            lastTime = time;
            uint pressed = input.PressedSince(previousButtons);
            previousButtons = input.Buttons;
            TickCharges(time);

            if (health && health.IsDead) { CancelCast(); return; }

            // Sigil: while F is held, WASD presses are strokes and nothing else can be cast.
            if (drawingSigil)
            {
                if (PlayerInputState.Has(pressed, InputButton.StrokeUp)) AddStroke('W', time);
                if (drawingSigil && PlayerInputState.Has(pressed, InputButton.StrokeLeft)) AddStroke('A', time);
                if (drawingSigil && PlayerInputState.Has(pressed, InputButton.StrokeDown)) AddStroke('S', time);
                if (drawingSigil && PlayerInputState.Has(pressed, InputButton.StrokeRight)) AddStroke('D', time);
                if (drawingSigil && !input.IsDown(InputButton.Sigil)) FinishSigil(input, time);
                return;
            }

            // Charge: release (or hold past the limit) to fire; nothing else can be cast meanwhile.
            if (IsCharging)
            {
                var spell = GetSpell(chargingIndex);
                bool held = input.IsDown(PlayerInputState.CastButton(chargingIndex));
                if (!held || time - chargeStart >= spell.MaxHold) ReleaseCharge(input, time);
                return;
            }

            if (time < lockedUntil) { bufferedIndex = -1; return; }

            if (PlayerInputState.Has(pressed, InputButton.Sigil) && sigils.Length > 0)
            {
                BeginSigil();
                return;
            }

            // A press buffered during the global cooldown goes first, so held Bolt auto-fire can't starve it.
            if (bufferedIndex >= 0)
            {
                if (time - bufferedAt > inputBuffer) bufferedIndex = -1;
                else if (TryStart(bufferedIndex, input, time)) bufferedIndex = -1;
                if (IsCharging) return;
            }

            for (int i = 0; i < SlotCount; i++)
            {
                var spell = GetSpell(i);
                if (!spell) continue;
                InputButton b = PlayerInputState.CastButton(i);
                if (PlayerInputState.Has(pressed, b))
                {
                    if (!TryStart(i, input, time)) { bufferedIndex = i; bufferedAt = time; }
                }
                else if (spell.RepeatWhileHeld && spell.Mode == CastMode.Instant && input.IsDown(b))
                {
                    TryStart(i, input, time);
                }
                if (IsCharging) return;
            }
        }

        /// <summary>Instant spells cast now; charge spells begin charging (only while their key is still held).</summary>
        bool TryStart(int index, in PlayerInputState input, float time)
        {
            var spell = GetSpell(index);
            if (!spell || !IsReady(index, time)) return false;
            if (mana && !mana.CanAfford(spell.ManaCost(0))) return false;

            if (spell.Mode == CastMode.Charge)
            {
                if (!input.IsDown(PlayerInputState.CastButton(index))) return false;
                chargingIndex = index;
                chargeStart = time;
                if (motor) motor.SetSpeedModifier(this, chargeMoveMultiplier);
                ChargeStarted?.Invoke(spell);
                return true;
            }

            Resolve(index, 0, input, time);
            return true;
        }

        bool IsReady(int index, float time) => time >= gcdUntil && chargesLeft[index] > 0;

        void ReleaseCharge(in PlayerInputState input, float time)
        {
            int index = chargingIndex;
            var spell = GetSpell(index);
            int tier = spell.TierForHold(time - chargeStart);
            if (mana) while (tier > 0 && !mana.CanAfford(spell.ManaCost(tier))) tier--;
            EndCharge();

            if (mana && !mana.CanAfford(spell.ManaCost(tier))) { ChargeEnded?.Invoke(false); return; }
            Resolve(index, tier, input, time);
            ChargeEnded?.Invoke(true);
        }

        void EndCharge()
        {
            chargingIndex = -1;
            if (motor) motor.ClearSpeedModifier(this);
        }

        void BeginSigil()
        {
            drawingSigil = true;
            strokes.Clear();
            if (motor) motor.SetSpeedModifier(this, sigilMoveMultiplier);
            SigilStarted?.Invoke();
        }

        void AddStroke(char c, float time)
        {
            strokes.Append(c);
            SigilStroke?.Invoke(c);
            string s = strokes.ToString();
            bool anyPrefix = false;
            for (int j = 0; j < sigilKeys.Length && !anyPrefix; j++)
                anyPrefix = sigilKeys[j].Length > 0 && sigilKeys[j].StartsWith(s, StringComparison.Ordinal);
            if (!anyPrefix || strokes.Length > MaxStrokes) Fizzle(time);
        }

        void FinishSigil(in PlayerInputState input, float time)
        {
            string s = strokes.ToString();
            EndSigil();
            if (s.Length == 0) { SigilEnded?.Invoke(SigilResult.Cancelled); return; }

            int match = Array.IndexOf(sigilKeys, s);
            if (match < 0) { lockedUntil = time + fizzleLockout; SigilEnded?.Invoke(SigilResult.Fizzled); return; }

            int index = SigilIndex(match);
            var spell = GetSpell(index);
            if (!spell || !IsReady(index, time) || (mana && !mana.CanAfford(spell.ManaCost(0))))
            {
                SigilEnded?.Invoke(SigilResult.Failed); // right sequence, but on cooldown or out of mana: no lockout
                return;
            }
            Resolve(index, 0, input, time);
            SigilEnded?.Invoke(SigilResult.Cast);
        }

        void Fizzle(float time)
        {
            EndSigil();
            lockedUntil = time + fizzleLockout;
            SigilEnded?.Invoke(SigilResult.Fizzled);
        }

        void EndSigil()
        {
            drawingSigil = false;
            strokes.Clear();
            if (motor) motor.ClearSpeedModifier(this);
        }

        void Resolve(int index, int tier, in PlayerInputState input, float time)
        {
            var spell = GetSpell(index);
            if (mana) mana.TrySpend(spell.ManaCost(tier), time);

            if (chargesLeft[index] >= spell.Charges) rechargeAt[index] = time + spell.Cooldown;
            chargesLeft[index]--;
            gcdUntil = time + globalCooldown;
            if (health) health.EndSpawnProtection();

            Vector3 origin = CastPoint.position;
            Vector3 dir = input.AimPoint - origin;
            // Aim point behind or right on top of the hand (hugging a wall): fall back to body forward.
            if (dir.sqrMagnitude < 0.25f || Vector3.Dot(dir, transform.forward) < 0f)
                dir = transform.forward;
            dir.Normalize();

            Quaternion yawRot = Quaternion.Euler(0f, input.LookYaw, 0f);
            Vector3 move = yawRot * new Vector3(input.Move.x, 0f, input.Move.y);
            move = move.sqrMagnitude > 0.01f ? move.normalized : Vector3.zero;

            spell.Execute(new SpellCastContext
            {
                Caster = gameObject,
                Origin = origin,
                Direction = dir,
                AimPoint = input.AimPoint,
                MoveDirection = move,
                LookYaw = input.LookYaw,
                Tier = tier,
            });
            SpellCast?.Invoke(index, spell, tier);
        }

        void TickCharges(float time)
        {
            for (int i = 0; i < chargesLeft.Length; i++)
            {
                var spell = GetSpell(i);
                if (!spell) continue;
                int max = spell.Charges;
                while (chargesLeft[i] < max && time >= rechargeAt[i])
                {
                    chargesLeft[i]++;
                    rechargeAt[i] += Mathf.Max(spell.Cooldown, 0.0001f);
                }
                if (chargesLeft[i] > max) chargesLeft[i] = max;
            }
        }

        void OnDamaged(DamageInfo info)
        {
            if (info.Amount >= interruptDamage && (IsCharging || drawingSigil)) CancelCast();
        }

        /// <summary>Drops any charge or sigil in progress. Nothing to refund: both pay mana only when they resolve.</summary>
        public void CancelCast()
        {
            if (IsCharging) { EndCharge(); ChargeEnded?.Invoke(false); }
            if (drawingSigil) { EndSigil(); SigilEnded?.Invoke(SigilResult.Cancelled); }
            bufferedIndex = -1;
        }

        /// <summary>Full reset for a respawn: cooldowns and charges refilled, nothing in progress.</summary>
        public void ResetState()
        {
            if (chargesLeft == null) { EnsureInitialized(); return; } // EnsureInitialized calls back in here
            CancelCast();
            for (int i = 0; i < chargesLeft.Length; i++)
            {
                var spell = GetSpell(i);
                chargesLeft[i] = spell ? spell.Charges : 0;
                rechargeAt[i] = 0f;
            }
            gcdUntil = lockedUntil = 0f;
        }

        static string NormalizeSequence(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            var sb = new StringBuilder(raw.Length);
            foreach (char ch in raw.ToUpperInvariant())
                if (ch == 'W' || ch == 'A' || ch == 'S' || ch == 'D') sb.Append(ch);
            return sb.ToString();
        }
    }
}
