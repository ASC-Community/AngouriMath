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
/// </remarks>
internal sealed class Algebra
{
    private readonly record struct Fraction(Dictionary<string, Term> Above, Dictionary<string, Term> Below);

    private readonly bool rootsAreLetters;
    private readonly List<(Term Function, Fraction? Argument)> letters = [];
    private readonly Dictionary<Term, Fraction?> known = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<Term, bool> knownToHaveLetters = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<Term, Fraction?> knownLogarithms = new(ReferenceEqualityComparer.Instance);
    // One step of work takes up to some 0.1 milliseconds. Beyond this nothing is shown. As a new letter is compared with all others, it also means that there are never more than 200.
    private const int MostWork = 20_000;
    private int work;
    private bool TooMuch => work > MostWork;

    private Algebra(bool rootsAreLetters) => this.rootsAreLetters = rootsAreLetters;

    /// <summary>True if this shows that the term is 0. The term has to have a value, so nothing in it is divided by 0.</summary>
    public static bool ShowsZero(Term term)
    {
        var algebra = new Algebra(rootsAreLetters: false);
        if (!algebra.HasLetters(term)) algebra = new(rootsAreLetters: true);
        return algebra.Shows(term);
    }

    private bool Shows(Term term) => HasLetters(term) && Read(term) is { } fraction && IsZero(fraction.Above) && !TooMuch;

    private bool IsZero(Dictionary<string, Term> polynomial) => polynomial.Values.All(IsZero);

    private bool IsZero(Term c)
    {
        if (c is Term.Constant(var value)) return value.IsZero;
        var bound = ZeroBound.Digits(c, 16384, out var parts);
        work += 1 + parts / 20;
        if (TooMuch || Enclosure.Of(c, 64) is { } near && near.Low.Sign * near.High.Sign > 0) return false;
        if (bound is not { } bits)
        {
            // It has too many roots, so here too each root becomes a letter.
            var other = new Algebra(rootsAreLetters: true) { work = work };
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
    private Fraction? Read(Term term)
    {
        if (TooMuch || !RuntimeHelpers.TryEnsureSufficientExecutionStack()) return null;
        if (!known.TryGetValue(term, out var result)) known[term] = result = Worked(term);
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
            default: return AsLetter(term);
        }
    }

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

    private bool HaveEqualArguments((Term Function, Fraction? Argument) f, (Term Function, Fraction? Argument) g)
        => ReferenceEquals(Argument(f.Function), Argument(g.Function))
           || f.Argument is { } a && g.Argument is { } b && Difference(a, b) is { } difference && IsZero(difference.Above);

    private static Term? Argument(Term function) => function switch
    {
        Term.CircleNumber => null,
        Term.SquareRoot(var a) => a,
        Term.Exponential(var a) => a,
        Term.Logarithm(var a) => a,
        Term.Sine(var a) => a,
        Term.Cosine(var a) => a,
        _ => throw new InvalidOperationException($"A term of an unknown kind: {function}.")
    };

    // ---- polynomials: for each product of letters, such as "aab", its coefficient

    private static Dictionary<string, Term> One => new() { [""] = 1 };

    private static bool IsOne(Dictionary<string, Term> p) => p.Count == 1 && p.TryGetValue("", out var c) && c is Term.Constant(var value) && value == 1;

    private static Fraction? Over(Dictionary<string, Term>? above, Dictionary<string, Term>? below) => above is null || below is null ? null : new(above, below);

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
                Add(result, string.Concat((a + b).Order()), Times(c, d));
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
