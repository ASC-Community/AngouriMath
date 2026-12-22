//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath;
using AngouriMath.Extensions;
using Xunit;
using static AngouriMath.Entity;

namespace AngouriMath.Tests.Core
{
    /// <summary>
    /// The binomial coefficient's identities: Pascal's rule, the chairperson identity and the
    /// symmetry as rewrite rules, and the binomial theorem read backwards for a sum written
    /// with <c>binomial(n, k)</c>. Item 7 of the #1409 docket (Sullivan and Mackey,
    /// §8.4: Props 8.4.1–8.4.4, Thm 8.4.8, Ex 8.4.9, §8.4.5 Try 3).
    /// <see href="https://github.com/asc-community/AngouriMath/issues/1409"/>
    /// </summary>
    [Trait("Area", "Core")]
    public sealed class BinomialIdentityTest
    {
        /// <summary>Props 8.4.1–8.4.3 as equalities of symbols, decided by rewriting one side into the other.</summary>
        [Theory]
        [InlineData("binomial(n, k) = binomial(n - 1, k) + binomial(n - 1, k - 1)")]
        [InlineData("binomial(n + 1, k + 1) = binomial(n, k + 1) + binomial(n, k)")]
        [InlineData("k * binomial(n, k) = n * binomial(n - 1, k - 1)")]
        public void AnIdentityIsTrue(string identity)
            => Assert.Equal(Boolean.True, identity.ToEntity().Simplify());

        /// <summary>The rewrites themselves, each in the direction that collects.</summary>
        [Theory]
        [InlineData("binomial(n - 1, k) + binomial(n - 1, k - 1)", "binomial(n, k)")]
        [InlineData("binomial(n, n - 1/2)", "binomial(n, 1/2)")]
        [InlineData("binomial(n^2, n^2 - 1/2)", "binomial(n^2, 1/2)")]
        [InlineData("n * binomial(n - 1, k - 1)", "k * binomial(n, k)")]
        [InlineData("binomial(7, 3) + binomial(7, 2)", "56")]
        public void ARewriteCollects(string input, string expected)
            => Assert.Equal(expected.ToEntity(), input.ToEntity().Simplify());

        /// <summary>The symmetry fires only where the complement is the smaller expression: <c>binomial(n, 2)</c> stays.</summary>
        [Fact]
        public void TheSymmetryPrefersTheSmallerLowerIndex()
        {
            Assert.Equal("binomial(n, 2)".ToEntity(), "binomial(n, 2)".ToEntity().Simplify());
            Assert.Equal("binomial(n, k)".ToEntity(), "binomial(n, k)".ToEntity().Simplify());
        }

        /// <summary>
        /// Prop 8.4.1 is of a whole <c>n &gt;= 0</c>. At a negative whole <c>n</c> a coefficient is a
        /// polynomial in <c>n</c> at a whole <c>k &gt;= 0</c> and zero at a negative one, and
        /// <c>n - k</c> is negative where <c>k</c> is not: <c>binomial(-1, 0)</c> is 1 and
        /// <c>binomial(-1, -1)</c> is 0. So the symmetry is not a rewrite of an <c>n</c> of unknown sign.
        /// https://github.com/asc-community/AngouriMath/issues/3071
        /// </summary>
        [Theory]
        [InlineData("binomial(n, n - k)")]
        [InlineData("binomial(n, n - 2)")]
        [InlineData("binomial(n, n)")]
        [InlineData("binomial(n, n + 1)")]
        [InlineData("binomial(m - k, m - k)")]
        [InlineData("binomial(n, k) - binomial(n, n - k)")]
        [InlineData("binomial(n + 1, k + 1) - binomial(n + 1, n - k)")]
        public void Issue3071_TheSymmetryKeepsTheValueAtANegativeUpperIndex(string input)
        {
            var simplified = input.ToEntity().Simplify();
            foreach (var n in new[] { -3, -2, -1, 0, 1, 4 })
                foreach (var k in new[] { -4, -2, -1, 0, 1, 2, 5 })
                    foreach (var m in new[] { -3, 0, 2 })
                    {
                        Entity At(Entity of) => of.Substitute("n", n).Substitute("k", k).Substitute("m", m).Evaled;
                        Assert.Equal(At(input.ToEntity()), At(simplified));
                    }
        }

        /// <summary>
        /// In a range from 0 neither the index nor the end is negative, and in one to <c>n</c> neither is
        /// <c>n - k</c>, so a sum over it is closed through the symmetry, and at an empty range is the sum of nothing.
        /// </summary>
        [Theory]
        [InlineData("sum(binomial(k, k - 1), k, 0, n)")]
        [InlineData("sum(binomial(k, k + 1), k, 0, n)")]
        [InlineData("sum((2 k + 1) * binomial(k, k + 2), k, 1, n - 1)")]
        [InlineData("sum(k * binomial(n, n - k), k, 0, n)")]
        [InlineData("sum(binomial(n, n - k)^2, k, 0, n)")]
        [InlineData("sum(k * binomial(2 n, 2 n - k), k, 0, 2 n)")]
        [InlineData("product(binomial(k, k + 1), k, 0, n)")]
        [InlineData("sum(2^k * binomial(n - k, n - k), k, -4, n - 1)")]
        [InlineData("sum(k * binomial(n - k, n - k), k, -4, n)")]
        public void Issue3071_ASumWithNoNegativeUpperIndexIsClosedThroughTheSymmetry(string input)
        {
            var closed = input.ToEntity().Simplify();
            Assert.DoesNotContain(closed.Nodes, static node => node is Summationf or Productf);
            foreach (var n in new[] { -3, -1, 0, 1, 2, 5, 8 })
                Assert.Equal(input.ToEntity().Substitute("n", n).Evaled, closed.Substitute("n", n).Evaled);
        }

        /// <summary>From below 0 the index is negative, where <c>binomial(k, k - 1)</c> is 0 and <c>binomial(k, 1)</c> is <c>k</c>.</summary>
        [Fact]
        public void Issue3071_ASumFromBelowZeroIsNot()
        {
            var sum = "sum(binomial(k, k - 1), k, -3, n)".ToEntity();
            foreach (var n in new[] { -4, -3, -1, 0, 1, 4 })
                Assert.Equal(sum.Substitute("n", n).Evaled, sum.Simplify().Substitute("n", n).Evaled);
        }

        /// <summary>The symmetry of whole numbers is decided over those it is true of, and refuted over the others.</summary>
        [Theory]
        [InlineData("forall n in ZZ* : forall k in ZZ : binomial(n, k) = binomial(n, n - k)", true)]
        [InlineData("forall n in ZZ* : forall k in ZZ* : binomial(n, n - k) = binomial(n, k)", true)]
        [InlineData("forall n in ZZ* : binomial(n, n - 2) = binomial(n, 2)", true)]
        [InlineData("forall n in ZZ+ : forall k in ZZ : binomial(2 n, 2 n - k) = binomial(2 n, k)", true)]
        [InlineData("forall n in ZZ : forall k in ZZ : binomial(n, n - k) = binomial(n, k)", false)]
        [InlineData("forall n in ZZ : binomial(n, n - 2) = binomial(n, 2)", false)]
        public void Issue3071_TheSymmetryIsOfAWholeUpperIndexNotNegative(string statement, bool holds)
            => Assert.Equal(holds ? Boolean.True : Boolean.False, statement.ToEntity().Evaled);

        /// <summary>
        /// Thm 8.4.8, Prop 8.4.4, §8.4.5 Try 3 and Ex 8.4.9: the sum written with the node, in closed form.
        /// Where the base may be zero the value at <c>n = 0</c> comes first, since the power is
        /// <c>0^0</c> there and has no value: https://github.com/asc-community/AngouriMath/issues/2927.
        /// </summary>
        [Theory]
        [InlineData("sum(binomial(n, k), k, 0, n)", "piecewise((2 ^ n) provided (n >= 0), 0 provided True)")]
        [InlineData("sum(binomial(n, k) * 2^(n - k), k, 0, n)", "piecewise((3 ^ n) provided (n >= 0), 0 provided True)")]
        [InlineData("sum(binomial(n, k) * x^k * y^(n - k), k, 0, n)", "piecewise(1 provided (n = 0), ((x + y) ^ n) provided (n >= 0), 0 provided True)")]
        [InlineData("sum(binomial(n, n - k) * x^k, k, 0, n)", "piecewise(1 provided (n = 0), ((x + 1) ^ n) provided (n >= 0), 0 provided True)")]
        [InlineData("sum(binomial(4, k) * 2^(4 - k), k, 0, 4)", "81")]
        [InlineData("sum(binomial(10, k), k, 0, 10)", "1024")]
        public void ABinomialSumIsTheTheoremReadBackwards(string sum, string expected)
            => Assert.Equal(expected.ToEntity().Evaled, sum.ToEntity().Evaled);

        /// <summary>
        /// Ex 8.4.9: the alternating sum is <c>0^n</c>, which is <c>1</c> at <c>n = 0</c> and
        /// <c>0</c> above it. Written as the power it carried a condition the piecewise read as
        /// no value, and the sum was <c>0</c> at <c>n = 0</c> where it is <c>1</c> -- in the
        /// factorial spelling too, which is fixed by the same arm.
        /// </summary>
        [Theory]
        [InlineData("sum(binomial(n, k) * (-1)^k, k, 0, n)", "piecewise(1 provided (n = 0), 0 provided True)")]
        [InlineData("sum(n! / (k! * (n - k)!) * (-1)^k, k, 0, n)", "piecewise(1 provided (n = 0), 0 provided True)")]
        [InlineData("sum(binomial(0, k) * (-1)^k, k, 0, 0)", "1")]
        [InlineData("sum(binomial(4, k) * (-1)^k, k, 0, 4)", "0")]
        public void TheAlternatingSumIsOneAtZero(string sum, string expected)
            => Assert.Equal(expected.ToEntity().Evaled, sum.ToEntity().Evaled);
    }
}
