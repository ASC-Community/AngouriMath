//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Collections.Generic;
using System.Linq;
using AngouriMath;
using AngouriMath.Extensions;
using Xunit;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Number;

namespace AngouriMath.Tests.Algebra
{
    /// <summary>
    /// <c>x^p = v</c> was answered with the principal preimage <c>v^(1/p)</c> alone where the
    /// exponent is a number but not a rational, or a rational with a value that is not a number.
    /// The preimages are <c>e^((ln(v) + 2 pi i k)/p)</c> for each whole <c>k</c> that makes the
    /// logarithm principal: <c>x^pi = 2</c> has three, <c>x^i = 2</c> one for every <c>k</c>, and
    /// <c>x^(3/2) = a</c> at <c>a = -1</c> two, neither of them <c>a^(2/3)</c>, which the evaluator
    /// takes as the real root, 1. Each member here is checked by substitution, and the members
    /// that hold are counted against the preimages there are.
    /// <a href="https://github.com/asc-community/AngouriMath/issues/2943">#2943</a>
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class PowerPreimagesBeyondThePrincipalTest
    {
        private static readonly Variable x = MathS.Var("x");

        /// <summary>The members of <paramref name="answer"/>, each family at its members for n from -2 to 2.</summary>
        private static IEnumerable<Entity> Members(Entity answer)
        {
            switch (answer)
            {
                case Set.FiniteSet finite:
                    foreach (var member in finite)
                        yield return member;
                    break;
                case Set.Unionf(var left, var right):
                    foreach (var member in Members(left).Concat(Members(right)))
                        yield return member;
                    break;
                case Set.IndexedUnionf(var index, var over, var body):
                    Assert.Equal(MathS.Sets.Z, over);
                    for (var n = -2; n <= 2; n++)
                        foreach (var member in Members(body.Substitute(index, n)))
                            yield return member;
                    break;
                default:
                    Assert.True(false, $"{answer} is not a set of members");
                    break;
            }
        }

        /// <summary>
        /// The members of the answer to <paramref name="equation"/> that hold at the values
        /// <paramref name="at"/> gives its symbols, each checked to be a root there.
        /// </summary>
        private static List<Complex> Roots(string equation, string at = "")
        {
            var eq = Assert.IsType<Equalsf>(equation.ToEntity());
            Entity Put(Entity e)
            {
                foreach (var assignment in at.Split(", ", System.StringSplitOptions.RemoveEmptyEntries))
                {
                    var parts = assignment.Split(" = ");
                    e = e.Substitute(parts[0], parts[1].ToEntity());
                }
                return e;
            }
            var roots = new List<Complex>();
            foreach (var member in Members(eq.Solve(x)))
            {
                var root = Put(member);
                if (root is Providedf(var expression, var condition))
                {
                    if (condition.Simplify().EvalBoolean() != Boolean.True)
                        continue;
                    root = expression;
                }
                var value = Assert.IsAssignableFrom<Complex>(root.EvalNumerical());
                var right = Assert.IsAssignableFrom<Complex>(Put(eq.Right).EvalNumerical());
                var left = Assert.IsAssignableFrom<Complex>(Put(eq.Left).Substitute(x, value).EvalNumerical());
                var scale = System.Math.Max(1, right.Abs().EDecimal.ToDouble());
                Assert.True(((Complex)(left - right).EvalNumerical()).Abs().EDecimal.ToDouble() < 1e-20 * scale,
                    $"{member} at {at} is {value}, whose power is {left}, not {right}");
                Assert.DoesNotContain(roots, other => ((Complex)(other - value).EvalNumerical()).Abs().EDecimal.ToDouble() < 1e-15);
                roots.Add(value);
            }
            return roots;
        }

        /// <summary>
        /// A real exponent that is not rational has about <c>|p|</c> preimages of a number, the
        /// <c>k</c> with <c>(arg(v) + 2 pi k)/p</c> in <c>(-pi; pi]</c>; and an exponent off the
        /// real line with a real part as many as <c>1/Re(1/p)</c>.
        /// </summary>
        [Theory]
        [InlineData("x^pi = 2", 3)]
        [InlineData("x^pi = -2", 4)]
        [InlineData("x^pi = 1", 3)]
        [InlineData("x^(-pi) = 2", 3)]
        [InlineData("x^(-pi) = -3", 4)]
        [InlineData("x^(1/pi) = 2", 1)]
        [InlineData("x^(1/pi) = -2", 0)]
        [InlineData("x^sqrt(2) = -1", 2)]
        [InlineData("x^e = 2 + i", 3)]
        [InlineData("x^(10 * pi) = 2", 31)]
        [InlineData("x^(1 + i) = 2", 2)]
        [InlineData("x^(3 * i - 2) = 5", 6)]
        [InlineData("(x + 1)^pi = 2", 3)]
        [InlineData("2 * x^pi + 1 = 5", 3)]
        public void ANumberHasEveryPreimage(string equation, int count)
            => Assert.Equal(count, Roots(equation).Count);

        /// <summary>
        /// An imaginary exponent has the preimages <c>v^(1/p) e^(2 pi k/b)</c> for every whole
        /// <c>k</c> where <c>-ln|v|/b</c> is in <c>(-pi; pi]</c>, and none elsewhere.
        /// </summary>
        [Theory]
        [InlineData("x^i = 2")]
        [InlineData("x^i = -1")]
        [InlineData("x^(-i) = 2")]
        [InlineData("x^(2 * i) = 3")]
        public void AnImaginaryExponentHasAFamily(string equation)
        {
            Assert.IsType<Set.IndexedUnionf>(equation.ToEntity().Solve("x"));
            Assert.Equal(5, Roots(equation).Count);
        }

        [Theory]
        [InlineData("x^i = e^10")]
        [InlineData("x^(-i) = e^(-4)")]
        public void AnImaginaryExponentCanHaveNone(string equation)
            => Assert.Empty(Roots(equation));

        /// <summary>
        /// With a value that is not a number, each <c>k</c> is a preimage in a sector of
        /// <c>arg(v)</c>; where the evaluator takes the real root of a negative base, the negative
        /// reals are preimages of their own, <c>(-8)^(5/3) = -32</c>.
        /// </summary>
        [Theory]
        [InlineData("x^(3/2) = a", "a = -1", 2)]
        [InlineData("x^(3/2) = a", "a = 1", 1)]
        [InlineData("x^(3/2) = a", "a = i", 1)]
        [InlineData("x^(3/2) = a", "a = -i", 2)]
        [InlineData("x^(3/2) = a", "a = -1 - i", 2)]
        [InlineData("x^(3/2) = a", "a = 0", 1)]
        [InlineData("x^(5/2) = a", "a = 1", 3)]
        [InlineData("x^(5/2) = a", "a = -1", 2)]
        [InlineData("x^(7/2) = a", "a = -1", 4)]
        [InlineData("x^(4/3) = a", "a = -16", 2)]
        [InlineData("x^(4/3) = a", "a = 16", 2)]
        [InlineData("x^(5/3) = a", "a = -32", 3)]
        [InlineData("x^(5/3) = a", "a = i", 2)]
        [InlineData("x^(7/3) = a", "a = 1", 3)]
        [InlineData("x^(-3/2) = a", "a = -1", 2)]
        [InlineData("x^(-5/3) = a", "a = -1", 3)]
        [InlineData("x^(11/3) = a", "a = -1", 5)]
        [InlineData("x^pi = a", "a = 2", 3)]
        [InlineData("x^pi = a", "a = -2", 4)]
        [InlineData("x^(-pi) = a", "a = i", 3)]
        [InlineData("(x + 1)^(3/2) = a", "a = -1", 2)]
        public void ASymbolHasEveryPreimageInItsSector(string equation, string at, int count)
            => Assert.Equal(count, Roots(equation, at).Count);

        /// <summary>
        /// At the edge of the sector of <c>x^(2/3)</c> the candidate <c>a^(3/2)</c> is a negative
        /// real, whose power the evaluator takes as the real root: <c>(e^(2 pi i/3))^(3/2)</c> is
        /// <c>-1</c>, and <c>(-1)^(2/3)</c> is 1. So the edge is not in the sector.
        /// </summary>
        [Theory]
        [InlineData("x^(2/3) = a", "e^(2/3 * pi * i)")]
        [InlineData("x^(-2/3) = a", "e^(-2/3 * pi * i)")]
        [InlineData("x^(1/3) = a", "e^(1/3 * pi * i)")]
        public void TheEdgeOfARealRootSectorIsNoPreimage(string equation, string at)
        {
            var first = Assert.IsType<Providedf>(Assert.IsType<Set.FiniteSet>(equation.ToEntity().Solve("x")).First());
            Assert.Equal(Boolean.False, first.Predicate.Substitute("a", at.ToEntity()).Simplify().EvalBoolean());
        }

        /// <summary>The family of a trigonometric equation keeps the preimages beyond the principal.</summary>
        [Fact]
        public void AFamilyKeepsThemAtEachMember()
            => Assert.Equal(14, Roots("sin(x^(3/2)) = 0").Count);

        /// <summary>More preimages than are listed leave the equation unsolved: <c>x^(101/2) = 1</c> has 51.</summary>
        [Theory]
        [InlineData("x^(101/2) = 1")]
        [InlineData("x^(200 * pi) = 2")]
        public void TooManyPreimagesAreUnsolved(string equation)
            => Assert.IsType<Set.ConditionalSet>(equation.ToEntity().Solve("x"));

        /// <summary>An exponent off the real line puts a condition on |v| as well: unsolved.</summary>
        [Theory]
        [InlineData("x^i = a")]
        [InlineData("x^(1 + 2 * i) = a")]
        public void AComplexExponentWithASymbolIsUnsolved(string equation)
            => Assert.IsType<Set.ConditionalSet>(equation.ToEntity().Solve("x"));

        /// <summary>
        /// Over the reals a positive base has the one positive power, and a negative base a real one
        /// only where the evaluator takes its real root: <c>x^(3/2) = a</c> has no real root at
        /// <c>a = -1</c>, where <c>a^(2/3)</c> was answered, which is 1.
        /// </summary>
        [Theory]
        [InlineData("x^(3/2) = a", "a = -1", 0)]
        [InlineData("x^(3/2) = a", "a = 4", 1)]
        [InlineData("x^(4/3) = a", "a = -16", 0)]
        [InlineData("x^(4/3) = a", "a = 16", 2)]
        [InlineData("x^(5/3) = a", "a = -32", 1)]
        [InlineData("x^pi = a", "a = -2", 0)]
        [InlineData("x^pi = 2", "", 1)]
        [InlineData("x^i = 2", "", 0)]
        public void OverTheRealsOnlyTheRealPreimages(string equation, string at, int count)
        {
            using var _ = MathS.Settings.Codomain.Set(AngouriMath.Core.Domain.Real);
            Assert.Equal(count, Roots(equation, at).Count);
        }
    }
}
