using System.Collections.Generic;
using System.Linq;
using System.Text;
using ArcaneArena.Combat;
using ArcaneArena.Controls;
using ArcaneArena.Match;
using ArcaneArena.Spells;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ArcaneArena.UI
{
    /// <summary>
    /// Builds its own overlay canvas at runtime: crosshair + hit marker, health and mana bars, spell slots
    /// (cooldown sweep, charges, mana warning), charge meter, sigil readout, kill banner, Tab scoreboard,
    /// death/respawn and spawn protection text. Put it on the LOCAL player only. Replace with authored UI whenever.
    /// </summary>
    public class PlayerHUD : MonoBehaviour
    {
        [SerializeField] Health health;
        [SerializeField] Mana mana;
        [SerializeField] SpellCaster caster;
        [SerializeField] Color healthColor = new Color(0.85f, 0.2f, 0.25f);
        [SerializeField] Color manaColor = new Color(0.25f, 0.45f, 1f);
        [SerializeField] Color crosshairColor = new Color(1f, 1f, 1f, 0.9f);
        [SerializeField] Color hitMarkerColor = new Color(1f, 0.85f, 0.2f);
        [SerializeField] float killBannerTime = 2.5f;

        class SlotView
        {
            public int Index;
            public SpellDefinition Spell;
            public RectTransform Overlay;
            public Text Timer, Charges;
            public Image Tint;
        }

        GameObject canvasGO;
        RectTransform hudRoot;
        RectTransform healthFill, manaFill;
        Text healthText, manaText, centerText, statusText, sigilText, bannerText, scoreboardText;
        RectTransform chargeRoot;
        readonly List<Image> chargePips = new List<Image>();
        GameObject scoreboardPanel;
        readonly List<Image> crosshairParts = new List<Image>();
        readonly List<SlotView> slotViews = new List<SlotView>();
        float hitMarker, bannerUntil, sigilFlashUntil;
        string sigilFlash;
        Font font;
        ArenaParticipant self;
        MatchManager match;

        void Awake()
        {
            if (!health) health = GetComponent<Health>();
            if (!mana) mana = GetComponent<Mana>();
            if (!caster) caster = GetComponent<SpellCaster>();
            self = GetComponent<ArenaParticipant>();
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Build();
        }

        void OnEnable()
        {
            CombatEvents.HitConfirmed += OnHitConfirmed;
            if (caster) caster.SigilEnded += OnSigilEnded;
        }

        void OnDisable()
        {
            CombatEvents.HitConfirmed -= OnHitConfirmed;
            if (caster) caster.SigilEnded -= OnSigilEnded;
            if (match) { match.Kill -= OnKill; match = null; }
        }

        void OnDestroy() { if (canvasGO) Destroy(canvasGO); }

        void OnHitConfirmed(GameObject instigator, Health victim, float dmg)
        {
            if (instigator == gameObject && victim != health) hitMarker = 1f;
        }

        void OnSigilEnded(SigilResult r)
        {
            sigilFlash = r == SigilResult.Fizzled ? "Sigil fizzled" : r == SigilResult.Failed ? "Not ready" : null;
            sigilFlashUntil = sigilFlash != null ? Time.time + 1f : 0f;
        }

        void OnKill(ArenaParticipant killer, ArenaParticipant victim)
        {
            string line;
            if (killer == self) line = $"You defeated {victim.DisplayName}";
            else if (victim == self) line = killer ? $"{killer.DisplayName} defeated you" : "You were defeated";
            else line = killer ? $"{killer.DisplayName} defeated {victim.DisplayName}" : $"{victim.DisplayName} was defeated";
            bannerText.text = $"{line}\n<size=30>{ScoreLine()}</size>";
            bannerUntil = Time.time + killBannerTime;
        }

        string ScoreLine()
        {
            if (!match) return "";
            var others = match.Participants.Where(x => x != null && x != self).ToList();
            string you = self ? $"You {match.GetScore(self)}" : "";
            if (others.Count == 1) return $"{you}  –  {match.GetScore(others[0])} {others[0].DisplayName}";
            return you;
        }

        // ---------- Build ----------

        void Build()
        {
            // Separate root so Health hiding the player never touches the HUD.
            canvasGO = new GameObject($"HUD ({name})", typeof(Canvas), typeof(CanvasScaler));
            var canvas = canvasGO.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = canvasGO.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            var root = (RectTransform)canvasGO.transform;

            BuildCrosshair(root);

            // Health + mana bars, bottom-left.
            healthFill = Bar(root, "HealthBar", 76, healthColor, out healthText);
            manaFill = Bar(root, "ManaBar", 40, manaColor, out manaText);

            // Charge meter: tier pips under the crosshair.
            chargeRoot = MakeRect("ChargeMeter", root, Half, Half, Half, new Vector2(0, -46), Vector2.zero, Color.clear);
            int tiers = 3;
            for (int i = 0; i < tiers; i++)
                chargePips.Add(MakeRect($"Tier{i}", chargeRoot, Half, Half, Half, new Vector2((i - (tiers - 1) / 2f) * 30f, 0), new Vector2(24, 8), new Color(1, 1, 1, 0.25f)).GetComponent<Image>());
            chargeRoot.gameObject.SetActive(false);

            sigilText = Label("Sigil", root, 30, TextAnchor.MiddleCenter);
            sigilText.rectTransform.anchoredPosition = new Vector2(0, -95);

            statusText = Label("Status", root, 24, TextAnchor.MiddleCenter);
            statusText.rectTransform.anchoredPosition = new Vector2(0, 170);

            centerText = Label("Center", root, 42, TextAnchor.MiddleCenter);
            centerText.rectTransform.anchoredPosition = new Vector2(0, 120);

            bannerText = Label("KillBanner", root, 40, TextAnchor.UpperCenter);
            bannerText.supportRichText = true;
            bannerText.rectTransform.offsetMax = new Vector2(0, -60);

            scoreboardPanel = MakeRect("Scoreboard", root, Half, Half, Half, new Vector2(0, 60), new Vector2(560, 300), new Color(0, 0, 0, 0.75f)).gameObject;
            scoreboardText = Label("Text", scoreboardPanel.transform, 30, TextAnchor.MiddleCenter);
            scoreboardText.supportRichText = true;
            scoreboardPanel.SetActive(false);

            hudRoot = root;
            BuildSlots(root); // last, so a problem here can't leave the rest of the HUD half-built
        }

        RectTransform Bar(RectTransform root, string barName, float y, Color color, out Text label)
        {
            var bg = MakeRect(barName, root, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(40, y), new Vector2(440, 30), new Color(0, 0, 0, 0.6f));
            var fill = MakeRect("Fill", bg, Vector2.zero, Vector2.one, new Vector2(0, 0.5f), Vector2.zero, Vector2.zero, color);
            fill.offsetMin = new Vector2(3, 3);
            fill.offsetMax = new Vector2(-3, -3);
            label = Label("Value", bg, 18, TextAnchor.MiddleCenter);
            return fill;
        }

        void BuildSlots(RectTransform root)
        {
            if (!caster || slotViews.Count > 0) return;
            var entries = new List<(int index, string key)>();
            for (int i = 0; i < caster.SlotCount; i++)
                if (caster.GetSpell(i)) entries.Add((i, i < LocalPlayerInput.CastLabels.Length ? LocalPlayerInput.CastLabels[i] : $"#{i}"));
            for (int j = 0; j < caster.SigilCount; j++)
            {
                int index = SpellCaster.SigilIndex(j);
                if (caster.GetSpell(index)) entries.Add((index, "F " + caster.GetSigilSequence(j)));
            }

            const float size = 84f, gap = 12f;
            float total = entries.Count * size + Mathf.Max(0, entries.Count - 1) * gap;
            for (int k = 0; k < entries.Count; k++)
            {
                var (index, keyLabel) = entries[k];
                var spell = caster.GetSpell(index);
                float x = -total / 2f + k * (size + gap) + size / 2f;
                var box = MakeRect($"Slot{index}", root, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                    new Vector2(x, 36), new Vector2(size, size), new Color(0, 0, 0, 0.6f));
                var tint = spell.Color; tint.a = 0.55f;
                var icon = MakeRect("Tint", box, Vector2.zero, Vector2.one, Half, Vector2.zero, Vector2.zero, tint);
                icon.offsetMin = new Vector2(4, 4); icon.offsetMax = new Vector2(-4, -4);

                var nameLabel = Label("Name", box, 13, TextAnchor.UpperCenter);
                nameLabel.text = spell.DisplayName;
                nameLabel.rectTransform.offsetMax = new Vector2(0, -6);
                var key = Label("Key", box, 15, TextAnchor.LowerCenter);
                key.text = keyLabel;
                key.rectTransform.offsetMin = new Vector2(0, 6);

                var overlay = MakeRect("Cooldown", box, Vector2.zero, new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, Vector2.zero, new Color(0, 0, 0, 0.7f));
                overlay.offsetMin = Vector2.zero; overlay.offsetMax = Vector2.zero;
                var timer = Label("Timer", box, 28, TextAnchor.MiddleCenter);
                var charges = Label("Charges", box, 16, TextAnchor.UpperRight);
                charges.rectTransform.offsetMax = new Vector2(-6, -22);
                slotViews.Add(new SlotView { Index = index, Spell = spell, Overlay = overlay, Timer = timer, Charges = charges, Tint = icon.GetComponent<Image>() });
            }
        }

        void BuildCrosshair(RectTransform root)
        {
            var center = MakeRect("Crosshair", root, Half, Half, Half, Vector2.zero, Vector2.zero, Color.clear);
            crosshairParts.Add(MakeRect("Dot", center, Half, Half, Half, Vector2.zero, new Vector2(4, 4), crosshairColor).GetComponent<Image>());
            const float gap = 9f, len = 10f, thick = 2f;
            crosshairParts.Add(MakeRect("Up", center, Half, Half, Half, new Vector2(0, gap + len / 2), new Vector2(thick, len), crosshairColor).GetComponent<Image>());
            crosshairParts.Add(MakeRect("Down", center, Half, Half, Half, new Vector2(0, -gap - len / 2), new Vector2(thick, len), crosshairColor).GetComponent<Image>());
            crosshairParts.Add(MakeRect("Left", center, Half, Half, Half, new Vector2(-gap - len / 2, 0), new Vector2(len, thick), crosshairColor).GetComponent<Image>());
            crosshairParts.Add(MakeRect("Right", center, Half, Half, Half, new Vector2(gap + len / 2, 0), new Vector2(len, thick), crosshairColor).GetComponent<Image>());
        }

        static readonly Vector2 Half = new Vector2(0.5f, 0.5f);

        // ---------- Update ----------

        void Update()
        {
            if (!match && MatchManager.Instance)
            {
                match = MatchManager.Instance;
                match.Kill += OnKill;
            }

            if (health)
            {
                healthFill.anchorMax = new Vector2(health.Normalized, 1f);
                healthText.text = $"{Mathf.CeilToInt(health.Current)} / {Mathf.CeilToInt(health.Max)}";
            }
            if (mana)
            {
                manaFill.anchorMax = new Vector2(mana.Normalized, 1f);
                manaText.text = $"{Mathf.FloorToInt(mana.Current)} / {Mathf.CeilToInt(mana.Max)}";
            }

            if (slotViews.Count == 0 && caster) BuildSlots(hudRoot); // spells assigned after Awake
            UpdateSlots();
            UpdateCasting();
            UpdateStatus();

            bannerText.enabled = Time.time < bannerUntil;

            bool showBoard = Keyboard.current != null && Keyboard.current.tabKey.isPressed;
            scoreboardPanel.SetActive(showBoard);
            if (showBoard) scoreboardText.text = BuildScoreboard();

            hitMarker = Mathf.MoveTowards(hitMarker, 0f, Time.deltaTime * 5f);
            Color c = Color.Lerp(crosshairColor, hitMarkerColor, hitMarker);
            foreach (var img in crosshairParts) img.color = c;
            crosshairParts[0].rectTransform.localScale = Vector3.one * (1f + hitMarker * 1.5f);
        }

        void UpdateSlots()
        {
            foreach (var v in slotViews)
            {
                float f = caster.CooldownFraction(v.Index);
                v.Overlay.anchorMax = new Vector2(1f, f);
                float remaining = caster.CooldownRemaining(v.Index);
                v.Timer.text = remaining > 0.05f ? (remaining < 1f ? remaining.ToString("0.0") : Mathf.CeilToInt(remaining).ToString()) : "";
                v.Charges.text = v.Spell.Charges > 1 ? caster.ChargesLeft(v.Index).ToString() : "";

                bool affordable = !mana || mana.CanAfford(v.Spell.ManaCost(0));
                var tint = affordable ? v.Spell.Color : Color.Lerp(v.Spell.Color, Color.gray, 0.75f);
                tint.a = affordable ? 0.55f : 0.3f;
                v.Tint.color = tint;
            }
        }

        void UpdateCasting()
        {
            if (!caster) return;

            bool charging = caster.IsCharging;
            chargeRoot.gameObject.SetActive(charging);
            if (charging)
            {
                var spell = caster.ChargingSpell;
                int tier = caster.ChargeTier;
                for (int i = 0; i < chargePips.Count; i++)
                {
                    bool exists = i < spell.TierCount;
                    chargePips[i].enabled = exists;
                    var col = spell.Color;
                    col.a = i <= tier ? 1f : 0.25f;
                    chargePips[i].color = col;
                }
            }

            if (caster.IsDrawingSigil)
            {
                var sb = new StringBuilder("Sigil  ");
                foreach (char ch in caster.CurrentStrokes) sb.Append(ch).Append(' ');
                sb.Append('_');
                sigilText.text = sb.ToString();
                sigilText.color = Color.white;
            }
            else if (Time.time < sigilFlashUntil && sigilFlash != null)
            {
                sigilText.text = caster.LockoutRemaining > 0f ? $"{sigilFlash} ({caster.LockoutRemaining:0.0}s)" : sigilFlash;
                sigilText.color = new Color(1f, 0.5f, 0.4f);
            }
            else sigilText.text = "";
        }

        void UpdateStatus()
        {
            if (health && health.IsDead)
            {
                float t = match && self ? match.RespawnRemaining(self) : 0f;
                centerText.text = t > 0f ? $"Respawning in {Mathf.CeilToInt(t)}" : "Respawning...";
                centerText.enabled = true;
            }
            else centerText.enabled = false;

            statusText.text = health && health.IsSpawnProtected ? $"Spawn protection {health.SpawnProtectionRemaining:0.0}s  (ends when you cast)" : "";
        }

        string BuildScoreboard()
        {
            if (!match) return "No match running";
            var sb = new StringBuilder("<b>Score</b>\n\n");
            foreach (var p in match.Participants.Where(x => x != null).OrderByDescending(x => match.GetScore(x)))
            {
                string n = p == self ? $"<color=#9fd0ff>{p.DisplayName} (you)</color>" : p.DisplayName;
                sb.Append(n).Append("    ").Append(match.GetScore(p)).Append('\n');
            }
            return sb.ToString();
        }

        // ---------- Helpers ----------

        RectTransform MakeRect(string objName, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 pos, Vector2 size, Color color)
        {
            var go = new GameObject(objName, typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin; rt.anchorMax = anchorMax; rt.pivot = pivot;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return rt;
        }

        Text Label(string objName, Transform parent, int fontSize, TextAnchor anchor)
        {
            var go = new GameObject(objName, typeof(RectTransform), typeof(Text), typeof(Shadow));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            var t = go.GetComponent<Text>();
            t.font = font;
            t.fontSize = fontSize;
            t.alignment = anchor;
            t.color = Color.white;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }
    }
}
