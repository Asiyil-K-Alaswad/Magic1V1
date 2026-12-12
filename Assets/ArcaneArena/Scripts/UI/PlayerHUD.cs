using System.Collections.Generic;
using ArcaneArena.Combat;
using ArcaneArena.Spells;
using UnityEngine;
using UnityEngine.UI;

namespace ArcaneArena.UI
{
    /// <summary>
    /// Builds its own overlay canvas at runtime: crosshair + hit marker, health bar, spell slots with
    /// cooldown sweep, death banner. Put it on the LOCAL player only. Replace with authored UI whenever.
    /// </summary>
    public class PlayerHUD : MonoBehaviour
    {
        [SerializeField] Health health;
        [SerializeField] SpellCaster caster;
        [SerializeField] string[] slotKeyLabels = { "LMB", "RMB", "Q", "E" };
        [SerializeField] Color healthColor = new Color(0.85f, 0.2f, 0.25f);
        [SerializeField] Color crosshairColor = new Color(1f, 1f, 1f, 0.9f);
        [SerializeField] Color hitMarkerColor = new Color(1f, 0.85f, 0.2f);

        class SlotView
        {
            public int Slot;
            public RectTransform Overlay;
            public Text Timer;
        }

        GameObject canvasGO;
        RectTransform healthFill;
        Text healthText, deathText;
        readonly List<Image> crosshairParts = new List<Image>();
        readonly List<SlotView> slotViews = new List<SlotView>();
        float hitMarker;
        Font font;

        void Awake()
        {
            if (!health) health = GetComponent<Health>();
            if (!caster) caster = GetComponent<SpellCaster>();
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Build();
        }

        void OnEnable() => Projectile.HitConfirmed += OnHitConfirmed;
        void OnDisable() => Projectile.HitConfirmed -= OnHitConfirmed;
        void OnDestroy() { if (canvasGO) Destroy(canvasGO); }

        void OnHitConfirmed(GameObject instigator, IDamageable victim, float dmg)
        {
            if (instigator == gameObject) hitMarker = 1f;
        }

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

            // Health bar, bottom-left.
            var bg = MakeRect("HealthBar", root, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0),
                new Vector2(40, 40), new Vector2(440, 30), new Color(0, 0, 0, 0.6f));
            healthFill = MakeRect("Fill", bg, Vector2.zero, Vector2.one, new Vector2(0, 0.5f), Vector2.zero, Vector2.zero, healthColor);
            healthFill.offsetMin = new Vector2(3, 3);
            healthFill.offsetMax = new Vector2(-3, -3);
            healthText = Label("Value", bg, 18, TextAnchor.MiddleCenter);

            // Spell slots, bottom-center.
            if (caster)
            {
                var used = new List<int>();
                for (int i = 0; i < caster.SlotCount; i++) if (caster.GetSpell(i)) used.Add(i);
                const float size = 84f, gap = 12f;
                float total = used.Count * size + (used.Count - 1) * gap;
                for (int k = 0; k < used.Count; k++)
                {
                    int slot = used[k];
                    var spell = caster.GetSpell(slot);
                    float x = -total / 2f + k * (size + gap) + size / 2f;
                    var box = MakeRect($"Slot{slot}", root, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                        new Vector2(x, 36), new Vector2(size, size), new Color(0, 0, 0, 0.6f));
                    var tint = spell.Color; tint.a = 0.55f;
                    var icon = MakeRect("Tint", box, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, tint);
                    icon.offsetMin = new Vector2(4, 4); icon.offsetMax = new Vector2(-4, -4);

                    var nameLabel = Label("Name", box, 14, TextAnchor.UpperCenter);
                    nameLabel.text = spell.DisplayName;
                    nameLabel.rectTransform.offsetMax = new Vector2(0, -6);
                    var key = Label("Key", box, 16, TextAnchor.LowerCenter);
                    key.text = slot < slotKeyLabels.Length ? slotKeyLabels[slot] : $"#{slot}";
                    key.rectTransform.offsetMin = new Vector2(0, 6);

                    var overlay = MakeRect("Cooldown", box, Vector2.zero, new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, Vector2.zero, new Color(0, 0, 0, 0.7f));
                    overlay.offsetMin = Vector2.zero; overlay.offsetMax = Vector2.zero;
                    var timer = Label("Timer", box, 28, TextAnchor.MiddleCenter);
                    slotViews.Add(new SlotView { Slot = slot, Overlay = overlay, Timer = timer });
                }
            }

            deathText = Label("Death", root, 42, TextAnchor.MiddleCenter);
            deathText.rectTransform.anchoredPosition = new Vector2(0, 120);
            deathText.text = "You were defeated. Respawning...";
            deathText.enabled = false;
        }

        void BuildCrosshair(RectTransform root)
        {
            var center = MakeRect("Crosshair", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, Color.clear);
            crosshairParts.Add(MakeRect("Dot", center, Half, Half, Half, Vector2.zero, new Vector2(4, 4), crosshairColor).GetComponent<Image>());
            const float gap = 9f, len = 10f, thick = 2f;
            crosshairParts.Add(MakeRect("Up", center, Half, Half, Half, new Vector2(0, gap + len / 2), new Vector2(thick, len), crosshairColor).GetComponent<Image>());
            crosshairParts.Add(MakeRect("Down", center, Half, Half, Half, new Vector2(0, -gap - len / 2), new Vector2(thick, len), crosshairColor).GetComponent<Image>());
            crosshairParts.Add(MakeRect("Left", center, Half, Half, Half, new Vector2(-gap - len / 2, 0), new Vector2(len, thick), crosshairColor).GetComponent<Image>());
            crosshairParts.Add(MakeRect("Right", center, Half, Half, Half, new Vector2(gap + len / 2, 0), new Vector2(len, thick), crosshairColor).GetComponent<Image>());
        }

        static readonly Vector2 Half = new Vector2(0.5f, 0.5f);

        void Update()
        {
            if (health)
            {
                float n = health.Normalized;
                healthFill.anchorMax = new Vector2(n, 1f);
                healthText.text = $"{Mathf.CeilToInt(health.Current)} / {Mathf.CeilToInt(health.Max)}";
                deathText.enabled = health.IsDead;
            }

            foreach (var v in slotViews)
            {
                float f = caster.CooldownFraction(v.Slot);
                v.Overlay.anchorMax = new Vector2(1f, f);
                float remaining = caster.CooldownRemaining(v.Slot);
                v.Timer.text = remaining > 0.05f ? (remaining < 1f ? remaining.ToString("0.0") : Mathf.CeilToInt(remaining).ToString()) : "";
            }

            hitMarker = Mathf.MoveTowards(hitMarker, 0f, Time.deltaTime * 5f);
            Color c = Color.Lerp(crosshairColor, hitMarkerColor, hitMarker);
            foreach (var img in crosshairParts) img.color = c;
            crosshairParts[0].rectTransform.localScale = Vector3.one * (1f + hitMarker * 1.5f);
        }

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
