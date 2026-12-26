//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Numerics;

namespace AngouriMath.Kernel;

/// <summary>Finds numbers between the roots of a polynomial. Nothing here has to be right: <see cref="Inequality"/> checks what it uses.</summary>
/// <remarks>
/// By Descartes' rule of signs: with w = 1/(1 + t), the numbers w from 0 to 1 are those for t above 0. If the coefficients of (1 + t)^n p(1/(1 + t)) change their sign
/// never or once, p has no root or one root between 0 and 1. Otherwise this is asked for both halves.
/// </remarks>
internal static class Separation
{
    // In microseconds, about.
    private const double MostWork = 2_000_000;

    /// <summary>Numbers s0, ..., sk with one of the k real roots between each two neighbours. Null if they are not found with a limited amount of work.</summary>
    /// <remarks>The polynomial is not 0 and has simple roots.</remarks>
    public static List<Rational>? Of(Polynomial p)
    {
        if (p.Degree == 0) return [0];
        // All roots are between -b and b, for b = 2^e: if x is one, |x|^k is below 2^k |a[n - k]/a[n]| for some k.
        var a = p.Coefficients;
        var e = Enumerable.Range(1, p.Degree).Where(k => !a[p.Degree - k].IsZero).Select(k => 1 + (Size(a[p.Degree - k] / a[p.Degree]) + 1 + k) / k).DefaultIfEmpty(0).Max();
        var b = e >= 0 ? BigInteger.One << e : new Rational(1, BigInteger.One << -e);
        // From -b to a bit more than b, so that the middle of a part is hardly ever a root.
        var length = 2 * b * new Rational(65538, 65537);

        // The coefficients of p(-b + length w), as whole numbers.
        var q = new Polynomial();
        foreach (var c in a.Reverse()) q = q * new Polynomial(-b, length) + new Polynomial(c);
        var all = q.Coefficients.Aggregate(BigInteger.One, (m, c) => m / BigInteger.GreatestCommonDivisor(m, c.Denominator) * c.Denominator);
        var parts = new Stack<(BigInteger[] Q, Rational From, Rational Length)>([(q.Coefficients.Select(c => c.Numerator * (all / c.Denominator)).ToArray(), -b, length)]);

        var (s, work, n) = (new List<Rational> { -b }, new Work(MostWork), p.Degree);
        while (parts.TryPop(out var part))
        {
            if (part.Q[0].IsZero || !work.Allows(10 + n * n / 20.0, part.Q.Max(c => c.GetBitLength()) / 20.0)) return null;
            var signs = Shifted(part.Q.Reverse()).Select(c => c.Sign).Where(sign => sign != 0).ToList();
            var changes = signs.Zip(signs.Skip(1)).Count(two => two.First != two.Second);
            if (changes == 1) s.Add(part.From + part.Length);
            if (changes <= 1) continue;
            var half = part.Length / 2;
            var left = part.Q.Select((c, k) => c << (n - k)).ToArray();
            parts.Push((Shifted(left), part.From + half, half));
            parts.Push((left, part.From, half));
        }
        return Shorter(s, p);
    }

    // The coefficients of p(x + 1).
    private static BigInteger[] Shifted(IEnumerable<BigInteger> p)
    {
        var a = p.ToArray();
        for (var i = 0; i < a.Length; i++)
            for (var k = a.Length - 2; k >= i; k--) a[k] += a[k + 1];
        return a;
    }

    // A number between the one before and the one after, with the same sign, is between the same roots.
    private static List<Rational> Shorter(List<Rational> s, Polynomial p)
    {
        for (var i = 0; i < s.Count; i++)
        {
            var sign = p.At(s[i]).Sign;
            foreach (var below in new[] { 1, 2, 3, 4, 5, 10, 100, 1000, 1_000_000 }.SelectMany(d => new[] { 0, 1 }.Select(up => new Rational(Enclosure.Floor(s[i] * d) + up, d))))
                if ((i == 0 || (below - s[i - 1]).Sign > 0) && (i == s.Count - 1 || (s[i + 1] - below).Sign > 0) && p.At(below).Sign == sign)
                {
                    s[i] = below;
                    break;
                }
        }
        return s;
    }

    /// <summary>The root between a and b if it is a fraction that is found soon, written twice, and otherwise two whole numbers next to it. The polynomial has another sign at a than at b.</summary>
    public static (Rational, Rational) Near(Rational a, Rational b, Polynomial p)
    {
        var work = new Work(500_000);
        for (var k = 0; k < 100 && work.Allows(p.Degree, p.Degree * Work.Length([a, b]) + Work.Length(p)); k++)
        {
            var x = k % 2 == 0 ? Simplest(a, b) : (a + b) / 2;
            var sign = p.At(x).Sign;
            if (sign == 0) return (x, x);
            if (sign == p.At(a).Sign) a = x; else b = x;
        }
        return (Enclosure.Floor(a), -Enclosure.Floor(-b));
    }

    // The fraction between a and b with the smallest denominator. It is a loop, as there can be hundreds of steps: too many calls for a small stack.
    private static Rational Simplest(Rational a, Rational b)
    {
        if (a.Sign < 0 && b.Sign > 0) return 0;
        if (a.Sign < 0) return -Simplest(-b, -a);
        var wholes = new Stack<BigInteger>();
        while (true)
        {
            var whole = Enclosure.Floor(a);
            // All of them are above the whole number. If they are at most 1 above it, they are whole + 1/y with a larger y for a smaller one.
            if ((b - whole - 1).Sign > 0) return wholes.Aggregate((Rational)(whole + 1), (x, before) => before + 1 / x);
            wholes.Push(whole);
            var least = 1 / (b - whole);
            // If a is the whole number, there is no largest y, and the first whole number above the least is wanted.
            (a, b) = (least, a == whole ? Enclosure.Floor(least) + 2 : 1 / (a - whole));
        }
    }

    private static int Size(Rational x) => (int)(x.Numerator.GetBitLength() - x.Denominator.GetBitLength());
}
