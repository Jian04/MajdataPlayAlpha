using System.Collections.Generic;
using MajdataPlay.Scenes.Game;
using UnityEngine;

namespace MajdataPlay.Alpha
{
    // PV rotation is independent of the note-only ROTATE transform.
    // MOVE still counteracts the whole-field postprocess when PV is excluded.
    [DefaultExecutionOrder(900)]
    internal sealed class AlphaPvRotation : MonoBehaviour
    {
        readonly Dictionary<Transform, (Quaternion Rotation, Vector3 Position)> poses = new();
        bool _moving;
        internal void Register(Transform target)
        {
            if (!target || poses.ContainsKey(target)) return;
            foreach (var pose in poses)
                if (pose.Key && target.IsChildOf(pose.Key)) return;
            var descendants=new List<Transform>();
            foreach(var pose in poses)
                if(pose.Key && pose.Key.IsChildOf(target)) descendants.Add(pose.Key);
            foreach (var child in descendants)
            {
                child.localRotation = poses[child].Rotation;
                child.localPosition = poses[child].Position;
                poses.Remove(child);
            }
            poses.Add(target, (target.localRotation, target.localPosition));
        }
        void LateUpdate()
        {
            var clock=Majdata<INoteController>.Instance;
            var timeline=AlphaSimaiParser.Current;
            if (clock == null || timeline == null || !clock.IsStart) { Apply(0); ApplyMovement(Vector2.zero); return; }
            var time=clock.ThisFrameSec;
            Apply(timeline.RotationForPV(time));
            timeline.ScreenMove(time, out var x, out var y);
            timeline.MovementForPV(time, out var pvX, out var pvY);
            ApplyMovement(new Vector2(pvX - x, pvY - y));
        }
        internal void Apply(float counterDegrees)
        {
            var rotation=Quaternion.Euler(0,0,counterDegrees);
            foreach (var pose in poses)
                if (pose.Key) pose.Key.localRotation=pose.Value.Rotation*rotation;
        }
        void ApplyMovement(Vector2 offset)
        {
            if (offset == Vector2.zero)
            {
                if (!_moving) return;
                foreach (var pose in poses)
                    if (pose.Key) pose.Key.localPosition = pose.Value.Position;
                _moving = false;
                return;
            }
            var camera = Camera.main;
            if (!camera) return;
            var field = AlphaScreenRenderFeature.FieldRect(camera);
            var viewportDelta = new Vector3(offset.x * (field.z - field.x), offset.y * (field.w - field.y));
            foreach (var pose in poses)
            {
                var target = pose.Key;
                if (!target) continue;
                var parent = target.parent;
                var position = parent ? parent.TransformPoint(pose.Value.Position) : pose.Value.Position;
                target.position = camera.ViewportToWorldPoint(camera.WorldToViewportPoint(position) + viewportDelta);
            }
            _moving = true;
        }
        void OnDisable()
        {
            Apply(0);
            ApplyMovement(Vector2.zero);
        }
    }
}
