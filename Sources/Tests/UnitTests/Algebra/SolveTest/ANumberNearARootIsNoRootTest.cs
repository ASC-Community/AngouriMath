//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Linq;
using AngouriMath.Core;
using AngouriMath.Extensions;
using PeterO.Numbers;
using Xunit;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Number;
using static AngouriMath.Entity.Set;

namespace AngouriMath.Tests.Algebra
{
    /// <summary>
    /// Squaring <c>sqrt(x + 1) - x^5 = 3 - 8^5</c> adds the roots of the equation with <c>-sqrt(x + 1)</c>, and beside terms of
    /// 32768 those are near the true ones: 7.99970701... is near 8, and leaves 6. It was answered, since a residual under a
    /// percent of the largest term was no evidence against a decimal. It is now where no number that agrees with the decimal to a
    /// quarter of its digits would leave less. The roots are checked against mpmath at 130 digits.
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class ANumberNearARootIsNoRootTest
    {
        private static FiniteSet Solved(string equation, Domain codomain)
        {
            using var _ = MathS.Settings.Codomain.Set(codomain);
            return Assert.IsType<FiniteSet>(equation.ToEntity().Solve("x"));
        }

        /// <summary>Each of <paramref name="expected"/> to 25 digits, and nothing else.</summary>
        private static void AssertAre(string[] expected, Entity[] found)
        {
            Assert.Equal(expected.Length, found.Length);
            foreach (var number in expected.Select(text => text.ToEntity().EvalNumerical()))
                Assert.Contains(found, root => Complex.Abs((Complex)(root.EvalNumerical() - number)).EDecimal
                    .CompareTo(Complex.Abs(number).EDecimal.Multiply(EDecimal.FromString("1E-25"))) <= 0);
        }

        [Theory]
        [InlineData("sqrt(x + 1) - x^5 = 3 - 8^5", "8",
            "2.47205477137274707510203124 + 7.608449380075694991494324668i", "2.47205477137274707510203124 - 7.608449380075694991494324668i",
            "-6.472126611700041740507755337 + 4.702123210825291753465665641i", "-6.472126611700041740507755337 - 4.702123210825291753465665641i")]
        [InlineData("((x - 1) / x)^(-1/2) - (x^6 - 1/(x + 1)) = (9/8)^(-1/2) - (8^6 + 1/7)", "-8", "8.000001933817077327302750085", "-1.000003814713169004067049719",
            "4.000001431868138565464593627 + 6.92820414333290920507305478i", "4.000001431868138565464593627 - 6.92820414333290920507305478i",
            "-3.999999537747111069894347113 + 6.928204165581402401114059001i", "-3.999999537747111069894347113 - 6.928204165581402401114059001i")]
        [InlineData("x^2 - 200x + 9985 - (x + 7)^(1/3) = 0", "104.451111909904272980245767", "95.56368172855215044395633457")]
        [InlineData("2 * (3x - 5)^(3/2) - 2x^6 = 2 * 40^(3/2) - 2 * 15^6", "15",
            "7.499915129920913835155218612 + 12.99035520632771556071177537i", "7.499915129920913835155218612 - 12.99035520632771556071177537i",
            "-7.499927911495587313342200083 + 12.99027585316454593290015504i", "-7.499927911495587313342200083 - 12.99027585316454593290015504i",
            "-14.99994447573101819674307851 + 0.00007759850040928626861119358157i", "-14.99994447573101819674307851 - 0.00007759850040928626861119358157i")]
        [InlineData("sqrt(x + 1) - pi * x^5 = 3 - pi * 8^5", "8",
            "2.472110113693912306453246924 + 7.608451254684019770994897079i", "2.472110113693912306453246924 - 7.608451254684019770994897079i",
            "-6.47213298023316040423813064 + 4.702231469336358075559528614i", "-6.47213298023316040423813064 - 4.702231469336358075559528614i")]
        // Roots written exactly, whose residual no interval encloses.
        [InlineData("x * sqrt(x + pi^2) - 10^9 * x^2 = pi",
            "1.570796327051229193228798347 / 10^9 + 0.0000560499121464288482378114761i", "1.570796327051229193228798347 / 10^9 - 0.0000560499121464288482378114761i")]
        public void OnlyTheRootsAreAnswered(string equation, params string[] roots)
            => AssertAre(roots, Solved(equation, Domain.Complex).ToArray());

        [Theory]
        [InlineData("sqrt(x + 1) - x^5 = 3 - 8^5", "8")]
        [InlineData("sqrt(e^x + 1) - (e^x)^5 = 3 - 8^5", "ln(8)")]
        [InlineData("sqrt(ln(x) + 1) - ln(x)^5 = 3 - 8^5", "e^8")]
        public void OnlyTheRealRootIsAnsweredOverTheReals(string equation, string root)
            => AssertAre(new[] { root }, Solved(equation, Domain.Real).ToArray());

        // What the equation is multiplied by does not matter.
        [Theory]
        [InlineData("10^12")]
        [InlineData("10^(-12)")]
        [InlineData("1")]
        public void TheScaleDoesNotMatter(string scale)
            => AssertAre(new[] { "104.451111909904272980245767", "95.56368172855215044395633457" },
                Solved($"{scale} * x^2 - 200 * {scale} * x + 9985 * {scale} - {scale} * (x + 7)^(1/3) = 0", Domain.Complex).ToArray());

        // Nor does a factor, a divisor or another root with a name of the caller's in it.
        [Theory]
        [InlineData("a (sqrt(x + 1) - x^5 - 3 + 8^5) = 0", 5)]
        [InlineData("(sqrt(x + 1) - x^5 - 3 + 8^5) / (a^2 + 1) = 0", 5)]
        [InlineData("(sqrt(x + 1) - x^5 - 3 + 8^5) (x - a) = 0", 6)]
        public void ANameInTheEquationHidesNoNumberThatIsNoRoot(string equation, int count)
        {
            var roots = Solved(equation, Domain.Complex);
            Assert.Equal(count, roots.Count);
            Assert.Contains(roots, root => root == 8);
            Assert.DoesNotContain(roots, root => root.Evaled is Real real && real != 8);
        }

        [Theory]
        [InlineData("sqrt(x + 1) - y", "y - x^5 + 8^5 - 3", 5)]
        [InlineData("sqrt(x + 1) - y + 8^5 - 3", "y - x^5", 5)]
        [InlineData("a (sqrt(x + 1) - x^5 - 3 + 8^5)", "y - x", 5)]
        [InlineData("y^2 - x - 1", "sqrt(x + 1) - y^10 - 3 + 3^10", 10)]
        public void ARowNearASolutionIsNone(string first, string second, int count)
        {
            var rows = MathS.Equations(first, second).Solve("x", "y");
            Assert.NotNull(rows);
            Assert.Equal(count, rows.RowCount);
            for (var row = 0; row < count; row++)
                foreach (var equation in new[] { first, second })
                {
                    var left = equation.ToEntity().Substitute("a", 2).Substitute("x", rows[row, 0].Evaled).Substitute("y", rows[row, 1].Evaled).EvalNumerical();
                    Assert.True(Complex.Abs(left).EDecimal.CompareTo(EDecimal.FromString("1E-60")) < 0, $"{rows[row, 0]}, {rows[row, 1]} leaves {left}");
                }
        }

        // The search gives these roots to fourteen digits, and they leave what those digits do.
        [Fact]
        public void ARootGivenToFewDigitsIsKept()
        {
            var roots = Solved("2^(x + 1) + 2^(2x^2 - 1) + 1 = 0", Domain.Complex);
            foreach (var sign in new[] { "", "-" })
                Assert.Contains(roots, root => Complex.Abs((Complex)(root.EvalNumerical() - $"-1 + ({sign}22.661800709136) * i".ToEntity().EvalNumerical())).EDecimal
                    .CompareTo(EDecimal.FromString("1E-11")) < 0);
        }
    }
}
