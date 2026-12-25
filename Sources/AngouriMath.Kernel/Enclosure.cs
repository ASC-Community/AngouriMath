//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Numerics;
using System.Runtime.CompilerServices;

namespace AngouriMath.Kernel;

/// <summary>Two fractions with a real number between them, or equal to one of them.</summary>
/// <remarks>
/// Each operation keeps this true: if x is in a and y is in b, then x + y is in a + b, and so on. An end that is not exact is
/// rounded away from the number. So an enclosure is a proved statement about the number, however rough it is.
/// </remarks>
public readonly partial record struct Enclosure
{
    /// <summary>At most the number.</summary>
    public Rational Low { get; }
    /// <summary>At least the number.</summary>
    public Rational High { get; }

    /// <summary>Beyond 2^32768 and below 2^-32768 nothing is shown: the numbers would be too long.</summary>
    private const int LargestSize = 1 << 15;

    internal Enclosure(Rational low, Rational high) => (Low, High) = (low, high);

    /// <summary>An enclosure of the term's value, with ends of about this many binary digits. Null if this does not show that it has a value.</summary>
    /// <remarks>If the term has <see cref="Term.X"/> in it, it is its value for the given x. Without a given x, nothing is shown.</remarks>
    public static Enclosure? Of(Term term, int digits, Rational? x = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(digits, 1);
        return Of(term, digits, x is { } value ? new Enclosure(value, value) : null);
    }

    /// <summary>The same for all x in the enclosure at once. If this is not null, the term has a value for each of them, and all these values are in it.</summary>
    /// <remarks>Proof, from the smallest parts of the term outwards: take one x. Its parts have values that are in their enclosures, and each case of Worked is right for any numbers in those.</remarks>
    internal static Enclosure? Of(Term term, int digits, Enclosure? x) => Of(term, digits, 0, new(ReferenceEqualityComparer.Instance) { [Term.X] = x });

    // A part that occurs more than once, such as a in a a, is worked out once. If known is a Part of the line, this is about the x of that part.
    internal static Enclosure? Of(Term term, int digits, int depth, Dictionary<Term, Enclosure?> known)
    {
        // Nothing is shown about a term that is nested deeper than this: going on would end the program.
        if (depth > 1000 || !RuntimeHelpers.TryEnsureSufficientExecutionStack()) return null;
        if (!known.TryGetValue(term, out var result))
        {
            result = Worked(term, digits, depth, known);
            if (result is { } found && term is not Term.Constant && !(IsOfUsualSize(found.Low) && IsOfUsualSize(found.High))) result = null;
            known[term] = result;
        }
        return result;

        // Without this, a power such as (e^10000)^100 would have millions of digits.
        static bool IsOfUsualSize(Rational end) => end.IsZero || Math.Abs(Size(end)) <= LargestSize;
    }

    private static Enclosure? Worked(Term term, int digits, int depth, Dictionary<Term, Enclosure?> known)
    {
        switch (term)
        {
            case Term.Constant(var value): return new(value, value);
            case Term.Sum(var a, var b): return Of(a, digits, depth + 1, known) is { } x && Of(b, digits, depth + 1, known) is { } y ? Sum(x, y, digits) : null;
            case Term.Product(var a, var b): return Of(a, digits, depth + 1, known) is { } p && Of(b, digits, depth + 1, known) is { } q ? Product(p, q, digits) : null;
            // a/b = a (1/b). If b is in [l, h], both above 0 or both below 0, then 1/b is in [1/h, 1/l].
            case Term.Quotient(var a, var b):
                return Of(a, digits, depth + 1, known) is { } above && Of(b, digits, depth + 1, known) is { } below && below.Low.Sign * below.High.Sign > 0
                    ? Product(above, new(1 / below.High, 1 / below.Low), digits)
                    : null;
            // The square root rises. For many x at once a can be at least 0 though its enclosure is not, as x - x^2 is from 0 to 1.
            case Term.SquareRoot(var a):
                return Of(a, digits, depth + 1, known) is { } r && (r.Low.Sign >= 0 || known is Part part && part.IsAtLeast0(a)) ? new(r.Low.Sign < 0 ? 0 : RootBelow(r.Low, digits), RootAbove(r.High, digits)) : null;
            // So does e^x.
            case Term.Exponential(var a):
                return Of(a, digits, depth + 1, known) is { } t && Exp(t.Low, digits) is { } least && Exp(t.High, digits) is { } most ? new(least.Low, most.High) : null;
            // And so does ln x, which has a value for x above 0 only.
            case Term.Logarithm(var a):
                return Of(a, digits, depth + 1, known) is { } u && u.Low.Sign > 0 && Ln(u.Low, digits) is { } lower && Ln(u.High, digits) is { } upper ? new(lower.Low, upper.High) : null;
            case Term.Variable: return null;
            case Term.CircleNumber: return PiNear(GuessedPi(digits), digits);
            case Term.Sine(var a):
                return Of(a, digits, depth + 1, known) is { } v && SinAndCos(v.Low, digits) is var (sin, _) ? Widened(sin, v, digits) : null;
            case Term.Cosine(var a):
                return Of(a, digits, depth + 1, known) is { } w && SinAndCos(w.Low, digits) is var (_, cos) ? Widened(cos, w, digits) : null;
            // The arctangent rises too.
            case Term.Arctangent(var a):
                return Of(a, digits, depth + 1, known) is { } z && Arctan(z.Low, digits) is { } first && Arctan(z.High, digits) is { } last ? new(first.Low, last.High) : null;
            default: throw new InvalidOperationException($"A term of an unknown kind: {term}.");
        }
    }

    // x y is largest and smallest where x and y are ends.
    private static Enclosure Product(Enclosure a, Enclosure b, int digits)
    {
        Rational[] corners = [a.Low * b.Low, a.Low * b.High, a.High * b.Low, a.High * b.High];
        return Rounded(corners.Aggregate((x, y) => (x - y).Sign < 0 ? x : y), corners.Aggregate((x, y) => (x - y).Sign > 0 ? x : y), digits);
    }

    private static Enclosure Rounded(Rational low, Rational high, int digits) => new(RoundedDown(low, digits), -RoundedDown(-high, digits));

    /// <summary>The largest m/2^s at most x, with s such that m has about the asked number of digits. A shorter x stays as it is.</summary>
    private static Rational RoundedDown(Rational x, int digits)
    {
        if (x.Numerator.GetBitLength() <= digits && x.Denominator.GetBitLength() <= digits) return x;
        // m/2^k: turn the digits of m after the first ones into zeros. That rounds down for m below 0 too, as >> does.
        if (x.Denominator.IsPowerOfTwo)
            return Math.Max(0, (int)x.Numerator.GetBitLength() - digits) is var last && last == 0 ? x : new((x.Numerator >> last) << last, x.Denominator);
        var s = digits - Size(x);
        return PowerOf2(-s) * Floor(x * PowerOf2(s));
    }

    // sqrt(x) = sqrt(4^s x) / 2^s, and for a whole r: r^2 <= floor(y) exactly if r^2 <= y.
    private static Rational RootBelow(Rational x, int digits)
    {
        if (x.ExactSquareRoot() is { } exact) return exact;
        var s = digits - Size(x) / 2;
        return PowerOf2(-s) * Rational.FloorSquareRoot(Floor(x * PowerOf2(s) * PowerOf2(s)));
    }

    // The next multiple of 2^-s after RootBelow is above the root.
    private static Rational RootAbove(Rational x, int digits)
        => x.ExactSquareRoot() ?? RootBelow(x, digits) + PowerOf2(Size(x) / 2 - digits);

    /// <summary>About the power of 2 that x is.</summary>
    private static int Size(Rational x) => (int)(x.Numerator.GetBitLength() - x.Denominator.GetBitLength());

    private static Rational PowerOf2(int power) => power >= 0 ? BigInteger.One << power : new Rational(1, BigInteger.One << -power);

    internal static BigInteger Floor(Rational x)
    {
        var towards0 = BigInteger.DivRem(x.Numerator, x.Denominator, out var rest);
        return rest.Sign < 0 ? towards0 - 1 : towards0;
    }

    /// <summary>Such as "[1, 3/2]".</summary>
    public override string ToString() => $"[{Low}, {High}]";
}
