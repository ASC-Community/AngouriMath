//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Linq;
using AngouriMath;
using AngouriMath.Extensions;
using Xunit;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Set;

namespace AngouriMath.Tests.Algebra.SolveTest
{
    /// <summary>
    /// <c>arcsin(x) = a</c> has the root <c>sin(a)</c> only where <c>a</c> is a value of arcsin, and
    /// it was answered <c>{ sin(a) }</c> for every <c>a</c>: at <c>a = 2</c> that is <c>sin(2)</c>,
    /// whose arcsin is <c>pi - 2</c>. A number on the right was checked against the range; a symbol
    /// was not. The same for arccos, arctan, arccotan, arcsec and arccosec. The ranges, measured:
    /// arcsin <c>[-pi/2; pi/2]</c>, below the real line at <c>pi/2</c> (<c>arcsin(2) = pi/2 - 1.317i</c>)
    /// and above it at <c>-pi/2</c>; arccos <c>[0; pi]</c>, above at 0 (<c>arccos(2) = 1.317i</c>) and
    /// below at pi; arctan <c>(-pi/2; pi/2)</c>, above at <c>pi/2</c> and below at <c>-pi/2</c>; arccotan
    /// as arctan, with <c>pi/2</c> and without 0.
    /// https://github.com/asc-community/AngouriMath/issues/2937
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class AnInverseTrigonometricFunctionOfASymbolTest
    {
        private static Set Solve(string equation) => equation.ToEntity().Solve("x");

        /// <summary>
        /// The root holds exactly where its condition does: inside the range, on an edge, and outside,
        /// on the real line and off it. Where it holds, it is a root.
        /// </summary>
        [Theory]
        [InlineData("arcsin(x) = a", "1/2", true)]
        [InlineData("arcsin(x) = a", "pi/2", true)]
        [InlineData("arcsin(x) = a", "-pi/2", true)]
        [InlineData("arcsin(x) = a", "2", false)]
        [InlineData("arcsin(x) = a", "-5/2", false)]
        [InlineData("arcsin(x) = a", "1/2 + i", true)]
        [InlineData("arcsin(x) = a", "pi/2 - i", true)]
        [InlineData("arcsin(x) = a", "pi/2 + i", false)]
        [InlineData("arcsin(x) = a", "2 + i", false)]
        [InlineData("arccos(x) = a", "3", true)]
        [InlineData("arccos(x) = a", "0", true)]
        [InlineData("arccos(x) = a", "-1", false)]
        [InlineData("arccos(x) = a", "4", false)]
        [InlineData("arccos(x) = a", "i", true)]
        [InlineData("arccos(x) = a", "-i", false)]
        [InlineData("arctan(x) = a", "3/2", true)]
        [InlineData("arctan(x) = a", "2", false)]
        [InlineData("arctan(x) = a", "-5/2", false)]
        [InlineData("arctan(x) = a", "pi/2 + i", true)]
        [InlineData("arctan(x) = a", "pi/2 - i", false)]
        [InlineData("arccotan(x) = a", "3/2", true)]
        [InlineData("arccotan(x) = a", "-3/2", true)]
        [InlineData("arccotan(x) = a", "pi/2", true)]
        [InlineData("arccotan(x) = a", "2", false)]
        [InlineData("arccotan(x) = a", "0", false)]
        [InlineData("arccotan(x) = a", "pi/2 - i", false)]
        [InlineData("arcsin(2 x + 1) = a", "1", true)]
        [InlineData("arcsin(2 x + 1) = a", "3", false)]
        public void TheRootHoldsWhereItsConditionDoes(string equation, string value, bool holds)
        {
            var root = Assert.IsType<Providedf>(Assert.Single(Assert.IsType<FiniteSet>(Solve(equation))));
            var at = value.ToEntity();
            Assert.Equal(Boolean.Create(holds), root.Predicate.Substitute("a", at).EvalBoolean());
            if (!holds)
                return;
            var lhs = equation.Split('=')[0].ToEntity();
            var residual = (lhs.Substitute("x", root.Expression.Substitute("a", at)) - at).EvalNumerical();
            Assert.True(Number.Abs(residual).EDecimal.CompareTo(PeterO.Numbers.EDecimal.FromString("1e-30")) < 0,
                $"{equation} at a = {value}: the residual is {residual}");
        }

        /// <summary>A value shown outside the range has no root at any <c>a</c>.</summary>
        [Theory]
        [InlineData("arcsin(x) = abs(a) + 2")]
        [InlineData("arcsin(x) = -abs(a) - 2")]
        [InlineData("arccos(x) = -abs(a) - 1")]
        [InlineData("arccos(x) = abs(a) + 4")]
        [InlineData("arctan(x) = abs(a) + 2")]
        [InlineData("arccotan(x) = -abs(a) - 2")]
        [InlineData("arcsec(x) = abs(a) + 4")]
        [InlineData("arccosec(x) = abs(a) + 2")]
        public void AValueOutsideTheRangeHasNoRoot(string equation)
            => Assert.Equal(Empty, Solve(equation));

        /// <summary>A value of the same function is in its range, and its root stays unconditional.</summary>
        [Theory]
        [InlineData("arcsin(x) = arcsin(a)")]
        [InlineData("arccos(x) = arccos(a)")]
        [InlineData("arctan(x) = arctan(a)")]
        [InlineData("arccotan(x) = arccotan(a)")]
        public void AValueOfTheSameFunctionIsInItsRange(string equation)
            => Assert.IsNotType<Providedf>(Assert.Single(Assert.IsType<FiniteSet>(Solve(equation))));

        /// <summary>
        /// A real value shown on one side of an end is stated against the other end only:
        /// <c>abs(a)</c> is never below 0.
        /// </summary>
        [Theory]
        [InlineData("arccos(x) = abs(a)", "cos(abs(a)) provided abs(a) <= pi")]
        [InlineData("arcsin(x) = abs(a)", "sin(abs(a)) provided abs(a) <= 1/2 * pi")]
        public void WhatIsShownIsNotStated(string equation, string root)
            => Assert.Equal(root.ToEntity().InnerSimplified, Assert.Single(Assert.IsType<FiniteSet>(Solve(equation))).InnerSimplified);

        /// <summary>
        /// A family whose real part is the same at every member, a line with an imaginary slope in
        /// a parameter of the solve, is decided once: <c>e ^ arctan(x) = e</c> is
        /// <c>arctan(x) = 1 + 2 pi i n</c>, whose real part 1 is inside arctan's range at every
        /// <c>n</c>, so every member is a root and none is conditioned.
        /// </summary>
        [Theory]
        [InlineData("e^(arctan(x)) = e", "union({ tan(1 + 2 * pi * i * n) }, n in ZZ)")]
        [InlineData("e^(arctan(x)) = 2", "union({ tan(ln(2) + 2 * pi * i * n) }, n in ZZ)")]
        [InlineData("cosh(arctan(x)) = 2", "union({ tan(ln((4 - 2 * sqrt(3)) / 2) + 2 * pi * i * n), tan(ln((4 + 2 * sqrt(3)) / 2) + 2 * pi * i * n) }, n in ZZ)")]
        public void AFamilyWithOneRealPartIsDecidedOnce(string equation, string expected)
        {
            var solved = Solve(equation);
            Assert.DoesNotContain(solved.Nodes, node => node is Providedf);
            Assert.Equal(expected, solved.Stringize());
        }

        /// <summary>
        /// A family whose real part moves stays conditioned: <c>abs(arctan(x)) = 2</c> is
        /// <c>arctan(x) = 2 e ^ (i r)</c>, and at <c>r = 0.3</c> its real part, 1.91, is past
        /// <c>pi/2</c>.
        /// </summary>
        [Fact]
        public void AFamilyWhoseRealPartMovesStaysConditioned()
            => Assert.Contains(Solve("abs(arctan(x)) = 2").Nodes, node => node is Providedf);

        /// <summary>
        /// A family on the one point a function leaves out loses that member only:
        /// <c>e ^ arccotan(x) = 1</c> is <c>arccotan(x) = 2 pi i n</c>, and <c>cotan(2 pi i n)</c> is a
        /// root at every <c>n</c> but 0, where the cotangent has no value; arccotan(cotan(2 pi i)) is
        /// 2 pi i. Its real part, 0, is arccotan's left-out point, and the family was ruled out whole.
        /// arccosec leaves out 0 the same way. https://github.com/asc-community/AngouriMath/issues/2946
        /// </summary>
        [Theory]
        [InlineData("e^(arccotan(x)) = 1")]
        [InlineData("cosh(arccotan(x)) = 1")]
        [InlineData("e^(2 * arccotan(x)) = 1")]
        [InlineData("e^(arccotan(x) / 2) = 1")]
        [InlineData("e^(arccosec(x)) = 1")]
        public void AFamilyOnTheLeftOutPointLosesOneMember(string equation)
        {
            var solved = Solve(equation);
            var root = Assert.IsType<Providedf>(Assert.Single(solved.Nodes.OfType<FiniteSet>().SelectMany(set => set)));
            var n = Assert.Single(root.Vars.Distinct());
            Assert.Equal(Boolean.False, root.Predicate.Substitute(n, 0).EvalBoolean());
            var lhs = equation.Split('=')[0].ToEntity();
            foreach (var k in new[] { -2, -1, 1, 2 })
            {
                Assert.Equal(Boolean.True, root.Predicate.Substitute(n, k).EvalBoolean());
                var residual = (lhs.Substitute("x", root.Expression.Substitute(n, k).EvalNumerical()) - 1).EvalNumerical();
                Assert.True(Number.Abs(residual).EDecimal.CompareTo(PeterO.Numbers.EDecimal.FromString("1e-30")) < 0,
                    $"{equation} at n = {k}: the residual is {residual}");
            }
        }

        /// <summary>
        /// But a real line on the left-out point has no root: <c>e ^ (i arccotan(x)) = 1</c> is
        /// <c>arccotan(x) = 2 pi n</c>, and of its members only 0 is between <c>-pi/2</c> and
        /// <c>pi/2</c>, the one point arccotan leaves out. https://github.com/asc-community/AngouriMath/issues/2946
        /// </summary>
        [Fact]
        public void ARealLineOnTheLeftOutPointHasNoRoot()
            => Assert.Equal(Empty, Solve("e^(i * arccotan(x)) = 1"));
    }
}
