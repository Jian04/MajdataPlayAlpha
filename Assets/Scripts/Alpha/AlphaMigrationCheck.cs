#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using MajdataPlay.Databases;
using MajdataPlay.Rendering;
using MajdataPlay.Scenes.Game;
using MajSimai;
using TMPro;
using UnityEngine;

namespace MajdataPlay.Alpha
{
    public static class AlphaMigrationCheck
    {
        public static void Build()
        {
            if (!Resources.Load<UiGlassOpticsAtlas>("Rendering/UI/GlassOpticsAtlas"))
                throw new InvalidOperationException("Upstream Glass Optics resource is absent");

            foreach (var token in new[] { "1dP58-6P93K5-D6[8:1]", "1d-6P93K5-D6[8:1]", "B1-6P93K5-1d[8:1]" })
            {
                var chart = NoteLoader.FilterUnsupportedNotes(AlphaSimaiParser.ParseChart("", "", "(120){4}" + token + ",E"));
                var notes = chart.NoteTimings[0].Notes;
                if (!AlphaPathParser.TryRead(token, out var expression) || notes.Length != 2 || notes[0].RelatedNotes.Single() != notes[1])
                    throw new InvalidOperationException("Invalid upgraded head/route relation for " + token);
                var path = AlphaPathMetadata.Build(expression.path);
                if (path.JudgeAreaQueue.Length == 0 || path.ArrowPoses.Length < 3)
                    throw new InvalidOperationException("No playable route for " + token);
                Debug.Log("ALPHA MIGRATION PATH PASS " + token);
            }

            var visual = AlphaSimaiParser.ParseChart("", "", "(120){4}<FAKE*True>1-5[8:1],<FAKE*False>1~[1-5[8:1]],2,E");
            var judged = AlphaFakeNotes.JudgableChart(visual);
            if (judged.NoteTimings.ToArray().Sum(t => t.Notes.Length) != 1)
                throw new InvalidOperationException("Fake or borrowed visual entered score accounting");
            Debug.Log("ALPHA MIGRATION COUNT PASS");

            using var file = File.OpenRead(@"D:\Maimai\release\MajdataPlayAlpha\MaiCharts\Alpha\17-Xterfusion\maidata.txt");
            var song = SimaiParser.ParseMetadata(file);
            var xterfusion = AlphaSimaiParser.ParseChart("", "", song.Fumens[4]);
            var timeline = AlphaSimaiParser.GetTimeline(xterfusion);
            var captions = timeline.DisplayEvents.Where(e => e.Name == "TEXT" && e.Subtitle.text.Any(c => c is >= '\u3400' and <= '\u9fff')).ToArray();
            if (captions.Length == 0) throw new InvalidOperationException("Xterfusion Chinese captions are missing");
            GameRuntime.Init();
            var root = new GameObject("Caption verification", typeof(RectTransform), typeof(Canvas));
            try
            {
                var display = root.AddComponent<AlphaDisplayController>();
                typeof(AlphaDisplayController).GetField("_parent", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(display, root.transform);
                foreach (var item in captions)
                {
                    display.RenderCaptions(timeline, (float)item.Time + .015f);
                    var label = root.GetComponentsInChildren<TextMeshProUGUI>().Single(t => t.text == item.Subtitle.text);
                    label.ForceMeshUpdate();
                    if (!label.font.HasCharacters(label.text, out uint[] _, true, false) || label.fontStyle != FontStyles.Bold)
                        throw new InvalidOperationException("Missing Chinese font glyphs for " + label.text);
                    Debug.Log($"ALPHA MIGRATION CAPTION PASS {label.text}; {label.font.faceInfo.familyName}");
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }

            Type.GetType("MajdataPlay.Editor.CustomBuild, MajdataPlay.Core.Editor", true)!
                .GetMethod("BuildRelease", BindingFlags.Public | BindingFlags.Static)!.Invoke(null, null);
        }
    }
}
#endif
