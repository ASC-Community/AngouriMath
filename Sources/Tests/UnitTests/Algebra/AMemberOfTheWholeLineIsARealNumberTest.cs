//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Extensions;
using Xunit;

namespace AngouriMath.Tests.Algebra
{
    /// <summary>
    /// The whole line has every real number for a member and nothing else, so the x with <c>f(x)</c> in it are those at which
    /// <c>f(x)</c> has a value and it is real.
    /// https://github.com/asc-community/AngouriMath/issues/3205
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class AMemberOfTheWholeLineIsARealNumberTest
    {
        [Theory]
        [InlineData("sqrt(x) in (-oo; +oo)", "[0; +oo)")]
        [InlineData("ln(x) in (-oo; +oo)", "(0; +oo)")]
        [InlineData("1/x in (-oo; +oo)", "RR \\ { 0 }")]
        [InlineData("1/x in [-oo; +oo]", "RR \\ { 0 }")]
        [InlineData("1/(x^2 - 3 x + 2) in (-oo; +oo)", "RR \\ { 1, 2 }")]
        [InlineData("arcsin(x) in (-oo; +oo)", "[-1; 1]")]
        [InlineData("2^(1/x) in (-oo; +oo)", "RR \\ { 0 }")]
        [InlineData("x + i in (-oo; +oo)", "{ }")]
        public void IsSolvedAsWhereItIsReal(string statement, string expected)
            => Assert.Equal(expected.ToEntity().Evaled, statement.ToEntity().Solve("x").Evaled);

        [Theory]
        [InlineData("i x in (-oo; +oo)")]
        [InlineData("(i x)^2 in (-oo; +oo)")]
        [InlineData("x! in (-oo; +oo)")]
        [InlineData("tan(x) in (-oo; +oo)")]
        [InlineData("1/sin(x) in (-oo; +oo)")]
        [InlineData("1/(x - a) in (-oo; +oo)")]
        [InlineData("x^x in (-oo; +oo)")]
        public void IsLeftWhereThatIsNotFound(string statement)
            => Assert.Contains(statement.ToEntity().Solve("x").Nodes, node => node is Entity.Set.ConditionalSet);

        [Theory]
        [InlineData("x in (-oo; +oo)", "(-oo; +oo)")]
        [InlineData("2 x + 1 in (-oo; +oo)", "RR")]
        [InlineData("x^2 + 1 in (-oo; +oo)", "RR")]
        [InlineData("sin(x) in (-oo; +oo)", "RR")]
        [InlineData("e^x in (-oo; +oo)", "RR")]
        [InlineData("abs(x) in (-oo; +oo)", "RR")]
        [InlineData("floor(x) in (-oo; +oo)", "RR")]
        [InlineData("x^(1/3) in (-oo; +oo)", "RR")]
        [InlineData("1/(x^2 + 1) in (-oo; +oo)", "RR")]
        [InlineData("a x in (-oo; +oo)", "RR")]
        [InlineData("x + a in (-oo; +oo)", "RR")]
        [InlineData("sqrt(x) in (-oo; 4)", "[0; 16)")]
        [InlineData("1/x in (-oo; 100)", "(-oo; 0) \\/ (1/100; +oo)")]
        public void IsStillEveryRealNumber(string statement, string expected)
            => Assert.Equal(expected.ToEntity().Evaled, statement.ToEntity().Solve("x").Evaled);
    }
}
