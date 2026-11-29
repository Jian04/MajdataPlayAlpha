using System;
using System.Collections.Concurrent;
using System.Threading;

namespace ManagedBass
{
    /// <summary>
    /// When a <see cref="CallbackContext"/> is released.
    /// </summary>
    internal enum CallbackLifetime
    {
        /// <summary>
        /// Released by <see cref="ChannelReferences"/>: when the channel is freed, or when the DSP or sync is removed.
        /// </summary>
        Channel,

        /// <summary>
        /// Like <see cref="Channel"/>, and also released after the first call. Used for one-time syncs, which BASS removes after they fire.
        /// </summary>
        OneTime,

        /// <summary>
        /// Released after the final call, or when the sync is removed, but not when the channel is freed.
        /// Used for callbacks that BASS calls while it frees the channel (free syncs and the close callback of user file streams),
        /// because BASS does not define their order relative to the free sync that releases the other callbacks of the channel.
        /// </summary>
        UntilFinalCall
    }

    /// <summary>
    /// Routes a native BASS callback to a managed delegate.
    /// </summary>
    /// <remarks>
    /// <para>
    /// AOT runtimes such as Unity IL2CPP can only pass static methods marked with <see cref="Interop.MonoPInvokeCallbackAttribute"/> to native code,
    /// so lambdas and instance methods cannot be given to BASS directly.
    /// The ManagedBass wrappers instead give BASS a static trampoline together with <see cref="Id"/> as the user value.
    /// The trampoline looks the context up and invokes the managed callback with the user value of the caller.
    /// </para>
    /// <para>
    /// An id is not handed out again before 2^32 further contexts have been registered, so a callback that arrives after <see cref="Release"/>
    /// finds no context and is ignored, instead of reaching freed memory or another callback.
    /// </para>
    /// </remarks>
    internal abstract class CallbackContext
    {
        /// <summary>
        /// The registered contexts by <see cref="Id"/>.
        /// </summary>
        static readonly ConcurrentDictionary<IntPtr, CallbackContext> Registered = new ConcurrentDictionary<IntPtr, CallbackContext>();

        /// <summary>
        /// The last id handed out.
        /// </summary>
        static int _lastId;

        /// <summary>
        /// Creates a new instance of <see cref="CallbackContext"/>.
        /// </summary>
        /// <param name="Lifetime">When the context is released.</param>
        protected CallbackContext(CallbackLifetime Lifetime)
        {
            this.Lifetime = Lifetime;
        }

        /// <summary>
        /// Gets the user value to pass to BASS together with the trampoline. It identifies this context.
        /// </summary>
        public IntPtr Id { get; private set; }

        /// <summary>
        /// Gets when the context is released.
        /// </summary>
        public CallbackLifetime Lifetime { get; }

        /// <summary>
        /// Gets the number of registered contexts.
        /// </summary>
        internal static int RegisteredCount => Registered.Count;

        /// <summary>
        /// Unregisters the context, so that its trampoline ignores later callbacks. Releasing it again has no effect.
        /// </summary>
        public void Release()
        {
            Registered.TryRemove(Id, out _);
        }

        /// <summary>
        /// Releases the context after a call when its callback is not called again.
        /// </summary>
        /// <param name="Channel">The channel the callback belongs to.</param>
        /// <param name="SpecificHandle">The handle of the sync the callback belongs to.</param>
        public void ReleaseAfterCall(int Channel, int SpecificHandle)
        {
            if (Lifetime == CallbackLifetime.Channel)
                return;

            ChannelReferences.Remove(Channel, SpecificHandle);

            // The callback can fire before the wrapper has added the context to ChannelReferences.
            Release();
        }

        /// <summary>
        /// Registers the context under a new <see cref="Id"/>. Derived classes call it once they are fully initialized.
        /// </summary>
        protected void Register()
        {
            IntPtr id;

            do
            {
                // The counter wraps after 2^32 registrations; skip ids that are still in use.
                id = new IntPtr(Interlocked.Increment(ref _lastId));
            }
            while (id == IntPtr.Zero || !Registered.TryAdd(id, this));

            Id = id;
        }

        /// <summary>
        /// Looks up a registered context.
        /// </summary>
        /// <typeparam name="TContext">The type of the context.</typeparam>
        /// <param name="Id">The user value BASS passed to the trampoline.</param>
        /// <param name="Context">Receives the context, or <see langword="null"/> when none is registered under <paramref name="Id"/>.</param>
        /// <returns><see langword="true"/> when a context of type <typeparamref name="TContext"/> is registered under <paramref name="Id"/>.</returns>
        protected static bool TryGet<TContext>(IntPtr Id, out TContext Context) where TContext : CallbackContext
        {
            Registered.TryGetValue(Id, out var context);
            Context = context as TContext;
            return Context != null;
        }
    }

    /// <summary>
    /// Routes a native BASS callback to a managed delegate of type <typeparamref name="T"/>.
    /// </summary>
    /// <typeparam name="T">The type of the managed callback.</typeparam>
    internal sealed class CallbackContext<T> : CallbackContext where T : class
    {
        /// <summary>
        /// Creates and registers a new instance of <see cref="CallbackContext{T}"/>.
        /// </summary>
        /// <param name="Procedure">The managed callback.</param>
        /// <param name="User">The user value the caller passed for the callback.</param>
        /// <param name="Lifetime">When the context is released.</param>
        /// <exception cref="ArgumentNullException"><paramref name="Procedure"/> is <see langword="null"/>.</exception>
        public CallbackContext(T Procedure, IntPtr User, CallbackLifetime Lifetime = CallbackLifetime.Channel)
            : base(Lifetime)
        {
            this.Procedure = Procedure ?? throw new ArgumentNullException(nameof(Procedure));
            this.User = User;
            Register();
        }

        /// <summary>
        /// Gets the managed callback.
        /// </summary>
        public T Procedure { get; }

        /// <summary>
        /// Gets the user value the caller passed for the callback.
        /// </summary>
        public IntPtr User { get; }

        /// <summary>
        /// Looks up the context a trampoline was called for.
        /// </summary>
        /// <param name="Id">The user value BASS passed to the trampoline.</param>
        /// <param name="Context">Receives the context, or <see langword="null"/> when it has been released.</param>
        /// <returns><see langword="true"/> when the context is still registered.</returns>
        public static bool TryGet(IntPtr Id, out CallbackContext<T> Context)
        {
            return TryGet<CallbackContext<T>>(Id, out Context);
        }
    }
}
