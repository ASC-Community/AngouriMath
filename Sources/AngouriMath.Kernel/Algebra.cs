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
/// Every function in the number, such as pi or ln 2, becomes a letter. With letters, a number is a product of whole powers of polynomials, by
/// the rules for adding, multiplying and dividing fractions. See <see cref="Fraction"/>. If all coefficients of a polynomial in the numerator are 0, the number is 0,
/// whatever the letters stand for. Two functions become the same letter only if they are the same function of equal numbers.
/// The coefficients have no functions, only fractions and roots, so <see cref="ZeroBound"/> decides about them.
/// In a number without functions, the roots are the letters.
/// Before ln x becomes a letter, it is written with simpler ones, by the rules at <see cref="Ln"/>.
/// A power of e becomes a letter too, but a product has at most one: e^a e^b = e^(a + b). See <see cref="Reduced(Dictionary{string, Term})"/> for the rest.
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
    /// <summary>A number as a product: the size, times each polynomial to its power. A power below 0 is a factor of the denominator, so 2 (a + 1)^3/b is 2 with (a + 1, 3) and (b, -1).</summary>
    /// <remarks>
    /// The product is not multiplied out before it has to be. So a factor that is in the numerator and in the denominator is seen, and is taken out.
    /// This loses no x, and adds none. All of it is about an x for which the whole claim has a value, with F for an antiderivative. A polynomial p gets a power below 0 only where a part of the claim
    /// is divided by it, or has its logarithm, as for e^(-2 ln p) = p^(-2), or where it is above 0 for every x, as 1 + a^2 for arctan a. So then p is not 0 for this x.
    /// Hence p^m p^n = p^(m + n): if m or n is below 0, p is not 0, and if both are not, it is so for p = 0 too, with p^0 = 1.
    /// No two factors have the same polynomial, by <see cref="Same(Dictionary{string, Term}, Dictionary{string, Term})"/>, so a polynomial has one power.
    /// </remarks>
    private readonly record struct Fraction(Rational Size, (Dictionary<string, Term> Polynomial, int Power)[] Factors);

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
    private readonly Dictionary<(Dictionary<string, Term>, int), Dictionary<string, Term>?> knownPowers = [];
    private readonly Dictionary<string, Dictionary<string, Term>?> knownPairsOfAngles = [];
    private readonly Dictionary<char, Fraction?> knownWithLessArctan = [];
    private readonly List<(Fraction A, Fraction Root)> atLeast0 = [];
    private readonly Dictionary<char, Fraction> rootsWithSimplerForm = [];
    private readonly List<(char Letter, Term A, Fraction Ln)> above0 = [];
    private readonly Dictionary<(int, int), (Fraction Cos, Fraction Sin)?> knownOfArctan = [];
    // Most steps of work take some 0.001 milliseconds, and one with long numbers or many letters up to some 0.05. Beyond this nothing is shown. As a new letter is compared with all others, it also means that there are never more than 400.
    private const int MostWork = 80_000;
    private int work;
    private bool sumsOfArctan;
    private const int MostPower = 1000;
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
            // What takes long there takes long here too, so half of that work counts. Its last step can count for more than was left, but it was not done then.
            work = Math.Min(angles.work, MostWork) / 2;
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

    private bool Shows(Term term) => HasLetters(term) && Read(term) is { } fraction && IsZero(fraction) && !TooMuch;

    // A product is 0 if a factor is. In (|x| + x)(|x| - x) none is 0 for every x, so if there are two sums in it, it is multiplied out too.
    private bool IsZero(Fraction x)
        => Reduced(x) is { } reduced && (HasZero(reduced) || reduced.Factors.Count(factor => factor.Power > 0 && factor.Polynomial.Count > 1) > 1 && Polynomial(reduced, 1) is { } all && Reduced(all) is { } other && HasZero(other));

    private bool HasZero(Fraction x) => x.Size.IsZero || x.Factors.Any(factor => factor.Power > 0 && IsZero(factor.Polynomial));

    private bool IsZero(Dictionary<string, Term> polynomial) => polynomial.Values.All(IsZero) || HasOnlyZeroAngles(polynomial);

    private bool IsZero(Term c)
    {
        if (c is Term.Constant(var value)) return value.IsZero;
        var bound = ZeroBound.Digits(c, 16384, out var parts);
        work += 1 + parts / 5;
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
        work += (int)Math.Min(parts * needed * needed / 2_000_000, MostWork);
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
        if (!known.TryGetValue(term, out var result)) known[term] = result = Worked(term) is { } worked ? atLeast0.Count > 0 ? Reduced(worked) : worked : null;
        return result;
    }

    private Fraction? Worked(Term term)
    {
        // The kernel is asked about left + (-1) right, so for right = 1/4 this is (-1) 1/4. It has to be one fraction.
        if (!HasLetters(term)) return Product("", term is Term.Product(var c, var d) ? Times(c, d) : term);
        // Without room on the stack it is not known whether there is a letter in it.
        if (TooMuch) return null;
        switch (term)
        {
            // a/b + c/d = (a d + c b)/(b d)
            case Term.Sum(var a, var b): return Read(a) is { } x && Read(b) is { } y ? Sum(x, y) : null;
            case Term.Product(var a, var b): return Read(a) is { } p && Read(b) is { } q ? Times(p, q) : null;
            case Term.Quotient(var a, var b): return Read(a) is { } v && Read(b) is { } w ? Over(v, w) : null;
            case Term.Logarithm(var a): return Ln(a);
            case Term.Exponential(var a) when Read(a) is { } exponent: return Exp(exponent);
            // The root of a is e^((ln a)/2), if a is above 0.
            case Term.SquareRoot(var a) when SignOf(a) > 0 && Ln(a) is { } ln && Times(new Rational(1, 2), ln) is { } half: return Exp(half);
            case Term.Sine(var a) when rulesForAngles && Read(a) is { } angle: return SineOrCosine(false, angle) is { } sine ? Of(sine) : null;
            case Term.Cosine(var a) when rulesForAngles && Read(a) is { } angle: return SineOrCosine(true, angle) is { } cosine ? Of(cosine) : null;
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
    /// For the numbers above 0, see <see cref="IsAbove0"/>.
    /// Only the two terms of the claim are searched for b and c. For what the rules write down, nobody has said that it has a value.
    /// </remarks>
    private bool ShowsWithSigns(Term term, Term other)
    {
        atLeast0.Add((new(1, []), new(1, [])));
        var seen = new HashSet<Term>(ReferenceEqualityComparer.Instance);
        var found = new List<Term>();
        FindSigns(term, seen, found);
        FindSigns(other, seen, found);
        if (found.Count == 0) return false;
        foreach (var part in found)
        {
            var a = Argument(part)!;
            if (part is Term.Logarithm) IsAbove0(a);
            if (Read(a) is { } value && value.Factors.Any(factor => factor.Power < 0)) IsAbove0(1 / (a + 1));
        }
        // Each letter ln |u| here comes from the logarithm of a number above 0, so u is not 0. Let a be a number that is not 0 times powers of such u. Then a is not 0, and as sqrt(a) has a value, a is above 0.
        // For sqrt(0 x (x + 17)) the number is 0. This tells nothing about x and x + 17.
        foreach (var part in found)
            if (part is Term.SquareRoot(var a) && Read(a) is { Size.IsZero: false } value && value.Factors.All(factor => letters.Exists(letter => letter is (Term.Logarithm, { Factors: [(var u, 1)] }) && Same(u, factor.Polynomial)))) IsAbove0(a);
        // What was read before that is right too, but not in its simplest form.
        known.Clear();
        knownPowersTakenOut.Clear();
        foreach (var part in found) IsAtLeast0(Read(Argument(part)!), Read(Term.Sqrt(Argument(part)!)));
        // The root of 1/a^2 is 1/a, as a is above 0. That is of use only for a root in the claim, and a long list takes much work.
        foreach (var (_, a, _) in above0)
        {
            IsAtLeast0(Read(a), Read(Term.Sqrt(a)));
            if (found.Exists(part => part is Term.SquareRoot)) IsAtLeast0(Read(1 / (a * a)), Read(1 / a));
        }
        // A root without a simpler form is right too. So half of the work is kept for what follows.
        for (var letter = 'a'; letter < 'a' + letters.Count && work < MostWork / 2; letter++)
            if (letters[letter - 'a'] is (Term.SquareRoot, { } a) && AsProduct(a, letter) is var (k, root) && SignOf(k) > 0 && Read(Term.Sqrt(k)) is { } rootOfK && Times(rootOfK, root) is { } simpler)
                rootsWithSimplerForm[letter] = simpler;
        // What was read before that is right too, but without these simpler forms. So ln(1 + |x|) can be the letter ln(1 + x) from here on.
        known.Clear();
        knownLogarithms.Clear();
        return Shows(term);
    }

    // The parts of a part come first, as in Read.
    private void FindSigns(Term term, HashSet<Term> seen, List<Term> found)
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
        if (a is not null) FindSigns(a, seen, found);
        if (b is not null) FindSigns(b, seen, found);
        if (term is Term.SquareRoot or Term.Logarithm && HasLetters(a!)) found.Add(term);
    }

    private void IsAtLeast0(Fraction? a, Fraction? root)
    {
        if (a is { } x && root is { } y && !atLeast0.Exists(other => Same(other.Root, y))) atLeast0.Add((x, y));
    }

    /// <summary>Remembers that this number is above 0, with its logarithm.</summary>
    /// <remarks>
    /// It has to be above 0 at each point that the claim is about, or a sign that follows is wrong, and so is each letter ln |u| for a factor u of it, as u could be 0.
    /// It is a for a part ln a, or 1/(a + 1) for a part ln a or sqrt(a), as a is at least 0 there. It is also a for a part sqrt(a), if a is not 0 there.
    /// For a = u/v that is v/(u + v). So for ln((1 + x)/(1 - x)) it is (1 - x)/2, and 1 - x is above 0.
    /// The logarithm of a = u/v is ln |u| - ln |v|. So e^(3/2 ln |u| - 3/2 ln |v| + c) is a sqrt(a) e^c, whatever the signs of u and v are. See <see cref="TakeOutPowers"/>.
    /// For this each number has a letter ln |u| of its own, that is there once in its logarithm, and not in the others. If a and b are above 0, so are 1/a, a/b^n, and a/u^2 for each u that is not 0.
    /// </remarks>
    private void IsAbove0(Term term)
    {
        // A power of e is above 0 anyway. For e^(ln |x|) the letter would be ln |x|, and then this power would be written with itself.
        if (Read(term) is not { } value || value.Factors.Any(factor => factor.Polynomial.Count == 1 && factor.Polynomial.Keys.First() is [>= FirstPower and < FirstAngle]) || Ln(term) is not { } ln) return;
        (term, ln) = Simpler(term, ln);
        for (var letter = 'a'; letter < 'a' + letters.Count; letter++)
        {
            // The sign of a number without x is known already.
            if (letters[letter - 'a'].Function is not Term.Logarithm(var x) || SignOf(x) != 0 || NumberOf(letter, ln) is var n && n != 1 && n != -1) continue;
            var others = above0.ToArray();
            above0.Clear();
            above0.Add((letter, n == 1 ? term : 1 / term, ln with { Size = n * ln.Size }));
            foreach (var other in others)
            {
                var (a, lnOfA) = Simpler(other.A, other.Ln);
                above0.Add((other.Letter, a, lnOfA));
            }
            return;
        }
    }

    // a over whole powers of these numbers, and over even powers of others, and its logarithm. The letters of these numbers are not in it, and others are there less than 2 times, if a has only whole powers.
    private (Term A, Fraction Ln) Simpler(Term a, Fraction ln)
    {
        foreach (var (letter, b, lnOfB) in above0) Divide(Floor(NumberOf(letter, ln)), b, lnOfB);
        for (var letter = 'a'; letter < 'a' + letters.Count; letter++)
            if (letters[letter - 'a'].Function is Term.Logarithm(var x) && NumberOf(letter, ln) is var c) Divide(c.Numerator / (2 * c.Denominator), x * x, Product(letter.ToString(), 2));
        return (a, ln);

        // A very high power is left as it is.
        void Divide(BigInteger n, Term b, Fraction lnOfB)
        {
            if (n.IsZero || BigInteger.Abs(n) > 100 || Times(new Rational(-n, 1), lnOfB) is not { } less || Sum(ln, less) is not { } left) return;
            for (var k = 0; k < BigInteger.Abs(n); k++) a = n.Sign > 0 ? a / b : a * b;
            ln = left;
        }
    }

    // The c for which the number is c times the letter, and other products. It is 0 if the number has a denominator.
    private Rational NumberOf(char letter, Fraction number)
        => Polynomial(number, -1) is { } below && IsOne(below) && Polynomial(number, 1) is { } above && above.TryGetValue(letter.ToString(), out var c) && c is Term.Constant(var value) ? value : 0;

    // k and sqrt(b) sqrt(c), if this shows that a = k b c. For a/(b c) = p/q that is p = k q: all that was taken out is the same in a and in b c, so a = k b c also where b c is 0. Here k is a number, and b and c are from the list.
    // If rootOfA is the letter for the root of a, that is not used for b and c. Neither is a root that has a simpler form. So no root is written with itself in the end.
    private (Term K, Fraction Root)? AsProduct(Fraction a, char? rootOfA = null)
    {
        var others = atLeast0.FindAll(other => !other.Root.Factors.Any(factor => factor.Polynomial.Keys.Any(product => product.Any(letter => letter == rootOfA || rootsWithSimplerForm.ContainsKey(letter)))));
        for (var i = 0; i < others.Count; i++)
            for (var j = i; j < others.Count; j++)
                if (Times(others[i].A, others[j].A) is { } product && Over(a, product) is { } ratio && Polynomial(ratio, 1) is { } p && Polynomial(ratio, -1) is { } q && Ratio(p, q) is { } k && Times(others[i].Root, others[j].Root) is { } root)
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

    // A product is written as letters for other functions, then at most one power of e, then at most one sine or cosine.
    private static (string Letters, string Power, string Angle) Split(string product)
    {
        var angle = product != "" && product[^1] >= FirstAngle ? 1 : 0;
        var power = product.Length > angle && product[^(angle + 1)] >= FirstPower ? 1 : 0;
        return (product[..^(power + angle)], product[^(power + angle)..^angle], product[^angle..]);
    }

    // ---- powers of e

    private const char FirstPower = '\u1000';

    private Fraction? Exp(Fraction exponent) => Power(exponent) is { } power ? Product(power, 1) : null;

    // The letter for e^exponent, and no letter for e^0. Equal exponents have the same letter.
    // Each new one is compared with all others, and that is counted, so there are at most 400 here too. The other letters never come near FirstPower.
    private string? Power(Fraction exponent)
    {
        if (IsZero(exponent)) return "";
        var index = exponents.FindIndex(other => Same(other, exponent));
        if (index < 0) work += exponents.Count;
        if (index < 0) index = exponents.FindIndex(other => Difference(other, exponent) is { } difference && IsZero(difference));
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
        if (IsZero(angle)) return Written("", cosine ? SineOf(k + 6) : SineOf(k), "", 0);
        if (IndexOf(angle) is not var (index, sign)) return null;
        var (sin, cos) = (((char)(FirstAngle + 2 * index)).ToString(), ((char)(FirstAngle + 2 * index + 1)).ToString());
        return cosine ? Written(cos, SineOf(k + 6), sin, Times(-sign, SineOf(k))) : Written(sin, Times(sign, SineOf(k + 6)), cos, SineOf(k));
    }

    // The index of the angle, with the sign 1, or that of the opposite one, with the sign -1.
    private (int Index, int Sign)? IndexOf(Fraction angle)
    {
        // Most are found by looking, and that only saves time.
        var (index, sign) = (angles.FindIndex(other => Same(other, angle)), 1);
        if (index < 0) (index, sign) = (angles.FindIndex(other => Same(other, angle with { Size = -angle.Size })), -1);
        // Each new one is compared with all others, and that is counted, so there are never more than 400 angles.
        if (index < 0) work += angles.Count;
        if (index < 0) (index, sign) = (angles.FindIndex(other => Difference(other, angle) is { } difference && IsZero(difference)), 1);
        if (index < 0) (index, sign) = (angles.FindIndex(other => Sum(other, angle) is { } sum && IsZero(sum)), -1);
        if (TooMuch) return null;
        if (index < 0)
        {
            (index, sign) = (angles.Count, 1);
            angles.Add(angle);
        }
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
    private Rational NumberOf(int letter, Fraction angle)
    {
        // For pi in (3 pi^2 + 1)/(4 pi) it is 3/4: the number before pi times the last product below, over the number before that product.
        // A below that is 0 means that there is no value. The term has one, so this is not met, and any number will do.
        if (Polynomial(angle, 1) is not { } p || Polynomial(angle, -1) is not { } q || q.Keys.Max(StringComparer.Ordinal) is not { } last) return 0;
        return p.TryGetValue(string.Concat(((char)('a' + letter) + last).Order()), out var c) && c is Term.Constant(var above) && q[last] is Term.Constant(var below) && !below.IsZero ? above / below : 0;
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
    private (Fraction Cos, Fraction Sin)? OfArctan(int letter, int n)
    {
        if (letters[letter] is not (Term.Arctangent(var a), { } t)) return null;
        if (knownOfArctan.TryGetValue((letter, n), out var known)) return known;
        (Fraction, Fraction)? result = null;
        if (n == 1)
        {
            if (Read(1 / Term.Sqrt(1 + a * a)) is { } cos && Times(t, cos) is { } sin) result = (cos, sin);
        }
        else if ((n == 2 ? (new(1, []), t) : OfArctan(letter, n / 2)) is var (c, s) && Times(c, c) is { } cc && Times(s, s) is { } ss && Times(c, s) is { } cs
                 && Sum(cc, ss) is { } all && Difference(cc, ss) is { } x && Over(x, all) is { } cosine && Times(2, cs) is { } y && Over(y, all) is { } sine)
            result = (cosine, sine);
        return knownOfArctan[(letter, n)] = result;
    }

    /// <summary>The sine or cosine for this letter, if its angle is c arctan a + b with c above 1/2 or below -1/2, written with a c that is closer to 0. Otherwise null.</summary>
    /// <remarks>
    /// For t = n arctan a: sin(b + t) = sin b cos t + cos b sin t and cos(b + t) = cos b cos t - sin b sin t.
    /// <see cref="Reduced(Dictionary{string, Term})"/> asks again until c is from -1/2 to 1/2. So a whole c becomes 0.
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
            if (OfArctan(arctan, n) is not var (cos, sin)) continue;
            return knownWithLessArctan[letter] = Sum(angle, Product(((char)('a' + arctan)).ToString(), -n * c.Sign)) is { } b
                && SineOrCosine(cosine, b) is { } same && SineOrCosine(!cosine, b) is { } other && Times(Of(same), cos) is { } x && Times(Of(other), sin) is { } y && Times(cosine ? -c.Sign : c.Sign, y) is { } z
                ? Sum(x, z)
                : null;
        }
        return null;
    }

    /// <summary>The same number without sqrt(a) sqrt(a), as that is a, without powers such as e^(3 ln x + a), as that is x^3 e^a, and without sines such as sin(arctan x + a).</summary>
    private Fraction? Reduced(Fraction x)
    {
        Fraction? result = new(x.Size, []);
        foreach (var (polynomial, power) in x.Factors)
        {
            // A letter to a power is one product again, as Reduced looks for sqrt(a) sqrt(a) in that. And e^a to the power n is e^(n a).
            var letter = polynomial.Count == 1 ? polynomial.Keys.First() : "";
            var whole = letter is [< FirstPower] ? Reduced(new Dictionary<string, Term> { [new(letter[0], Math.Abs(power))] = 1 }) is { } roots ? ToThe(roots, Math.Sign(power)) : null
                : letter is [< FirstAngle] && power != 1 ? Times(power, exponents[letter[0] - FirstPower]) is { } exponent && Exp(exponent) is { } e ? Reduced(e) : null
                : Reduced(polynomial) is { } reduced ? ToThe(reduced, power) : null;
            result = result is { } before && whole is { } factor ? Times(before, factor) : null;
        }
        return result;
    }

    /// <summary>The same for one of its polynomials.</summary>
    private Fraction? Reduced(Dictionary<string, Term> polynomial)
    {
        if (TooMuch || !RuntimeHelpers.TryEnsureSufficientExecutionStack()) return null;
        // First sqrt(a) sqrt(a) = a, wherever the root has a value. A number does not need it: its root is a power of e as soon as it is shown to be above 0.
        var hasRoots = letters.Exists(letter => letter.Function is Term.Variable) && polynomial.Keys.Any(product => SquareOfRoot(product) is not null);
        // The sines come first. What is below them can have powers of e, so if both were done together, each round would bring in new powers.
        var hasArctan = !hasRoots && polynomial.Keys.Any(product => Split(product).Angle is var angle && angle != "" && WithLessArctan(angle[0]) is not null);
        if (!hasRoots && !hasArctan && !polynomial.Keys.Any(product => Split(product).Power is var power && power != "" && TakeOutPowers(power[0]) is not null)) return Of(polynomial);
        var parts = new List<Fraction>();
        foreach (var (product, c) in polynomial)
        {
            Fraction? part = Product(product, c);
            var (others, power, angle) = Split(product);
            if (hasRoots)
            {
                if (SquareOfRoot(product) is var (left, a, n)) part = ToThe(a, n) is { } whole ? Times(Product(left, c), whole) : null;
            }
            else if (hasArctan)
            {
                if (angle != "" && WithLessArctan(angle[0]) is { } less) part = Times(Product(others + power, c), less);
            }
            else if (power != "" && TakeOutPowers(power[0]) is var (factor, rest))
                part = Exp(rest) is { } e && Times(Product(others + angle, c), factor) is { } p ? Times(p, e) : null;
            if (part is not { } found) return null;
            parts.Add(found);
        }
        work++;
        return Sum([.. parts]) is { } sum && !TooMuch ? Reduced(sum) : null;
    }

    // For sqrt(a) sqrt(a) b it is b and a, and for sqrt(a) b it is b and the simpler form of sqrt(a), if there is one. Otherwise null. Equal letters are next to each other.
    private (string Others, Fraction A, int Power)? SquareOfRoot(string product)
    {
        for (var k = 0; k < product.Length; k++)
            if (rootsWithSimplerForm.TryGetValue(product[k], out var simpler)) return (product.Remove(k, 1), simpler, 1);
            else if (k > 0 && product[k] == product[k - 1] && product[k] < FirstPower && letters[product[k] - 'a'] is (Term.SquareRoot, { } a) && product.Count(letter => letter == product[k]) / 2 is var n) return (product.Remove(k - 1, 2 * n), a, n);
        return null;
    }

    // e^(c ln x + a) = x^n e^((c - n) ln x + a), with n the whole part of c, and with square roots of x in the same way. Null if there is nothing to take out.
    private (Fraction Factor, Fraction Remaining)? TakeOutPowers(char power)
    {
        if (knownPowersTakenOut.TryGetValue(power, out var known)) return known;
        // Null while this is worked out: then it never waits for itself.
        knownPowersTakenOut[power] = null;
        var exponent = exponents[power - FirstPower];
        // First a^c for each a that is above 0. Here c is how often the letter of a is there, without a fraction of 0 up to 1. See below for the roots in c.
        // Then e^(the rest) is asked for its parts again, and what follows here is done.
        Fraction first = new(1, []);
        foreach (var (letter, a, ln) in above0)
        {
            var c = NumberOf(letter, exponent);
            var roots = PartOverPowerOf2(c);
            var whole = Floor(c - roots);
            if (whole.IsZero && roots.IsZero) continue;
            if (Read(a) is not { } x || ToThe(x, whole) is not { } p || Read(Roots(a, roots)) is not { } root || Times(p, root) is not { } part || Times(first, part) is not { } product
                || Times(-(whole + roots), ln) is not { } less || Sum(exponent, less) is not { } left) return null;
            (first, exponent) = (product, left);
        }
        if (!Same(exponent, exponents[power - FirstPower])) return knownPowersTakenOut[power] = (first, exponent);
        Fraction? rest = exponent;
        var taken = new List<(Fraction X, Term Size, BigInteger Whole, Rational Roots)>();
        var name = "";
        if (Polynomial(exponent, 1) is { } above && Polynomial(exponent, -1) is { } below && IsOne(below))
            foreach (var (product, c) in above)
            {
                if (product.Length != 1 || product[0] >= FirstPower || c is not Term.Constant(var value)) continue;
                if (letters[product[0] - 'a'] is not (Term.Logarithm(var x), { } argument)) continue;
                // c = whole + roots + a fraction of 0 up to 1, where roots is 1/2, 1/4, 3/4, 1/8, ...: these are square roots of x.
                // For an x without functions they can be part of a coefficient.
                var roots = rootsAreLetters || HasLetters(x) ? 0 : PartOverPowerOf2(value);
                var whole = Floor(value - roots);
                // The letter stands for ln |x|, so its power is |x|.
                var sign = whole.IsZero && roots.IsZero ? 0 : SignOf(x);
                // For an even n, |x|^n is x^n.
                if (sign == 0 && atLeast0.Count > 0) (sign, roots, whole) = (1, 0, 2 * Floor(value / 2));
                if (sign == 0 || whole.IsZero && roots.IsZero) continue;
                if (Times(sign, argument) is not { } size) return knownPowersTakenOut[power] = null;
                taken.Add((size, sign > 0 ? x : -1 * x, whole, roots));
                name += $"{product}{whole + roots} ";
                rest = rest is { } r ? Sum(r, Product(product, -(roots + whole))) : null;
            }
        if (taken.Count == 0) return knownPowersTakenOut[power] = null;
        // This only saves time: the same powers are met again and again.
        if (!knownFactors.TryGetValue(name, out var factor))
        {
            factor = new(1, []);
            foreach (var (x, size, whole, roots) in taken)
            {
                factor = factor is { } f && ToThe(x, whole) is { } g ? Times(f, g) : null;
                if (!roots.IsZero) factor = factor is { } h ? Times(h, Product("", Roots(size, roots))) : null;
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
        if (BigInteger.Abs(n) > MostPower || n.Sign < 0 && x.Size.IsZero) return null;
        Rational size = 1;
        for (var k = 0; k < BigInteger.Abs(n) && !TooMuch; k++)
        {
            work += Steps(size, x.Size) - 1;
            size *= x.Size;
        }
        return Of(n.Sign < 0 ? 1 / size : size, x.Factors.Select(factor => (factor.Polynomial, factor.Power * (int)n)));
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
            value += TermOf(KeyValuePair.Create(product, c));
            var isPi = product.Length == 1 && letters[product[0] - 'a'].Function is Term.CircleNumber;
            if (!isPi && !product.Any(IsArctan)) continue;
            if (c is not Term.Constant(var number)) return false;
            // The sines of k pi/12 are known.
            if (isPi) number = 12 * number;
            (above, below) = (BigInteger.GreatestCommonDivisor(above, number.Numerator), below / BigInteger.GreatestCommonDivisor(below, number.Denominator) * number.Denominator);
        }
        // An enclosure works out each function in the sum, also those in the arguments of others, and each of these has a letter. That is up to some 20 steps for each.
        work += 4 * sum.Count + 20 * letters.Count;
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

    // A product of letters with its coefficient, as a term.
    private Term TermOf(KeyValuePair<string, Term> part) => part.Key.Aggregate(part.Value, (x, letter) => Times(x, letters[letter - 'a'].Function));

    private Fraction? AsLetter(Term function) => Letter(function) is { } letter ? Product(letter.ToString(), 1) : null;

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
                default:
                    // With signs: ln |s p^m q^n| = ln |s| + m ln |p| + n ln |q|, for the factors of x. None of them is 0, as x is not. A factor with a power of e has no term here.
                    if (atLeast0.Count == 0 || Read(x) is not { } f || f is { Factors: [(_, 1)] } && (f.Size == 1 || f.Size == -1) || f.Factors.Any(factor => factor.Polynomial.Keys.Any(product => product.Any(letter => letter >= FirstPower))))
                        return AsLetter(Term.Ln(x));
                    var sum = Ln(f.Size);
                    foreach (var (polynomial, power) in f.Factors)
                        sum = sum is { } before && Ln(polynomial.Select(TermOf).Aggregate((y, z) => y + z)) is { } one && Times(power, one) is { } part ? Sum(before, part) : null;
                    return sum;
            }
        }
    }

    // For n above 0: ln(2^3 5 k) = 3 ln 2 + ln 5 + ln k, for what is left after dividing by 2, 3, 4, ... as often as possible.
    private Fraction? LnOfWhole(BigInteger n)
    {
        Fraction? sum = new(0, []);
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
              && (Difference(a, b) is { } difference && IsZero(difference)
                  // The letter stands for ln |x|, which is ln |-x| too.
                  || f.Function is Term.Logarithm && Sum(a, b) is { } sum && IsZero(sum));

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

    private Fraction Product(string product, Term c) => c is Term.Constant { Value.IsZero: true } ? new(0, []) : Of(new() { [product] = c });

    // The last coefficient is taken out, and each letter that is in all products. So 2 a x + 2 a b and 3 x + 3 b both have the factor x + b.
    // With a root in a coefficient that would only make the coefficients longer: two with roots are not compared, see Same.
    private Fraction Of(Dictionary<string, Term> polynomial)
    {
        if (polynomial.Keys.Max(StringComparer.Ordinal) is not { } last) return new(0, []);
        var size = polynomial.Values.All(c => c is Term.Constant { Value.IsZero: false }) && polynomial[last] is Term.Constant(var value) ? value : 1;
        foreach (var c in polynomial.Values)
            if (!TooMuch && size != 1 && c is Term.Constant(var d)) work += Steps(size, d) - 1;
        var all = polynomial.Keys.Aggregate(last, InBoth);
        // Taking a letter out of a product takes some 0.0001 milliseconds.
        work += (int)Math.Min((long)polynomial.Count * all.Length / 10, MostWork);
        var letters = all.GroupBy(letter => letter).Select(same => (Letter: same.Key.ToString(), Power: same.Count())).ToArray();
        var rest = size == 1 && all == "" ? polynomial : polynomial.ToDictionary(part => Without(part.Key, all)!, part => Times(1 / size, part.Value));
        return new(size, [.. letters.Select(part => (new Dictionary<string, Term> { [part.Letter] = 1 }, part.Power)), .. IsOne(rest) ? [] : new[] { (rest, 1) }]);
    }

    // The letters that both products have: aab for aabc and aabbd. The letters of a product are in order, so one pass is enough.
    private static string InBoth(string a, string b)
    {
        if (a == "") return a;
        var (both, j) = (new System.Text.StringBuilder(), 0);
        foreach (var letter in a)
        {
            while (j < b.Length && b[j] < letter) j++;
            if (j < b.Length && b[j] == letter) (both, j) = (both.Append(letter), j + 1);
        }
        return both.ToString();
    }

    // Null for a power above 1000 or below -1000. So none is ever too large for an int.
    private static Fraction? Of(Rational size, IEnumerable<(Dictionary<string, Term> Polynomial, int Power)> factors)
        => factors.Where(factor => factor.Power != 0).ToArray() is var all && all.All(factor => Math.Abs(factor.Power) <= MostPower) ? new(size, all) : null;

    private static bool Same(Dictionary<string, Term> p, Dictionary<string, Term> q)
        => ReferenceEquals(p, q) || p.Count == q.Count && p.All(part => q.TryGetValue(part.Key, out var c) && (ReferenceEquals(c, part.Value) || c is Term.Constant(var x) && part.Value is Term.Constant(var y) && x == y));

    private static bool Same(Fraction x, Fraction y) => x.Size == y.Size && x.Factors.Length == y.Factors.Length && x.Factors.All(factor => PowerIn(y, factor.Polynomial) == factor.Power);

    private static int PowerIn(Fraction x, Dictionary<string, Term> polynomial) => x.Factors.FirstOrDefault(factor => Same(factor.Polynomial, polynomial)).Power;

    // The numerator, for the sign 1, or the denominator, for the sign -1. It is multiplied out.
    private Dictionary<string, Term>? Polynomial(Fraction x, int sign)
    {
        var result = sign > 0 ? new() { [""] = x.Size } : One;
        foreach (var (polynomial, power) in x.Factors)
            if (sign * power > 0)
                if (PowerOf(polynomial, sign * power) is { } all && Product(result, all) is { } product) result = product;
                else return null;
        return result;
    }

    private Dictionary<string, Term>? PowerOf(Dictionary<string, Term> polynomial, int n)
    {
        if (knownPowers.TryGetValue((polynomial, n), out var result)) return result;
        result = n == 1 ? polynomial : PowerOf(polynomial, n / 2) is { } p && PowerOf(polynomial, n - n / 2) is { } q ? Product(p, q) : null;
        return knownPowers[(polynomial, n)] = result;
    }

    private Fraction? Times(Fraction x, Fraction y)
    {
        work += Steps(x.Size, y.Size) - 1 + x.Factors.Length * y.Factors.Length / 100;
        if (TooMuch) return null;
        if (x.Size.IsZero || y.Size.IsZero) return new(0, []);
        return Of(x.Size * y.Size, x.Factors.Select(factor => (factor.Polynomial, factor.Power + PowerIn(y, factor.Polynomial))).Concat(y.Factors.Where(factor => PowerIn(x, factor.Polynomial) == 0)));
    }

    private Fraction? Times(Rational c, Fraction x) => Times(new Fraction(c, []), x);

    private Fraction? Over(Fraction x, Fraction y) => ToThe(y, -1) is { } inverse ? Times(x, inverse) : null;

    private Fraction? Difference(Fraction x, Fraction y) => Sum(x, y with { Size = -y.Size });

    // a c + b c = (a + b) c. Here c has each factor to the lowest power that it has in all of them, and that is 0 where it is not met. So a/(b c) + d/b^2 = (a b + c d)/(b^2 c).
    // After that no power in a and b is below 0, and they are multiplied out. A factor of c that is 0 for some x is no harm: p^n = p^m p^(n - m) for m from 0 to n too.
    private Fraction? Sum(params Fraction[] all)
    {
        all = [.. all.Where(x => !x.Size.IsZero)];
        if (all.Length < 2) return all.Length == 0 ? new(0, []) : all[0];
        var common = all[0] with { Size = 1 };
        foreach (var x in all.Skip(1))
            common = new(1, [.. common.Factors.Select(factor => (factor.Polynomial, Power: Math.Min(factor.Power, PowerIn(x, factor.Polynomial)))).Where(factor => factor.Power != 0),
                             .. x.Factors.Where(factor => factor.Power < 0 && PowerIn(common, factor.Polynomial) == 0)]);
        var sum = new Dictionary<string, Term>();
        foreach (var x in all)
        {
            if (Over(x, common) is not { } left || Polynomial(left, 1) is not { } part) return null;
            work += 1 + part.Count / 10;
            foreach (var (product, c) in part) Add(sum, product, c);
        }
        return Times(Of(sum), common);
    }

    private static Dictionary<string, Term> Sum(Dictionary<string, Term> p, Dictionary<string, Term> q)
    {
        var sum = new Dictionary<string, Term>(p);
        foreach (var (product, c) in q) Add(sum, product, c);
        return sum;
    }

    private Dictionary<string, Term>? Product(Dictionary<string, Term> p, Dictionary<string, Term> q)
    {
        if (IsOne(p)) return q;
        if (IsOne(q)) return p;
        var result = new Dictionary<string, Term>();
        foreach (var (a, c) in p)
            foreach (var (b, d) in q)
            {
                work += c is Term.Constant(var v) && d is Term.Constant(var w) ? Steps(v, w) : 10;
                if (TooMuch || a.Length + b.Length > 200) return null;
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
        return 1 + (int)Math.Min(bits * bits / 12_500_000, MostWork);
    }

    private static void Add(Dictionary<string, Term> sum, string product, Term c)
    {
        var total = !sum.TryGetValue(product, out var before) ? c : before is Term.Constant(var x) && c is Term.Constant(var y) ? x + y : before + c;
        if (total is Term.Constant { Value.IsZero: true }) sum.Remove(product);
        else sum[product] = total;
    }
}
