using System;
using System.Collections.Generic;
using MajSimai;
using MajdataCore;
using MajdataPlay.Scenes.Game;
using UnityEngine;
using UnityEngine.Rendering;

namespace MajdataPlay.Alpha
{
    // A display object, not a NoteDrop: no input, judgment queue, count or sound.
    [DefaultExecutionOrder(500)]
    internal sealed class AlphaTrajectoryCarrier : MonoBehaviour
    {
        readonly List<Vector3> _path = new();
        readonly List<float> _distances = new();
        SpriteRenderer _sprite, _line, _ex, _holdTail;
        SpriteRenderer[] _petals;
        SpriteRenderer _touchPoint, _touchHoldRing;
        SpriteMask _touchHoldMask;
        static readonly int[] TouchPetalIndices = { 3, 2, 1, 4 };
        float _start, _duration, _total;
        AlphaVisualTimeline _timeline;
        string _type;
        bool _each, _break, _mine, _rotatingStar;
        float _starRotation, _holdLength, _baseScale = 1;
        bool _movingBackward;
        MaterialPropertyBlock _properties, _lineProperties;
        internal float DisplayEnd => _start + _duration;

        internal void Configure(SimaiNote note, SimaiTimingPoint timing, Sprite model = null, Sprite guide = null,
            GameObject touchPrefab = null, GameObject touchHoldPrefab = null)
        {
            timing = AlphaSimaiParser.ForNoteTiming(note, timing);
            _timeline = AlphaSimaiParser.ForNote(note);
            var expression = AlphaNoteDecoration.Read(note.RawContent);
            if (expression?.trajectory == null || !AlphaTrajectoryPathGeometry.TryBuild(new AlphaRouteSource(), expression.trajectory.segments, _path))
                throw new FormatException("继承轨迹无法绘制");
            _start = (float)timing.Timing;
            _duration = Math.Max(.01f, (float)note.SlideTime);
            _distances.Add(0);
            for (var i = 1; i < _path.Count; i++) { _total += Vector3.Distance(_path[i - 1], _path[i]); _distances.Add(_total); }
            _type = expression.modifiers.HasHead(NoteModifierFlags.ForceStar) ? "star" : note.Type switch { SimaiNoteType.Hold => "hold", SimaiNoteType.Touch => "touch", SimaiNoteType.TouchHold => "touchhold", _ => "tap" };
            _rotatingStar = _type == "star" && expression.modifiers.HasHead(NoteModifierFlags.FakeRotate);
            var display = MajEnv.UserSettings.Display;
            _baseScale = _type switch
            {
                "hold" => display.HoldScale,
                "touch" => display.TouchScale * touchPrefab.transform.localScale.x,
                "touchhold" => display.TouchScale * touchHoldPrefab.transform.localScale.x,
                _ => display.TapScale
            };
            _each = AlphaSimaiParser.StateEach(note) ?? timing.Notes.Length > 1; _break = note.IsBreak; _mine = note.IsMine;
            _sprite = gameObject.AddComponent<SpriteRenderer>();
            _sprite.sortingLayerName = _type is "touch" or "touchhold" ? "Touch" : "Tap"; _sprite.sortingOrder = 1000;
            if (model) _sprite.sprite = model;
            else if (_type == "star") { var skin = MajInstances.SkinManager.GetStarSkin(); _sprite.sprite = _mine ? skin.Mine : _break ? skin.Break : _each ? skin.Each : skin.Normal; }
            else if (_type == "hold") { var skin = MajInstances.SkinManager.GetHoldSkin(); _sprite.sprite = _mine ? skin.Mine : _break ? skin.Break : _each ? skin.Each : skin.Normal; }
            else if (_type == "touch") { var skin = MajInstances.SkinManager.GetTouchSkin(); _sprite.sprite = _mine ? skin.Mine : _break ? skin.Break : _each ? skin.Each : skin.Normal; }
            else if (_type == "touchhold") { var skin = MajInstances.SkinManager.GetTouchHoldSkin(); _sprite.sprite = (_mine ? skin.Fans_Mine : _break ? skin.Fans_Break : skin.Fans)[0]; }
            else { var skin = MajInstances.SkinManager.GetTapSkin(); _sprite.sprite = _mine ? skin.Mine : _break ? skin.Break : _each ? skin.Each : skin.Normal; }

            if (expression.position.HasSkin)
            {
                var inherited = NoteSkinLibrary.TryCreateSprite(expression.position.skin, _sprite.sprite,
                    out var reason, NoteSkinLibrary.ViewHeadWidth(_type));
                if (inherited) _sprite.sprite = inherited;
                else Debug.LogWarning("继承图片已跳过：" + reason);
            }
            var loader = Majdata<NoteLoader>.Instance;
            var template = _type == "hold" ? loader.holdPrefab : _type == "star" ? loader.starPrefab : loader.tapPrefab;
            if (_type == "hold")
            {
                var speed = loader.NoteSpeed * _timeline.HSpeed("hold", _start, timing.HSpeed, _each, _break, _mine);
                _holdLength = (float)Math.Abs((_timeline.ScrollAt(_start + note.HoldTime, "hold", _each, _break, _mine)
                    - _timeline.ScrollAt(_start, "hold", _each, _break, _mine)) * speed);
                _sprite.drawMode = template.GetComponent<SpriteRenderer>().drawMode;
                _sprite.size = new Vector2(1.22f, 1.4f + _holdLength);
                if (_holdLength > .001f)
                {
                    _holdTail = Instantiate(template.transform.GetChild(1).GetComponent<SpriteRenderer>(), transform, false);
                    _holdTail.sprite = MajInstances.SkinManager.GetHoldSkin().Ends[_break ? 2 : _each ? 1 : 0];
                    _holdTail.transform.localPosition = new Vector3(0, .6825f - _sprite.size.y * .5f);
                    _holdTail.sortingLayerID = _sprite.sortingLayerID;
                    _holdTail.sortingOrder = _sprite.sortingOrder + 1;
                    _holdTail.forceRenderingOff = true;
                }
            }
            if (note.IsEx && _type is "tap" or "star" or "hold")
            {
                _ex = Instantiate(template.transform.GetChild(0).GetComponent<SpriteRenderer>(), transform, false);
                var index = _break ? 2 : _each ? 1 : 0;
                if (_type == "hold") { var skin = MajInstances.SkinManager.GetHoldSkin(); _ex.sprite = skin.Ex; _ex.color = skin.ExEffects[index]; }
                else if (_type == "star") { var skin = MajInstances.SkinManager.GetStarSkin(); _ex.sprite = skin.Ex; _ex.color = skin.ExEffects[index]; }
                else { var skin = MajInstances.SkinManager.GetTapSkin(); _ex.sprite = skin.Ex; _ex.color = skin.ExEffects[index]; }
                _ex.sortingLayerID = _sprite.sortingLayerID;
                _ex.sortingOrder = _sprite.sortingOrder - 1;
                _ex.forceRenderingOff = true;
                if (_type == "hold") { _ex.drawMode = _sprite.drawMode; _ex.size = _sprite.size; }
            }
            if (_type is not ("touch" or "touchhold"))
            {
                var lineObject = new GameObject("InheritedNoteGuide"); lineObject.transform.SetParent(transform.parent, false);
                _line = lineObject.AddComponent<SpriteRenderer>();
                _line.sprite = guide ? guide : MajInstances.SkinManager.GetTapSkin().GuideLines[_break ? 2 : _each ? 1 : 0];
                _line.sortingLayerName = "TapLines"; _line.sortingOrder = -1000;
                _line.forceRenderingOff = true;
            }
            else
            {
                var isHold = _type == "touchhold";
                ConfigureTouch((isHold ? touchHoldPrefab : touchPrefab).transform, expression.position.skin, isHold);
            }
            _sprite.forceRenderingOff = true;
            var activation = transform.parent.GetComponent<AlphaTrajectoryActivation>()
                ?? transform.parent.gameObject.AddComponent<AlphaTrajectoryActivation>();
            activation.Add(gameObject, _start);
        }
        void OnEnable() { if (_line) _line.gameObject.SetActive(true); }
        void OnDisable() { if (_line) _line.gameObject.SetActive(false); }
        void ConfigureTouch(Transform prefab, string skinPath, bool isHold)
        {
            var touch = MajInstances.SkinManager.GetTouchSkin();
            var hold = MajInstances.SkinManager.GetTouchHoldSkin();
            var fans = !isHold ? null : _mine ? (_break ? hold.Fans_Break_Mine : hold.Fans_Mine)
                : _break ? hold.Fans_Break : hold.Fans;
            var group = gameObject.AddComponent<SortingGroup>();
            group.sortingLayerID = _sprite.sortingLayerID;
            group.sortingOrder = _sprite.sortingOrder;
            _petals = new SpriteRenderer[4];
            for (var i = 0; i < _petals.Length; i++)
            {
                var source = prefab.GetChild(isHold ? 5 - i : TouchPetalIndices[i]);
                var petal = Instantiate(source.GetComponent<SpriteRenderer>(), transform, false);
                petal.sprite = isHold ? fans[i] : _sprite.sprite;
                if (isHold && !string.IsNullOrEmpty(skinPath))
                {
                    var inherited = NoteSkinLibrary.TryCreateSprite(skinPath, petal.sprite, out _, 0f);
                    if (inherited) petal.sprite = inherited;
                }
                petal.sortingLayerID = group.sortingLayerID;
                petal.sortingOrder = i;
                petal.color = UnityEngine.Color.white;
                petal.forceRenderingOff = true;
                _petals[i] = petal;
            }
            _touchPoint = Instantiate(prefab.GetChild(isHold ? 6 : 0).GetComponent<SpriteRenderer>(), transform, false);
            _touchPoint.sprite = isHold
                ? (_mine ? (_break ? hold.Point_Break_Mine : hold.Point_Mine) : _break ? hold.Point_Break : _each ? hold.Point_Each : hold.Point)
                : (_mine ? (_break ? touch.Point_Break_Mine : touch.Point_Mine) : _break ? touch.Point_Break : _each ? touch.Point_Each : touch.Point_Normal);
            _touchPoint.sortingLayerID = group.sortingLayerID;
            _touchPoint.sortingOrder = 6;
            _touchPoint.color = UnityEngine.Color.white;
            _touchPoint.forceRenderingOff = true;
            if (!isHold) return;

            _touchHoldRing = Instantiate(prefab.GetChild(1).GetComponent<SpriteRenderer>(), transform, false);
            _touchHoldRing.sprite = _mine ? (_break ? hold.Boader_Break_Mine : hold.Boader_Mine)
                : _break ? hold.Boader_Break : hold.Boader;
            _touchHoldRing.sortingLayerID = group.sortingLayerID;
            _touchHoldRing.sortingOrder = 5;
            _touchHoldRing.color = UnityEngine.Color.white;
            _touchHoldRing.forceRenderingOff = true;
            _touchHoldMask = Instantiate(prefab.GetChild(0).GetComponent<SpriteMask>(), transform, false);
            _touchHoldMask.frontSortingLayerID = _touchHoldMask.backSortingLayerID = group.sortingLayerID;
            _touchHoldMask.frontSortingOrder = 5;
            _touchHoldMask.backSortingOrder = 4;
            _touchHoldMask.enabled = false;
        }
        internal Vector3 Evaluate(float progress)
            => Evaluate(progress, out _);
        Vector3 Evaluate(float progress, out Vector3 tangent)
        {
            var target = Mathf.Clamp01(progress) * _total;
            var upper = _distances.BinarySearch(target);
            upper = Mathf.Clamp(upper < 0 ? ~upper : upper + (_movingBackward ? 0 : 1), 1, _path.Count - 1);
            var lower = upper - 1; var span = _distances[upper] - _distances[lower];
            tangent = (_path[upper] - _path[lower]).normalized;
            if (_movingBackward) tangent = -tangent;
            return Vector3.Lerp(_path[lower], _path[upper], span <= .0001f ? 0 : (target - _distances[lower]) / span);
        }
        void LateUpdate()
        {
            var clock = Majdata<INoteController>.Instance;
            if (clock == null || _sprite == null) return;
            var now = clock.ThisFrameSec;
            var elapsed = now - _start;
            var visible = clock.IsStart && elapsed >= 0 && elapsed <= _duration;
            _sprite.forceRenderingOff = !visible || _petals != null;
            if (_ex) _ex.forceRenderingOff = !visible;
            if (_holdTail) _holdTail.forceRenderingOff = !visible;
            if (_line) _line.forceRenderingOff = !visible;
            if (_petals != null)
            {
                foreach (var petal in _petals) petal.forceRenderingOff = !visible;
                _touchPoint.forceRenderingOff = !visible;
                if (_touchHoldMask)
                {
                    _touchHoldMask.enabled = visible && elapsed > 0;
                    _touchHoldMask.alphaCutoff = .91f * Mathf.Clamp01(elapsed / _duration);
                    _touchHoldRing.forceRenderingOff = !_touchHoldMask.enabled;
                }
            }
            if (clock.IsStart && elapsed > _duration)
            {
                Destroy(gameObject); return;
            }
            if (!visible) return;
            var timeline = _timeline;
            var progress = timeline.SlideProgress(now, _start, _duration);
            _movingBackward = timeline.SlideMultiplier(now) < 0;
            if (_rotatingStar && clock.IsStart) _starRotation += 400f * Time.deltaTime;
            transform.localScale = Vector3.one * _baseScale;
            var size = timeline.Size(_type, _start, now, _each, _break, _mine);
            transform.localScale = Vector3.Scale(transform.localScale, new Vector3(size.X, size.Y, 1));
            SetPose(progress);
            var rotation = Quaternion.Euler(0, 0, timeline.Angle(_type, _start, now, _each, _break, _mine));
            if (_type == "hold")
            {
                var pivot = Evaluate(progress);
                transform.localPosition = pivot + rotation * (transform.localPosition - pivot);
            }
            transform.localRotation = rotation * transform.localRotation;
            var color = timeline.Color(_type, _start, now, _each, _break, _mine, out var tintStrength);
            var alpha = timeline.Alpha(_type, _start, now, _each, _break, _mine);
            if (_petals == null)
            {
                AlphaNoteMaterial.Apply(_sprite, ref _properties, color, alpha, mine: _mine, tintStrength: tintStrength);
                if (_ex) AlphaNoteMaterial.Apply(_ex, ref _properties, color, alpha, mine: _mine, tintStrength: tintStrength);
                if (_holdTail) AlphaNoteMaterial.Apply(_holdTail, ref _properties, color, alpha, mine: _mine, tintStrength: tintStrength, mineGuide: _mine);
            }
            else
            {
                foreach (var petal in _petals) AlphaNoteMaterial.Apply(petal, ref _properties, color, alpha, mine: _mine, tintStrength: tintStrength);
                AlphaNoteMaterial.Apply(_touchPoint, ref _properties, color, alpha, mine: _mine, tintStrength: tintStrength);
                if (_touchHoldRing) AlphaNoteMaterial.Apply(_touchHoldRing, ref _properties, color, alpha, mine: _mine, tintStrength: tintStrength);
            }
            if (!_line) return;
            AlphaNoteMaterial.Apply(_line, ref _lineProperties, color,
                timeline.Alpha("tapline", _start, now, _each, _break, _mine, _type), mine: _mine, tintStrength: tintStrength, mineGuide: _mine);
            var head = Evaluate(progress);
            var radius = head.magnitude;
            _line.transform.localScale = Vector3.one * (radius / 4.8f);
            _line.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(head.y, head.x) * Mathf.Rad2Deg - 90);
        }
        internal void SetPose(float progress)
        {
            var head = Evaluate(progress, out var tangent);
            transform.localPosition = head;
            if (_type == "hold")
            {
                transform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(tangent.y, tangent.x) * Mathf.Rad2Deg - 90);
                transform.localPosition = head - tangent * (_holdLength * transform.localScale.y * .5f);
            }
            else if (_type == "star") transform.localRotation = Quaternion.Euler(0, 0,
                Mathf.Atan2(_path[0].y, _path[0].x) * Mathf.Rad2Deg - 90 + _starRotation);
            else transform.localRotation = Quaternion.identity;
            if (_petals == null) return;
            var isHold = _type == "touchhold";
            var distance = isHold ? 0f : Mathf.Clamp(-Mathf.Exp(3.2f * (Mathf.Clamp01(progress) - 1f) - .85f) + .42f, 0f, .4f);
            for (var i = 0; i < _petals.Length; i++)
            {
                var angle = (isHold ? Mathf.PI / 4 : 0) + i * Mathf.PI / 2;
                _petals[i].transform.localPosition = new Vector3(Mathf.Sin(angle), Mathf.Cos(angle)) * (.226f + distance);
            }
        }
        void OnDestroy()
        {
            AlphaNoteMaterial.Release(_sprite); AlphaNoteMaterial.Release(_line);
            AlphaNoteMaterial.Release(_ex); AlphaNoteMaterial.Release(_holdTail);
            if (_petals != null)
            {
                foreach (var petal in _petals) AlphaNoteMaterial.Release(petal);
                AlphaNoteMaterial.Release(_touchPoint);
                AlphaNoteMaterial.Release(_touchHoldRing);
            }
            if (_line) Destroy(_line.gameObject);
        }
    }
}
