using System;
using UnityEngine;

// Mask composition and ActiveBlock color arithmetic adapted from
// Phira-Pro/Phira-Pro (GPL-3.0), prpr/src/core/block_{mask,shader}.rs.
// Sensor shapes and warning timing remain ViewAlpha's chart-authored regions.
internal sealed class AlphaNoiseRenderer : IDisposable
{
    private AlphaNoiseController owner;
    private Camera cameraSource;
    private Matrix4x4 fieldMatrix;
    private Material material;
    private Texture2D sourceMask, sourceStyles;
    private byte[] maskBytes;
    private Color32[] stylePixels;
    private int[] styleQueue, styleDistance;
    private RenderTexture compose, ping, pong;
    private int width, height;
    private static readonly float[] GlowWeights = MakeGlowWeights();
    readonly Vector4[] touchPoints = new Vector4[33];
    readonly float[] touchFrom = new float[33], touchChanged = new float[33], touchScale = new float[33];
    internal Vector4[] TouchPoints => touchPoints;
    ulong previousTouches;
    float lastTouchTime = float.NegativeInfinity;

    void PrepareTouches(AlphaNoiseController value, Camera camera)
    {
        var touches = MajdataPlay.Alpha.AlphaNoiseInputGate.TouchingMask;
        var time = (float)value.Time;
        int count = 0;
        for (int i = 0; i < 33; i++)
        {
            bool held = (touches & (1UL << i)) != 0;
            if (held != ((previousTouches & (1UL << i)) != 0))
            {
                touchFrom[i] = held ? 0 : touchScale[i]; touchChanged[i] = time;
            }
            touchScale[i] = Mathf.Lerp(touchFrom[i], held ? 1 : 0, Mathf.Clamp01((time-touchChanged[i])/.1f));
            if (touchScale[i] <= 0 || count == 10) continue;
            var center = MajdataPlay.Scenes.Game.Utils.NoteHelper.GetTouchAreaPosition((MajdataPlay.IO.SensorArea)i);
            var uv = camera.WorldToViewportPoint(value.FieldMatrix.MultiplyPoint3x4(center));
            float spacing = float.MaxValue;
            foreach (var neighbor in MajdataPlay.Scenes.Game.NoteLoader.GetTouchNeighbors((MajdataPlay.IO.SensorArea)i))
                spacing = Mathf.Min(spacing,Vector3.Distance(center,MajdataPlay.Scenes.Game.Utils.NoteHelper.GetTouchAreaPosition(neighbor)));
            // The highlight diameter follows the nearest sensor spacing.
            var edge = camera.WorldToViewportPoint(value.FieldMatrix.MultiplyPoint3x4(center+Vector3.up*spacing));
            var delta = edge-uv;
            delta.x *= camera.aspect;
            touchPoints[count++] = new Vector4(uv.x,uv.y,touchScale[i],new Vector2(delta.x,delta.y).magnitude);
        }
        previousTouches = touches;
        lastTouchTime = time;
        material.SetInt("_NoiseTouchCount", count);
        material.SetVectorArray("_NoiseTouches",touchPoints);

    }
    internal Material Prepare(AlphaNoiseController value,Camera camera,int outputWidth,int outputHeight)
    {
        if (value != owner || value != null && value.Time < lastTouchTime)
        {
            Array.Clear(touchFrom, 0, touchFrom.Length);
            Array.Clear(touchScale, 0, touchScale.Length);
            previousTouches = 0;
        }
        owner=value;
        if(owner==null || !owner.HasActive) return null;
        Ensure(outputWidth,outputHeight);
        PrepareTouches(owner,camera);
        owner.FillActiveMask(camera,owner.FieldMatrix,width,height,maskBytes,stylePixels);
        // Extend the nearest region's styling into the glow band. Padding does
        // not change the shape mask, input blocking, or adjacent union seams.
        PadStyles();
        sourceMask.LoadRawTextureData(maskBytes); sourceMask.Apply(false);
        sourceStyles.SetPixels32(stylePixels); sourceStyles.Apply(false);
        material.SetTexture("_Styles",sourceStyles);
        material.SetFloat("_ZoneTime",(float)owner.Time);
        material.SetVector("_OutputSize",new Vector4(outputWidth,outputHeight,1f/outputWidth,1f/outputHeight));
        ping.filterMode=FilterMode.Point; pong.filterMode=FilterMode.Point;
        Graphics.Blit(sourceMask,compose,material,0);
        Graphics.Blit(compose,ping,material,1);
        for(int i=0;i<GlowWeights.Length;i++)
        {
            if(GlowWeights[i]<.01f) break;
            material.SetFloat("_FirstRing",i==0?1:0);
            material.SetFloat("_GlowWeight",GlowWeights[i]);
            Graphics.Blit(ping,pong,material,2);
            (ping,pong)=(pong,ping);
        }
        // Native Edge/Glow are linear at full resolution; composition/dilation are point sampled.
        ping.filterMode=FilterMode.Bilinear;
        material.SetTexture("_Masks",ping);
        return material;
    }
    private void Ensure(int outputWidth,int outputHeight)
    {
        if(material==null)
        {
            material=new Material(Resources.Load<Shader>("AlphaNoiseComposite")) { hideFlags=HideFlags.HideAndDontSave };
            var noise=Resources.Load<Texture2D>("NoiseZone/BlockNoise1");
            var spark=Resources.Load<Texture2D>("NoiseZone/PointNoise");
            material.SetTexture("_DisplaceTex",noise); material.SetTexture("_SparkTex",spark);
            material.SetTexture("_TouchHover",Resources.Load<Texture2D>("NoiseZone/TouchHover"));
            material.SetTexture("_TouchNoise",Resources.Load<Texture2D>("NoiseZone/FD_Noise_00000"));
        }
        int bw=Math.Max(1,outputWidth/8), bh=Math.Max(1,outputHeight/8);
        if(bw==width && bh==height && sourceMask!=null) return;
        ReleaseMasks(); width=bw; height=bh;
        maskBytes=new byte[width*height];
        stylePixels=new Color32[width*height]; styleQueue=new int[width*height]; styleDistance=new int[width*height];
        sourceMask=new Texture2D(width,height,TextureFormat.R8,false,true) { filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp };
        sourceStyles=new Texture2D(width,height,TextureFormat.RGBA32,false,true) { filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp };
        compose=Target(width,height,RenderTextureFormat.R8);
        ping=Target(width*2,height*2,RenderTextureFormat.ARGB32);
        pong=Target(width*2,height*2,RenderTextureFormat.ARGB32);
    }
    private void PadStyles()
    {
        int head=0,tail=0;
        for(int i=0;i<maskBytes.Length;i++) {
            styleDistance[i]=maskBytes[i]==0 ? -1 : 0;
            if(maskBytes[i]!=0) styleQueue[tail++]=i;
        }
        while(head<tail) {
            int source=styleQueue[head++];
            if(styleDistance[source]>=8) continue;
            int x=source%width, y=source/width;
            if(x>0) Spread(source,source-1);
            if(x+1<width) Spread(source,source+1);
            if(y>0) Spread(source,source-width);
            if(y+1<height) Spread(source,source+width);
        }
        void Spread(int source,int target) {
            if(styleDistance[target]>=0) return;
            stylePixels[target]=stylePixels[source]; styleDistance[target]=styleDistance[source]+1;
            styleQueue[tail++]=target;
        }
    }
    private static RenderTexture Target(int w,int h,RenderTextureFormat format)
    {
        var target=new RenderTexture(w,h,0,format,RenderTextureReadWrite.Linear) { filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.HideAndDontSave };
        target.Create(); return target;
    }
    private static float[] MakeGlowWeights()
    {
        float total=0; for(int k=1;k<=6;k++) total+=Mathf.Pow(k,2.65f);
        var weights=new float[6]; for(int i=0;i<6;i++) weights[i]=Mathf.Pow(6-i,2.65f)/total;
        return weights;
    }
    private void ReleaseMasks()
    {
        foreach(var target in new[]{compose,ping,pong}) if(target!=null) { target.Release(); Retire(target); }
        compose=null; ping=null; pong=null;
        if(sourceMask!=null) Retire(sourceMask); sourceMask=null;
        if(sourceStyles!=null) Retire(sourceStyles); sourceStyles=null;
    }
    public void Dispose() { ReleaseMasks(); if(material!=null) Retire(material); }
    private static void Retire(UnityEngine.Object value)
    {
        if(Application.isPlaying) UnityEngine.Object.Destroy(value); else UnityEngine.Object.DestroyImmediate(value);
    }
}
