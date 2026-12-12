using ArcaneArena.Core;
using UnityEngine;

namespace ArcaneArena.Spells
{
    /// <summary>
    /// Presentation only: a glow at the cast point that grows with Fireball's charge tier, and the sigil
    /// drawn in the air in front of the caster so the opponent can read it. Reads SpellCaster state/events.
    /// With Fusion this runs on every client in Render(), from replicated charge/sigil state.
    /// </summary>
    [RequireComponent(typeof(SpellCaster))]
    public class CastingVisuals : MonoBehaviour
    {
        [SerializeField] Vector3 sigilOffset = new Vector3(0f, 1.35f, 0.9f);
        [SerializeField] float strokeLength = 0.35f;
        [SerializeField] float lineWidth = 0.06f;
        [SerializeField] Color sigilColor = new Color(1f, 0.55f, 0.2f);
        [SerializeField] Color fizzleColor = new Color(1f, 0.15f, 0.15f);
        [SerializeField] float fadeTime = 0.35f;

        SpellCaster caster;
        Transform glow;
        Light glowLight;
        Material glowMat;
        LineRenderer line;
        Material lineMat;
        Vector3 pen;
        float fadeStart = -1f;
        Color fadeColor;

        void Awake()
        {
            caster = GetComponent<SpellCaster>();

            var g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            g.name = "Charge Glow";
            Destroy(g.GetComponent<Collider>());
            glow = g.transform;
            glow.SetParent(caster.CastPoint, false);
            glowMat = RuntimeVisuals.CreateUnlit(Color.white, transparent: true);
            g.GetComponent<Renderer>().sharedMaterial = glowMat;
            glowLight = g.AddComponent<Light>();
            glowLight.type = LightType.Point;
            glowLight.range = 3f;
            g.SetActive(false);

            var l = new GameObject("Sigil");
            l.transform.SetParent(transform, false);
            l.transform.localPosition = sigilOffset;
            line = l.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.widthMultiplier = lineWidth;
            line.numCapVertices = 4;
            line.numCornerVertices = 4;
            line.alignment = LineAlignment.View;
            lineMat = RuntimeVisuals.CreateUnlit(sigilColor, transparent: true);
            line.sharedMaterial = lineMat;
            line.positionCount = 0;
        }

        void OnEnable()
        {
            caster.SigilStarted += OnSigilStarted;
            caster.SigilStroke += OnSigilStroke;
            caster.SigilEnded += OnSigilEnded;
        }

        void OnDisable()
        {
            caster.SigilStarted -= OnSigilStarted;
            caster.SigilStroke -= OnSigilStroke;
            caster.SigilEnded -= OnSigilEnded;
        }

        void OnDestroy()
        {
            if (glowMat) Destroy(glowMat);
            if (lineMat) Destroy(lineMat);
        }

        void OnSigilStarted()
        {
            fadeStart = -1f;
            pen = Vector3.zero;
            line.positionCount = 1;
            line.SetPosition(0, pen);
            SetLineColor(sigilColor, 1f);
        }

        void OnSigilStroke(char c)
        {
            Vector3 d = c == 'W' ? Vector3.up : c == 'S' ? Vector3.down : c == 'A' ? Vector3.left : Vector3.right;
            pen += d * strokeLength;
            line.positionCount++;
            line.SetPosition(line.positionCount - 1, pen);
        }

        void OnSigilEnded(SigilResult result)
        {
            fadeColor = result == SigilResult.Fizzled ? fizzleColor : result == SigilResult.Cast ? Color.white : sigilColor;
            fadeStart = Time.time;
        }

        void Update()
        {
            // Charge glow.
            bool charging = caster.IsCharging;
            if (glow.gameObject.activeSelf != charging) glow.gameObject.SetActive(charging);
            if (charging)
            {
                var spell = caster.ChargingSpell;
                int tier = caster.ChargeTier;
                float r = spell is ChargedProjectileSpell cps ? cps.RadiusForTier(tier) : 0.2f;
                float pulse = 1f + 0.12f * Mathf.Sin(Time.time * (10f + tier * 8f));
                glow.localScale = Vector3.one * r * 2f * pulse;
                var c = spell.Color; c.a = 0.55f + 0.15f * tier;
                RuntimeVisuals.SetColor(glowMat, c);
                glowLight.color = spell.Color;
                glowLight.intensity = 1f + tier * 1.5f;
            }

            // Sigil fade-out after it ends.
            if (fadeStart >= 0f)
            {
                float k = (Time.time - fadeStart) / Mathf.Max(0.01f, fadeTime);
                if (k >= 1f) { line.positionCount = 0; fadeStart = -1f; }
                else SetLineColor(fadeColor, 1f - k);
            }
        }

        void SetLineColor(Color c, float alpha)
        {
            c.a = alpha;
            RuntimeVisuals.SetColor(lineMat, c);
        }
    }
}
