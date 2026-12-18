//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Linq;
using AngouriMath.Core;
using AngouriMath.Extensions;
using Xunit;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Set;

namespace AngouriMath.Tests.Algebra
{
    /// <summary>
    /// Over the reals, <c>e^u = e^c</c> with <c>u</c> not real at every real <c>x</c> was solved as
    /// <c>u = c + 2 pi i n</c> for every whole <c>n</c>: <c>e^(x + 1 - sqrt(x)) = e^(5/3)</c> was
    /// <c>union({ ... -2 pi i n ... }, n in ZZ)</c>, whose only real member is at <c>n = 0</c>. A root
    /// over the reals leaves every node a value, so <c>sqrt(x)</c> is real there, and so is <c>u</c>.
    /// https://github.com/asc-community/AngouriMath/issues/3003
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class OverTheRealsAnExponentHasItsRealValueTest
    {
        private static Set OverTheReals(string equation)
        {
            using (MathS.Settings.Codomain.Set(Domain.Real))
                return equation.ToEntity().Solve("x");
        }

        /// <summary>Each root is a real number, a root, and the roots are all of them.</summary>
        [Theory]
        [InlineData("e^(x + 1 - sqrt(x)) = e^(5/3)", "((1 + sqrt(11/3)) / 2)^2")]
        [InlineData("2^(x - sqrt(x)) = 8", "(7 + sqrt(13)) / 2")]
        [InlineData("e^sqrt(x) = e^2", "4")]
        [InlineData("e^(x sqrt(x)) = 1", "0")]
        [InlineData("e^(sqrt(x) + sqrt(1 - x)) = e^(5/4)", "1/2 - 5 sqrt(7) / 32", "1/2 + 5 sqrt(7) / 32")]
        [InlineData("e^(sqrt(x) + 1 / sqrt(x)) = e^(5/2)", "1/4", "4")]
        // u = sqrt(x) has u^4 - u - 2 = 0; mpmath: x = 1.83117720720833690413.
        [InlineData("3^(x^2 - sqrt(x)) = 9", "1.83117720720833690413")]
        // The argument has a number off the real line in it as well, and is real nowhere.
        [InlineData("e^(x + sqrt(x) + i) = e^(2 + i)", "1")]
        public void IsAnsweredWithItsRealRoots(string equation, params string[] roots)
        {
            var solved = Assert.IsType<FiniteSet>(OverTheReals(equation));
            Assert.Equal(roots.Length, solved.Count);
            foreach (var root in solved)
            {
                Assert.Empty(root.Vars);
                var value = Assert.IsAssignableFrom<Entity.Number.Real>(root.EvalNumerical());
                Assert.Contains(roots, expected => ((Entity.Number.Complex)(value - expected.ToEntity().EvalNumerical()).EvalNumerical()).Abs() < 1e-10);
            }
        }

        /// <summary>
        /// Where it has no real root, none is answered. At <c>-4 pi^2</c>, <c>e^(x - sqrt(x))</c> is
        /// <c>e^(-4 pi^2)</c> through <c>sqrt(-4 pi^2) = 2 pi i</c>, which is no value over the reals.
        /// </summary>
        [Theory]
        [InlineData("e^(x - sqrt(x)) = e^(-4 pi^2)")]
        [InlineData("e^(x + sqrt(-x)) = e^3")]
        [InlineData("2^(x^2 + sqrt(x)) = 2^(-3)")]
        [InlineData("e^(x + i) = 2")]
        public void HasNoRealRoot(string equation)
            => Assert.Equal(Empty, OverTheReals(equation));

        /// <summary>A system with the same shape has the one row.</summary>
        [Fact]
        public void ASystemHasTheRealRowAlone()
        {
            Matrix? solved;
            using (MathS.Settings.Codomain.Set(Domain.Real))
                solved = MathS.Equations("e^(x + 1 - sqrt(x)) - e^(5/3)", "y - x").Solve("x", "y");
            Assert.NotNull(solved);
            Assert.Equal(1, solved!.RowCount);
            var root = "((1 + sqrt(11/3)) / 2)^2".ToEntity();
            for (var column = 0; column < 2; column++)
            {
                Assert.Empty(solved[0, column].Vars);
                Assert.True(((Entity.Number.Complex)(solved[0, column] - root).EvalNumerical()).Abs() < 1e-10);
            }
        }

        /// <summary>Over the complex numbers each whole turn is still a root.</summary>
        [Fact]
        public void OverTheComplexNumbersTheFamilyIsKept()
            => Assert.IsNotType<FiniteSet>("e^(x + 1 - sqrt(x)) = e^(5/3)".ToEntity().Solve("x"));
    }
}
