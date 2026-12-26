//
// Copyright (c) 2019-2022 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Linq;
using AngouriMath;
using AngouriMath.Extensions;
using Xunit;

namespace AngouriMath.Tests.Common
{
    /// <summary>
    /// Regression tests for evaluation, limits and the equation solvers.
    /// Each test names the issue it locks down, so a future refactor that
    /// reintroduces the bug fails loudly.
    /// </summary>
    [Trait("Area", "Common")]
    public sealed class SolverRegressionTest
    {
        // https://github.com/asc-community/AngouriMath/issues/442
        // Equality of two constants used to compare their separately evaluated values
        // for exact digit equality. sqrt(i) and (1 + i) / sqrt(2) are the same number,
        // but evaluating each rounds it differently in the last digits, so the
        // comparison answered False -- a wrong answer, not merely an unsimplified one.
        [Theory]
        [InlineData("sqrt(i) = (1 + i) / sqrt(2)")]
        [InlineData("sqrt(2) * sqrt(3) = sqrt(6)")]
        [InlineData("2 ^ (1/2) = sqrt(2)")]
        [InlineData("e ^ (i * pi) = -1")]
        [InlineData("sin(pi / 4) = sqrt(2) / 2")]
        [InlineData("ln(e ^ 3) = 3")]
        public void Issue442_TrueConstantEqualitiesAreTrue(string statement) =>
            Assert.Equal(MathS.Boolean.True, statement.ToEntity().Simplify());

        // The other direction matters just as much: the fix must not collapse
        // genuinely different constants into equality.
        [Theory]
        [InlineData("sqrt(i) = (1 - i) / sqrt(2)")]
        [InlineData("sqrt(2) = sqrt(3)")]
        [InlineData("pi = 3")]
        [InlineData("e ^ (i * pi) = 1")]
        [InlineData("1 = 2")]
        [InlineData("sqrt(2) = 1.41")]
        public void Issue442_FalseConstantEqualitiesStayFalse(string statement) =>
            Assert.Equal(MathS.Boolean.False, statement.ToEntity().Simplify());

        // https://github.com/asc-community/AngouriMath/issues/632
        // Solving `a = 1/(b - c)` for c returned `1/a - b`, the negation of the correct
        // `b - 1/a`. Minusf's inverter had its two branches swapped with respect to its
        // own comments, so a subtraction containing the unknown inverted with the wrong
        // sign. Checked numerically so the assertion does not depend on output form.
        [Theory]
        // a = 1/(b - c)  =>  c = b - 1/a ; with a = 2, b = 5 that is 4.5
        [InlineData("2 = 1 / (5 - c)", "c", 4.5)]
        // a = 1/(b + c)  =>  c = 1/a - b ; with a = 2, b = 5 that is -4.5
        [InlineData("2 = 1 / (5 + c)", "c", -4.5)]
        // b - c = a  =>  c = b - a
        [InlineData("5 - c = 2", "c", 3.0)]
        // c - b = a  =>  c = a + b
        [InlineData("c - 5 = 2", "c", 7.0)]
        [InlineData("2 = 3 / (5 - c)", "c", 3.5)]
        public void Issue632_SubtractionInvertsWithTheRightSign(string statement, string variable, double expected)
        {
            var roots = (Entity.Set.FiniteSet)statement.ToEntity().Solve(variable);
            var actual = Assert.Single(roots).EvalNumerical().RealPart.EDecimal.ToDouble();
            Assert.Equal(expected, actual, 9);
        }

        [Fact]
        public void Issue632_SymbolicFormIsCorrect()
        {
            var roots = (Entity.Set.FiniteSet)"a = 1 / (b - c)".ToEntity().Solve("c");
            var root = Assert.Single(roots);
            // Must equal b - 1/a, not 1/a - b. The difference carries the domain
            // condition `not a = 0`, which is correct and not what is under test here.
            var difference = (root - "b - 1/a".ToEntity()).Simplify();
            if (difference is Entity.Providedf(var expression, _)) difference = expression;
            Assert.Equal(Entity.Number.Integer.Create(0), difference);
        }

        // https://github.com/asc-community/AngouriMath/issues/662
        // A 1.3 -> 1.4 regression. The Euclidean norm of a vector was built and then
        // InnerSimplified even when the caller asked for numeric evaluation, so the
        // norm stayed as `sqrt(369)` and EvalNumerical refused it. It only worked when
        // the norm happened to be a perfect square.
        [Fact]
        public void Issue662_VectorNormEvaluatesNumerically() =>
            Assert.Equal(19.2093727122985, "(|[12,15] - [0,0]|)".ToEntity()
                .EvalNumerical().RealPart.EDecimal.ToDouble(), 10);

        [Theory]
        [InlineData("(|[3,4]|)", 5.0)]              // perfect square: worked before too
        [InlineData("(|[12,15]|)", 19.2093727122985)]
        [InlineData("(|[1,1]|)", 1.4142135623731)]
        [InlineData("(|[2,3,6]|)", 7.0)]
        public void Issue662_VectorNorms(string input, double expected) =>
            Assert.Equal(expected, input.ToEntity().EvalNumerical().RealPart.EDecimal.ToDouble(), 10);

        [Fact]
        public void Issue662_EvaledIsANumber() =>
            Assert.IsAssignableFrom<Entity.Number>("(|[12,15]|)".ToEntity().Evaled);

        // The exact path must keep its symbolic answer -- this fix is only about the
        // numeric one. The radicand comes out reduced (369 = 9 * 41) since perfect powers
        // are pulled out from under a root:
        // https://github.com/asc-community/AngouriMath/issues/281
        [Fact]
        public void Issue662_ExactPathStaysSymbolic() =>
            Assert.Equal("3 * sqrt(41)".ToEntity(), "(|[12,15]|)".ToEntity().InnerSimplified);

        // Not filed upstream; found while measuring solver coverage.
        // `lim x->0 (1+x)^(1/x)` answered 1 instead of e. The second remarkable limit
        // only fired when the exponent had a two-sided infinite limit, and 1/x at 0
        // has none (it goes to -oo on the left and +oo on the right) even though its
        // magnitude diverges, which is all the rule needs.
        [Theory]
        [InlineData("(1 + x) ^ (1/x)", "0", "e")]
        [InlineData("(1 + 2 * x) ^ (1/x)", "0", "e ^ 2")]
        [InlineData("(1 + x) ^ (3/x)", "0", "e ^ 3")]
        // The x -> +oo form already worked; keep it pinned so the fix does not regress it.
        [InlineData("(1 + 1/x) ^ x", "+oo", "e")]
        [InlineData("(1 + 2/x) ^ x", "+oo", "e ^ 2")]
        public void SecondRemarkableLimitAppliesWhenOnlyTheMagnitudeDiverges(
            string expression, string approach, string expected)
        {
            var limit = expression.ToEntity().Limit("x", approach.ToEntity()).Simplify();
            Assert.Equal(Entity.Number.Integer.Create(0),
                (limit - expected.ToEntity()).Simplify());
        }

        [Fact]
        public void Issue442_InfinitiesAreNotConflated()
        {
            Assert.Equal(MathS.Boolean.True, "+oo = +oo".ToEntity().Simplify());
            Assert.Equal(MathS.Boolean.False, "+oo = -oo".ToEntity().Simplify());
            Assert.Equal(MathS.Boolean.False, "+oo = 5".ToEntity().Simplify());
        }

        // Not in the tracker; found by the solver corpus. Solving a sum of logarithms
        // goes through log(a) + log(b) = log(a * b), which widens the domain: the roots
        // of x^2 + x - 1 include -1.618..., where the original equation is 2*pi*i and not
        // 0. Every root is now checked against the equation it came from.
        [Theory]
        [InlineData("ln(x) + ln(x + 1) = 0", "(-1 + sqrt(5)) / 2")]
        [InlineData("ln(x) + ln(x - 3) = ln(4)", "4")]
        public void SolverDropsRootsOutsideTheDomainOfTheOriginalEquation(string equation, string expected)
        {
            var roots = (Entity.Set.FiniteSet)equation.ToEntity().Solve("x");
            var root = Assert.Single(roots);
            Assert.Equal(expected.ToEntity().EvalNumerical().RealPart.EDecimal.ToDouble(),
                root.EvalNumerical().RealPart.EDecimal.ToDouble(), 9);
        }

        // Every root must still survive verification -- the check drops answers only on
        // positive evidence, never merely because it could not evaluate them.
        [Theory]
        [InlineData("x ^ 2 - 2 = 0", 2)]
        [InlineData("x ^ 2 + 1 = 0", 2)]
        [InlineData("sin(x) = 0", 2)]          // parametric family, nothing to substitute
        [InlineData("x ^ 3 - 1 = 0", 3)]
        [InlineData("x + ln(x) = 0", 1)]
        public void RootVerificationKeepsEveryGenuineRoot(string equation, int expected) =>
            // A family counts once, by its principal member.
            Assert.Equal(expected, equation.ToEntity().Solve("x").Members(0).Count);

        // https://github.com/asc-community/AngouriMath/issues/115
        // The numerical solver starts from a two-dimensional grid, so its resolution
        // along the real axis is only the square root of what the grid costs: the
        // default 10 x 10 over [-10, 10] lays real starting points 2 apart. All three
        // roots of the reporter's equation lie within [-1/2, 1/2], so they shared a
        // single starting point and only 0 ever came back. Every root was inside the
        // region already being searched, which is what makes this a defect rather than
        // a limit of the method.
        [Theory]
        [InlineData("arcsin(x) - x * pi / 3", 0.5)]
        [InlineData("arcsin(x) - 1.2 * x", 0.8556152428091417)]
        public void Issue115_NewtonFindsRootsCloserTogetherThanTheGridSpacing(
            string equation, double outer)
        {
            var roots = (Entity.Set.FiniteSet)equation.ToEntity().SolveEquation("x");
            var found = roots.Select(root => root.EvalNumerical().RealPart.EDecimal.ToDouble())
                             .OrderBy(value => value).ToList();
            Assert.Equal(3, found.Count);
            Assert.Equal(-outer, found[0], 9);
            Assert.Equal(0d, found[1], 9);
            Assert.Equal(outer, found[2], 9);
        }

        // Not in the tracker. Simplification leaves domain conditions behind, and the
        // Newton solver compiled the simplified form without stripping them, so an
        // internal UncompilableNodeException escaped through the public Solve.
        [Fact]
        public void NewtonSolverDoesNotLeakAnUncompilableNodeException()
        {
            var roots = (Entity.Set.FiniteSet)"x + ln(x) = 0".ToEntity().Solve("x");
            var root = Assert.Single(roots);
            // The omega constant: the root of x = -ln(x).
            Assert.Equal(0.5671432904097838, root.EvalNumerical().RealPart.EDecimal.ToDouble(), 9);
        }

        // abs(x) = a was inverted to the circle a * e ^ (i * r), which has modulus |a| and
        // so only solves the equation where a is real and not negative. The condition was
        // missing, so a negative right-hand side came back with a set of non-solutions
        // rather than with nothing. https://github.com/asc-community/AngouriMath/issues/812
        [Theory]
        [InlineData("abs(x) = -1")]
        [InlineData("abs(x) = -3/2")]
        [InlineData("abs(x) + 1 = 0")]
        public void Issue812_AnAbsoluteValueCannotEqualANegative(string equation)
        {
            var solutions = (Entity.Set.FiniteSet)equation.ToEntity().Solve("x");
            Assert.Empty(solutions);
        }

        // The guard must not cost the answers that were right. Each solution is checked by
        // substituting it back, with the free parameter of the circle given a value, rather
        // than by comparing the printed form.
        [Theory]
        [InlineData("3", 3.0)]
        [InlineData("1/2", 0.5)]
        [InlineData("0", 0.0)]
        public void Issue812_ANonNegativeRightHandSideStillSolves(string rhs, double modulus)
        {
            var solutions = (Entity.Set.FiniteSet)$"abs(x) = {rhs}".ToEntity().Solve("x");
            var solution = Assert.Single(solutions);
            var parameter = solution.Vars.Single(v => v.Name != "x");
            foreach (var point in new[] { 0.0, 1.0, -2.5 })
            {
                var candidate = solution.Substitute(parameter, point);
                while (candidate is Entity.Providedf(var inner, _)) candidate = inner;
                Assert.Equal(modulus,
                    MathS.Abs(candidate).EvalNumerical().RealPart.EDecimal.ToDouble(), 9);
            }
        }

        // A symbolic right-hand side cannot be decided either way, so the condition is
        // carried rather than resolved -- which is what #318 asked this inversion to do.
        [Fact]
        public void Issue812_ASymbolicRightHandSideCarriesTheCondition()
        {
            var printed = "abs(x) = a".ToEntity().Solve("x").Stringize();
            Assert.Contains("a >= 0", printed);
        }

        // sgn(z) takes the values on the unit circle and 0, and no others, so sgn(x) = c has no root for any
        // other c. It was inverted to c * r for r > 0 whatever c was, and sgn(x) = 2 answered { 2 r }, whose
        // members have the sign 1. https://github.com/asc-community/AngouriMath/issues/2831
        [Theory]
        [InlineData("sgn(x) = 2")]
        [InlineData("sgn(x) = 1/2")]
        [InlineData("sgn(x^2 - 1) = 3")]
        [InlineData("sgn(x) = 1 + i")]
        [InlineData("2 * sgn(x) = 1")]
        [InlineData("sgn(x)^2 = 4")]
        public void Issue2831_ASignOffTheUnitCircleIsNeverTaken(string equation)
        {
            var solutions = Assert.IsType<Entity.Set.FiniteSet>(equation.ToEntity().Solve("x"));
            Assert.Empty(solutions);
        }

        // A sign on the unit circle, or 0, still solves: each member, at a few values of its parameter, has the sign asked.
        [Theory]
        [InlineData("1", 1.0, 0.0)]
        [InlineData("-1", -1.0, 0.0)]
        [InlineData("i", 0.0, 1.0)]
        [InlineData("(3 + 4i)/5", 0.6, 0.8)]
        [InlineData("0", 0.0, 0.0)]
        public void Issue2831_ASignOnTheUnitCircleStillSolves(string rhs, double re, double im)
        {
            var solutions = Assert.IsType<Entity.Set.FiniteSet>($"sgn(x) = {rhs}".ToEntity().Solve("x"));
            var solution = Assert.Single(solutions);
            foreach (var point in new[] { "1/3", "2", "17" })
            {
                var candidate = solution;
                foreach (var parameter in solution.Vars.Where(v => v.Name != "x"))
                    candidate = candidate.Substitute(parameter, point);
                var sign = MathS.Signum(candidate).EvalNumerical();
                Assert.Equal(re, sign.RealPart.EDecimal.ToDouble(), 12);
                Assert.Equal(im, sign.ImaginaryPart.EDecimal.ToDouble(), 12);
            }
        }

        // A symbolic sign is answered on the condition that it is one a sign can be.
        [Fact]
        public void Issue2831_ASymbolicSignCarriesTheCondition()
        {
            var solutions = Assert.IsType<Entity.Set.FiniteSet>("sgn(x) = a".ToEntity().Solve("x"));
            Assert.Empty(Assert.IsType<Entity.Set.FiniteSet>(solutions.Substitute("a", 2).InnerSimplified));
            Assert.Single(Assert.IsType<Entity.Set.FiniteSet>(solutions.Substitute("a", "i").InnerSimplified));
        }
        // The family of a sign holds the points with that sign and no others: sgn(x) = 1 was { r_1 }, which holds -3
        // at r_1 = -3. Each member is a root at a positive value of its parameter, and there is none at another.
        // https://github.com/asc-community/AngouriMath/issues/3084
        [Theory]
        [InlineData("sgn(x) = 1", false)]
        [InlineData("sgn(x) = 1", true)]
        [InlineData("sgn(x) = -1", false)]
        [InlineData("sgn(x) = -1", true)]
        [InlineData("sgn(x) = i", false)]
        [InlineData("sgn(2x + 1) = 1", false)]
        [InlineData("sgn(2x + 1) = -1", true)]
        [InlineData("sgn(x - i) = (3 + 4i)/5", false)]
        [InlineData("sgn(x^2 + x) = 1", false)]
        [InlineData("sgn(abs(x)) = 1", true)]
        [InlineData("sgn(ln(x)) = 1", false)]
        [InlineData("sgn(ln(x)) = 1", true)]
        [InlineData("3 sgn(e^x) - 3 = 0", true)]
        public void Issue3084_AFamilyOfASignHasNoOtherSign(string equation, bool overTheReals)
        {
            using var _ = MathS.Settings.Codomain.Set(overTheReals ? AngouriMath.Core.Domain.Real : AngouriMath.Core.Domain.Complex);
            var solutions = Assert.IsType<Entity.Set.FiniteSet>(equation.ToEntity().Solve("x"));
            Assert.NotEmpty(solutions);
            var difference = ((Entity.Equalsf)equation.ToEntity()) is var (left, right) ? left - right : throw new Xunit.Sdk.XunitException();
            foreach (var solution in solutions)
            {
                var parameter = Assert.Single(solution.Vars.Where(name => name.Name != "x"));
                foreach (var point in new[] { "1/3", "2" })
                    Assert.Equal(0d, difference.Substitute("x", solution.Substitute(parameter, point).InnerSimplified).EvalNumerical().Abs().EDecimal.ToDouble(), 12);
                foreach (var point in new[] { "0", "-1/3", "-3" })
                    Assert.True(solution.Substitute(parameter, point).Evaled.IsNaN);
            }
        }

        // A modulus is not negative, so its sign is never -1; the family was stated under r_1 > 0 and -r_1 >= 0.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Issue3084_TheSignOfAModulusIsNotNegative(bool overTheReals)
        {
            using var _ = MathS.Settings.Codomain.Set(overTheReals ? AngouriMath.Core.Domain.Real : AngouriMath.Core.Domain.Complex);
            Assert.Empty(Assert.IsType<Entity.Set.FiniteSet>("sgn(abs(x)) = -1".ToEntity().Solve("x")));
        }

        // A sign of 0 has the one preimage 0, with no parameter to state.
        [Fact]
        public void Issue3084_ASignOfZeroHasNoParameter()
            => Assert.Equal(new Entity.Set.FiniteSet("1"), "sgn(x - 1) = 0".ToEntity().Solve("x"));

        // https://github.com/asc-community/AngouriMath/issues/2425
        // Over the reals a positive base to a real power is positive, so e^x = t has a real
        // root only for a positive t. e^x + 1 = 0 was answered { ln(-1) }, which is i pi, and
        // e^x - 2e^(-x) - 1 = 0, a quadratic in e^x with the roots 2 and -1, kept ln(-1) beside
        // ln(2). Each root is checked to be real and to satisfy the equation, and the count says
        // that none was lost.
        [Theory]
        [InlineData("e^x + 1 = 0", 0)]
        [InlineData("3 e^x + 5 = 0", 0)]
        [InlineData("2^x = -3", 0)]
        [InlineData("e^(2x + 1) = -3", 0)]
        [InlineData("e^x - 2e^(-x) - 1 = 0", 1)]
        [InlineData("e^(2x) + e^x - 2 = 0", 1)]
        [InlineData("e^x - e^(-x) = 3", 1)]
        [InlineData("e^x + e^(-x) = 1", 0)]
        [InlineData("e^x + e^(-x) = 3", 2)]
        [InlineData("e^(2x) - 3e^x + 2 = 0", 2)]
        [InlineData("e^(x^2) = -1", 0)]
        [InlineData("e^(x^2) + e^(-x^2) = 1", 0)]
        // A replacement that is not real at a real x is solved over the complex numbers:
        // e^(i x) = -1 has the real roots pi + 2 pi n, one family.
        [InlineData("e^(i x) = -1", 1)]
        public void Issue2425_AnExponentialEquationOverTheRealsHasOnlyRealRoots(string equation, int count)
        {
            using var _ = MathS.Settings.Codomain.Set(AngouriMath.Core.Domain.Real);
            var statement = (Entity.Equalsf)equation.ToEntity();
            var solved = statement.Solve("x");
            Assert.Equal(count, solved.Members(0).Count);
            foreach (var root in solved.Members(-1, 0, 1))
            {
                var value = Assert.IsAssignableFrom<Entity.Number.Complex>(root.Evaled);
                Assert.True(value.ImaginaryPart.EDecimal.Abs().CompareTo(PeterO.Numbers.EDecimal.FromString("1E-30")) < 0,
                    $"{root} = {value} is not real");
                var residual = Assert.IsAssignableFrom<Entity.Number.Complex>(
                    (statement.Left - statement.Right).Substitute("x", root).Evaled);
                Assert.True(residual.Abs().EDecimal.CompareTo(PeterO.Numbers.EDecimal.FromString("1E-30")) < 0,
                    $"{root} leaves {residual}");
            }
        }

        // https://github.com/asc-community/AngouriMath/issues/2446
        // The declines here come of downcasting, which v3 removes:
        // https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
        // P and Q are the Pell numbers with (1 + sqrt(2))^n = P + Q sqrt(2), so at y = sqrt(2)
        // the coefficient P - Q y is (1 - sqrt(2))^n, which is 1.6e-27 for n = 70. The system was
        // answered there with the one row [-2P, -sqrt(2)], which leaves exactly -2 + 2P (P - Q sqrt(2))
        // in the second equation, about -2, and its four solutions were lost. Each equation is a
        // quadratic in x for each y, so every answer has four rows; each row is put back into
        // both equations and enclosed, by interval arithmetic, within 1e-80 of zero. Declining
        // is allowed where the coefficients are too close to rounding to settle, and n = 10 to 60
        // are answered today and must stay answered: those were declined while one equation was
        // solved at a zero tolerance of 1e-12 (https://github.com/asc-community/AngouriMath/issues/2448).
        // At n = 70 the equation in x is declined at y = sqrt(2). At n = 140 the terms are near 1e107, past the
        // hundred digits evaluation works to, and the rows [sqrt(3), sqrt(2)] and
        // [-sqrt(3), sqrt(2)] were answered too.
        [Theory]
        [InlineData(10, true)]
        [InlineData(20, true)]
        [InlineData(30, true)]
        [InlineData(40, true)]
        [InlineData(50, true)]
        [InlineData(60, true)]
        [InlineData(70, false)]
        [InlineData(140, false)]
        [InlineData(200, false)]
        public void Issue2446_EveryRowOfASystemWithACancellingCoefficientIsASolution(int n, bool answered)
        {
            System.Numerics.BigInteger p = 1, q = 0;
            for (var i = 0; i < n; i++)
                (p, q) = (p + 2 * q, p + q);
            var equations = new[] { "y^2 - 2".ToEntity(), $"x^2 + ({p} - {q} * y) * x - 3".ToEntity() };
            var solutions = MathS.Equations(equations).Solve("x", "y");
            if (solutions is null)
            {
                Assert.False(answered, "declined a system that is answered");
                return;
            }
            Assert.Equal(4, solutions.RowCount);
            for (var row = 0; row < solutions.RowCount; row++)
                foreach (var equation in equations)
                {
                    var residual = equation.Substitute("x", solutions[row, 0]).Substitute("y", solutions[row, 1]);
                    var enclosure = AngouriMath.Numerics.PreciseEvaluation.Of(residual, 200);
                    Assert.True(enclosure is { } value
                        && value.Re.Magnitude.CompareTo(PeterO.Numbers.EDecimal.FromString("1E-80")) <= 0
                        && value.Im.Magnitude.CompareTo(PeterO.Numbers.EDecimal.FromString("1E-80")) <= 0,
                        $"[{solutions[row, 0]}, {solutions[row, 1]}] leaves {residual.Evaled} in {equation}");
                }
        }

        // https://github.com/asc-community/AngouriMath/issues/2448
        // The declines here come of downcasting, which v3 removes:
        // https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
        // P and Q are the Pell numbers with (1 + sqrt(2))^n = P + Q sqrt(2), so P - Q sqrt(2) is
        // (1 - sqrt(2))^n, which is 1.6e-27 for n = 70. With the coefficient P + Q sqrt(2) the
        // roots are near -2P and 3 / (2P), and the answer was { -2P }, which leaves exactly -2;
        // with P - Q sqrt(2) it was { sqrt(3), -sqrt(3) }, the coefficient dropped, and at n = 20
        // the discriminant b^2 + 12 was read as 12. Both entry points are asked, since the solve
        // of an equation and of a statement put their roots back the same way. Each answer must
        // have both roots, each enclosed, by interval arithmetic, within 1e-80 of zero when put
        // back. Declining is allowed only where the coefficient is too close to rounding to
        // settle: at n = 70 the default downcasting still reads b^2 + 12 as 12 for P - Q sqrt(2).
        [Theory]
        [InlineData(20, "+", true)]
        [InlineData(20, "-", true)]
        [InlineData(40, "+", true)]
        [InlineData(40, "-", true)]
        [InlineData(70, "+", true)]
        [InlineData(70, "-", false)]
        public void Issue2448_EveryRootOfAQuadraticWithACancellingCoefficientIsARoot(int n, string sign, bool answered)
        {
            System.Numerics.BigInteger p = 1, q = 0;
            for (var i = 0; i < n; i++)
                (p, q) = (p + 2 * q, p + q);
            var equation = $"x^2 + ({p} {sign} {q} * sqrt(2)) * x - 3".ToEntity();
            foreach (var solutions in new[] { MathS.SolveEquation(equation, "x"), equation.Equalizes(0).Solve("x") })
            {
                if (solutions is not Entity.Set.FiniteSet roots)
                {
                    Assert.False(answered, $"declined an equation that is answered: {solutions}");
                    Assert.IsType<Entity.Set.ConditionalSet>(solutions);
                    continue;
                }
                Assert.Equal(2, roots.Count);
                foreach (var root in roots)
                {
                    var residual = equation.Substitute("x", root);
                    var enclosure = AngouriMath.Numerics.PreciseEvaluation.Of(residual, 200);
                    Assert.True(enclosure is { } value
                        && value.Re.Magnitude.CompareTo(PeterO.Numbers.EDecimal.FromString("1E-80")) <= 0
                        && value.Im.Magnitude.CompareTo(PeterO.Numbers.EDecimal.FromString("1E-80")) <= 0,
                        $"{root} leaves {residual.Evaled} in {equation}");
                }
            }
        }

        // The same coefficient past the hundred digits evaluation works to, and others like it: (1 - sqrt(2))^n
        // written as it is, U - V sqrt(6) = (sqrt(3) - sqrt(2))^(2m), and (L - F sqrt(5)) / 2 = phi'^n with L and F
        // the Lucas and Fibonacci numbers. Downcasting read the coefficient as 0, or past the digits as some
        // other number, and the answers were exact numbers that are no roots: { 0 } for x + c, { } for
        // c x - 1 and for x^3 + c x - 1, and at n = 160 the roots of x^2 + c x - 3 written with b^2 + 12 read
        // as 12, which leave about 8.1e-124. An integer of more digits than half the working precision is
        // parsed as a decimal (https://github.com/asc-community/AngouriMath/issues/2615), so the coefficient
        // is asked both as parsed and built from Integers. Each answer is either the roots, every one of
        // them, each enclosed within 1e-1000 of zero at 2000 digits, or the equation left unsolved with its
        // own numbers in it: simplifying a declined statement with these numbers rounded it into another,
        // { x : -758453587749999 x - 1 = 0 }, or into { }. The declines come of downcasting, which v3 removes:
        // https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
        // https://github.com/asc-community/AngouriMath/issues/2448
        [Theory]
        [InlineData("x^2 + c * x - 3", "pell", 130)]
        [InlineData("x^2 + c * x - 3", "pell", 160)]
        [InlineData("x^2 + c * x - 3", "pell", 270)]
        [InlineData("x^2 + c * x - 3", "pell", 300)]
        [InlineData("x^2 + c * x - 3", "pell-integers", 160)]
        [InlineData("x^2 + c * x - 3", "raw", 160)]
        [InlineData("x^2 + c * x - 3", "s6", 100)]
        [InlineData("x^2 + c * x - 3", "phi", 300)]
        [InlineData("c * x - 1", "pell", 160)]
        [InlineData("c * x - 1", "pell", 200)]
        [InlineData("c * x - 1", "pell", 300)]
        [InlineData("c * x - 1", "raw", 160)]
        [InlineData("c * x - 1", "s6", 120)]
        [InlineData("c * x - 1", "phi", 300)]
        [InlineData("x + c", "pell", 200)]
        [InlineData("x + c", "s6", 120)]
        [InlineData("x^2 - c", "phi", 300)]
        [InlineData("c * x^2 + x - 1", "pell", 200)]
        [InlineData("x^3 + c * x - 1", "pell", 60)]
        [InlineData("x^3 + c * x - 1", "s6", 40)]
        [InlineData("x^3 + c * x - 1", "phi", 100)]
        [InlineData("x^3 + c * x - 1", "raw", 60)]
        [InlineData("x^3 - c", "pell", 200)]
        [InlineData("x^3 + c * x^2 - 2 * x - 1", "pell", 160)]
        [InlineData("x^3 + c * x^2 - 2 * x - 1", "raw", 300)]
        public void Issue2448_ARootOfANearlyCancellingCoefficientIsARootOrTheEquationIsLeftUnsolved(string template, string family, int n)
        {
            var c = NearlyCancelling(family, n);
            var equation = template.ToEntity().Substitute("c", c);
            var degree = template.Contains("x^3") ? 3 : template.Contains("x^2") ? 2 : 1;
            foreach (var solutions in new[] { MathS.SolveEquation(equation, "x"), equation.Equalizes(0).Solve("x") })
            {
                if (solutions is Entity.Set.ConditionalSet { Predicate: Entity.Equalsf(var left, var right) })
                {
                    // Left unsolved: the statement is this equation, with no number in it the equation was not written with.
                    var written = equation.Nodes.OfType<Entity.Number.Complex>().Select(number => number.Abs()).ToHashSet();
                    foreach (var number in (left - right).Nodes.OfType<Entity.Number.Complex>())
                        Assert.True(number.IsZero || written.Contains(number.Abs()), $"{solutions} has {number} in it, which {equation} has not");
                    foreach (var large in written.Where(number => number.EDecimal.Abs().CompareTo(PeterO.Numbers.EDecimal.FromString("1E12")) > 0))
                        Assert.True((left - right).Nodes.OfType<Entity.Number.Complex>().Any(number => number.Abs() == large), $"{solutions} has lost {large}");
                    continue;
                }
                var roots = Assert.IsType<Entity.Set.FiniteSet>(solutions);
                Assert.Equal(degree, roots.Count);
                foreach (var root in roots)
                {
                    var residual = equation.Substitute("x", root);
                    var enclosure = AngouriMath.Numerics.PreciseEvaluation.Of(residual, 2000);
                    Assert.True(enclosure is { } value
                        && value.Re.Magnitude.CompareTo(PeterO.Numbers.EDecimal.FromString("1E-1000")) <= 0
                        && value.Im.Magnitude.CompareTo(PeterO.Numbers.EDecimal.FromString("1E-1000")) <= 0,
                        $"{root} is no root of {equation}");
                }
            }

            static Entity NearlyCancelling(string family, int n)
            {
                System.Numerics.BigInteger a = 1, b = 0;
                switch (family)
                {
                    case "pell" or "pell-integers":
                        for (var i = 0; i < n; i++)
                            (a, b) = (a + 2 * b, a + b);
                        return family == "pell"
                            ? $"({a} - {b} * sqrt(2))".ToEntity()
                            : Entity.Number.Integer.Create(PeterO.Numbers.EInteger.FromString(a.ToString())) - Entity.Number.Integer.Create(PeterO.Numbers.EInteger.FromString(b.ToString())) * MathS.Sqrt(2);
                    case "raw":
                        return $"(1 - sqrt(2))^{n}".ToEntity();
                    case "s6":
                        for (var i = 0; i < n / 2; i++)
                            (a, b) = (5 * a + 12 * b, 2 * a + 5 * b);
                        return $"({a} - {b} * sqrt(6))".ToEntity();
                    default:
                        System.Numerics.BigInteger f = 0, next = 1;
                        for (var i = 0; i < n; i++)
                            (f, next) = (next, f + next);
                        return $"({2 * next - f}/2 - {f}/2 * sqrt(5))".ToEntity();
                }
            }
        }

        // The check above encloses a residual only with exact numbers in it, or an integer written with more
        // digits than downcasting reads. A decimal a solver worked out is not one: the univariate equations a
        // Groebner basis is solved through have decimal roots of the others put in, and each of their roots,
        // enclosed exactly, left what the rounding did, so these were left unsolved. Each has its roots, or
        // none, at every scale of x, as unscaled; the second has none, sgn(3x^2 + 3x - 1) being a unit that
        // the equation's linear part in x cannot meet. https://github.com/asc-community/AngouriMath/issues/2448
        [Theory]
        [InlineData("-3 - x + 3x^2 - 3 sgn(-x) - 3 Im(x) = 0", "6", "1/3", "(1 - sqrt(73)) / 6")]
        [InlineData("-3 - x + 3x^2 - 3 sgn(-x) - 3 Im(x) = 0", "12", "1/3", "(1 - sqrt(73)) / 6")]
        [InlineData("-3 - x + 3x^2 - 3 sgn(-x) - 3 Im(x) = 0", "30", "1/3", "(1 - sqrt(73)) / 6")]
        [InlineData("-2 + (3 - i) x + (2 + i) sgn(3x^2 + 3x - 1) - 2 Im(x) = 0", "12")]
        [InlineData("-2 + (3 - i) x + (2 + i) sgn(3x^2 + 3x - 1) - 2 Im(x) = 0", "30")]
        public void Issue2448_AnEquationInTheComplexPartsOfXIsSolvedAtEveryScaleOfX(string equation, string power, params string[] roots)
        {
            var scaled = equation.ToEntity().Substitute("x", $"10^{power} * x".ToEntity());
            var answer = Assert.IsType<Entity.Set.FiniteSet>(scaled.Solve("x"));
            Assert.Equal(roots.Length, answer.Count);
            foreach (var root in roots)
            {
                var expected = ($"({root}) / 10^{power}").ToEntity();
                Assert.Contains(answer, found => AngouriMath.Numerics.PreciseEvaluation.Of(found - expected, 200) is { } difference
                    && difference.Re.Magnitude.CompareTo(PeterO.Numbers.EDecimal.FromString($"1E-{int.Parse(power) + 60}")) <= 0
                    && difference.Im.Magnitude.CompareTo(PeterO.Numbers.EDecimal.FromString($"1E-{int.Parse(power) + 60}")) <= 0);
            }
        }

        // A family met with a set of reals is its real members: an exponential's family over the complex
        // numbers, c + k n with c real and k imaginary, is real at n = 0 alone, and a trigonometric one has
        // the members between the interval's ends. The first two were answered so before the families
        // were unions. https://github.com/asc-community/AngouriMath/issues/2319
        [Theory]
        [InlineData("e^x = 2 and x in RR", "{ ln(2) }")]
        [InlineData("2^x = 5 and x in RR", "{ log(2, 5) }")]
        [InlineData("e^x = 2 and x > 0", "{ ln(2) }")]
        [InlineData("e^(2x) - 3e^x + 2 = 0 and x in RR", "{ 0, ln(2) }")]
        [InlineData("sin(x) = 1/2 and x in [0; 2pi]", "{ pi / 6, 5/6 * pi }")]
        [InlineData("tan(x) = 1 and x in (0; 4)", "{ pi / 4, 5/4 * pi }")]
        [InlineData("e^x = -1 and x in RR", "{ }")]
        public void Issue2319_AFamilyMetWithTheRealsIsItsRealMembers(string statement, string expected)
            => Assert.Equal(expected.ToEntity().InnerSimplified, statement.ToEntity().Solve("x").InnerSimplified);

        // A rational guessed for a root under a zero range of 1e-7 is a root only where it is one at the
        // working precision: x^2 - 3x - 1e-24 had the roots 0 and 3, each leaving -1e-24, and with the
        // constant written exactly the square root of 9 + 4/10^24 was 3, so both roots were dropped and
        // the equation left unsolved. The roots are compared with the true ones, worked out in mpmath at
        // eighty digits. The guessing goes with downcasting in v3.
        // https://github.com/asc-community/AngouriMath/issues/2482
        // https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
        [Theory]
        [InlineData("x^2 - 3x - 1e-24", "-3.33333333333333333333333296296e-25", "3.00000000000000000000000033333")]
        [InlineData("x^2 - 3x + 1e-24", "3.3333333333333333333333337037e-25", "2.99999999999999999999999966667")]
        [InlineData("x^2 - 3x - 1e-12", "-3.33333333333296296296296304527e-13", "3.0000000000003333333333332963")]
        [InlineData("x^2 - 3x - 1e-9", "-3.33333333296296296304526748969e-10", "3.0000000003333333332962962963")]
        [InlineData("x^2 - 1e-30", "-1e-15", "1e-15")]
        [InlineData("x^3 - x - 1e-20", "-0.999999999999999999995", "-1.0e-20", "1.000000000000000000005")]
        [InlineData("x^2 - 3x - 1/10^24", "-3.33333333333333333333333296296e-25", "3.00000000000000000000000033333")]
        [InlineData("x^2 - 3333333333333333333333333/10^24 x - 1/10^24", "-3.00000000000000000000000003e-25", "3.3333333333333333333333333")]
        public void Issue2482_AGuessedRootIsARootAtTheWorkingPrecision(string equation, params string[] trueRoots)
        {
            foreach (var solutions in new[] { equation.ToEntity().SolveEquation("x"), equation.ToEntity().Equalizes(0).Solve("x") })
                AssertTheRoots(solutions, trueRoots);
        }

        // The same guess made of an eigenvalue: the determinant of the first is -1e-24, not 0.
        // https://github.com/asc-community/AngouriMath/issues/2482
        [Theory]
        [InlineData("[[0.333333333333333333333333, 1], [1, 3]]", "-3.00000000000000000000000003e-25", "3.3333333333333333333333333")]
        [InlineData("[[333333333333333333333333/10^24, 1], [1, 3]]", "-3.00000000000000000000000003e-25", "3.3333333333333333333333333")]
        [InlineData("[[1, 1], [1, 1.000000000000000000001]]", "4.99999999999999999999875e-22", "2.0000000000000000000005")]
        [InlineData("[[2, 4], [1, 2.0000000000000000001]]", "4.9999999999999999999375e-20", "4.00000000000000000005")]
        [InlineData("[[1, 2], [3, 6.000000000001]]", "1.42857142857125364431486882251e-13", "7.00000000000085714285714287464")]
        public void Issue2482_AGuessedEigenvalueIsOneAtTheWorkingPrecision(string matrix, params string[] trueEigenvalues)
            => AssertTheRoots(Assert.IsType<Entity.Matrix>(matrix.ToEntity().InnerSimplified).Eigenvalues, trueEigenvalues);

        // And a guess that is right is still made: these roots come back as the rationals they are.
        // https://github.com/asc-community/AngouriMath/issues/2482
        [Theory]
        [InlineData("6x^2 - 5x + 1", "1/2", "1/3")]
        [InlineData("x^2 - 0.25", "1/2", "-1/2")]
        [InlineData("x^2 - 0.5x + 0.06", "1/5", "3/10")]
        [InlineData("2x^2 - 0.5", "1/2", "-1/2")]
        [InlineData("x^3 - 0.001", "1/10")]
        public void Issue2482_ARightGuessIsStillMade(string equation, params string[] rationalRoots)
        {
            var roots = Assert.IsType<Entity.Set.FiniteSet>(equation.ToEntity().SolveEquation("x"));
            foreach (var rationalRoot in rationalRoots)
                Assert.Contains(Assert.IsAssignableFrom<Entity.Number.Rational>(rationalRoot.ToEntity().Evaled), roots);
        }

        /// <summary>
        /// That <paramref name="solutions"/> is a finite set of as many roots as <paramref name="trueRoots"/>,
        /// each within a relative 1e-25 of one of them, and real to 1e-40.
        /// </summary>
        private static void AssertTheRoots(Entity? solutions, string[] trueRoots)
        {
            var roots = Assert.IsType<Entity.Set.FiniteSet>(solutions);
            Assert.Equal(trueRoots.Length, roots.Count);
            var values = roots.Select(root => Assert.IsAssignableFrom<Entity.Number.Complex>(root.EvalNumerical())).ToList();
            foreach (var trueRoot in trueRoots)
            {
                var expected = PeterO.Numbers.EDecimal.FromString(trueRoot);
                var bound = expected.Abs().Multiply(PeterO.Numbers.EDecimal.FromString("1E-25"));
                Assert.True(values.Any(value =>
                        value.RealPart.EDecimal.Subtract(expected).Abs().CompareTo(bound) <= 0
                        && value.ImaginaryPart.EDecimal.Abs().CompareTo(PeterO.Numbers.EDecimal.FromString("1E-40")) <= 0),
                    $"no root near {trueRoot} in {solutions}: {string.Join(", ", values)}");
            }
        }

        // Two powers of numbers with no common rate, a^p = -b^q, are p ln(a) = ln(-1) + q ln(b) + 2 pi i n,
        // a family written exactly: (-2)^x + 4^x = 0 is i pi (2 n + 1) / (i pi - ln(2)), where Newton's method
        // answered nine members in decimals as though they were every root.
        // https://github.com/asc-community/AngouriMath/issues/2424, https://github.com/asc-community/AngouriMath/issues/2319
        [Theory]
        [InlineData("(-2)^x + 4^x")]
        [InlineData("2 * 3^x - 5 * 7^x")]
        [InlineData("i^x - 2")]
        public void Issue2424_TwoPowersAreAnExactFamily(string equation)
        {
            var family = Assert.IsType<Entity.Set.IndexedUnionf>(equation.ToEntity().SolveEquation("x"));
            Assert.Equal(MathS.Sets.Z, family.Over);
            Assert.DoesNotContain(family.Nodes, node => node is Entity.Number { IsExact: false });
            foreach (var root in family.Members(-2, -1, 0, 1, 2))
            {
                var residual = Assert.IsAssignableFrom<Entity.Number.Complex>(equation.ToEntity().Substitute("x", root).Evaled);
                Assert.True(residual.Abs().EDecimal.CompareTo(PeterO.Numbers.EDecimal.FromString("1E-30")) < 0,
                    $"{root} leaves {residual}");
            }
        }

        // The complex reading is untouched: e^x + 1 = 0 has the root i pi there.
        [Fact]
        public void Issue2425_OverTheComplexNumbersTheRootIsKept()
        {
            var statement = (Entity.Equalsf)"e^x + 1 = 0".ToEntity();
            // The principal member of the family i pi + 2 pi i n.
            var root = Assert.Single(statement.Solve("x").Members(0));
            var value = Assert.IsAssignableFrom<Entity.Number.Complex>(root.Evaled);
            Assert.Equal(System.Math.PI, value.ImaginaryPart.EDecimal.ToDouble(), 12);
        }

        // A statement that is a conjunction of equations is a system, and it is solved for
        // several variables at once as the same equations listed are: x + y = 3 and x - y = 1
        // is the point (2, 1). Every row is put back into every conjunct, a parameter left
        // free included, and the answer is what MathS.Equations answers for the conjuncts.
        // https://github.com/asc-community/AngouriMath/issues/2450
        [Theory]
        [InlineData("x + y = 3 and x - y = 1", "x,y", 1)]
        [InlineData("x^2 + y^2 = 25 and x - y = 1", "x,y", 2)]
        [InlineData("x + y + z = 6 and (x - y = 0 and z = 2)", "x,y,z", 1)]
        [InlineData("(x + y = 3 and x - y = 1) and (x + 2 y = 4)", "x,y", 1)]
        [InlineData("x = y = 1", "x,y", 1)]
        [InlineData("x + y = 3 and x - y = 1", "x,y,z", 1)]
        [InlineData("x + y = 3", "x,y", 1)]
        [InlineData("x + y - 3", "x,y", 1)]
        public void Issue2450_AConjunctionOfEquationsIsSolvedAsASystem(string statement, string variables, int rows)
        {
            var unknowns = variables.Split(',').Select(name => MathS.Var(name)).ToArray();
            var solutions = MathS.SolveSystem(statement, unknowns);
            Assert.NotNull(solutions);
            Assert.Equal(rows, solutions.RowCount);
            var equations = AngouriMath.Core.EquationSystem.EquationsOf(statement, out _);
            Assert.NotNull(equations);
            Assert.Equal(MathS.Equations(equations).Solve(unknowns), solutions);
            for (var row = 0; row < solutions.RowCount; row++)
                foreach (var equation in equations)
                {
                    var residual = equation;
                    for (var column = 0; column < unknowns.Length; column++)
                        residual = residual.Substitute(unknowns[column], solutions[row, column]);
                    Assert.True(residual.Simplify() == 0, $"row {row} leaves {residual.Simplify()} in {equation} = 0");
                }
        }

        // The point the issue asked for.
        [Fact]
        public void Issue2450_TheIssuesSystemIsThePointTwoOne()
        {
            var solutions = MathS.SolveSystem("x + y = 3 and x - y = 1", "x", "y");
            Assert.NotNull(solutions);
            Assert.Equal(1, solutions.RowCount);
            Assert.True(solutions[0, 0] == 2 && solutions[0, 1] == 1, solutions.ToString());
        }

        // A conjunct that is not an equation is not dropped: solving the others alone would
        // answer a different question, so the system is declined.
        [Theory]
        [InlineData("x + y = 3 and x > 0")]
        [InlineData("x + y = 3 and x in RR")]
        [InlineData("x + y = 3 or x - y = 1")]
        [InlineData("x + y = 3 and not (x - y = 1)")]
        [InlineData("x + y = 3 and true")]
        [InlineData("(x = 1) = (y = 2)")]
        public void Issue2450_AConjunctThatIsNotAnEquationIsDeclined(string statement)
        {
            Assert.Null(AngouriMath.Core.EquationSystem.EquationsOf(statement, out var notAnEquation));
            Assert.NotNull(notAnEquation);
            Assert.Null(MathS.SolveSystem(statement, "x", "y"));
        }

        // A system with no solution is null, as the system solver answers it for the same
        // equations listed: null is "no solution was found", which a system without one is.
        [Theory]
        [InlineData("x + y = 1 and x + y = 2")]
        [InlineData("x + y = 3 and x - y = 1 and x + 2 y = 5")]
        public void Issue2450_AnInconsistentSystemIsNull(string statement)
        {
            Assert.Null(MathS.SolveSystem(statement, "x", "y"));
            Assert.Null(MathS.Equations(AngouriMath.Core.EquationSystem.EquationsOf(statement, out _)!).Solve("x", "y"));
        }

        // MathS.Equations passed a conjunction on as one equation, and the system had no
        // solution: x + y = 3 and x - y = 1 gave null, as did the same conjunction listed beside
        // another equation. A conjunction of equations is now read as its conjuncts, so the
        // answer is what the equations listed one by one give.
        // https://github.com/asc-community/AngouriMath/issues/2450
        [Theory]
        [InlineData(new[] { "x + y = 3 and x - y = 1" }, new[] { "x + y = 3", "x - y = 1" })]
        [InlineData(new[] { "x + y = 3 and x - y = 1", "x + 2 y = 4" }, new[] { "x + y = 3", "x - y = 1", "x + 2 y = 4" })]
        [InlineData(new[] { "(x + y = 3 and x - y = 1) and x + 2 y = 4" }, new[] { "x + y = 3", "x - y = 1", "x + 2 y = 4" })]
        [InlineData(new[] { "x^2 + y^2 = 25 and x - y = 1" }, new[] { "x^2 + y^2 = 25", "x - y = 1" })]
        [InlineData(new[] { "x = y = 1" }, new[] { "x = y", "y = 1" })]
        public void Issue2450_EquationsReadsAConjunctionAsItsEquations(string[] written, string[] listed)
        {
            var asWritten = MathS.Equations(written.Select(e => (Entity)e)).Solve("x", "y");
            var asListed = MathS.Equations(listed.Select(e => (Entity)e)).Solve("x", "y");
            Assert.NotNull(asListed);
            Assert.Equal(asListed, asWritten);
            Assert.Equal(asListed, MathS.Equations(written.Select(e => (Entity)e).ToArray()).Solve("x", "y"));
        }

        // A conjunction with a conjunct that is not an equation is passed on as it was, and the
        // answer is unchanged: null, rather than the equations alone solved, which would answer
        // a different question.
        [Theory]
        [InlineData("x + y = 3 and x > 0")]
        [InlineData("x + y = 3 and x - y = 1 and x in RR")]
        public void Issue2450_EquationsKeepsAConjunctionWithAnotherConjunct(string written)
            => Assert.Null(MathS.Equations(written).Solve("x", "y"));

        // Over the reals a root of a piece between two kinks of the moduli was kept only where it evaluated to a real
        // inside the piece, and otherwise left out as though it were known not to be one. With x written 10^30 x the
        // decimals flushed the parts of the quartic's roots, near 10^-31, and read them as complex numbers near 2.27,
        // so all eight were left out and the equation was answered { }. Its four real roots are those of
        // x^4 - 10 x^2 + |x| + 1 = 0 over 10^30. Declining is an answer too; { } is not.
        // https://github.com/asc-community/AngouriMath/issues/2659
        [Fact]
        public void Issue2659_ARootThatIsNotReadAsARealIsNotLeftOut()
        {
            using var _ = MathS.Settings.Codomain.Set(AngouriMath.Core.Domain.Real);
            var solved = "(10^30 x)^4 - 10 (10^30 x)^2 + abs(10^30 x) + 1 = 0".ToEntity().Solve("x");
            if (solved is not Entity.Set.FiniteSet roots)
                return;
            var expected = UnflooredValues("x^4 - 10 x^2 + abs(x) + 1 = 0".ToEntity().Solve("x"));
            Assert.Equal(4, expected.Count);
            var values = UnflooredValues(roots);
            Assert.Equal(expected.Count, values.Count);
            foreach (var value in expected)
                Assert.Contains(values, root => IsCloseRelative(root.ScaleByPowerOfTen(30), value));
        }

        // A root of a piece that is not decided to be real, or not decided to be in the piece, declines the equation,
        // whatever made it undecided. x^4 - 10 x^2 - |x| + 10^-150 = 0 has four real roots, two near 3.21 and two near
        // 10^-150; the quartic formula's roots of a piece were 0 in place of the one near -10^-150, which the piece's
        // equation is 10^-150 at, and a root near 10^-150 that terms near 3 cancel to is rounding at a hundred digits.
        // Leaving either out answered the equation without them.
        // https://github.com/asc-community/AngouriMath/issues/2659
        [Theory]
        [InlineData("x^4 - 10 x^2 - abs(x) + 10^(-150)")]
        [InlineData("x^4 - 10 x^2 - abs(x) + 10^(-70)")]
        public void Issue2659_AnUndecidedRootOfAPieceDeclines(string expression)
        {
            using var _ = MathS.Settings.Codomain.Set(AngouriMath.Core.Domain.Real);
            var solved = AngouriMath.Functions.Algebra.AnalyticalSolving.ModulusSolver.SolveOverTheReals(expression.ToEntity(), MathS.Var("x"));
            if (solved is null)
                return;
            var values = UnflooredValues(solved);
            Assert.Equal(4, values.Count);
            Assert.Equal(2, values.Count(value => value.Abs().CompareTo(PeterO.Numbers.EDecimal.FromString("1E-60")) < 0 && !value.IsZero));
        }

        // What is decided still answers: a root a hair past the kink at 1, told from it by an enclosure, is left out,
        // and the roots of pieces with none real leave { }.
        // https://github.com/asc-community/AngouriMath/issues/2659
        [Theory]
        [InlineData("abs(x - 1) + x^2 - 1 - 10^(-40)", 2)]
        [InlineData("x^4 - 10 x^2 + abs(x) + 1", 4)]
        [InlineData("x^4 - 10 x^2 - abs(x) + 10^(-30)", 4)]
        [InlineData("x^4 + 10 x^2 + abs(x) + 1", 0)]
        [InlineData("(10^30 x)^4 + 10 (10^30 x)^2 + abs(10^30 x) + 1", 0)]
        [InlineData("x^2 + abs(x) + 1", 0)]
        [InlineData("abs(x) + x^2 - 2", 2)]
        public void Issue2659_ADecidedRootIsStillAnswered(string expression, int count)
        {
            using var _ = MathS.Settings.Codomain.Set(AngouriMath.Core.Domain.Real);
            var solved = AngouriMath.Functions.Algebra.AnalyticalSolving.ModulusSolver.SolveOverTheReals(expression.ToEntity(), MathS.Var("x"));
            Assert.NotNull(solved);
            var x = MathS.Var("x");
            var values = UnflooredValues(solved!);
            Assert.Equal(count, values.Count);
            using var unfloored = MathS.Settings.DecimalPrecisionContext.Set(Unfloored);
            foreach (var root in (Entity.Set.FiniteSet)solved!)
            {
                var residual = (Entity.Number.Complex)expression.ToEntity().Substitute(x, root).Evaled;
                Assert.True(residual.Abs().EDecimal.Abs().CompareTo(PeterO.Numbers.EDecimal.FromString("1E-50")) < 0, residual.Stringize());
            }
        }

        // A root much smaller than the others is what is left of terms near the large ones cancelling, and the formula
        // for the degree writes it as such a difference: evaluated, it was 0, or for a root near 10^-50 a number half
        // its size. The 0 failed the equation and was dropped, so the answer lacked the root; and on a piece of a
        // modulus the solver by cases declined, and Newton's method missed both roots near 10^-70 of
        // x^4 - 10 x^2 - |x| + 10^-70 = 0. The reference roots are mpmath's.
        // https://github.com/asc-community/AngouriMath/issues/2777
        [Theory]
        [InlineData("x^4 - 10 x^2 - abs(x) + 10^(-70) = 0", true,
            new[] { "-3.21113935327862652306867757873", "-1E-70", "1E-70", "3.21113935327862652306867757873" })]
        [InlineData("x^4 - 10 x^2 - abs(x) + 10^(-150) = 0", true,
            new[] { "-3.21113935327862652306867757873", "-1E-150", "1E-150", "3.21113935327862652306867757873" })]
        [InlineData("x^4 - 10 x^2 + x + 10^(-70) = 0", true,
            new[] { "-3.21113935327862652306867757873", "-1E-70", "0.100100301205527443579551111418", "3.11103905207309907948912646731" })]
        [InlineData("x^4 - 10 x^2 + x + 10^(-70) = 0", false,
            new[] { "-3.21113935327862652306867757873", "-1E-70", "0.100100301205527443579551111418", "3.11103905207309907948912646731" })]
        [InlineData("x^3 - 10 x^2 + x - 10^(-50) = 0", true,
            new[] { "1E-50", "0.101020514433643803605431850588", "9.89897948556635619639456814941" })]
        [InlineData("x^3 - 10 x + 10^(-70) = 0", false,
            new[] { "-3.16227766016837933199889354443", "1E-71", "3.16227766016837933199889354443" })]
        public void Issue2777_ARootTheFormulaLosesToRoundingIsAnswered(string equation, bool overTheReals, string[] expected)
        {
            using var _ = MathS.Settings.Codomain.Set(overTheReals ? AngouriMath.Core.Domain.Real : AngouriMath.Core.Domain.Complex);
            var values = UnflooredValues(equation.ToEntity().Solve("x"));
            Assert.Equal(expected.Length, values.Count);
            foreach (var root in expected.Select(PeterO.Numbers.EDecimal.FromString))
                Assert.Contains(values, value => value.Subtract(root).Abs().CompareTo(root.Abs().Multiply(PeterO.Numbers.EDecimal.FromString("1E-25"))) <= 0);
        }

        // Over the reals, where the solver by cases declines an equation in x and moduli of polynomials, Newton's
        // method is kept only where every number it answers is a real root: it answered |x| + x^2 = 10^-120 with
        // numbers off the real line, and |x - 1| + x^2 = 1 + 10^-98 with { 0, 1 }, each of which leaves 10^-98 exactly.
        // https://github.com/asc-community/AngouriMath/issues/2777
        [Theory]
        [InlineData("abs(x) + x^2 - 10^(-120) = 0")]
        [InlineData("abs(x - 1) + x^2 - 1 - 10^(-98) = 0")]
        [InlineData("abs(x - 1) + x^2 - 1 + 10^(-150) = 0")]
        public void Issue2777_NewtonsAnswerToAModulusEquationIsKeptOnlyWhereEachIsARealRoot(string equation)
        {
            using var _ = MathS.Settings.Codomain.Set(AngouriMath.Core.Domain.Real);
            var parsed = (Entity.Equalsf)equation.ToEntity();
            if (parsed.Solve("x") is not Entity.Set.FiniteSet roots)
                return;
            foreach (var root in roots)
            {
                var value = Assert.IsAssignableFrom<Entity.Number.Complex>(root.Evaled);
                Assert.True(value.ImaginaryPart.EDecimal.IsZero, root.Stringize());
                if (root is Entity.Number.Rational exact)
                    Assert.Equal(Entity.Number.Integer.Zero, (parsed.Left - parsed.Right).Substitute("x", exact).InnerSimplified);
            }
        }

        // A formula root whose value a hundred digits lose to cancellation is written exactly by Vieta's product, the
        // constant term over the leading one and the other roots, where that holds: the small root of
        // x^2 + (P + Q sqrt(2)) x - 2, with (1 + sqrt(2))^n = P + Q sqrt(2), is -2 over the large one. Answered by
        // Durand-Kerner, both roots came back in a hundred digits, which leave 1e-23 in the equation.
        // https://github.com/asc-community/AngouriMath/issues/2627
        // https://github.com/asc-community/AngouriMath/issues/2777
        [Theory]
        [InlineData(100, 2)]
        [InlineData(120, 5)]
        public void Issue2777_AFormulaRootLostToCancellationIsWrittenByTheProduct(int n, int c)
        {
            System.Numerics.BigInteger p = 1, q = 0;
            for (var i = 0; i < n; i++)
                (p, q) = (p + 2 * q, p + q);
            var equation = $"x^2 + ({p} + {q} sqrt(2)) x - {c}".ToEntity();
            var roots = Assert.IsType<Entity.Set.FiniteSet>(equation.SolveEquation("x"));
            Assert.Equal(2, roots.Count);
            foreach (var root in roots)
            {
                Assert.DoesNotContain(root.Nodes, node => node is Entity.Number.Real and not Entity.Number.Rational);
                var enclosure = AngouriMath.Numerics.PreciseEvaluation.Of(equation.Substitute("x", root), 300);
                Assert.True(enclosure is { } value
                    && value.Re.Magnitude.CompareTo(PeterO.Numbers.EDecimal.FromString("1E-60")) <= 0
                    && value.Im.Magnitude.CompareTo(PeterO.Numbers.EDecimal.FromString("1E-60")) <= 0, root.Stringize());
            }
        }

        // Newton's method is run from every sign change its scan of the real line brackets, at points 0.2 apart. A root
        // beside a pole, or beside a point the expression has no value at, has no sign change between it and the next
        // point of the scan: tan(x) = 2x is -0.34 at 4.6 and -21 at 4.8, with its root at 4.6042 and the pole at 3pi/2
        // between them, and gamma(x) = 1 has no value at -4 and its roots at -3.9553 and -3.1436 lie on either side
        // of -3.8 and -3.2, both below 1. Those roots were not answered. The reference roots are mpmath's, to 20 digits,
        // and each answer is the whole list of real roots in [-10, 10].
        // https://github.com/asc-community/AngouriMath/issues/2545
        [Theory]
        [InlineData("tan(x) = 2 x", new[] { "-7.7898837511445727737", "-4.6042167772005765146", "-1.1655611852072113068", "0",
            "1.1655611852072113068", "4.6042167772005765146", "7.7898837511445727737" })]
        [InlineData("x tan(x) = 28", new[] { "-7.5892948990851493579", "-4.5512534613810153626", "-1.516681996667486146",
            "1.516681996667486146", "4.5512534613810153626", "7.5892948990851493579" })]
        public void Issue2545_ARootBesideAPoleIsAnswered(string equation, string[] expected)
        {
            var roots = Assert.IsType<Entity.Set.FiniteSet>(equation.ToEntity().Solve("x"));
            AssertTheRealRootsInTheBox(roots.Select(root => Assert.IsAssignableFrom<Entity.Number.Complex>(root.Evaled)), expected);
        }

        // The issue's own example, which the solver now answers by its whole roots and a set builder (#2547), so it is
        // asked of Newton's method by name. x! = x is the same equation for x other than 0, and both are answered alike.
        // https://github.com/asc-community/AngouriMath/issues/2545
        [Theory]
        [InlineData("gamma(x) - 1")]
        [InlineData("x! - x")]
        public void Issue2545_GammaIsOneAtEveryRealRootInTheBox(string expression)
            => AssertTheRealRootsInTheBox(expression.ToEntity().SolveNt("x"), new[] {
                "-9.9999997244266292", "-9.0000027557148227", "-7.9999751970958207", "-7.0001983334073248",
                "-5.9986074800808756", "-5.0082181683225935", "-3.9552942848585979", "-3.1435808883499801", "1", "2" });

        private static void AssertTheRealRootsInTheBox(System.Collections.Generic.IEnumerable<Entity.Number.Complex> roots, string[] expected)
        {
            var reals = roots.Where(root => root.ImaginaryPart.IsZero)
                .Select(root => root.RealPart.EDecimal.ToDouble())
                .Where(root => root >= -10 && root <= 10)
                .OrderBy(root => root)
                .ToList();
            Assert.Equal(expected.Length, reals.Count);
            foreach (var (value, root) in expected.Select(double.Parse).Zip(reals))
                Assert.True(System.Math.Abs(value - root) <= 1e-12 * System.Math.Max(1, System.Math.Abs(value)), $"{root} for {value}");
        }

        // https://github.com/asc-community/AngouriMath/issues/2680
        // e^(-x) = sin(3x) overflowed the stack after about two minutes. The spellings of the equation
        // include sin(3x) expanded to 3 sin(x) cos(x)^2 - sin(x)^3, which the compensated pass rewrote in
        // sine alone; the spellings of that included cos(x)^2 again, and the same two questions were asked
        // inside each other until the stack ran out. Each has infinitely many real roots, one near every
        // multiple of pi/3 for large x, so no finite set answers it: a decline is honest, a finite set is not.
        [Theory]
        [InlineData("e^(-x) = sin(3x)")]
        [InlineData("e^(-x) + sin(x)^3 = 3 sin(x) cos(x)^2")]
        public void Issue2680_AQuestionIsNotAskedAgainInsideItself(string equation)
        {
            var task = System.Threading.Tasks.Task.Run(() => equation.Solve("x"));
            Assert.True(task.Wait(System.TimeSpan.FromSeconds(60)), $"{equation} did not finish within 60 s");
            Assert.IsNotType<Entity.Set.FiniteSet>(task.Result);
        }

        // lim x->0+ ln(x) cos(x) - ln(x) is 0: the logarithm times 1 - cos(x), which vanishes like x^2. Read at +oo, where
        // a limit at a finite point is moved, it is ln(1/x) (1 - cos(1/x)), and Gruntz's algorithm, the only rule that
        // settles an infinity less an infinity there, declined any expression holding a cosine. Written with e^x in
        // place of the cosine it was answered. Checked against mpmath at x = 1e-30 to 1e-240 (and 1e30 to 1e240).
        // https://github.com/asc-community/AngouriMath/issues/2690
        [Theory]
        [InlineData("ln(x) * cos(x) - ln(x)", "0+", "0")]
        [InlineData("ln(x) * cos(x) + ln(1/x)", "0+", "0")]
        [InlineData("ln(x) * cos(x) - ln(x) + 1", "0+", "1")]
        [InlineData("ln(x)^3 * sec(x) - ln(x)^3", "0+", "0")]
        [InlineData("ln(x)^3 * (sin(x)/x - 1)", "0+", "0")]
        [InlineData("ln(x) * cos(x) - ln(x) * e^x", "0+", "0")]
        [InlineData("ln(x) * sec(x) - ln(x) * (1 + x)^(1/3)", "0+", "0")]
        [InlineData("ln(x) * cos(1/x) - ln(x)", "+oo", "0")]
        [InlineData("ln(x)^2 * sec(1/x) - ln(x)^2", "+oo", "0")]
        public void Issue2690_ALogarithmTimesACosineLessTheLogarithmIsZero(string expression, string destination, string expected)
        {
            var (to, side) = destination.EndsWith("+")
                ? (destination.TrimEnd('+').ToEntity(), AngouriMath.Core.ApproachFrom.Right)
                : (destination.ToEntity(), AngouriMath.Core.ApproachFrom.BothSides);
            Assert.Equal(expected.ToEntity(), expression.ToEntity().Limit("x", to, side));
        }

        // Two-sided, the same difference is still left unevaluated: left of 0 the logarithm is not real, and two
        // agreeing sides off the real line are not the two-sided limit, as for x ln(x) and x^x at 0.
        [Fact]
        public void Issue2690_TwoSidedTheConventionForALogarithmAtZeroStands()
            => Assert.IsType<Entity.Limitf>("ln(x) * cos(x) - ln(x)".ToEntity().Limit("x", 0));

        // https://github.com/asc-community/AngouriMath/issues/2732
        // An open interval decided its own endpoint was a member when the element was the same number
        // written another way, because the two spellings evaluate to decimals that differ in the last digit.
        [Theory]
        [InlineData("(1 + sqrt(5)) / 2", "(0; 1/2 + sqrt(5) / 2)", false)]
        [InlineData("(-1 - sqrt(5)) / 2", "(-1/2 + -1/2 * sqrt(5); 0)", false)]
        [InlineData("(3 + sqrt(21)) / 2", "(0; 3/2 + sqrt(21) / 2)", false)]
        [InlineData("(1 + sqrt(5)) / 2", "(0; 1/2 + sqrt(5) / 2]", true)]
        [InlineData("(-1 - sqrt(5)) / 2", "[-1/2 + -1/2 * sqrt(5); 0)", true)]
        [InlineData("sqrt(2)", "(sqrt(2); 3)", false)]
        [InlineData("sqrt(2) + 10^(-120)", "(0; sqrt(2))", false)]
        [InlineData("sqrt(2) - 10^(-120)", "(0; sqrt(2))", true)]
        public void Issue2732_AnEndWrittenAnotherWayIsThatEnd(string element, string interval, bool expected)
        {
            var set = Assert.IsAssignableFrom<Entity.Set>(interval.ToEntity());
            Assert.True(set.TryContains(element.ToEntity(), out var contains), $"{element} in {interval} undecided");
            Assert.Equal(expected, contains);
            Assert.Equal(expected, (bool)$"{element} in {interval}".ToEntity().EvalBoolean());
        }

        // Each answer checked at its ends, written as the roots are, and just inside and outside them.
        [Theory]
        [InlineData("x^2 + x <= 1", new[] { "(-1 - sqrt(5)) / 2", "(-1 + sqrt(5)) / 2" })]
        [InlineData("x^2 - 3*x <= 3", new[] { "(3 - sqrt(21)) / 2", "(3 + sqrt(21)) / 2" })]
        [InlineData("6*x^2 + 22*x - 9 >= 0", new[] { "(-11 - 5 sqrt(7)) / 6", "(-11 + 5 sqrt(7)) / 6" })]
        [InlineData("sqrt(x^2 - 4) >= 1/2", new[] { "-sqrt(17) / 2", "sqrt(17) / 2" })]
        public void Issue2732_ANonStrictInequalityHoldsItsIrrationalRoots(string inequality, string[] roots)
        {
            var solved = Assert.IsAssignableFrom<Entity.Set>(inequality.ToEntity().Solve("x").Simplify());
            foreach (var root in roots)
                foreach (var offset in new[] { "0", "10^(-6)", "-10^(-6)" })
                {
                    var point = (root.ToEntity() + offset.ToEntity());
                    var holds = (bool)inequality.ToEntity().Substitute("x", point).EvalBoolean();
                    Assert.True(solved.TryContains(point, out var contains), $"{point} in {solved} undecided");
                    Assert.True(holds == contains, $"{inequality} solved to {solved}, which disagrees with it at x = {point}");
                }
        }

        // https://github.com/asc-community/AngouriMath/issues/2733
        // An inequality is over the reals, and its non-strict form answered with the equation's complex roots.
        [Theory]
        [InlineData("x^2 + 1 <= 0", "{ }")]
        [InlineData("-x^2 - 1 >= 0", "{ }")]
        [InlineData("x^2 - 2*x + 1 <= -1", "{ }")]
        [InlineData("exp(x^2 + 3/2) <= 4", "{ }")]
        [InlineData("x^2 + 1 >= 0", "RR")]
        [InlineData("x^2 + 1 >= 2", "(-oo; -1] \\/ [1; +oo)")]
        public void Issue2733_ANonStrictInequalityHasOnlyRealSolutions(string inequality, string expected)
            => Assert.Equal(expected.ToEntity().Simplify(), inequality.ToEntity().Solve("x").Simplify());

        // https://github.com/asc-community/AngouriMath/issues/2885
        // The discriminant of two irrational roots 10^-30 apart is 10^-60, and it evaluated to 0: > 0 was RR
        // and < 0 was { }. A discriminant of -10^-60 was read the same way, as a double root.
        [Theory]
        [InlineData("(x - sqrt(2))(x - sqrt(2) - 10^(-30)) > 0", "(-oo; sqrt(2)) \\/ (sqrt(2) + 10^(-30); +oo)")]
        [InlineData("(x - pi)(x - pi - 10^(-30)) < 0", "(pi; pi + 10^(-30))")]
        [InlineData("x^2 - (2 pi + 10^(-30)) x + pi (pi + 10^(-30)) < 0", "(pi; pi + 10^(-30))")]
        [InlineData("(x - pi)(x - pi - 10^(-30)) <= 0", "[pi; pi + 10^(-30)]")]
        [InlineData("(x - pi)(x - pi - 10^(-60)) > 0", "(-oo; pi) \\/ (pi + 10^(-60); +oo)")]
        [InlineData("-(x - e)(x - e - 10^(-40)) > 0", "(e; e + 10^(-40))")]
        [InlineData("(x - pi)^2 + 10^(-60) > 0", "RR")]
        [InlineData("(x - pi)^2 + 10^(-60) <= 0", "{ }")]
        public void Issue2885_CloseIrrationalRootsAreTwoRoots(string inequality, string expected)
        {
            var solved = Assert.IsAssignableFrom<Entity.Set>(inequality.ToEntity().Solve("x").Simplify());
            var wanted = Assert.IsAssignableFrom<Entity.Set>(expected.ToEntity().Simplify());
            var (gap, centre) = inequality.Contains("10^(-60)") ? ("10^(-60)", "pi") : inequality.Contains("10^(-40)") ? ("10^(-40)", "e")
                : ("10^(-30)", inequality.Contains("sqrt(2)") ? "sqrt(2)" : "pi");
            foreach (var at in new[] { $"{centre}", $"{centre} + {gap}/2", $"{centre} + {gap}", $"{centre} - 1", $"{centre} + 1" })
            {
                var point = at.ToEntity();
                Assert.True(wanted.TryContains(point, out var expectedly), $"{at} in {wanted} undecided");
                Assert.True(solved.TryContains(point, out var contains), $"{at} in {solved} undecided");
                Assert.True(expectedly == contains, $"{inequality} solved to {solved}, which disagrees at x = {at}");
            }
        }

        // https://github.com/asc-community/AngouriMath/issues/2885
        // Roots closer than the working digits. The interval between two ends that evaluate alike was empty,
        // two rationals that evaluate alike were ordered as the formula wrote them, a root was rounded onto
        // the other root or onto a number that is no root, and 7 + pi 10^(-60) was read as the rational 7.
        [Theory]
        [InlineData("(x - pi)(x - pi - 10^(-120)) < 0", "(pi; pi + 10^(-120))", "pi", "10^(-120)")]
        [InlineData("(x - pi)(x - pi - 10^(-120)) >= 0", "(-oo; pi] \\/ [pi + 10^(-120); +oo)", "pi", "10^(-120)")]
        [InlineData("-(x - sqrt(2))(x - sqrt(2) - 10^(-99)) >= 0", "[sqrt(2); sqrt(2) + 10^(-99)]", "sqrt(2)", "10^(-99)")]
        [InlineData("-(x - 2)(x - 2 - 10^(-100)) > 0", "(2; 2 + 10^(-100))", "2", "10^(-100)")]
        [InlineData("(x - 2)^2 + (pi * 10^(-30))^2 <= 0", "{ }", "2", "10^(-30)")]
        [InlineData("x^2 - (7 + pi * 10^(-60)) * x + 5 * (2 + pi * 10^(-60)) <= 0", "[2 + pi * 10^(-60); 5]", "2", "pi * 10^(-60)")]
        [InlineData("x^2 - (4 + 10^(-51)) * x + 2 * (2 + 10^(-51)) <= 0", "[2; 2 + 10^(-51)]", "2", "10^(-51)")]
        [InlineData("x^2 - (4 + pi * 10^(-50)) * x + 2 * (2 + pi * 10^(-50)) <= 0", "[2; 2 + pi * 10^(-50)]", "2", "pi * 10^(-50)")]
        [InlineData("x^2 - (4 + pi * 10^(-50)) * x + 2 * (2 + pi * 10^(-50)) >= 0", "(-oo; 2] \\/ [2 + pi * 10^(-50); +oo)", "2", "pi * 10^(-50)")]
        public void Issue2885_RootsCloserThanTheWorkingDigits(string inequality, string expected, string centre, string gap)
        {
            var solved = Assert.IsAssignableFrom<Entity.Set>(inequality.ToEntity().Solve("x").Simplify());
            var wanted = Assert.IsAssignableFrom<Entity.Set>(expected.ToEntity().Simplify());
            foreach (var at in new[] { centre, $"{centre} + {gap} / 2", $"{centre} + {gap}", $"{centre} + 2 * {gap}", $"{centre} - 1", $"{centre} + 4", $"{centre} + 3" })
            {
                var point = at.ToEntity();
                Assert.True(wanted.TryContains(point, out var expectedly), $"{at} in {wanted} undecided");
                Assert.True(solved.TryContains(point, out var contains), $"{at} in {solved} undecided");
                Assert.True(expectedly == contains, $"{inequality} solved to {solved}, which disagrees at x = {at}");
            }
        }

        // https://github.com/asc-community/AngouriMath/issues/2885
        // A root a hair from a rational was rounded to it where the equation holds there to the working digits:
        // onto the other root, which left one, or onto 2, which is no root.
        [Theory]
        [InlineData("x^2 - (4 + 10^(-51)) * x + 2 * (2 + 10^(-51)) = 0", "2", "2 + 10^(-51)")]
        [InlineData("x^2 - (4 + sqrt(2) * 10^(-20)) * x + 2 * (2 + sqrt(2) * 10^(-20)) = 0", "2", "2 + sqrt(2) * 10^(-20)")]
        [InlineData("x^2 - (7 + pi * 10^(-60)) * x + 5 * (2 + pi * 10^(-60)) = 0", "5", "2 + pi * 10^(-60)")]
        public void Issue2885_ARootIsNotRoundedOntoAnother(string equation, string first, string second)
        {
            var roots = Assert.IsType<Entity.Set.FiniteSet>(equation.ToEntity().Solve("x"));
            Assert.Equal(2, roots.Count);
            foreach (var root in new[] { first, second })
                Assert.Contains(roots, member => (member - root.ToEntity()).Simplify() == 0);
        }

        // https://github.com/asc-community/AngouriMath/issues/2885
        // An interval whose ends evaluate alike to the working digits was a point or empty.
        [Theory]
        [InlineData("(pi; pi + 10^(-120))", "pi + 10^(-121)", true)]
        [InlineData("[sqrt(2) + 10^(-110); sqrt(2)]", "sqrt(2)", false)]
        [InlineData("[e; e + 10^(-105)] \\/ (e + 10^(-105); e + 10^(-104))", "e + 10^(-104) / 2", true)]
        public void Issue2885_AnIntervalOfEndsThatEvaluateAlike(string interval, string point, bool member)
        {
            var simplified = Assert.IsAssignableFrom<Entity.Set>(interval.ToEntity().Simplify());
            Assert.True(simplified.TryContains(point.ToEntity(), out var contains), $"{point} in {simplified} undecided");
            Assert.Equal(member, contains);
        }

        // https://github.com/asc-community/AngouriMath/issues/2885
        // Ends that are one number written two ways still make a point.
        [Fact]
        public void Issue2885_AnIntervalOfOneNumberWrittenTwoWaysIsAPoint()
            => Assert.Equal(MathS.Sets.Finite("2 sqrt(2)".ToEntity()), "[sqrt(8); 2 sqrt(2)]".ToEntity().Simplify());

        // https://github.com/asc-community/AngouriMath/issues/2885
        // Coefficients that evaluate to rationals and are not were read as those rationals, so the sign table
        // answered (x - 2)(x - 2 - sqrt(2) 10^(-60))(x - 3) < 0 as though 2 were a double root.
        [Fact]
        public void Issue2885_ACoefficientThatOnlyEvaluatesToARational()
        {
            Entity.Set solved;
            try { solved = "(x - 2)(x - 2 - sqrt(2) * 10^(-60))(x - 3) < 0".ToEntity().Solve("x"); }
            catch (AngouriMath.Core.Exceptions.NotSufficientlySupportedException) { return; }
            Assert.True(solved.TryContains("2 + sqrt(2) * 10^(-61)".ToEntity(), out var contains) && !contains, $"{solved}");
        }

        // https://github.com/asc-community/AngouriMath/issues/2885
        // A number a hair from a rational evaluates to that rational, and a member that does is keyed by
        // itself. Membership missed the key and never compared such a member, so 2 + pi 10^(-60) was not in
        // { 2 + pi 10^(-60) }. A member whose evaluation rounding moved by more than the downcasting
        // tolerance was not near the point at all.
        [Theory]
        [InlineData("{ 2 + pi * 10^(-60) }", "2 + pi * 10^(-60)", true)]
        [InlineData("{ 2 + pi * 10^(-60) }", "2", false)]
        [InlineData("{ 2 + sqrt(2) * 10^(-51) }", "2 + sqrt(2) * 10^(-51)", true)]
        [InlineData("{ -(-2 - pi / 10^60), 5 }", "2 + pi * 10^(-60)", true)]
        [InlineData("{ -(-2 - pi / 10^60), 5 }", "2 + pi * 10^(-61)", false)]
        [InlineData("{ 2, (4 + pi / 10^50 + sqrt(pi^2 / 10^100)) / 2 }", "2 + pi * 10^(-50)", true)]
        public void Issue2885_ANumberThatEvaluatesToARationalIsAMember(string set, string point, bool member)
        {
            foreach (var written in new[] { set.ToEntity(), set.ToEntity().Simplify() })
            {
                var asSet = Assert.IsAssignableFrom<Entity.Set>(written);
                Assert.True(asSet.TryContains(point.ToEntity(), out var contains), $"{point} in {asSet} undecided");
                Assert.True(member == contains, $"{point} in {asSet} was {contains}");
            }
        }

        // https://github.com/asc-community/AngouriMath/issues/2885
        // The roots of an equation each a member of its answer, past the working digits.
        [Theory]
        [InlineData("(x - 2 - pi * 10^(-60)) * (x - 5) = 0", "2 + pi * 10^(-60)", "5")]
        [InlineData("x^2 - (4 + sqrt(2) * 10^(-60)) * x + 2 * (2 + sqrt(2) * 10^(-60)) = 0", "2", "2 + sqrt(2) * 10^(-60)")]
        [InlineData("x^2 - (14 + pi * 10^(-100)) * x + 7 * (7 + pi * 10^(-100)) = 0", "7", "7 + pi * 10^(-100)")]
        public void Issue2885_EachRootIsAMemberOfTheAnswer(string equation, string first, string second)
        {
            var roots = Assert.IsAssignableFrom<Entity.Set>(equation.ToEntity().Solve("x"));
            foreach (var root in new[] { first, second })
                Assert.True(roots.TryContains(root.ToEntity(), out var contains) && contains, $"{root} in {roots}");
        }

        // https://github.com/asc-community/AngouriMath/issues/2885
        // Two decimals 3 10^(-50) apart were read as two numbers, but downcasting moves an evaluation that
        // far: the end below is 2 + pi 10^(-50), which was a member of the open interval it ends.
        [Fact]
        public void Issue2885_AnEndIsNotInsideTheOpenIntervalItEnds()
        {
            var interval = Assert.IsAssignableFrom<Entity.Set>("(-oo; (7 + pi / 10^50 - sqrt((-4) * (10 + pi / (2 * 10^49)) + (-pi / 10^50 - 7) ^ 2)) / 2)".ToEntity());
            Assert.False(interval.TryContains("2 + pi * 10^(-50)".ToEntity(), out var contains) && contains);
        }

        // https://github.com/asc-community/AngouriMath/issues/2793
        // An integer written out with more digits than half the working precision was parsed as a decimal,
        // so -1/10^60 written out was a decimal and not the rational it is.
        [Theory]
        [InlineData("1000000000000000000000000000000000000000000000000000000000000", "10^60")]
        [InlineData("-1/1000000000000000000000000000000000000000000000000000000000000", "-10^(-60)")]
        [InlineData("123456789012345678901234567890123456789012345678901234567890123", "123456789012345678901234567890123456789012345678901234567890123")]
        [InlineData("1000000000000000000000000000000000000000000000000000000000000.000", "10^60")]
        public void Issue2793_AnIntegerWrittenOutIsExact(string written, string value)
        {
            var evaluated = written.ToEntity().Evaled;
            Assert.IsAssignableFrom<Entity.Number.Rational>(evaluated);
            Assert.Equal(value.ToEntity().Evaled, evaluated);
        }

        // https://github.com/asc-community/AngouriMath/issues/2793
        // The roots are -1 and +-10^-30. Written with the literal quotients, over the reals it was { -1 },
        // and over the complex numbers it was left unsolved.
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Issue2793_TinyLiteralCoefficientsKeepEveryRoot(bool overTheReals)
        {
            using var _ = MathS.Settings.Codomain.Set(overTheReals ? AngouriMath.Core.Domain.Real : AngouriMath.Core.Domain.Complex);
            var equation = "x^3 + x^2 + (-1/1000000000000000000000000000000000000000000000000000000000000)*x + (-1/1000000000000000000000000000000000000000000000000000000000000) = 0".ToEntity();
            var roots = Assert.IsType<Entity.Set.FiniteSet>(equation.Solve("x"));
            Assert.Equal(3, roots.Count);
            foreach (var root in new[] { "-1", "10^(-30)", "-10^(-30)" })
                Assert.Contains(root.ToEntity().Evaled, roots.Select(found => found.Evaled));
            foreach (var root in roots)
                Assert.Equal(Entity.Number.Integer.Zero, ((Entity.Equalsf)equation).Left.Substitute("x", root).Evaled);
        }

        // https://github.com/asc-community/AngouriMath/issues/2793
        // Written with decimals, a coefficient below the zero range took the discriminant to zero, Cardano's
        // roots came out as 0 and failed, and over the reals the root that passed was answered alone.
        // Unsolved is honest; an answer has to have every real root.
        [Theory]
        [InlineData("x^3 + x^2 - 1e-60 x - 1e-60 = 0", new[] { "-1", "10^(-30)", "-10^(-30)" })]
        [InlineData("x^3 + 2x^2 - 1e-60 x - 2e-60 = 0", new[] { "-2", "10^(-30)", "-10^(-30)" })]
        public void Issue2793_ADecimalCoefficientDoesNotLoseARealRoot(string equation, string[] realRoots)
        {
            using var _ = MathS.Settings.Codomain.Set(AngouriMath.Core.Domain.Real);
            var solved = equation.ToEntity().Solve("x");
            if (solved is not Entity.Set.FiniteSet roots)
                return;
            var values = roots.Select(root => root.EvalNumerical()).ToList();
            foreach (var root in realRoots)
            {
                var expected = root.ToEntity().EvalNumerical();
                Assert.Contains(values, value => (value - expected).Abs().EDecimal.Abs().CompareTo(expected.Abs().EDecimal.Multiply(PeterO.Numbers.EDecimal.FromString("1E-20"))) <= 0);
            }
        }

        // https://github.com/asc-community/AngouriMath/issues/2853
        // In t = e^(i x) these are quotients of polynomials whose numerator has a repeated root at a zero of
        // cos(x), where sec, tan or the turned-over 1/cot has a pole. Newton's method crawled to it and stopped
        // short, at 1.0000034 i for tan(x) / sec(x) = 1, and that near-copy was answered as a root:
        // ln(1.000003366349i) / i + 2 pi n, where sin(x) is 1 + 5.7e-12. tan(x) / sec(x) is sin(x) where cos(x)
        // is not 0, and sin(x) = 1 only where it is, so there are no roots.
        [Theory]
        [InlineData("tan(x) / sec(x) = 1")]
        [InlineData("cos(x) / cot(x) = 1")]
        [InlineData("tan(x)^2 * cos(x)^2 = 1")]
        public void Issue2853_NoRootBesideAPole(string equation)
            => Assert.Empty(Assert.IsType<Entity.Set.FiniteSet>(equation.ToEntity().Solve("x")));

        // cos(x)^2 / cot(x) is sin(x) cos(x), which is 1/2 at pi/4 + pi n, as cos(x)^2 tan(x) = 1/2 is answered;
        // it came back as dozens of numbers off the real line, good to 7 digits.
        [Fact]
        public void Issue2853_RepeatedRootsOfTheNumeratorAreExact()
        {
            var members = new System.Collections.Generic.List<Entity.Number.Complex>();
            void Collect(Entity set)
            {
                switch (set)
                {
                    case Entity.Set.Unionf(var left, var right):
                        Collect(left);
                        Collect(right);
                        break;
                    case Entity.Set.IndexedUnionf family:
                        for (var n = -2; n <= 2; n++)
                            Collect(family.Body.Substitute(family.Var, n));
                        break;
                    case Entity.Set.FiniteSet finite:
                        members.AddRange(finite.Select(member => Assert.IsAssignableFrom<Entity.Number.Complex>(member.Evaled)));
                        break;
                    default:
                        Assert.True(false, $"{set} is not a union of families of numbers");
                        break;
                }
            }
            Collect("cos(x)^2 / cot(x) = 1/2".ToEntity().Solve("x").InnerSimplified);
            Assert.NotEmpty(members);
            var halfTurns = new System.Collections.Generic.HashSet<bool>();
            var tolerance = PeterO.Numbers.EDecimal.FromString("1E-25");
            foreach (var member in members)
            {
                Assert.True(member.ImaginaryPart.EDecimal.Abs().CompareTo(tolerance) <= 0, member.Stringize());
                var turns = ((member - "pi / 4".ToEntity()) / MathS.pi).EvalNumerical().RealPart.EDecimal;
                var nearest = turns.RoundToExponent(0, PeterO.Numbers.ERounding.HalfEven);
                Assert.True(turns.Subtract(nearest).Abs().CompareTo(tolerance) <= 0, member.Stringize());
                halfTurns.Add(nearest.ToEInteger().IsEven);
            }
            // Both pi/4 and 5 pi/4 + 2 pi n: no root is missing.
            Assert.Equal(2, halfTurns.Count);
        }

        // https://github.com/asc-community/AngouriMath/issues/2830
        // A base the denominator holds twice, written as a product, was counted once when the equation was
        // multiplied by its common denominator: (x + 1) / (2 (x - 1) (x - 1)) = 1 became (x + 1) / 2 - (x - 1) = 0,
        // whose root 3 is not one of the equation's, and the answer was { }. The roots are checked by value.
        [Theory]
        [InlineData("(x + 1) / (1/4 * (x - 1) * (x - 1) * (x + 1)) = 1", new[] { 3.0 })]
        [InlineData("(x + 1) / (2 * (x - 1) * (x - 1)) = 1", new[] { 2.2807764064044151, 0.21922359359558485 })]
        [InlineData("(x + 1) / (1/4 * (x - 1) * (x - 1)) = 1", new[] { 6.4641016151377546, -0.46410161513775459 })]
        [InlineData("3 * (1/2 - x) * (x - 1/2) / ((x - 1/2) * 4 * (x - 1/2) * (x - 2)) = 1", new[] { 1.25 })]
        public void Issue2830_ARepeatedFactorInADenominatorIsCountedEachTime(string equation, double[] expected)
        {
            var roots = Assert.IsType<Entity.Set.FiniteSet>(equation.ToEntity().Solve("x"));
            var values = roots.Select(root => root.EvalNumerical()).ToList();
            Assert.All(values, value => Assert.Equal(0.0, value.ImaginaryPart.EDecimal.ToDouble(), 12));
            Assert.Equal(expected.OrderBy(v => v), values.Select(value => value.RealPart.EDecimal.ToDouble()).OrderBy(v => v),
                new ToleranceComparer(1e-12));
        }

        // https://github.com/asc-community/AngouriMath/issues/2854
        // Inverting u^(p/q) took only v^(q/p), the principal preimage, where every w with w^p = v^q whose own power is v
        // is one: (e^(2 pi i/3))^(3/2) is e^(pi i) = -1, so x^(3/2) = -1 has that root and its conjugate, and was
        // answered { }. The roots are shift + modulus e^(i pi t) for each listed t.
        [Theory]
        [InlineData("(x^(3/2))^2 = -1", 0, 1, new[] { 1.0 / 3, -1.0 / 3, 1.0 })]
        [InlineData("x^(3/2) = -1", 0, 1, new[] { 2.0 / 3, -2.0 / 3 })]
        [InlineData("x^(5/2) = i", 0, 1, new[] { 1.0 / 5, 1.0, -3.0 / 5 })]
        [InlineData("((x - 2)^(3/2))^2 + 1 = 0", 2, 1, new[] { 1.0 / 3, -1.0 / 3, 1.0 })]
        [InlineData("x^(5/3) = -1", 0, 1, new[] { 1.0, 3.0 / 5, -3.0 / 5 })]
        [InlineData("x^(-3/2) = -1", 0, 1, new[] { 2.0 / 3, -2.0 / 3 })]
        [InlineData("x^(3/2) = -8", 0, 4, new[] { 2.0 / 3, -2.0 / 3 })]
        [InlineData("x^(2/3) = 4", 0, 8, new[] { 0.0, 1.0 })]
        public void Issue2854_EveryPreimageOfARationalPowerIsARoot(string equation, int shift, int modulus, double[] turns)
        {
            var roots = Assert.IsType<Entity.Set.FiniteSet>(equation.ToEntity().Solve("x"));
            static System.Numerics.Complex Value(Entity entity) => entity.EvalNumerical() is var value
                ? new(value.RealPart.EDecimal.ToDouble(), value.ImaginaryPart.EDecimal.ToDouble()) : default;
            var values = roots.Select(Value).ToList();
            Assert.Equal(turns.Length, values.Count);
            foreach (var t in turns)
            {
                var expected = shift + System.Numerics.Complex.FromPolarCoordinates(modulus, System.Math.PI * t);
                Assert.Contains(values, value => (value - expected).Magnitude < 1e-12);
            }
            // And each is a root of the equation as the library itself reads it.
            var difference = equation.ToEntity() is Entity.Equalsf(var left, var right) ? left - right : equation.ToEntity();
            foreach (var root in roots)
                Assert.True(Value(difference.Substitute("x", root)).Magnitude < 1e-20, $"{root} is not a root");
        }

        // https://github.com/asc-community/AngouriMath/issues/2854
        // A value reached through another inversion, -sqrt(3) from arctan(u) = -pi/3, is real, but its argument does
        // not fold to pi, and reading it by value left every candidate on the real line undecided, so the equation was
        // returned unsolved. sqrt never has a negative real part, so the square roots have no root; the cube root of a
        // negative real is the real one, so x^(1/3) = -sqrt(3) is x = -3 sqrt(3). And -sqrt(2), and e^(1 + i pi) as
        // the inverse of ln writes -e, have the preimages -1 has: 2^(1/3) e^(+-2 pi i/3) and e^(2/3) e^(+-2 pi i/3).
        // The roots are listed as real and imaginary parts in turn.
        [Theory]
        [InlineData("arctan(sqrt(x + 1)) = -pi/3", new double[0])]
        [InlineData("arctan(sqrt(x) - 1) = -pi/3", new double[0])]
        [InlineData("arctan(1/sqrt(x)) = -pi/3", new double[0])]
        [InlineData("arctan(x^(1/3)) = -pi/3", new[] { -5.196152422706632, 0 })]
        [InlineData("arctan(sqrt(x)) = -pi/3", new double[0])]
        [InlineData("x^(3/2) = -sqrt(2)", new[] { -0.6299605249474363, 1.0911236359717216, -0.6299605249474363, -1.0911236359717216 })]
        [InlineData("ln(x^(3/2)) = 1 + i*pi", new[] { -0.9738670205273374, 1.686787159369072, -0.9738670205273374, -1.686787159369072 })]
        public void Issue2854_AValueReachedThroughAnotherInversionIsDecided(string equation, double[] parts)
        {
            var roots = Assert.IsType<Entity.Set.FiniteSet>(equation.ToEntity().Solve("x"));
            static System.Numerics.Complex Value(Entity entity) => entity.EvalNumerical() is var value
                ? new(value.RealPart.EDecimal.ToDouble(), value.ImaginaryPart.EDecimal.ToDouble()) : default;
            var values = roots.Select(Value).ToList();
            Assert.Equal(parts.Length / 2, values.Count);
            for (var k = 0; k < parts.Length; k += 2)
            {
                var expected = new System.Numerics.Complex(parts[k], parts[k + 1]);
                Assert.Contains(values, value => (value - expected).Magnitude < 1e-12);
            }
            var difference = equation.ToEntity() is Entity.Equalsf(var left, var right) ? left - right : equation.ToEntity();
            foreach (var root in roots)
                Assert.True(Value(difference.Substitute("x", root)).Magnitude < 1e-20, $"{root} is not a root");
        }

        private sealed class ToleranceComparer : System.Collections.Generic.IEqualityComparer<double>
        {
            private readonly double tolerance;
            public ToleranceComparer(double tolerance) => this.tolerance = tolerance;
            public bool Equals(double a, double b) => System.Math.Abs(a - b) <= tolerance;
            public int GetHashCode(double value) => 0;
        }

        // https://github.com/asc-community/AngouriMath/issues/2793
        // The root (s - sqrt(s^2 - 8)) / 2 of x^2 - s x + 2, about 2e-60 for s = 10^60 + 7, evaluated to 0 by cancellation,
        // and x + 2/x = s was answered with the other root alone. The product of the roots is 2, so neither is 0.
        [Theory]
        [InlineData("x + 2/x - (10^60 + 7) = 0")]
        [InlineData("x + 2/x - 1000000000000000000000000000000000000000000000000000000000007 = 0")]
        [InlineData("x^2 - (10^60 + 7) x + 2 = 0")]
        public void Issue2793_AQuadraticRootNearZeroIsNotLost(string equation)
        {
            var roots = Assert.IsType<Entity.Set.FiniteSet>(equation.ToEntity().Solve("x"));
            Assert.Equal(2, roots.Count);
            var left = ((Entity.Equalsf)equation.ToEntity()).Left;
            foreach (var root in roots)
            {
                var residual = AngouriMath.Numerics.PreciseEvaluation.Of(left.Substitute("x", root), 400);
                Assert.True(residual is { } value && value.Re.Magnitude.CompareTo(PeterO.Numbers.EDecimal.FromString("1E-100")) <= 0
                    && value.Im.Magnitude.CompareTo(PeterO.Numbers.EDecimal.FromString("1E-100")) <= 0, $"{root} leaves {residual}");
            }
        }

        // https://github.com/asc-community/AngouriMath/issues/2913
        // A finite set keyed its members by their evaluations to the working digits, so two roots closer
        // than those digits were one member, and the solve answered one root of two; Cardano's formula
        // took a D0 under a part in 10^30 of its terms for 0, and the quadratic formula a discriminant
        // that simplifying flushed to 0, each writing a cluster of roots as one. Every root listed
        // must be answered, once, as itself: each answered root is within 10^(-600) of one listed.
        [Theory]
        [InlineData("x^2 - 2*sqrt(2)*x + 2 - 10^(-300) = 0", "sqrt(2) - 10^(-150); sqrt(2) + 10^(-150)")]
        [InlineData("x^3 - 3*sqrt(2)*x^2 + (6 - 10^(-300))*x - 2*sqrt(2) + 10^(-300)*sqrt(2) = 0", "sqrt(2); sqrt(2) - 10^(-150); sqrt(2) + 10^(-150)")]
        [InlineData("(x - sqrt(2) + 10^(-150))*(x - sqrt(2) - 10^(-150)) = 0", "sqrt(2) - 10^(-150); sqrt(2) + 10^(-150)")]
        [InlineData("x^3 - (3 + 3*sqrt(3))*x^2 + (6*sqrt(3) + 12 - 10^(-200))*x - (1 + sqrt(3))*(4 + 2*sqrt(3) - 10^(-200)) = 0", "1 + sqrt(3); 1 + sqrt(3) - 10^(-100); 1 + sqrt(3) + 10^(-100)")]
        [InlineData("x^2 - 2*(1 + sqrt(3))*x + (1 + sqrt(3))^2 - 10^(-500) = 0", "1 + sqrt(3) - 10^(-250); 1 + sqrt(3) + 10^(-250)")]
        [InlineData("x^2 - 2*sqrt(2)*x + 2 + 10^(-300) = 0", "sqrt(2) - i * 10^(-150); sqrt(2) + i * 10^(-150)")]
        [InlineData("(x - sqrt(2))^2 = 0", "sqrt(2)")]
        [InlineData("(x - pi)^2*(x + sqrt(3)) = 0", "pi; -sqrt(3)")]
        // Discriminants that cancel only once sqrt(2) and pi are each read as a symbol.
        [InlineData("x^2 + (2 - 4*sqrt(2))*x + 9 - 10^(-300) - 4*sqrt(2) = 0", "2*sqrt(2) - 1 - 10^(-150); 2*sqrt(2) - 1 + 10^(-150)")]
        [InlineData("x^2 - 2*(pi + sqrt(2))*x + 2*sqrt(2)*pi + pi^2 + 2 - 10^(-600) = 0", "pi + sqrt(2) - 10^(-300); pi + sqrt(2) + 10^(-300)")]
        public void Issue2913_RootsCloserThanTheWorkingDigitsAreEachAnswered(string equation, string listed)
            => AssertAnsweredOnce(equation, listed);

        // https://github.com/asc-community/AngouriMath/issues/2913
        // Over the reals, a root off the real line by less than the working digits is not answered.
        [Theory]
        [InlineData("x^2 - 2*sqrt(2)*x + 2 + 10^(-300) = 0", "")]
        [InlineData("(x^2 - 2*sqrt(2)*x + 2 + 10^(-300))*(x - 1) = 0", "1")]
        [InlineData("x^2 - 2*sqrt(2)*x + 2 - 10^(-300) = 0", "sqrt(2) - 10^(-150); sqrt(2) + 10^(-150)")]
        public void Issue2913_OverTheRealsARootOffTheLineByLessThanTheWorkingDigitsIsLeftOut(string equation, string listed)
        {
            using var _ = MathS.Settings.Codomain.Set(AngouriMath.Core.Domain.Real);
            AssertAnsweredOnce(equation, listed);
        }

        // Every root listed is answered, once, as itself: each answered root is within 10^(-600) of one listed.
        private static void AssertAnsweredOnce(string equation, string listed)
        {
            var roots = Assert.IsType<Entity.Set.FiniteSet>(equation.ToEntity().Solve("x"));
            var expected = listed.Split(new[] { ';' }, System.StringSplitOptions.RemoveEmptyEntries).Select(root => root.ToEntity()).ToList();
            Assert.Equal(expected.Count, roots.Count);
            foreach (var root in expected)
                Assert.True(roots.Count(answered => AngouriMath.Numerics.PreciseEvaluation.Of(answered - root, 1000) is { } difference
                    && difference.Re.Magnitude.CompareTo(PeterO.Numbers.EDecimal.FromString("1E-600")) <= 0
                    && difference.Im.Magnitude.CompareTo(PeterO.Numbers.EDecimal.FromString("1E-600")) <= 0) == 1,
                    $"{root} is not answered once in {roots}");
        }

        // https://github.com/asc-community/AngouriMath/issues/2913
        // Two numbers that evaluate alike to the working digits are one member only where they are
        // shown to be one number.
        [Theory]
        [InlineData("sqrt(2) + 10^(-150)", "{ sqrt(2) - 10^(-150) }", false)]
        [InlineData("sqrt(2)", "{ sqrt(2) - 10^(-150), sqrt(2) + 10^(-150) }", false)]
        [InlineData("sqrt(2) + 10^(-150)", "{ sqrt(2) - 10^(-150), sqrt(2) + 10^(-150) }", true)]
        [InlineData("2 / sqrt(2)", "{ sqrt(2) }", true)]
        public void Issue2913_ANumberNearAMemberIsNotThereforeOne(string element, string set, bool member)
        {
            var finite = Assert.IsType<Entity.Set.FiniteSet>(set.ToEntity());
            Assert.True(finite.TryContains(element.ToEntity(), out var contains), $"{element} in {set} undecided");
            Assert.Equal(member, contains);
        }

        [Theory]
        [InlineData("{ sqrt(2) - 10^(-150), sqrt(2) + 10^(-150) }", 2)]
        [InlineData("{ sqrt(2) + 10^(-150), sqrt(2) - 10^(-150), sqrt(2) }", 3)]
        [InlineData("{ sqrt(2), 2 / sqrt(2) }", 1)]
        [InlineData("{ sqrt(2) - 10^(-150) } \\ { sqrt(2) + 10^(-150) }", 1)]
        public void Issue2913_NumbersThatEvaluateAlikeAreTwoMembers(string set, int count)
            => Assert.Equal(count, Assert.IsType<Entity.Set.FiniteSet>(set.ToEntity().Simplify()).Count);

        // https://github.com/asc-community/AngouriMath/issues/2913
        // Three or four roots in a cluster. In Ferrari's formula the resolvent's P and Q, and with four roots
        // alpha, beta and gamma, cancel past the working digits, and the cube root of the resolvent was divided by
        // where it evaluated to 0. A root nearer a rational root than the working digits was rounded onto it. Two
        // roots whose enclosures at the working digits overlapped were one where their difference simplified to 0.
        [Theory]
        // (x - sqrt(2))^3 - 10^(-80) (x - sqrt(2)), times x - 1
        [InlineData("x^4 + (-3*sqrt(2) - 1)*x^3 + (-10^(-80) + 3*sqrt(2) + 6)*x^2 + (10^(-80)*(1 + sqrt(2)) - 6 - 2*sqrt(2))*x - sqrt(2)*10^(-80) + 2*sqrt(2) = 0",
            "1; sqrt(2); sqrt(2) - 10^(-40); sqrt(2) + 10^(-40)")]
        // ((x - sqrt(2))^2 + 10^(-80)) (x - sqrt(2)) (x - sqrt(3))
        [InlineData("x^4 + (-3*sqrt(2) - sqrt(3))*x^3 + (10^(-80) + 6 + 3*sqrt(6))*x^2 + (10^(-80)*(-sqrt(3) - sqrt(2)) - 6*sqrt(3) - 2*sqrt(2))*x + sqrt(6)*10^(-80) + 2*sqrt(6) = 0",
            "sqrt(3); sqrt(2); sqrt(2) - 10^(-40) * i; sqrt(2) + 10^(-40) * i")]
        // (x - a) (x - a - h) (x - a - 3 h) (x - a - 7 h), a = sqrt(2) and a = 1, h = 10^(-40)
        [InlineData("x^4 + (-11*10^(-40) - 4*sqrt(2))*x^3 + (31*10^(-80) + 33*sqrt(2)*10^(-40) + 12)*x^2 + (-21*10^(-120) - 62*sqrt(2)*10^(-80) - 66*10^(-40) - 8*sqrt(2))*x + 21*sqrt(2)*10^(-120) + 62*10^(-80) + 22*sqrt(2)*10^(-40) + 4 = 0",
            "sqrt(2); sqrt(2) + 10^(-40); sqrt(2) + 3*10^(-40); sqrt(2) + 7*10^(-40)")]
        [InlineData("x^4 + (-11*10^(-40) - 4)*x^3 + (31*10^(-80) + 33*10^(-40) + 6)*x^2 + (-21*10^(-120) - 62*10^(-80) - 33*10^(-40) - 4)*x + 21*10^(-120) + 31*10^(-80) + 11*10^(-40) + 1 = 0",
            "1; 1 + 10^(-40); 1 + 3*10^(-40); 1 + 7*10^(-40)")]
        // (x - 1/3)^3 - 10^(-120) (x - 1/3)
        [InlineData("x^3 - x^2 + (1/3 - 10^(-120))*x + 10^(-120)/3 - 1/27 = 0", "1/3; 1/3 - 10^(-60); 1/3 + 10^(-60)")]
        [InlineData("(x - 1/3)*(x - 1/3 - 10^(-150)*i)*(x - 1/3 + 10^(-150)*i) = 0", "1/3; 1/3 - 10^(-150)*i; 1/3 + 10^(-150)*i")]
        [InlineData("x - 1 - 10^(-150)*i = 0", "1 + 10^(-150)*i")]
        // Four roots in a cluster with beta 0, so biquadratic once depressed: a = sqrt(2)/2, roots a -+ h, a -+ 3 h,
        // h = 10^(-100)
        [InlineData("x^4 - 2*sqrt(2)*x^3 + (3 - 10*10^(-200))*x^2 + (10*sqrt(2)*10^(-200) - sqrt(2))*x + 9*10^(-400) - 5*10^(-200) + 1/4 = 0",
            "sqrt(2)/2 - 3*10^(-100); sqrt(2)/2 - 10^(-100); sqrt(2)/2 + 10^(-100); sqrt(2)/2 + 3*10^(-100)")]
        // Beta alone small, for a double root beside a pair: (x - sqrt(2)/2)^2 ((x - sqrt(3))^2 - 10^(-80)), the
        // double root answered once
        [InlineData("x^4 + (-2*sqrt(3) - sqrt(2))*x^3 + (-10^(-80) + 7/2 + 2*sqrt(6))*x^2 + (sqrt(2)*10^(-80) - 3*sqrt(2) - sqrt(3))*x + 3/2 - 10^(-80)/2 = 0",
            "sqrt(2)/2; sqrt(3) - 10^(-40); sqrt(3) + 10^(-40)")]
        public void Issue2913_RootsOfAClusterOfThreeOrFourAreEachAnswered(string equation, string listed)
            => AssertAnsweredOnce(equation, listed);

        [Theory]
        [InlineData("x^4 + (-3*sqrt(2) - 1)*x^3 + (-10^(-80) + 3*sqrt(2) + 6)*x^2 + (10^(-80)*(1 + sqrt(2)) - 6 - 2*sqrt(2))*x - sqrt(2)*10^(-80) + 2*sqrt(2) = 0",
            "1; sqrt(2); sqrt(2) - 10^(-40); sqrt(2) + 10^(-40)")]
        [InlineData("x^4 + (-3*sqrt(2) - sqrt(3))*x^3 + (10^(-80) + 6 + 3*sqrt(6))*x^2 + (10^(-80)*(-sqrt(3) - sqrt(2)) - 6*sqrt(3) - 2*sqrt(2))*x + sqrt(6)*10^(-80) + 2*sqrt(6) = 0",
            "sqrt(3); sqrt(2)")]
        [InlineData("x^4 + (-11*10^(-40) - 4*sqrt(2))*x^3 + (31*10^(-80) + 33*sqrt(2)*10^(-40) + 12)*x^2 + (-21*10^(-120) - 62*sqrt(2)*10^(-80) - 66*10^(-40) - 8*sqrt(2))*x + 21*sqrt(2)*10^(-120) + 62*10^(-80) + 22*sqrt(2)*10^(-40) + 4 = 0",
            "sqrt(2); sqrt(2) + 10^(-40); sqrt(2) + 3*10^(-40); sqrt(2) + 7*10^(-40)")]
        public void Issue2913_OverTheRealsTheRootsOfAClusterAreEachAnswered(string equation, string listed)
        {
            using var _ = MathS.Settings.Codomain.Set(AngouriMath.Core.Domain.Real);
            AssertAnsweredOnce(equation, listed);
        }

        // https://github.com/asc-community/AngouriMath/issues/2979
        // A discriminant that evaluates to 0 is read again expanded, and (pi - 3)^200, near 10^(-170), expands into
        // a polynomial in pi with coefficients near 10^100, which evaluates to rounding. The roots were written with
        // that, were no roots at the working digits, and were dropped: { } in either codomain.
        [Theory]
        [InlineData("sqrt(x^2 + 2) = sqrt(2 sqrt(2) x + (pi - 3)^200)", "sqrt(2) - (pi - 3)^100; sqrt(2) + (pi - 3)^100")]
        [InlineData("sqrt(x^2 + 2) = sqrt(2 sqrt(2) x + ((pi - 3)^10)^20)", "sqrt(2) - (pi - 3)^100; sqrt(2) + (pi - 3)^100")]
        [InlineData("x^2 - 2 sqrt(2) x + 2 - (pi - 3)^200 = 0", "sqrt(2) - (pi - 3)^100; sqrt(2) + (pi - 3)^100")]
        [InlineData("x^2 + 2 = 2 sqrt(2) x + (pi - 3)^200", "sqrt(2) - (pi - 3)^100; sqrt(2) + (pi - 3)^100")]
        // Read past the cancellation the discriminant is 4 (pi - 3)^100 only with the power kept whole
        [InlineData("(x - sqrt(2))^2 = (pi - 3)^100", "sqrt(2) - (pi - 3)^50; sqrt(2) + (pi - 3)^50")]
        [InlineData("(x - 1)^2 = (pi - 3)^100", "1 - (pi - 3)^50; 1 + (pi - 3)^50")]
        public void Issue2979_RootsCloserThanTheWorkingDigitsWithATranscendentalTermAreAnswered(string equation, string listed)
        {
            AssertAnsweredOnce(equation, listed);
            using var _ = MathS.Settings.Codomain.Set(AngouriMath.Core.Domain.Real);
            AssertAnsweredOnce(equation, listed);
        }

        // https://github.com/asc-community/AngouriMath/issues/2913
        // A close pair beside other roots. The argument of the square root in Cardano's formula, and in Ferrari's
        // resolvent, is the discriminant times a number, small where two roots are close; it evaluated with the wrong
        // sign, which picked other cube roots, so one root came out twice and one of the pair not at all. Through
        // SolveEquation each is read too, where the solver caps expansion at a few dozen terms.
        [Theory]
        [InlineData("x^3 - (2*pi + 5)*x^2 + (pi^2 + 2*pi*5 - sqrt(2) * (pi - 3)^150)*x - 5*(pi^2 - sqrt(2) * (pi - 3)^150) = 0",
            "5; pi - 2^(1/4) * (pi - 3)^75; pi + 2^(1/4) * (pi - 3)^75")]
        [InlineData("x^4 - (2*sqrt(2) + 8)*x^3 + (2 - (pi - 3)^200 + 16*sqrt(2) + 7)*x^2 - (14*sqrt(2) + (2 - (pi - 3)^200)*8)*x + 7*(2 - (pi - 3)^200) = 0",
            "1; 7; sqrt(2) - (pi - 3)^100; sqrt(2) + (pi - 3)^100")]
        public void Issue2913_AClosePairBesideAnotherRootIsAnsweredWhole(string equation, string listed)
        {
            AssertAnsweredOnce(equation, listed);
            var solved = Assert.IsType<Entity.Set.FiniteSet>(MathS.SolveEquation(equation.ToEntity(), "x"));
            var expected = listed.Split(';').Select(root => root.ToEntity()).ToList();
            Assert.Equal(expected.Count, solved.Count);
            foreach (var root in expected)
                Assert.True(solved.Count(answered => AngouriMath.Numerics.PreciseEvaluation.Of(answered - root, 1000) is { } difference
                    && difference.Re.Magnitude.CompareTo(PeterO.Numbers.EDecimal.FromString("1E-600")) <= 0
                    && difference.Im.Magnitude.CompareTo(PeterO.Numbers.EDecimal.FromString("1E-600")) <= 0) == 1,
                    $"{root} is not answered once in {solved}");
            using var _ = MathS.Settings.Codomain.Set(AngouriMath.Core.Domain.Real);
            AssertAnsweredOnce(equation, listed);
        }

        // https://github.com/asc-community/AngouriMath/issues/2956
        // Over the reals log(b, x) = 2 was { b ^ 2 } for every b, where at b = -1 that is 1 and log(-1, 1) is 0, and at
        // b = 1 and b = 0 there is no logarithm to the base. A base below 0 has a real logarithm of 1 and of itself,
        // log(-1, 1) = 0 and log(-2, -2) = 1, so those roots stay. Each member is substituted at numbers for b: where
        // it is kept it is real and solves the equation, and where b admits no root no member is kept.
        [Theory]
        [InlineData("log(b, x) = 2", "2; 1/2; 3", "-1; 1; 0; -2")]
        [InlineData("log(b, x) = -1", "2; 1/2", "-1; 1; -2")]
        [InlineData("log(b, x) = 0", "2; 1/2; -1; -2", "1; 0")]
        [InlineData("log(b, x) = 1", "2; 1/2; -1; -2", "1; 0")]
        [InlineData("log(b, x + 1) = 2", "2; 1/2", "-1; 1; 0; -2")]
        [InlineData("log(b, 2 x) = 2", "2; 1/2", "-1; 1; 0; -2")]
        [InlineData("log(b, x) ^ 2 = 4", "2; 1/2", "-1; 1; 0; -2")]
        [InlineData("log(b, x) + log(b, x) ^ 2 = 2", "2; 1/2; -1; -2", "1; 0")]
        [InlineData("log(b, x) = log(b, 3)", "2; 1/2; -1; -2", "")]
        [InlineData("log(sqrt(b), x) = 2", "4; 1/4; -4", "1; 0")]
        [InlineData("log(-1, x) = b", "0; 1", "2; -1")]
        [InlineData("log(x, b) = 2", "4; 1/4", "-4; 1; 0")]
        [InlineData("log(x, b) = 1", "4; -4", "1; 0")]
        [InlineData("log(x, 4) = b", "2; -2; 1/2; 1", "")]
        [InlineData("log(-1, x) + log(-1, x) ^ 2 = 2", "0", "")]
        public void Issue2956_OverTheRealsALogarithmIsInvertedWhereItsBaseHasOne(string equation, string bases, string noBases)
        {
            using var _ = MathS.Settings.Codomain.Set(AngouriMath.Core.Domain.Real);
            var eq = Assert.IsType<Entity.Equalsf>(equation.ToEntity());
            var solved = Assert.IsType<Entity.Set.FiniteSet>(eq.Solve("x"));
            System.Collections.Generic.List<Entity> Kept(string at)
                => solved.Select(member => member.Substitute("b", at).Evaled)
                    .Where(value => value is Entity.Number.Complex number && !number.RealPart.IsNaN).ToList();
            foreach (var at in bases.Split("; "))
            {
                var kept = Kept(at);
                Assert.NotEmpty(kept);
                foreach (var root in kept)
                {
                    Assert.True(((Entity.Number.Complex)root).ImaginaryPart.IsZero, $"{equation} at b = {at}: {root} is not real");
                    var residual = (eq.Left - eq.Right).Substitute("b", at).Substitute("x", root).Evaled;
                    var number = Assert.IsAssignableFrom<Entity.Number.Real>(residual);
                    Assert.True(number.EDecimal.Abs().CompareTo(PeterO.Numbers.EDecimal.FromString("1E-20")) < 0, $"{equation} at b = {at}, x = {root}: {residual}");
                }
            }
            foreach (var at in noBases.Split("; ", System.StringSplitOptions.RemoveEmptyEntries))
                Assert.True(Kept(at).Count == 0, $"{equation} at b = {at} kept {string.Join(", ", Kept(at))}");
        }

        // https://github.com/asc-community/AngouriMath/issues/2956
        // What #2958 left. Over the reals ln(x) / ln(b) = 2 was { e ^ (2 ln(b)) }, 4 at b = -2, where ln(4) / ln(-2) is
        // not 2, and log(sqrt(b), x) = 1 was { sqrt(b) }, 2i at b = -4: a root is kept only where the imaginary part of
        // its logarithm is 0 or pi. b ^ x = 4 was { log(b, 4) }, not real at b = -2, and (-2) ^ x = 4 was { }: a real
        // exponent of a base that is not positive is log(|b|, |4|), where its power is 4, so 2 at b = -2 and 2/3 at
        // b = -8, (-8) ^ (2/3) being 4. Over the complex numbers log(b, x) = 2 was { b ^ 2 } at b = 1 and b = 0, where
        // there is no logarithm. Each answer is substituted at numbers for b, and what is kept is compared with the
        // roots, each of which was checked by substituting it into the equation. Simplified first: Im(1 / (1 / ln(-2)))
        // evaluates a digit away from pi, and the equality is then left undecided.
        [Theory]
        [InlineData(true, "ln(x) / ln(b) = 2", "-2: ; 2: 4; 1/2: 1/4; 1: ; -1: ")]
        [InlineData(true, "ln(x) / ln(b) = 1", "-1: -1; -2: -2; 3: 3; 1: ")]
        [InlineData(true, "ln(x) = -ln(b)", "-2: ; 2: 1/2; 1/2: 2")]
        [InlineData(true, "log(sqrt(b), x) = 1", "-4: ; 4: 2; 1: ")]
        [InlineData(true, "log(sqrt(b), x) = -1", "-4: ; 4: 1/2")]
        [InlineData(true, "log(sqrt(b), x) = 2", "-4: -4; 4: 4")]
        [InlineData(true, "b ^ x = 4", "-2: 2; 2: 2; -8: 2/3; 1/2: -2; -3: ; 0: ; 1: ; 4: 1")]
        [InlineData(true, "b ^ x = -8", "-2: 3; 2: ; -8: 1; -1/2: -3")]
        [InlineData(true, "b ^ x = 1", "-1: 0; -2: 0; 2: 0")]
        [InlineData(true, "b ^ (2 x) = 4", "-2: 1; 2: 1; -8: 1/3")]
        [InlineData(true, "(2 b) ^ x = 4", "-1: 2; 1: 2; 2: 1; -4: 2/3")]
        [InlineData(true, "b ^ x = -1", "2: ; -1: 1; -2: ")]
        [InlineData(false, "log(b, x) = 2", "1: ; 0: ; 2: 4; -2: ; 2i: -4")]
        [InlineData(false, "log(b, x + 1) = 2", "1: ; 0: ; 2: 3")]
        [InlineData(false, "log(x, b) = 2", "1: ; 0: ; 4: 2")]
        [InlineData(false, "log(-b, x) = 2", "-1: ; 0: ; -2: 4")]
        public void Issue2956_AnInvertedLogarithmOrPowerKeepsOnlyRootsOfItsBase(bool overTheReals, string equation, string rootsAtBases)
        {
            using var _ = MathS.Settings.Codomain.Set(overTheReals ? AngouriMath.Core.Domain.Real : AngouriMath.Core.Domain.Complex);
            var eq = Assert.IsType<Entity.Equalsf>(equation.ToEntity());
            var solved = Assert.IsType<Entity.Set.FiniteSet>(eq.Solve("x"));
            foreach (var pair in rootsAtBases.Split("; "))
            {
                var at = pair.Split(":")[0].Trim();
                var expected = pair.Split(":")[1].Split(",", System.StringSplitOptions.RemoveEmptyEntries | System.StringSplitOptions.TrimEntries)
                    .Select(root => (Entity.Number.Complex)root.ToEntity().Evaled).ToList();
                var kept = solved.Select(member => member.Substitute("b", at).Simplify().Evaled)
                    .OfType<Entity.Number.Complex>().Where(number => !number.RealPart.IsNaN).ToList();
                bool Near(Entity.Number.Complex a, Entity.Number.Complex b)
                    => ((Entity.Number.Real)Entity.Number.Abs(a - b)).EDecimal.CompareTo(PeterO.Numbers.EDecimal.FromString("1E-30")) < 0;
                Assert.True(kept.All(value => expected.Any(root => Near(value, root))) && expected.All(root => kept.Any(value => Near(value, root))),
                    $"{equation} at b = {at}: kept {string.Join(", ", kept)}, expected {string.Join(", ", expected)}, from {solved}");
            }
        }

        // https://github.com/asc-community/AngouriMath/issues/2956
        // With the base written in: (-2) ^ x = 4 over the reals was { }, where (-2) ^ 2 is 4, and (-8) ^ x = 4 lacked 2/3
        // in either codomain, (-8) ^ (2/3) being the real root, 4. (-3) ^ x = 4 has no real root: log(3, 4) is the one
        // real exponent with a power of modulus 4, and (-3) ^ log(3, 4) is not real.
        [Theory]
        [InlineData(true, "(-2) ^ x = 4", "2", "")]
        [InlineData(true, "(-8) ^ x = 4", "2/3", "")]
        [InlineData(true, "(-8) ^ x = -2", "1/3", "")]
        [InlineData(true, "(-1/2) ^ x = -8", "-3", "")]
        [InlineData(true, "(-3) ^ x = 4", "", "log(3, 4)")]
        [InlineData(false, "(-8) ^ x = 4", "2/3", "")]
        [InlineData(false, "(-2) ^ x = 4", "2", "")]
        public void Issue2956_ANegativeBaseWrittenInHasItsRealExponent(bool overTheReals, string equation, string root, string notARoot)
        {
            using var _ = MathS.Settings.Codomain.Set(overTheReals ? AngouriMath.Core.Domain.Real : AngouriMath.Core.Domain.Complex);
            var solved = Assert.IsAssignableFrom<Entity.Set>(equation.ToEntity().Solve("x"));
            if (root != "")
            {
                Assert.True(solved.TryContains(root.ToEntity(), out var contains) && contains, $"{equation}: {root} not in {solved}");
                Assert.Equal(equation.Split(" = ")[1].ToEntity().Evaled, equation.Split(" = ")[0].ToEntity().Substitute("x", root.ToEntity()).Evaled);
            }
            if (overTheReals)
                Assert.Equal(root == "" ? 0 : 1, Assert.IsType<Entity.Set.FiniteSet>(solved).Count);
            if (notARoot != "")
                Assert.False(solved.TryContains(notARoot.ToEntity(), out var contains) && contains, $"{equation}: {notARoot} in {solved}");
        }

        // https://github.com/asc-community/AngouriMath/issues/2960
        // log(x, a) = c has the root e ^ (ln(a) / c), the principal power, and log(a, x) = c the root e ^ (c ln(a)). Both
        // were written a ^ p, which the evaluator takes as the real root where a is negative and p a rational with an
        // odd denominator below ten: log(x, -8) = 3 was { }, its root 1 + sqrt(3) i checked as -2 and dropped, and
        // log(x, a) = 3 was { a ^ (1/3) }, -2 at a = -8, where log(-2, -8) is not 3. Each answer is substituted at the
        // numbers given, and what is kept is compared with the roots, each checked by substituting it into the equation.
        [Theory]
        [InlineData("log(x, -8) = 3", "", "1 + sqrt(3) * i")]
        [InlineData("log(x, a) = 3", "a = -8", "1 + sqrt(3) * i")]
        [InlineData("log(x, a) = c", "a = -8; c = 3", "1 + sqrt(3) * i")]
        [InlineData("log(x, -8) = 3/2", "", "-2 + 2 * sqrt(3) * i")]
        [InlineData("log(x, a) = 3/2", "a = -8", "-2 + 2 * sqrt(3) * i")]
        [InlineData("log(x, -1) = -3", "", "1/2 - sqrt(3) / 2 * i")]
        [InlineData("log(-8, x) = 1/3", "", "1 + sqrt(3) * i")]
        [InlineData("log(a, x) = 1/3", "a = -8", "1 + sqrt(3) * i")]
        [InlineData("log(a, x + 1) = 2/3", "a = -8", "-3 + 2 * sqrt(3) * i")]
        [InlineData("log(x, a) = 3", "a = 8", "2")]
        [InlineData("log(a, x) = 1/3", "a = 8", "2")]
        public void Issue2960_ALogarithmToANegativeBaseIsInvertedToThePrincipalPower(string equation, string at, string root)
        {
            var eq = Assert.IsType<Entity.Equalsf>(equation.ToEntity());
            var solved = Assert.IsType<Entity.Set.FiniteSet>(eq.Solve("x"));
            Entity Specialize(Entity expression)
            {
                foreach (var assignment in at.Split("; ", System.StringSplitOptions.RemoveEmptyEntries))
                    expression = expression.Substitute(assignment.Split(" = ")[0], assignment.Split(" = ")[1].ToEntity());
                return expression;
            }
            var expected = (Entity.Number.Complex)root.ToEntity().Evaled;
            var specialized = (Entity.Equalsf)Specialize(eq);
            Assert.Equal(((Entity.Number.Complex)specialized.Right.Evaled).Stringize(),
                ((Entity.Number.Complex)specialized.Left.Substitute("x", expected).Evaled).Stringize());
            var kept = solved.Select(member => Specialize(member).Simplify().Evaled)
                .OfType<Entity.Number.Complex>().Where(number => !number.RealPart.IsNaN).ToList();
            var single = Assert.Single(kept);
            Assert.True(((Entity.Number.Real)Entity.Number.Abs(single - expected)).EDecimal.CompareTo(PeterO.Numbers.EDecimal.FromString("1E-30")) < 0,
                $"{equation} at {at}: kept {single}, expected {expected}, from {solved}");
        }

        // https://github.com/asc-community/AngouriMath/issues/2962
        // b ^ x = c has, beyond the principal family, the exponents the evaluator takes as the real root of a negative
        // base: (-8) ^ (2/3) is 4. With the base written in #2956 added it; with a name for the base or the value it
        // was missing, so b ^ x = 4 lacked 2/3 at b = -8. It is log(-b, |c|) where b is negative and its power is c,
        // and no root is added elsewhere: at b = -1, where log(1, |c|) has no value, and at b = 2 the finite part is
        // empty. Each finite member is substituted and checked by substituting it into the equation.
        [Theory]
        [InlineData("b ^ x = 4", "-8", "4", "2/3")]
        [InlineData("b ^ x = -2", "-8", "-2", "1/3")]
        [InlineData("b ^ x = 1/4", "-8", "1/4", "-2/3")]
        [InlineData("b ^ (2 x) = 4", "-8", "4", "1/3")]
        [InlineData("b ^ x = c", "-8", "4", "2/3")]
        [InlineData("(-8) ^ x = c", "-8", "16", "4/3")]
        [InlineData("b ^ x = c", "-8", "3", "")]
        [InlineData("b ^ x = 4", "2", "4", "")]
        [InlineData("b ^ x = 2", "-1", "2", "")]
        [InlineData("b ^ x = 2", "i", "2", "")]
        public void Issue2962_ANamedBaseHasTheRealRootsExponent(string equation, string b, string c, string root)
        {
            var solved = equation.ToEntity().Solve("x");
            var finite = new System.Collections.Generic.List<Entity>();
            void Collect(Entity set)
            {
                if (set is Entity.Set.Unionf union) { Collect(union.Left); Collect(union.Right); }
                else if (set is Entity.Set.FiniteSet members) finite.AddRange(members);
            }
            Collect(solved);
            Entity Specialize(Entity expression) => expression.Substitute("b", b.ToEntity()).Substitute("c", c.ToEntity());
            var kept = finite.Select(member => Specialize(member).Simplify().Evaled)
                .OfType<Entity.Number.Complex>().Where(number => !number.RealPart.IsNaN).ToList();
            if (root == "")
            {
                Assert.True(kept.Count == 0, $"{equation} at b = {b}, c = {c}: kept {string.Join(", ", kept)}, from {solved}");
                return;
            }
            var eq = (Entity.Equalsf)Specialize(equation.ToEntity());
            Assert.Equal(eq.Right.Evaled, eq.Left.Substitute("x", root.ToEntity()).Evaled);
            Assert.Equal(root.ToEntity().Evaled, Assert.Single(kept));
        }

        // https://github.com/asc-community/AngouriMath/issues/2956
        // What #2958 and #2959 left: a member that is undefined or off the real line at some values of the names.
        // ln(x) = c ln(b) was { e ^ (c ln(b)) } at b = 0, which is 0 or oo, and log(x, b) = c was { b ^ (1 / c) } at
        // c = 0, NaN. Over the reals e ^ (x ln(b)) = c was { ln(c) / ln(b) }, not real at b = -1 and c = 2, and
        // log(b, x ^ 2) = 1 was { sqrt(b), -sqrt(b) }, 2i and -2i at b = -4. Each answer is substituted at the names, and
        // what is kept is compared with the roots, each checked by substituting it into the equation.
        [Theory]
        [InlineData(true, "ln(x) = c * ln(b)", "0, 1: ; 0, -1: ; -1, 1: -1; 2, 2: 4")]
        [InlineData(false, "ln(x) = c * ln(b)", "0, 1: ; 0, -1: ; 2, 2: 4")]
        [InlineData(true, "log(b, x) = log(b, c)", "2, 0: ; 2, 3: 3; 1/2, 3: 3")]
        [InlineData(false, "log(b, x) = log(b, c)", "2, 0: ; 2, 3: 3")]
        [InlineData(true, "log(x, b) = c", "2, 0: ; 4, 2: 2; 1/4, -1: 4")]
        [InlineData(true, "log(x, b ^ 2) = c", "-2, 0: ; -2, 2: 2")]
        [InlineData(true, "e ^ (x * ln(b)) = c", "-1, 2: ; -1, -1: 1; 2, 4: 2; 0, 2: ")]
        [InlineData(true, "log(b, x ^ 2) = c", "-4, 1: ; 2, 2: 2, -2; -1, 0: 1, -1")]
        public void Issue2956_AnInvertedMemberIsKeptWhereItIsDefinedAndReal(bool overTheReals, string equation, string rootsAt)
        {
            using var _ = MathS.Settings.Codomain.Set(overTheReals ? AngouriMath.Core.Domain.Real : AngouriMath.Core.Domain.Complex);
            var solved = Assert.IsType<Entity.Set.FiniteSet>(equation.ToEntity().Solve("x"));
            foreach (var point in rootsAt.Split("; "))
            {
                var names = point.Split(":")[0].Split(",", System.StringSplitOptions.TrimEntries);
                Entity At(Entity expression) => expression.Substitute("b", names[0].ToEntity()).Substitute("c", names[1].ToEntity());
                var expected = point.Split(":")[1].Split(",", System.StringSplitOptions.RemoveEmptyEntries | System.StringSplitOptions.TrimEntries)
                    .Select(root => (Entity.Number.Complex)root.ToEntity().Evaled).ToList();
                bool Near(Entity.Number.Complex a, Entity.Number.Complex b)
                    => ((Entity.Number.Real)Entity.Number.Abs(a - b)).EDecimal.CompareTo(PeterO.Numbers.EDecimal.FromString("1E-30")) < 0;
                var eq = (Entity.Equalsf)At(equation.ToEntity());
                foreach (var root in expected)
                    Assert.True(Near((Entity.Number.Complex)eq.Right.Evaled, (Entity.Number.Complex)eq.Left.Substitute("x", root).Evaled), $"{root} is no root of {eq}");
                var kept = solved.Select(member => At(member).Simplify().Evaled)
                    .OfType<Entity.Number.Complex>().Where(number => !number.RealPart.IsNaN).ToList();
                Assert.True(kept.All(value => expected.Any(root => Near(value, root))) && expected.All(root => kept.Any(value => Near(value, root))),
                    $"{equation} at b, c = {point.Split(":")[0]}: kept {string.Join(", ", kept)}, expected {string.Join(", ", expected)}, from {solved}");
            }
        }

        // https://github.com/asc-community/AngouriMath/issues/2956
        // What #3035 left. Over the reals the linear and polynomial solvers answered x ln(b) = c with { c / ln(b) }, which
        // is not real at b = -1 and c = 2, e ^ (x sqrt(b)) = c with { ln(c) / sqrt(b) } and x ^ 2 = b ^ c with
        // { sqrt(b ^ c), -sqrt(b ^ c) }, 2i and -2i at b = -4 and c = 1. And a / x = v was a / v in both codomains, 1/0 at
        // v = 0, where there is no root: 1/x = c was { 1 / c }, and b ^ (1/x) = c had 1 / log(b, c) at c = 1. At each point
        // a member is either ruled out by its own condition or a root, and every root is a member.
        [Theory]
        [InlineData(true, "x ^ 2 = b ^ c", "-4, 1: ; 4, 1: 2, -2; -8, 1/3: ; -8, 2/3: 2, -2; 2, 0: 1, -1")]
        [InlineData(true, "x * ln(b) = c", "-1, 2: ; -1, 0: 0; e, 3: 3; 1, 2: ")]
        [InlineData(true, "e ^ (x * sqrt(b)) = c", "-4, 2: ; -4, 1: 0; 4, 1: 0")]
        [InlineData(true, "1 / x = c", "0, 0: ; 0, 2: 1/2")]
        [InlineData(false, "1 / x = c", "0, 0: ; 0, 2: 1/2")]
        [InlineData(true, "b / x = c", "2, 0: ; 0, 1: ; 2, 4: 1/2")]
        [InlineData(false, "b / x = c", "2, 0: ; 0, 1: ; 2, 4: 1/2")]
        [InlineData(false, "1 / (x + 1) = c", "0, 0: ; 0, 1: 0")]
        [InlineData(false, "(x + b) / x = c", "0, 2: ; 2, 1: ; 2, 3: 1")]
        [InlineData(true, "b ^ (1 / x) = c", "2, 1: ; 2, 4: 1/2; 1/2, 2: -1")]
        public void Issue2956_AMemberOutsideTheInversionIsARootOrRuledOut(bool overTheReals, string equation, string rootsAt)
        {
            using var _ = MathS.Settings.Codomain.Set(overTheReals ? AngouriMath.Core.Domain.Real : AngouriMath.Core.Domain.Complex);
            var solved = Assert.IsType<Entity.Set.FiniteSet>(equation.ToEntity().Solve("x"));
            foreach (var point in rootsAt.Split("; "))
            {
                var names = point.Split(":")[0].Split(",", System.StringSplitOptions.TrimEntries);
                Entity At(Entity expression) => expression.Substitute("b", names[0].ToEntity()).Substitute("c", names[1].ToEntity());
                var expected = point.Split(":")[1].Split(",", System.StringSplitOptions.RemoveEmptyEntries | System.StringSplitOptions.TrimEntries)
                    .Select(root => (Entity.Number.Complex)root.ToEntity().Evaled).ToList();
                bool Near(Entity.Number.Complex a, Entity.Number.Complex b)
                    => ((Entity.Number.Real)Entity.Number.Abs(a - b)).EDecimal.CompareTo(PeterO.Numbers.EDecimal.FromString("1E-30")) < 0;
                var eq = (Entity.Equalsf)At(equation.ToEntity());
                foreach (var root in expected)
                    Assert.True(Near((Entity.Number.Complex)eq.Right.Evaled, (Entity.Number.Complex)eq.Left.Substitute("x", root).Evaled), $"{root} is no root of {eq}");
                var kept = new System.Collections.Generic.List<Entity.Number.Complex>();
                foreach (var member in solved)
                {
                    var (expression, condition) = member is Entity.Providedf(var written, var provided) ? (written, provided) : (member, (Entity)Entity.Boolean.True);
                    if (At(condition).Simplify().Evaled is Entity.Boolean { Value: false })
                        continue;
                    var value = At(expression).Simplify().Evaled;
                    Assert.True(value is Entity.Number.Complex { IsFinite: true } number && expected.Any(root => Near(number, root)),
                        $"{member} of {equation} at b, c = {point.Split(":")[0]} is {value}, no root; the roots are {string.Join(", ", expected)}");
                    kept.Add((Entity.Number.Complex)value);
                }
                Assert.True(expected.All(root => kept.Any(value => Near(value, root))),
                    $"{equation} at b, c = {point.Split(":")[0]}: kept {string.Join(", ", kept)}, expected {string.Join(", ", expected)}, from {solved}");
            }
        }

        // L f(x) with an infinite L is infinite or has no value, 0 ln(0), and is never a number. Dividing by L asked f(x) = 0:
        // ln(x) ln(0) = 2 was { 1 }, sin(x) ln(0) = 2 the family pi n, and sec(x) = ln(0) the poles of the secant.
        // https://github.com/asc-community/AngouriMath/issues/2956
        [Theory]
        [InlineData("ln(x) * ln(0) = 2")]
        [InlineData("ln(x - 3) * ln(0) = 2")]
        [InlineData("log(2, x) * (ln(0) + 1) = 2")]
        [InlineData("sqrt(x) * ln(0) = 2")]
        [InlineData("sin(x) * ln(0) = 2")]
        [InlineData("tan(x) * ln(0) = 2")]
        [InlineData("arccos(x) * ln(0) = 2")]
        [InlineData("floor(x) * ln(0) = 2")]
        [InlineData("erf(x) * ln(0) = 2")]
        [InlineData("x * ln(0) = 2")]
        [InlineData("x ^ 2 * ln(0) = y")]
        [InlineData("x * (+oo) = 2")]
        [InlineData("x * (-oo) = 2")]
        [InlineData("ln(x) * artanh(-1) = 2")]
        [InlineData("ln(x) * ln(sin(pi)) = 2")]
        [InlineData("ln(x) * ln(sqrt(6) - sqrt(2) * sqrt(3)) = 2")]
        [InlineData("ln(x) * integral(1 / t, t, 1, +oo) = 2")]
        [InlineData("ln(x) * ln(0) + ln(x) = 2")]
        [InlineData("(ln(x) * ln(0)) ^ 2 = 4")]
        [InlineData("sqrt(ln(x) * ln(0)) = 2")]
        [InlineData("ln(ln(x) * ln(0)) = 2")]
        [InlineData("e ^ (ln(x) * ln(0)) = 2")]
        [InlineData("sec(x) = ln(0)")]
        [InlineData("csc(x) = ln(0)")]
        public void Issue2956_AnInfiniteCoefficientLeavesNoRoot(string equation)
        {
            foreach (var codomain in new[] { AngouriMath.Core.Domain.Complex, AngouriMath.Core.Domain.Real })
            {
                using var _ = MathS.Settings.Codomain.Set(codomain);
                Assert.Empty(Assert.IsType<Entity.Set.FiniteSet>(equation.ToEntity().Solve("x")));
            }
        }

        // An inequality takes the roots of its equation: x ln(0) >= 2 was (-oo; 0], and 0 ln(0) has no value.
        [Theory]
        [InlineData("x * ln(0) >= 2")]
        [InlineData("x * ln(0) <= 2")]
        public void Issue2956_AnInequalityWithAnInfiniteCoefficientIsWithoutZero(string inequality)
        {
            Assert.True(inequality.ToEntity().Solve("x").TryContains(0, out var contains));
            Assert.False(contains);
        }

        // A coefficient that is finite has its root, however near ln(0) it is written.
        [Theory]
        [InlineData("x * ln(10 ^ (-300)) = 2", "2 / ln(10 ^ (-300))")]
        [InlineData("ln(x) * ln(1/2) = 2", "e ^ (2 / ln(1/2))")]
        public void Issue2956_AFiniteCoefficientKeepsItsRoot(string equation, string root)
        {
            var solved = Assert.Single(Assert.IsType<Entity.Set.FiniteSet>(equation.ToEntity().Solve("x")));
            var distance = Assert.IsAssignableFrom<Entity.Number.Real>(MathS.Abs(solved - root.ToEntity()).Evaled);
            Assert.True(distance.EDecimal.CompareTo(PeterO.Numbers.EDecimal.FromString("1E-60")) < 0, solved.Stringize());
        }

        // ln(1 - erf(250)) is near -62506 and evaluates to -oo, so these have a root, and are left unsolved: the first was
        // { 1 }. The rounding is downcasting's, which v3 removes, and the check with it:
        // https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
        [Theory]
        [InlineData("ln(x) * ln(1 - erf(250)) = 2")]
        [InlineData("x * ln(1 - erf(250)) = 2")]
        [InlineData("(x - 1) * ln(1 - erf(250)) = 0")]
        public void Issue2956_ACoefficientInfiniteOnlyByRoundingIsNotReadAsInfinite(string equation)
            => Assert.IsType<Entity.Set.ConditionalSet>(equation.ToEntity().Solve("x"));

        // The members of the answer that are there where the names have the values given, as "a = 2, b = -3/7": each evaluates,
        // and each is a root of the equation with those values in it.
        private static System.Collections.Generic.List<Entity.Number.Complex> MembersThatAreRootsAt(string equation, string names)
        {
            var values = names.Split(',').Select(pair => pair.Split('=')).ToDictionary(pair => pair[0].Trim(), pair => pair[1].ToEntity());
            Entity At(Entity expression) => values.Aggregate(expression, (current, pair) => current.Substitute(pair.Key, pair.Value));
            var given = (Entity.Equalsf)At(equation.ToEntity());
            var members = new System.Collections.Generic.List<Entity.Number.Complex>();
            var solved = Assert.IsType<Entity.Set.FiniteSet>(equation.ToEntity().Solve("x"));
            foreach (var member in solved)
            {
                var (written, condition) = member is Entity.Providedf(var expression, var predicate) ? (expression, predicate) : (member, (Entity)Entity.Boolean.True);
                if (At(condition).Simplify().Evaled is Entity.Boolean { Value: false })
                    continue;
                var value = Assert.IsAssignableFrom<Entity.Number.Complex>(At(written).Evaled);
                Assert.True(value.IsFinite, $"{member} of {equation} is {value} at {names}");
                var residual = Assert.IsAssignableFrom<Entity.Number.Complex>((given.Left - given.Right).Substitute("x", value).Evaled);
                Assert.True(((Entity.Number.Real)Entity.Number.Abs(residual)).EDecimal.CompareTo(PeterO.Numbers.EDecimal.FromString("1E-60")) < 0,
                    $"{member} of {equation} leaves {residual} at {names}");
                if (!members.Any(other => ((Entity.Number.Real)Entity.Number.Abs(other - value)).EDecimal.CompareTo(PeterO.Numbers.EDecimal.FromString("1E-60")) < 0))
                    members.Add(value);
            }
            return members;
        }

        // https://github.com/asc-community/AngouriMath/issues/3088
        // A coefficient that is 0 for every value of the names is no term: a x = a x was { 0 }, (a + b) x^2 = a x^2 + b x^2 + x - 3
        // had two members over 0, and (a x + 1)^2 = a^2 x^2 + x threw.
        [Theory]
        [InlineData("(a + b) * x ^ 2 = a * x ^ 2 + b * x ^ 2 + x - 3", "a = 2, b = -3/7", 1)]
        [InlineData("(sin(a) ^ 2 + cos(a) ^ 2 - 1) * x ^ 2 + x = 3", "a = 2", 1)]
        [InlineData("(x / a + 1) ^ 2 = x ^ 2 / a ^ 2 + x", "a = 5/3", 1)]
        [InlineData("(a * x + 1) ^ 2 = a ^ 2 * x ^ 2 + x", "a = 2", 1)]
        [InlineData("(a * x + 1) ^ 2 = a ^ 2 * x ^ 2 + x", "a = 1 + i", 1)]
        [InlineData("((a + i) * (a - i) - a ^ 2 - 1) * x ^ 2 + x = b", "a = 2, b = 3", 1)]
        [InlineData("(sqrt(2) * sqrt(3) * a - sqrt(6) * a) * x ^ 2 + x = b", "a = 2, b = 3", 1)]
        [InlineData("a * x + 1 = a * x", "a = 2", 0)]
        [InlineData("(x + a) ^ 3 = x ^ 3 + 2", "a = -5/4", 2)]
        [InlineData("a * x = b", "a = 2, b = 3", 1)]
        public void Issue3088_ACoefficientThatIsZeroAtEveryValueOfTheNamesIsNoTerm(string equation, string names, int count)
            => Assert.Equal(count, MembersThatAreRootsAt(equation, names).Count);

        // https://github.com/asc-community/AngouriMath/issues/3088
        [Theory]
        [InlineData("a * x = a * x")]
        [InlineData("(a + b) * x = a * x + b * x")]
        [InlineData("(x + a) ^ 2 = x ^ 2 + 2 * a * x + a ^ 2")]
        [InlineData("a * e ^ x = a * e ^ x")]
        public void Issue3088_AnIdentityWithANameHoldsEverywhere(string equation)
        {
            var solved = equation.ToEntity().Solve("x");
            foreach (var number in new[] { "0", "2", "-7/3", "1 - 2i" })
            {
                Assert.True(solved.TryContains(number, out var contains), $"{equation}: {solved}");
                Assert.True(contains, $"{number} is not in {solved}");
            }
        }

        // https://github.com/asc-community/AngouriMath/issues/3088
        // A factor that is 0 for every value of the names makes the product 0 wherever it has a value, and a divisor that is
        // leaves none: x (a - a) = 0 was { 0 }, and so was x / (a - a) = 0.
        [Theory]
        [InlineData("x * (a - a) = 0", "0; 1; 2 - i", "")]
        [InlineData("(x - 1) * (a - a) = 0", "0; 1; 2 - i", "")]
        [InlineData("sin(x) * (a * b - b * a) = 0", "0; 1; 2 - i", "")]
        [InlineData("(x - 1) * (2 ^ (a + 1) - 2 * 2 ^ a) = 0", "0; 1; 2 - i", "")]
        [InlineData("(a - a) / x = 0", "1; 2 - i", "0")]
        [InlineData("(a - a) * ln(x) = 0", "1; 2 - i", "0")]
        [InlineData("(a - a) * (x - 1) / (x - 2) = 0", "0; 1", "2")]
        [InlineData("x * (a - a) = 2", "", "0; 1; 2 - i")]
        [InlineData("x / (a - a) = 0", "", "0; 1; 2 - i")]
        [InlineData("x / (a - a) + x = 2", "", "0; 1; 2 - i")]
        public void Issue3088_AFactorThatIsZeroAtEveryValueOfTheNamesIsZero(string equation, string held, string left)
        {
            var solved = equation.ToEntity().Solve("x");
            foreach (var (numbers, expected) in new[] { (held, true), (left, false) })
                foreach (var number in numbers.Split(new[] { ';' }, System.StringSplitOptions.RemoveEmptyEntries))
                {
                    Assert.True(solved.TryContains(number.ToEntity(), out var contains), $"{number} in {solved} undecided");
                    Assert.True(expected == contains, $"{number} in {solved}");
                }
        }

        // https://github.com/asc-community/AngouriMath/issues/3088
        // Where x cancels and what is left is not 0 for every value of the names, no x is a root: over a + -a, each had one.
        [Theory]
        [InlineData("(a * tan(x) + b) / (tan(x) - c) = a")]
        [InlineData("(a * sin(x) + b) / (sin(x) - c) = a")]
        [InlineData("(a * cotan(b * x) + a ^ 2 - 1) / (cotan(b * x) - (1 - a)) = a")]
        public void Issue3088_AnEquationThatXCancelsFromHasNoRoot(string equation)
            => Assert.Empty(Assert.IsType<Entity.Set.FiniteSet>(equation.ToEntity().Solve("x")));

        // https://github.com/asc-community/AngouriMath/issues/3088
        // Where what is left is 0 by an identity, or by a relation between radicals, every x at which the quotient has a value is one.
        [Theory]
        [InlineData("(a * sin(x) + sin(a) ^ 2 + cos(a) ^ 2 - 1 - a * c) / (sin(x) - c) = a")]
        [InlineData("(a * sin(x) + sqrt(6) - sqrt(2) * sqrt(3) - a * c) / (sin(x) - c) = a")]
        public void Issue3088_AnEquationThatXCancelsFromToZeroIsNotSaidToHaveNoRoot(string equation)
            => Assert.False(equation.ToEntity().Solve("x").IsSetEmpty);

        // https://github.com/asc-community/AngouriMath/issues/3106
        // A root that squaring adds is dropped where the equation has a name in it, as where it has none: a (x - sqrt(x) - 6) = 0
        // was { 4, 9 }, and at 4 it is -4 a = 0. In both codomains.
        [Theory]
        [InlineData("a * (x - sqrt(x) - 6) = 0", "9", "4")]
        [InlineData("(x - sqrt(x) - 6) * (a ^ 2 + 1) = 0", "9", "4")]
        [InlineData("(ln(a ^ 2) + 7) * (x - sqrt(x) - 6) = 0", "9", "4")]
        [InlineData("(abs(a) + 1) * (x - sqrt(x) - 6) = 0", "9", "4")]
        [InlineData("(x - sqrt(x) - 6) * (x - a) = 0", "9; a", "4")]
        [InlineData("(x - sqrt(x) - 6) / (x - a) = 0", "9", "4")]
        [InlineData("(sqrt(x + 7) - x - 1) * (x - a) = 0", "2; a", "-3")]
        [InlineData("a * (sqrt(2x + 3) - x) = 0", "3", "-1")]
        [InlineData("(sqrt(x + 4) + sqrt(x) - 1) * (x - a) = 0", "a", "9/4")]
        [InlineData("sqrt(a * x + 7) - a * x = 1", "2 / a", "-3 / a")]
        [InlineData("sqrt(x + a) = x + a - 6", "9 - a", "4 - a")]
        [InlineData("sqrt(a * x + 4) - sqrt(a * x) = -1", "", "9/4 / a")]
        [InlineData("a * (ln(x) - sqrt(ln(x)) - 2) = 0", "e ^ 4", "e")]
        [InlineData("x - sqrt(x) - 2 + (a - a) * x = 0", "4", "1")]
        [InlineData("sqrt(x + 7) - x + (a - a) * x = -2", "(5 + sqrt(37)) / 2", "(5 - sqrt(37)) / 2")]
        [InlineData("x / sqrt(1 - x ^ 2) = 3 + (a - a) * x", "3 / sqrt(10)", "-3 / sqrt(10)")]
        [InlineData("sqrt(sqrt(x)) - sqrt(x) + (a - a) / x = -1", "((3 + sqrt(5)) / 2) ^ 2", "((3 - sqrt(5)) / 2) ^ 2")]
        [InlineData("(sin(a) ^ 2 + cos(a) ^ 2 - 1) * x + x - sqrt(x) = 2", "4", "1")]
        public void Issue3106_ARootOfTheSquaredEquationOnlyIsNotAnsweredBesideAName(string equation, string roots, string added)
        {
            foreach (var codomain in new[] { AngouriMath.Core.Domain.Complex, AngouriMath.Core.Domain.Real })
            {
                using var _ = MathS.Settings.Codomain.Set(codomain);
                var solved = Assert.IsType<Entity.Set.FiniteSet>(equation.ToEntity().Solve("x"));
                // Over the reals the root a is provided the radicands are not negative at it.
                foreach (var name in new Entity[] { "7/5", codomain == AngouriMath.Core.Domain.Real ? "13/4" : "-11/4" })
                {
                    var members = solved.Select(root => (Entity.Number.Complex)root.Substitute("a", name).EvalNumerical()).ToList();
                    var expected = roots.Split(new[] { ';' }, System.StringSplitOptions.RemoveEmptyEntries).ToList();
                    foreach (var root in expected)
                        Assert.Contains(members, member => IsAt(member, root));
                    Assert.DoesNotContain(members, member => IsAt(member, added));
                    Assert.Equal(expected.Count, members.Count);

                    bool IsAt(Entity.Number.Complex member, Entity value)
                        => ((Entity.Number.Real)Entity.Number.Abs(member - (Entity.Number.Complex)value.Substitute("a", name).EvalNumerical()))
                            .EDecimal.CompareTo(PeterO.Numbers.EDecimal.FromString("1E-40")) < 0;
                }
            }
        }

        // https://github.com/asc-community/AngouriMath/issues/3106
        // The families of a sine through a root squaring added, arcsin(-3/4), leave -1/2 - 1/4 - 1/4 times the name.
        [Theory]
        [InlineData("a * (sin(x) - sqrt(1 + sin(x)) + 1/4) = 0", "x")]
        [InlineData("sin(a * x) - sqrt(1 + sin(a * x)) + 1/4 = 0", "a * x")]
        public void Issue3106_AFamilyOfTheSquaredEquationOnlyIsNotAnsweredBesideAName(string equation, string argument)
        {
            var family = Assert.IsType<Entity.Set.IndexedUnionf>(equation.ToEntity().Solve("x"));
            var members = Assert.IsType<Entity.Set.FiniteSet>(family.Body);
            Assert.Equal(2, members.Count);
            foreach (var member in members)
            {
                var sine = MathS.Sin(argument.ToEntity().Substitute("x", member)).Substitute((Entity.Variable)family.Var, 1).Substitute("a", "7/5").EvalNumerical();
                Assert.True(Entity.Number.Abs(sine - "5/4".EvalNumerical()) < 1e-20, $"{member}: {sine}");
            }
        }

        // https://github.com/asc-community/AngouriMath/issues/3106
        // What is a root for a part of the values of the name is kept, whichever part: each of these is one at the value given.
        [Theory]
        [InlineData("sqrt(x) = a", "a = 3", "9")]
        [InlineData("x - sqrt(x) = a ^ 2 + a", "a = 2", "9")]
        [InlineData("x - sqrt(x) = a ^ 2 + a", "a = -3", "9")]
        [InlineData("sqrt(x + a) = x", "a = -3/16", "1/4")]
        [InlineData("sqrt(x + a) = x", "a = -3/16", "3/4")]
        [InlineData("x - sqrt(a ^ 2 * x) - 6 * a ^ 2 = 0", "a = -2", "36")]
        [InlineData("x - a * sqrt(x) - 6 * a ^ 2 = 0", "a = 2", "36")]
        [InlineData("x - a * sqrt(x) - 6 * a ^ 2 = 0", "a = -2", "16")]
        [InlineData("a * (sqrt(x) - a) = 0", "a = 3", "9")]
        [InlineData("(x - sqrt(x) - 6) * (sqrt(x) - a) = 0", "a = 5", "25")]
        public void Issue3106_ARootForAPartOfTheValuesOfANameIsKept(string equation, string name, string root)
        {
            var (of, value) = (name.Split('=')[0].Trim(), name.Split('=')[1].ToEntity());
            var solved = Assert.IsType<Entity.Set.FiniteSet>(equation.ToEntity().Solve("x"));
            Assert.Contains(solved, member => member.Substitute(of, value).Simplify() is var at
                && at.Evaled is Entity.Number.Complex number && Entity.Number.Abs((Entity.Number.Complex)(number - root.EvalNumerical())) < 1e-20);
        }

        // https://github.com/asc-community/AngouriMath/issues/3106
        // In a system the name is another unknown: x = 4 is a solution of y (x - sqrt(x) - 6) = 0 with y = 0.
        [Fact]
        public void Issue3106_ARootAtASingleValueOfAnotherUnknownIsNotLostFromASystem()
        {
            var rows = MathS.Equations("y * (x - sqrt(x) - 6)", "x + y - 4").Solve("x", "y");
            Assert.NotNull(rows);
            Assert.Contains(Enumerable.Range(0, rows!.RowCount), row => rows[row, 0].Evaled == 4 && rows[row, 1].Evaled == 0);
        }

        // https://github.com/asc-community/AngouriMath/issues/3089
        // A quartic with a name in it that is biquadratic for every value of the name, or whose resolvent's P is 0 for each:
        // every member was 0/0, at each value or at those of one sign.
        [Theory]
        [InlineData("(x + a) ^ 4 = 2", "a = 3")]
        [InlineData("(x + a) ^ 4 = 2", "a = -2/5")]
        [InlineData("(x + 1 / a) ^ 4 = b", "a = 3, b = -2")]
        [InlineData("(x + a) ^ 4 + b * (x + a) ^ 2 = 1", "a = 2, b = 3")]
        [InlineData("(x + a) ^ 4 + b * (x + a) ^ 2 = 1", "a = -1/2, b = -7/3")]
        [InlineData("x ^ 4 - 6 * a * x ^ 2 + x - 3 * a ^ 2 = 0", "a = 2")]
        [InlineData("x ^ 4 - 6 * a * x ^ 2 + x - 3 * a ^ 2 = 0", "a = -2/3")]
        [InlineData("x ^ 4 - 6 * a * x ^ 2 + x - 3 * a ^ 2 = 0", "a = 1/3 + i")]
        // tan(t) = a sin(t) in x = e^(i t).
        [InlineData("-1/2 * i * a * x ^ 4 + i * x ^ 3 - i * x + 1/2 * i * a = 0", "a = 3")]
        [InlineData("-1/2 * i * a * x ^ 4 + i * x ^ 3 - i * x + 1/2 * i * a = 0", "a = 1/4")]
        public void Issue3089_EveryMemberForAQuarticWithANameIsARoot(string equation, string names)
            => Assert.Equal(4, MembersThatAreRootsAt(equation, names).Count);

        // https://github.com/asc-community/AngouriMath/issues/3090
        // A cube shifted by what is not a polynomial in the names lost a root to 0/0, as one shifted by a polynomial did (#3017).
        [Theory]
        [InlineData("(x + 1 / a) ^ 3 = 2", "a = 3")]
        [InlineData("(x + 1 / a) ^ 3 = 2", "a = -3/4")]
        [InlineData("(x + sqrt(a)) ^ 3 = 2", "a = 3")]
        [InlineData("(x + sin(a)) ^ 3 = b", "a = 2, b = -5")]
        [InlineData("(x + a / b) ^ 3 = 1", "a = 2, b = -5")]
        public void Issue3090_EveryMemberForACubeShiftedByAFunctionOfANameIsARoot(string equation, string names)
            => Assert.Equal(3, MembersThatAreRootsAt(equation, names).Count);

        // https://github.com/asc-community/AngouriMath/issues/3091
        // A root of one factor where another has no value is no root of the product, with a name in it as without: 0 times
        // ln(0) - a evaluates to 0, and x (ln(x) - a) = 0 kept 0.
        [Theory]
        [InlineData("x * (ln(x) - a) = 0", "0", "a = 2")]
        [InlineData("x ^ 2 * (ln(x) - a) = 0", "0", "a = 2")]
        [InlineData("(x ^ 2 - 1) * (ln(x - 1) - a) = 0", "1", "a = 2")]
        [InlineData("(x - a) * (ln(x - a) - 2) = 0", "a", "a = 2")]
        [InlineData("(x - b) * (1 / (x - b) - 2) = 0", "b", "b = 3")]
        [InlineData("x / (ln(x) - a) = 0", "0", "a = 2")]
        [InlineData("x * (x - 1) / (ln(x) - a) = 0", "0", "a = 2")]
        public void Issue3091_ARootWhereAnotherFactorHasNoValueIsNotKept(string equation, string excluded, string names)
        {
            var solved = Assert.IsType<Entity.Set.FiniteSet>(equation.ToEntity().Solve("x"));
            Assert.DoesNotContain(solved, member => (member - excluded.ToEntity()).Simplify().Evaled == 0);
            foreach (var root in MembersThatAreRootsAt(equation, names))
                Assert.NotEqual(excluded.ToEntity().Substitute("a", 2).Substitute("b", 3).Evaled, root);
        }

        // https://github.com/asc-community/AngouriMath/issues/3091
        // A family loses the member where the other factor has no value, and a factor left unsolved does not keep the other's root.
        [Fact]
        public void Issue3091_AFamilyLosesTheMemberWhereAnotherFactorHasNoValue()
        {
            var solved = Assert.IsAssignableFrom<Entity.Set>("sin(x) * (ln(x) - a) = 0".ToEntity().Solve("x").Substitute("a", 2).InnerSimplified);
            Assert.True(solved.TryContains(0, out var zero) && !zero, solved.Stringize());
            Assert.True(solved.TryContains(MathS.pi, out var pi) && pi, solved.Stringize());
        }

        // https://github.com/asc-community/AngouriMath/issues/3091
        // 0^a has a value where Re(a) > 0, and x (x^a - b) = 0 has the root 0 there and only there.
        [Fact]
        public void Issue3091_ARootIsProvidedWhereThePowerOfZeroHasAValue()
        {
            var solved = Assert.IsType<Entity.Set.FiniteSet>("x / (x ^ a - b) = 0".ToEntity().Solve("x"));
            var (root, condition) = Assert.IsType<Entity.Providedf>(Assert.Single(solved));
            Assert.Equal(0, root.Evaled);
            Assert.Equal(Entity.Boolean.True, condition.Substitute("a", 2).Evaled);
            Assert.Equal(Entity.Boolean.False, condition.Substitute("a", -1).Evaled);
        }

        // https://github.com/asc-community/AngouriMath/issues/3087
        // 1 - erf(20) is 5.4 10^(-176), and evaluates to 0: x (1 - erf(20)) = 2, which has the root 2 / (1 - erf(20)), was
        // simplified to -2 = 0 and answered { }, as was an equation with that product anywhere in it.
        [Theory]
        [InlineData("x * (1 - erf(20)) = 2")]
        [InlineData("x * (1 - erf(250)) = 2")]
        [InlineData("a * x * (1 - erf(250)) = 2")]
        [InlineData("x ^ 2 * (1 - erf(20)) = 2")]
        [InlineData("x * (sqrt(1 + 10 ^ (-70)) - 1) = 2")]
        [InlineData("e ^ (x * (1 - erf(20))) = 2")]
        [InlineData("(x - 1) * (x * (1 - erf(20)) - 2) = 0")]
        public void Issue3087_AnEquationWithACoefficientRoundedToZeroIsNotSaidToHaveNoRoot(string equation)
        {
            var solved = equation.ToEntity().Solve("x");
            Assert.False(solved is Entity.Set.FiniteSet, $"{equation}: {solved}");
            Assert.False(solved.IsSetEmpty);
        }

        // https://github.com/asc-community/AngouriMath/issues/3087
        // The product is 0 where the other factor is, and only there; where the coefficient cancels as written, everywhere.
        [Fact]
        public void Issue3087_AProductWithACoefficientRoundedToZeroIsZeroWhereTheOtherFactorIs()
        {
            Assert.Equal(0, Assert.Single(Assert.IsType<Entity.Set.FiniteSet>("x * (1 - erf(250)) = 0".ToEntity().Solve("x"))));
            Assert.Equal(-1, Assert.Single(Assert.IsType<Entity.Set.FiniteSet>("(x + 1) * (1 - erf(20)) = 0".ToEntity().Solve("x"))));
            Assert.Equal(MathS.Sets.C, "x * (1 - erf(20)) = x * (1 - erf(20))".ToEntity().Solve("x"));
            Assert.Empty(Assert.IsType<Entity.Set.FiniteSet>("x * (sqrt(6) - sqrt(2) * sqrt(3)) = 2".ToEntity().Solve("x")));
        }

        // https://github.com/asc-community/AngouriMath/issues/3096
        // A member of a family is a root only where every factor has a value, whatever name stands in the family's step or
        // offset: ln(0), cot(0) and 1/0 have none, and sin(a x) ln(x) = 0 held 0. A member where they do is kept.
        [Theory]
        [InlineData("sin(a * x) * ln(x) = 0", "0", false)]
        [InlineData("sin(a * x) * ln(x) = 0", "2 * pi / ln(5)", true)]
        [InlineData("sin(a * x) * ln(x) = 0", "-pi / ln(5)", true)]
        [InlineData("sin(a * x) * ln(x) = 0", "1", true)]
        [InlineData("tan(a * x) * ln(x) = 0", "0", false)]
        [InlineData("tan(a * x) * ln(x) = 0", "-3 * pi / ln(5)", true)]
        [InlineData("(e ^ (a * x) - 1) * ln(x) = 0", "0", false)]
        [InlineData("(e ^ (a * x) - 1) * ln(x) = 0", "2 * pi * i / ln(5)", true)]
        [InlineData("sin(a * x) * (1 / x) = 0", "0", false)]
        [InlineData("sin(a * x) / x = 0", "0", false)]
        [InlineData("sin(a * x) / x = 0", "pi / ln(5)", true)]
        [InlineData("sin(a * x) * gamma(x) = 0", "0", false)]
        [InlineData("sin(a * x) * sqrt(x) = 0", "0", true)]
        [InlineData("sin(a * x) * ln(x - 1) = 0", "0", true)]
        [InlineData("sin(a * x) * ln(x - 1) = 0", "2 * pi / ln(5)", true)]
        [InlineData("sin(a * (x - 1)) * ln(x - 1) = 0", "1", false)]
        [InlineData("sin(a * (x - 1)) * ln(x - 1) = 0", "1 + 2 * pi / ln(5)", true)]
        [InlineData("sin(x + a) * ln(x + a) = 0", "-ln(5)", false)]
        [InlineData("sin(x + a) * ln(x + a) = 0", "pi - ln(5)", true)]
        // Every zero of the sine is a pole of the cotangent, and the zeros left are those of the cosine.
        [InlineData("sin(a * x) * cotan(a * x) = 0", "0", false)]
        [InlineData("sin(a * x) * cotan(a * x) = 0", "pi / ln(5)", false)]
        [InlineData("sin(a * x) * cotan(a * x) = 0", "pi / 2 / ln(5)", true)]
        [InlineData("cos(a * x) * tan(a * x) = 0", "pi / 2 / ln(5)", false)]
        [InlineData("cos(a * x) * tan(a * x) = 0", "pi / ln(5)", true)]
        // The poles have the name and the family has none: only the member at 0 is one.
        [InlineData("sin(2 * x) * cotan(a * x) = 0", "0", false)]
        [InlineData("sin(2 * x) * cotan(a * x) = 0", "pi", true)]
        public void Issue3096_AMemberWhereAnotherFactorHasNoValueIsNoRoot(string equation, string point, bool isRoot)
            => AssertAmongTheMembers(equation.ToEntity().Solve("x").Substitute("a", "ln(5)"), point, isRoot);

        // https://github.com/asc-community/AngouriMath/issues/3096
        // x^b has a value at 0 where Re(b) > 0, and is 0 there: the member 0 is a root of the product for those b, and of the
        // quotient for none.
        [Theory]
        [InlineData("sin(2 * x) * x ^ b = 0", "1/2", "0", true)]
        [InlineData("sin(2 * x) * x ^ b = 0", "-1/2", "0", false)]
        [InlineData("sin(2 * x) * x ^ b = 0", "-1/2", "pi / 2", true)]
        [InlineData("sin(2 * x) / x ^ b = 0", "1/2", "0", false)]
        [InlineData("sin(2 * x) / x ^ b = 0", "1/2", "pi", true)]
        public void Issue3096_AMemberIsARootWhereThePowerHasAValue(string equation, string b, string point, bool isRoot)
            => AssertAmongTheMembers(equation.ToEntity().Solve("x").Substitute("b", b), point, isRoot);

        // https://github.com/asc-community/AngouriMath/issues/3096
        // The family without its member keeps the condition that says where it is real.
        [Theory]
        [InlineData("1/2", "pi / 6", false)]
        [InlineData("1/2", "pi / 6 + 2 * pi", true)]
        [InlineData("1/2", "5 * pi / 6", true)]
        [InlineData("2", "arcsin(2) + 2 * pi", false)]
        public void Issue3096_AFamilyWithoutAMemberIsRealWhereItWas(string y, string point, bool isRoot)
        {
            using var _ = MathS.Settings.Codomain.Set(AngouriMath.Core.Domain.Real);
            AssertAmongTheMembers("(sin(x) - y) * (1 / (x - arcsin(y))) = 0".ToEntity().Solve("x").Substitute("y", y), point, isRoot);
        }

        // https://github.com/asc-community/AngouriMath/issues/3101
        // A family that is a power of a line in its parameter loses the members where another factor has no value, and those
        // alone: (cos(x^2) - 1)/x = 0 was { }, sin(x^2)/x = 0 had lost sqrt(2 pi n) for every n, and sin(x^2) ln(x) = 0 held 0.
        [Theory]
        [InlineData("(cos(x ^ 2) - 1) / x = 0", "0", false)]
        [InlineData("(cos(x ^ 2) - 1) / x = 0", "sqrt(2 * pi)", true)]
        [InlineData("(cos(x ^ 2) - 1) / x = 0", "-sqrt(6 * pi)", true)]
        [InlineData("(cos(x ^ 2) - 1) / x = 0", "sqrt(2 * pi) * i", true)]
        [InlineData("(e ^ (x ^ 2) - 1) / x = 0", "0", false)]
        [InlineData("(e ^ (x ^ 2) - 1) / x = 0", "sqrt(pi) * (1 + i)", true)]
        [InlineData("(cos(x ^ 3) - 1) / x = 0", "0", false)]
        [InlineData("(cos(x ^ 3) - 1) / x = 0", "(2 * pi) ^ (1/3)", true)]
        [InlineData("(cos(x ^ 3) - 1) / x = 0", "(2 * pi) ^ (1/3) * e ^ (2 * pi * i / 3)", true)]
        [InlineData("sin(x ^ 2) / x = 0", "0", false)]
        [InlineData("sin(x ^ 2) / x = 0", "sqrt(2 * pi)", true)]
        [InlineData("sin(x ^ 2) / x = 0", "sqrt(pi)", true)]
        [InlineData("sin(x ^ 2) * ln(x) = 0", "0", false)]
        [InlineData("sin(x ^ 2) * ln(x) = 0", "sqrt(4 * pi)", true)]
        [InlineData("sin(x ^ 2) * ln(x) = 0", "1", true)]
        [InlineData("sin(x ^ 2) * x = 0", "0", true)]
        [InlineData("sin(a * x ^ 2) * ln(x) = 0", "0", false)]
        [InlineData("sin(a * x ^ 2) * ln(x) = 0", "sqrt(2 * pi / ln(5))", true)]
        [InlineData("sin(a * x ^ 2) * ln(x) = 0", "sqrt(3 * pi / ln(5))", true)]
        [InlineData("sin(sqrt(x)) / x = 0", "0", false)]
        [InlineData("sin(sqrt(x)) / x = 0", "4 * pi ^ 2", true)]
        [InlineData("sin(sqrt(x)) / x = 0", "9 * pi ^ 2", true)]
        [InlineData("sin(1 / x) * ln(x - 1 / (2 * pi)) = 0", "1 / (2 * pi)", false)]
        [InlineData("sin(1 / x) * ln(x - 1 / (2 * pi)) = 0", "1 / (4 * pi)", true)]
        [InlineData("sin(x ^ 2 - 1) / (x - 1) = 0", "1", false)]
        [InlineData("sin(x ^ 2 - 1) / (x - 1) = 0", "-1", true)]
        [InlineData("sin(x ^ 2 - 1) / (x - 1) = 0", "sqrt(1 + 2 * pi)", true)]
        [InlineData("sin(x ^ 2 + x) / x = 0", "0", false)]
        [InlineData("sin(x ^ 2 + x) / x = 0", "-1", true)]
        [InlineData("sin(x ^ 2 + x) / x = 0", "(-1 + sqrt(1 + 8 * pi)) / 2", true)]
        // The poles are a family too: of the same power, of a line that meets the root's once, and of one that meets it at
        // the squares.
        [InlineData("sin(x ^ 2) * cotan(x ^ 2) = 0", "sqrt(2 * pi)", false)]
        [InlineData("sin(x ^ 2) * cotan(x ^ 2) = 0", "sqrt(pi / 2)", true)]
        [InlineData("cos(x ^ 2) * tan(x ^ 2) = 0", "sqrt(pi / 2)", false)]
        [InlineData("cos(x ^ 2) * tan(x ^ 2) = 0", "sqrt(pi)", true)]
        [InlineData("sin(x ^ 2) / sin(x) = 0", "0", false)]
        [InlineData("sin(x ^ 2) / sin(x) = 0", "sqrt(2 * pi)", true)]
        [InlineData("sin(pi * x ^ 2) * tan(pi * x / 2) = 0", "1", false)]
        [InlineData("sin(pi * x ^ 2) * tan(pi * x / 2) = 0", "3", false)]
        [InlineData("sin(pi * x ^ 2) * tan(pi * x / 2) = 0", "sqrt(3)", true)]
        [InlineData("sin(pi * x ^ 2) * tan(pi * x / 2) = 0", "sqrt(2)", true)]
        [InlineData("sin(pi * x ^ 2) * gamma(x ^ 2) = 0", "0", false)]
        [InlineData("sin(pi * x ^ 2) * gamma(x ^ 2) = 0", "i", false)]
        [InlineData("sin(pi * x ^ 2) * gamma(x ^ 2) = 0", "-sqrt(3)", true)]
        [InlineData("sin(pi * x ^ 2) * gamma(x) = 0", "2", true)]
        [InlineData("sin(pi * x ^ 2) * gamma(x) = 0", "-2", false)]
        [InlineData("sin(pi * x ^ 2) * gamma(x) = 0", "-sqrt(2)", true)]
        // Families of another shape, and one of two parameters.
        [InlineData("sin(ln(x)) / (x - 1) = 0", "1", false)]
        [InlineData("sin(ln(x)) / (x - 1) = 0", "e ^ (2 * pi)", true)]
        [InlineData("sin(ln(x)) / (x - 1) = 0", "e ^ pi", true)]
        [InlineData("sin(sin(x)) / x = 0", "0", false)]
        [InlineData("sin(sin(x)) / x = 0", "2 * pi", true)]
        [InlineData("sin(sin(x)) / x = 0", "arcsin(2 * pi)", true)]
        public void Issue3101_AFamilyUnderAPowerLosesTheMembersThatArePoles(string equation, string point, bool isRoot)
            => AssertAmongTheMembers(equation.ToEntity().Solve("x").Substitute("a", "ln(5)"), point, isRoot);

        // https://github.com/asc-community/AngouriMath/issues/3101
        [Theory]
        [InlineData("(cos(x ^ 2) - 1) / x = 0", "0", false)]
        [InlineData("(cos(x ^ 2) - 1) / x = 0", "-sqrt(2 * pi)", true)]
        [InlineData("(cos(x ^ 2) - 1) / x = 0", "sqrt(2 * pi) * i", false)]
        [InlineData("sin(x ^ 2) / x = 0", "sqrt(2 * pi)", true)]
        [InlineData("sin(x ^ 2) / x = 0", "sqrt(2 * pi) * i", false)]
        [InlineData("sin(x ^ 4) / x = 0", "(2 * pi) ^ (1/4)", true)]
        [InlineData("sin(x ^ 4) / x = 0", "(2 * pi) ^ (1/4) * i", false)]
        [InlineData("(cos(x ^ 3) - 1) / x = 0", "-(2 * pi) ^ (1/3)", true)]
        [InlineData("(cos(x ^ 3) - 1) / x = 0", "0", false)]
        [InlineData("sin(a * x ^ 2) * ln(x) = 0", "sqrt(2 * pi / ln(5))", true)]
        [InlineData("sin(a * x ^ 2) * ln(x) = 0", "0", false)]
        public void Issue3101_OverTheRealsAFamilyUnderAPowerLosesItsPolesAndWhatIsNotReal(string equation, string point, bool isRoot)
        {
            using var _ = MathS.Settings.Codomain.Set(AngouriMath.Core.Domain.Real);
            AssertAmongTheMembers(equation.ToEntity().Solve("x").Substitute("a", "ln(5)"), point, isRoot);
        }

        // https://github.com/asc-community/AngouriMath/issues/3104
        // Every member of e^(2 pi i n) is 1, and of e^(2 pi i n / 2) 1 or -1. The first is where ln(x - 1) has no value, and
        // the family was answered whole.
        [Theory]
        [InlineData("(e^(ln(x)) - 1) * ln(x - 1) = 0", "2")]
        [InlineData("(e^(2 * ln(x)) - 1) * ln(x - 1) = 0", "2", "-1")]
        [InlineData("(e^(3 * ln(x)) - 1) * ln(x - 1) = 0", "2", "-1/2 + i * sqrt(3) / 2", "-1/2 - i * sqrt(3) / 2")]
        [InlineData("(e^(4 * ln(x)) - 1) * ln(x + 1) = 0", "0", "1", "i", "-i")]
        [InlineData("(e^(2 * ln(x)) - 1) / (x - 1) = 0", "-1")]
        [InlineData("(e^(2 * ln(x)) - 1) / (x ^ 2 - 1) = 0")]
        [InlineData("(e^(2 * ln(x - 3)) - 1) * ln(x - 4) = 0", "5", "2")]
        [InlineData("cos(i * ln(x)) * ln(x + i) = 0", "1 - i", "i")]
        [InlineData("(e^(2 * ln(x) / 3) - 1) * ln(x - 1) = 0", "2")]
        // No factor has a pole.
        [InlineData("e^(ln(x)) = 1", "1")]
        [InlineData("e^(2 * ln(x)) = 4", "2", "-2")]
        [InlineData("e^(2 * ln(x) / 3) = 1", "1")]
        [InlineData("sinh(ln(x)) = 0", "1", "-1")]
        public void Issue3104_AFamilyOfFinitelyManyValuesIsThoseThatAreRoots(string equation, params string[] expected)
        {
            var roots = Assert.IsType<Entity.Set.FiniteSet>(equation.ToEntity().Solve("x"));
            Assert.Equal(expected.Length, roots.Count);
            foreach (var root in expected)
                Assert.Contains(roots, found => Entity.Number.Abs(found.EvalNumerical() - root.ToEntity().EvalNumerical()) < 1e-40);
        }

        // https://github.com/asc-community/AngouriMath/issues/3104
        // Infinitely many values, or more than are listed, or a number of them that hangs on a name: 1 is a root of each.
        [Theory]
        [InlineData("e^(sqrt(2) * ln(x)) = 1")]
        [InlineData("e^(13 * ln(x)) = 1")]
        [InlineData("e^(a * ln(x)) = 1")]
        [InlineData("cos(ln(x)) = 1")]
        public void Issue3104_AnotherFamilyIsLeftOne(string equation)
        {
            var solved = equation.ToEntity().Solve("x");
            Assert.Contains(solved.Nodes, node => node is Entity.Set.IndexedUnionf);
            AssertAmongTheMembers(solved.Substitute("a", "5/3"), "1", true);
        }

        // https://github.com/asc-community/AngouriMath/issues/3109
        // A family through a parameter over a part of the reals is a root only where every factor has a value, too: floor(x) = 0
        // is t for 0 <= t < 1, and ln(0) has no value, so floor(x) ln(x) = 0 held 0. Its other members are kept.
        [Theory]
        [InlineData("floor(x) * ln(x) = 0", "t_1", "0", false)]
        [InlineData("floor(x) * ln(x) = 0", "t_1", "1/2", true)]
        [InlineData("floor(x) * (ln(x) - a) = 0", "t_1", "0", false)]
        [InlineData("floor(x) * (ln(x) - a) = 0", "t_1", "1/2", true)]
        [InlineData("(sgn(x) - 1) * ln(x - 1) = 0", "r_1", "1", false)]
        [InlineData("(sgn(x) - 1) * ln(x - 1) = 0", "r_1", "3", true)]
        [InlineData("(sgn(x) + 1) * ln(x + 1) = 0", "r_1", "1", false)]
        [InlineData("(sgn(x) + 1) * ln(x + 1) = 0", "r_1", "2", true)]
        [InlineData("(abs(x) - 1) * ln(x - 1) = 0", "r_1", "0", false)]
        [InlineData("(abs(x) - 1) * ln(x - 1) = 0", "r_1", "pi", true)]
        [InlineData("(abs(x) - 1) * tan(pi * x / 2) = 0", "r_1", "0", false)]
        [InlineData("(abs(x) - 1) * tan(pi * x / 2) = 0", "r_1", "pi", false)]
        [InlineData("(abs(x) - 1) * tan(pi * x / 2) = 0", "r_1", "pi / 2", true)]
        [InlineData("sgn((4 - 2 * x) / (3 * x - 5)) * floor(4 - 2 * x) = 0", "t_1", "2/3", false)]
        [InlineData("sgn((4 - 2 * x) / (3 * x - 5)) * floor(4 - 2 * x) = 0", "t_1", "1/3", true)]
        [InlineData("floor(x) * tan(pi * x) = 0", "t_1", "1/2", false)]
        [InlineData("floor(x) * tan(pi * x) = 0", "t_1", "1/4", true)]
        [InlineData("floor(x) * gamma(x) = 0", "t_1", "0", false)]
        [InlineData("round(x) * ln(x) = 0", "t_1", "0", false)]
        [InlineData("floor(x ^ 2) * ln(x) = 0", "t_1", "0", false)]
        [InlineData("floor(x ^ 2) * ln(x) = 0", "t_1", "1/4", true)]
        [InlineData("floor(e ^ x) * ln(x + 1) = 0", "t_1", "1/e", false)]
        [InlineData("floor(e ^ x) * ln(x + 1) = 0", "t_1", "1/2", true)]
        [InlineData("(sgn(x) - 1) * tan(x) = 0", "r_1", "5 * pi / 2", false)]
        [InlineData("(sgn(x) - 1) * tan(x) = 0", "r_1", "5", true)]
        [InlineData("sin(abs(x)) * ln(x - 2 * pi) = 0", "r_1", "0", false)]
        [InlineData("(floor(x) - 2 - i) * ln(x - 2 - i) = 0", "t_1", "0", false)]
        [InlineData("(floor(x) - 2 - i) * ln(x - 2 - i) = 0", "t_1", "1/2", true)]
        // The pole is where the name says, and the name is 1/3.
        [InlineData("floor(x) * ln(x - b) = 0", "t_1", "1/3", false)]
        [InlineData("floor(x) * ln(x - b) = 0", "t_1", "0", true)]
        [InlineData("floor(b * x) * ln(x - 1) = 0", "t_1", "1/3", false)]
        [InlineData("floor(b * x) * ln(x - 1) = 0", "t_1", "0", true)]
        [InlineData("floor(9 * x) * tan(9 * pi * b * x / 2) = 0", "t_1", "0", true)]
        [InlineData("floor(x) * x ^ b = 0", "t_1", "0", true)]
        [InlineData("floor(x) * x ^ (-b) = 0", "t_1", "0", false)]
        public void Issue3109_AMemberThroughARealParameterIsNoRootAtAPole(string equation, string parameter, string at, bool isRoot)
        {
            // Every member at that value of the parameter, 0 for the other of a square and for a whole one but the 1 of 2 pi.
            var members = equation.ToEntity().Solve("x").Members(0, 1).Where(member => member.ContainsNode(parameter))
                .Select(member => member.Substitute("a", "5/3").Substitute("b", "1/3").Substitute(parameter, at).Substitute("s_1", 0).Evaled).ToList();
            Assert.NotEmpty(members);
            var residual = equation.ToEntity().Substitute("a", "5/3").Substitute("b", "1/3");
            var values = members.OfType<Entity.Number.Complex>().Where(value => value.IsFinite).ToList();
            foreach (var value in values)
                Assert.True(residual.Substitute("x", value) is Entity.Equalsf(var left, var right)
                    && (left - right).EvalNumerical() is { IsFinite: true } off && Entity.Number.Abs(off) < 1e-30, $"{value} is no root of {equation}");
            Assert.Equal(isRoot, values.Count == members.Count);
        }

        // https://github.com/asc-community/AngouriMath/issues/3109
        // abs(x) = 0 is 0 whatever the parameter of its condition is, and ln(0) has no value.
        [Theory]
        [InlineData("abs(x) * ln(x) = 0", "1")]
        [InlineData("abs(x - 1) * ln(x - 1) = 0", "2")]
        [InlineData("ln(x) * abs(x) * (x - 3) = 0", "1", "3")]
        public void Issue3109_APointProvidedAParameterIsNoRootAtAPole(string equation, params string[] expected)
            => Assert.Equal(new Entity.Set.FiniteSet(expected.Select(root => root.ToEntity())), equation.ToEntity().Solve("x"));

        // https://github.com/asc-community/AngouriMath/issues/3109
        // The one member at a pole is left out of the family over the whole numbers, whatever the modulus's angle is.
        [Fact]
        public void Issue3109_ACircleOfRadiusZeroIsLeftOutAtAPole()
        {
            var solved = "sin(abs(x)) * ln(x) = 0".ToEntity().Solve("x");
            var members = solved.Members(-2, -1, 0, 1, 2).Select(member => member.Substitute("r_1", "pi / 2").Evaled).OfType<Entity.Number.Complex>().Where(value => value.IsFinite).ToList();
            Assert.DoesNotContain(members, value => value.IsZero);
            Assert.Contains(members, value => Entity.Number.Abs(value - "2 * pi * i".ToEntity().EvalNumerical()) < 1e-40);
            Assert.Contains(members, value => Entity.Number.Abs(value - "pi * i".ToEntity().EvalNumerical()) < 1e-40);
        }

        // https://github.com/asc-community/AngouriMath/issues/3109
        // A family that is at no pole is answered as it was, and one that says so already is not told again.
        [Theory]
        [InlineData("floor(x) * ln(x - 5) = 0", "floor(x) = 0")]
        [InlineData("(abs(x) - 2) * ln(x - 1) = 0", "abs(x) = 2")]
        [InlineData("(sgn(x) - 1) * gamma(x) = 0", "sgn(x) = 1")]
        [InlineData("(sgn(x - a) - 1) * ln(x - a) = 0", "sgn(x - a) = 1")]
        [InlineData("floor(x) * ln(x) / x = 0", "floor(x) / x = 0")]
        public void Issue3109_AFamilyAtNoPoleIsAsItWas(string equation, string alone)
            => Assert.Contains(alone.ToEntity().Solve("x").Members().Single(), equation.ToEntity().Solve("x").Members());

        // https://github.com/asc-community/AngouriMath/issues/3110
        // Each zero of the dividend is one of the divisor, whatever the shift is: they were answered with logarithms equal to
        // a + 2 pi n.
        [Theory]
        [InlineData("(cos(x - a) - 1) / sin(x - a) = 0")]
        [InlineData("(cos(x - a) + 1) / sin(x - a) = 0")]
        [InlineData("(1 - cos(x + a)) / sin(x + a) = 0")]
        [InlineData("(sin(x - a) - 1) / cos(x - a) = 0")]
        [InlineData("(cos(x - a - b) - 1) / sin(x - a - b) = 0")]
        [InlineData("(cos(a * x - b) - 1) / sin(a * x - b) = 0")]
        [InlineData("(cos(2 * x - a) - 1) / sin(2 * x - a) = 0")]
        [InlineData("(cos(x - a) - 1) / sin(x - a) ^ 2 = 0")]
        [InlineData("(cos(x - a) - 1) / sin(a - x) = 0")]
        [InlineData("(cos(x - a) - 1) / sin(2 * x - 2 * a) = 0")]
        public void Issue3110_AZeroOverZeroThroughAShiftIsNoRoot(string equation)
            => Assert.Equal(Entity.Set.Empty, equation.ToEntity().Solve("x"));

        // https://github.com/asc-community/AngouriMath/issues/3110
        // The zeros that are roots are kept, with the shift written once or with either sign.
        [Theory]
        [InlineData("(cos(x - a) - 1) / (x - a) = 0", "5/3", false)]
        [InlineData("(cos(x - a) - 1) / (x - a) = 0", "5/3 + 2 * pi", true)]
        [InlineData("sin(x - a) ^ 2 / (cos(x - a) - 1) = 0", "5/3", false)]
        [InlineData("sin(x - a) ^ 2 / (cos(x - a) - 1) = 0", "5/3 + pi", true)]
        [InlineData("(cos(x + a) ^ 2 - 1) / (cos(-x - a) - 1) = 0", "-5/3", false)]
        [InlineData("(cos(x + a) ^ 2 - 1) / (cos(-x - a) - 1) = 0", "pi - 5/3", true)]
        [InlineData("sin(2 * x - 2 * a) / sin(a - x) = 0", "5/3", false)]
        [InlineData("sin(2 * x - 2 * a) / sin(a - x) = 0", "5/3 + pi / 2", true)]
        [InlineData("(cos(x - a) - 1) / sin(x - a) = 1", "5/3 - pi / 2", true)]
        [InlineData("cos(x - a) + sin(a - x) = 0", "5/3 + pi / 4", true)]
        public void Issue3110_AShiftedFamilyKeepsTheRootsOfTheEquationWithoutTheShift(string equation, string point, bool isRoot)
            => AssertAmongTheMembers(equation.ToEntity().Solve("x").Substitute("a", "5/3"), point, isRoot);

        // The members at the whole numbers nearest 0, as values, since membership in a family with a quotient for its step is
        // not decided for most numbers outside it. A member whose condition fails has none.
        private static void AssertAmongTheMembers(Entity solved, string point, bool isMember)
        {
            var at = point.ToEntity().EvalNumerical();
            var members = solved.Members(-4, -3, -2, -1, 0, 1, 2, 3, 4).Select(member => member.Evaled).OfType<Entity.Number.Complex>();
            Assert.True(isMember == members.Any(member => member.IsFinite && Entity.Number.Abs(member - at) < 1e-40), $"{point} in {solved}");
        }

        private static void AssertMembership(Entity.Set solved, string point, bool isMember)
        {
            Assert.True(solved.TryContains(point, out var contains), $"{point} in {solved} is not decided");
            Assert.True(contains == isMember, $"{point} in {solved}");
        }

        // https://github.com/asc-community/AngouriMath/issues/3097
        // For v3, which removes the rounding: https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
        // 1 - erf(20) is 5.395865611607900928934999167905345604088 10^(-176) and evaluates to 0. The ends, by mpmath:
        // 2 / erfc(20) = 3.706541533757778008250785950068434657088 10^175, sqrt(2 / erfc(20)) = 6.088137263365353861222098406618534401223 10^87
        // and ln(erfc(20)) = -403.5693433341042349629687923481554222175
        [Theory]
        [InlineData("x * (1 - erf(20)) > 2", "3706541533757778 * 10 ^ 160", false)]
        [InlineData("x * (1 - erf(20)) > 2", "3706541533757779 * 10 ^ 160", true)]
        [InlineData("x * (1 - erf(20)) > 2", "-10 ^ 176", false)]
        [InlineData("x * (1 - erf(20)) >= 2", "2 / erfc(20)", true)]
        [InlineData("x * (1 - erf(20)) >= 2", "3706541533757778 * 10 ^ 160", false)]
        [InlineData("x * (1 - erf(20)) < 2", "3706541533757778 * 10 ^ 160", true)]
        [InlineData("x * (1 - erf(20)) < 2", "3706541533757779 * 10 ^ 160", false)]
        [InlineData("x * (1 - erf(20)) <= 2", "10 ^ 176", false)]
        [InlineData("x * (1 - erf(20)) > 0", "1 / 10 ^ 9", true)]
        [InlineData("x * (1 - erf(20)) > 0", "-1 / 10 ^ 9", false)]
        [InlineData("x * (erf(20) - 1) > 2", "-3706541533757778 * 10 ^ 160", false)]
        [InlineData("x * (erf(20) - 1) > 2", "-3706541533757779 * 10 ^ 160", true)]
        [InlineData("x - x * erf(20) > 2", "10 ^ 176", true)]
        [InlineData("x - x * erf(20) > 2", "10 ^ 175", false)]
        [InlineData("x ^ 2 * (1 - erf(20)) > 2", "6088137263365353 * 10 ^ 72", false)]
        [InlineData("x ^ 2 * (1 - erf(20)) > 2", "6088137263365354 * 10 ^ 72", true)]
        [InlineData("x ^ 2 * (1 - erf(20)) > 2", "-6088137263365354 * 10 ^ 72", true)]
        [InlineData("x ^ 3 * (1 - erf(20)) > 2", "10 ^ 58", false)]
        [InlineData("x ^ 3 * (1 - erf(20)) > 2", "10 ^ 59", true)]
        [InlineData("abs(x) * (1 - erf(20)) > 2", "-10 ^ 176", true)]
        [InlineData("e ^ (x * (1 - erf(20))) > 2", "10 ^ 176", true)]
        [InlineData("e ^ (x * (1 - erf(20))) > 2", "1", false)]
        [InlineData("x / (1 - erf(20)) > 2", "1", true)]
        [InlineData("x / (1 - erf(20)) > 2", "1 / 10 ^ 175", false)]
        [InlineData("1 - erf(20) > x", "1 / 10 ^ 176", true)]
        [InlineData("1 - erf(20) > x", "1 / 10 ^ 175", false)]
        [InlineData("e ^ x > 1 - erf(20)", "-404", false)]
        [InlineData("e ^ x > 1 - erf(20)", "-403", true)]
        [InlineData("e ^ x < 1 - erf(20)", "-404", true)]
        [InlineData("sqrt(x) > erf(20) - 1", "0", true)]
        [InlineData("x * (sqrt(2) - sqrt(2 + 1 / 10 ^ 60)) > 2", "-10 ^ 61", true)]
        [InlineData("x * (sqrt(2) - sqrt(2 + 1 / 10 ^ 60)) > 2", "10 ^ 61", false)]
        // One that cancels as it is written is 0.
        [InlineData("x * (sqrt(6) - sqrt(2) * sqrt(3)) < 2", "10 ^ 300", true)]
        [InlineData("x * (sqrt(6) - sqrt(2) * sqrt(3)) > 2", "10 ^ 300", false)]
        public void Issue3097_AnInequalityWithACoefficientRoundedToZeroHoldsWhereItDoes(string inequality, string point, bool holds)
            => AssertMembership(inequality.ToEntity().Solve("x"), point, holds);

        // https://github.com/asc-community/AngouriMath/issues/3102
        // For v3, which removes the rounding: https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
        // erf(20) is 1 - 5.4 10^(-176) and evaluates to 1, which was answered for it. What tells each root from the number it
        // evaluates to, evaluated to four hundred digits, where nothing here is rounded onto a whole number. Values by mpmath.
        [Theory]
        [InlineData("x + erf(20) = 0", 1, "x + 1", "5.395865611607900928934999167905345604088E-176")]
        [InlineData("x = erf(20)", 1, "x - 1", "-5.395865611607900928934999167905345604088E-176")]
        [InlineData("x = erf(28)", 1, "x - 1", "-6.563215840328784152380910481606274774134E-343")]
        [InlineData("2 * x = erf(20)", 1, "x - 1/2", "-2.697932805803950464467499583952672802044E-176")]
        [InlineData("x = sqrt(erf(20))", 1, "x - 1", "-2.697932805803950464467499583952672802044E-176")]
        [InlineData("x = 1 + e^(-200)", 1, "x - 1", "1.383896526736737530648681456979084685403E-87")]
        [InlineData("erf(20) * x = 2", 1, "2 / x - 1", "-5.395865611607900928934999167905345604088E-176")]
        [InlineData("ln(x) = erf(20)", 1, "ln(x) - 1", "-5.395865611607900928934999167905345604088E-176")]
        [InlineData("x ^ 2 = erf(20)", 2, "x ^ 2 - 1", "-5.395865611607900928934999167905345604088E-176")]
        [InlineData("x ^ 3 = erf(20)", 3, "x ^ 3 - 1", "-5.395865611607900928934999167905345604088E-176")]
        [InlineData("x ^ 2 + 2 * x + erf(20) = 0", 2, "(x + 1) ^ 2", "5.395865611607900928934999167905345604088E-176")]
        [InlineData("x / (1 - erf(20)) = 2", 1, "x", "1.079173122321580185786999833581069120818E-175")]
        [InlineData("1 / (1 - erf(20)) = x", 1, "1 / x", "5.395865611607900928934999167905345604088E-176")]
        [InlineData("(x + erf(20)) / (x + 1) = 0", 1, "x + 1", "5.395865611607900928934999167905345604088E-176")]
        [InlineData("(x - e^(-200)) / x = 0", 1, "x", "1.383896526736737530648681456979084685403E-87")]
        // Nothing is rounded in these, or what is cancels.
        [InlineData("x + erf(2) = 0", 1, "x", "-9.953222650189527341620692563672529286109E-1")]
        [InlineData("x + sqrt(6) - sqrt(2) * sqrt(3) = 0", 1, "x", "0")]
        [InlineData("x = (sqrt(6) / sqrt(2)) / sqrt(3)", 1, "x", "1")]
        [InlineData("x = erf(20) + erfc(20)", 1, "x", "1")]
        public void Issue3102_ARootIsNotTheNumberItIsRoundedTo(string equation, int count, string measure, string expected)
        {
            var roots = Assert.IsType<Entity.Set.FiniteSet>(equation.ToEntity().Solve("x")).Select(root => root.Stringize()).ToList();
            Assert.Equal(count, roots.Count);
            using var _ = MathS.Settings.DecimalPrecisionContext.Set(new PeterO.Numbers.EContext(900, PeterO.Numbers.ERounding.HalfUp, -5000, 5000, false));
            var wanted = PeterO.Numbers.EDecimal.FromString(expected);
            var allowed = PeterO.Numbers.EDecimal.Max(wanted.Abs().Multiply(PeterO.Numbers.EDecimal.FromString("1E-35")), PeterO.Numbers.EDecimal.FromString("1E-400"));
            foreach (var root in roots)
            {
                var value = Assert.IsAssignableFrom<Entity.Number.Complex>(measure.ToEntity().Substitute("x", root.ToEntity()).Evaled);
                Assert.True(value.RealPart.EDecimal.Subtract(wanted).Abs().CompareTo(allowed) <= 0
                    && value.ImaginaryPart.EDecimal.Abs().CompareTo(allowed) <= 0, $"{root}: {value} for {expected}");
            }
        }

        // https://github.com/asc-community/AngouriMath/issues/3102
        // Unsolved says nothing false, where { 0 } and { } did: the root is 5.4 10^(-176).
        [Theory]
        [InlineData("x + erf(20) - erf(21) = 0")]
        [InlineData("x + erf(20) = 1")]
        [InlineData("x / (1 - erf(20)) = 1 - erf(20)")]
        public void Issue3102_ARootNearerZeroThanTheDigitsTellIsNotZero(string equation)
        {
            var solved = equation.ToEntity().Solve("x");
            Assert.False(solved.IsSetEmpty);
            Assert.False(solved is Entity.Set.FiniteSet && solved.TryContains(0, out var contains) && contains);
        }

        // https://github.com/asc-community/AngouriMath/issues/3102
        // -1 was a member beside the interval, whose end is -erf(20), 5.4 10^(-176) above it.
        [Theory]
        [InlineData("x + (erf(20) - 1) >= -1", true, "-erf(20)")]
        [InlineData("(erf(20) - 1) - x >= -1", false, "erf(20)")]
        [InlineData("x + erf(20) >= 0", true, "-erf(20)")]
        public void Issue3102_AnInequalityEndsAtTheNumberAndNotAtItsRounding(string inequality, bool above, string end)
        {
            var solved = Assert.IsType<Entity.Set.Interval>(inequality.ToEntity().Solve("x"));
            Assert.Equal(above ? "+oo".ToEntity() : "-oo".ToEntity(), above ? solved.Right : solved.Left);
            Assert.True(above ? solved.LeftClosed : solved.RightClosed);
            Assert.Equal(0, ((above ? solved.Left : solved.Right) - end.ToEntity()).Simplify());
        }

        // https://github.com/asc-community/AngouriMath/issues/3226
        // Newton's search starts on a grid over [-10, 10]^2 and found roots off the real line alone, which were taken out
        // over the reals: { }, that there are none. The first has 21.54...
        [Theory]
        [InlineData("sin(x) = ln(x - 20)", true)]
        [InlineData("cos(x) = ln(x / 30)", true)]
        [InlineData("sin(x^2) = ln(x^2 - 20)", true)]
        [InlineData("sin(x) = ln(x - 20) and x > 5", true)]
        [InlineData("sin(x) = ln(x - 20) and x > 5", false)]
        [InlineData("sin(x) = ln(x - 20) and x in RR", true)]
        [InlineData("sin(x) = ln(x - 20) and x in RR", false)]
        [InlineData("sin(x) = ln(x - 20) provided x > 3", true)]
        [InlineData("sin(x) = ln(x - 20) provided x > 3", false)]
        public void Issue3226_ASearchThatFoundNoRealRootDoesNotSayThereIsNone(string statement, bool overTheReals)
        {
            using var _ = MathS.Settings.Codomain.Set(overTheReals ? AngouriMath.Core.Domain.Real : AngouriMath.Core.Domain.Complex);
            var solved = statement.ToEntity().Solve("x");
            Assert.False(solved.IsSetEmpty, solved.Stringize());
            Assert.False(((Entity)solved).Simplify() is Entity.Set.FiniteSet { Count: 0 });
        }

        // https://github.com/asc-community/AngouriMath/issues/3226
        [Fact] public void Issue3226_TheEquationSolverSaysTheSame()
        {
            using var _ = MathS.Settings.Codomain.Set(AngouriMath.Core.Domain.Real);
            Assert.False("sin(x) - ln(x - 20)".ToEntity().SolveEquation("x").IsSetEmpty);
        }

        // https://github.com/asc-community/AngouriMath/issues/3226
        // A statement about all the roots, read off a list that may lack some: the first was False, the second True.
        [Theory]
        [InlineData("exists x in RR : sin(x) = ln(x - 20)", "False")]
        [InlineData("forall x in RR : not sin(x) = ln(x - 20)", "True")]
        [InlineData("exists! x in RR : sin(x) = ln(x - 20)", "False")]
        [InlineData("{ x : x in RR and sin(x) - ln(x - 20) = 0 } subset {1}", "True")]
        public void Issue3226_NoStatementIsDecidedByAListThatMayLackRoots(string statement, string wrong)
            => Assert.NotEqual(wrong.ToEntity(), statement.ToEntity().Simplify());

        // https://github.com/asc-community/AngouriMath/issues/3226
        // { } stays where it is known: exact roots that are all off the line, all the roots of a polynomial found, or an
        // expression with one sign on the line.
        [Theory]
        [InlineData("sin(x) = 2")]
        [InlineData("x^2 + 1 = 0")]
        [InlineData("x^6 + x + 1 = 0")]
        [InlineData("x^2 + e^x = -2")]
        [InlineData("sin(x) = ln(x - 20) and x^2 = -3")]
        public void Issue3226_AnEquationKnownToHaveNoRealRootHasNone(string statement)
        {
            using var _ = MathS.Settings.Codomain.Set(AngouriMath.Core.Domain.Real);
            Assert.True(statement.ToEntity().Solve("x").IsSetEmpty);
        }

        // https://github.com/asc-community/AngouriMath/issues/3226
        [Theory]
        [InlineData("exists x in RR : x^2 + e^x = -2", "False")]
        [InlineData("exists x in RR : x^6 + x + 1 = 0", "False")]
        [InlineData("exists x in RR : cos(x) = x", "True")]
        [InlineData("exists! x in RR : cos(x) = x", "True")]
        public void Issue3226_AStatementThatIsSettledStaysSo(string statement, string expected)
            => Assert.Equal(expected.ToEntity(), statement.ToEntity().Simplify());

        private static readonly PeterO.Numbers.EContext Unfloored = new(100, PeterO.Numbers.ERounding.HalfUp, -100000, 100000, false);

        // Real parts, evaluated without the exponent floor, of roots each checked to be real.
        private static System.Collections.Generic.List<PeterO.Numbers.EDecimal> UnflooredValues(Entity.Set solved)
        {
            using var _ = MathS.Settings.DecimalPrecisionContext.Set(Unfloored);
            return Assert.IsType<Entity.Set.FiniteSet>(solved).Select(root =>
            {
                var value = Assert.IsAssignableFrom<Entity.Number.Complex>(root.Evaled);
                Assert.True(value.ImaginaryPart.EDecimal.Abs().CompareTo(value.RealPart.EDecimal.Abs().Multiply(PeterO.Numbers.EDecimal.FromString("1E-40"))) <= 0, value.Stringize());
                return value.RealPart.EDecimal;
            }).ToList();
        }

        private static bool IsCloseRelative(PeterO.Numbers.EDecimal a, PeterO.Numbers.EDecimal b)
            => a.Subtract(b).Abs().CompareTo(b.Abs().Multiply(PeterO.Numbers.EDecimal.FromString("1E-40"))) <= 0;
    }
}
