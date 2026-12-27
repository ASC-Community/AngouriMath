//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using static AngouriMath.Entity;

namespace AngouriMath.Core.Compilation
{
    /// <summary>
    /// A remainder, a floor, a ceiling or a rounding of numbers alone, which is compiled as its value: where it jumps, the
    /// last bit of a <see cref="double"/> decides the answer, and <c>floor(sqrt(18) / sqrt(2))</c>, 3, was compiled to 2, and
    /// <c>sqrt(18) mod sqrt(2)</c>, 0, to 1.414. One with an argument in it is computed from the argument's double, as the
    /// runtime computes it. https://github.com/asc-community/AngouriMath/issues/3215
    /// </summary>
    internal static class ConstantJump
    {
        /// <summary>The value of <paramref name="node"/>, and null where it is no such node or has no finite value.</summary>
        internal static Number.Complex? ValueOf(Entity node)
            => node is Modf or Floorf or Ceilf or Roundf && node.Vars.Count == 0 && node.Evaled is Number.Complex { IsFinite: true } value
                ? value : null;
    }
}
