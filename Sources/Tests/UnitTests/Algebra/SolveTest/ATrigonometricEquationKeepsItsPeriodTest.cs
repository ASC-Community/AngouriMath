//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Extensions;
using Xunit;
using static AngouriMath.Entity;

namespace AngouriMath.Tests.Algebra
{
    /// <summary>
    /// An equation in sines and cosines is solved as a polynomial in <c>t = e^(i u x)</c>, and
    /// <c>e^(i a x)</c> is a power of <c>t</c> only where <c>a / u</c> is a whole number. With
    /// <c>u = 1</c> whatever the slopes were, the roots came back with the period of
    /// <c>e^(i x)</c>: <c>(cos(x/2 + 1) - 1) / tan(x) = 0</c> was answered <c>-2 + 2 pi n</c>,
    /// whose member <c>2 pi - 2</c> leaves <c>-2</c> in the numerator.
    /// https://github.com/asc-community/AngouriMath/issues/2882
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class ATrigonometricEquationKeepsItsPeriodTest
    {
        [Theory]
        // -2 + 4 pi n.
        [InlineData("(cos(x/2 + 1) - 1) / tan(x) = 0", "-2, 4 pi - 2, -4 pi - 2", "2 pi - 2, -2 pi - 2")]
        // pi^2 n / 2, where the slopes 2/pi and 2 have no common whole multiple.
        [InlineData("sin(2 x / pi) / sec(2 x + 1/2) = 0", "0, pi^2/2, -pi^2", "pi, pi/2")]
        // 2 pi n but for n = 0, where csc(x/pi) has no value; was { }. The members 4 pi n with
        // n other than 0 are roots too, and are lost with their pole at n = 0 by the check every
        // solve's roots pass: https://github.com/asc-community/AngouriMath/issues/2852
        [InlineData("sin(x/2) / csc(x/pi) = 0", "2 pi, -2 pi, 6 pi", "0, pi")]
        // pi n but for 3 pi n, where tan(x/3) is 0; was { }.
        [InlineData("sin(x) / tan(x/3) = 0", "pi, 2 pi, -pi, 4 pi", "0, 3 pi, -3 pi")]
        // 12 pi n and 6 pi/5 + 12 pi n / 5.
        [InlineData("sin(x/2) - sin(x/3) = 0", "0, 12 pi, -12 pi", "2 pi, 4 pi")]
        // pi + 4 pi n, -pi/3 + 4 pi n and 7 pi/3 + 4 pi n.
        [InlineData("sin(x/2) + cos(x) = 0", "pi, 5 pi, -pi/3, 7 pi/3", "3 pi, -pi")]
        public void Issue2882_TheRootsHaveTheArgumentsPeriod(string equation, string roots, string notRoots)
        {
            var answer = equation.ToEntity().Solve("x");
            foreach (var root in roots.Split(", "))
                Assert.True(answer.TryContains(root.ToEntity(), out var contains) && contains,
                    $"{root} is a root of {equation}, answered {answer}");
            foreach (var value in notRoots.Split(", "))
                Assert.False(answer.TryContains(value.ToEntity(), out var contains) && contains,
                    $"{value} is not a root of {equation}, answered {answer}");
        }
    }
}
