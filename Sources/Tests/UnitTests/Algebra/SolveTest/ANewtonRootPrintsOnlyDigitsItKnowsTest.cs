//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath;
using AngouriMath.Extensions;
using PeterO.Numbers;
using System.Linq;
using Xunit;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Number;

namespace AngouriMath.Tests.Algebra.SolveTest
{
    /// <summary>
    /// A root found by Newton's method was computed in <c>double</c> and widened to an <c>EDecimal</c>, which keeps
    /// every digit of the binary fraction: <c>cos(x) = x</c> was <c>0.7390851332151606722931092008366249501705169677734375</c>,
    /// right to sixteen digits of fifty. Every digit printed must be right.
    /// https://github.com/asc-community/AngouriMath/issues/2613
    /// </summary>
    /// <remarks>The reference values are mpmath's, at sixty digits.</remarks>
    [Trait("Area", "Algebra")]
    public sealed class ANewtonRootPrintsOnlyDigitsItKnowsTest
    {
        /// <summary>
        /// Whether <paramref name="part"/> is within one unit of its own last digit of <paramref name="truth"/>, and has
        /// at least <paramref name="digits"/> digits after the point.
        /// </summary>
        private static void EveryDigitIsRight(EDecimal part, string truth, int digits)
        {
            var reference = EDecimal.FromString(truth);
            var ulp = EDecimal.Create(EInteger.One, part.Exponent);
            var error = part.Subtract(reference).Abs();
            // The reference has sixty digits; a part with more is checked to the reference's own.
            var tolerance = ulp.CompareTo(EDecimal.Create(1, -58)) < 0 ? EDecimal.Create(1, -58) : ulp;
            Assert.True(error.CompareTo(tolerance) <= 0, $"{part} is not {truth} to its last digit");
            Assert.True(-part.Exponent.ToInt32Checked() >= digits, $"{part} has fewer than {digits} digits");
        }

        private static Complex[] Roots(string equation)
            => Assert.IsType<Set.FiniteSet>(equation.ToEntity().Solve("x")).Elements.Select(root => (Complex)root.Evaled).ToArray();

        [Fact]
        public void TheRealRootOfCosXEqualsX()
        {
            var root = Assert.Single(Roots("cos(x) = x"), root => root.ImaginaryPart.IsZero);
            EveryDigitIsRight(root.RealPart.EDecimal, "0.739085133215160641655312087673873404013411758900757464965681", 50);
        }

        [Fact]
        public void AComplexRootOfCosXEqualsX()
        {
            var root = Assert.Single(Roots("cos(x) = x"), root =>
                System.Math.Abs(root.RealPart.EDecimal.ToDouble() + 2.4869) < 1e-3 && root.ImaginaryPart.EDecimal.ToDouble() > 0);
            EveryDigitIsRight(root.RealPart.EDecimal, "-2.48688569890856023069695703435065797942282855288883147897824", 50);
            EveryDigitIsRight(root.ImaginaryPart.EDecimal, "1.80936134129570331901627610019401132560007622440538558824467", 50);
        }

        [Theory]
        [InlineData("x - e^(1 - ln(x)) = 0", "1.64872127070012814684865078781416357165377610071014801157508")]
        [InlineData("x - e^(2 - ln(x)) = 0", "2.71828182845904523536028747135266249775724709369995957496697")]
        public void APlusOrMinusSqrtOfAPowerOfE(string equation, string positive)
        {
            var roots = Roots(equation);
            Assert.Equal(2, roots.Length);
            foreach (var root in roots)
            {
                Assert.True(root.ImaginaryPart.IsZero);
                EveryDigitIsRight(root.RealPart.EDecimal.Abs(), positive, 50);
            }
        }

        [Fact]
        public void ASystemAnsweredByNewton()
        {
            var solutions = MathS.Equations("ln(x) + ln(y) - 1", "x - y").Solve("x", "y");
            Assert.NotNull(solutions);
            var x = Assert.IsAssignableFrom<Real>(solutions![0, 0].Evaled);
            // Exact or refined: its value is sqrt(e) to fifty digits either way.
            EveryDigitIsRight(x.EDecimal.RoundToPrecision(EContext.ForPrecision(55)),
                "1.64872127070012814684865078781416357165377610071014801157508", 50);
        }

        // The public search, asked by name, refines as well.
        [Fact]
        public void SolveNtRefines()
        {
            var root = Assert.Single("cos(x) - x".ToEntity().SolveNt("x"), root => root.ImaginaryPart.IsZero);
            EveryDigitIsRight(root.RealPart.EDecimal, "0.739085133215160641655312087673873404013411758900757464965681", 50);
        }

        // An odd root of a negative number is the real one in the steps as in the search. With downcasting off it was
        // the principal one, and the steps from 33.514... went elsewhere: the root was left at the digits of a double.
        [Fact]
        public void TheRootThatNeedsTheRealCubeRootIsRefinedToo()
        {
            var root = Assert.Single(Roots("(3 - 4x)^(1/3) + sqrt(4 + 4x) = 3"), root => root.RealPart.EDecimal.ToDouble() > 8);
            EveryDigitIsRight(root.RealPart.EDecimal, "8.378555351311165946188939565091205774681881502134607354499795", 50);
        }

        // The cube-root equations of the solver's rescaled cross-check, x written as 10^-30 x, whose roots are those of
        // the equation as written times 10^30. Refined without downcasting, the steps left some of them out.
        [Theory]
        [InlineData("(2 - 3x)^(1/3) + sqrt(1 - x) = 3 - 4x", 4)]
        [InlineData("(-4 - x)^(1/3) + sqrt(-2 - 2x) = 3 + x", 1)]
        [InlineData("(3 + 3x - 3x^2)^(1/3) + sqrt(-2 - 3x) = -1", 1)]
        public void ARescaledEquationKeepsEveryRoot(string equation, int count)
        {
            var asWritten = Roots(equation);
            Assert.Equal(count, asWritten.Length);
            var rescaled = Roots(System.Text.RegularExpressions.Regex.Replace(equation, "(?<![a-z])x(?![a-z])", "(10^(-30) * x)"));
            Assert.Equal(count, rescaled.Length);
            foreach (var root in asWritten)
            {
                var expected = root.RealPart.EDecimal.Multiply(EDecimal.FromString("1E30"));
                Assert.Contains(rescaled, other =>
                    other.RealPart.EDecimal.Subtract(expected).Abs().CompareTo(expected.Abs().Multiply(EDecimal.FromString("1E-8"))) <= 0);
            }
        }

        /// <summary>
        /// sin(u) - 1 has a double root where u = pi/2, and Newton's steps go to a double root only linearly: the root
        /// 0.8241... of sin(arcsin(x^2) + x) = 1 came back as thirty points around it, off the real line by up to
        /// 3 10^-7, and over the reals every one was dropped and the answer was { }. A multiple root is carried to a
        /// simple root of a derivative, and given to every digit.
        /// https://github.com/asc-community/AngouriMath/issues/3042
        /// </summary>
        [Fact]
        public void ADoubleRootOverTheReals()
        {
            using var _ = MathS.Settings.Codomain.Set(AngouriMath.Core.Domain.Real);
            var root = Assert.Single(Roots("sin(arcsin(x^2) + x) = 1"));
            Assert.True(root.ImaginaryPart.IsZero);
            EveryDigitIsRight(root.RealPart.EDecimal, "0.824132312302522422960956785771991108142689866748289991732617", 50);
        }

        /// <summary>Over the complex numbers the same root is answered once, and not as a cloud of points near it.</summary>
        [Fact]
        public void ADoubleRootIsAnsweredOnce()
        {
            var near = Roots("sin(arcsin(x^2) + x) = 1").Where(root => ((Complex)(root - 0.8241)).Abs().EDecimal.ToDouble() < 1e-3).ToArray();
            var root = Assert.Single(near);
            Assert.True(root.ImaginaryPart.IsZero);
            EveryDigitIsRight(root.RealPart.EDecimal, "0.824132312302522422960956785771991108142689866748289991732617", 50);
        }

        /// <summary>
        /// On the imaginary axis x^2 is on arcsin's cut, and sin(arcsin(x^2) + x) = -1 continued from Re x &lt; 0 has double
        /// roots at +-1.6213...i and +-2.5939...i, the t where t^2 = cosh(t). As defined, only -1.6213...i and -2.5939...i are
        /// roots, where arcsin(x^2) + x = -pi/2; at 1.6213...i the expression is -11.8 and at 2.5939...i -88.5. The steps
        /// from beside the axis crossed it, and the answer held twenty points given to seven digits, such as
        /// -7.967625E-7 + 2.5939161320822i, none of them a root.
        /// https://github.com/asc-community/AngouriMath/issues/3054
        /// </summary>
        [Fact]
        public void ARootOnABranchCutIsAnsweredOnTheCutAndANearRootBesideItIsNot()
        {
            var roots = Roots("sin(arcsin(x^2) + x) = -1");
            foreach (var root in roots)
                Assert.True(((Complex)"sin(arcsin(x^2) + x) + 1".ToEntity().Substitute("x", root).Evaled).Abs().EDecimal.CompareTo(EDecimal.Create(1, -30)) < 0,
                    $"{root} is no root");
            foreach (var notARoot in new[] { 1.6213479461, 2.5939160905 })
                Assert.DoesNotContain(roots, root => ((Complex)(root - Complex.Create(0, notARoot))).Abs().EDecimal.ToDouble() < 1e-3);
            foreach (var (near, truth) in new[] { (1.6213479461, "1.62134794610325234994504660867420989752596183670576956363471"),
                (2.5939160905, "2.593916090494263062783734730466653168174147200325199004476402") })
            {
                var root = Assert.Single(roots, root => ((Complex)(root - Complex.Create(0, -near))).Abs().EDecimal.ToDouble() < 1e-3);
                Assert.True(root.RealPart.IsZero);
                // Every digit given is the root's, and how many are given depends on which of the steps reached the
                // root first, which the last bits of the search's doubles decide: on Linux -2.5939...i has 76 digits,
                // and on Windows it had 27. Twenty is far past the seven of the points that were answered before.
                EveryDigitIsRight(root.ImaginaryPart.EDecimal.Negate(), truth, 20);
            }
        }

        /// <summary>
        /// cos(u) - 1 is double at u = 0: cos(arcsin(x^2) + x) = 1 had -0.87672621235304, of which only eight digits are
        /// the root's.
        /// https://github.com/asc-community/AngouriMath/issues/3042
        /// </summary>
        [Fact]
        public void ADoubleRootGivenOnlyTheDigitsItKnows()
        {
            using var _ = MathS.Settings.Codomain.Set(AngouriMath.Core.Domain.Real);
            var roots = Roots("cos(arcsin(x^2) + x) = 1");
            Assert.Equal(2, roots.Length);
            Assert.Contains(roots, root => root.IsZero);
            var negative = Assert.Single(roots, root => !root.IsZero);
            Assert.True(negative.ImaginaryPart.IsZero);
            EveryDigitIsRight(negative.RealPart.EDecimal, "-0.876726215395062445972118643141928139971685451401304995589643", 50);
        }

        /// <summary>
        /// A root where the expression touches 0 without changing sign is no sign change the real scan sees, and
        /// sin(arcsin(x/2) + x^2) = -1, which touches at 1.8714..., where arcsin(x/2) + x^2 = 3 pi/2, was answered { }
        /// over the reals: no point of the grid went there.
        /// https://github.com/asc-community/AngouriMath/issues/3042
        /// </summary>
        [Fact]
        public void ARootWhereTheExpressionTouchesZero()
        {
            using var _ = MathS.Settings.Codomain.Set(AngouriMath.Core.Domain.Real);
            var root = Assert.Single(Roots("sin(arcsin(x/2) + x^2) = -1"));
            Assert.True(root.ImaginaryPart.IsZero);
            EveryDigitIsRight(root.RealPart.EDecimal, "1.871402519826653475840905686253336601263959944448052641338", 50);
        }

        /// <summary>
        /// sin(x + sin(x)/2) = 1 is solved in t = e^(i x), where its double root x = 1.1206... is a double root too. One
        /// of the candidates around it was carried to that root by the steps for a multiple root, but the expression came
        /// out 1.9 10^-111 there rather than 0, and it was answered beside the root to the fourteen digits the search
        /// found it to, 8 10^-8 off, as a fourth family ln(0.43513088001432 + 0.90036730014279i) / i + 2 pi n. A candidate
        /// whose steps settle at a root another candidate was carried to is a copy of it.
        /// https://github.com/asc-community/AngouriMath/issues/3046
        /// </summary>
        /// <remarks>
        /// The number of families is not asserted. The equation has infinitely many roots off the real line, and which of
        /// them the search reaches depends on the last digits of double arithmetic: the one at t = -16.6 - 61.8i, outside the
        /// grid it starts from, is reached from a single start, and a few units in the last place of the values the search
        /// computes are enough to lose it, as Windows' runtime does.
        /// </remarks>
        [Fact]
        public void ACandidateCarriedToARootAlreadyFoundIsACopyOfIt()
        {
            var family = Assert.IsType<Set.IndexedUnionf>("sin(x + sin(x)/2) = 1".ToEntity().Solve("x"));
            var members = Assert.IsType<Set.FiniteSet>(family.Body.Substitute(family.Var, 0)).Elements
                .Select(member => (Complex)member.Evaled).ToArray();
            // Every member is a root, which the near-copy, with a residual of about 10^-15, was not.
            foreach (var member in members)
                Assert.True(((Complex)"sin(x + sin(x)/2) - 1".ToEntity().Substitute("x", member).Evaled).Abs().EDecimal
                    .CompareTo(EDecimal.Create(1, -40)) < 0, $"{member} is not a root");
            var root = Assert.Single(members, member => ((Complex)(member - 1.1206)).Abs().EDecimal.ToDouble() < 1e-3);
            Assert.True(((Complex)root).ImaginaryPart.EDecimal.Abs().CompareTo(EDecimal.FromString("1E-80")) < 0);
            EveryDigitIsRight(root.RealPart.EDecimal, "1.1206127155000230461947829948770696147784481979644974764724138", 50);
        }
    }
}
