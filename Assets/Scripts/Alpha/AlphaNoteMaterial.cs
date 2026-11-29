using System.Collections.Generic;
using UnityEngine;

namespace MajdataPlay.Alpha
{
    internal static class AlphaNoteMaterial
    {
        static Material _fallback;
        static readonly int SizeId = Shader.PropertyToID("_NoteSize");
        static readonly int ColorId = Shader.PropertyToID("_NoteColor");
        static readonly int OpacityId = Shader.PropertyToID("_NoteAlpha");
        static readonly int TintCoverageId = Shader.PropertyToID("_TintCoverage");
        static readonly Dictionary<SpriteRenderer, Material> Originals = new();
        static readonly HashSet<SpriteRenderer> Hidden = new();
        static readonly Dictionary<SpriteRenderer, (uint? Color, float Strength, float Alpha, float X, float Y, bool MineTint, Material Material, bool MineGuide)> Applied = new();
        internal static void Apply(SpriteRenderer renderer, ref MaterialPropertyBlock properties, uint? color, float alpha, float sizeX = 1, float sizeY = 1, bool mine = false, float tintStrength = 1, bool mineGuide = false)
        {
            var mineTint = mine && color.HasValue;
            var modified = color.HasValue || alpha != 1 || sizeX != 1 || sizeY != 1 || mineGuide;
            // A pooled renderer can be disabled on its one reset frame, before the new note appears.
            if (!renderer.enabled && modified) return;
            if (alpha <= 0)
            {
                if (!renderer.forceRenderingOff)
                {
                    Hidden.Add(renderer);
                    renderer.forceRenderingOff = true;
                }
                return;
            }
            if (Hidden.Remove(renderer)) renderer.forceRenderingOff = false;
            var hadOverrides = Applied.TryGetValue(renderer, out var previous);
            // SIZE/ANGLE use transforms. Do not attach an otherwise empty
            // property block to every sprite in those charts.
            if (!modified && !hadOverrides) return;
            // These properties belong to Alpha. Native shine shaders animate
            // independently, so unchanged overrides need no native read/write.
            if (hadOverrides && previous.Color == color && previous.Strength == tintStrength && previous.Alpha == alpha &&
                previous.X == sizeX && previous.Y == sizeY && previous.MineTint == mineTint && renderer.sharedMaterial == previous.Material && previous.MineGuide == mineGuide)
                return;
            EnsureShader(renderer, modified, mineTint);
            properties ??= new MaterialPropertyBlock();
            renderer.GetPropertyBlock(properties);
            properties.SetColor(ColorId, color.HasValue
                ? new Color(((color.Value >> 16) & 255) / 255f, ((color.Value >> 8) & 255) / 255f, (color.Value & 255) / 255f, tintStrength)
                : new Color(1, 1, 1, 0));
            properties.SetFloat(OpacityId, alpha);
            properties.SetFloat("_Grayscale", mineGuide ? 1 - (color.HasValue ? tintStrength : 0) : 0);
            properties.SetFloat(TintCoverageId, mine && color.HasValue ? 1f : 0f);
            properties.SetVector(SizeId, new Vector4(sizeX, sizeY, 1, 1));
            renderer.SetPropertyBlock(properties);
            Applied[renderer] = (color, tintStrength, alpha, sizeX, sizeY, mineTint, renderer.sharedMaterial, mineGuide);
        }
        internal static void EnsureShader(SpriteRenderer renderer, bool modified, bool mineTint = false)
        {
            // Native break/hold shaders retain their shine and gain the same display properties.
            if (renderer.sharedMaterial != _fallback && renderer.sharedMaterial &&
                renderer.sharedMaterial.HasProperty("_NoteAlpha") &&
                (!mineTint || renderer.sharedMaterial.HasProperty("_TintCoverage")))
            {
                Originals.Remove(renderer);
                return;
            }
            if (!modified)
            {
                if (Originals.TryGetValue(renderer, out var original))
                {
                    if (renderer.sharedMaterial == _fallback) renderer.sharedMaterial = original;
                    Originals.Remove(renderer);
                }
                return;
            }
            if (!_fallback) _fallback = Resources.Load<Material>("AlphaNote");
            if (!_fallback) return;
            if (renderer.sharedMaterial != _fallback) Originals[renderer] = renderer.sharedMaterial;
            renderer.sharedMaterial = _fallback;
        }
        internal static void Release(SpriteRenderer renderer)
        {
            if (ReferenceEquals(renderer, null)) return;
            if (Hidden.Remove(renderer) && renderer) renderer.forceRenderingOff = false;
            Applied.Remove(renderer);
            if (renderer && Originals.TryGetValue(renderer, out var original) && renderer.sharedMaterial == _fallback)
                renderer.sharedMaterial = original;
            Originals.Remove(renderer);
        }
        internal static void Clear()
        {
            foreach (var renderer in Hidden) if (renderer) renderer.forceRenderingOff = false;
            Hidden.Clear();
            foreach (var pair in Originals)
                if (pair.Key && pair.Key.sharedMaterial == _fallback) pair.Key.sharedMaterial = pair.Value;
            Originals.Clear();
            Applied.Clear();
        }
    }
}
