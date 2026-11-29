using System;
using System.Collections.Generic;
using ManagedBass.Interop;

namespace ManagedBass
{
    /// <summary>
    /// Holds References to Channel Items like <see cref="SyncProcedure"/> and <see cref="FileProcedures"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The references of a channel are dropped when the channel is freed, which a <see cref="SyncFlags.Free"/> sync set with the first reference reports.
    /// The callbacks that the ManagedBass wrappers registered for the channel are released at the same time, so BASS can no longer reach them.
    /// </para>
    /// <para>
    /// All methods are thread-safe. BASS is never called while the internal lock is held, because BASS calls the free sync while it holds its own channel lock.
    /// </para>
    /// </remarks>
    public static class ChannelReferences
    {
        /// <summary>
        /// Guards <see cref="Channels"/>.
        /// </summary>
        static readonly object SyncRoot = new object();

        /// <summary>
        /// The references of each channel, by channel handle and then by the handle of the DSP or sync they belong to (0 for the channel itself).
        /// </summary>
        static readonly Dictionary<int, Dictionary<int, object>> Channels = new Dictionary<int, Dictionary<int, object>>();

        /// <summary>
        /// Keeps the static free sync callback alive while BASS can call it.
        /// </summary>
        static readonly SyncProcedure FreeProcedure = OnChannelFree;

        /// <summary>
        /// Adds a Reference.
        /// </summary>
        /// <param name="Handle">The channel the reference belongs to.</param>
        /// <param name="SpecificHandle">The handle of the DSP or sync the reference belongs to, or 0 for the channel itself.</param>
        /// <param name="proc">The object to keep alive. A reference already added under the same handles is replaced.</param>
        public static void Add(int Handle, int SpecificHandle, object proc)
        {
            if (proc == null)
                return;

            bool isNewChannel;
            object replaced;

            lock (SyncRoot)
            {
                isNewChannel = !Channels.TryGetValue(Handle, out var references);

                if (isNewChannel)
                {
                    references = new Dictionary<int, object>();
                    Channels.Add(Handle, references);
                }

                references.TryGetValue(SpecificHandle, out replaced);
                references[SpecificHandle] = proc;
            }

            if (!ReferenceEquals(replaced, proc))
                Release(replaced);

            // The sync is set directly, as the wrapper would add a reference to the channel again.
            if (isNewChannel)
                Bass.BASS_ChannelSetSync(Handle, SyncFlags.Free, 0, FreeProcedure, IntPtr.Zero);
        }

        /// <summary>
        /// Removes a Reference.
        /// </summary>
        /// <param name="Handle">The channel the reference belongs to.</param>
        /// <param name="SpecialHandle">The handle of the DSP or sync the reference belongs to, or 0 for the channel itself.</param>
        public static void Remove(int Handle, int SpecialHandle)
        {
            object removed;

            lock (SyncRoot)
            {
                if (!Channels.TryGetValue(Handle, out var references) || !references.TryGetValue(SpecialHandle, out removed))
                    return;

                references.Remove(SpecialHandle);
            }

            Release(removed);
        }

        /// <summary>
        /// Releases a reference that is a callback registered by a ManagedBass wrapper, so BASS can no longer reach it.
        /// </summary>
        /// <param name="Reference">The dropped reference.</param>
        static void Release(object Reference)
        {
            if (Reference is CallbackContext context)
                context.Release();
        }

        /// <summary>
        /// Drops the references of a freed channel.
        /// </summary>
        /// <param name="Handle">The handle of the free sync.</param>
        /// <param name="Channel">The freed channel.</param>
        /// <param name="Data">Not used.</param>
        /// <param name="User">Not used.</param>
        [MonoPInvokeCallback(typeof(SyncProcedure))]
        static void OnChannelFree(int Handle, int Channel, int Data, IntPtr User)
        {
            Dictionary<int, object> references;

            lock (SyncRoot)
            {
                if (!Channels.TryGetValue(Channel, out references))
                    return;

                Channels.Remove(Channel);
            }

            foreach (var reference in references.Values)
            {
                // Callbacks that BASS calls while freeing the channel may still be due; they release themselves.
                if (reference is CallbackContext context && context.Lifetime != CallbackLifetime.UntilFinalCall)
                    context.Release();
            }
        }
    }
}
