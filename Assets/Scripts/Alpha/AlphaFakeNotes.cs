using System.Collections.Generic;
using System.Linq;
using MajSimai;

namespace MajdataPlay.Alpha
{
    // Keep fake state outside the pinned upstream parser and its judgment data.
    internal static class AlphaFakeNotes
    {
        internal static bool IsFake(SimaiNote note, SimaiTimingPoint timing, bool slide = false,
            AlphaVisualTimeline timeline = null)
        {
            if (AlphaNoteDecoration.IsCarrier(note)) return true;
            var chartTimeline = timeline ?? AlphaSimaiParser.Current;
            var ownEach = chartTimeline.NoteContexts.TryGetValue(note, out var context) ? (bool?)context.Each : null;
            timeline = chartTimeline.ForNote(note);
            if (!timeline.HasFake) return false;
            var heads = 0;
            foreach (var other in timing.Notes)
                if (other.Type != SimaiNoteType.Slide && !other.IsMine && !AlphaNoteDecoration.IsCarrier(other)) heads++;
            var type = slide || note.Type == SimaiNoteType.Slide ? "slide" : note.Type switch
            {
                SimaiNoteType.Tap when note.TouchArea != ' ' => "touch",
                SimaiNoteType.Tap => note.IsStar ? "star" : "tap",
                SimaiNoteType.Hold => "hold",
                SimaiNoteType.Touch => "touch",
                SimaiNoteType.TouchHold => "touchhold",
                _ => ""
            };
            return timeline.IsFake(type, timing.Timing, ownEach ?? heads > 1, note.IsBreak, note.IsMine);
        }

        // A statistics-only projection. Visual notes and the original chart are preserved.
        internal static SimaiChart JudgableChart(SimaiChart chart)
        {
            var timeline = AlphaSimaiParser.GetTimeline(chart);
            if (!timeline.HasFake && !chart.NoteTimings.ToArray().Any(t => t.Notes.Any(AlphaNoteDecoration.IsCarrier))) return chart;
            var timings = new List<SimaiTimingPoint>();
            foreach (var timing in chart.NoteTimings)
            {
                var notes = new List<SimaiNote>();
                foreach (var note in timing.Notes)
                {
                    if (!IsFake(note, timing, timeline: timeline)) notes.Add(note);
                }
                timings.Add(new SimaiTimingPoint(timing.Timing, notes.ToArray(), timing.RawContent,
                    timing.RawTextPositionX, timing.RawTextPositionY, timing.Bpm, timing.HSpeed,
                    timing.SVeloc, timing.RawTextPosition, timing.SignatureNumerator, timing.SignatureDenominator));
            }
            return new SimaiChart(chart.Level, chart.Designer, chart.Fumen, timings.ToArray(), chart.CommaTimings);
        }
    }
}
