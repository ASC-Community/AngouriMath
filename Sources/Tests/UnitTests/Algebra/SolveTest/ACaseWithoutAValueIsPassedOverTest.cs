//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Extensions;
using Xunit;

namespace AngouriMath.Tests.Algebra.SolveTest
{
    /// <summary>
    /// A case of a piecewise whose condition has no value at a point is not taken there, and the cases after it are
    /// read: <c>piecewise(1 provided 1/x > 0, x)</c> is 0 at 0.
    /// https://github.com/asc-community/AngouriMath/issues/3176
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class ACaseWithoutAValueIsPassedOverTest
    {
        [Theory]
        [InlineData("piecewise(1 provided 1/x > 0, x) = 0", "{0}")]
        [InlineData("piecewise(1 provided 1/x > 1, x (x - 2)) = 0", "{0, 2}")]
        [InlineData("piecewise(1 provided 1/x > 1, x (x - 2)) >= 0", "(-oo; 1) \\/ [2; +oo)")]
        [InlineData("piecewise(1 provided ln(x) > 0, x + 1) = 0", "{-1}")]
        [InlineData("piecewise(1 provided sqrt(x) > 2, x^2 - 9) = 0", "{3, -3}")]
        [InlineData("piecewise(1 provided x > 0, x^2 + 1) = 0", "{i, -i}")]
        [InlineData("piecewise(x - 2 provided 1/x > 0, x + 3 provided x < 0, x) = 0", "{2, -3, 0}")]
        [InlineData("piecewise(1 provided 1/x > 1, x + 1) > 0", "(-1; +oo)")]
        [InlineData("piecewise(x^2 - 1 provided x > 0, x^2 - 4) > 0", "(1; +oo) \\/ (-oo; -2)")]
        [InlineData("piecewise(1 provided x > 0, x - 1) = 0", "{}")]
        public void IsSolved(string statement, string expected)
            => Assert.Equal(expected.ToEntity(), statement.ToEntity().Solve("x"));

        [Theory]
        [InlineData("piecewise(1 provided y > 0, x) = 0", "i", "{0}")]
        [InlineData("piecewise(1 provided y > 0, x) = 0", "1", "{}")]
        [InlineData("piecewise(1 provided y > 0, x) = 0", "-1", "{0}")]
        [InlineData("piecewise(1 provided x > y, x^2 - 1) = 0", "i", "{1, -1}")]
        public void AConditionOnAnotherNameIsPassedOverWhereItHasNoValue(string statement, string y, string expected)
            => Assert.Equal(expected.ToEntity(), ((Entity)statement.ToEntity().Solve("x")).Substitute("y", y.ToEntity()).Evaled);
    }
}
