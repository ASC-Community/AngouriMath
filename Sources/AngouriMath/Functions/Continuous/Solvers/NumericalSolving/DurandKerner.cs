//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System;
using AngouriMath.Core.Multithreading;
using PeterO.Numbers;
using static AngouriMath.Entity.Number;

namespace AngouriMath.Functions.Algebra.NumericalSolving
{
    /// <summary>
    /// Every root of a square-free polynomial with whole coefficients, to the working precision,
    /// by the Durand–Kerner iteration: each approximation moves by <c>p(z_i) / prod_{j != i}
    /// (z_i - z_j)</c>, which is Newton's step for the root it is nearest once the others are
    /// close to theirs, so the iteration converges to all the roots at once and quadratically at
    /// the end.
    /// </summary>
    /// <remarks>
    /// <para>
    /// All the roots or none: a sum over the roots of a polynomial that is missing one is a wrong
    /// answer, so where the iteration does not settle, or settles on two approximations too close
    /// to tell apart, there is no answer. A square-free polynomial has no repeated root, so two
    /// approximations that close mean the iteration has not separated them.
    /// </para>
    /// <para>
    /// The coefficients are real, so the non-real roots come in conjugate pairs, and a root whose
    /// imaginary part is smaller than half the separation that was checked is real: were it not,
    /// it and its conjugate would be closer together than that. It is written as a real number
    /// then, rather than as one with an imaginary part of <c>1e-110</c> that no root has.
    /// </para>
    /// <a href="https://github.com/asc-community/AngouriMath/issues/1285">#1285</a>
    /// </remarks>
    internal static class DurandKerner
    {
        /// <summary>Digits carried beyond the working precision, and dropped at the end.</summary>
        private const int GuardDigits = 10;

        /// <summary>
        /// The most digits carried beyond the working precision, where the steps come to rest above the tolerance
        /// with <see cref="GuardDigits"/>.
        /// </summary>
        /// <remarks>
        /// A step is <c>p(z) / prod (z - z_j)</c>, and near a root <c>p(z)</c> is what is left of terms that cancel, so it
        /// is known to the digits carried less those that cancel, and is then divided by a product of distances that is
        /// small where roots are close together. For <c>((((4 - x)^2 - x)^2 - x)^2 - x)^2 - x</c>, of degree 16 with
        /// sixteen real roots between 2 and 7.3, the steps came to rest at <c>1.7 10^-99</c> with ten digits beyond the
        /// hundred, above the <c>1.7 10^-102</c> asked for, and the thousand sweeps ended with no answer.
        /// </remarks>
        private const int MostGuardDigits = 640;

        /// <summary>
        /// How many sweeps in a row may leave the largest step no smaller than it has been, once it is below
        /// <c>10^-20</c> of the radius, or <c>10^(-digits / 4)</c> where that is more, before the steps are taken to
        /// have come to rest. Close to simple roots the step is squared at every sweep, and near a repeated root it is
        /// still a fixed part smaller, so a step that does not shrink there is the rounding of the values it is made of.
        /// </summary>
        private const int SweepsAtRest = 3;

        /// <summary>
        /// The highest degree <see cref="RootsOf(Entity, Entity.Variable, EContext)"/> takes. Each
        /// sweep costs the square of the degree, and from where the iteration settles in doubles a
        /// few sweeps settle it. It was
        /// <see cref="IntegerPolynomial.MaxDegree"/>, 32, which an equation in sines and cosines whose
        /// slopes have a common denominator of 9 passes: <c>3 sin(17x/9 + 3) + 2 sin(-11x/9 + pi/3) = 0</c>
        /// is of degree 34 in <c>e^(i x/9)</c>.
        /// </summary>
        internal const int MaxDegree = 64;

        /// <summary>How many sweeps over all the roots before the iteration is taken not to settle.</summary>
        private const int MaxSweeps = 1000;

        /// <summary>
        /// The roots of <paramref name="squareFree"/>, which has degree at least one and no repeated
        /// root, at the precision of <paramref name="context"/>; <see langword="null"/> where they
        /// are not settled.
        /// </summary>
        internal static IReadOnlyList<Complex>? Roots(IntegerPolynomial squareFree, EContext context)
        {
            var degree = squareFree.Degree;
            if (degree < 1)
                return null;
            var coefficients = new EDecimal[degree + 1];
            for (var i = 0; i <= degree; i++)
                coefficients[i] = EDecimal.FromEInteger(squareFree[i]);
            // Distinct to half the working precision, which a square-free polynomial's roots are
            // unless the iteration has not separated two of them.
            return Roots(_ => (coefficients, null), context, context.Precision.ToInt32Checked() / 2, exact: true, out _);
        }

        /// <summary>
        /// The roots of <paramref name="polynomial"/> in <paramref name="w"/> at the precision of
        /// <paramref name="context"/>, where it is a polynomial whose coefficients are constants and
        /// not all of them rational: real ones, <c>x^5 - sqrt(2) x + 1</c> or <c>x^5 + pi</c>, or
        /// complex ones, <c>e^i x^18 - x^11 - x^9 - x^7 + e^(-i)</c>; <see langword="null"/> otherwise,
        /// and where they are not settled. Negative powers of <paramref name="w"/> are cleared by the
        /// least of them, which adds no root, since that leaves a constant term that is not zero.
        /// </summary>
        /// <remarks>
        /// <para>
        /// The coefficients are known to the working precision and not exactly, so a repeated root
        /// cannot be told from a cluster: perturbed by an error of <c>10^-digits</c>, a root of
        /// multiplicity <c>m</c> splits into <c>m</c> approximations about <c>10^(-digits / m)</c>
        /// apart, and they move by about that much when the coefficients are known to twice the
        /// digits, where a simple root moves by about <c>10^-digits</c>. So the roots are found
        /// with the coefficients at the working precision and found again with them at twice it,
        /// and they are answered only where every approximation is more than
        /// <c>10^(-digits / 4)</c> from the others, which a double or triple root's are not, and
        /// moved by less than <c>10^(-digits / 2)</c>, which a root of higher multiplicity's do
        /// not. And a coefficient smaller than the largest by more than half the digits may be a
        /// zero that was not simplified to one, which as the leading coefficient would put roots
        /// beyond any bound, so it answers nothing then.
        /// </para>
        /// <para>
        /// The approximations were held <c>10^(-digits / (2 n))</c> apart for a polynomial of degree
        /// <c>n</c> before, as though every root could be of multiplicity <c>n</c>, which at degree 32
        /// asked for a tenth, more than two roots on the unit circle are often apart.
        /// </para>
        /// <para>
        /// Where the steps come to rest above the tolerance, they are made with more digits, and so are the
        /// coefficients: see <see cref="MostGuardDigits"/>.
        /// </para>
        /// <para>
        /// A polynomial whose coefficients are complex numbers with rational parts is asked of the
        /// exact route first, which squares it into one with rational coefficients, and comes here
        /// where that is past the degree it takes. One whose coefficients
        /// are complex and not exact, which is what an equation in sines and cosines becomes in
        /// <c>t = e^(i u x)</c>, was left to Newton's method, which is started from finitely many
        /// points and answered the roots it found as though they were all:
        /// <c>cos(3x/2 + 1) - cos(x/3) = 1/2</c> is of degree 18 in <c>t = e^(i x/6)</c>, and came
        /// back with 8 of its 18 roots.
        /// https://github.com/asc-community/AngouriMath/issues/2888
        /// </para>
        /// </remarks>
        internal static IReadOnlyList<Complex>? RootsOf(Entity polynomial, Entity.Variable w, EContext context)
            => RootsOf(polynomial, w, context, out _);

        /// <summary>
        /// <see cref="RootsOf(Entity, Entity.Variable, EContext)"/>, and whether it answered nothing
        /// because two approximations would not come apart, as those of a repeated root do not: no
        /// search can then tell how many roots there are from where they are.
        /// </summary>
        internal static IReadOnlyList<Complex>? RootsOf(Entity polynomial, Entity.Variable w, EContext context, out bool clustered)
        {
            clustered = false;
            var asWritten = !TryGetMonomials(polynomial, w, out var monomials, out var zeroExcluded);
            if (asWritten)
                monomials = MonomialsAsWritten(polynomial, w);
            if (monomials is null)
                return null;
            var digits = context.Precision.ToInt32Checked();
            // Rational coefficients are the exact route's, up to the degree it takes: x^41 + 6x + 1 = 0
            // is past it, and Newton's method answered the one real root of its 41.
            if (Coefficients(monomials, digits, zeroExcluded) is not var (real, imaginary, exact)
                || exact && imaginary is null && real.Length - 1 <= IntegerPolynomial.MaxDegree)
                return null;
            // The coefficients to that many digits, where they are of the same polynomial still.
            (EDecimal[] Real, EDecimal[]? Imaginary)? To(int precision)
            {
                using var _ = MathS.Settings.DecimalPrecisionContext.Set(context.WithPrecision(precision));
                return Coefficients(monomials, precision, zeroExcluded) is var (re, im, _)
                    && re.Length == real.Length && (im is null) == (imaginary is null) ? (re, im) : null;
            }
            if (To(2 * digits) is not var (realRefined, imaginaryRefined))
                return null;
            // The solver asks the same polynomial of each of its spellings, and a polynomial the
            // iteration does not settle cost a quarter of a second each time: sin(3x) + cos(x/2 + pi/4) = 0,
            // with a double root in t = e^(i x/2), asked it some seventy times. What it answers depends on
            // the coefficients and the precision alone.
            var key = Key(context, realRefined, imaginaryRefined);
            var asked = answered ??= new Dictionary<string, (IReadOnlyList<Complex>?, bool)>();
            if (asked.TryGetValue(key, out var earlier))
            {
                clustered = earlier.Clustered && !asWritten;
                return earlier.Roots;
            }
            var roots = Roots(precision => precision == digits ? (real, imaginary) : precision == 2 * digits ? (realRefined, imaginaryRefined) : To(precision),
                context, digits / 4, exact: false, out clustered);
            if (asked.Count >= AnsweredKept)
            {
                asked.Clear();
                anyClustered = false;
            }
            asked[key] = (roots, clustered);
            if (clustered)
                anyClustered = true;
            // The caller leaves a cluster unsolved. One read as it is written was not read before, and the search can find its roots.
            clustered &= !asWritten;
            return roots;
        }

        /// <summary>
        /// Whether <see cref="RootsOf(Entity, Entity.Variable, EContext, out bool)"/> has already
        /// answered nothing for <paramref name="polynomial"/> on this thread because its roots would
        /// not come apart. Asks nothing of the coefficients until it has answered so for some
        /// polynomial.
        /// </summary>
        internal static bool IsKnownToCluster(Entity polynomial, Entity.Variable w, EContext context)
        {
            if (!anyClustered || answered is not { } asked
                || !TryGetMonomials(polynomial, w, out var monomials, out var zeroExcluded))
                return false;
            var finer = context.WithPrecision(2 * context.Precision.ToInt32Checked());
            (EDecimal[] Real, EDecimal[]? Imaginary, bool Exact)? refined;
            using (MathS.Settings.DecimalPrecisionContext.Set(finer))
                refined = Coefficients(monomials, finer.Precision.ToInt32Checked(), zeroExcluded);
            return refined is var (real, imaginary, _)
                   && asked.TryGetValue(Key(context, real, imaginary), out var earlier) && earlier.Clustered;
        }

        /// <summary>The key of <see cref="answered"/> for these coefficients to twice the precision of <paramref name="context"/>.</summary>
        private static string Key(EContext context, EDecimal[] real, EDecimal[]? imaginary)
        {
            var key = new System.Text.StringBuilder().Append(context.Precision).Append(';').Append(context.EMin).Append(';').Append(context.EMax);
            for (var i = 0; i < real.Length; i++)
                key.Append(';').Append(real[i]).Append(',').Append(imaginary?[i]);
            return key.ToString();
        }

        /// <summary>Whether any of <see cref="answered"/> on this thread is a cluster.</summary>
        [ThreadStatic] private static bool anyClustered;

        /// <summary>How many of <see cref="answered"/> are kept before they are all let go.</summary>
        private const int AnsweredKept = 64;

        /// <summary>
        /// What <see cref="RootsOf(Entity, Entity.Variable, EContext, out bool)"/> answered on this
        /// thread, by the precision and the coefficients to twice it.
        /// </summary>
        [ThreadStatic] private static Dictionary<string, (IReadOnlyList<Complex>? Roots, bool Clustered)>? answered;

        /// <summary>
        /// The monomials of <paramref name="polynomial"/> in <paramref name="w"/>, by power. Where
        /// its expansion holds only provided <c>not w = 0</c>, as it does where a power of
        /// <paramref name="w"/> met its reciprocal, they are those of what is provided, and
        /// <paramref name="zeroExcluded"/> says that 0 is no root whatever they say:
        /// <c>t^17 (t^17 e^(-2i) + t^(-17) e^(2i)) + 1</c> is read so, where it was not read at all.
        /// </summary>
        internal static bool TryGetMonomials(Entity polynomial, Entity.Variable w,
            [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Dictionary<EInteger, Entity>? monomials, out bool zeroExcluded)
        {
            zeroExcluded = false;
            if (TreeAnalyzer.TryGetPolynomial(polynomial, w, out monomials))
                return true;
            if (polynomial.Expand() is Entity.Providedf(var provided, Entity.Notf(Entity.Equalsf(var left, var right)))
                && (left == w && right is Integer { IsZero: true } || right == w && left is Integer { IsZero: true })
                && TreeAnalyzer.TryGetPolynomial(provided, w, out monomials))
            {
                zeroExcluded = true;
                return true;
            }
            return false;
        }

        /// <summary>
        /// The monomials of <paramref name="polynomial"/> in <paramref name="w"/>, by power, multiplied out over the
        /// rationals with each other constant in it as a name, so that like terms are gathered at each step;
        /// <see langword="null"/> where it is not written with sums, products, whole powers and finite constants alone, or is
        /// past what a <see cref="Functions.MultivariatePolynomial"/> holds.
        /// </summary>
        /// <remarks>
        /// For one with more terms than an expansion may have: that of <c>((((sqrt(2) - x)^2 - x)^2 - x)^2 - x)^2 - x</c> is
        /// refused before like terms are gathered, though gathered they are seventeen, and Newton's method answered 14 of its
        /// 16 roots.
        /// </remarks>
        internal static Dictionary<EInteger, Entity>? MonomialsAsWritten(Entity polynomial, Entity.Variable w)
        {
            var names = new Dictionary<Entity, Entity.Variable>();
            // Asked first, since a constant is evaluated to be named.
            if (!IsWrittenAsAPolynomial(polynomial, w) || Named(polynomial) is not { } named)
                return null;
            var indices = new Dictionary<Entity.Variable, int> { [w] = 0 };
            foreach (var name in names.Values)
                indices[name] = indices.Count;
            if (Functions.MultivariatePolynomial.TryParse(named, indices, Functions.MultivariatePolynomial.MaxVariables,
                    Functions.MultivariatePolynomial.MaxIntermediateTerms) is not { } read)
                return null;
            var variables = indices.OrderBy(pair => pair.Value).Select(pair => pair.Key).ToList();
            var monomials = new Dictionary<EInteger, Entity>();
            foreach (var coefficient in read.CoefficientsIn(0))
            {
                var written = coefficient.Value.ToEntity(variables);
                foreach (var name in names)
                    written = written.Substitute(name.Value, name.Key);
                monomials[EInteger.FromInt32(coefficient.Key)] = written;
            }
            return monomials.Count == 0 ? null : monomials;

            Entity? Named(Entity node)
            {
                if (node is Rational || node == w)
                    return node;
                if (!node.ContainsNode(w))
                {
                    if (node.Vars.Count > 0 || node.Evaled is not Complex { IsFinite: true })
                        return null;
                    if (!names.TryGetValue(node, out var name))
                        names[node] = name = Entity.Variable.CreateTemp(names.Values.Append(w));
                    return name;
                }
                return node switch
                {
                    Entity.Sumf(var left, var right) => Named(left) is { } a && Named(right) is { } b ? a + b : null,
                    Entity.Minusf(var left, var right) => Named(left) is { } a && Named(right) is { } b ? a - b : null,
                    Entity.Mulf(var left, var right) => Named(left) is { } a && Named(right) is { } b ? a * b : null,
                    Entity.Divf(var dividend, Rational divisor) => !divisor.IsZero && Named(dividend) is { } a ? a / divisor : null,
                    Entity.Divf(var dividend, var divisor) => !divisor.ContainsNode(w) && Named(dividend) is { } a && Named(1 / divisor) is { } b ? a * b : null,
                    Entity.Powf(var @base, Integer { EInteger.Sign: > 0 } exponent) => Named(@base) is { } a ? a.Pow(exponent) : null,
                    _ => null
                };
            }
        }

        /// <summary>
        /// Whether <paramref name="expression"/> is written as a polynomial in <paramref name="w"/>, with sums, products and
        /// whole powers of it and quotients by what it is not in, whatever its degree and its coefficients.
        /// </summary>
        private static bool IsWrittenAsAPolynomial(Entity expression, Entity.Variable w)
            => !expression.ContainsNode(w) || expression switch
            {
                Entity.Variable => true,
                Entity.Sumf(var left, var right) => IsWrittenAsAPolynomial(left, w) && IsWrittenAsAPolynomial(right, w),
                Entity.Minusf(var left, var right) => IsWrittenAsAPolynomial(left, w) && IsWrittenAsAPolynomial(right, w),
                Entity.Mulf(var left, var right) => IsWrittenAsAPolynomial(left, w) && IsWrittenAsAPolynomial(right, w),
                Entity.Divf(var dividend, var divisor) => !divisor.ContainsNode(w) && IsWrittenAsAPolynomial(dividend, w),
                Entity.Powf(var @base, Integer { EInteger.Sign: > 0 }) => IsWrittenAsAPolynomial(@base, w),
                _ => false
            };

        /// <summary>
        /// The coefficients of the polynomial with the <paramref name="monomials"/>, evaluated at
        /// the precision in force, lowest power first and from the least power there is, or from
        /// the power 0 where that is less and 0 is not <paramref name="zeroExcluded"/>, and the
        /// imaginary parts <see langword="null"/> where every one is real; whether each is a complex
        /// number with rational parts. <see langword="null"/> where one is not a finite number, the
        /// degree is not at least one, or one is smaller than the largest by more than half the
        /// <paramref name="digits"/>.
        /// </summary>
        private static (EDecimal[] Real, EDecimal[]? Imaginary, bool Exact)? Coefficients(Dictionary<EInteger, Entity> monomials, int digits, bool zeroExcluded)
        {
            var values = new Dictionary<EInteger, (EDecimal Re, EDecimal Im)>();
            var exact = true;
            var nonReal = false;
            foreach (var monomial in monomials)
            {
                if (monomial.Key.Abs().CompareTo(MaxDegree) > 0
                    || monomial.Value.Vars.Count > 0
                    || monomial.Value.EvalNumerical() is not Complex { RealPart.EDecimal: { IsFinite: true } re, ImaginaryPart.EDecimal: { IsFinite: true } im })
                    return null;
                exact &= monomial.Value.InnerSimplified is Complex { RealPart: Rational, ImaginaryPart: Rational };
                if (!re.IsZero || !im.IsZero)
                {
                    values[monomial.Key] = (re, im);
                    nonReal |= !im.IsZero;
                }
            }
            if (values.Count == 0)
                return null;
            var lowest = values.Keys.Aggregate(static (min, k) => k.CompareTo(min) < 0 ? k : min);
            if (lowest.Sign > 0 && !zeroExcluded)
                lowest = EInteger.Zero;
            var highest = values.Keys.Aggregate(static (max, k) => k.CompareTo(max) > 0 ? k : max);
            if (highest.Subtract(lowest).CompareTo(MaxDegree) > 0)
                return null;
            var degree = highest.Subtract(lowest).ToInt32Checked();
            if (degree < 1)
                return null;
            var largest = values.Values.Aggregate(EDecimal.Zero, static (max, c) => EDecimal.Max(max, Size(c.Re, c.Im)));
            var smallest = largest.Multiply(EDecimal.Create(EInteger.One, EInteger.FromInt32(-(digits / 2))), EContext.ForPrecision(digits));
            if (values.Values.Any(c => Size(c.Re, c.Im).CompareTo(smallest) < 0))
                return null;
            var real = new EDecimal[degree + 1];
            var imaginary = nonReal ? new EDecimal[degree + 1] : null;
            for (var i = 0; i <= degree; i++)
            {
                var (re, im) = values.TryGetValue(lowest.Add(i), out var c) ? c : (EDecimal.Zero, EDecimal.Zero);
                real[i] = re;
                if (imaginary is not null)
                    imaginary[i] = im;
            }
            return (real, imaginary, exact);
        }

        /// <summary>
        /// <c>|re| + |im|</c>, which is within a factor of <c>sqrt(2)</c> of the modulus and is
        /// formed exactly.
        /// </summary>
        private static EDecimal Size(EDecimal re, EDecimal im) => re.Abs().Add(im.Abs());

        /// <summary>
        /// The roots of the polynomial whose coefficients, lowest power first, <paramref name="coefficients"/> gives to a
        /// number of digits, the parts of them and the imaginary ones <see langword="null"/> where they are real, at the
        /// precision of <paramref name="context"/>, each approximation at least <c>10^-separationDigits</c> of the size of
        /// the roots from the others; <see langword="null"/> where they are not settled, or not that far apart, which is
        /// <paramref name="clustered"/>. Where the coefficients are not <paramref name="exact"/>, the roots are settled with
        /// them to twice the precision as well, started from where they settled, and answered as they are there; and where one
        /// moved by more than half the working digits it is one of a cluster too.
        /// </summary>
        /// <remarks>
        /// Solved for <c>w = z / 10^e</c>, with <c>10^e</c> the size of the roots, so that the
        /// iteration below meets roots of about unit size whatever theirs is. Its starting circle,
        /// the tolerance it settles to and the separation it holds the roots to are in absolute
        /// terms, and a polynomial whose roots were all within <c>10^-12</c> of zero was started
        /// <c>10^12</c> times as far out as they are and did not settle; with roots within
        /// <c>10^-30</c>, the products the step divides by passed below the context's exponent
        /// range and every root came out NaN. The system solved for the parts of x in
        /// <c>(1 + i) + 2x - 3x^2 + x|3 - x| = 0</c> with x written as <c>10^12 x</c> kept one root
        /// of its two. The scaling is by a power of ten, which is exact.
        /// </remarks>
        private static IReadOnlyList<Complex>? Roots(Func<int, (EDecimal[] Real, EDecimal[]? Imaginary)?> coefficients, EContext context,
            int separationDigits, bool exact, out bool clustered)
        {
            clustered = false;
            if (coefficients(context.Precision.ToInt32Checked()) is not var (real, imaginary))
                return null;
            var exponent = ExponentOfTheRoots(real, imaginary);
            if (exponent == 0)
                return RootsOfUnitSize(coefficients, context, separationDigits, exact, out clustered);
            // p(10^e w) has the coefficients c_k 10^(e k).
            EDecimal[]? Scaled(EDecimal[]? coefficients)
            {
                if (coefficients is null)
                    return null;
                var scaled = new EDecimal[coefficients.Length];
                for (var k = 0; k < coefficients.Length; k++)
                    scaled[k] = coefficients[k].ScaleByPowerOfTen(EInteger.FromInt64(exponent * k));
                return scaled;
            }
            if (RootsOfUnitSize(precision => coefficients(precision) is var (re, im) ? (Scaled(re)!, Scaled(im)) : null,
                    context, separationDigits, exact, out clustered) is not { } roots)
                return null;
            var power = EInteger.FromInt64(exponent);
            var back = new List<Complex>(roots.Count);
            foreach (var root in roots)
                back.Add(AsARoot(
                    root.RealPart.EDecimal.ScaleByPowerOfTen(power).RoundToPrecision(context),
                    root.ImaginaryPart.EDecimal.ScaleByPowerOfTen(power).RoundToPrecision(context)));
            return back;
        }

        /// <summary>A root with these parts, neither of them read as a residual of cancellation.</summary>
        /// <remarks>
        /// A root is a value the iteration has settled to the working precision of its own size,
        /// not what is left of a difference. Made at the unit scale, a number smaller than half the
        /// working digits is taken for such a residual and rounded onto 0: the root 3.3e-91 of
        /// <c>x^5 - 3e-60 x + 1e-150</c>, beside four of size 1.3e-15, came out 0, where the
        /// polynomial is 1e-150, and 0 was answered as a root. An imaginary part too small to be one
        /// is already 0.
        /// </remarks>
        private static Complex AsARoot(EDecimal real, EDecimal imaginary)
            => Complex.CreateAtScales(real, imaginary, EDecimal.Zero, EDecimal.Zero);

        /// <summary>
        /// The power of ten nearest below Fujiwara's bound on the roots of the polynomial with
        /// the coefficients <paramref name="real"/> + i <paramref name="imaginary"/>, <c>2 max_k |a_(n-k) / a_n|^(1/k)</c> with <c>a_0</c>
        /// halved, read off the coefficients' decimal logarithms so that no quotient of them is
        /// formed; 0 where the polynomial has only its leading term.
        /// </summary>
        private static long ExponentOfTheRoots(EDecimal[] real, EDecimal[]? imaginary)
            => Log10OfTheBound(real, imaginary) is var log && double.IsNegativeInfinity(log) ? 0 : (long)Math.Floor(log);

        /// <summary>
        /// The decimal logarithm of the bound of <see cref="ExponentOfTheRoots"/>, negative infinity where the
        /// polynomial has only its leading term.
        /// </summary>
        private static double Log10OfTheBound(EDecimal[] real, EDecimal[]? imaginary)
        {
            var degree = real.Length - 1;
            var lead = Log10OfModulus(real[degree], imaginary?[degree]);
            var largest = double.NegativeInfinity;
            for (var k = 1; k <= degree; k++)
            {
                if (real[degree - k].IsZero && (imaginary is null || imaginary[degree - k].IsZero))
                    continue;
                var log = Log10OfModulus(real[degree - k], imaginary?[degree - k]) - lead - (k == degree ? Math.Log10(2) : 0);
                largest = Math.Max(largest, log / k);
            }
            return largest + Math.Log10(2);
        }

        /// <summary>
        /// The decimal logarithm of <c>|re + i im|</c>, <c>|re|</c> where <paramref name="im"/> is
        /// <see langword="null"/>, to about a double's precision, for any exponent.
        /// </summary>
        private static double Log10OfModulus(EDecimal re, EDecimal? im)
        {
            if (im is null || im.IsZero)
                return Log10OfModulus(re);
            if (re.IsZero)
                return Log10OfModulus(im);
            var (a, b) = (Log10OfModulus(re), Log10OfModulus(im));
            var (larger, smaller) = a >= b ? (a, b) : (b, a);
            return larger + 0.5 * Math.Log10(1 + Math.Pow(10, 2 * (smaller - larger)));
        }

        /// <summary>The decimal logarithm of <c>|value|</c>, to about a double's precision, for any exponent.</summary>
        private static double Log10OfModulus(EDecimal value)
        {
            var rounded = value.Abs().RoundToPrecision(EContext.ForPrecision(17));
            return Math.Log10(EDecimal.FromEInteger(rounded.Mantissa).ToDouble()) + EDecimal.FromEInteger(rounded.Exponent).ToDouble();
        }

        /// <summary>
        /// <see cref="Roots(Func{int, ValueTuple{EDecimal[], EDecimal[]}?}, EContext, int, bool, out bool)"/>, for roots of
        /// about unit size.
        /// </summary>
        private static IReadOnlyList<Complex>? RootsOfUnitSize(Func<int, (EDecimal[] Real, EDecimal[]? Imaginary)?> coefficients, EContext context,
            int separationDigits, bool exact, out bool clustered)
        {
            clustered = false;
            var digits = context.Precision.ToInt32Checked();
            if (coefficients(digits) is not var (real, imaginary))
                return null;
            var degree = real.Length - 1;
            var work = context.WithPrecision(digits + GuardDigits);
            var (monic, monicIm) = Monic(real, imaginary, work);

            // Cauchy's bound: every root is within 1 + max |a_i / a_n| of zero. The approximations
            // start spread round that circle, turned off the axes so that no two start as a
            // conjugate pair or on a line of symmetry the iteration cannot leave.
            var radius = EDecimal.One;
            // |re| + |im| is at least the modulus, so the circle bounds the roots all the same.
            for (var i = 0; i < degree; i++)
                radius = EDecimal.Max(radius, EDecimal.One.Add(Size(monic[i], monicIm?[i] ?? EDecimal.Zero), work));
            var r = radius.ToDouble();
            // Far outside the roots a step takes a degree-th of the way in, so a circle of radius r is some n ln(r) sweeps
            // from them, and Cauchy's bound grows with the coefficients: those of a polynomial of degree 64 with its roots
            // near 1 reach 10^18, which is past the sweeps there are. Fujiwara's bound is within a factor of 2 n of the
            // farthest root, so its circle is the one where the other was not enough, or cannot be.
            var closer = Math.Min(r, Math.Pow(10, Log10OfTheBound(real, imaginary)));
            var re = new EDecimal[degree];
            var im = new EDecimal[degree];
            void StartFrom(double circle)
            {
                for (var i = 0; i < degree; i++)
                {
                    var angle = 2 * Math.PI * i / degree + 0.4;
                    re[i] = EDecimal.FromDouble(circle * Math.Cos(angle));
                    im[i] = EDecimal.FromDouble(circle * Math.Sin(angle));
                }
            }
            // Started where the iteration settles in doubles, the sweeps at the working precision are
            // a few, each doubling the digits, where from the circle they were some fifty at degree 30.
            if ((SettledInDoubles(monic, monicIm, r, evenAtRest: false) ?? SettledInDoubles(monic, monicIm, closer, evenAtRest: true)) is { } start)
                for (var i = 0; i < degree; i++)
                    (re[i], im[i]) = (EDecimal.FromDouble(start[i].Real), EDecimal.FromDouble(start[i].Imaginary));
            else
                StartFrom(degree * Math.Log(r) > MaxSweeps / 2 ? closer : r);

            // Two approximations that come within the separation are taken apart no further: the
            // answer would be refused for them, and those of a repeated root only crawl, a sweep a
            // digit, so that the iteration spent its thousand sweeps on them before it stopped.
            var separation = EDecimal.Create(EInteger.One, EInteger.FromInt32(-separationDigits));
            var near = radius.ScaleByPowerOfTen(-Math.Min(20, digits / 4));
            for (var guard = GuardDigits; ;)
            {
                var ended = Settle(monic, monicIm, re, im, Tolerance(digits), separation, near, work, out var rest);
                if (ended is Settling.Settled && !exact)
                {
                    if (coefficients(guard == GuardDigits ? 2 * digits : 2 * digits + guard) is not var (finerReal, finerImaginary))
                        return null;
                    // Settled again from where they are with the coefficients to the finer precision,
                    // each approximation goes on to the root it is nearest; a simple root's moves by
                    // about the error of the coarser coefficients, and one of a cluster's by far more.
                    var finerWork = context.WithPrecision(2 * digits + guard);
                    var (finerMonic, finerMonicIm) = Monic(finerReal, finerImaginary, finerWork);
                    var finerRe = (EDecimal[])re.Clone();
                    var finerIm = (EDecimal[])im.Clone();
                    ended = Settle(finerMonic, finerMonicIm, finerRe, finerIm, Tolerance(2 * digits), separation, near, finerWork, out rest);
                    if (ended is Settling.Settled)
                    {
                        var moved = EDecimal.Create(EInteger.One, EInteger.FromInt32(-(digits / 2))).Multiply(radius, work);
                        for (var i = 0; i < degree; i++)
                            if (finerRe[i].Subtract(re[i], finerWork).Abs().Add(finerIm[i].Subtract(im[i], finerWork).Abs(), finerWork).CompareTo(moved) > 0)
                            {
                                clustered = true;
                                return null;
                            }
                        (re, im) = (finerRe, finerIm);
                    }
                    else if (rest is not null)
                        rest = rest.Multiply(EDecimal.Create(EInteger.One, EInteger.FromInt32(digits)), work);
                }
                if (ended is Settling.Settled)
                    break;
                clustered = ended is Settling.Clustered;
                if (clustered || guard >= MostGuardDigits)
                    return null;
                // As many digits more as the steps came to rest above the tolerance, from where they did.
                if (rest is not null)
                    guard = (int)Math.Min(MostGuardDigits, guard + GuardDigits + Math.Ceiling(Log10OfModulus(rest) - Log10OfModulus(Tolerance(digits))));
                else
                {
                    guard = Math.Min(MostGuardDigits, 4 * guard);
                    StartFrom(closer);
                }
                if (coefficients(digits + guard) is not var (carried, carriedImaginary))
                    return null;
                work = context.WithPrecision(digits + guard);
                (monic, monicIm) = Monic(carried, carriedImaginary, work);
            }

            // Below which a step is one of rounding, to that many digits.
            EDecimal Tolerance(int digits) => EDecimal.Create(EInteger.One, EInteger.FromInt32(-(digits + 2))).Multiply(radius, work);

            var half = separation.Divide(EDecimal.FromInt32(2), work);
            var roots = new List<Complex>(degree);
            (EDecimal[] Real, EDecimal[]? Imaginary)? finest = null;
            for (var i = 0; i < degree; i++)
            {
                // Only real coefficients pair a non-real root with its conjugate.
                var (rootRe, rootIm) = (re[i], imaginary is null && im[i].Abs().CompareTo(half) < 0 ? EDecimal.Zero : im[i]);
                if (IsFarBelow(rootRe, rootIm) || IsFarBelow(rootIm, rootRe))
                    (rootRe, rootIm) = OnAnAxis(rootRe, rootIm);
                roots.Add(AsARoot(rootRe.RoundToPrecision(context), rootIm.RoundToPrecision(context)));
            }
            return roots;

            bool IsFarBelow(EDecimal part, EDecimal other)
                => !part.IsZero && part.Abs().CompareTo(other.Abs().ScaleByPowerOfTen(-(digits / 2))) < 0;

            // A root of which one part is far below the other, with that part 0 where it is less than the error of the root when
            // the coefficients are known to four times the digits: 1 + 1.2 10^-220 i, which is 1, was no root over the reals. The
            // error is that of p(z), 10^-precision of the size of its terms, over p'(z). One that is not, as of 1 + 10^-40 i, stays.
            (EDecimal, EDecimal) OnAnAxis(EDecimal a, EDecimal b)
            {
                if ((finest ??= coefficients(4 * digits)) is not var (finestReal, finestImaginary))
                    return (a, b);
                var precise = context.WithPrecision(4 * digits);
                var (zRe, zIm) = (a, b);
                for (var step = 0; step < 10; step++)
                {
                    var (pRe, pIm, dRe, dIm, size) = (EDecimal.Zero, EDecimal.Zero, EDecimal.Zero, EDecimal.Zero, EDecimal.Zero);
                    var modulus = Size(zRe, zIm).RoundToPrecision(EContext.ForPrecision(20));
                    for (var k = degree; k >= 0; k--)
                    {
                        (dRe, dIm) = Times(dRe, dIm, zRe, zIm, precise);
                        (dRe, dIm) = (dRe.Add(pRe, precise), dIm.Add(pIm, precise));
                        (pRe, pIm) = Times(pRe, pIm, zRe, zIm, precise);
                        (pRe, pIm) = (pRe.Add(finestReal[k], precise), pIm.Add(finestImaginary?[k] ?? EDecimal.Zero, precise));
                        size = size.Multiply(modulus, precise).Add(Size(finestReal[k], finestImaginary?[k] ?? EDecimal.Zero), precise);
                    }
                    if (dRe.IsZero && dIm.IsZero)
                        return (a, b);
                    var (stepRe, stepIm) = Over(pRe, pIm, dRe, dIm, precise);
                    (zRe, zIm) = (zRe.Subtract(stepRe, precise), zIm.Subtract(stepIm, precise));
                    var error = size.Divide(EDecimal.Max(dRe.Abs(), dIm.Abs()), precise).ScaleByPowerOfTen(3 - 4 * digits);
                    if (Size(stepRe, stepIm).CompareTo(error) <= 0)
                        return (zRe.Abs().CompareTo(error) <= 0 ? EDecimal.Zero : zRe, zIm.Abs().CompareTo(error) <= 0 ? EDecimal.Zero : zIm);
                }
                return (a, b);
            }
        }

        /// <summary>
        /// The approximations the iteration settles to in doubles from the circle of
        /// <paramref name="radius"/>, as starting points; <see langword="null"/> where it does not
        /// settle, a value is not finite, or two are too close for doubles to tell apart, so that
        /// the iteration at the working precision starts from the circle as it did. With
        /// <paramref name="evenAtRest"/>, those as well where the steps come to rest above what doubles tell apart: they are
        /// nearer the roots than the circle is, and the iteration from them is what settles the roots.
        /// </summary>
        private static System.Numerics.Complex[]? SettledInDoubles(EDecimal[] monic, EDecimal[]? monicIm, double radius, bool evenAtRest)
        {
            var degree = monic.Length;
            if (double.IsNaN(radius) || double.IsInfinity(radius))
                return null;
            var coefficients = new System.Numerics.Complex[degree];
            for (var k = 0; k < degree; k++)
            {
                coefficients[k] = new System.Numerics.Complex(monic[k].ToDouble(), monicIm?[k].ToDouble() ?? 0);
                if (double.IsNaN(coefficients[k].Real) || double.IsInfinity(coefficients[k].Real)
                    || double.IsNaN(coefficients[k].Imaginary) || double.IsInfinity(coefficients[k].Imaginary))
                    return null;
            }
            var z = new System.Numerics.Complex[degree];
            for (var i = 0; i < degree; i++)
                z[i] = System.Numerics.Complex.FromPolarCoordinates(radius, 2 * Math.PI * i / degree + 0.4);
            var (least, atRest) = (double.PositiveInfinity, 0);
            for (var sweep = 0; sweep < MaxSweeps; sweep++)
            {
                var largest = 0.0;
                for (var i = 0; i < degree; i++)
                {
                    var p = System.Numerics.Complex.One;
                    for (var k = degree - 1; k >= 0; k--)
                        p = p * z[i] + coefficients[k];
                    var q = System.Numerics.Complex.One;
                    for (var j = 0; j < degree; j++)
                        if (j != i)
                            q *= z[i] - z[j];
                    var step = p / q;
                    if (double.IsNaN(step.Real) || double.IsNaN(step.Imaginary) || double.IsInfinity(step.Real) || double.IsInfinity(step.Imaginary))
                        return null;
                    z[i] -= step;
                    largest = Math.Max(largest, Math.Abs(step.Real) + Math.Abs(step.Imaginary));
                }
                if (largest <= 1e-12 * radius)
                {
                    for (var i = 0; i < degree; i++)
                        for (var j = i + 1; j < degree; j++)
                            if (Math.Abs(z[i].Real - z[j].Real) + Math.Abs(z[i].Imaginary - z[j].Imaginary) <= 1e-8 * radius)
                                return null;
                    return z;
                }
                (least, atRest) = largest < least ? (largest, 0) : (least, atRest + 1);
                if (evenAtRest && least < 0.01 * radius && atRest >= SweepsAtRest)
                    return z;
            }
            return null;
        }

        /// <summary>
        /// The coefficients but the leading one over the leading one, as <paramref name="work"/>
        /// rounds them; the imaginary parts <see langword="null"/> where they all are 0.
        /// </summary>
        private static (EDecimal[] Re, EDecimal[]? Im) Monic(EDecimal[] real, EDecimal[]? imaginary, EContext work)
        {
            var degree = real.Length - 1;
            var monic = new EDecimal[degree];
            var monicIm = imaginary is null ? null : new EDecimal[degree];
            for (var i = 0; i < degree; i++)
                if (imaginary is null)
                    monic[i] = real[i].Divide(real[degree], work);
                else
                    (monic[i], monicIm![i]) = Over(real[i], imaginary[i], real[degree], imaginary[degree], work);
            return (monic, monicIm);
        }

        /// <summary>The least <c>|re| + |im|</c> distance between two of the approximations.</summary>
        private static EDecimal Closest(EDecimal[] re, EDecimal[] im, EContext work)
        {
            EDecimal? closest = null;
            for (var i = 0; i < re.Length; i++)
                for (var j = i + 1; j < re.Length; j++)
                {
                    var distance = re[i].Subtract(re[j], work).Abs().Add(im[i].Subtract(im[j], work).Abs(), work);
                    if (closest is null || distance.CompareTo(closest) < 0)
                        closest = distance;
                }
            return closest ?? EDecimal.PositiveInfinity;
        }

        /// <summary>How <see cref="Settle"/> ended.</summary>
        private enum Settling { Settled, NotSettled, Clustered }

        /// <summary>
        /// Moves the approximations <paramref name="re"/> + i <paramref name="im"/> by the
        /// Durand–Kerner step on the monic polynomial with the lower coefficients
        /// <paramref name="monic"/> + i <paramref name="monicIm"/> until no step is larger than
        /// <paramref name="tolerance"/>, within <see cref="MaxSweeps"/>; or until two of them are
        /// within <paramref name="separation"/> of each other, after a sweep; or until the steps, below
        /// <paramref name="near"/>, have come to rest above the tolerance, <paramref name="rest"/> being the least of them,
        /// and otherwise <see langword="null"/>.
        /// </summary>
        private static Settling Settle(EDecimal[] monic, EDecimal[]? monicIm, EDecimal[] re, EDecimal[] im, EDecimal tolerance, EDecimal separation, EDecimal near, EContext work,
            out EDecimal? rest)
        {
            rest = null;
            var degree = monic.Length;
            var least = near;
            var atRest = 0;
            for (var sweep = 0; sweep < MaxSweeps; sweep++)
            {
                MultithreadingFunctional.ExitIfCancelled();
                var largest = EDecimal.Zero;
                for (var i = 0; i < degree; i++)
                {
                    // p(z_i) by Horner's scheme, on the monic polynomial.
                    var (pRe, pIm) = (EDecimal.One, EDecimal.Zero);
                    for (var k = degree - 1; k >= 0; k--)
                    {
                        (pRe, pIm) = Times(pRe, pIm, re[i], im[i], work);
                        pRe = pRe.Add(monic[k], work);
                        if (monicIm is not null)
                            pIm = pIm.Add(monicIm[k], work);
                    }
                    var (qRe, qIm) = (EDecimal.One, EDecimal.Zero);
                    for (var j = 0; j < degree; j++)
                        if (j != i)
                            (qRe, qIm) = Times(qRe, qIm, re[i].Subtract(re[j], work), im[i].Subtract(im[j], work), work);
                    if (qRe.IsZero && qIm.IsZero)
                        return Settling.NotSettled;
                    var (stepRe, stepIm) = Over(pRe, pIm, qRe, qIm, work);
                    re[i] = re[i].Subtract(stepRe, work);
                    im[i] = im[i].Subtract(stepIm, work);
                    largest = EDecimal.Max(largest, stepRe.Abs().Add(stepIm.Abs(), work));
                }
                // A step that is not a number has not settled, and NaN compares as anything.
                if (!largest.IsFinite)
                    return Settling.NotSettled;
                if (largest.CompareTo(tolerance) <= 0)
                    return Closest(re, im, work).CompareTo(separation) <= 0 ? Settling.Clustered : Settling.Settled;
                if (Closest(re, im, work).CompareTo(separation) <= 0)
                    return Settling.Clustered;
                if (largest.CompareTo(least) < 0)
                    (least, atRest) = (largest, 0);
                else if (least.CompareTo(near) < 0 && ++atRest >= SweepsAtRest)
                {
                    rest = least;
                    return Settling.NotSettled;
                }
            }
            return Settling.NotSettled;
        }

        private static (EDecimal Re, EDecimal Im) Times(EDecimal aRe, EDecimal aIm, EDecimal bRe, EDecimal bIm, EContext work)
            => (aRe.Multiply(bRe, work).Subtract(aIm.Multiply(bIm, work), work),
                aRe.Multiply(bIm, work).Add(aIm.Multiply(bRe, work), work));

        private static (EDecimal Re, EDecimal Im) Over(EDecimal aRe, EDecimal aIm, EDecimal bRe, EDecimal bIm, EContext work)
        {
            var norm = bRe.Multiply(bRe, work).Add(bIm.Multiply(bIm, work), work);
            return (aRe.Multiply(bRe, work).Add(aIm.Multiply(bIm, work), work).Divide(norm, work),
                aIm.Multiply(bRe, work).Subtract(aRe.Multiply(bIm, work), work).Divide(norm, work));
        }
    }
}
