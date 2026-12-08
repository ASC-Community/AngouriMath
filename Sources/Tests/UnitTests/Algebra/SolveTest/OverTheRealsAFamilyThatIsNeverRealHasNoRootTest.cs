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
    /// Over the reals a family of roots <c>c + k n</c>, with <c>k</c> real, whose <c>c</c> is not
    /// real has no real member, since every member has the imaginary part of <c>c</c>:
    /// <c>sin(x) = 2</c> was answered <c>union({ arcsin(2) + 2 pi n, pi - arcsin(2) + 2 pi n }, n in ZZ)</c>.
    /// https://github.com/asc-community/AngouriMath/issues/2792
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class OverTheRealsAFamilyThatIsNeverRealHasNoRootTest
    {
        private static Set OverTheReals(string equation)
        {
            using (MathS.Settings.Codomain.Set(Domain.Real))
                return equation.ToEntity().Solve("x");
        }

        [Theory]
        [InlineData("sin(x) = 2")]
        [InlineData("sin(x) = -7/2")]
        [InlineData("sin(x) = sqrt(5)")]
        [InlineData("sin(x) = pi")]
        [InlineData("cos(x) = 3")]
        [InlineData("cos(x) = -3/2")]
        [InlineData("sec(x) = 1/2")]
        [InlineData("cosec(x) = -1/3")]
        [InlineData("sin(2x + 1) = 3")]
        [InlineData("cos(x/2 - 1) = 5/4")]
        [InlineData("sin(x)^2 = 4")]
        [InlineData("sin(x)^2 = -5")]
        [InlineData("e^sin(x) = 10")]
        // Off the real line: sin and cos of a real x are real, and tan and cotan too.
        [InlineData("sin(x) = i")]
        [InlineData("cos(-3x + 2) = 1 + i")]
        [InlineData("tan(x) = 2i")]
        [InlineData("tan(x) = 1/2 i")]
        [InlineData("cotan(x) = 2i")]
        [InlineData("tan(2x + 1) = -3 + 2i")]
        public void HasNoRealRoot(string equation)
            => Assert.Equal(Empty, OverTheReals(equation));

        [Fact]
        public void SolveEquationHasNoRealRootEither()
        {
            Set solved;
            using (MathS.Settings.Codomain.Set(Domain.Real))
                solved = "sin(x) - 2".ToEntity().SolveEquation("x");
            Assert.Equal(Empty, solved);
        }

        /// <summary>A family whose members are real, or that depends on a parameter, is answered as over the complex numbers.</summary>
        [Theory]
        [InlineData("sin(x) = 1/2")]
        [InlineData("sin(x) = -1")]
        [InlineData("cos(3x - 2) = 1/3")]
        [InlineData("tan(x) = 2")]
        [InlineData("cotan(x) = -5")]
        [InlineData("sec(x) = 2")]
        [InlineData("sin(x) = a")]
        public void AFamilyThatCanBeRealIsKept(string equation)
        {
            var overTheReals = OverTheReals(equation);
            Assert.True(overTheReals is IndexedUnionf or Unionf, overTheReals.ToString());
            Assert.Equal(equation.ToEntity().Solve("x"), overTheReals);
        }

        /// <summary>Only the family that is never real goes from an answer with another.</summary>
        [Fact]
        public void TheOtherRootsStay()
        {
            Assert.Equal(OverTheReals("sin(x) = 1/2"), OverTheReals("(sin(x) - 1/2)(cos(x) - 3) = 0"));
            Assert.Equal(new FiniteSet(1), OverTheReals("(x - 1)(sin(x) - 2) = 0"));
        }

        /// <summary>Over the complex numbers, the default, the family is still answered.</summary>
        [Fact]
        public void OverTheComplexNumbersTheFamilyIsAnswered()
            => Assert.IsType<IndexedUnionf>("sin(x) = 2".ToEntity().Solve("x"));
    }
}
