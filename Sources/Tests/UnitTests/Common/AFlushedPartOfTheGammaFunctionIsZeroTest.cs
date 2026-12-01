//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Extensions;
using PeterO.Numbers;
using Xunit;
using static AngouriMath.Entity;

namespace AngouriMath.Tests.Common
{
    /// <summary>
    /// The gamma function of a non-real number was made with the downcasting off, so a part below the
    /// context's exponents, which rounds to zero, was kept as a decimal zero with its exponent and sign:
    /// <c>gamma(316 * i)</c>, about <c>3.6e-217</c> in each part, printed as <c>0E-199 - -0E-199i</c>. It is made
    /// under the caller's downcasting at scale 0, the gamma function having no zero, so such a part is the
    /// number 0. Found while looking for more values made like the modulus; no issue was filed.
    /// https://github.com/asc-community/AngouriMath/issues/1944
    /// The default context's exponents reach a hundred thousand since
    /// https://github.com/asc-community/AngouriMath/issues/2668, where these parts are values, so the flush is
    /// asked for in a context that ends at a hundred, as the default did.
    /// </summary>
    [Trait("Area", "Common")]
    public sealed class AFlushedPartOfTheGammaFunctionIsZeroTest
    {
        [Theory]
        [InlineData("gamma(316 * i)", "0")]
        [InlineData("gamma(-150.5 + i)", "0")]
        [InlineData("(-120.5 + i)!", "-4E-199i")]
        public void TheFlushedPartIsTheNumberZero(string expression, string printed)
        {
            using var _ = MathS.Settings.DecimalPrecisionContext.Set(EndingAtAHundred);
            var value = Assert.IsAssignableFrom<Number.Complex>(expression.ToEntity().Evaled);
            Assert.Equal(printed, value.Stringize());
            if (value.RealPart.EDecimal.IsZero)
                Assert.Equal(Number.Integer.Zero, value.RealPart);
        }

        /// <summary>In the default context the parts are the values, mpmath's at forty digits.</summary>
        [Theory]
        [InlineData("gamma(316 * i)", "3.55632285366604152450997486031256605873e-217", "1.288451729096377529120983509747604578448e-217")]
        [InlineData("gamma(-150.5 + i)", "-1.163634010568670660051098838385025746287e-265", "3.697441350995165490943321390628052726267e-265")]
        [InlineData("(-120.5 + i)!", "3.347981151862649670060674556532022609712e-200", "-4.448622106215105827990642710609597358892e-199")]
        public void InTheDefaultContextThePartsAreTheirValues(string expression, string real, string imaginary)
        {
            var value = Assert.IsAssignableFrom<Number.Complex>(expression.ToEntity().Evaled);
            AssertNear(EDecimal.FromString(real), value.RealPart.EDecimal);
            AssertNear(EDecimal.FromString(imaginary), value.ImaginaryPart.EDecimal);
        }

        private static void AssertNear(EDecimal expected, EDecimal actual)
            => Assert.True(actual.Subtract(expected).Abs().CompareTo(expected.Abs().Multiply(EDecimal.FromString("1e-35"))) <= 0,
                $"{actual} is not {expected}");

        private static readonly EContext EndingAtAHundred = new(100, ERounding.HalfUp, -100, 1000, false);
    }
}
