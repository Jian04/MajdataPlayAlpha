using System;
using System.Collections.Generic;
using MajSimai;
using MajdataPlay.Alpha;
using MajdataPlay.Scenes.Game.Notes.Behaviours;
using MajdataPlay.Scenes.Game.Notes;
using MajdataPlay.Scenes.Game.Notes.Touch;
using MajdataPlay.Scenes.Game.Buffers;
using MajdataPlay.Scenes.Game.Parsing;
using UnityEngine;

namespace MajdataPlay.Scenes.Game
{
    public partial class NoteLoader
    {
        void CreateAlphaSlide(SimaiTimingPoint timing, FoldedSimaiNote note, IList<NotePoolingInfo?> eachNotes,
            IList<ITouchGroupInfoProvider> touchMembers)
        {
            if (!AlphaPathParser.TryRead(note.RawContent, out var expression)) throw new FormatException("Invalid Alpha path");
            if (expression.path.segments.Count == 1 && expression.path.segments[0].shape == "w")
            {
                CreateAlphaWifi(timing, note, eachNotes, expression);
                return;
            }
            var metadata = AlphaPathMetadata.Build(expression.path);
            var obj = Instantiate(slidePrefab[SLIDE_PREFAB_MAP["Ex"]], notes.transform.GetChild(3));
            var slide = obj.GetComponent<ExtendSlideDrop>();
            var starInfos = new TapPoolingInfo?[note.Count];
            var track = note.Note;
            var each = NoteCreateHelper.IsEachNote(track, timing.Notes);
            if (note.Head is { } head)
                for (var i = 0; i < note.Count; i++)
                    if (expression.position.IsTouch)
                    {
                        var touch = new SimaiNote { Type = SimaiNoteType.Touch, StartPosition = head.StartPosition, TouchArea = head.TouchArea,
                            IsBreak = head.IsBreak, IsEx = head.IsEx, IsMine = head.IsMine, IsHanabi = head.IsHanabi, RawContent = head.RawContent };
                        AlphaSimaiParser.BindAlias(head, touch);
                        _poolManager.AddTouch(CreateTouch(touch, timing, touchMembers));
                    }
                    else
                    {
                        var info = CreateStar(head.StartPosition, head, note.SlideTime, note.RawContent, timing);
                        _poolManager.AddTap(info); eachNotes.Add(info); starInfos[i] = info;
                    }
            slide.Metadata = metadata;
            slide.StartPos = track.StartPosition;
            slide.EndPos = Math.Clamp(expression.path.segments[expression.path.segments.Count - 1].endPosition, 1, 8);
            slide.IsBreak = note.IsSlideBreak;
            slide.IsEach = !note.IsMineSlide && (each || note.Count > 1);
            slide.IsMine = note.IsMineSlide;
            slide.IsFake = AlphaFakeNotes.IsFake(track, timing, true);
            slide.AlphaExpression = note.RawContent;
            slide.AlphaTimeline = AlphaSimaiParser.ForNote(track);
            slide.AlphaEachInStream = AlphaSimaiParser.StateEach(track);
            slide.Speed = Math.Abs(NoteSpeed * slide.AlphaTimeline.HSpeed("slide", timing.Timing, 1, false, false, false));
            slide.StartTiming = (float)note.SlideStartTime;
            slide.Timing = (float)timing.Timing;
            slide.Length = (float)note.SlideTime;
            slide.IsSlideNoHead = _isSlideNoHead;
            slide.IsSlideNoTrack = _isSlideNoTrack;
            slide.Multiple = note.Count;
            var bars = metadata.ArrowPoses.Length - 2;
            if (MajEnv.UserSettings.Judge.SlideSortOrder == MajdataPlay.Settings.JudgeModeOption.Classic) _slideLayer += bars;
            slide.SortOrder = _slideLayer;
            if (MajEnv.UserSettings.Judge.SlideSortOrder != MajdataPlay.Settings.JudgeModeOption.Classic) _slideLayer -= bars;
            slide.Init();
            UpdateStarRotateSpeed(new CreateSlideResult<ExtendSlideDrop> { SlideInstance = slide, StarInfos = starInfos }, slide.Length, metadata.SlideLength);
            AddSlideToQueue(timing, slide);
        }

        void CreateAlphaWifi(SimaiTimingPoint timing, FoldedSimaiNote note, IList<NotePoolingInfo?> eachNotes,
            MajdataCore.NoteExpressionData expression)
        {
            var end = expression.path.segments[0].end.position;
            var start = note.Note.StartPosition;
            var proxy = new SubSlideNote { Origin = note, RawContent = $"{start}w{end}",
                StartPosition = start, DrawsHead = false,
                SlideStartTime = note.SlideStartTime, SlideTime = note.SlideTime };
            var result = CreateWifi(timing, proxy, note.Count);
            var slide = result.SlideInstance;
            slide.EndPos = end;
            var heads = new TapPoolingInfo?[note.Count];
            if (note.Head is { } star)
                for (var i = 0; i < note.Count; i++)
                {
                    var head = CreateStar(start, star, note.SlideTime, note.RawContent, timing);
                    heads[i] = head; _poolManager.AddTap(head); eachNotes.Add(head);
                }
            slide.Init();
            slide.ApplyAlphaWifi(expression);
            UpdateStarRotateSpeed(new CreateSlideResult<WifiDrop> { SlideInstance = slide, StarInfos = heads }, slide.Length, 9.6f);
            AddSlideToQueue(timing, slide);
        }
    }
}
