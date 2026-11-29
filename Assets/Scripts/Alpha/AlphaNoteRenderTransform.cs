using MajdataPlay.Scenes.Game;
using MajdataPlay.Scenes.Game.Notes.Controllers;
using UnityEngine;

namespace MajdataPlay.Alpha
{
    // Apply only during camera rendering; input and judgement always see the authored pose.
    internal sealed class AlphaNoteRenderTransform
    {
        readonly Transform[] targets = new Transform[3];
        readonly Vector3[] positions = new Vector3[3], scales = new Vector3[3];
        readonly Quaternion[] rotations = new Quaternion[3];
        NoteLoader loader;
        bool applied;

        internal void Apply(AlphaVisualTimeline timeline, float time)
        {
            Restore();
            var degrees = timeline.ScreenEffect("Rotate", time, out _);
            timeline.ScreenEffect("Flip", time, out var flip);
            var reflected = flip?.flipNotesOnly == true;
            if (Mathf.Abs(degrees) < .0001f && !reflected) return;
            var current = Majdata<NoteLoader>.Instance;
            if (!current) return;
            if (loader != current)
            {
                loader = current;
                targets[0] = current.notes.transform;
                targets[1] = Majdata<NoteEffectPool>.Instance?.transform;
                targets[2] = GameObject.Find("FireworkEffect")?.transform;
            }
            var rotation = Quaternion.Euler(0, 0, degrees);
            var radians = reflected ? flip.paramA * Mathf.Deg2Rad : 0;
            var axis = new Vector3(Mathf.Cos(radians), Mathf.Sin(radians));
            for (var i = 0; i < targets.Length; i++)
            {
                var target = targets[i];
                if (!target) continue;
                // Effects can be children of Notes in custom scenes.
                if (i > 0 && target.IsChildOf(targets[0])) continue;
                positions[i] = target.position;
                rotations[i] = target.rotation;
                scales[i] = target.localScale;
                var position = rotation * new Vector3(positions[i].x, positions[i].y);
                var facing = rotation * rotations[i];
                var scale = scales[i];
                if (reflected)
                {
                    position = 2 * Vector3.Dot(position, axis) * axis - position;
                    facing = Quaternion.Euler(0, 0, flip.paramA * 2) * Quaternion.Inverse(facing);
                    scale.y = -scale.y;
                }
                target.SetPositionAndRotation(new Vector3(position.x, position.y, positions[i].z), facing);
                target.localScale = scale;
            }
            applied = true;
        }

        internal void Restore()
        {
            if (!applied) return;
            for (var i = 0; i < targets.Length; i++)
            {
                var target = targets[i];
                if (!target || i > 0 && target.IsChildOf(targets[0])) continue;
                target.SetPositionAndRotation(positions[i], rotations[i]);
                target.localScale = scales[i];
            }
            applied = false;
        }
    }
}
