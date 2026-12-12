//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Core;
using AngouriMath.Extensions;
using Xunit;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Set;

namespace AngouriMath.Tests.Algebra
{
    /// <summary>
    /// Over the reals a root is where the equation has a real value: <c>sqrt(x) = sqrt(-2 - x)</c> is
    /// <c>i = i</c> at <c>x = -1</c>, a root over the complex numbers, and was answered <c>{ -1 }</c> over
    /// the reals too, where neither radicand can be negative.
    /// https://github.com/asc-community/AngouriMath/issues/2886
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class OverTheRealsARootWhereTheEquationHasNoRealValueTest
    {
        private static Set OverTheReals(string equation)
        {
            using (MathS.Settings.Codomain.Set(Domain.Real))
                return equation.ToEntity().Solve("x");
        }

        [Theory]
        [InlineData("sqrt(x) = sqrt(-2 - x)")]
        [InlineData("sqrt(x - 1) = 2 sqrt(-x - 1)")]
        [InlineData("sqrt(x^2 - 4) = sqrt(-x^2 - 1)")]
        [InlineData("(x - 4)^(1/4) = (4 x - 4)^(1/4)")]
        [InlineData("sqrt(x) = i")]
        [InlineData("sqrt(x) - sqrt(-2 - x) = 0")]
        [InlineData("sqrt(-5 - x) sqrt(x - 2) = 0")]
        // A decimal root, -0.1301..., where 4 x - 5 is near -5.5.
        [InlineData("(4 x - 5)^(1/4) = 2 (2 x - 5 x^2)^(1/4)")]
        // Already { }: the logarithm solver asks its arguments to be positive.
        [InlineData("ln(x) = ln(-2 - x)")]
        public void Issue2886_HasNoRealRoot(string equation)
            => Assert.Equal(Empty, OverTheReals(equation));

        /// <summary>Over the complex numbers each of these is a root, and stays one.</summary>
        [Theory]
        [InlineData("sqrt(x) = sqrt(-2 - x)", "-1")]
        [InlineData("sqrt(x) = i", "-1")]
        [InlineData("(x - 4)^(1/4) = (4 x - 4)^(1/4)", "0")]
        public void Issue2886_OverTheComplexNumbersTheRootIsKept(string equation, string root)
            => Assert.Equal(new FiniteSet(root.ToEntity()), equation.ToEntity().Solve("x"));

        /// <summary>
        /// A root on the boundary of the real domain, and an odd root of a negative radicand, which is real
        /// here, are kept.
        /// </summary>
        [Theory]
        [InlineData("sqrt(x) = sqrt(-x)", "0")]
        [InlineData("x^(1/3) = (2 x + 1)^(1/3)", "-1")]
        [InlineData("x^(1/5) = (3 x + 2)^(1/5)", "-1")]
        [InlineData("sqrt(x + 3) = sqrt(2 x + 4)", "-1")]
        // And only the root where the equation has a value goes.
        [InlineData("(sqrt(x) - 1)(x + 1) = 0", "1")]
        [InlineData("x sqrt(-3 - 2 x) = 0", "-3/2")]
        [InlineData("sqrt(1 + 2 x) = sqrt(2 - 3 x - 2 x^2)", "(-5 + sqrt(33)) / 4")]
        public void Issue2886_ARealRootIsKept(string equation, string root)
            => Assert.Equal(new FiniteSet(root.ToEntity()), OverTheReals(equation));
    }
}
