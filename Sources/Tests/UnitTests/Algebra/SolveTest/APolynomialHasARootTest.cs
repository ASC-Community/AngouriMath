//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Core;
using AngouriMath.Extensions;
using AngouriMath.Functions.Algebra.AnalyticalSolving;
using Xunit;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Set;

namespace AngouriMath.Tests.Algebra
{
    /// <summary>
    /// A polynomial of degree one or more has a root over the complex numbers, so where every
    /// candidate a solver found for one fails its check, the solver failed, and the empty set
    /// would claim there is no root. <c>(x + 1)^3 = 2</c> and
    /// <c>31x^4 - 62x^3 + 33x^2 - 2x - 1 = 0</c> were answered <c>{ }</c> that way. Asked here of
    /// the check itself, with candidates that fail, since no polynomial reaches it so any more.
    /// </summary>
    [Trait("Area", "Algebra")]
    public sealed class APolynomialHasARootTest
    {
        [Theory]
        [InlineData("x^2 - 2")]
        [InlineData("(x + 1)^3 - 2")]
        [InlineData("31x^4 - 62x^3 + 33x^2 - 2x - 1")]
        public void APolynomialWhoseCandidatesAllFailIsLeftUnsolved(string polynomial)
            => Assert.IsType<ConditionalSet>(
                StatementSolver.WithoutSpuriousRoots(new FiniteSet((Entity)5, (Entity)7), polynomial.ToEntity(), "x"));

        /// <summary>
        /// The roots that hold are not an answer either. A polynomial as written has no root a
        /// rewrite could have added, so a candidate that fails it is the solver's number, and the
        /// ones that pass are not known to be all: <c>{ 2 }</c> for <c>x^2 - 4</c> leaves out -2. This
        /// asserted <c>{ 2 }</c> until a degree-twelve polynomial with roots near 1e-12 was answered
        /// with one root of twelve that way.
        /// </summary>
        [Fact]
        public void APolynomialWithSomeCandidatesFailingIsLeftUnsolved()
            => Assert.IsType<ConditionalSet>(
                StatementSolver.WithoutSpuriousRoots(new FiniteSet((Entity)2, (Entity)5), "x^2 - 4".ToEntity(), "x"));

        /// <summary>The candidates that all hold are the answer, untouched.</summary>
        [Fact]
        public void CandidatesThatAllHoldAreKept()
            => Assert.Equal("{ 2, -2 }".ToEntity(),
                StatementSolver.WithoutSpuriousRoots(new FiniteSet((Entity)2, (Entity)(-2)), "x^2 - 4".ToEntity(), "x").InnerSimplified);

        /// <summary>
        /// An equation that is not a polynomial can have no root, and its empty set is an answer:
        /// <c>sqrt(x) = -1</c>. So can a polynomial over the reals: <c>x^2 + 1 = 0</c>, where a candidate
        /// that is not real fails.
        /// </summary>
        [Fact]
        public void TheOthersCanHaveNoRoot()
        {
            Assert.Equal(Empty, StatementSolver.WithoutSpuriousRoots(new FiniteSet((Entity)1), "sqrt(x) + 1".ToEntity(), "x"));
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            Assert.Equal(Empty, StatementSolver.WithoutSpuriousRoots(new FiniteSet("2i".ToEntity()), "x^2 + 1".ToEntity(), "x"));
        }

        /// <summary>
        /// But a real candidate that fails a polynomial over the reals is the solver's number for a root it did
        /// not find, as it is over the complex numbers, and the roots that pass are not known to be all of them:
        /// <c>x^2 + x - 1e-60 = 0</c> was answered <c>{ -1 }</c>, its root near <c>1e-60</c> having come out as 0.
        /// This asserted the empty set for the candidate 5 of <c>x^2 + 1</c>, which no solver gives.
        /// https://github.com/asc-community/AngouriMath/issues/2793
        /// </summary>
        [Theory]
        [InlineData("x^2 + 1")]
        [InlineData("x^2 + x - 1e-60")]
        public void OverTheRealsARealCandidateThatFailsLeavesItUnsolved(string polynomial)
        {
            using var _ = MathS.Settings.Codomain.Set(Domain.Real);
            Assert.IsType<ConditionalSet>(StatementSolver.WithoutSpuriousRoots(new FiniteSet((Entity)(-1), (Entity)5), polynomial.ToEntity(), "x"));
        }
    }
}
