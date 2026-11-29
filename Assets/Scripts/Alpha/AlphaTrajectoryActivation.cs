using System.Collections.Generic;
using MajdataPlay.Scenes.Game;
using UnityEngine;

namespace MajdataPlay.Alpha
{
    // Future visual carriers need neither a Unity update nor renderer culling.
    internal sealed class AlphaTrajectoryActivation : MonoBehaviour
    {
        readonly List<(float Time, GameObject Carrier)> pending = new();
        int next;
        bool sorted;

        internal void Add(GameObject carrier, float time)
        {
            carrier.SetActive(false);
            pending.Add((time, carrier));
            sorted = false;
        }

        internal void Clear()
        {
            foreach (var entry in pending)
                if (entry.Carrier) Destroy(entry.Carrier);
            pending.Clear();
            next = 0;
            sorted = false;
        }

        void Update()
        {
            var clock = Majdata<INoteController>.Instance;
            if (clock == null || !clock.IsStart || next == pending.Count) return;
            if (!sorted)
            {
                pending.Sort((a, b) => a.Time.CompareTo(b.Time));
                sorted = true;
            }
            while (next < pending.Count && pending[next].Time <= clock.ThisFrameSec)
            {
                var carrier = pending[next++].Carrier;
                if (carrier) carrier.SetActive(true);
            }
        }
    }
}
