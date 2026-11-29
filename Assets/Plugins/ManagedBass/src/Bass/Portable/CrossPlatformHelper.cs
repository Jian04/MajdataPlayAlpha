using System;
using System.Runtime.CompilerServices;

namespace ManagedBass
{
    /// <summary>
    /// Describes the capabilities of the current runtime.
    /// </summary>
    public static class CrossPlatformHelper
    {
        /// <summary>
        /// Returns true if the runtime can compile code at run time.
        /// </summary>
        /// <remarks>
        /// It is false on AOT runtimes such as Xamarin.iOS, .NET iOS, NativeAOT and Unity IL2CPP Players.
        /// ManagedBass passes static callbacks to BASS on every runtime, so it does not depend on this value.
        /// </remarks>
        public static bool IsDynamicCodeSupported =>
#if NETCOREAPP3_0_OR_GREATER
            RuntimeFeature.IsDynamicCodeSupported;
#elif __IOS__ || (ENABLE_IL2CPP && !UNITY_EDITOR)
            false;
#else
            true;
#endif

    }
}
