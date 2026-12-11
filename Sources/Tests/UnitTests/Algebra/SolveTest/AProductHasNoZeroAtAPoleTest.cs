//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Extensions;
using Xunit;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Set;

namespace AngouriMath.Tests.Algebra
{
    /// <summary>
    /// A product is zero where one factor is zero and the others have a value, and that holds for a
    /// family of roots member by member: <c>tan(x) cos(x) = 0</c> was answered with
    /// <c>pi/2 + 2 pi n</c> beside <c>pi n</c>, and the tangent has no value at any of those.
    /// https://github.com/asc-community/AngouriMath/issues/2852
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class AProductHasNoZeroAtAPoleTest
    {
        private static bool Contains(Set answer, string value)
        {
            Assert.True(answer.TryContains(value.ToEntity(), out var contains), $"{value} in {answer} is not decided");
            return contains;
        }

        [Theory]
        // Every member of pi/2 + 2 pi n and -pi/2 + 2 pi n is a pole of tan, sec or 1/cos.
        [InlineData("tan(x) cos(x) = 0", "0, pi, -pi, 2 pi", "pi/2, -pi/2, 3 pi/2, 5 pi/2")]
        [InlineData("tan(x)^2 cos(x)^2 = 0", "0, pi, -2 pi", "pi/2, -pi/2, 3 pi/2")]
        [InlineData("tan(x) sqrt(cos(x)) = 0", "0, pi, -pi", "pi/2, -pi/2, 3 pi/2")]
        [InlineData("tan(2 x) cos(2 x) = 0", "0, pi/2, -pi/2", "pi/4, -pi/4, 3 pi/4")]
        [InlineData("cot(x) sin(x) = 0", "pi/2, -pi/2", "0, pi, -pi")]
        // Only n = 0 of 2 pi n is a pole of ln, and of 1/x.
        [InlineData("ln(x) sin(x) = 0", "1, pi, 2 pi, -2 pi, -pi", "0")]
        [InlineData("sin(x) (1/x) = 0", "pi, 2 pi, -2 pi, 4 pi", "0")]
        // The members (pi n - pi)/3 with n = 1 modulo 3 are the poles pi k of csc(-x).
        [InlineData("csc(-x) tan(3 x + pi) = 0", "pi/3, 2 pi/3, -pi/3, 4 pi/3", "0, pi, -pi, 2 pi")]
        // pi + 2 pi n is a pole of tan(x/2) at every member.
        [InlineData("sin(x) tan(x/2) = 0", "0, 2 pi, -2 pi", "pi, -pi, 3 pi")]
        public void Issue2852_NoRootAtAPole(string equation, string roots, string poles)
        {
            var answer = equation.ToEntity().Solve("x");
            foreach (var root in roots.Split(", "))
                Assert.True(Contains(answer, root), $"{root} should be a root of {equation}, answered {answer}");
            foreach (var pole in poles.Split(", "))
                Assert.False(Contains(answer, pole), $"{pole} is a pole of {equation}, answered {answer}");
        }

        [Theory]
        [InlineData("sec(x) cos(x) = 0")]
        [InlineData("tan(x) cot(x) = 0")]
        public void Issue2852_EveryZeroIsAPole(string equation)
            => Assert.Equal(Empty, equation.ToEntity().Solve("x"));
    }
}
