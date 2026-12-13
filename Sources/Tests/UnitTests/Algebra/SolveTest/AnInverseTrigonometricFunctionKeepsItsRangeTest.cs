//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath;
using AngouriMath.Extensions;
using System.Linq;
using Xunit;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Set;

namespace AngouriMath.Tests.Algebra.SolveTest
{
    /// <summary>
    /// <c>f(g(x)) = c</c> with <c>g</c> an inverse trigonometric function is <c>g(x) = w</c> for each
    /// <c>w</c> of a family the outer function brings, and only the members of that family that are
    /// values of <c>g</c> give roots. <c>tan(arcsin(x)) = 1</c> was <c>sin(pi/4 + pi n)</c>, whose odd
    /// members are <c>-sqrt(2)/2</c>, where the tangent is -1; <c>sin(arctan(x)) = 1</c> was
    /// <c>tan(pi/2 + 2 pi n)</c>, which has no value. And a family whose member at 0 is out of the
    /// range was dropped whole, its other members with it: <c>tan(arccos(x)) = -1</c> was <c>{ }</c>.
    /// The ranges, measured: arcsin and arccosec <c>[-pi/2; pi/2]</c>, arccos and arcsec
    /// <c>[0; pi]</c>, arctan <c>(-pi/2; pi/2)</c>, arccotan <c>(-pi/2; pi/2]</c>; arccotan and
    /// arccosec are never 0, and arcsec never <c>pi/2</c>.
    /// https://github.com/asc-community/AngouriMath/issues/2711
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class AnInverseTrigonometricFunctionKeepsItsRangeTest
    {
        private static Set Solve(string statement) => statement.ToEntity().Solve("x");

        [Theory]
        [InlineData("tan(arcsin(x)) = 1", "sqrt(2)/2")]
        [InlineData("tan(arccos(x)) = 1", "sqrt(2)/2")]
        [InlineData("tan(arcsin(x)) = 1/2", "1/sqrt(5)")]
        [InlineData("tan(arccos(x)) = 1/2", "2/sqrt(5)")]
        [InlineData("tan(arccos(x)) = -1", "-sqrt(2)/2")]
        [InlineData("cotan(arccos(x)) = -1", "-sqrt(2)/2")]
        [InlineData("tan(arcsec(x)) = 1", "sqrt(2)")]
        [InlineData("tan(arcsec(x)) = -1", "-sqrt(2)")]
        [InlineData("sin(arcsin(x)) = 1/2", "1/2")]
        [InlineData("sin(arctan(x)) = 1/2", "1/sqrt(3)")]
        [InlineData("sin(2 arccos(x)) = -1/2", "-cos(pi/12)", "-cos(5pi/12)")]
        [InlineData("cos(arccotan(x)) = 0", "0")]
        [InlineData("tan(arccos(x)) = 0", "1", "-1")]
        [InlineData("sec(arcsin(x)) = 2", "sqrt(3)/2", "-sqrt(3)/2")]
        public void OnlyTheMembersInTheRangeAreRoots(string equation, params string[] roots)
        {
            var solved = Solve(equation);
            var listed = Assert.IsType<FiniteSet>(solved);
            Assert.Equal(roots.Length, listed.Count);
            foreach (var root in roots)
                Assert.True(listed.Any(member => ((Entity.Number.Complex)(member - root.ToEntity()).EvalNumerical()).Abs() < 1e-20),
                    $"{root} is a root of {equation}, missing from {solved.Stringize()}");
        }

        [Theory]
        [InlineData("sin(arctan(x)) = 1")]
        [InlineData("cos(arctan(x)) = 0")]
        [InlineData("sin(arccotan(x)) = 0")]
        [InlineData("cosec(arccotan(x)) = -1")]
        [InlineData("cos(arcsec(x)) = 0")]
        [InlineData("tan(arccotan(x)) = 0")]
        public void NoMemberIsInTheRange(string equation)
            => Assert.Equal(Empty, Solve(equation));

        /// <summary>The row of a system takes the member too.</summary>
        [Fact]
        public void ASystemTakesTheMember()
        {
            var rows = MathS.Equations("arcsin(x) - y", "tan(y) - 1").Solve("x", "y");
            Assert.NotNull(rows);
            Assert.Equal(1, rows!.RowCount);
            Assert.Equal("sqrt(2) / 2".ToEntity().Evaled, rows[0, 0].Evaled);
            Assert.Equal(MathS.pi / 4, rows[0, 1].InnerSimplified);
        }
    }
}
