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
    /// Over the reals, a root <c>(v + i m)^(1/q)</c>, with <c>v</c> and <c>m</c> polynomials in <c>a</c>, is
    /// real only at the real zeros of <c>m</c>, and was answered with no condition:
    /// <c>x^3 = a^2 + 1/2 + i a</c> was <c>{ (a^2 + 1/2 + i a)^(1/3) }</c>, <c>0.9475 + 0.1881i</c> at
    /// <c>a = 1/2</c>. It is answered at those zeros, <c>{ (1/2)^(1/3) provided a = 0 }</c>.
    /// https://github.com/asc-community/AngouriMath/issues/3008
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class OverTheRealsARootRealAtFinitelyManyValuesTest
    {
        private static Set Solved(string equation, Domain codomain)
        {
            using (MathS.Settings.Codomain.Set(codomain))
                return equation.ToEntity().Solve("x");
        }

        private static Set SolvedAsAnEquation(string equation, Domain codomain)
        {
            using (MathS.Settings.Codomain.Set(codomain))
                return equation.ToEntity().SolveEquation("x");
        }

        /// <summary>The real values of the members of <paramref name="roots"/> whose conditions hold at <paramref name="a"/>.</summary>
        private static List<double> RealValuesAt(Set roots, Entity a)
        {
            var values = new List<double>();
            foreach (var member in Assert.IsType<FiniteSet>(roots))
            {
                var body = member;
                var holds = true;
                for (; body is Providedf(var expression, var predicate); body = expression)
                {
                    var decided = predicate.Substitute("a", a).Simplify().Evaled;
                    Assert.True(decided is Boolean, $"{member} has the condition {decided} at a = {a}");
                    holds &= decided == Boolean.True;
                }
                if (!holds)
                    continue;
                var value = Assert.IsAssignableFrom<Number.Complex>(body.Substitute("a", a).EvalNumerical());
                Assert.True(value.ImaginaryPart.IsZero, $"{member} is {value} at a = {a}");
                values.Add((double)value.RealPart);
            }
            return values;
        }

        /// <summary>
        /// The real roots at each <c>a</c>, where <c>m</c> is 0, and none at the others: <c>x^3 = 1/2</c> at
        /// <c>a = 0</c>; <c>x^3 = 1/4 - 1</c> there for <c>x^3 + 1 = (a^2 + 1/2 + i a)^2</c>; <c>x^3 = 5/2</c> at
        /// <c>a = &#177;sqrt(2)</c>; <c>x^2 = 1</c> at <c>a = 0</c>, with two roots; and <c>x^3 = 0</c> at
        /// <c>a = 1</c>, where all three roots over the complex numbers are 0. A root of unity times a root,
        /// <c>(-1/2 &#177; i sqrt(3)/2) (a + i a)^(1/3)</c>, is real only where its cube <c>a + i a</c> is, at
        /// <c>a = 0</c>; and <c>(x - 1)^3 = (a^2 - 2) (a^2 - 2 + i a)</c> has the root 1 at <c>a = &#177;sqrt(2)</c>
        /// and <c>1 + 4^(1/3)</c> at <c>a = 0</c>.
        /// </summary>
        [Theory]
        [InlineData("x^3 = a^2 + 1/2 + i * a", "0", "0.7937005259840998")]
        [InlineData("x^5 = a^2 + 1/2 + i * a", "0", "0.8705505632961241")]
        [InlineData("x^3 + 1 = (a^2 + 1/2 + i * a)^2", "0", "-0.9085602964160698")]
        [InlineData("x^3 = a^2 + 1/2 + i * (a^2 - 2)", "sqrt(2)", "1.3572088082974532")]
        [InlineData("x^3 = a^2 + 1/2 + i * (a^2 - 2)", "-sqrt(2)", "1.3572088082974532")]
        [InlineData("x^2 = a^2 + 1 + i * a", "0", "-1,1")]
        [InlineData("x^3 = a^2 - 1 + i * (a - 1)", "1", "0")]
        [InlineData("x^3 = a + i * a", "0", "0")]
        [InlineData("x^5 = a + i * a", "0", "0")]
        [InlineData("(x - 1)^3 = (a^2 - 2) * (a^2 - 2 + i * a)", "sqrt(2)", "1")]
        [InlineData("(x - 1)^3 = (a^2 - 2) * (a^2 - 2 + i * a)", "0", "2.5874010519681994")]
        [InlineData("x^3 - x = a^2 + 1/2 + i * a", "0", "1.1914878839531187")]
        public void Issue3008_IsAnsweredAtTheValuesWhereItIsReal(string equation, string at, string roots)
        {
            var expected = roots.Split(',').Select(root => double.Parse(root, System.Globalization.CultureInfo.InvariantCulture)).ToList();
            foreach (var solved in new[] { Solved(equation, Domain.Real), SolvedAsAnEquation(equation, Domain.Real) })
            {
                var values = RealValuesAt(solved, at.ToEntity());
                Assert.Equal(expected.Count, values.Count);
                foreach (var root in expected)
                    Assert.Contains(values, value => System.Math.Abs(value - root) < 1e-12);
                foreach (var a in new[] { "-2", "-1/2", "1/2", "2", "3", "1/3" })
                    Assert.Empty(RealValuesAt(solved, a.ToEntity()));
            }
        }

        /// <summary>
        /// A root through <c>r + i m</c> in two names, with <c>m</c> 0 on a curve, is provided <c>m = 0</c> and
        /// whatever the root needs of <c>r</c> there: <c>x^3 = a^2 + b^2 + i (a - b)</c> has the root
        /// <c>(2 a^2)^(1/3)</c> where <c>a = b</c>, and <c>x^2 = a - b + i a b</c> the roots
        /// <c>&#177;sqrt(a - b)</c> where <c>a b = 0</c> and <c>a &gt;= b</c>.
        /// </summary>
        [Theory]
        [InlineData("x^3 = a^2 + b^2 + i * (a - b)", "1", "1", "1.2599210498948732")]
        [InlineData("x^3 = a^2 + b^2 + i * (a - b)", "-3/2", "-3/2", "1.6509636244473134")]
        [InlineData("x^3 = a^2 + b^2 + i * (a - b)", "0", "1")]
        [InlineData("x^3 = a^2 + b^2 + i * (a - b)", "1", "2")]
        [InlineData("x^2 = a - b + i * a * b", "2", "0", "1.4142135623730951,-1.4142135623730951")]
        [InlineData("x^2 = a - b + i * a * b", "0", "-3", "1.7320508075688772,-1.7320508075688772")]
        [InlineData("x^2 = a - b + i * a * b", "0", "3")]
        [InlineData("x^2 = a - b + i * a * b", "2", "1")]
        public void Issue3008_ARootInTwoNamesIsProvidedItsImaginaryPartIsZero(string equation, string a, string b, params string[] roots)
        {
            var expected = roots.SelectMany(root => root.Split(',')).Select(root => double.Parse(root, System.Globalization.CultureInfo.InvariantCulture)).ToList();
            foreach (var solved in new[] { Solved(equation, Domain.Real), SolvedAsAnEquation(equation, Domain.Real) })
            {
                var values = new List<double>();
                foreach (var member in Assert.IsType<FiniteSet>(solved))
                {
                    var (body, condition) = member is Providedf(var expression, var predicate) ? (expression, predicate) : (member, (Entity)Boolean.True);
                    var holds = condition.Substitute("a", a.ToEntity()).Substitute("b", b.ToEntity()).Simplify().Evaled;
                    Assert.True(holds is Boolean, $"{member} has the condition {holds} at a = {a}, b = {b}");
                    if (holds == Boolean.False)
                        continue;
                    var value = Assert.IsAssignableFrom<Number.Complex>(body.Substitute("a", a.ToEntity()).Substitute("b", b.ToEntity()).EvalNumerical());
                    Assert.True(value.ImaginaryPart.IsZero, $"{member} is {value} at a = {a}, b = {b}");
                    values.Add((double)value.RealPart);
                }
                Assert.Equal(expected.Count, values.Count);
                foreach (var root in expected)
                    Assert.Contains(values, value => System.Math.Abs(value - root) < 1e-12);
            }
        }

        /// <summary>
        /// <c>a^5 - a - 1</c> has one real zero, which is not written in radicals, and <c>a^3 - 3a + 1</c> three,
        /// which Cardano's formula writes through <c>sqrt(-2187)</c>: the root is provided the polynomial is 0.
        /// </summary>
        [Theory]
        [InlineData("x^3 = a^2 + 1/2 + i * (a^5 - a - 1)", "a^5 - a - 1")]
        [InlineData("x^3 = a^2 + 1/2 + i * (a^3 - 3 * a + 1)", "a^3 - 3 * a + 1")]
        public void Issue3008_IsProvidedItsImaginaryPartIsZeroWhereTheZerosAreNotWrittenOut(string equation, string imaginaryPart)
        {
            foreach (var solved in new[] { Solved(equation, Domain.Real), SolvedAsAnEquation(equation, Domain.Real) })
            {
                var member = Assert.Single(Assert.IsType<FiniteSet>(solved));
                var condition = Assert.IsType<Providedf>(member).Predicate;
                Assert.Equal(imaginaryPart.ToEntity().EqualTo(0).InnerSimplified, condition.InnerSimplified);
                foreach (var a in new[] { "-2", "1/2", "2" })
                    Assert.Empty(RealValuesAt(solved, a.ToEntity()));
            }
        }
    }
}
