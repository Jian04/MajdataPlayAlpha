using MajdataPlay.Scenes.Game;
using MajdataPlay.IO;
using System;
namespace MajdataPlay.Alpha
{
    internal static class AlphaNoiseInputGate
    {
        internal static ulong TouchingMask { get; private set; }
        static ulong adjacentMask;
        static AlphaNoiseAudio audio;
        static AlphaVisualTimeline current;
        static float lastTime;

        internal static void Update(AudioSampleWrap music)
        {
            var timeline = AlphaSimaiParser.Current;
            var controller = Majdata<INoteController>.Instance;
            if (!MajEnv.UserSettings.Game.StrictNoise || !timeline.HasNoise || controller == null || !controller.IsStart)
            {
                Clear();
                return;
            }
            var time = controller.ThisFrameSec;
            if (current != timeline || time < lastTime) Clear();
            current = timeline;
            lastTime = time;
            TouchingMask = adjacentMask = 0;
            var sensors = InputManager.SensorStatusInThisFrame;
            var buttons = InputManager.ButtonStatusInThisFrame;
            for (var i = 0; i < 33; i++)
            {
                if (!timeline.Noise.IsBlocked(i, time) ||
                    sensors[i] != SwitchStatus.On && (i >= 8 || buttons[i] != SwitchStatus.On)) continue;
                TouchingMask |= 1UL << i;
                foreach (var neighbor in NoteLoader.GetTouchNeighbors((SensorArea)i))
                    adjacentMask |= 1UL << (int)neighbor;
            }
            if (TouchingMask != 0 && audio == null && music != null && !music.IsEmpty)
                audio = new AlphaNoiseAudio(music);
            audio?.SetTouching(TouchingMask != 0);
        }

        internal static void Clear()
        {
            TouchingMask = adjacentMask = 0;
            audio?.Dispose();
            audio = null;
            current = null;
        }

        internal static bool IsBlocked(SensorArea sensor)
        {
            var timeline = AlphaSimaiParser.Current;
            if (!timeline.HasNoise) return false;
            var controller=Majdata<INoteController>.Instance;
            return controller!=null && controller.IsStart &&
                (timeline.Noise.IsBlocked((int)sensor,controller.ThisFrameSec) ||
                 MajEnv.UserSettings.Game.StrictNoise && (adjacentMask & (1UL << (int)sensor)) != 0);
        }
    }
}
