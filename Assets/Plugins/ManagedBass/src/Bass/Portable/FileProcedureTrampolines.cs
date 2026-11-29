using System;
using System.Runtime.InteropServices;
using ManagedBass.Interop;

namespace ManagedBass
{
    /// <summary>
    /// Static trampolines that route the file callbacks of a user file stream to the delegates of its <see cref="FileProcedures"/>.
    /// </summary>
    /// <remarks>
    /// The streams get a <see cref="FileProcedurePointers"/> table of these trampolines instead of the delegates themselves,
    /// so any delegate works on AOT runtimes such as IL2CPP, and nothing is marshalled back after the call.
    /// </remarks>
    internal static class FileProcedureTrampolines
    {
        /// <summary>
        /// Keeps the close trampoline alive for <see cref="ClosePointer"/>.
        /// </summary>
        static readonly FileCloseProcedure CloseTrampoline = OnClose;

        /// <summary>
        /// Keeps the length trampoline alive for <see cref="LengthPointer"/>.
        /// </summary>
        static readonly FileLengthProcedure LengthTrampoline = OnLength;

        /// <summary>
        /// Keeps the read trampoline alive for <see cref="ReadPointer"/>.
        /// </summary>
        static readonly FileReadProcedure ReadTrampoline = OnRead;

        /// <summary>
        /// Keeps the seek trampoline alive for <see cref="SeekPointer"/>.
        /// </summary>
        static readonly FileSeekProcedure SeekTrampoline = OnSeek;

        /// <summary>
        /// Native pointer to <see cref="OnClose"/>.
        /// </summary>
        static readonly IntPtr ClosePointer = Marshal.GetFunctionPointerForDelegate(CloseTrampoline);

        /// <summary>
        /// Native pointer to <see cref="OnLength"/>.
        /// </summary>
        static readonly IntPtr LengthPointer = Marshal.GetFunctionPointerForDelegate(LengthTrampoline);

        /// <summary>
        /// Native pointer to <see cref="OnRead"/>.
        /// </summary>
        static readonly IntPtr ReadPointer = Marshal.GetFunctionPointerForDelegate(ReadTrampoline);

        /// <summary>
        /// Native pointer to <see cref="OnSeek"/>.
        /// </summary>
        static readonly IntPtr SeekPointer = Marshal.GetFunctionPointerForDelegate(SeekTrampoline);

        /// <summary>
        /// Registers the callbacks of a new user file stream.
        /// </summary>
        /// <param name="Procedures">The callbacks. A copy of the table is registered, as BASS copies the table too.</param>
        /// <param name="User">The user value the caller passed for the callbacks.</param>
        /// <param name="Pointers">Receives the table to pass to BASS together with the <see cref="CallbackContext.Id"/> of the returned context. A <see langword="null"/> callback becomes a null pointer.</param>
        /// <returns>
        /// The registered context. It releases itself once BASS closes the file; release it when BASS does not create the stream.
        /// Without a close callback it is released with the stream instead, once it has been added to <see cref="ChannelReferences"/>.
        /// </returns>
        /// <exception cref="ArgumentNullException"><paramref name="Procedures"/> is <see langword="null"/>.</exception>
        public static CallbackContext<FileProcedures> Register(FileProcedures Procedures, IntPtr User, out FileProcedurePointers Pointers)
        {
            if (Procedures == null)
                throw new ArgumentNullException(nameof(Procedures));

            var copy = new FileProcedures
            {
                Close = Procedures.Close,
                Length = Procedures.Length,
                Read = Procedures.Read,
                Seek = Procedures.Seek
            };

            Pointers = new FileProcedurePointers
            {
                Close = copy.Close == null ? IntPtr.Zero : ClosePointer,
                Length = copy.Length == null ? IntPtr.Zero : LengthPointer,
                Read = copy.Read == null ? IntPtr.Zero : ReadPointer,
                Seek = copy.Seek == null ? IntPtr.Zero : SeekPointer
            };

            // BASS closes the file while it frees the stream, in no defined order relative to the free sync of ChannelReferences.
            var lifetime = copy.Close == null ? CallbackLifetime.Channel : CallbackLifetime.UntilFinalCall;

            return new CallbackContext<FileProcedures>(copy, User, lifetime);
        }

        /// <summary>
        /// Calls <see cref="FileProcedures.Close"/> and releases the context, as BASS does not use the file afterwards.
        /// </summary>
        /// <param name="User">The <see cref="CallbackContext.Id"/> of the stream's context.</param>
        [MonoPInvokeCallback(typeof(FileCloseProcedure))]
        static void OnClose(IntPtr User)
        {
            if (!CallbackContext<FileProcedures>.TryGet(User, out var context))
                return;

            context.Procedure.Close(context.User);
            context.Release();
        }

        /// <summary>
        /// Calls <see cref="FileProcedures.Length"/>.
        /// </summary>
        /// <param name="User">The <see cref="CallbackContext.Id"/> of the stream's context.</param>
        /// <returns>The file length, or 0 when the context has been released.</returns>
        [MonoPInvokeCallback(typeof(FileLengthProcedure))]
        static long OnLength(IntPtr User)
        {
            return CallbackContext<FileProcedures>.TryGet(User, out var context) ? context.Procedure.Length(context.User) : 0;
        }

        /// <summary>
        /// Calls <see cref="FileProcedures.Read"/>.
        /// </summary>
        /// <param name="Buffer">The buffer to write the data to.</param>
        /// <param name="Length">The number of bytes to read.</param>
        /// <param name="User">The <see cref="CallbackContext.Id"/> of the stream's context.</param>
        /// <returns>The number of bytes read, or 0 (end of file) when the context has been released.</returns>
        [MonoPInvokeCallback(typeof(FileReadProcedure))]
        static int OnRead(IntPtr Buffer, int Length, IntPtr User)
        {
            return CallbackContext<FileProcedures>.TryGet(User, out var context) ? context.Procedure.Read(Buffer, Length, context.User) : 0;
        }

        /// <summary>
        /// Calls <see cref="FileProcedures.Seek"/>.
        /// </summary>
        /// <param name="Offset">The position to seek to.</param>
        /// <param name="User">The <see cref="CallbackContext.Id"/> of the stream's context.</param>
        /// <returns>Whether the seek succeeded; <see langword="false"/> when the context has been released.</returns>
        [MonoPInvokeCallback(typeof(FileSeekProcedure))]
        static bool OnSeek(long Offset, IntPtr User)
        {
            return CallbackContext<FileProcedures>.TryGet(User, out var context) && context.Procedure.Seek(Offset, context.User);
        }
    }
}
