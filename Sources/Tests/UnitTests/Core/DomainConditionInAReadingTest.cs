//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath;
using AngouriMath.Core;
using AngouriMath.Extensions;
using Xunit;

namespace AngouriMath.Tests.Core
{
    /// <summary>
    /// <see cref="Entity.DomainConditionIn(Domain)"/> — the domain of definition asked for a
    /// stated reading rather than for whichever one each node happens to carry.
    /// <a href="https://github.com/asc-community/AngouriMath/issues/721">#721</a>
    /// </summary>
    /// <remarks>
    /// The nested rows are the ones this exists for. Every node that has two answers already
    /// wrote them both, selected by its own <c>Codomain</c>; what could not be done was to ask a
    /// <b>tree</b>, because <c>WithCodomain</c> replaces the root's reading and leaves the
    /// children on theirs.
    /// </remarks>
    [Trait("Area", "Core")]
    public sealed class DomainConditionInAReadingTest
    {
        [Theory]
        // A node with two answers, asked for each.
        [InlineData("arcsin(x)", "True", "abs(x) <= 1")]
        [InlineData("arcsec(x)", "not x = 0", "abs(x) >= 1")]
        [InlineData("log(b, x)", "not b = 0 and not b = 1 and not x = 0", "b > 0 and not b = 1 and x > 0")]
        // An even root leaves the real line for a negative base; an odd one does not.
        [InlineData("sqrt(x)", "True", "x >= 0")]
        [InlineData("x ^ (1/4)", "True", "x >= 0")]
        [InlineData("x ^ (1/3)", "True", "True")]
        [InlineData("x ^ (2/3)", "True", "True")]
        // Nested: the reading has to reach past the root, which is the whole point.
        [InlineData("arcsin(x) + arcsin(y)", "True", "abs(x) <= 1 and abs(y) <= 1")]
        [InlineData("arcsin(x) / y", "not y = 0", "not y = 0 and abs(x) <= 1")]
        [InlineData("sqrt(x) + arcsin(y)", "True", "x >= 0 and abs(y) <= 1")]
        // Nothing to say either way.
        [InlineData("x + y", "True", "True")]
        [InlineData("x / y", "not y = 0", "not y = 0")]
        public void AReadingIsAnswered(string source, string overComplex, string overReal)
        {
            var expr = source.ToEntity();
            Assert.Equal(overComplex, expr.DomainConditionIn(Domain.Complex).Stringize());
            Assert.Equal(overReal, expr.DomainConditionIn(Domain.Real).Stringize());
        }

        /// <summary>
        /// Over the reals a negative base has a real power only for a whole exponent or a fraction
        /// of odd denominator below 10, whose real root the library takes; a symbolic or irrational
        /// exponent asked nothing of the base, so <c>x^pi</c> was taken as defined at <c>-1</c>.
        /// https://github.com/asc-community/AngouriMath/issues/2739
        /// </summary>
        [Theory]
        // (-1)^pi = -0.9027 - 0.4303i, (-2)^sqrt(2) = -0.7096 - 2.5689i: not real.
        [InlineData("x ^ pi", "-1", false)]
        [InlineData("x ^ pi", "2", true)]
        [InlineData("x ^ pi", "0", true)]
        [InlineData("x ^ sqrt(2)", "-2", false)]
        [InlineData("x ^ sqrt(2)", "2", true)]
        // (-1/2)^(-1/2) = -1.4142i; (-1)^(-1) = -1; (-1/3)^(-1/3) = -3^(1/3), the real root.
        [InlineData("x ^ x", "-1/2", false)]
        [InlineData("x ^ x", "-1", true)]
        [InlineData("x ^ x", "-1/3", true)]
        [InlineData("x ^ x", "1/2", true)]
        [InlineData("x ^ x", "0", false)]
        [InlineData("(-1) ^ x", "1/2", false)]
        [InlineData("(-1) ^ x", "1/3", true)]
        [InlineData("(-1) ^ x", "2/7", true)]
        [InlineData("(-1) ^ x", "4/9", true)]
        [InlineData("(-1) ^ x", "2", true)]
        [InlineData("(-1) ^ x", "1/11", false)]
        [InlineData("(-1) ^ x", "1/15", false)]
        [InlineData("(-1) ^ x", "pi", false)]
        [InlineData("cos(x) ^ x", "pi", false)]
        [InlineData("cos(x) ^ x", "2 * pi", true)]
        // A literal odd denominator from 11 up takes the principal root, which is not real.
        [InlineData("x ^ (1/11)", "-1", false)]
        [InlineData("x ^ (1/11)", "1", true)]
        [InlineData("x ^ (3/5)", "-1", true)]
        [InlineData("e ^ x", "-1", true)]
        public void Issue2739_ANegativeBaseIsRealOnlyForAnOddRoot(string source, string point, bool defined)
        {
            var condition = source.ToEntity().DomainConditionIn(Domain.Real);
            Assert.Equal(defined, (bool)condition.Substitute("x", point.ToEntity()).EvalBoolean());
            // And the real reading's value agrees: a number where the condition holds, none where it does not.
            var value = $"domain({source}, RR)".ToEntity().Substitute("x", point.ToEntity()).EvalNumerical();
            Assert.Equal(defined, !value.IsNaN);
        }

        /// <summary>
        /// A symbolic exponent is read in both: over the reals it restricts a negative base, and
        /// over the complex numbers it does not.
        /// </summary>
        [Fact]
        public void ASymbolicExponentIsReadInEach()
        {
            var expr = "x ^ y".ToEntity();
            var overReal = expr.DomainConditionIn(Domain.Real);
            var overComplex = expr.DomainConditionIn(Domain.Complex);
            Entity At(Entity condition, string x, string y) => condition.Substitute("x", x.ToEntity()).Substitute("y", y.ToEntity()).Evaled;
            Assert.Equal(Entity.Boolean.True, At(overReal, "-8", "1/3"));
            Assert.Equal(Entity.Boolean.False, At(overReal, "-8", "1/2"));
            Assert.Equal(Entity.Boolean.True, At(overComplex, "-8", "1/2"));
            Assert.Equal(Entity.Boolean.True, At(overReal, "8", "1/2"));
        }

        /// <summary>
        /// <c>0^w</c> is 0 where <c>Re(w) &gt; 0</c>, and the condition of a power whose exponent is
        /// not a number said <c>w &gt; 0</c>, which has no value off the real line.
        /// https://github.com/asc-community/AngouriMath/issues/2740
        /// </summary>
        [Theory]
        [InlineData("0 ^ x", "1 + i", true)]
        [InlineData("0 ^ x", "2", true)]
        [InlineData("0 ^ x", "i", false)]
        [InlineData("0 ^ x", "-1 + i", false)]
        [InlineData("0 ^ x", "0", false)]
        [InlineData("0 ^ x", "-1", false)]
        [InlineData("(x - 1) ^ (x * i + 1)", "1", true)]
        [InlineData("x ^ (x + i)", "0", false)]
        [InlineData("x ^ (x + 2 + i)", "0", true)]
        [InlineData("gamma(x, 0)", "1 + i", true)]
        [InlineData("gamma(x, 0)", "2", true)]
        public void Issue2740_AZeroBaseIsDecidedForANonRealExponent(string source, string point, bool defined)
        {
            var expression = source.ToEntity();
            Assert.Equal(defined ? Entity.Boolean.True : Entity.Boolean.False,
                expression.DomainCondition.Substitute("x", point.ToEntity()).Evaled);
            var value = expression.Substitute("x", point.ToEntity()).EvalNumerical();
            Assert.Equal(defined, !value.IsNaN);
        }

        /// <summary>
        /// The reading narrows and never widens, so a variable declared over the integers is not
        /// made real by being asked a question about the reals.
        /// </summary>
        [Fact]
        public void ANarrowerCodomainIsLeftAlone()
        {
            var narrow = MathS.Var("n").WithCodomain(Domain.Integer);
            Assert.Equal(Domain.Integer, narrow.Codomain);
            Assert.Equal(Domain.Integer, narrow.WithCodomain(Domain.Integer).Codomain);
            Assert.Equal("True", narrow.DomainConditionIn(Domain.Real).Stringize());
        }

        /// <summary>
        /// The property is unchanged: it answers for the codomain the expression carries, which
        /// is what every existing caller reads.
        /// </summary>
        [Theory]
        [InlineData("arcsin(x)")]
        [InlineData("sqrt(x)")]
        [InlineData("log(b, x)")]
        [InlineData("arcsin(x) + arcsin(y)")]
        public void ThePropertyStillAnswersForTheExpressionsOwnReading(string source)
        {
            var expr = source.ToEntity();
            Assert.Equal(Domain.Complex, expr.Codomain);
            Assert.Equal(expr.DomainCondition.Stringize(), expr.DomainConditionIn(Domain.Complex).Stringize());
        }
    }
}
