using System;
using MajdataPlay.IO;
using MajdataPlay.Scenes.Game;
using MajdataPlay.Scenes.Game.Utils;
using UnityEngine;

namespace MajdataPlay.Alpha
{
    // Physical input stays untouched; only the gameplay snapshot uses chart-area indices.
    internal static class AlphaJudgementTransform
    {
        static readonly Vector2[] physical = new Vector2[33];
        static readonly AreaPair[] sensors = new AreaPair[33], buttons = new AreaPair[8];
        static readonly AreaPair[] enteredSensors = new AreaPair[33], enteredButtons = new AreaPair[8];
        static uint changedButtons;
        static ulong changedSensors;
        static bool active;
        static bool remapFrame;

        readonly struct AreaPair
        {
            internal readonly int Primary, Secondary;

            internal AreaPair(int primary, int secondary = -1) => (Primary, Secondary) = (primary, secondary);

            internal AreaPair EnteredFrom(AreaPair previous) => new(
                previous.Contains(Primary) ? -1 : Primary,
                previous.Contains(Secondary) ? -1 : Secondary);

            bool Contains(int index) => index == Primary || index == Secondary;

            internal SwitchStatus Read(ReadOnlySpan<SwitchStatus> states) =>
                (Primary >= 0 ? states[Primary] : SwitchStatus.Off) |
                (Secondary >= 0 ? states[Secondary] : SwitchStatus.Off);

            // Either area can supply a hit. Two reports for the same frame do not add extra hits.
            internal int Clicks(ReadOnlySpan<int> counts) => Secondary < 0
                ? counts[Primary] : Math.Max(counts[Primary], counts[Secondary]);
        }

        internal static bool DidButtonMove(int index) => (changedButtons & (1u << index)) != 0;
        internal static bool DidSensorMove(int index) => (changedSensors & (1UL << index)) != 0;

        internal static void Update()
        {
            var previousActive = active;
            active = false;
            remapFrame = false;
            changedButtons = 0;
            changedSensors = 0;
            var clock = Majdata<INoteController>.Instance;
            if (!MajEnv.UserSettings.Game.FilterJudgement || clock == null || !clock.IsStart) return;
            var timeline = AlphaSimaiParser.Current;
            var time = clock.ThisFrameSec;
            var angle = timeline.ScreenEffect("Rotate", time, out _);
            timeline.ScreenEffect("Flip", time, out var flip);
            timeline.ScreenMove(time, out var x, out var y);
            if (Mathf.Abs(angle) < .0001f && flip == null && x == 0 && y == 0)
            {
                // Returning from a filter to the normal layout is also a change of input source.
                if (previousActive)
                {
                    RestoreIdentity(buttons, enteredButtons);
                    RestoreIdentity(sensors, enteredSensors);
                    remapFrame = true;
                }
                return;
            }
            var camera = SceneSwitcher.MainCamera;
            if (!camera) return;
            Build(camera, AlphaScreenRenderFeature.FieldRect(camera), angle,
                flip != null, flip?.flipNotesOnly == true, flip?.paramA ?? 0, new Vector2(x, y), previousActive);
        }

        internal static void Build(Camera source, Vector4 field, float angle,
            bool flipped, bool notesOnly, float axisDegrees, Vector2 movement, bool previousActive = false)
        {
            var rotation = Quaternion.Euler(0, 0, angle);
            var radians = axisDegrees * Mathf.Deg2Rad;
            var axis = new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
            var center = new Vector2((field.x + field.z) * .5f, (field.y + field.w) * .5f);
            var offset = Vector2.Scale(movement, new Vector2(field.z - field.x, field.w - field.y));
            var allowOverlap = Mathf.Abs(angle) >= .0001f || movement.x != 0 || movement.y != 0;
            for (var i = 0; i < 33; i++)
                physical[i] = source.WorldToViewportPoint(NoteHelper.GetTouchAreaPosition((SensorArea)i));
            for (var i = 0; i < 33; i++)
            {
                Vector2 point = rotation * NoteHelper.GetTouchAreaPosition((SensorArea)i);
                if (flipped && notesOnly) point = Reflect(point, axis);
                Vector2 screen = source.WorldToViewportPoint(point);
                screen += offset;
                // Full-image FLIP is after MOVE in the shader's forward transform.
                if (flipped && !notesOnly)
                {
                    var delta = screen - center;
                    delta.x *= source.aspect;
                    delta = Reflect(delta, axis);
                    delta.x /= source.aspect;
                    screen = center + delta;
                }
                var sensor = Nearest(screen, 33, source.aspect, allowOverlap);
                enteredSensors[i] = sensor.EnteredFrom(previousActive ? sensors[i] : new AreaPair(i));
                sensors[i] = sensor;
                if (i >= 8) continue;
                var button = Nearest(screen, 8, source.aspect, allowOverlap);
                enteredButtons[i] = button.EnteredFrom(previousActive ? buttons[i] : new AreaPair(i));
                buttons[i] = button;
            }
            active = remapFrame = true;
        }

        static void RestoreIdentity(AreaPair[] mapping, AreaPair[] entered)
        {
            for (var i = 0; i < mapping.Length; i++)
            {
                var identity = new AreaPair(i);
                entered[i] = identity.EnteredFrom(mapping[i]);
                mapping[i] = identity;
            }
        }

        static Vector2 Reflect(Vector2 point, Vector2 axis) => 2 * Vector2.Dot(point, axis) * axis - point;
        static AreaPair Nearest(Vector2 point, int count, float aspect, bool allowOverlap)
        {
            var best = 0;
            var second = 0;
            var distance = float.MaxValue;
            var secondDistance = float.MaxValue;
            for (var i = 0; i < count; i++)
            {
                var delta = point - physical[i];
                delta.x *= aspect;
                var candidate = delta.sqrMagnitude;
                if (candidate < distance)
                {
                    second = best;
                    secondDistance = distance;
                    best = i;
                    distance = candidate;
                }
                else if (candidate < secondDistance)
                {
                    second = i;
                    secondDistance = candidate;
                }
            }
            if (!allowOverlap) return new AreaPair(best);
            var separation = physical[best] - physical[second];
            separation.x *= aspect;
            // The difference of squared distances gives the projection on the line between the zone centres.
            return secondDistance - distance > .400001f * separation.sqrMagnitude
                ? new AreaPair(best) : new AreaPair(best, second);
        }

        internal static void RemapButtons(Span<SwitchStatus> states) =>
            changedButtons = (uint)RemapStates(states.Slice(0, 8), buttons, enteredButtons);

        internal static void RemapSensors(Span<SwitchStatus> states) =>
            changedSensors = RemapStates(states, sensors, enteredSensors);

        static ulong RemapStates(Span<SwitchStatus> states, AreaPair[] mapping, AreaPair[] entered)
        {
            if (!remapFrame) return 0;
            Span<SwitchStatus> raw = stackalloc SwitchStatus[states.Length];
            states.CopyTo(raw);
            ulong movedOntoPress = 0;
            for (var i = 0; i < mapping.Length; i++)
            {
                states[i] = mapping[i].Read(raw);
                if (entered[i].Read(raw) == SwitchStatus.On) movedOntoPress |= 1UL << i;
            }
            return movedOntoPress;
        }

        internal static void RemapClicks(Span<int> buttonCounts, Span<int> sensorCounts)
        {
            if (!active) return;
            Span<int> raw = stackalloc int[33];
            buttonCounts.Slice(0, 8).CopyTo(raw);
            for (var i = 0; i < 8; i++) buttonCounts[i] = buttons[i].Clicks(raw);
            sensorCounts.CopyTo(raw);
            for (var i = 0; i < 33; i++) sensorCounts[i] = sensors[i].Clicks(raw);
        }
    }
}
