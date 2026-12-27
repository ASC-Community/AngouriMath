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
    /// percent of the largest term is no evidence against a decimal. A decimal is no root where the equation runs evenly to 0
    /// from it to another number in the answer, and only there. The roots are checked against mpmath at 130 digits.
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
            AssertHas(expected, found, "1E-25");
        }

        /// <summary>Each of <paramref name="expected"/> to the part <paramref name="share"/> of it.</summary>
        private static void AssertHas(string[] expected, Entity[] found, string share)
        {
            foreach (var number in expected.Select(text => text.ToEntity().EvalNumerical()))
                Assert.Contains(found, root => Complex.Abs((Complex)(root.EvalNumerical() - number)).EDecimal
                    .CompareTo(Complex.Abs(number).EDecimal.Multiply(EDecimal.FromString(share))) <= 0);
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
        [InlineData("sqrt(x + 1) - x^5 = -32764.9999999999999999", "7.999999999999999999995117147763",
            "2.472054771372747075100522184654 + 7.608449380075694991489680792i", "2.472054771372747075100522184654 - 7.608449380075694991489680792i",
            "-6.472126611700041740503805001311 + 4.702123210825291753462795235i", "-6.472126611700041740503805001311 - 4.702123210825291753462795235i")]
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

        [Theory]
        [InlineData(16)]
        [InlineData(20)]
        [InlineData(30)]
        [InlineData(50)]
        public void TheDigitsSetDoNotMatter(int digits)
        {
            using var _ = MathS.Settings.DecimalPrecisionContext.Set(EContext.ForPrecisionAndRounding(digits, ERounding.HalfUp).WithExponentRange(-100, 1000));
            Assert.Equal(new Entity[] { 8 }, Solved("sqrt(x + 1) - x^5 = 3 - 8^5", Domain.Real));
        }

        [Theory]
        [InlineData("sqrt(x + 1) - y", "y - x^5 + 8^5 - 3", 5)]
        [InlineData("sqrt(x + 1) - y + 8^5 - 3", "y - x^5", 5)]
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

        // A root is worked out from the numbers of the equation, and some of its digits are lost there. It is kept: what is judged
        // is x and not the equation, and no other number in the answer is a root near it.
        [Theory]
        [InlineData("x + 1/10^12 * cbrt(x + 1) = 0.123456789", "0.1234567889989604338628632769408")]
        [InlineData("x^2 + 1/10^20 * sqrt(x + 1) = 1.123456789012", "1.059932445494523014030905773357", "-1.059932445494523014037676235388 + 1.154842657312279820862459647951 / 10^21 * i")]
        [InlineData("x + sqrt(x) + 1/10^30 * sqrt(x + 1) = 1.123456789012", "0.4515110611679159162805147291547")]
        [InlineData("x + 9/10^12 * cbrt(x + e) = 0.424155414825", "0.4241554148118174918896642436151")]
        [InlineData("x * sqrt(x + pi^2) - 10^9 * x^2 = pi",
            "1.570796327051229193228798347 / 10^9 + 0.0000560499121464288482378114761i", "1.570796327051229193228798347 / 10^9 - 0.0000560499121464288482378114761i")]
        public void ARootWithDigitsLostIsKept(string equation, params string[] roots)
            => AssertHas(roots, Solved(equation, Domain.Complex).ToArray(), "1E-20");

        // So is one written exactly whose value cancels: (c - sqrt(c^2 - 4))/2 for c = e^104.
        [Theory]
        [InlineData("x + 1/x = e^104", Domain.Complex, "e^104", "e^(-104)")]
        [InlineData("x + 1/x = e^104", Domain.Real, "e^104", "e^(-104)")]
        [InlineData("cosh(x) = e^104", Domain.Real, "104.69314718055994530941723212", "-104.69314718055994530941723212")]
        [InlineData("x + 1/x^2 = e^70", Domain.Complex, "e^70", "e^(-35)", "-e^(-35)")]
        public void AnExactRootWhoseValueCancelsIsKept(string equation, Domain codomain, params string[] roots)
            => AssertHas(roots, Solved(equation, codomain).ToArray(), "1E-5");

        [Theory]
        [InlineData("x * y - 1", "x + y - 10^45 * pi", 2)]
        [InlineData("x + y - 1.123456789012", "y - 9/10^12 * cbrt(x + e)", 1)]
        public void ARowWithDigitsLostIsKept(string first, string second, int least)
        {
            var rows = MathS.Equations(first, second).Solve("x", "y");
            Assert.NotNull(rows);
            Assert.InRange(rows.RowCount, least, 3);
        }

        // e^(-10^10) at a root is no number to write out: these were not answered in minutes, or threw.
        [Theory]
        [InlineData("x + sqrt(x) + e^(-x) = 10^10", Domain.Complex, "9999900000.499998750000000007812499999902343750001")]
        [InlineData("x^2 + e^(-10^9 * x) = 2", Domain.Complex, "sqrt(2)")]
        [InlineData("cos(x) + e^(-10^6 * x^2) = 1/3", Domain.Complex, "1.230959417340774682134929178248")]
        [InlineData("x + sqrt(x) + e^(-x) = 10^7", Domain.Complex, "9996838.222300303150162949303918")]
        [InlineData("2 * ln(x^2 + 11) + 7 * e^x = 100", Domain.Real, "2.599999328071453512108651694777", "-72004899337.38587252408496777")]
        [InlineData("2 * ln(x^2 + 11) + 7 * e^x = 80", Domain.Real, "2.363316875447638701929734151714")]
        public void AVerySmallTermIsNotWrittenOut(string equation, Domain codomain, params string[] roots)
            => AssertHas(roots, Solved(equation, codomain).ToArray(), "1E-11");

        // Two roots a part in 10^6 and in 10^16 apart are two roots.
        [Theory]
        [InlineData("1E-6")]
        [InlineData("1E-16")]
        public void TwoRootsNearEachOtherAreKept(string apart)
        {
            // x^2 + p x + sqrt(x + 2)/10^9 + q is 0 at 2 and at b.
            using var _ = MathS.Settings.DecimalPrecisionContext.Set(EContext.ForPrecisionAndRounding(220, ERounding.HalfUp).WithExponentRange(-100000, 100000));
            var (b, c) = ($"(2 + {apart.Replace("1E", "10^(").TrimEnd()}))", "1/10^9");
            var p = $"(-(({b})^2 - 4 + {c} * (sqrt({b} + 2) - 2)) / ({b} - 2))".ToEntity().EvalNumerical();
            var q = $"(-(4 + 2 * ({p}) + {c} * 2))".ToEntity().EvalNumerical();
            using var __ = MathS.Settings.DecimalPrecisionContext.Set(EContext.ForPrecisionAndRounding(100, ERounding.HalfUp).WithExponentRange(-100000, 100000));
            AssertHas(new[] { "2", b }, Solved($"x^2 + ({p}) * x + {c} * sqrt(x + 2) + ({q}) = 0", Domain.Complex).ToArray(), "1E-25");
        }

        // The search gives these roots to fourteen digits, or to seven, and they leave what those digits do.
        [Fact]
        public void ARootGivenToFewDigitsIsKept()
        {
            AssertHas(new[] { "2.5" }, Solved("10^12 * e^(x/5) + sqrt(x) = 1648721270701.709285678734977480163018426", Domain.Complex).ToArray(), "1E-6");
            var roots = Solved("2^(x + 1) + 2^(2x^2 - 1) + 1 = 0", Domain.Complex);
            foreach (var sign in new[] { "", "-" })
                Assert.Contains(roots, root => Complex.Abs((Complex)(root.EvalNumerical() - $"-1 + ({sign}22.661800709136) * i".ToEntity().EvalNumerical())).EDecimal
                    .CompareTo(EDecimal.FromString("1E-11")) < 0);
        }
    }
}
