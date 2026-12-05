//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Collections.Generic;
using System.Numerics;
using AngouriMath.Extensions;
using Xunit;
using Complex = System.Numerics.Complex;

namespace AngouriMath.Tests.Common
{
    /// <summary>
    /// An integer constant of 2^63 or more went through <c>long</c> whatever type was compiled to, and
    /// <c>Compile</c> threw <see cref="System.OverflowException"/>. Over double and Complex it is now the nearest
    /// double, an infinity beyond their range, as evaluation gives it; over <see cref="BigInteger"/> it is exact.
    /// https://github.com/asc-community/AngouriMath/issues/2720
    /// </summary>
    [Trait("Area", "Compilation")]
    public sealed class ACompiledIntegerBeyondLongTest
    {
        // N is replaced by the evaluated constant, so that it reaches the compiler as one number. The values are
        // Python's float() of the exact value, which rounds to nearest.
        [Theory]
        [InlineData("N * x", "10^20", 2, 2e20)]
        [InlineData("x + N", "12345678901234567890", 0, 1.2345678901234567e19)]
        [InlineData("x / N", "10^20", 2, 2e-20)]
        [InlineData("N / x", "10^20", 2, 5e19)]
        [InlineData("N * x", "2^63 - 1", 2, 1.8446744073709552e19)]
        [InlineData("N * x", "2^63", 2, 1.8446744073709552e19)]
        [InlineData("N * x", "2^63 + 1", 2, 1.8446744073709552e19)]
        [InlineData("x + N", "-2^63 - 1", 0, -9.223372036854776e18)]
        [InlineData("x - N", "2^64 + 1", 0, -1.8446744073709552e19)]
        [InlineData("x ^ 2 - N", "2^64", 3, -1.8446744073709552e19)]
        [InlineData("N / x", "602214076 * 10^15", 1, 6.02214076e23)]
        [InlineData("N * x", "10^400", 2, double.PositiveInfinity)]
        [InlineData("x - N", "10^400", 2, double.NegativeInfinity)]
        [InlineData("x / N", "10^400", 2, 0.0)]
        [InlineData("N * x", "(2^64 + 1) / 3", 3, 1.8446744073709552e19)]
        [InlineData("x + N", "(10^400 + 1) / 7", 0, double.PositiveInfinity)]
        [InlineData("N * x", "3 / (2^64 + 1)", 1, 1.6263032587282567e-19)]
        public void Issue2720_AConstantBeyondLongIsTheDoubleItEvaluatesTo(string shape, string constant, double x, double expected)
        {
            var f = shape.ToEntity().Substitute("N", constant.ToEntity().Evaled);
            var evaluated = (double)(Entity.Number)f.Substitute("x", x).EvalNumerical();
            Assert.Equal(expected, evaluated);
            Assert.Equal(expected, f.Compile<double, double>("x")(x));
            Assert.Equal(new Complex(expected, 0), f.Compile<Complex, Complex>("x")(x));
            Assert.Equal(new Complex(expected, 0), f.Compile("x").Call(x));
        }

        [Theory]
        [InlineData("10^20", "100000000000000000001")]
        [InlineData("2^64", "18446744073709551617")]
        [InlineData("-2^63 - 2", "-9223372036854775809")]
        public void Issue2720_AConstantBeyondLongIsExactOverBigInteger(string constant, string sum)
        {
            var f = "x + N".ToEntity().Substitute("N", constant.ToEntity().Evaled);
            Assert.Equal(BigInteger.Parse(sum), f.Compile<BigInteger, BigInteger>("x")(1));
        }

        // The runtime's conversion truncated: 2^63 - 1 was 2^63 - 1024 and 2^64 + 2^11 + 1 was 2^64.
        [Theory]
        [InlineData("9223372036854775807", 9.223372036854776e18)]
        [InlineData("-9223372036854775809", -9.223372036854776e18)]
        [InlineData("18446744073709553665", 1.8446744073709556e19)]
        [InlineData("1" + "0000000000" + "0000000000" + "0000000000" + "0000000000", 1e40)]
        public void Issue2720_ABigIntegerArgumentIsTheNearestDouble(string argument, double expected)
        {
            var value = BigInteger.Parse(argument);
            Assert.Equal(expected, "x".ToEntity().Compile<BigInteger, double>("x")(value));
            Assert.Equal(new Complex(expected, 0), "x".ToEntity().Compile<BigInteger, Complex>("x")(value));
        }

        [Fact]
        public void Issue2720_AConstantBeyondLongIsADoubleBesideALong()
        {
            var f = "N * x".ToEntity().Substitute("N", "2^64".ToEntity().Evaled);
            Assert.Equal(3.6893488147419103e19, f.Compile<long, double>("x")(2));
        }

        [Fact]
        public void Issue2720_AShaderDeclinesAConstantBeyondDouble()
        {
            var f = "x + N".ToEntity().Substitute("N", "10^400".ToEntity().Evaled);
            var source = MathS.Shaders.Glsl(new[] { new KeyValuePair<string, Entity>("r", f) });
            Assert.False(source.Succeeded);
            Assert.Contains("beyond the range of a double", source.Reason);
        }
    }
}
