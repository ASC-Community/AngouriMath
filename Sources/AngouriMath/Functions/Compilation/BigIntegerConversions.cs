//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Numerics;
using PeterO.Numbers;

namespace AngouriMath.Core.Compilation
{
    /// <summary>
    /// A <see cref="BigInteger"/> as the nearest <see cref="double"/>, <see cref="float"/> or
    /// <see cref="System.Numerics.Complex"/>, an infinity beyond their range, as evaluation rounds an integer. The runtime's own
    /// conversions truncate past the longs: 2^63 - 1 was 2^63 - 1024, where the nearest double is 2^63.
    /// https://github.com/asc-community/AngouriMath/issues/2720
    /// </summary>
    internal static class BigIntegerConversions
    {
        public static double ToDouble(BigInteger value)
            => value >= long.MinValue && value <= long.MaxValue
                ? (long)value
                : Beyond(value).ToDouble();

        public static float ToSingle(BigInteger value)
            => value >= long.MinValue && value <= long.MaxValue
                ? (long)value
                : Beyond(value).ToSingle();

        public static System.Numerics.Complex ToComplex(BigInteger value) => new(ToDouble(value), 0);

        private static EFloat Beyond(BigInteger value)
            => EFloat.FromEInteger(EInteger.FromBytes(value.ToByteArray(), littleEndian: true));
    }
}
