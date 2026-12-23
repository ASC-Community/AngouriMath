//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Collections.Generic;
using System.Linq;
using AngouriMath.Core;
using AngouriMath.Extensions;
using Xunit;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Set;

namespace AngouriMath.Tests.Algebra
{
    /// <summary>
    /// Over the reals a family of roots <c>c + k n</c>, with <c>k</c> real, whose <c>c</c> is not
    /// real has no real member, since every member has the imaginary part of <c>c</c>:
    /// <c>sin(x) = 2</c> was answered <c>union({ arcsin(2) + 2 pi n, pi - arcsin(2) + 2 pi n }, n in ZZ)</c>.
    /// https://github.com/asc-community/AngouriMath/issues/2792
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class OverTheRealsAFamilyThatIsNeverRealHasNoRootTest
    {
        private static Set OverTheReals(string equation)
        {
            using (MathS.Settings.Codomain.Set(Domain.Real))
                return equation.ToEntity().Solve("x");
        }

        [Theory]
        [InlineData("sin(x) = 2")]
        [InlineData("sin(x) = -7/2")]
        [InlineData("sin(x) = sqrt(5)")]
        [InlineData("sin(x) = pi")]
        [InlineData("cos(x) = 3")]
        [InlineData("cos(x) = -3/2")]
        [InlineData("sec(x) = 1/2")]
        [InlineData("cosec(x) = -1/3")]
        [InlineData("sin(2x + 1) = 3")]
        [InlineData("cos(x/2 - 1) = 5/4")]
        [InlineData("sin(x)^2 = 4")]
        [InlineData("sin(x)^2 = -5")]
        [InlineData("e^sin(x) = 10")]
        // Off the real line: sin and cos of a real x are real, and tan and cotan too.
        [InlineData("sin(x) = i")]
        [InlineData("cos(-3x + 2) = 1 + i")]
        [InlineData("tan(x) = 2i")]
        [InlineData("tan(x) = 1/2 i")]
        [InlineData("cotan(x) = 2i")]
        [InlineData("tan(2x + 1) = -3 + 2i")]
        // An arcsine is real where it has a value over the reals, from -pi/2 to pi/2.
        [InlineData("abs(arcsin(x)) = 2")]
        [InlineData("abs(arccos(x)) = 4")]
        [InlineData("arcsin(x)^2 = -1")]
        [InlineData("e^arcsin(x) = -1")]
        public void HasNoRealRoot(string equation)
            => Assert.Equal(Empty, OverTheReals(equation));

        /// <summary>
        /// An inverse trigonometric function is real where it has a value over the reals, so its modulus is it or its
        /// negative: <c>abs(arcsin(x)) = 1</c> was <c>{ sin(e^(i r)) provided r in RR and ... }</c>, real at no r but the
        /// whole multiples of pi. https://github.com/asc-community/AngouriMath/issues/3010
        /// </summary>
        [Theory]
        [InlineData("abs(arcsin(x)) = 1", new[] { -0.8414709848078965, 0.8414709848078965 })]
        [InlineData("abs(arccos(x)) = 1", new[] { 0.5403023058681398 })]
        [InlineData("abs(arcsec(x)) = 1", new[] { 1.8508157176809255 })]
        [InlineData("abs(arccosec(x)) = 1", new[] { -1.1883951057781212, 1.1883951057781212 })]
        [InlineData("abs(arcsin(x) - 1/4) = 1/2", new[] { -0.24740395925452294, 0.6816387600233342 })]
        [InlineData("abs(sqrt(arcsin(x))) = 1", new[] { 0.8414709848078965 })]
        public void TheModulusOfAnInverseTrigonometricFunction(string equation, double[] expected)
        {
            var roots = Assert.IsType<FiniteSet>(OverTheReals(equation)).Select(root => (double)root.EvalNumerical().RealPart).OrderBy(root => root).ToArray();
            Assert.Equal(expected.Length, roots.Length);
            foreach (var (root, value) in roots.Zip(expected, (root, value) => (root, value)))
                Assert.Equal(value, root, 12);
        }

        [Fact]
        public void SolveEquationHasNoRealRootEither()
        {
            Set solved;
            using (MathS.Settings.Codomain.Set(Domain.Real))
                solved = "sin(x) - 2".ToEntity().SolveEquation("x");
            Assert.Equal(Empty, solved);
        }

        /// <summary>
        /// A family whose members are real is answered as over the complex numbers. One through a name, as
        /// <c>sin(x) = a</c>'s, is provided where it is real: see <see cref="OverTheRealsAFamilyThroughANameIsRealTest"/>.
        /// </summary>
        [Theory]
        [InlineData("sin(x) = 1/2")]
        [InlineData("sin(x) = -1")]
        [InlineData("cos(3x - 2) = 1/3")]
        [InlineData("tan(x) = 2")]
        [InlineData("cotan(x) = -5")]
        [InlineData("sec(x) = 2")]
        public void AFamilyThatCanBeRealIsKept(string equation)
        {
            var overTheReals = OverTheReals(equation);
            Assert.True(overTheReals is IndexedUnionf or Unionf, overTheReals.ToString());
            Assert.Equal(equation.ToEntity().Solve("x"), overTheReals);
        }

        /// <summary>Only the family that is never real goes from an answer with another.</summary>
        [Fact]
        public void TheOtherRootsStay()
        {
            Assert.Equal(OverTheReals("sin(x) = 1/2"), OverTheReals("(sin(x) - 1/2)(cos(x) - 3) = 0"));
            Assert.Equal(new FiniteSet(1), OverTheReals("(x - 1)(sin(x) - 2) = 0"));
        }

        /// <summary>
        /// The same through a polynomial: <c>sin(x^2) = 3/2</c> was answered
        /// <c>sqrt(arcsin(3/2) + 2 pi n)</c> and its negative, a root of a number off the real line.
        /// https://github.com/asc-community/AngouriMath/issues/2811
        /// </summary>
        [Theory]
        [InlineData("sin(x^2) = 3/2")]
        [InlineData("sin(2x^2 - x) = 3/2")]
        [InlineData("cos(x^2 + x) = -2")]
        [InlineData("sin(-2x^2 + 2x) = 3/2")]
        [InlineData("cos(2x^2 + 2x) = 3")]
        public void Issue2811_ThroughAPolynomialHasNoRealRoot(string equation)
            => Assert.Equal(Empty, OverTheReals(equation));

        /// <summary>The distinct real members of an answer, at whole <c>n</c> from -20 to 20 in its index set, with <c>|x| &lt; bound</c>.</summary>
        private static List<double> RealMembers(Set answer, double bound)
        {
            var members = new List<double>();
            void Collect(Entity set)
            {
                switch (set)
                {
                    case FiniteSet finite:
                        foreach (var member in finite)
                        {
                            var value = member.Evaled;
                            if (value.IsNaN)
                                continue;
                            var number = Assert.IsAssignableFrom<Entity.Number.Complex>(value);
                            Assert.True(number.ImaginaryPart.IsZero, $"{member} is {number}, not real");
                            var re = number.RealPart.EDecimal.ToDouble();
                            if (System.Math.Abs(re) < bound)
                                members.Add(re);
                        }
                        break;
                    case Unionf(var left, var right):
                        Collect(left);
                        Collect(right);
                        break;
                    case IndexedUnionf indexed:
                        for (var n = -20; n <= 20; n++)
                            if (((Set)indexed.Over).Contains(n))
                                Collect(indexed.Body.Substitute(indexed.Var, n));
                        break;
                    default:
                        Assert.True(false, $"{set} is not a family of roots");
                        break;
                }
            }
            Collect(answer);
            members.Sort();
            // sqrt(0) and -sqrt(0) are one root.
            return members.Where((member, i) => i == 0 || member - members[i - 1] > 1e-12).ToList();
        }

        /// <summary>
        /// A family real only for some <c>n</c> is answered with those: <c>cos(x^2) = -1/2</c> is
        /// <c>x^2 = 2 pi/3 + 2 pi n</c>, from <c>n = 0</c>, and <c>x^2 = -2 pi/3 + 2 pi n</c>, from
        /// <c>n = 1</c>. Under 3 in size, the roots are the square roots of <c>2 pi/3</c>,
        /// <c>4 pi/3</c> and <c>8 pi/3</c>.
        /// </summary>
        [Fact]
        public void Issue2811_OnlyTheRealMembersOfAFamily()
        {
            var expected = new[] { 2.0 / 3, 4.0 / 3, 8.0 / 3 }.Select(q => System.Math.Sqrt(q * System.Math.PI))
                .SelectMany(r => new[] { r, -r }).OrderBy(r => r).ToList();
            var members = RealMembers(OverTheReals("cos(x^2) = -1/2"), 3);
            Assert.Equal(expected.Count, members.Count);
            for (var i = 0; i < expected.Count; i++)
                Assert.Equal(expected[i], members[i], 12);
        }

        /// <summary>
        /// Every member answered is real and a root, through a quadratic and with a negative leading
        /// coefficient: <c>sin(-x^2) = 1/2</c> has <c>x^2 = -pi/6 - 2 pi n</c>, real from <c>n = -1</c> down.
        /// The counts are of the real roots under the bound in size.
        /// </summary>
        [Theory]
        [InlineData("sin(x^2) = 1/2", "sin(x^2) - 1/2", 3, 8)]
        [InlineData("sin(-x^2) = 1/2", "sin(-x^2) - 1/2", 3, 4)]
        [InlineData("sin(2x^2 - x) = 1/2", "sin(2x^2 - x) - 1/2", 3, 12)]
        [InlineData("cos(x^2) = 1", "cos(x^2) - 1", 3, 3)]
        // sin(x) = (1 - sqrt(7))/2, and not (1 + sqrt(7))/2, whose family's constant is written
        // through the root of a negative number computed off the real line.
        [InlineData("cos(2x) + 2 sin(x) = -2", "cos(2x) + 2 sin(x) + 2", 8, 5)]
        public void Issue2811_EveryMemberIsARealRoot(string equation, string residual, double bound, int count)
        {
            var members = RealMembers(OverTheReals(equation), bound);
            Assert.Equal(count, members.Count);
            foreach (var member in members)
                Assert.True(System.Math.Abs(residual.ToEntity().Substitute("x", member).EvalNumerical().RealPart.EDecimal.ToDouble()) < 1e-9, $"{member}");
        }

        /// <summary>
        /// A family through the square root of a negative number: <c>e^(x sqrt(-2)) = 2</c> was answered
        /// <c>(ln(2) + 2 pi i n) / sqrt(-2)</c>, whose every member has the imaginary part <c>-ln(2) / sqrt(2)</c>.
        /// The slope <c>2 pi i / sqrt(-2)</c> is real, and was not read so.
        /// https://github.com/asc-community/AngouriMath/issues/3010
        /// </summary>
        [Theory]
        [InlineData("e^(x * sqrt(-2)) = 2")]
        [InlineData("e^(x * sqrt(-2)) = -2")]
        [InlineData("e^(x * sqrt(-2) + 1) = 2")]
        [InlineData("2^(x * sqrt(-3)) = 5")]
        [InlineData("sinh(x * sqrt(-2)) = 1/2")]
        [InlineData("cos(x * sqrt(-2)) = 1/2")]
        [InlineData("cosh(x * sqrt(-2)) = 3")]
        // A line with a slope off the real line is real at one n, here not a whole one: e^(x + i) = (1 + sqrt(-3)) / 2 is
        // i pi/3 + 2 pi i n - i, real at n = (1 - pi/3) / (2 pi). It was left unsolved, the argument of the logarithm being
        // read through sqrt(-3).
        [InlineData("e^(x + i) = (1 + sqrt(-3)) / 2")]
        [InlineData("cosh(x * (1 + i)) = 1/2")]
        [InlineData("cosh(x + i) = 1/2")]
        public void Issue3010_ThroughTheRootOfANegativeNumberHasNoRealRoot(string equation)
            => Assert.Equal(Empty, OverTheReals(equation));

        /// <summary>
        /// And one whose members are real keeps them: <c>e^(x sqrt(-2)) = 1</c> is <c>sqrt(2) pi n</c>, and
        /// <c>cosh(x sqrt(-2)) = 1/2</c>, which is <c>cos(sqrt(2) x) = 1/2</c>, is <c>(&#177;pi/3 + 2 pi n) / sqrt(2)</c>.
        /// </summary>
        [Theory]
        [InlineData("e^(x * sqrt(-2)) = 1", "e^(x * sqrt(-2)) - 1", 10, 5)]
        [InlineData("cosh(x * sqrt(-2)) = 1/2", "cosh(x * sqrt(-2)) - 1/2", 5, 4)]
        public void Issue3010_ThroughTheRootOfANegativeNumberKeepsTheRealMembers(string equation, string residual, double bound, int count)
        {
            var members = RealMembers(OverTheReals(equation), bound);
            Assert.Equal(count, members.Count);
            foreach (var member in members)
                Assert.True(residual.ToEntity().Substitute("x", member).EvalNumerical().Abs().EDecimal.ToDouble() < 1e-9, $"{member}");
        }

        /// <summary>And at a whole n, the one real member: e^(x + i pi/3) = (1 + sqrt(-3)) / 2 is 2 pi i n, real at n = 0.</summary>
        [Fact]
        public void Issue3010_TheOneRealMemberOfALineIsAnswered()
            => Assert.Equal(new FiniteSet(0), OverTheReals("e^(x + i * pi / 3) = (1 + sqrt(-3)) / 2"));

        [Fact]
        public void Issue3010_OverTheComplexNumbersTheFamilyThroughTheRootOfANegativeNumberIsAnswered()
            => Assert.IsType<IndexedUnionf>("e^(x * sqrt(-2)) = 2".ToEntity().Solve("x"));

        /// <summary>Over the complex numbers, the default, the family is still answered.</summary>
        [Fact]
        public void OverTheComplexNumbersTheFamilyIsAnswered()
            => Assert.IsType<IndexedUnionf>("sin(x) = 2".ToEntity().Solve("x"));
    }
}
