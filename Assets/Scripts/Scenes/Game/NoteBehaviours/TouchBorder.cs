using MajdataPlay.Alpha;
using MajdataPlay.Scenes.Game.Utils;
using MajdataPlay.IO;
using MajdataPlay.Utils;
using System.Collections.Generic;
using UnityEngine;

#nullable enable
namespace MajdataPlay.Scenes.Game.Notes.Behaviours
{
    public class TouchBorder : MonoBehaviour
    {
        public SensorArea AreaPosition { get; set; } = SensorArea.C;

        readonly List<NoteDrop> queue = new(64);

        GameObject _two = null!, _three = null!;
        SpriteRenderer _twoRenderer = null!, _threeRenderer = null!;
        Sprite[] _normal = new Sprite[2];
        Sprite[] _each = new Sprite[2];
        Sprite[] _break = new Sprite[2];
        MaterialPropertyBlock _properties;

        readonly float USERSETTING_TOUCH_SCALE = MajEnv.UserSettings?.Display.TouchScale ?? 1;
        void Start()
        {
            var index = AreaPosition.GetIndex();
            var area = AreaPosition.GetGroup() switch
            {
                SensorGroup.A => 'A',
                SensorGroup.B => 'B',
                SensorGroup.D => 'D',
                SensorGroup.E => 'E',
                _ => 'C',
            };
            var pos = NoteHelper.GetTouchAreaPosition(index, area);
            NoteHelper.Sorting.SetPosition(transform, pos);
            var scale = transform.localScale;
            transform.localScale = new Vector3(scale.x * USERSETTING_TOUCH_SCALE, scale.y * USERSETTING_TOUCH_SCALE, 1f);
            _two = transform.GetChild(0).gameObject;
            _three = transform.GetChild(1).gameObject;
            _twoRenderer = _two.GetComponent<SpriteRenderer>();
            _threeRenderer = _three.GetComponent<SpriteRenderer>();
            NoteHelper.Sorting.Apply(_twoRenderer, NoteHelper.Sorting.NoteLayer.Touch);
            NoteHelper.Sorting.Apply(_threeRenderer, NoteHelper.Sorting.NoteLayer.Touch);
            var skin = MajInstances.SkinManager.GetTouchSkin();
            skin.Border_Normal.CopyTo(_normal);
            skin.Border_Each.CopyTo(_each);
            skin.Border_Break.CopyTo(_break);

            _twoRenderer.sprite = _normal[0];
            _threeRenderer.sprite = _normal[1];

            _twoRenderer.enabled = false;
            _threeRenderer.enabled = false;

            _two.SetActive(true);
            _three.SetActive(true);
        }
        internal void Add(NoteDrop note)
        {
            queue.Add(note);
            Refresh();
        }
        internal void Remove(NoteDrop note)
        {
            if (queue.Remove(note)) Refresh();
        }
        internal void Clear()
        {
            queue.Clear();
            Refresh();
        }
        void Refresh()
        {
            _twoRenderer.enabled = queue.Count >= 2;
            _threeRenderer.enabled = queue.Count >= 3;
            if (_twoRenderer.enabled) SetSprite(_twoRenderer, queue[1], 0);
            if (_threeRenderer.enabled) SetSprite(_threeRenderer, queue[2], 1);
        }

        void SetSprite(SpriteRenderer renderer, NoteDrop note, int index) =>
            renderer.sprite = (note.IsBreak ? _break : note.IsEach ? _each : _normal)[index];

        void LateUpdate()
        {
            if (_twoRenderer.enabled) queue[1].ApplyTouchBorder(_twoRenderer, ref _properties);
            if (_threeRenderer.enabled) queue[2].ApplyTouchBorder(_threeRenderer, ref _properties);
        }

        void OnDestroy()
        {
            AlphaNoteMaterial.Release(_twoRenderer);
            AlphaNoteMaterial.Release(_threeRenderer);
        }
    }
}
