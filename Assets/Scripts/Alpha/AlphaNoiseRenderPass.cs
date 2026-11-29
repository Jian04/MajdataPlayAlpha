using UnityEngine;
using UnityEngine.Rendering;
using MajdataPlay.Scenes.Game;

namespace MajdataPlay.Alpha
{
    internal sealed class AlphaNoiseRenderPass
    {
        AlphaVisualTimeline timeline;
        AlphaNoiseController owner;
        readonly AlphaNoiseRenderer compositor=new();
        internal bool Prepare(AlphaVisualTimeline value)
        {
            if(timeline!=value || !owner) {
                Reset(); timeline=value;
                if(!value.HasNoise) return false;
                owner=new GameObject("Alpha noise fields").AddComponent<AlphaNoiseController>();
                owner.Configure(value.NoiseEvents,()=>Majdata<INoteController>.Instance?.ThisFrameSec ?? 0,value);
            }
            owner.RenderAt(owner.Time);
            return owner.HasActive;
        }
        static readonly int Output = Shader.PropertyToID("_AlphaNoiseOutput");

        internal void Render(CommandBuffer commands, Camera camera, RenderTexture target)
        {
            var material = compositor.Prepare(owner, camera, target.width, target.height);
            if (!material) return;
            material.SetFloat("_AlphaClipSpace", 0);
            var descriptor = target.descriptor;
            descriptor.depthBufferBits = 0;
            descriptor.msaaSamples = 1;
            commands.GetTemporaryRT(Output, descriptor, FilterMode.Bilinear);
            commands.Blit(target, Output, material, 3);
            commands.Blit(Output, target);
            commands.ReleaseTemporaryRT(Output);
        }
        internal void Reset() { timeline=null; if(owner) { owner.Clear(); if(Application.isPlaying) Object.Destroy(owner.gameObject); else Object.DestroyImmediate(owner.gameObject); } owner=null; }
        internal void Dispose() { Reset(); compositor.Dispose(); }
    }
}
