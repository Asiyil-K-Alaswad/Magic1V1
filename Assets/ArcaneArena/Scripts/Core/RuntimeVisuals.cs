using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ArcaneArena.Core
{
    /// <summary>
    /// Placeholder materials so the prototype runs with zero art. Prefers URP/Unlit, falls back to
    /// built-in shaders. For player builds, either assign real prefabs on the spell assets or add
    /// "Universal Render Pipeline/Unlit" to Graphics settings > Always Included Shaders.
    /// </summary>
    public static class RuntimeVisuals
    {
        static readonly Dictionary<(Color, bool), Material> cache = new Dictionary<(Color, bool), Material>();

        public static Material GetUnlit(Color color, bool transparent = false)
        {
            if (cache.TryGetValue((color, transparent), out var m) && m) return m;
            m = CreateUnlit(color, transparent);
            cache[(color, transparent)] = m;
            return m;
        }

        public static Material CreateUnlit(Color color, bool transparent = false)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (!shader) shader = Shader.Find(transparent ? "Sprites/Default" : "Unlit/Color");
            var m = new Material(shader) { name = $"Runtime Unlit {ColorUtility.ToHtmlStringRGBA(color)}" };
            if (transparent) MakeTransparent(m);
            SetColor(m, color);
            return m;
        }

        public static void SetColor(Material m, Color c)
        {
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        }

        static void MakeTransparent(Material m)
        {
            if (m.HasProperty("_Surface"))
            {
                m.SetFloat("_Surface", 1f); // Transparent
                m.SetFloat("_Blend", 0f);   // Alpha
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
        }
    }
}
