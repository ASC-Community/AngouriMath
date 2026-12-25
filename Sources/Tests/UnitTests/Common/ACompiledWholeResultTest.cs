//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System;
using System.Numerics;
using AngouriMath.Extensions;
using Xunit;

namespace AngouriMath.Tests.Common
{
    /// <summary>
    /// Compiled to a whole number, a value has its decimals cut off. It is computed as a double, and one that is off a whole
    /// number by its rounding alone was cut to the number below. https://github.com/asc-community/AngouriMath/issues/3167
    /// </summary>
    [Trait("Area", "Compilation")]
    public sealed class ACompiledWholeResultTest
    {
        [Theory]
        [InlineData("x^(2/3)", 8, 4)]
        [InlineData("x^(2/3)", 27, 9)]
        [InlineData("x^(2/3)", 64, 16)]
        [InlineData("x^(2/3)", 125, 25)]
        [InlineData("x^(1/3)", 64, 4)]
        [InlineData("x^(2/3)", 1000000000, 1000000)]
        [InlineData("x^(3/2)", 4, 8)]
        [InlineData("log(10, x)", 1000, 3)]
        [InlineData("log(10, x)", 1000000000, 9)]
        [InlineData("log(2, x)", 8, 3)]
        [InlineData("2 cos(pi x/3)", 2, -1)]
        [InlineData("2 cos(pi x/3)", 1000000, -1)]
        [InlineData("-x^(2/3)", 8, -4)]
        [InlineData("x/3 * 3", 7, 7)]
        // Not whole, and cut off as it was.
        [InlineData("x^(2/3)", 9, 4)]
        [InlineData("-x^(2/3)", 9, -4)]
        [InlineData("log(10, x)", 999, 2)]
        [InlineData("x/2", 7, 3)]
        [InlineData("-x/2", 7, -3)]
        [InlineData("sin(x)", 4, 0)]
        // Below a whole number, and nearer to it than a power is computed to.
        [InlineData("x - 1/x", 30000000, 29999999)]
        [InlineData("(x^2 - 1)/x^2", 30000000, 0)]
        [InlineData("1/x - x", 30000000, -29999999)]
        public void IsTheWholePartOfTheValue(string expr, int at, int expected)
        {
            Assert.Equal(expected, expr.Compile<int, int>("x")(at));
            Assert.Equal(expected, expr.Compile<long, long>("x")(at));
            Assert.Equal(expected, expr.Compile<BigInteger, BigInteger>("x")(at));
            Assert.Equal(expected, expr.Compile<double, int>("x")(at));
            Assert.Equal((int?)expected, expr.Compile<int, int?>("x")(at));
        }

        // A double argument is the number it holds, which for 0.29 is below 29/100 and for 0.55 above 55/100.
        [Theory]
        [InlineData(0.29, 28)]
        [InlineData(0.55, 55)]
        [InlineData(0.5, 50)]
        public void OfADoubleArgument(double at, int expected)
            => Assert.Equal(expected, "100 x".Compile<double, int>("x")(at));

        [Fact]
        public void OfTwoArguments()
        {
            var root = "x^(1/y)".Compile<int, long, int>("x", "y");
            Assert.Equal(5, root(125, 3));
            Assert.Equal(4, root(124, 3));
            Assert.Equal(3, root(243, 5));
        }

        // Every cube and the number below it, by the arithmetic of whole numbers.
        [Fact]
        public void OfEveryCube()
        {
            var root = "x^(1/3)".Compile<int, int>("x");
            var square = "x^(2/3)".Compile<long, long>("x");
            for (var n = 2; n <= 1290; n++)
            {
                Assert.Equal(n, root(n * n * n));
                Assert.Equal(n - 1, root(n * n * n - 1));
                Assert.Equal((long)n * n, square((long)n * n * n));
            }
        }

        [Fact]
        public void NoValueStaysNone()
            => Assert.Null("log(10, x)".Compile<int, int?>("x")(-1));
    }
}
