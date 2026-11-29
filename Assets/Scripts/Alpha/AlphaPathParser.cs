using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MajSimai;
using MajdataCore;

namespace MajdataPlay.Alpha
{
    internal static class AlphaPathParser
    {
        static readonly char[] ExtensionMarkers = { 'd', '~', 'P', 'Q', 'r', 'A', 'B', 'C', 'D', 'E', 'f' };

        internal static bool TryRead(string text, out NoteExpressionData expression)
        {
            if (!NoteExpressionParser.TryParse(text, out expression, out _) || expression.kind != NoteExpressionKind.Slide) return false;
            // Native SlideCode keeps its own geometry and judgment table.
            if (expression.path.segments.Any(s => s.shape == "SC"))
                return expression.path.segments.Count > 1 || expression.position.IsTouch || expression.position.isDZone ||
                    expression.path.segments[^1].end.IsTouch || expression.path.segments[^1].end.isDZone;
            return expression.isTouchPath || expression.path.head.isDZone ||
                expression.path.segments.Any(s => s.shape is "rp" or "rq" or "P" or "Q" || s.end.isDZone || s.start.isDZone || s.hasMiddle && s.middle.isDZone);
        }
        internal static SimaiNote Parse(double time, double bpm, string text)
        {
            if (!TryRead(text, out var expression)) return null;
            return ParsePath(time, bpm, text, expression);
        }

        static SimaiNote ParsePath(double time, double bpm, string text, NoteExpressionData expression)
        {
            // MajSimai resolves the waits and durations independently of geometry.
            var dummy = "1?" + string.Concat(expression.path.segments.Select(segment => "-5" + segment.duration));
            var note = ParseNative(time, bpm, dummy).FirstOrDefault(candidate => candidate.Type == SimaiNoteType.Slide);
            if (note == null) return null;
            note.RawContent = text;
            note.StartPosition = expression.position.area == 'C' ? 8 : expression.position.position;
            note.TouchArea = expression.position.IsTouch ? expression.position.area : ' ';
            note.IsMine = expression.modifiers.HasSlide(NoteModifierFlags.Mine);
            note.IsBreak = expression.modifiers.HasSlide(NoteModifierFlags.Break);
            return note;
        }

        internal static void RestoreExtensions(SimaiTimingPoint timing)
        {
            if (timing.RawContent.IndexOfAny(ExtensionMarkers) < 0) return;
            var groups = NoteSlotParser.SplitTopLevel(timing.RawContent);
            Dictionary<int, SimaiNote[]> extensions = null;
            for (var index = 0; index < groups.Count; index++)
            {
                var replacement = ParseExtendedGroup(timing.Timing, timing.Bpm, groups[index]);
                if (replacement != null) (extensions ??= new())[index] = replacement;
            }
            if (extensions == null) return;

            var notes = new List<SimaiNote>(timing.Notes.Length);
            for (var index = 0; index < groups.Count; index++)
                notes.AddRange(extensions.TryGetValue(index, out var result) ? result : ParseNative(timing.Timing, timing.Bpm, groups[index]));

            var slideCount = notes.Count(note => note.Type == SimaiNoteType.Slide);
            var headCount = notes.Count - slideCount;
            foreach (var note in notes)
            {
                note.IsEach = note.Type == SimaiNoteType.Slide ? slideCount > 1 : headCount > 1;
                if (note.IsStar && note.RelatedNotes.Length > 0)
                {
                    note.IsStarDouble = notes.Count(track => track.Type == SimaiNoteType.Slide && !track.IsMine &&
                        track.StartPosition == note.StartPosition && track.TouchArea == note.TouchArea) > 1;
                }
            }
            timing.Notes = notes.ToArray();
        }

        static SimaiNote[] ParseExtendedGroup(double time, double bpm, string group)
        {
            if (!NoteSlotParser.TrySplit(group, out var parts, out _) || parts.Count == 0) return null;
            if (parts.Count == 1 && !TryRead(group, out _) && AlphaNoteDecoration.Read(group) is { kind: not NoteExpressionKind.Slide })
            {
                var decorated = AlphaNoteDecoration.Parse(time, bpm, group);
                return decorated == null ? null : new[] { decorated };
            }
            if (!parts.Any(part => TryRead(part.text, out _) || AlphaNoteDecoration.Read(part.text) != null)) return null;

            var tracks = new SimaiNote[parts.Count];
            SimaiNote head = null;
            for (var index = 0; index < parts.Count; index++)
            {
                var raw = parts[index].text;
                if (!NoteExpressionParser.TryParse(raw, out var expression, out _) || expression.kind != NoteExpressionKind.Slide) return null;
                var track = ParsePath(time, bpm, raw, expression);
                if (track == null) return null;
                tracks[index] = track;
                if (index != 0 || expression.modifiers.HasAny(NoteModifierFlags.NoHead)) continue;
                var position = expression.position;
                var headText = position.ToExpression();
                if (position.HasSkin) headText += $"~[{position.skin}]";
                head = new SimaiNote
                {
                    Type = SimaiNoteType.Tap, StartPosition = track.StartPosition, TouchArea = track.TouchArea,
                    RawContent = headText, IsStar = true, RelatedNotes = tracks,
                    IsBreak = expression.modifiers.HasHead(NoteModifierFlags.Break),
                    IsMine = expression.modifiers.HasHead(NoteModifierFlags.Mine),
                    IsEx = expression.modifiers.HasHead(NoteModifierFlags.Ex),
                    IsHanabi = expression.modifiers.HasHead(NoteModifierFlags.Firework)
                };
            }
            if (head == null) return tracks;
            var result = new SimaiNote[tracks.Length + 1];
            result[0] = head;
            Array.Copy(tracks, 0, result, 1, tracks.Length);
            return result;
        }

        internal static SimaiNote[] ParseNative(double time, double bpm, string text)
        {
            var chart = SimaiParser.ParseChart($"({bpm.ToString(CultureInfo.InvariantCulture)}){{4}}{text},");
            if (chart.NoteTimings.Length == 0) return Array.Empty<SimaiNote>();
            var notes = chart.NoteTimings[0].Notes;
            foreach (var note in notes)
                if (note.Type == SimaiNoteType.Slide) note.SlideStartTime += time;
            return notes;
        }
    }
}
