using System;
using System.Linq;
using MajdataPlay.Rendering;
using MajdataPlay.Scenes.Game;
using UnityEngine;
using UnityEngine.Rendering;

namespace MajdataPlay.Alpha
{
    // Note transforms are scoped to camera rendering; filters process the final image.
    public sealed class AlphaScreenRenderFeature : IDisposable
    {
        static AlphaScreenRenderFeature _instance;
        readonly ScreenPass _pass = new();
        readonly AlphaNoiseRenderPass _noise = new();
        readonly AlphaNoteRenderTransform _notes = new();
        readonly AlphaVignettePass _vignette = new();
        bool _drawFilters, _drawVignette, _drawNoise;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Initialize()
        {
            _instance?.Dispose();
            _instance = new AlphaScreenRenderFeature();
            RenderPipelineManager.beginCameraRendering += _instance.BeforeCamera;
            RenderPipelineManager.endCameraRendering += _instance.AfterCamera;
            MajCameraRenderExtensions.RequiresPostProcessing = _instance.NeedsPostProcessing;
            MajCameraRenderExtensions.PostProcess = _instance.Render;
        }
        static bool IsGameplayCamera(Camera camera) => camera.cameraType == CameraType.Game && camera == Camera.main;

        void BeforeCamera(ScriptableRenderContext context, Camera camera)
        {
            _notes.Restore();
            _drawFilters = _drawVignette = _drawNoise = false;
            if (!IsGameplayCamera(camera)) return;
            var controller = Majdata<INoteController>.Instance;
            if (controller == null || controller is GamePlayManager gameplay && !gameplay.IsStart)
            {
                _noise.Reset();
                _pass.Reset();
                return;
            }
            var timeline = AlphaSimaiParser.Current;
            var time = controller.ThisFrameSec;
            if (timeline.HasNoise) _drawNoise = _noise.Prepare(timeline);
            else _noise.Reset();
            _notes.Apply(timeline, time);
            if (!timeline.HasScreenEffects) { _pass.Reset(); return; }

            var field = FieldRect(camera);
            _drawVignette = _vignette.Prepare(timeline, time, field, new Rect(0, 0, 1, 1));
            if (timeline.NeedsScreenRender(time)) _drawFilters = _pass.Prepare(timeline, time, field);
            else _pass.Reset();
        }
        void AfterCamera(ScriptableRenderContext context, Camera camera) => _notes.Restore();

        bool NeedsPostProcessing(Camera camera) => IsGameplayCamera(camera) && (_drawFilters || _drawVignette || _drawNoise);

        void Render(CommandBuffer commands, Camera camera, RenderTexture target)
        {
            if (_drawNoise) _noise.Render(commands, camera, target);
            if (_drawFilters) _pass.Render(commands, target);
            if (_drawVignette) _vignette.Render(commands, target);
        }
        static RectTransform _playfield;
        static readonly Vector3[] _corners = new Vector3[4];
        internal static RectTransform FindMainDisplay()
        {
            foreach (var canvas in UnityEngine.Object.FindObjectsByType<ScreenPosCanvasLayoutApplier>(FindObjectsSortMode.None))
                if (canvas.transform.Find("Main_Display") is RectTransform main) return main;
            return null;
        }

        internal static Vector4 FieldRect(Camera camera)
        {
            if (!_playfield)
            {
                _playfield = FindMainDisplay();
            }
            if (!_playfield) return new Vector4(0, 0, 1, 1);
            _playfield.GetWorldCorners(_corners);
            var lower = camera.WorldToViewportPoint(_corners[0]);
            var upper = camera.WorldToViewportPoint(_corners[2]);
            return new Vector4(Mathf.Min(lower.x, upper.x), Mathf.Min(lower.y, upper.y), Mathf.Max(lower.x, upper.x), Mathf.Max(lower.y, upper.y));
        }
        public void Dispose()
        {
            RenderPipelineManager.beginCameraRendering -= BeforeCamera;
            RenderPipelineManager.endCameraRendering -= AfterCamera;
            MajCameraRenderExtensions.RequiresPostProcessing = null;
            MajCameraRenderExtensions.PostProcess = null;
            _notes.Restore();
            _vignette?.Dispose();

            _pass?.Dispose();
            _noise?.Dispose();
        }

        sealed class ScreenPass
        {
            Material _material;
            AlphaVisualTimeline _timeline;
            float _time, _lastTime = float.NaN;
            readonly RenderTexture[] _history = new RenderTexture[3];
            bool _keepHistory;
            bool _seed;
            int _frames;
            Vector4 _playfieldRect;
            static readonly int InputId = Shader.PropertyToID("_AlphaScreenInput");
            static readonly string[] Floats = { "_Blur", "_Neon", "_Fade", "_Trail", "_Brightness", "_Saturation", "_Contrast", "_Rainbow", "_EffectTime", "_Flash", "_Vignette", "_VignetteGradient", "_Zoom", "_Glitch", "_TVNoise", "_Hue", "_OffsetX", "_OffsetY", "_Rotate", "_ShatterPhase", "_RipplePhase", "_KaleidoscopeAngle", "_AlphaClipSpace" };
            public bool Prepare(AlphaVisualTimeline timeline, float time, Vector4 playfieldRect)
            {
                if (_timeline != timeline || !float.IsNaN(_lastTime) && (time < _lastTime || time - _lastTime > 0.5f)) Reset();
                _timeline = timeline;
                _time = time;
                _playfieldRect = playfieldRect;
                _keepHistory = timeline.NeedsTrailHistory(time);
                if (!_keepHistory && _history[0] != null) ReleaseHistory();
                if (!_material)
                {
                    var shader = Resources.Load<Shader>("AlphaScreenEffects");
                    if (shader) _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                }
                return _material;
            }
            float Value(string name) => _timeline.ScreenEffect(name, _time, out _);
            void Configure(int width, int height, bool graph)
            {
                _material.SetVector("_PlayfieldRect", _playfieldRect);
                _timeline.ScreenEffect("Flip", _time, out var flip);
                if (flip?.flipNotesOnly == true) flip = null;
                var angle = flip == null ? 0f : (flip.paramA % 180f) * Mathf.Deg2Rad;
                _material.SetVector("_FlipAxis", flip == null ? Vector4.zero :
                    new Vector4(Mathf.Cos(angle), Mathf.Sin(angle), 0f, 0f));
                foreach(var filter in MajdataCore.AlphaExtraFilters.All) {
                    var amount=_timeline.ScreenEffect(filter.Canonical,_time,out var ev);
                    _material.SetFloat(filter.Uniform,filter.Canonical=="Kaleidoscope" ? _timeline.KaleidoscopeVisibility(_time) : amount);
                    if (filter.Canonical == "Shatter")
                    {
                        if (amount > .0001f) _material.EnableKeyword("ALPHA_SHATTER");
                        else _material.DisableKeyword("ALPHA_SHATTER");
                    }
                    if(filter.Canonical=="Kaleidoscope") _material.SetFloat("_KaleidoscopeAngle",amount*Mathf.Deg2Rad);
                    if(filter.Canonical is "Shatter" or "Ripple") _material.SetFloat("_"+filter.Canonical+"Phase",ev==null?0:_time-(float)ev.time);
                }
                _material.SetFloat("_Blur", Value("Gaussian"));
                _material.SetFloat("_Neon", Value("Neon"));
                _material.SetFloat("_Fade", 0);
                _material.SetFloat("_Trail", Mathf.Clamp01(Value("Trail")));
                _material.SetFloat("_Brightness", Value("Brightness"));
                _material.SetFloat("_Saturation", Mathf.Clamp01(Value("Saturation")));
                _material.SetFloat("_Contrast", Value("Contrast"));
                _material.SetFloat("_Rainbow", Mathf.Clamp01(Value("Rainbow")));
                _material.SetFloat("_EffectTime", _time);
                _material.SetFloat("_Flash", Mathf.Clamp(Value("Flash"), -1, 1));
                var vignette = _timeline.ScreenEffect("Vignette", _time, out var vignetteEvent);
                _material.SetFloat("_Vignette", 0);
                _material.SetFloat("_VignetteGradient", vignetteEvent?.gradient == true ? 1f : 0f);
                _material.SetFloat("_Zoom", Value("Zoom"));
                _material.SetFloat("_Glitch", Mathf.Clamp01(Value("Glitch")));
                _material.SetFloat("_TVNoise", Mathf.Clamp01(Value("TVNoise")));
                _material.SetFloat("_Hue", Value("Hue") * Mathf.Deg2Rad);
                // ROTATE is applied to note roots before camera culling.
                _material.SetFloat("_Rotate", 0f);
                var tint = _timeline.ScreenEffect("Tint", _time, out var tintEvent);
                var color = Color.black;
                if (tintEvent != null && !string.IsNullOrEmpty(tintEvent.color)) ColorUtility.TryParseHtmlString("#" + tintEvent.color, out color);
                color.a = Mathf.Clamp01(tint);
                _material.SetColor("_TintColor", color);
                _timeline.ScreenMove(_time, out var x, out var y);
                var shake = _timeline.ScreenEffect("Shake", _time, out var shakeEvent);
                if (shakeEvent != null && Mathf.Abs(shake) > 0.0001f)
                {
                    var phase = _time * (shakeEvent.paramA > 0 ? shakeEvent.paramA : 18);
                    var displacement = (Mathf.PerlinNoise(phase, 0.37f) - 0.5f) * 2 * shake * 0.05f;
                    x += shakeEvent.hasDirection ? Mathf.Cos(shakeEvent.paramB) * displacement : displacement;
                    y += shakeEvent.hasDirection ? Mathf.Sin(shakeEvent.paramB) * displacement : (Mathf.PerlinNoise(0.71f, phase) - 0.5f) * 2 * shake * 0.05f;
                }
                _material.SetFloat("_OffsetX", x);
                _material.SetFloat("_OffsetY", y);
                _material.SetFloat("_AlphaClipSpace", graph ? 1 : 0);
                _material.SetVector("_MainTex_TexelSize", new Vector4(1f / width, 1f / height, width, height));
                for (var i = 0; i < 3; i++) _material.SetTexture(i == 0 ? "_HistoryTex" : "_HistoryTex" + (i + 1), _history[i] != null ? _history[i] : Texture2D.blackTexture);
            }
            void EnsureHistory(RenderTextureDescriptor descriptor)
            {
                if (!_keepHistory) return;
                if (_history[0] != null && _history[0].width == descriptor.width && _history[0].height == descriptor.height) return;
                ReleaseHistory();
                descriptor.depthBufferBits = 0;
                descriptor.msaaSamples = 1;
                descriptor.useMipMap = false;
                descriptor.autoGenerateMips = false;
                for (var i = 0; i < 3; i++)
                {
                    _history[i] = new RenderTexture(descriptor) { name = "AlphaTrail" + i, hideFlags = HideFlags.HideAndDontSave };
                    _history[i].Create();
                }
                _seed = true;
            }
            bool AdvanceHistory() => _keepHistory && _time != _lastTime && ++_frames >= 5;

            Vector2Int GlassSize(int width, int height) => new(
                Mathf.Max(1, Mathf.RoundToInt(width * (_playfieldRect.z - _playfieldRect.x))),
                Mathf.Max(1, Mathf.RoundToInt(height * (_playfieldRect.w - _playfieldRect.y))));

            MaterialPropertyBlock GlassParameters(Vector2Int size)
            {
                var properties = new MaterialPropertyBlock();
                AlphaGlassMesh.SetParameters(properties, _material.GetFloat("_Shatter"),
                    _material.GetFloat("_ShatterPhase"), (float)size.x / size.y);
                return properties;
            }

            public void Render(CommandBuffer cmd, RenderTexture source)
            {
                var descriptor = source.descriptor;
                descriptor.depthBufferBits = 0;
                descriptor.msaaSamples = 1;
                EnsureHistory(descriptor);
                Configure(descriptor.width, descriptor.height, false);
                cmd.GetTemporaryRT(InputId, descriptor, FilterMode.Bilinear);
                cmd.Blit(source, InputId);
                if (_seed)
                {
                    foreach (var history in _history) cmd.Blit(InputId, history);
                    _seed = false;
                }
                var glass = _material.IsKeywordEnabled("ALPHA_SHATTER");
                if (glass)
                {
                    var size = GlassSize(descriptor.width,descriptor.height);
                    cmd.GetTemporaryRT(AlphaGlassMesh.MapId,
                        new RenderTextureDescriptor(size.x,size.y,AlphaGlassMesh.MapFormat,24),FilterMode.Point);
                    cmd.SetRenderTarget(AlphaGlassMesh.MapId);
                    cmd.ClearRenderTarget(true,true,Color.clear);
                    cmd.DrawMesh(AlphaGlassMesh.Geometry,Matrix4x4.identity,AlphaGlassMesh.Material,0,0,GlassParameters(size));
                    cmd.SetGlobalTexture(AlphaGlassMesh.MapId,new RenderTargetIdentifier(AlphaGlassMesh.MapId));
                }
                cmd.Blit(InputId, source, _material, 0);
                if (glass) cmd.ReleaseTemporaryRT(AlphaGlassMesh.MapId);
                if (AdvanceHistory())
                {
                    cmd.Blit(_history[1], _history[2]);
                    cmd.Blit(_history[0], _history[1]);
                    cmd.Blit(InputId, _history[0]);
                    _frames = 0;
                }
                cmd.ReleaseTemporaryRT(InputId);
                _lastTime = _time;
            }

            void ReleaseHistory()
            {
                for (var i = 0; i < 3; i++)
                {
                    if (!_history[i]) continue;
                    _history[i].Release();
                    UnityEngine.Object.Destroy(_history[i]);
                    _history[i] = null;
                }
                _seed = false;
                _frames = 0;
            }
            public void Reset() { ReleaseHistory(); _keepHistory = false; _lastTime = float.NaN; _timeline = null; }
            public void Dispose() { Reset(); UnityEngine.Object.Destroy(_material); _material = null; }
        }
    }
}
