//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using AngouriMath;
using AngouriMath.Checking;
using AngouriMath.Core.Compilation.IntoLinq;
using AngouriMath.Extensions;
using GenericTensor.Core;

namespace AngouriMath.AotSmokeTest
{
    /// <summary>
    /// Publishes trimmed and NativeAOT, then runs. Anything the kernel reaches for at run time
    /// that the trimmer removed shows up here as an exception rather than as a warning, which is
    /// why this program is run and not merely built.
    /// </summary>
    internal static class Program
    {
        private static int failed;
        private static int passed;

        private static int Main()
        {
            Console.WriteLine($"AngouriMath AOT/trimming smoke test, runtime {System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription}");
            Console.WriteLine();

            Constants();
            Parsing();
            Simplification();
            Solving();
            Differentiation();
            Integration();
            Limits();
            Compilation();
            CheckedAnswers();

            Console.WriteLine();
            Console.WriteLine($"passed: {passed}, failed: {failed}");
            if (failed > 0)
                Console.WriteLine("FAILED");
            else
                Console.WriteLine("OK");
            return failed > 0 ? 1 : 0;
        }

        private static void Section(string name)
        {
            Console.WriteLine($"--- {name}");
        }

        private static void Check(string what, bool ok, string detail)
        {
            if (ok)
            {
                passed++;
                Console.WriteLine($"  pass  {what}: {detail}");
            }
            else
            {
                failed++;
                Console.WriteLine($"  FAIL  {what}: {detail}");
            }
        }

        private static void CheckClose(string what, Complex actual, Complex expected, double tolerance = 1e-9)
        {
            var ok = Complex.Abs(actual - expected) <= tolerance * Math.Max(1, Complex.Abs(expected));
            Check(what, ok, $"{Show(actual)} (expected {Show(expected)})");
        }

        private static string Show(Complex c)
            => c.Imaginary == 0
                ? c.Real.ToString("G17", CultureInfo.InvariantCulture)
                : c.Real.ToString("G17", CultureInfo.InvariantCulture) + " + " + c.Imaginary.ToString("G17", CultureInfo.InvariantCulture) + "i";

        // Value at a point, not printed form: a smoke test that asserted strings would fail on a
        // reordering that the trimmer had nothing to do with.
        private static Complex At(Entity expr, string variable, Complex value)
            => expr.Substitute(variable, (Entity.Number.Complex)value).EvalNumerical().ToNumerics();

        // First of all, because what a constant is made of depends on which class is used first. In WebAssembly i was 0.
        // https://github.com/asc-community/AngouriMath/issues/3152
        private static void Constants()
        {
            Section("constants");

            Check("i", MathS.i.ToNumerics() == Complex.ImaginaryOne, MathS.i.Stringize());
            Check("-i", Entity.Number.Complex.MinusImaginaryOne.ToNumerics() == -Complex.ImaginaryOne, Entity.Number.Complex.MinusImaginaryOne.Stringize());
            Check("i squared", MathS.FromString("i ^ 2").Evaled == Entity.Number.Integer.MinusOne, MathS.FromString("i ^ 2").Evaled.Stringize());
            var infinities = new[] { Entity.Number.Complex.NegNegInfinity, Entity.Number.Complex.NegPosInfinity,
                Entity.Number.Complex.PosNegInfinity, Entity.Number.Complex.PosPosInfinity };
            Check("the complex infinities", infinities.Select(z => (z.RealPart.IsNegative, z.ImaginaryPart.IsNegative))
                    .SequenceEqual(new[] { (true, true), (true, false), (false, true), (false, false) })
                    && infinities.All(z => !z.RealPart.EDecimal.IsFinite && !z.ImaginaryPart.EDecimal.IsFinite),
                string.Join(", ", infinities.Select(z => z.Stringize())));
            var cubic = MathS.FromString("x ^ 3 - 3 * x + 1").SolveEquation("x");
            Check("the three roots of a cubic", cubic is Entity.Set.FiniteSet { Count: 3 }, cubic.Stringize());
        }

        private static void Parsing()
        {
            Section("parse");

            var parsed = MathS.FromString("x ^ 2 + 2 * x + 1");
            Check("parses to a sum", parsed is Entity.Sumf, parsed.GetType().Name);
            CheckClose("value at x = 3", At(parsed, "x", 3), 16);

            // The parser is ANTLR-generated and the lexer tables are static data the trimmer has
            // to keep; a trimmed build that lost them throws here rather than at load.
            var set = MathS.FromString("{ 1, 2, 3 } \\/ { 3, 5 }").InnerSimplified;
            Check("set union parses and evaluates", set is Entity.Set.FiniteSet { Count: 4 }, set.Stringize());

            var piecewise = MathS.FromString("piecewise(1 provided x > 0, 0 provided x <= 0)");
            CheckClose("piecewise at x = 2", At(piecewise, "x", 2), 1);

            // det is computed while parsing, so it is reached from every native build. A sine is not
            // a polynomial entry, so this takes the Laplace expansion rather than the elimination.
            // https://github.com/asc-community/AngouriMath/issues/2147
            var determinant = MathS.FromString("det([[1, 2], [3, sin(x)]])");
            CheckClose("det at x = 0", At(determinant, "x", 0), -6);
            var dot = MathS.FromString("dot(cross([1, 0, 0], [0, 1, 0]), [0, 0, x])");
            CheckClose("dot of a cross at x = 5", At(dot, "x", 5), 5);

            // The conjugate and the argument are nodes the parser builds and the evaluator reads.
            // https://github.com/asc-community/AngouriMath/issues/2145
            var conjugate = MathS.FromString("conj(z) * z");
            CheckClose("conj(z) z at z = 3 + 4i", At(conjugate, "z", new Complex(3, 4)), 25);
            var argument = MathS.FromString("arg(z)");
            CheckClose("arg at z = -1", At(argument, "z", -1), Math.PI);

            // The operators of vector calculus are made of derivatives when they are parsed.
            // https://github.com/asc-community/AngouriMath/issues/2182
            var laplacian = MathS.FromString("laplacian(x^2 y + y^3, [x, y])").InnerSimplified;
            CheckClose("laplacian at y = 2", At(laplacian, "y", 2), 16);
            var divergence = MathS.FromString("divergence(curl([x y z, x^2, y sin(z)], [x, y, z]), [x, y, z]) + divergence([x y, y z, z x], [x, y, z])").InnerSimplified;
            CheckClose("divergence at x = 1, y = 2, z = 3", At(divergence.Substitute("x", 1).Substitute("y", 2), "z", 3), 6);
            var jacobian = MathS.FromString("det(jacobian([r cos(t), r sin(t)], [r, t]))").InnerSimplified;
            CheckClose("polar Jacobian determinant at r = 3, t = 1", At(jacobian.Substitute("t", 1), "r", 3), 3);

            // The double factorial is a postfix the parser builds. https://github.com/asc-community/AngouriMath/issues/2182
            var doubleFactorial = MathS.FromString("x!! + 0");
            CheckClose("x!! at x = 7", At(doubleFactorial, "x", 7), 105);

            // The functions of a factorisation, and the count of primes by a sieve.
            // https://github.com/asc-community/AngouriMath/issues/2182
            var mobius = MathS.FromString("mobius(n) + divisorsigma(1, n) + primeomega(n)");
            CheckClose("mu + sigma + Omega at n = 12", At(mobius, "n", 12), 0 + 28 + 3);
            var primes = MathS.FromString("primepi(x)");
            CheckClose("primepi at x = 100", At(primes, "x", 100), 25);

            // The factorial powers. https://github.com/asc-community/AngouriMath/issues/2182
            var factorialPowers = MathS.FromString("fallingfactorial(x, 3) + risingfactorial(x, 2)");
            CheckClose("x(x-1)(x-2) + x(x+1) at x = 5", At(factorialPowers, "x", 5), 60 + 30);
            var multinomial = MathS.FromString("multinomial(x, 3, 4)");
            CheckClose("multinomial(x, 3, 4) at x = 2", At(multinomial, "x", 2), 1260);
            var catalan = MathS.FromString("catalannumber(x)");
            CheckClose("catalannumber at x = 5", At(catalan, "x", 5), 42);
            var lambertW = MathS.FromString("lambertw(x)");
            CheckClose("lambertw at x = 1", At(lambertW, "x", 1), 0.56714329040978387);
            var zeta = MathS.FromString("zeta(x)");
            CheckClose("zeta at x = 3", At(zeta, "x", 3), 1.2020569031595942854);
            var hurwitz = MathS.FromString("zeta(2.5, x)");
            CheckClose("zeta(2.5, x) at x = 0.5", At(hurwitz, "x", 0.5), 6.2471106345688114853);
            var beta = MathS.FromString("beta(x, 1.3)");
            CheckClose("beta(x, 1.3) at x = 2.5", At(beta, "x", 2.5), 0.25415419017646049454);
            var norm = MathS.FromString("norm([x, 4, -2], 3)").InnerSimplified;
            CheckClose("norm([x, 4, -2], 3) at x = 3", At(norm, "x", 3), 4.6260650091827411);
            var harmonic = MathS.FromString("harmonicnumber(x, 2)");
            CheckClose("harmonicnumber(x, 2) at x = 4", At(harmonic, "x", 4), 205.0 / 144);
            var difference = MathS.FromString("forwarddifference(x^3, x)");
            CheckClose("forwarddifference(x^3, x) at x = 2", At(difference, "x", 2), 27 - 8);
            var eulerGamma = MathS.FromString("x + eulergamma + digamma(1)");
            CheckClose("x + eulergamma + digamma(1) at x = 2", At(eulerGamma, "x", 2), 2);
        }

        private static void Simplification()
        {
            Section("Simplify");

            var simplified = "(x ^ 2 - 1) / (x - 1)".Simplify();
            CheckClose("(x2 - 1)/(x - 1) at x = 5", At(simplified, "x", 5), 6);
            Check("(x2 - 1)/(x - 1) has no division left", !simplified.Nodes.Any(n => n is Entity.Divf), simplified.Stringize());

            var trig = "sin(x) ^ 2 + cos(x) ^ 2".Simplify();
            Check("sin2 + cos2 collapses to 1", trig == 1, trig.Stringize());

            var expanded = "(a + b) ^ 2".Expand().Simplify();
            CheckClose("(a+b)^2 at a = 2, b = 3", At(At2(expanded, "a", 2), "b", 3), 25);
        }

        private static Entity At2(Entity expr, string variable, Complex value)
            => expr.Substitute(variable, (Entity.Number.Complex)value);

        private static void Solving()
        {
            Section("Solve");

            var roots = "x ^ 2 - 4 = 0".Solve("x");
            Check("x2 - 4 = 0 has two roots", roots is Entity.Set.FiniteSet { Count: 2 }, roots.Stringize());
            if (roots is Entity.Set.FiniteSet finite)
                foreach (var root in finite)
                    CheckClose($"root {root.Stringize()} substituted back", At(MathS.FromString("x ^ 2 - 4"), "x", root.EvalNumerical().ToNumerics()), 0);

            var linear = "3 * x + 6 = 0".Solve("x");
            Check("3x + 6 = 0 solves to -2", linear is Entity.Set.FiniteSet { Count: 1 } one && one.First() == -2, linear.Stringize());

            var system = MathS.Equations("x + y - 3", "x - y - 1").Solve("x", "y");
            Check("the 2x2 system has one solution", system is { RowCount: 1, ColumnCount: 2 }, system?.Stringize() ?? "null");
        }

        private static void Differentiation()
        {
            Section("Differentiate");

            var d = "sin(x) * x".Differentiate("x");
            CheckClose("(x sin x)' at x = 1", At(d, "x", 1), Math.Cos(1) + Math.Sin(1));

            var second = "x ^ 4".Differentiate("x").Differentiate("x").InnerSimplified;
            CheckClose("(x^4)'' at x = 2", At(second, "x", 2), 48);

            var chain = "e ^ (x ^ 2)".Differentiate("x");
            CheckClose("(e^(x2))' at x = 1", At(chain, "x", 1), 2 * Math.E);
        }

        private static void Integration()
        {
            Section("Integrate");

            // Differentiated back rather than compared to a form: the antiderivative is a
            // Derivation, so only the derivative is an equality anything may assert.
            var antiderivative = "x ^ 2 + 3 * x".Integrate("x");
            var back = antiderivative.Differentiate("x").InnerSimplified;
            CheckClose("d/dx of the antiderivative of x2 + 3x, at x = 2", At(back, "x", 2), 4 + 6);
        }

        private static void Limits()
        {
            Section("Limit");

            var limit = "sin(x) / x".Limit("x", 0).InnerSimplified;
            CheckClose("sin(x)/x as x -> 0", limit.EvalNumerical().ToNumerics(), 1);
        }

        // The compilation cases are also the before/after comparison for the de-reflection of
        // CompilationProtocol: every function GetDef used to look up by string is here.
        private static readonly (string Expr, Complex Arg)[] complexCases =
        {
            ("sin(x)", 0.7),
            ("cos(x)", 0.7),
            ("tan(x)", 0.7),
            ("cotan(x)", 0.7),
            ("sec(x)", 0.7),
            ("cosec(x)", 0.7),
            ("arcsin(x)", 0.3),
            ("arccos(x)", 0.3),
            ("arctan(x)", 0.3),
            ("arccotan(x)", 0.3),
            ("arcsec(x)", 2.5),
            ("arccosec(x)", 2.5),
            ("abs(x)", -1.25),
            ("sgn(x)", -1.25),
            ("x ^ 2.5", 1.75),
            ("log(2, x)", 9.0),
            ("ln(x)", 9.0),
            ("x / (x + 1)", 4.0),
            ("x + 2 * x - 3 * x ^ 2", 1.5),
            ("sin(x) ^ 2 + cos(x) ^ 2", 0.9),
            // https://github.com/asc-community/AngouriMath/issues/2195
            ("conj(x) + arg(x)", new Complex(-1.5, 2)),
            ("Re(x) * Im(x)", new Complex(3, -2)),
        };

        private static void Compilation()
        {
            Section("Compile");

            var x = MathS.Var("x");
            var y = MathS.Var("y");

            foreach (var (text, arg) in complexCases)
            {
                Complex got;
                try
                {
                    got = text.Compile<Complex, Complex>(x)(arg);
                }
                catch (Exception e)
                {
                    failed++;
                    Console.WriteLine($"  FAIL  compile {text}: threw {e.GetType().Name}: {e.Message}");
                    continue;
                }

                var expected = At(MathS.FromString(text), "x", arg);
                CheckClose($"compile {text} at {Show(arg)}", got, expected, 1e-8);
            }

            // double, not Complex: a different set of MathAllMethods overloads.
            var d = "sin(x) + cos(x)".Compile<double, double>(x);
            CheckClose("compiled double sin(x) + cos(x) at 0.4", d(0.4), Math.Sin(0.4) + Math.Cos(0.4), 1e-12);
            var iverson = "iverson(x > 0) * x".Compile<double, double>(x);
            CheckClose("compiled iverson(x > 0) x at 2 and -2", iverson(2) + iverson(-2), 2, 1e-12);

            // Two arguments, and the floored remainder that takes the sign of the divisor.
            var mod = "x mod y".Compile<long, long, long>(x, y);
            Check("compiled -7 mod 3", mod(-7, 3) == 2, mod(-7, 3).ToString(CultureInfo.InvariantCulture));

            // The one path that reached Type.GetMethod("IsNaN"): a double-valued tree converted
            // to a nullable integral return type, where NaN has to become null.
            var toNullable = "x + 1".Compile<Func<double, long?>>(new(), typeof(long?), new[] { (typeof(double), x) });
            Check("compiled double -> long? at 4.5", toNullable(4.5) == 5, toNullable(4.5)?.ToString(CultureInfo.InvariantCulture) ?? "null");
            Check("compiled double -> long? at NaN", toNullable(double.NaN) is null, toNullable(double.NaN)?.ToString(CultureInfo.InvariantCulture) ?? "null");

            // Booleans and a piecewise, which is the ConvertOtherNode path.
            var boolean = "x > 0 and x < 10".Compile<double, bool>(x);
            Check("compiled predicate at 5", boolean(5) && !boolean(50), $"{boolean(5)}, {boolean(50)}");

            var piecewise = "piecewise(x provided x > 0, 0 provided x <= 0)".Compile<double, double>(x);
            Check("compiled piecewise at -3 and 3", piecewise(-3) == 0 && piecewise(3) == 3, $"{piecewise(-3)}, {piecewise(3)}");
            // A case computed only where it is taken is a block with locals of its own.
            // https://github.com/asc-community/AngouriMath/issues/2195
            var computedCases = "piecewise(x^2 + 1 provided x > 0, x^2 - 1) + x^2".Compile<double, double>(x);
            Check("compiled piecewise of computed cases at -3 and 3", computedCases(-3) == 17 && computedCases(3) == 19,
                $"{computedCases(-3)}, {computedCases(3)}");

            // A comparison of numbers that are not ordered has no truth value, and the connectives
            // follow Kleene's tables, in the interpreter a native build compiles to.
            // https://github.com/asc-community/AngouriMath/issues/2195
            var undecided = "x > 1 or y".Compile<Complex, bool, bool?>(x, y);
            Check("compiled (i > 1) or true, and or false", undecided(Complex.ImaginaryOne, true) == true && undecided(Complex.ImaginaryOne, false) is null,
                $"{undecided(Complex.ImaginaryOne, true)}, {undecided(Complex.ImaginaryOne, false)?.ToString() ?? "null"}");
            var underIt = "x provided x > 1".Compile<Complex, Complex>(x);
            Check("compiled x provided x > 1 at 2 and at i", underIt(2) == 2 && double.IsNaN(underIt(Complex.ImaginaryOne).Real), $"{underIt(2)}, {underIt(Complex.ImaginaryOne)}");
            // The combinatorial functions compile in both compilers.
            // https://github.com/asc-community/AngouriMath/issues/2195
            var fastBinomial = "binomial(x, 2) + fallingfactorial(x, 3) + risingfactorial(x, 2) + x!!".Compile(x);
            var linqBinomial = "binomial(x, 2) + fallingfactorial(x, 3) + risingfactorial(x, 2) + x!!".Compile<Complex, Complex>(x);
            Check("compiled binomial(x, 2) + x(x-1)(x-2) + x(x+1) + x!! at x = 5", fastBinomial.Call(5) == 10 + 60 + 30 + 15 && linqBinomial(5) == 10 + 60 + 30 + 15,
                $"{fastBinomial.Call(5)}, {linqBinomial(5)}");
            var compiledW = "lambertw(-1, x)".Compile<double, double>(x);
            CheckClose("compiled lambertw(-1, x) at x = -0.3", compiledW(-0.3), -1.7813370234216276);
            var compiledPolygamma = "polygamma(1, x) + harmonicnumber(x, 2)".Compile<double, double>(x);
            CheckClose("compiled polygamma(1, x) + harmonicnumber(x, 2) at x = 1/2", compiledPolygamma(0.5), 4.934802200544679 + 0.7101318663035472);
            var compiledCatalan = "catalannumber(x)".Compile(x);
            Check("compiled catalannumber at 5 and -1", compiledCatalan.Call(5) == 42 && compiledCatalan.Call(-1) == -0.5, $"{compiledCatalan.Call(5)}, {compiledCatalan.Call(-1)}");
            // mobius(30) = -1, prime(30) = 113, primepi(30) = 10; divisorsigma(1, 12) = 28, valuation(12, 2) = 2.
            var fastNumberTheory = "mobius(x) + prime(x) + primepi(x)".Compile(x);
            var linqNumberTheory = "divisorsigma(1, x) + valuation(x, 2)".Compile<double, double>(x);
            Check("compiled mobius(x) + prime(x) + primepi(x) at 30, divisorsigma(1, x) + valuation(x, 2) at 12",
                fastNumberTheory.Call(30) == 122 && linqNumberTheory(12) == 30, $"{fastNumberTheory.Call(30)}, {linqNumberTheory(12)}");
            // gcd(12, 18) = 6 and lcm(12, 18) = 36, and no value at 5/2.
            var fastGcd = "gcd(x, 18)".Compile(x);
            var linqLcm = "lcm(x, 18)".Compile<double, double>(x);
            Check("compiled gcd(x, 18) and lcm(x, 18) at 12 and 5/2",
                fastGcd.Call(12) == 6 && linqLcm(12) == 36 && double.IsNaN(linqLcm(2.5)), $"{fastGcd.Call(12)}, {linqLcm(12)}, {linqLcm(2.5)}");
            // 7 is a prime in [0; 10] and 3 divides 6; i is in no interval.
            var fastMembership = "iverson(x in (PP /\\ [0; 10])) + iverson(3 divides x - 1)".Compile(x);
            var linqMembership = "x in [0; 1] or 3 divides x".Compile<Complex, bool?>(x);
            Check("compiled membership and divisibility at 7, and at 6 and i",
                fastMembership.Call(7) == 2 && linqMembership(6) == true && linqMembership(Complex.ImaginaryOne) == null,
                $"{fastMembership.Call(7)}, {linqMembership(6)}, {linqMembership(Complex.ImaginaryOne)}");
            // FastExpression: a statement is its truth value, and a piecewise the case that holds.
            var fastPiecewise = "piecewise(x provided x > 0, -x)".Compile(x);
            var fastStatement = "x > 1 or x < 0".Compile(x);
            Check("FastExpression piecewise at -3 and 2, x > 1 or x < 0 at 2 and at i",
                fastPiecewise.Call(-3) == 3 && fastPiecewise.Call(2) == 2 && fastStatement.Call(2) == 1 && double.IsNaN(fastStatement.Call(Complex.ImaginaryOne).Real),
                $"{fastPiecewise.Call(-3)}, {fastPiecewise.Call(2)}, {fastStatement.Call(2)}, {fastStatement.Call(Complex.ImaginaryOne)}");

            // A matrix, which compiles to a tensor: the arithmetic on it must stay ahead-of-time
            // compilable, which GenericTensor's own expression-compiled loops are not.
            // https://github.com/asc-community/AngouriMath/issues/526
            var matrix = "[[x, 2 x], [x + 1, x^2]] * [[1, 0], [0, 1]] + 1".Compile<double, GenTensor<double, DoubleOperations>>(x);
            var at3 = matrix(3);
            Check("compiled matrix at 3", at3[0, 0] == 4 && at3[0, 1] == 7 && at3[1, 0] == 5 && at3[1, 1] == 10,
                $"[[{at3[0, 0]}, {at3[0, 1]}], [{at3[1, 0]}, {at3[1, 1]}]]");
            // Matrices taken and given as two-dimensional arrays, a matrix over a matrix by the inverse, and a power whose
            // exponent is checked to be whole, over Complex: the conversions and the elimination must stay AOT-safe too.
            var arrays = "A / B + A ^ n".Compile<Complex[,], Complex[,], Complex, Complex[,]>("A", "B", "n");
            var quotient = arrays(new Complex[,] { { 2, 0 }, { 0, 2 } }, new Complex[,] { { 1, 0 }, { 0, Complex.ImaginaryOne } }, 2);
            Check("compiled [[2, 0], [0, 2]] / [[1, 0], [0, i]] + [[2, 0], [0, 2]] ^ 2",
                quotient[0, 0] == 6 && quotient[0, 1] == 0 && quotient[1, 0] == 0 && quotient[1, 1] == new Complex(4, -2),
                $"[[{quotient[0, 0]}, {quotient[0, 1]}], [{quotient[1, 0]}, {quotient[1, 1]}]]");
            // A function of a matrix argument is the function of each entry, through a lambda nested in the tree, and of a
            // vector taken as a one-dimensional array abs is its norm: both must stay AOT-safe.
            var entries = "exp(A) + abs(A) + [[1, 0], [0, 1]]".Compile<Complex[,], Complex[,]>("A");
            var mapped = entries(new Complex[,] { { 0, Complex.ImaginaryOne }, { -1, 2 } });
            Check("compiled exp(A) + abs(A) + I at [[0, i], [-1, 2]]",
                mapped[0, 0] == 2 && Complex.Abs(mapped[0, 1] - (Complex.Exp(Complex.ImaginaryOne) + 1)) < 1e-12
                    && Math.Abs(mapped[1, 0].Real - (Math.Exp(-1) + 1)) < 1e-12 && Math.Abs(mapped[1, 1].Real - (Math.Exp(2) + 3)) < 1e-12,
                $"[[{mapped[0, 0]}, {mapped[0, 1]}], [{mapped[1, 0]}, {mapped[1, 1]}]]");
            var norm = "abs(v) * sin(v)".Compile<double[], double[]>("v")(new double[] { 3, -4 });
            Check("compiled abs(v) * sin(v) at [3, -4]",
                norm.Length == 2 && Math.Abs(norm[0] - 5 * Math.Sin(3)) < 1e-12 && Math.Abs(norm[1] - 5 * Math.Sin(-4)) < 1e-12,
                string.Join(", ", norm));
        }

        // An answer and what the proof kernel says about it, as text: in no runtime may one of them be another one.
        // https://github.com/asc-community/AngouriMath/issues/2766
        private static void CheckedAnswers()
        {
            Section("Checked answers");

            CheckText("a x = b", "a*x = b".ToEntity().SolveChecked("x"),
                "{ b / a }\nProvedInPart: for all real a, b with a != 0, the real roots of a*x - b = 0 are exactly: b/a\n  not covered: a = 0: a is the highest coefficient of a*x - b");
            CheckText("x^2 + 1 = 0 over C", "x^2 + 1 = 0".ToEntity().SolveChecked("x", Core.Domain.Complex),
                "{ i, -i }\nProved: the complex roots of x^2 + 1 = 0 are exactly: 0 + sqrt(-1); 0 - sqrt(-1)");
            CheckText("the antiderivative of 1/x", "1/x".ToEntity().IntegrateChecked("x"),
                "ln(abs(x)) + C\nProved: for every real x for which F = ln(sqrt(x*x)), its derivative F' by the rules and f = 1/x have a value: F' = f");
            CheckText("the integral of ln(x) from 1 to e", AnswerCheck.IsDefiniteIntegral("ln(x)", "x", 1, "e", 1), "Proved: the integral of ln(x) from 1 to exp(1) is 1");
            CheckText("ln(e^x)", "ln(e^x)".ToEntity().SimplifyChecked(), "x\nProved: for every real x for which both sides have a value: ln(exp(x)) = x");
            CheckText("a wrong solution", AnswerCheck.AreAllRealRoots("x^2 = 2", "x", "{ 3/2, -3/2 }"), "REFUTED, do not use this answer: 3/2 is not a root\n  what is false: the real roots of x^2 - 2 = 0 are exactly: 3/2; -3/2");
        }

        private static void CheckText(string what, object actual, string expected) => Check(what, $"{actual}" == expected, $"{actual}");
    }
}
