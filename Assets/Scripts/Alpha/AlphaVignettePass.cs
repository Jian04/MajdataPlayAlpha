using UnityEngine;
using UnityEngine.Rendering;

namespace MajdataPlay.Alpha
{
    // A black overlay needs no scene copy and can never sample the sub-display.
    internal sealed class AlphaVignettePass
    {
        Material material;
        float strength, gradient;
        Vector4 field;
        internal bool Prepare(AlphaVisualTimeline timeline, float time, Vector4 rect, Rect viewport)
        {
            strength = timeline.ScreenEffect("Vignette",time,out var effect);
            if (strength <= .0001f) return false;
            gradient = effect?.gradient == true ? 1 : 0;
            field = new Vector4(viewport.x+rect.x*viewport.width,viewport.y+rect.y*viewport.height,
                viewport.x+rect.z*viewport.width,viewport.y+rect.w*viewport.height);
            if (!material)
            {
                var shader = Resources.Load<Shader>("AlphaVignette");
                if (!shader) return false;
                material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            }
            return true;
        }
        readonly MaterialPropertyBlock properties = new();

        internal void Render(CommandBuffer commands, RenderTexture target)
        {
            properties.SetVector("_Field", field);
            properties.SetFloat("_Aspect", target.width / (float)target.height);
            properties.SetFloat("_Strength", Mathf.Clamp01(strength));
            properties.SetFloat("_Gradient", gradient);
            commands.SetRenderTarget(target);
            commands.DrawProcedural(Matrix4x4.identity, material, 0, MeshTopology.Triangles, 3, 1, properties);
        }
        internal void Dispose() { Object.Destroy(material); material=null; }
    }
}
