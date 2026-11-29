using System;
using System.Runtime.CompilerServices;

namespace ManagedBass
{
    /// <summary>
    /// Allocation-free helpers for flag enums.
    /// </summary>
    public static class EnumExtensions
    {
        /// <summary>
        /// Determines whether all bits of <paramref name="flag"/> are set in <paramref name="flags"/>, like <see cref="Enum.HasFlag(Enum)"/> but without boxing.
        /// </summary>
        /// <typeparam name="T">The enum type.</typeparam>
        /// <param name="flags">The value to test.</param>
        /// <param name="flag">The bits to look for.</param>
        /// <returns><see langword="true"/> when every bit of <paramref name="flag"/> is set in <paramref name="flags"/>.</returns>
        public static bool Has<T>(this T flags, T flag) where T : unmanaged, Enum
        {
            var bits = ToBits(flag);
            return (ToBits(flags) & bits) == bits;
        }

        /// <summary>
        /// Reads the bits of an enum value at the width of its underlying type.
        /// </summary>
        /// <typeparam name="T">The enum type.</typeparam>
        /// <param name="value">The value to read.</param>
        /// <returns>The bits of <paramref name="value"/>, zero-extended to 64 bits.</returns>
        static ulong ToBits<T>(T value) where T : unmanaged, Enum
        {
            // Reading more bytes than the underlying type has would pick up whatever follows the value in memory.
            switch (Unsafe.SizeOf<T>())
            {
                case sizeof(byte):
                    return Unsafe.As<T, byte>(ref value);
                case sizeof(ushort):
                    return Unsafe.As<T, ushort>(ref value);
                case sizeof(uint):
                    return Unsafe.As<T, uint>(ref value);
                default:
                    return Unsafe.As<T, ulong>(ref value);
            }
        }
    }
}
