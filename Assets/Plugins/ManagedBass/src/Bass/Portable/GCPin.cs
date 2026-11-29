using System;
using System.Runtime.InteropServices;
using ManagedBass.Interop;

namespace ManagedBass
{
    /// <summary>
    /// Wrapper for pinned allocation using <see cref="GCHandle"/>.
    /// </summary>
    public class GCPin : IDisposable
    {
        /// <summary>
        /// Keeps the static free sync callback alive while BASS can call it.
        /// </summary>
        static readonly SyncProcedure FreeProcedure = OnChannelFree;

        GCHandle _gcHandle;

        /// <summary>
        /// Creates a new instance of <see cref="GCPin"/>.
        /// </summary>
        public GCPin(object Item)
        {
            _gcHandle = GCHandle.Alloc(Item, GCHandleType.Pinned);
        }

        /// <summary>
        /// Create Stream Helper method.
        /// </summary>
        /// <param name="Function">The Stream Creation function.</param>
        /// <param name="Memory">The <see cref="object"/> to pin and pass to <paramref name="Function"/>.</param>
        /// <returns>The Handle returned by <paramref name="Function"/>.</returns>
        /// <remarks>
        /// <paramref name="Memory"/> stays pinned until the channel is freed, so <paramref name="Function"/> must create a channel that supports syncs.
        /// If the free sync cannot be set, the memory stays pinned for the lifetime of the process rather than moving under BASS.
        /// </remarks>
        public static int CreateStreamHelper(Func<IntPtr, int> Function, object Memory)
        {
            var GCPin = GCHandle.Alloc(Memory, GCHandleType.Pinned);

            var Handle = Function(GCPin.AddrOfPinnedObject());

            if (Handle == 0)
                GCPin.Free();
            else Bass.BASS_ChannelSetSync(Handle, SyncFlags.Free, 0, FreeProcedure, GCHandle.ToIntPtr(GCPin));

            return Handle;
        }

        /// <summary>
        /// Unpins the memory of a freed channel.
        /// </summary>
        /// <param name="Handle">The handle of the free sync.</param>
        /// <param name="Channel">The freed channel.</param>
        /// <param name="Data">Not used.</param>
        /// <param name="User">The <see cref="GCHandle"/> that pins the memory.</param>
        [MonoPInvokeCallback(typeof(SyncProcedure))]
        static void OnChannelFree(int Handle, int Channel, int Data, IntPtr User)
        {
            GCHandle.FromIntPtr(User).Free();
        }

        /// <summary>
        /// <see cref="IntPtr"/> to pinned resource.
        /// </summary>
        public IntPtr Pointer => _gcHandle.AddrOfPinnedObject();

        /// <summary>
        /// Frees the pinned resource.
        /// </summary>
        public void Dispose() => _gcHandle.Free();
    }
}
