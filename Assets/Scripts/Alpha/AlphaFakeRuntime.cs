using MajdataPlay.Alpha;
using UnityEngine;

namespace MajdataPlay.Scenes.Game.Notes.Behaviours
{
    // Separate visual lifetimes: no input simulation, sounds, feedback, score or queue advances.
    internal sealed partial class TapDrop
    {
        void UpdateFakeLifetime()
        {
            if (IsEnded) return;
            // Fake Mine heads cross the line with the same lifetime in Auto and DJAuto.
            if (ThisFrameSec < Timing + TAP_JUDGE_GOOD_AREA_MSEC / 1000) return;
            State = NoteStatus.End;
            _eachLineBinding?.Unbind(this);
            _eachLineBinding = null;
            SetActive(false);
            _notePoolManager.Collect(this);
        }
    }
    internal sealed partial class HoldDrop
    {
        void UpdateFakeLifetime()
        {
            if (IsEnded) return;
            if (ThisFrameSec < Timing + Length + TAP_JUDGE_GOOD_AREA_MSEC / 1000) return;
            State = NoteStatus.End;
            _eachLineBinding?.Unbind(this);
            _eachLineBinding = null;
            SetActive(false);
            _lastHeadState = HOLD_HEAD_STATE_NOT_JUDGED;
            _lastHoldState = HOLD_STATE_NONE;
            _thisRenderer.sharedMaterial = DefaultMaterial;
            _poolManager.Collect(this);
        }
    }
    internal sealed partial class TouchDrop
    {
        void UpdateFakeLifetime()
        {
            if (IsEnded) return;
            if (ThisFrameSec < Timing + TOUCH_JUDGE_GOOD_AREA_MSEC / 1000) return;
            State = NoteStatus.End;
            SetActive(false);
            _notePoolManager.Collect(this);
        }
    }
    internal sealed partial class TouchHoldDrop
    {
        void UpdateFakeLifetime()
        {
            if (IsEnded) return;
            if (ThisFrameSec < Timing + Length + TOUCH_JUDGE_GOOD_AREA_MSEC / 1000) return;
            State = NoteStatus.End;
            SetActive(false);
            _lastHeadState = HOLD_HEAD_STATE_NOT_JUDGED;
            _lastHoldState = HOLD_STATE_NONE;
            _notePoolManager.Collect(this);
        }
    }
    internal abstract partial class SlideBase
    {
        protected void UpdateFakeLifetime()
        {
            if (IsEnded) return;
            SlideBarFadeIn();
            if (ThisFrameSec < ArriveTiming) return;
            HideAllBar();
            ClearAllJudgeQueue();
            SetStarActive(false);
            State = NoteStatus.End;
            SetActive(false);
        }
        protected void UpdateFakeSlideVisuals()
        {
            // View's fake TouchSlides leave the track intact until expiry.
            if (this is ExtendSlideDrop extended && extended.Metadata?.IsAlphaPath == true) return;
            var progress = NoteTimeline.SlideProgress(ThisFrameSec, StartTiming, Length);
            if (this is WifiDrop)
            {
                if (progress > 0.7f) HideBar(9);
                else if (progress > 0.4f) HideBar(5);
                else if (progress > 0.15f) HideBar(2);
                return;
            }
            var queue = JudgeQueues[0].Span;
            var passed = Mathf.Clamp((int)(progress * JudgeQueueLength), 0, queue.Length);
            if (passed > 0) HideBar(queue[passed - 1].ArrowProgressWhenFinished);
        }
    }
}
