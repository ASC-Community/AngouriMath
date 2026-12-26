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

    /// <summary>An enclosure of the term's value, with ends of about this many bits. Null if this does not show that it has a value.</summary>
    /// <remarks>If the term has <see cref="Term.X"/> in it, it is its value for the given x. Without a given x, nothing is shown.</remarks>
    public static Enclosure? Of(Term term, int bits, Rational? x = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(bits, 1);
        return Of(term, bits, x is { } value ? new Enclosure(value, value) : null);
    }

    /// <summary>The same for all x in the enclosure at once. If this is not null, the term has a value for each of them, and all these values are in it.</summary>
    /// <remarks>Proof, from the smallest parts of the term outwards: take one x. Its parts have values that are in their enclosures, and each case of Compute is right for any numbers in those.</remarks>
    internal static Enclosure? Of(Term term, int bits, Enclosure? x) => Of(term, bits, 0, new(ReferenceEqualityComparer.Instance) { [Term.X] = x });

    // A part that occurs more than once, such as a in a a, is worked out once. If known is a Part of the line, this is about the x of that part.
    internal static Enclosure? Of(Term term, int bits, int depth, Dictionary<Term, Enclosure?> known)
    {
        // Nothing is shown about a term that is nested deeper than this: going on would end the program.
        if (depth > 1000 || !RuntimeHelpers.TryEnsureSufficientExecutionStack()) return null;
        if (!known.TryGetValue(term, out var result))
        {
            result = Compute(term, bits, depth, known);
            if (result is { } found && term is not Term.Constant && !(IsWithinLimits(found.Low) && IsWithinLimits(found.High))) result = null;
            known[term] = result;
        }
        return result;

        // Without this, a power such as (e^10000)^100 would have millions of bits.
        static bool IsWithinLimits(Rational end) => end.IsZero || Math.Abs(Size(end)) <= LargestSize;
    }

    private static Enclosure? Compute(Term term, int bits, int depth, Dictionary<Term, Enclosure?> known)
    {
        switch (term)
        {
            case Term.Constant(var value): return OfConstant(value, bits + 1024);
            // Two fractions are added before the sum is rounded. So c - c is 0, and 1 + 10^-5000 - 1 is above 0.
            case Term.Sum(var a, var b) when Fraction(a) + Fraction(b) is { } sum: return OfConstant(sum, bits + 1024);
            case Term.Sum(var a, var b): return Of(a, bits, depth + 1, known) is { } x && Of(b, bits, depth + 1, known) is { } y ? Sum(x, y, bits) : null;
            case Term.Product(var a, var b): return Of(a, bits, depth + 1, known) is { } p && Of(b, bits, depth + 1, known) is { } q ? Product(p, q, bits) : null;
            // a/b = a (1/b). If b is in [l, h], both above 0 or both below 0, then 1/b is in [1/h, 1/l].
            case Term.Quotient(var a, var b):
                return Of(a, bits, depth + 1, known) is { } n && Of(b, bits, depth + 1, known) is { } d && d.Low.Sign * d.High.Sign > 0
                    ? Product(n, new(1 / d.High, 1 / d.Low), bits)
                    : null;
            // The square root rises. For many x at once a can be at least 0 though its enclosure is not, as x - x^2 is from 0 to 1.
            case Term.SquareRoot(var a):
                return Of(a, bits, depth + 1, known) is { } r && (r.Low.Sign >= 0 || known is Part part && part.IsAtLeast0(a)) ? new(r.Low.Sign < 0 ? 0 : RootBelow(r.Low, bits), RootAbove(r.High, bits)) : null;
            // So does e^x.
            case Term.Exponential(var a):
                return Of(a, bits, depth + 1, known) is { } t && Exp(t.Low, bits) is { } least && Exp(t.High, bits) is { } most ? new(least.Low, most.High) : null;
            // And so does ln x, which has a value for x above 0 only.
            case Term.Logarithm(var a):
                return Of(a, bits, depth + 1, known) is { } u && u.Low > 0 && Ln(u.Low, bits) is { } lower && Ln(u.High, bits) is { } upper ? new(lower.Low, upper.High) : null;
            case Term.Variable: return null;
            case Term.CircleNumber: return PiNear(GuessedPi(bits), bits);
            case Term.Sine(var a): return Of(a, bits, depth + 1, known) is { } v ? OfAngle(v, bits, cosine: false) : null;
            case Term.Cosine(var a): return Of(a, bits, depth + 1, known) is { } w ? OfAngle(w, bits, cosine: true) : null;
            // The arctangent rises too.
            case Term.Arctangent(var a):
                return Of(a, bits, depth + 1, known) is { } z && Arctan(z.Low, bits) is { } first && Arctan(z.High, bits) is { } last ? new(first.Low, last.High) : null;
            default: throw new InvalidOperationException($"A term of an unknown kind: {term}.");
        }
    }

    // A difference a - b is written as a + -1 b.
    private static Rational? Fraction(Term term) => term is Term.Constant(var value) ? value : term is Term.Product(Term.Constant(var a), Term.Constant(var b)) ? a * b : null;

    /// <summary>The number itself, or an enclosure of it if it has more bits than this.</summary>
    /// <remarks>
    /// The numerator n is from N 2^i to (N + 1) 2^i, where N is n without its last i bits, and N = n >> i for n below 0 too. The denominator is from D 2^j to (D + 1) 2^j in the same way, and D is above 0.
    /// So n/d is between quotients of these numbers. Without this, one logarithm of a number with 30,000 digits takes as long as a hundred others, and it is worked out again at each point.
    /// </remarks>
    private static Enclosure OfConstant(Rational x, int bits)
    {
        var (i, j) = (Rest(x.Numerator), Rest(x.Denominator));
        if (i == 0 && j == 0) return new(x, x);
        var (n, d) = (First(x.Numerator, i), First(x.Denominator, j));
        var size = PowerOf2(i - j);
        return Product(new(n.Low * size, n.High * size), new(1 / d.High, 1 / d.Low), bits);

        int Rest(BigInteger whole) => (int)Math.Max(0, whole.GetBitLength() - bits);
        static Enclosure First(BigInteger whole, int rest) => new(whole >> rest, (whole >> rest) + (rest == 0 ? 0 : 1));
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

    internal static BigInteger Floor(Rational x)
    {
        var towards0 = BigInteger.DivRem(x.Numerator, x.Denominator, out var rest);
        return rest.Sign < 0 ? towards0 - 1 : towards0;
    }

    /// <summary>Such as "[1, 3/2]".</summary>
    public override string ToString() => $"[{Low}, {High}]";
}
