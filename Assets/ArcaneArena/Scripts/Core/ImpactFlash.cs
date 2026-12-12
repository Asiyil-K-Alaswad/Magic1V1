using UnityEngine;

namespace ArcaneArena.Core
{
    /// <summary>Tiny expanding/fading sphere used as a placeholder impact effect.</summary>
    public class ImpactFlash : MonoBehaviour
    {
        const float Duration = 0.25f;
        float t, size;
        Material mat;
        Color color;

        public static void Spawn(Vector3 position, Color color, float size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "ImpactFlash";
            Destroy(go.GetComponent<Collider>());
            go.transform.position = position;
            var f = go.AddComponent<ImpactFlash>();
            f.size = size;
            f.color = color;
            f.mat = RuntimeVisuals.CreateUnlit(color, transparent: true);
            go.GetComponent<Renderer>().sharedMaterial = f.mat;
            go.transform.localScale = Vector3.one * size * 0.3f;
        }

        void Update()
        {
            t += Time.deltaTime / Duration;
            if (t >= 1f) { Destroy(gameObject); return; }
            transform.localScale = Vector3.one * Mathf.Lerp(size * 0.3f, size, t);
            var c = color; c.a = 1f - t;
            RuntimeVisuals.SetColor(mat, c);
        }

        void OnDestroy() { if (mat) Destroy(mat); }
    }
}
