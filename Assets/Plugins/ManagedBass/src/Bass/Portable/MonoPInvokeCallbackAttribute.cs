using System;

namespace ManagedBass.Interop
{
    /// <summary>
    /// Marks a static method that native code calls through a function pointer.
    /// </summary>
    /// <remarks>
    /// <para>
    /// AOT runtimes such as Unity IL2CPP and Xamarin.iOS only marshal a delegate to native code when it points to a static method carrying an attribute with this name.
    /// They match the attribute by name, so ManagedBass declares its own instead of depending on UnityEngine or Xamarin; other runtimes ignore it.
    /// </para>
    /// <para>
    /// It is internal and lives outside the ManagedBass namespace, so that it does not make AOT.MonoPInvokeCallbackAttribute ambiguous
    /// in code that imports ManagedBass, also when the ManagedBass sources are compiled into the same assembly as that code.
    /// </para>
    /// </remarks>
    [AttributeUsage(AttributeTargets.Method)]
    internal sealed class MonoPInvokeCallbackAttribute : Attribute
    {
        /// <summary>
        /// Creates a new instance of <see cref="MonoPInvokeCallbackAttribute"/>.
        /// </summary>
        /// <param name="DelegateType">The delegate type through which native code calls the method.</param>
        public MonoPInvokeCallbackAttribute(Type DelegateType)
        {
            this.DelegateType = DelegateType;
        }

        /// <summary>
        /// Gets the delegate type through which native code calls the method.
        /// </summary>
        public Type DelegateType { get; }
    }
}
