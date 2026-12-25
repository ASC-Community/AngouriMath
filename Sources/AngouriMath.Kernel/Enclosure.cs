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

    private Enclosure(Rational low, Rational high) => (Low, High) = (low, high);

    /// <summary>An enclosure of the term's value, with ends of about this many bits. Null if this does not show that it has a value.</summary>
    public static Enclosure? Of(Term term, int bits)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(digits, 1);
        return Of(term, digits, 0, new(ReferenceEqualityComparer.Instance));
    }

    // A part that occurs more than once, such as a in a a, is worked out once.
    private static Enclosure? Of(Term term, int digits, int depth, Dictionary<Term, Enclosure?> known)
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

        // Without this, a power such as (e^10000)^100 would have millions of bits.
        static bool IsWithinLimits(Rational end) => end.IsZero || Math.Abs(Size(end)) <= LargestSize;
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
            // The square root rises.
            case Term.SquareRoot(var a):
                return Of(a, digits, depth + 1, known) is { } r && r.Low.Sign >= 0 ? new(RootBelow(r.Low, digits), RootAbove(r.High, digits)) : null;
            // So does e^x.
            case Term.Exponential(var a):
                return Of(a, digits, depth + 1, known) is { } t && Exp(t.Low, digits) is { } least && Exp(t.High, digits) is { } most ? new(least.Low, most.High) : null;
            // And so does ln x, which has a value for x above 0 only.
            case Term.Logarithm(var a):
                return Of(a, digits, depth + 1, known) is { } u && u.Low.Sign > 0 && Ln(u.Low, digits) is { } lower && Ln(u.High, digits) is { } upper ? new(lower.Low, upper.High) : null;
            case Term.CircleNumber: return PiNear(GuessedPi(digits), digits);
            case Term.Sine(var a):
                return Of(a, digits, depth + 1, known) is { } v && SinAndCos(v.Low, digits) is var (sin, _) ? Widened(sin, v, digits) : null;
            case Term.Cosine(var a):
                return Of(a, digits, depth + 1, known) is { } w && SinAndCos(w.Low, digits) is var (_, cos) ? Widened(cos, w, digits) : null;
            default: throw new InvalidOperationException($"A term of an unknown kind: {term}.");
        }
    }

    private static Enclosure Sum(Enclosure a, Enclosure b, int bits) => Rounded(a.Low + b.Low, a.High + b.High, bits);

    // x y is largest and smallest where x and y are ends.
    private static Enclosure Product(Enclosure a, Enclosure b, int bits)
    {
        Rational[] corners = [a.Low * b.Low, a.Low * b.High, a.High * b.Low, a.High * b.High];
        return Rounded(corners.Aggregate((x, y) => x < y ? x : y), corners.Aggregate((x, y) => x > y ? x : y), bits);
    }

    private static Enclosure Rounded(Rational low, Rational high, int bits) => new(RoundedDown(low, bits), -RoundedDown(-high, bits));

    /// <summary>x rounded down to about this many bits, as m/2^s. A shorter x stays as it is.</summary>
    private static Rational RoundedDown(Rational x, int bits)
    {
        if (x.Numerator.GetBitLength() <= bits && x.Denominator.GetBitLength() <= bits) return x;
        // m/2^k: turn the bits of m after the first ones into zeros. That rounds down for m below 0 too, as >> does.
        if (x.Denominator.IsPowerOfTwo)
            return Math.Max(0, (int)x.Numerator.GetBitLength() - bits) is var last && last == 0 ? x : new((x.Numerator >> last) << last, x.Denominator);
        var s = bits - Size(x);
        return PowerOf2(-s) * Floor(x * PowerOf2(s));
    }

    // sqrt(x) = sqrt(4^s x) / 2^s, and for a whole r: r^2 <= floor(y) exactly if r^2 <= y.
    private static Rational RootBelow(Rational x, int bits)
    {
        if (x.ExactSquareRoot() is { } exact) return exact;
        var s = bits - Size(x) / 2;
        return PowerOf2(-s) * Rational.FloorSquareRoot(Floor(x * PowerOf2(s) * PowerOf2(s)));
    }

    // RootBelow is the root rounded down to a multiple of 2^-s. So one step of 2^-s more is above it.
    private static Rational RootAbove(Rational x, int bits)
        => x.ExactSquareRoot() ?? RootBelow(x, bits) + PowerOf2(Size(x) / 2 - bits);

    /// <summary>About the power of 2 that x is.</summary>
    private static int Size(Rational x) => (int)(x.Numerator.GetBitLength() - x.Denominator.GetBitLength());

    private static Rational PowerOf2(int power) => power >= 0 ? BigInteger.One << power : new Rational(1, BigInteger.One << -power);

    private static BigInteger Floor(Rational x)
    {
        var towards0 = BigInteger.DivRem(x.Numerator, x.Denominator, out var rest);
        return rest.Sign < 0 ? towards0 - 1 : towards0;
    }

    /// <summary>Such as "[1, 3/2]".</summary>
    public override string ToString() => $"[{Low}, {High}]";
}
