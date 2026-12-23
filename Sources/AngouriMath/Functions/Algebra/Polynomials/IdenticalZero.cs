//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Numerics;
using PeterO.Numbers;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Number;

namespace AngouriMath.Functions
{
    /// <summary>
    /// Whether an expression in the caller's names is 0 for every value of them, as <c>a + -a</c>, <c>1/a - 1/a</c> and
    /// <c>sin(a)^2 + cos(a)^2 - 1</c> are, and <c>a - b</c>, 0 only where the two are equal, is not.
    /// </summary>
    /// <remarks>
    /// A formula for the roots of a polynomial that divides by such a coefficient, or by what is built from one, is
    /// <c>0/0</c> at every value of the names, where one that divides by <c>a</c> is right for all but one.
    /// https://github.com/asc-community/AngouriMath/issues/3088
    /// https://github.com/asc-community/AngouriMath/issues/3089
    /// https://github.com/asc-community/AngouriMath/issues/3090
    /// </remarks>
    internal static class IdenticalZero
    {
        internal enum Verdict
        {
            /// <summary>Not 0 at some value of the names, or nothing says that it is.</summary>
            No,
            /// <summary>0 at every value of the names at which it has one.</summary>
            Yes,
            /// <summary>0 to forty digits at each value of the names tried, and not shown to be 0 at every one.</summary>
            Unproved
        }

        /// <summary>
        /// The verdict on <paramref name="value"/>. Most are shown not to be 0 by evaluating them in <c>double</c> at one value of
        /// the names, which allocates nothing. A polynomial over the rationals in the names is decided by collecting its terms. Anything else is evaluated at a few values of the names, and where it is 0 at each, or cannot be
        /// evaluated, its terms are collected over a common denominator with each function, radical and constant in it read as
        /// a name of its own; where they do not cancel so and it is 0 at each value tried, it is simplified. No for an
        /// expression with no name in it, which evaluation decides.
        /// </summary>
        internal static Verdict Of(Entity value)
        {
            // Collecting a coefficient over a common denominator states that the denominator is not 0.
            while (value is Providedf(var inner, _))
                value = inner;
            // A product, a power or a quotient of what is not 0 is not, so without a sum nothing cancels. Most coefficients
            // of a polynomial written by hand are one term.
            if (SampleInDouble.IsApartFromZero(value) || !HasASum(value) || !value.Vars.Any())
                return Verdict.No;
            var names = value.Vars.ToList();
            if (names.Count <= MultivariatePolynomial.MaxVariables && MultivariatePolynomial.TryParse(value, Indexed(names)) is { } polynomial)
                return polynomial.IsZero ? Verdict.Yes : Verdict.No;
            var isZeroWhereEvaluated = IsZeroAtEachPoint(value, names);
            if (isZeroWhereEvaluated is false)
                return Verdict.No;
            if (CancelsOverItsAtoms(value))
                return Verdict.Yes;
            if (isZeroWhereEvaluated is null)
                return Verdict.No;
            return CancelsOverItsAtoms(value.InnerSimplified) || PartialFractions.Bare(value.Simplify()) is Rational { IsZero: true }
                ? Verdict.Yes : Verdict.Unproved;
        }

        private static bool HasASum(Entity expr)
        {
            if (expr is Sumf or Minusf)
                return true;
            foreach (var child in expr.DirectChildren)
                if (HasASum(child))
                    return true;
            return false;
        }

        private static Dictionary<Variable, int> Indexed(IReadOnlyList<Variable> names)
        {
            var indices = new Dictionary<Variable, int>(names.Count);
            for (var i = 0; i < names.Count; i++)
                indices[names[i]] = i;
            return indices;
        }

        /// <summary>
        /// Whether the numerator of <paramref name="value"/> over a common denominator is the zero polynomial in its atoms:
        /// the names, and every part that is not a sum, a product, a quotient or a whole power of others. A power
        /// <c>b^(p/q)</c> is the atom <c>b^(1/q)</c> to the power <c>p</c>. What cancels so cancels whatever the atoms are.
        /// Of the relations between atoms, <c>i^2 = -1</c> and <c>(b^(1/q))^q = b</c> for a rational <c>b</c> are used; any
        /// other can only be missed.
        /// </summary>
        internal static bool CancelsOverItsAtoms(Entity value)
        {
            var overAtoms = OverItsAtoms(value, out var atoms);
            if (atoms.Count > Monomial.Capacity)
                return false;
            var (numerator, denominator) = SingleQuotient.OverLeastCommonDenominator(overAtoms, new List<Entity>());
            var indices = Indexed(atoms.Values.ToList());
            return MultivariatePolynomial.TryParse(numerator, indices, Monomial.Capacity) is { } over
                   && Reduced(over, atoms, indices).IsZero
                   && !(MultivariatePolynomial.TryParse(denominator, indices, Monomial.Capacity) is { } under
                        && Reduced(under, atoms, indices).IsZero);
        }

        /// <summary>
        /// Whether <paramref name="expr"/> over a common denominator is a numerator free of <paramref name="x"/> that is not
        /// 0 for every value of the names, as <c>(a tan(x) + b) / (tan(x) - c) - a</c> is <c>(a c + b) / (tan(x) - c)</c>: it
        /// is 0 at no <paramref name="x"/>.
        /// </summary>
        internal static bool LeavesNoRootIn(Entity expr, Variable x)
        {
            var overAtoms = OverItsAtoms(expr, out var atoms);
            if (atoms.Count > Monomial.Capacity)
                return false;
            var (numerator, _) = SingleQuotient.OverLeastCommonDenominator(overAtoms, new List<Entity>());
            var variables = atoms.Values.ToList();
            var indices = Indexed(variables);
            if (MultivariatePolynomial.TryParse(numerator, indices, Monomial.Capacity) is not { } over
                || Reduced(over, atoms, indices) is not { IsZero: false } reduced
                || atoms.Any(atom => atom.Key.ContainsNode(x) && reduced.DegreeIn(indices[atom.Value]) > 0))
                return false;
            // The atoms can be related otherwise, as sin(a)^2 + cos(a)^2 - 1 is 0.
            var left = reduced.ToEntity(variables);
            foreach (var atom in atoms)
                left = left.Substitute(atom.Value, atom.Key);
            return left.Vars.Any() ? Of(left) is Verdict.No : left.Evaled is Complex { IsZero: false };
        }

        /// <summary>
        /// The remainder of <paramref name="polynomial"/> by <c>s^2 + 1</c> for the atom <c>s</c> of <c>i</c>, and by
        /// <c>s^q - b</c> for that of <c>b^(1/q)</c> with a rational <c>b</c>, each of which is 0.
        /// </summary>
        private static MultivariatePolynomial Reduced(MultivariatePolynomial polynomial, Dictionary<Entity, Variable> atoms,
            Dictionary<Variable, int> indices)
        {
            foreach (var atom in atoms)
            {
                var (degree, value) = atom.Key switch
                {
                    Powf(Rational { ERational: var @base }, Rational { ERational: { } power }) => (power.Denominator, @base),
                    var i when i == MathS.i => (EInteger.FromInt32(2), ERational.FromInt32(-1)),
                    _ => (EInteger.Zero, ERational.Zero)
                };
                var index = indices[atom.Value];
                if (degree.IsZero || degree.CompareTo(polynomial.DegreeIn(index)) > 0)
                    continue;
                var remainder = MultivariatePolynomial.Zero(polynomial.VariableCount);
                foreach (var term in polynomial.CoefficientsIn(index))
                {
                    var times = term.Key / degree.ToInt32Checked();
                    var factor = ERational.Create(value.Numerator.Pow(times), value.Denominator.Pow(times));
                    // No monomial is refused: the power put back is at most the one it had.
                    if (term.Value.ScaleBy(factor).ShiftedBy(index, term.Key % degree.ToInt32Checked()) is not { } reduced)
                        return polynomial;
                    remainder = remainder.Add(reduced);
                }
                polynomial = remainder;
            }
            return polynomial;
        }

        /// <summary>
        /// <paramref name="value"/> with its terms collected over a common denominator, its atoms read as names as in
        /// <see cref="CancelsOverItsAtoms"/>; as it is where they are too many, or the quotient too large. Without the condition
        /// that a denominator is not 0, where the coefficients <paramref name="value"/> is made of have no value either.
        /// </summary>
        internal static Entity CollectedOverItsAtoms(Entity value)
        {
            var overAtoms = OverItsAtoms(value, out var atoms);
            if (atoms.Count > MultivariatePolynomial.MaxVariables
                || !RationalFunction.TryCanonicalize(overAtoms, out var quotient, wholeCoefficients: true))
                return value;
            var collected = PartialFractions.Bare(quotient);
            foreach (var atom in atoms)
                collected = collected.Substitute(atom.Value, atom.Key);
            return collected;
        }

        /// <summary>
        /// The limit of <paramref name="expr"/> as <paramref name="x"/> grows, where it is a quotient of polynomials in it over
        /// its other atoms and the dividend is of no higher degree: the quotient of the leading coefficients, or 0. With it,
        /// every coefficient and the reciprocal of the leading one below: where each is bounded the limit is uniform. Null
        /// where it is not such a quotient.
        /// </summary>
        internal static (Entity Limit, IReadOnlyList<Entity> Parts)? LeadingQuotientIn(Entity expr, Variable x)
        {
            var overAtoms = OverItsAtoms(expr, out var atoms);
            if (atoms.Count > Monomial.Capacity || !atoms.TryGetValue(x, out var name)
                || atoms.Any(atom => atom.Key != x && atom.Key.ContainsNode(x)))
                return null;
            var (numerator, denominator) = SingleQuotient.OverLeastCommonDenominator(overAtoms, new List<Entity>());
            var variables = atoms.Values.ToList();
            var indices = Indexed(variables);
            if (MultivariatePolynomial.TryParse(numerator, indices, Monomial.Capacity) is not { } over
                || MultivariatePolynomial.TryParse(denominator, indices, Monomial.Capacity) is not { IsZero: false } under)
                return null;
            var (above, below) = (over.CoefficientsIn(indices[name]), under.CoefficientsIn(indices[name]));
            var degree = under.DegreeIn(indices[name]);
            if (!over.IsZero && over.DegreeIn(indices[name]) > degree)
                return null;
            var leading = Written(below[degree]);
            return (above.TryGetValue(degree, out var top) ? Written(top) / leading : Integer.Zero,
                above.Values.Concat(below.Values).Select(Written).Append(1 / leading).ToList());

            Entity Written(MultivariatePolynomial coefficient)
            {
                var written = coefficient.ToEntity(variables);
                foreach (var atom in atoms)
                    written = written.Substitute(atom.Value, atom.Key);
                return written;
            }
        }

        /// <summary><paramref name="value"/> with a name for each of its <paramref name="names"/>, which are its atoms.</summary>
        private static Entity OverItsAtoms(Entity value, out Dictionary<Entity, Variable> names)
        {
            var atoms = names = new Dictionary<Entity, Variable>();
            return OverAtoms(value);

            Entity OverAtoms(Entity expr) => expr switch
            {
                Rational => expr,
                Complex { RealPart: Rational real, ImaginaryPart: Rational imaginary } => real + imaginary * Atom(MathS.i),
                Sumf(var left, var right) => OverAtoms(left) + OverAtoms(right),
                Minusf(var left, var right) => OverAtoms(left) - OverAtoms(right),
                Mulf(var left, var right) => OverAtoms(left) * OverAtoms(right),
                Divf(var left, var right) => OverAtoms(left) / OverAtoms(right),
                Powf(var @base, Integer power) => MathS.Pow(OverAtoms(@base), power),
                Powf(var @base, Rational { ERational: var power }) =>
                    MathS.Pow(Atom(MathS.Pow(@base, Rational.Create(EInteger.One, power.Denominator))), Integer.Create(power.Numerator)),
                _ => Atom(expr)
            };

            Variable Atom(Entity expr)
                => atoms.TryGetValue(expr, out var atom) ? atom : atoms[expr] = Variable.CreateVariableUnchecked("%atom" + atoms.Count);
        }

        /// <summary>
        /// Whether an enclosure of <paramref name="value"/> to forty digits holds 0 at each of a few values of
        /// <paramref name="names"/>, of either sign and off the real line: one that leaves 0 out shows that it is not 0 at every
        /// value. Null where it has no enclosure at any.
        /// </summary>
        private static bool? IsZeroAtEachPoint(Entity value, IReadOnlyList<Variable> names)
        {
            // Without downcasting, which would round a value of a name with its function onto a rational.
            using var _ = MathS.Settings.DowncastingEnabled.Set(false);
            var evaluation = PreciseEvaluation.In(40);
            bool? isZero = null;
            for (var point = 0; point < 3; point++)
            {
                var pinned = value;
                for (var i = 0; i < names.Count; i++)
                {
                    // Primes over a thousand, so that no two names are a small multiple of one another.
                    var real = Rational.Create(Pins[(i + 3 * point) % Pins.Length] * (point == 1 ? -1 : 1), 1000);
                    pinned = pinned.Substitute(names[i], point < 2 ? real : Complex.Create(real, Rational.Create(-Pins[(i + 2) % Pins.Length], 1500)));
                }
                if (evaluation.ValueOf(pinned) is not { IsFinite: true } enclosure)
                    continue;
                if (!enclosure.Re.ContainsZero || !enclosure.Im.ContainsZero)
                    return false;
                isZero = true;
            }
            return isZero;
        }

        [ConstantField] private static readonly int[] Pins = { 1373, 2719, 839, 3461, 1877, 4253, 587, 3109, 2351, 5077, 1493 };
    }
}
