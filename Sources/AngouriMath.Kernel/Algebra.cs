//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Numerics;
using System.Runtime.CompilerServices;

namespace AngouriMath.Kernel;

/// <summary>Shows that a number is 0 by the rules of algebra, such as pi (e + 1) - e pi - pi.</summary>
/// <remarks>
/// Every function in the number, such as pi or ln 2, becomes a letter. With letters, a number is one polynomial over another, by
/// the rules for adding, multiplying and dividing fractions. If all coefficients of the polynomial above are 0, the number is 0,
/// whatever the letters stand for. Two functions become the same letter only if they are the same function of equal numbers.
/// The coefficients have no functions, only fractions and roots, so <see cref="ZeroBound"/> decides about them.
/// In a number without functions, the roots are the letters.
/// Before ln x becomes a letter, it is written with simpler ones, by the rules at <see cref="Ln"/>.
/// A power of e becomes a letter too, but a product has at most one: e^a e^b = e^(a + b). See <see cref="Reduced"/> for the rest.
/// A product also has at most one sine or cosine, as two of them are a sum: sin a sin b = (cos(a - b) - cos(a + b))/2. See <see cref="SineOrCosine"/>.
/// A sine or cosine of n arctan a + b, for a whole number n, is written with those of b. See <see cref="WithLessArctan"/>.
/// So a sum such as 4 arctan 1 - pi is shown to be 0 by its sine. See <see cref="IsZeroAngle"/>.
/// x is a letter too. For each x for which the term has a value, all rules hold for the numbers that the letters stand for then. The rules that need an
/// <see cref="Enclosure"/>, for a sign or for the size of an angle, are not used for a part with x in it, as it has none.
/// But some signs follow from having a value. See <see cref="ShowsWithSigns"/>.
/// All that is said about x here is also true for more letters, such as x, a and b: "for each x" is then "for each choice of numbers for all of them".
/// </remarks>
internal sealed class Algebra
{
    private readonly record struct Fraction(Dictionary<string, Term> Above, Dictionary<string, Term> Below);

    private readonly bool rootsAreLetters, rulesForAngles;
    private readonly List<(Term Function, Fraction? Argument)> letters = [];
    private readonly Dictionary<Term, Fraction?> known = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<Term, bool> knownToHaveLetters = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<Term, Fraction?> knownLogarithms = new(ReferenceEqualityComparer.Instance);
    private readonly List<Fraction> exponents = [];
    private readonly Dictionary<char, (Fraction Factor, Fraction Remaining)?> knownPowersTakenOut = [];
    private readonly Dictionary<string, Fraction?> knownFactors = [];
    private readonly Dictionary<string, string?> knownPairs = [];
    private readonly List<Fraction> angles = [];
    private readonly Dictionary<string, (int Index, int Sign)> knownAngles = [];
    private readonly Dictionary<string, Dictionary<string, Term>?> knownPairsOfAngles = [];
    private readonly Dictionary<char, Fraction?> knownWithLessArctan = [];
    private readonly List<(Fraction A, Fraction Root)> atLeast0 = [];
    private readonly Dictionary<char, Fraction> rootsWithSimplerForm = [];
    private readonly Dictionary<(int, int), (Dictionary<string, Term> Cos, Dictionary<string, Term> Sin, Dictionary<string, Term> Below)?> knownOfArctan = [];
    // One step of work takes up to some 0.1 milliseconds. Beyond this nothing is shown. As a new letter is compared with all others, it also means that there are never more than 200.
    private const int MostWork = 20_000;
    private int work;
    private bool sumsOfArctan;
    private bool TooMuch => work > MostWork;

    private Algebra(bool rootsAreLetters, bool rulesForAngles) => (this.rootsAreLetters, this.rulesForAngles) = (rootsAreLetters, rulesForAngles);

    /// <summary>True if this shows that the term is 0. The term has to have a value, so nothing in it is divided by 0.</summary>
    /// <remarks>
    /// With x in it, the term has to have a value for at least one x. Then this shows that it is 0 for every x for which it has a value.
    /// If another term is given, all of this is about the x for which both have a value.
    /// First without the rules for sines and cosines, as they turn a product of n of them into a sum of 2^(n - 1).
    /// Sums of arctangents come after that, as each of them is a question of its own. So nothing that is shown without them is lost. For the same reason the rules with signs come last.
    /// </remarks>
    public static bool ShowsZero(Term term, Term? other = null) => ShowsZero(term, other, out _);

    /// <summary>The same, with the steps of work that it took.</summary>
    public static bool ShowsZero(Term term, Term? other, out int steps)
    {
        var algebra = new Algebra(rootsAreLetters: false, rulesForAngles: false);
        if (!algebra.HasLetters(term)) algebra = new(rootsAreLetters: true, rulesForAngles: false);
        var shown = algebra.Shows(term);
        steps = algebra.work;
        if (shown) return true;
        var work = 0;
        if (algebra.letters.Any(letter => letter.Function is Term.Sine or Term.Cosine))
        {
            var angles = new Algebra(rootsAreLetters: false, rulesForAngles: true);
            shown = angles.Shows(term);
            steps += angles.work;
            if (shown) return true;
            // What takes long there takes long here too, so half of that work counts.
            work = angles.work / 2;
        }
        if (algebra.letters.Any(letter => letter.Function is Term.Arctangent))
        {
            var sums = new Algebra(rootsAreLetters: false, rulesForAngles: false) { sumsOfArctan = true, work = work };
            shown = sums.Shows(term);
            steps += sums.work - work;
            if (shown) return true;
        }
        if (other is null) return false;
        var signs = new Algebra(rootsAreLetters: true, rulesForAngles: algebra.letters.Any(letter => letter.Function is Term.Sine or Term.Cosine)) { work = work };
        shown = signs.ShowsWithSigns(term, other);
        steps += signs.work - work;
        return shown;
    }

    private bool Shows(Term term) => HasLetters(term) && Read(term) is { } fraction && IsZero(fraction.Above) && !TooMuch;

    private bool IsZero(Dictionary<string, Term> polynomial) => Reduced(polynomial) is { } reduced && (reduced.Values.All(IsZero) || HasOnlyZeroAngles(reduced));

    private bool IsZero(Term c)
    {
        if (c is Term.Constant(var value)) return value.IsZero;
        var bound = ZeroBound.Digits(c, 16384, out var parts);
        work += 1 + parts / 20;
        if (TooMuch || Enclosure.Of(c, 64) is { } near && near.Low.Sign * near.High.Sign > 0) return false;
        if (bound is not { } bits)
        {
            // It has too many roots, so here too each root becomes a letter.
            var other = new Algebra(rootsAreLetters: true, rulesForAngles: false) { work = work };
            var isZero = other.Shows(c);
            work = other.work;
            return isZero;
        }
        // The enclosures have 64 bits, 256, 1024, ... until they are finer than the bound, and the time rises with the square of that.
        long needed = 64;
        while (needed <= bits && needed < 16384) needed *= 4;
        work += (int)Math.Min(parts * needed * needed / 8_000_000, MostWork);
        return !TooMuch && Decide.SignOf(c) == Sign.Zero;
    }

    private bool HasLetters(Term term)
    {
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack()) work = MostWork + 1;
        if (TooMuch) return true;
        if (!knownToHaveLetters.TryGetValue(term, out var result))
            knownToHaveLetters[term] = result = term switch
            {
                Term.Constant => false,
                Term.Sum(var a, var b) => HasLetters(a) || HasLetters(b),
                Term.Product(var a, var b) => HasLetters(a) || HasLetters(b),
                Term.Quotient(var a, var b) => HasLetters(a) || HasLetters(b),
                Term.SquareRoot(var a) => rootsAreLetters || HasLetters(a),
                _ => true
            };
        return result;
    }

    // Null if this takes too much work.
    // With signs, roots are worked out here already: sqrt(x) to the power 13 is x^6 sqrt(x). So the polynomials stay short.
    private Fraction? Read(Term term)
    {
        if (TooMuch || !RuntimeHelpers.TryEnsureSufficientExecutionStack()) return null;
        if (!known.TryGetValue(term, out var result)) known[term] = result = Worked(term) is { } worked ? atLeast0.Count > 0 ? Simplified(worked) : worked : null;
        return result;
    }

    private Fraction? Worked(Term term)
    {
        // The kernel is asked about left + (-1) right, so for right = 1/4 this is (-1) 1/4. It has to be one fraction.
        if (!HasLetters(term)) return new(new() { [""] = term is Term.Product(var c, var d) ? Times(c, d) : term }, One);
        // Without room on the stack it is not known whether there is a letter in it.
        if (TooMuch) return null;
        switch (term)
        {
            // a/b + c/d = (a d + c b)/(b d)
            case Term.Sum(var a, var b): return Read(a) is { } x && Read(b) is { } y ? Sum(x, y) : null;
            case Term.Product(var a, var b): return Read(a) is { } p && Read(b) is { } q ? Times(p, q) : null;
            case Term.Quotient(var a, var b): return Read(a) is { } v && Read(b) is { } w ? Over(Product(v.Above, w.Below), Product(v.Below, w.Above)) : null;
            case Term.Logarithm(var a): return Ln(a);
            case Term.Exponential(var a) when Read(a) is { } exponent: return Exp(exponent);
            // The root of a is e^((ln a)/2), if a is above 0.
            case Term.SquareRoot(var a) when SignOf(a) > 0 && Ln(a) is { } ln && Times(new Rational(1, 2), ln) is { } half: return Exp(half);
            case Term.Sine(var a) when rulesForAngles && Read(a) is { } angle: return SineOrCosine(false, angle) is { } sine ? new(sine, One) : null;
            case Term.Cosine(var a) when rulesForAngles && Read(a) is { } angle: return SineOrCosine(true, angle) is { } cosine ? new(cosine, One) : null;
            default: return AsLetter(term);
        }
    }

    // ---- signs that follow from having a value

    /// <summary>True if this shows that the term is 0 for every x for which it and the other term have a value. It uses the signs that follow from that.</summary>
    /// <remarks>
    /// Take such an x. Then each part of the two terms has a value too. So for each part sqrt(a), a is at least 0, and for each part ln a, it is above 0.
    /// Let b and c be two of these numbers, or 1, and let a = k b c for a number k.
    /// If k is above 0, then a is at least 0, and sqrt(a) = sqrt(k) sqrt(b) sqrt(c): neither side is below 0, and their squares are equal. All of them may be 0.
    /// This a need not be one of these numbers itself. So the rule also holds for a root that only the rules wrote down, such as the one of cos(arctan x).
    /// If there is a letter for ln |a|, then a is not 0. So it has the sign of k.
    /// Only the two terms of the claim are searched for b and c. For what the rules write down, nobody has said that it has a value.
    /// </remarks>
    private bool ShowsWithSigns(Term term, Term other)
    {
        atLeast0.Add((new(One, One), new(One, One)));
        var seen = new HashSet<Term>(ReferenceEqualityComparer.Instance);
        FindSigns(term, seen);
        FindSigns(other, seen);
        if (atLeast0.Count == 1) return false;
        for (var letter = 'a'; letter < 'a' + letters.Count; letter++)
            if (letters[letter - 'a'] is (Term.SquareRoot, { } a) && AsProduct(a, letter) is var (k, root) && SignOf(k) > 0 && Read(Term.Sqrt(k)) is { } rootOfK && Times(rootOfK, root) is { } simpler)
                rootsWithSimplerForm[letter] = simpler;
        return Shows(term);
    }

    // The parts of a part come first, as in Read.
    private void FindSigns(Term term, HashSet<Term> seen)
    {
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack()) work = MostWork + 1;
        if (TooMuch || !seen.Add(term)) return;
        var (a, b) = term switch
        {
            Term.Constant => (null, null),
            Term.Sum(var c, var d) => (c, d),
            Term.Product(var c, var d) => (c, d),
            Term.Quotient(var c, var d) => (c, d),
            _ => (Argument(term), null)
        };
        if (a is not null) FindSigns(a, seen);
        if (b is not null) FindSigns(b, seen);
        if (term is Term.SquareRoot or Term.Logarithm && HasLetters(a!) && Read(a!) is { } value && Read(Term.Sqrt(a!)) is { } root && !atLeast0.Exists(other => other.Root.Above.Keys.SequenceEqual(root.Above.Keys)))
            atLeast0.Add((value, root));
    }

    // k and sqrt(b) sqrt(c), if this shows that a = k b c. Here k is a number, and b and c are from the list.
    // If rootOfA is the letter for the root of a, that is not used for b and c. Neither is a root that has a simpler form. So no root is written with itself in the end.
    private (Term K, Fraction Root)? AsProduct(Fraction a, char? rootOfA = null)
    {
        var others = atLeast0.FindAll(other => !other.Root.Above.Keys.Any(product => product.Any(letter => letter == rootOfA || rootsWithSimplerForm.ContainsKey(letter))));
        for (var i = 0; i < others.Count; i++)
            for (var j = i; j < others.Count; j++)
                if (Times(others[i].A, others[j].A) is var (above, below) && Product(a.Above, below) is { } p && Product(above, a.Below) is { } q && Ratio(p, q) is { } k && Times(others[i].Root, others[j].Root) is { } root)
                    return (k, root);
        return null;
    }

    // The number k for which p = k q. Null if this does not show that there is one.
    private Term? Ratio(Dictionary<string, Term> p, Dictionary<string, Term> q)
    {
        var (product, c) = p.FirstOrDefault(part => !IsZero(part.Value));
        if (product is null || !q.TryGetValue(product, out var d) || IsZero(d)) return null;
        var k = c is Term.Constant(var x) && d is Term.Constant(var y) ? x / y : c / d;
        return Product(q, new() { [""] = Times(-1, k) }) is { } minus && IsZero(Sum(p, minus)) ? k : null;
    }

    // The sign of x, for a letter ln |x|, where a is x as a fraction: 1, -1, or 0 if it does not follow from having a value.
    private int SignOf(Term x, Fraction a) => atLeast0.Count > 0 && SignOf(x) == 0 && AsProduct(a) is var (k, _) ? SignOf(k) : 0;

    // The same number, with both polynomials as Reduced writes them.
    private Fraction? Simplified(Fraction x)
    {
        var (belowAbove, belowBelow) = (new List<Dictionary<string, Term>>(), new List<Dictionary<string, Term>>());
        return Reduced(x.Above, belowAbove) is { } above && Reduced(x.Below, belowBelow) is { } below ? Over(All(above, belowBelow), All(below, belowAbove)) : null;

        Dictionary<string, Term>? All(Dictionary<string, Term> first, List<Dictionary<string, Term>> others) => others.Aggregate<Dictionary<string, Term>, Dictionary<string, Term>?>(first, (p, q) => p is null ? null : Product(p, q));
    }

    // A product is written as letters for other functions, then at most one power of e, then at most one sine or cosine.
    private static (string Letters, string Power, string Angle) Split(string product)
    {
        var angle = product != "" && product[^1] >= FirstAngle ? 1 : 0;
        var power = product.Length > angle && product[^(angle + 1)] >= FirstPower ? 1 : 0;
        return (product[..^(power + angle)], product[^(power + angle)..^angle], product[^angle..]);
    }

    // ---- powers of e

    private const char FirstPower = '\u1000';

    private Fraction? Exp(Fraction exponent) => Power(exponent) is { } power ? new(new() { [power] = 1 }, One) : null;

    // The letter for e^exponent, and no letter for e^0. Equal exponents have the same letter.
    // Each new one is compared with all others, and each comparison is work, so there are at most 200 here too. The other letters never come near FirstPower.
    private string? Power(Fraction exponent)
    {
        if (IsZero(exponent.Above)) return "";
        var index = exponents.FindIndex(other => Difference(other, exponent) is { } difference && IsZero(difference.Above));
        if (TooMuch) return null;
        if (index < 0)
        {
            index = exponents.Count;
            exponents.Add(exponent);
        }
        return ((char)(FirstPower + index)).ToString();
    }

    private string? ProductOfPowers(string a, string b)
    {
        if (a == "" || b == "") return a + b;
        if (!knownPairs.TryGetValue(a + b, out var power))
        {
            // Null while this is worked out: then it never waits for itself.
            knownPairs[a + b] = null;
            knownPairs[a + b] = power = Sum(exponents[a[0] - FirstPower], exponents[b[0] - FirstPower]) is { } sum ? Power(sum) : null;
        }
        return power;
    }

    // ---- sines and cosines

    // The letters for sin and cos of angles[n] are FirstAngle + 2n and FirstAngle + 2n + 1.
    private const char FirstAngle = '\u2000';

    /// <summary>sin or cos of an angle, as a sum of letters.</summary>
    /// <remarks>
    /// The angle is written as x + k pi/12, with a whole number k. The sine and cosine of k pi/12 are known, and
    /// sin(x + y) = sin x cos y + cos x sin y and cos(x + y) = cos x cos y - sin x sin y.
    /// So only sin x and cos x become letters. x and -x have the same ones, as sin(-x) = -sin x and cos(-x) = cos x.
    /// </remarks>
    private Dictionary<string, Term>? SineOrCosine(bool cosine, Fraction angle)
    {
        var turn = Twelfths(angle);
        if (!turn.IsZero)
        {
            if (AsLetter(Term.Pi) is not { } pi || Times(new Rational(turn, 12), pi) is not { } known || Difference(angle, known) is not { } left) return null;
            angle = left;
        }
        var k = (int)(turn % 24);
        if (IsZero(angle.Above)) return Written("", cosine ? SineOf(k + 6) : SineOf(k), "", 0);
        if (IndexOf(angle) is not var (index, sign)) return null;
        var (sin, cos) = (((char)(FirstAngle + 2 * index)).ToString(), ((char)(FirstAngle + 2 * index + 1)).ToString());
        return cosine ? Written(cos, SineOf(k + 6), sin, Times(-sign, SineOf(k))) : Written(sin, Times(sign, SineOf(k + 6)), cos, SineOf(k));
    }

    // The index of the angle, with the sign 1, or that of the opposite one, with the sign -1.
    private (int Index, int Sign)? IndexOf(Fraction angle)
    {
        // The same text means the same polynomials, so this only saves time.
        var text = Text(angle.Above) is { } above && Text(angle.Below) is { } below ? above + "/" + below : null;
        if (text is not null && knownAngles.TryGetValue(text, out var known)) return known;
        var (index, sign) = (0, 0);
        for (; index < angles.Count; index++)
        {
            if (Difference(angles[index], angle) is { } difference && IsZero(difference.Above)) sign = 1;
            else if (Sum(angles[index], angle) is { } sum && IsZero(sum.Above)) sign = -1;
            if (sign != 0) break;
        }
        // Each comparison is work, so there are never more than 200 angles.
        if (TooMuch) return null;
        if (sign == 0)
        {
            sign = 1;
            angles.Add(angle);
        }
        if (text is not null) knownAngles[text] = (index, sign);
        return (index, sign);
    }

    private static Dictionary<string, Term> Written(string a, Term c, string b, Term d)
    {
        var sum = new Dictionary<string, Term>();
        Add(sum, a, c);
        Add(sum, b, d);
        return sum;
    }

    // How often a letter is in the angle: a c for which angle - c letter is as simple as possible. The rules hold for each c, so this only decides what is recognised.
    private static Rational NumberOf(int letter, Fraction angle)
    {
        // For pi in (3 pi^2 + 1)/(4 pi) it is 3/4: the number before pi times the last product below, over the number before that product.
        // A below that is 0 means that there is no value. The term has one, so this is not met, and any number will do.
        if (angle.Below.Keys.Max(StringComparer.Ordinal) is not { } last) return 0;
        return angle.Above.TryGetValue(string.Concat(((char)('a' + letter) + last).Order()), out var c) && c is Term.Constant(var above) && angle.Below[last] is Term.Constant(var below) && !below.IsZero ? above / below : 0;
    }

    // The k for which the angle is x + k pi/12 with as simple an x as possible.
    private BigInteger Twelfths(Fraction angle)
    {
        var pi = letters.FindIndex(letter => letter.Function is Term.CircleNumber);
        if (pi < 0) return 0;
        // The one that leaves the smallest denominator, and then the smallest size: 3/7 stays, 5/7 = 1 - 2/7, and 2/9 = 4/12 - 1/9.
        // For x and -x it leaves opposite numbers. 1/8 is as far from 0 as from 3/12, and then the even k is taken.
        var value = NumberOf(pi, angle);
        return Enumerable.Range(-6, 14).Select(j => Floor(12 * value) + j).MinBy(k =>
        {
            var left = value - new Rational(k, 12);
            return (left.Denominator, BigInteger.Abs(left.Numerator), !k.IsEven);
        });
    }

    // sin(k pi/12)
    private static Term SineOf(int k)
    {
        k = (k % 24 + 24) % 24;
        if (k >= 12) return Times(-1, SineOf(k - 12));
        return Math.Min(k, 12 - k) switch
        {
            0 => 0,
            1 => (Term.Sqrt(6) - Term.Sqrt(2)) / 4,
            2 => new Rational(1, 2),
            3 => Term.Sqrt(2) / 2,
            4 => Term.Sqrt(3) / 2,
            5 => (Term.Sqrt(6) + Term.Sqrt(2)) / 4,
            _ => 1
        };
    }

    // sin a sin b = (cos(a - b) - cos(a + b))/2
    // cos a cos b = (cos(a - b) + cos(a + b))/2
    // sin a cos b = (sin(a - b) + sin(a + b))/2
    private Dictionary<string, Term>? ProductOfAngles(string a, string b)
    {
        if (a == "" || b == "") return new() { [a + b] = 1 };
        if (knownPairsOfAngles.TryGetValue(a + b, out var known)) return known;
        knownPairsOfAngles[a + b] = null;
        var (m, n) = (a[0] - FirstAngle, b[0] - FirstAngle);
        // The sine comes first.
        if (m % 2 == 1 && n % 2 == 0) (m, n) = (n, m);
        var (x, y, cosines) = (angles[m / 2], angles[n / 2], m % 2 == n % 2);
        Dictionary<string, Term>? result = null;
        if (Difference(x, y) is { } difference && Sum(x, y) is { } sum && SineOrCosine(cosines, difference) is { } p && SineOrCosine(cosines, sum) is { } q)
        {
            var half = new Rational(1, 2);
            result = [];
            foreach (var (product, c) in p) Add(result, product, Times(half, c));
            foreach (var (product, c) in q) Add(result, product, Times(cosines && m % 2 == 0 ? -half : half, c));
        }
        return knownPairsOfAngles[a + b] = result;
    }

    /// <summary>cos(n t) and sin(n t) for t = arctan a and n = 1, 2, 4, 8, ..., both over the same polynomial.</summary>
    /// <remarks>
    /// sin t = a cos t, and sin^2 t + cos^2 t = 1, so cos^2 t = 1/(1 + a^2). As t is between -pi/2 and pi/2, cos t is above 0. Hence
    /// cos t = 1/sqrt(1 + a^2). There is no root in cos 2t = (cos^2 t - sin^2 t)/(cos^2 t + sin^2 t) and sin 2t = 2 sin t cos t/(cos^2 t + sin^2 t).
    /// Both stay the same with x cos t and x sin t in place of cos t and sin t, for any x except 0. For a = p/q these can be q and p. Then 4t follows from 2t, and so on.
    /// </remarks>
    private (Dictionary<string, Term> Cos, Dictionary<string, Term> Sin, Dictionary<string, Term> Below)? OfArctan(int letter, int n)
    {
        if (letters[letter] is not (Term.Arctangent(var a), var (p, q))) return null;
        // Known ones are the same objects, so that Reduced sees that they have the same polynomial below.
        if (knownOfArctan.TryGetValue((letter, n), out var known)) return known;
        (Dictionary<string, Term>, Dictionary<string, Term>, Dictionary<string, Term>)? result = null;
        if (n == 1)
        {
            if (Read(1 / Term.Sqrt(1 + a * a)) is var (above, below) && Product(q, above) is { } cos && Product(p, above) is { } sin && Product(q, below) is { } all) result = (cos, sin, all);
        }
        else if ((n == 2 ? (q, p, q) : OfArctan(letter, n / 2)) is var (c, s, _) && Product(c, c) is { } cc && Product(s, s) is { } ss && Product(c, s) is { } cs)
            result = (Sum(cc, Negative(ss)), Sum(cs, cs), Sum(cc, ss));
        return knownOfArctan[(letter, n)] = result;
    }

    /// <summary>The sine or cosine for this letter, if its angle is c arctan a + b with c above 1/2 or below -1/2, written with a c that is closer to 0. Otherwise null.</summary>
    /// <remarks>
    /// For t = n arctan a: sin(b + t) = sin b cos t + cos b sin t and cos(b + t) = cos b cos t - sin b sin t.
    /// <see cref="Reduced"/> asks again until c is from -1/2 to 1/2. So a whole c becomes 0.
    /// </remarks>
    private Fraction? WithLessArctan(char letter)
    {
        if (knownWithLessArctan.TryGetValue(letter, out var known)) return known;
        // Null while this is worked out: then it never waits for itself.
        knownWithLessArctan[letter] = null;
        var (angle, cosine) = (angles[(letter - FirstAngle) / 2], (letter - FirstAngle) % 2 == 1);
        for (var arctan = 0; arctan < letters.Count; arctan++)
        {
            var (c, n) = (NumberOf(arctan, angle), 1);
            var twice = 2 * c.Sign * c;
            if ((twice - 1).Sign <= 0) continue;
            // The largest n below |c| + 1/2, so that what is left is above -1/2.
            while (n < 1 << 20 && (twice + 1 - 4 * n).Sign > 0) n *= 2;
            // Null for a letter that is not an arctangent.
            if (OfArctan(arctan, n) is not var (cos, sin, below)) continue;
            if (c.Sign < 0) sin = Negative(sin);
            return knownWithLessArctan[letter] = Sum(angle, new(new() { [((char)('a' + arctan)).ToString()] = -n * c.Sign }, One)) is { } b
                && SineOrCosine(cosine, b) is { } same && SineOrCosine(!cosine, b) is { } other && Product(same, cos) is { } x && Product(other, sin) is { } y
                ? new(Sum(x, cosine ? Negative(y) : y), below)
                : null;
        }
        return null;
    }

    /// <summary>A polynomial that is 0 exactly if this one is: this one times all the belows. It is without powers such as e^(3 ln x + a), as that is x^3 e^a, and without sines such as sin(arctan x + a).</summary>
    private Dictionary<string, Term>? Reduced(Dictionary<string, Term> polynomial, List<Dictionary<string, Term>>? belows = null)
    {
        if (TooMuch || !RuntimeHelpers.TryEnsureSufficientExecutionStack()) return null;
        // First sqrt(a) sqrt(a) = a, wherever the root has a value. A number does not need it: its root is a power of e as soon as it is shown to be above 0.
        var hasRoots = letters.Exists(letter => letter.Function is Term.Variable) && polynomial.Keys.Any(product => SquareOfRoot(product) is not null);
        // The sines come first. What is below them can have powers of e, so if both were done together, each round would bring in new powers.
        var hasArctan = !hasRoots && polynomial.Keys.Any(product => Split(product).Angle is var angle && angle != "" && WithLessArctan(angle[0]) is not null);
        if (!hasRoots && !hasArctan && !polynomial.Keys.Any(product => Split(product).Power is var power && power != "" && TakeOutPowers(power[0]) is not null)) return polynomial;
        // For each polynomial below, the sum of all that is above it.
        var above = new Dictionary<Dictionary<string, Term>, Dictionary<string, Term>>(ReferenceEqualityComparer.Instance);
        var one = One;
        foreach (var (product, c) in polynomial)
        {
            Fraction? part = new(new() { [product] = c }, one);
            var (others, power, angle) = Split(product);
            if (hasRoots)
            {
                if (SquareOfRoot(product) is var (left, a)) part = Product(new() { [left] = c }, a.Above) is { } s ? new(s, a.Below) : null;
            }
            else if (hasArctan)
            {
                if (angle != "" && WithLessArctan(angle[0]) is var (over, under)) part = Product(new() { [others + power] = c }, over) is { } r ? new(r, under) : null;
            }
            else if (power != "" && TakeOutPowers(power[0]) is var (factor, rest))
                part = Product(new() { [others + angle] = c }, factor.Above) is { } p && Exp(rest) is { } e && Product(p, e.Above) is { } q ? new(q, factor.Below) : null;
            if (part is not { } found) return null;
            above[found.Below] = above.TryGetValue(found.Below, out var before) ? Sum(before, found.Above) : found.Above;
        }
        Fraction? sum = new(new(), One);
        foreach (var (below, all) in above) sum = sum is { } x ? Sum(x, new(all, below)) : null;
        work++;
        if (sum is not { } total || TooMuch) return null;
        belows?.Add(total.Below);
        return Reduced(total.Above, belows);
    }

    // For sqrt(a) sqrt(a) b it is b and a, and for sqrt(a) b it is b and the simpler form of sqrt(a), if there is one. Otherwise null. Equal letters are next to each other.
    private (string Others, Fraction A)? SquareOfRoot(string product)
    {
        for (var k = 0; k < product.Length; k++)
            if (rootsWithSimplerForm.TryGetValue(product[k], out var simpler)) return (product.Remove(k, 1), simpler);
            else if (k > 0 && product[k] == product[k - 1] && product[k] < FirstPower && letters[product[k] - 'a'] is (Term.SquareRoot, { } a)) return (product.Remove(k - 1, 2), a);
        return null;
    }

    // e^(c ln x + a) = x^n e^((c - n) ln x + a), with n the whole part of c, and with square roots of x in the same way. Null if there is nothing to take out.
    private (Fraction Factor, Fraction Remaining)? TakeOutPowers(char power)
    {
        if (knownPowersTakenOut.TryGetValue(power, out var known)) return known;
        // Null while this is worked out: then it never waits for itself.
        knownPowersTakenOut[power] = null;
        var exponent = exponents[power - FirstPower];
        Fraction? rest = exponent;
        var taken = new List<(Fraction X, Term Size, BigInteger Whole, Rational Roots)>();
        var name = "";
        if (IsOne(exponent.Below))
            foreach (var (product, c) in exponent.Above)
            {
                if (product.Length != 1 || product[0] >= FirstPower || c is not Term.Constant(var value)) continue;
                if (letters[product[0] - 'a'] is not (Term.Logarithm(var x), { } argument)) continue;
                // c = whole + roots + a fraction of 0 up to 1, where roots is 1/2, 1/4, 3/4, 1/8, ...: these are square roots of x.
                // For an x without functions they can be part of a coefficient. If the sign of x follows from having a value, they are letters.
                var fromValue = SignOf(x, argument);
                var roots = fromValue == 0 && (rootsAreLetters || HasLetters(x)) ? 0 : PartOverPowerOf2(value);
                var whole = Floor(value - roots);
                // The letter stands for ln |x|, so its power is |x|.
                var sign = whole.IsZero && roots.IsZero ? 0 : fromValue != 0 ? fromValue : SignOf(x);
                // For an even n, |x|^n is x^n.
                if (sign == 0 && atLeast0.Count > 0) (sign, roots, whole) = (1, 0, 2 * Floor(value / 2));
                if (sign == 0 || whole.IsZero && roots.IsZero) continue;
                if (Times(sign, argument) is not { } size) return knownPowersTakenOut[power] = null;
                taken.Add((size, sign > 0 ? x : -1 * x, whole, roots));
                name += $"{product}{whole + roots} ";
                rest = rest is { } r && Product(new() { [product] = 1 }, new() { [""] = -(roots + whole) }) is { } minus ? Sum(r, new(minus, One)) : null;
            }
        if (taken.Count == 0) return knownPowersTakenOut[power] = null;
        // Equal factors are the same object, so that Reduced sees that they have the same polynomial below.
        if (!knownFactors.TryGetValue(name, out var factor))
        {
            factor = new(One, One);
            foreach (var (x, size, whole, roots) in taken)
            {
                factor = factor is { } f && ToThe(x, whole) is { } g ? Times(f, g) : null;
                if (!roots.IsZero) factor = factor is { } h && (atLeast0.Count > 0 ? Read(Roots(size, roots)) : new(new() { [""] = Roots(size, roots) }, One)) is { } root ? Times(h, root) : null;
            }
            knownFactors[name] = factor;
        }
        return knownPowersTakenOut[power] = factor is { } all && rest is { } remains ? (all, remains) : null;
    }

    private static BigInteger Floor(Rational x) => BigInteger.DivRem(x.Numerator, x.Denominator, out var left) - (left.Sign < 0 ? 1 : 0);

    // For 5/12 = 2/3 - 1/4 = 2/3 + 3/4 - 1 it is 3/4: what is left has an odd denominator. The answer is at least 0 and below 1. At most 1/16 is looked at.
    private static Rational PartOverPowerOf2(Rational x)
    {
        for (var u = 0; u < 16; u++)
            if (!(x - new Rational(u, 16)).Denominator.IsEven) return new(u, 16);
        return 0;
    }

    // x^(1/2) for 1/2, x^(1/2) times x^(1/4) for 3/4, and so on.
    private static Term Roots(Term x, Rational power)
    {
        Term result = 1;
        for (var (root, left) = (x, power); !left.IsZero;)
        {
            (root, left) = (Term.Sqrt(root), 2 * left);
            if ((left - 1).Sign < 0) continue;
            (result, left) = (result * root, left - 1);
        }
        return result;
    }

    private Fraction? ToThe(Fraction x, BigInteger n)
    {
        if (BigInteger.Abs(n) > 100) return null;
        var factor = n.Sign < 0 ? new(x.Below, x.Above) : x;
        Fraction? result = new(One, One);
        for (var k = 0; k < BigInteger.Abs(n); k++) result = result is { } r ? Times(r, factor) : null;
        return result;
    }

    // 1, -1, or 0 if this does not show the sign.
    private static int SignOf(Term x) => Enclosure.Of(x, 64) is { } number ? number.Low.Sign > 0 ? 1 : number.High.Sign < 0 ? -1 : 0 : 0;

    // ---- sums of arctangents

    private bool IsArctan(char letter) => letter < FirstPower && letters[letter - 'a'].Function is Term.Arctangent;

    // What is left of a product without some of its letters. Null if it does not have them.
    private static string? Without(string product, string others)
    {
        foreach (var letter in others)
        {
            if (product.IndexOf(letter) is var at && at < 0) return null;
            product = product.Remove(at, 1);
        }
        return product;
    }

    // For ln 2 and 5 ln 2 arctan 1 + 3 ln 2 pi + pi it is 5 arctan 1 + 3 pi.
    private static Dictionary<string, Term> Beside(string others, Dictionary<string, Term> polynomial)
    {
        var result = new Dictionary<string, Term>();
        foreach (var (product, c) in polynomial)
            if (Without(product, others) is { } left) result[left] = c;
        return result;
    }

    // ln 2 arctan 1 - ln 2 pi/4 + arctan 3 + arctan(1/3) - pi/2 is ln 2 times one angle, and another angle. It is 0 if both of them are.
    private bool HasOnlyZeroAngles(Dictionary<string, Term> polynomial)
    {
        if (!sumsOfArctan || !polynomial.Keys.Any(product => product.Any(IsArctan))) return false;
        var left = polynomial.Where(part => !IsZero(part.Value)).ToDictionary();
        while (left.Count > 0)
        {
            // What is beside an arctangent in some product, such as this ln 2. All that has it too is taken out, if that is 0 together.
            var others = left.Keys.SelectMany(product => product.Where(IsArctan).Select(arctan => Without(product, arctan.ToString())!)).Distinct()
                .FirstOrDefault(others => (work += left.Count / 100) <= MostWork && IsZeroAngle(Beside(others, left)));
            if (others is null) return false;
            left = left.Where(part => Without(part.Key, others) is null).ToDictionary();
        }
        return true;
    }

    /// <summary>Shows that a sum of arctangents, pi and other numbers is 0.</summary>
    /// <remarks>
    /// Between -pi and pi, sin t is 0 for t = 0 only. So t = 0 if an enclosure shows that t is between -3 and 3, and the rules for sines show that sin t = 0.
    /// There is an enclosure only if t has a value.
    /// The rules need whole multiples of the arctangents and of pi/12, and for even ones they need no roots.
    /// So t is the sum times a number: for arctan(1)/2 - pi/8 it is 2 arctan 1 - pi/2.
    /// </remarks>
    private bool IsZeroAngle(Dictionary<string, Term> sum)
    {
        var (above, below, value) = (BigInteger.Zero, BigInteger.One, (Term)0);
        foreach (var (product, c) in sum)
        {
            if (product.Any(letter => letter >= FirstPower)) return false;
            value += product.Aggregate(c, (x, letter) => x * letters[letter - 'a'].Function);
            var isPi = product.Length == 1 && letters[product[0] - 'a'].Function is Term.CircleNumber;
            if (!isPi && !product.Any(IsArctan)) continue;
            if (c is not Term.Constant(var number)) return false;
            // The sines of k pi/12 are known.
            if (isPi) number = 12 * number;
            (above, below) = (BigInteger.GreatestCommonDivisor(above, number.Numerator), below / BigInteger.GreatestCommonDivisor(below, number.Denominator) * number.Denominator);
        }
        // An enclosure works out each function in the sum, also those in the arguments of others, and each of these has a letter. That is up to some 5 steps for each.
        work += sum.Count + 5 * letters.Count;
        if (TooMuch) return false;
        var whole = new Rational(2 * below, above);
        if (Enclosure.Of(whole * value, 64) is not { } t || (t.Low + 3).Sign <= 0 || (3 - t.High).Sign <= 0 || t.Low.Sign * t.High.Sign > 0) return false;
        // This one does not look at sums of arctangents, so it ends.
        var other = new Algebra(rootsAreLetters: false, rulesForAngles: true) { work = work };
        var isZero = other.Shows(Term.Sin(whole * value));
        work = other.work;
        return isZero;
    }

    // ---- the letters

    private Fraction? AsLetter(Term function) => Letter(function) is { } letter ? new(new() { [letter.ToString()] = 1 }, One) : null;

    /// <summary>ln |x|, written with simpler logarithms. That is ln x, as ln x has a value and so x is above 0.</summary>
    /// <remarks>With |x| the rules hold for all numbers except 0. So no part of x has to be shown to be above 0.</remarks>
    private Fraction? Ln(Term x)
    {
        if (TooMuch || !RuntimeHelpers.TryEnsureSufficientExecutionStack()) return null;
        if (!knownLogarithms.TryGetValue(x, out var result)) knownLogarithms[x] = result = Worked();
        return result;

        Fraction? Worked()
        {
            switch (x)
            {
                case Term.Constant(var value): return LnOfWhole(BigInteger.Abs(value.Numerator)) is { } n && LnOfWhole(value.Denominator) is { } d ? Difference(n, d) : null;
                // ln |a b| = ln |a| + ln |b|
                case Term.Product(var a, var b): return Ln(a) is { } p && Ln(b) is { } q ? Sum(p, q) : null;
                // ln |a/b| = ln |a| - ln |b|
                case Term.Quotient(var a, var b): return Ln(a) is { } v && Ln(b) is { } w ? Difference(v, w) : null;
                // ln of the root of a = (ln |a|)/2
                case Term.SquareRoot(var a): return Ln(a) is { } r ? Times(new Rational(1, 2), r) : null;
                // ln e^a = a
                case Term.Exponential(var a): return Read(a);
                default: return AsLetter(Term.Ln(x));
            }
        }
    }

    // For n above 0: ln(2^3 5 k) = 3 ln 2 + ln 5 + ln k, for what is left after dividing by 2, 3, 4, ... as often as possible.
    private Fraction? LnOfWhole(BigInteger n)
    {
        Fraction? sum = new(new(), One);
        for (var k = 2; k < 10_000 && n > 1; k++)
        {
            var times = 0;
            for (; (n % k).IsZero; n /= k) times++;
            if (times > 0 && sum is { } before) sum = AsLetter(Term.Ln(k)) is { } ln && Times(times, ln) is { } part ? Sum(before, part) : null;
        }
        return n.IsOne ? sum : sum is { } all && AsLetter(Term.Ln(new Rational(n, 1))) is { } left ? Sum(all, left) : null;
    }

    // The argument is read first, so that the functions in it have their letters before this one is compared with the others.
    private char? Letter(Term function)
    {
        var argument = Argument(function) is { } a ? Read(a) : null;
        var index = letters.FindIndex(letter => letter.Function.GetType() == function.GetType() && HaveEqualArguments(letter, (function, argument)));
        work += letters.Count;
        if (TooMuch) return null;
        if (index < 0)
        {
            index = letters.Count;
            letters.Add((function, argument));
        }
        return (char)('a' + index);
    }

    // pi has no argument, and x and a have none, so there the names have to be equal.
    private bool HaveEqualArguments((Term Function, Fraction? Argument) f, (Term Function, Fraction? Argument) g)
        => Argument(f.Function) is not { } argument ? f.Function == g.Function : ReferenceEquals(argument, Argument(g.Function))
           || f.Argument is { } a && g.Argument is { } b
              && (Difference(a, b) is { } difference && IsZero(difference.Above)
                  // The letter stands for ln |x|, which is ln |-x| too.
                  || f.Function is Term.Logarithm && Sum(a, b) is { } sum && IsZero(sum.Above));

    private static Term? Argument(Term function) => function switch
    {
        Term.CircleNumber or Term.Variable => null,
        Term.SquareRoot(var a) => a,
        Term.Exponential(var a) => a,
        Term.Logarithm(var a) => a,
        Term.Sine(var a) => a,
        Term.Cosine(var a) => a,
        Term.Arctangent(var a) => a,
        _ => throw new InvalidOperationException($"A term of an unknown kind: {function}.")
    };

    // ---- polynomials: for each product of letters, such as "aab", its coefficient

    private static Dictionary<string, Term> One => new() { [""] = 1 };

    private static bool IsOne(Dictionary<string, Term> p) => p.Count == 1 && p.TryGetValue("", out var c) && c is Term.Constant(var value) && value == 1;

    // Over a fraction, such as 3, it is a polynomial again.
    private Fraction? Over(Dictionary<string, Term>? above, Dictionary<string, Term>? below)
        => above is null || below is null ? null
         : below.Count == 1 && below.TryGetValue("", out var c) && c is Term.Constant(var value) && !value.IsZero ? Times(1 / value, new(above, One))
         : new(above, below);

    private Fraction? Times(Fraction x, Fraction y) => Over(Product(x.Above, y.Above), Product(x.Below, y.Below));

    private Fraction? Difference(Fraction x, Fraction y) => Times(-1, y) is { } minus ? Sum(x, minus) : null;

    private Fraction? Times(Rational c, Fraction x) => Product(x.Above, new() { [""] = c }) is { } above ? x with { Above = above } : null;

    private Fraction? Sum(Fraction x, Fraction y)
        => ReferenceEquals(x.Below, y.Below) || Text(x.Below) is { } below && below == Text(y.Below) ? new(Sum(x.Above, y.Above), x.Below)
         : Product(x.Above, y.Below) is { } p && Product(y.Above, x.Below) is { } q ? Over(Sum(p, q), Product(x.Below, y.Below))
         : null;

    // The same text means the same polynomial. Null if a coefficient has roots.
    private static string? Text(Dictionary<string, Term> polynomial)
        => polynomial.Values.All(c => c is Term.Constant) ? string.Join(" ", polynomial.OrderBy(part => part.Key, StringComparer.Ordinal).Select(part => $"{part.Key}:{((Term.Constant)part.Value).Value}")) : null;

    private static Dictionary<string, Term> Sum(Dictionary<string, Term> p, Dictionary<string, Term> q)
    {
        var sum = new Dictionary<string, Term>(p);
        foreach (var (product, c) in q) Add(sum, product, c);
        return sum;
    }

    private static Dictionary<string, Term> Negative(Dictionary<string, Term> p) => p.ToDictionary(part => part.Key, part => Times(-1, part.Value));

    private Dictionary<string, Term>? Product(Dictionary<string, Term> p, Dictionary<string, Term> q)
    {
        if (IsOne(p)) return q;
        if (IsOne(q)) return p;
        var result = new Dictionary<string, Term>();
        foreach (var (a, c) in p)
            foreach (var (b, d) in q)
            {
                work += c is Term.Constant(var v) && d is Term.Constant(var w) ? Steps(v, w) : 10;
                if (TooMuch || a.Length + b.Length > 100) return null;
                var (x, y) = (Split(a), Split(b));
                if (ProductOfPowers(x.Power, y.Power) is not { } power || ProductOfAngles(x.Angle, y.Angle) is not { } sum) return null;
                var others = string.Concat((x.Letters + y.Letters).Order());
                var both = Times(c, d);
                foreach (var (angle, e) in sum) Add(result, others + power + angle, Times(both, e));
            }
        return result;
    }

    // A product of fractions is done at once. One with roots is worked out later, and more than once.
    private static Term Times(Term c, Term d) => (c, d) switch
    {
        (Term.Constant(var x), Term.Constant(var y)) => x * y,
        (Term.Constant(var x), _) when x == 1 => d,
        (_, Term.Constant(var y)) when y == 1 => c,
        (Term.Constant { Value.IsZero: true }, _) or (_, Term.Constant { Value.IsZero: true }) => 0,
        _ => c * d
    };

    // The time for a product of fractions, and for adding it to another, rises with the square of their length.
    private static int Steps(Rational x, Rational y)
    {
        var bits = new[] { x.Numerator, x.Denominator, y.Numerator, y.Denominator }.Sum(n => n.GetBitLength());
        return 1 + (int)Math.Min(bits * bits / 200_000_000, MostWork);
    }

    private static void Add(Dictionary<string, Term> sum, string product, Term c)
    {
        var total = !sum.TryGetValue(product, out var before) ? c : before is Term.Constant(var x) && c is Term.Constant(var y) ? x + y : before + c;
        if (total is Term.Constant { Value.IsZero: true }) sum.Remove(product);
        else sum[product] = total;
    }
}
