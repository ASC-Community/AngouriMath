//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Linq;
using AngouriMath;
using AngouriMath.Extensions;
using PeterO.Numbers;
using Xunit;
using static AngouriMath.Entity.Number;

namespace AngouriMath.Tests.Core
{
    /// <summary>
    /// A value below <c>1e-50</c> is 0 only as what a cancellation left. The expected values are mpmath's, to 40 digits.
    /// https://github.com/asc-community/AngouriMath/issues/3196
    /// </summary>
    [Trait("Area", "Core")]
    public sealed class ASmallPowerWithAnIrrationalExponentIsNotZeroTest
    {
        private static void IsNear(string expected, Entity value)
        {
            var real = Assert.IsAssignableFrom<Real>(value).EDecimal;
            var right = EDecimal.FromString(expected);
            Assert.True(real.Subtract(right).Abs().CompareTo(right.Abs().ScaleByPowerOfTen(-36)) < 0, $"{expected} was {value}");
        }

        [Theory]
        [InlineData("(1/2)^(60*pi)", "1.80793422701428271974130315609259007575267E-57")]
        [InlineData("(1/2)^(100*pi)", "2.68310526321286957736459779510236003580444E-95")]
        [InlineData("2^(-100*pi)", "2.68310526321286957736459779510236003580444E-95")]
        [InlineData("10^(-20*pi)", "1.47281069165197877999382846464574848799479E-63")]
        [InlineData("sqrt(2)^(-300*pi)", "1.3898136308306482432178371941564966087939E-142")]
        [InlineData("0.9^(700*pi)", "2.36604317634678736337193324721721058929595E-101")]
        [InlineData("(10^(-60)*sqrt(2))^pi", "9.49068580517301346506797719769639242603553E-189")]
        [InlineData("1/(1/2)^(100*pi)", "3.72702485329463192016847070788222004647415E+94")]
        [InlineData("ln((1/2)^(e^8))", "-2.06624262408562393837863604641250280462297E+3")]
        [InlineData("2^(-60*pi) + 3^(-60*pi)", "1.80793422701428271974130315609259123656571E-57")]
        [InlineData("(10^(-60)*pi) mod 1", "3.14159265358979323846264338327950288419717E-60")]
        [InlineData("(10^(-60)*pi) mod pi", "3.14159265358979323846264338327950288419717E-60")]
        [InlineData("(2^(-200*pi)) mod 1", "7.19905385348060213576438948480205815754563E-190")]
        [InlineData("e^(-150) + i*e^(-10^7)", "7.17509597316441041983269290720898818840869E-66")]
        [InlineData("(-1)*(1/2)^(100*pi)", "-2.68310526321286957736459779510236003580444E-95")]
        [InlineData("e^(-100*pi)", "3.65060307949555042729682561013824707488361E-137")]
        [InlineData("(-100*pi)!", "3.98463687764203052037602751654129492777869E-647")]
        [InlineData("erfc(10*pi)", "4.19355609428858952597232260892462110769511E-431")]
        [InlineData("sech(100*pi)", "7.30120615899110085459365122027649414976722E-137")]
        [InlineData("(1/3)^(20*pi) / 5^(30*pi)", "1.39706465372513133391412713710060553960018E-96")]
        public void AValue(string expression, string expected) => IsNear(expected, expression.ToEntity().Evaled);

        [Theory]
        [InlineData("(1/2)^(100*pi) * 2^(100*pi)", "1")]
        [InlineData("sgn((1/2)^(60*pi))", "1")]
        [InlineData("(1/2)^(60*pi) > 0", "True")]
        [InlineData("sin(10^(-60)*pi + 10^1200*i)", "+oo + +ooi")]
        public void WhatIsBuiltOnIt(string expression, string expected) => Assert.Equal(expected, expression.ToEntity().Evaled.Stringize());

        [Fact]
        public void TheEquationIsSolved() => Assert.Equal("{ (1/2) ^ (60 * pi) }", "x - (1/2)^(60*pi)".ToEntity().SolveEquation("x").Stringize());

        /// <summary>What is 0, or a whole number, still is.</summary>
        [Theory]
        [InlineData("sin(pi)", "0")]
        [InlineData("cos(pi/2)", "0")]
        [InlineData("sqrt(2)^2 - 2", "0")]
        [InlineData("e^ln(2) - 2", "0")]
        [InlineData("2^(ln(3)/ln(2))", "3")]
        [InlineData("2^(ln(3)/ln(2)) - 3", "0")]
        [InlineData("2^pi * 2^(-pi) - 1", "0")]
        [InlineData("2^pi * 3^pi - 6^pi", "0")]
        [InlineData("(1/2)^(60*pi) - 2^(-60*pi)", "0")]
        // A power of a residual is a power of 0, and not a small number.
        [InlineData("(sqrt(2)^2 - 2)^sqrt(2)", "0")]
        [InlineData("sin(pi)^sqrt(2)", "0")]
        [InlineData("(3*sqrt(2)) mod sqrt(2)", "0")]
        [InlineData("(10^40*pi) mod pi", "0")]
        [InlineData("sqrt(2) mod (10^(-60)*sqrt(2))", "0")]
        // Below the smallest decimal.
        [InlineData("(1/2)^(e^15)", "0")]
        public void AResidualIsZero(string expression, string expected) => Assert.Equal(expected, expression.ToEntity().Evaled.Stringize());

        [Fact]
        public void ALogarithmToALargeBase()
        {
            var x = Assert.IsAssignableFrom<Real>("1 + 10^(-49)*pi".ToEntity().Evaled);
            IsNear("6.82188176920920673742891812715677885105064E-52", Log(Integer.Create(EInteger.FromInt32(10).Pow(200)), x));
            // Closer to 1 than half the digits it is a residual of the 1, as in ln.
            Assert.Equal(Integer.Zero, Log(2, (Real)"1 + 10^(-60)*pi".ToEntity().Evaled));
        }

        /// <summary>A number that was made a complex one, with the imaginary part 0, is that number.</summary>
        [Fact]
        public void APowerOfAComplexNumberWithNoImaginaryPart()
        {
            Complex small;
            using (MathS.Settings.DowncastingEnabled.Set(false))
                small = Complex.Create(EDecimal.FromString("1E-60"), EDecimal.Zero);
            IsNear("1E-30", Pow(small, Rational.Create(1, 2)));
        }

        [Fact]
        public void ASmallNumberInAnotherBase()
            => IsNear("3.11150763893057085357203202689006212029513E-61", MathS.FromBaseN("0." + string.Concat(Enumerable.Repeat('0', 200)) + "1", 2));
    }
}
