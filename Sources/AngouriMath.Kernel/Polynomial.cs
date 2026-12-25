//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

namespace AngouriMath.Kernel;

/// <summary>A polynomial in one unknown with fractions as coefficients.</summary>
public sealed class Polynomial
{
    // From the constant term up, with a last coefficient that is not 0. The zero polynomial has none.
    private readonly Rational[] coefficients;

    /// <summary>The polynomial c0 + c1 x + c2 x^2 + ...</summary>
    public Polynomial(params IEnumerable<Rational> fromTheConstantUp)
    {
        var all = fromTheConstantUp.ToList();
        while (all.Count > 0 && all[^1].IsZero) all.RemoveAt(all.Count - 1);
        coefficients = [.. all];
    }

    /// <summary>Whether this is the polynomial 0, which has every number as a root.</summary>
    public bool IsZero => coefficients.Length == 0;

    /// <summary>The highest power of x. The zero polynomial has no degree.</summary>
    /// <exception cref="InvalidOperationException">This is the zero polynomial.</exception>
    public int Degree => IsZero ? throw new InvalidOperationException("The zero polynomial has no degree.") : coefficients.Length - 1;

    /// <summary>The coefficients from the constant term up. The last one is not 0.</summary>
    public IReadOnlyList<Rational> Coefficients => Array.AsReadOnly(coefficients);

    /// <summary>The sum.</summary>
    public static Polynomial operator +(Polynomial a, Polynomial b)
        => new(Enumerable.Range(0, Math.Max(a.coefficients.Length, b.coefficients.Length)).Select(k => a.coefficients.ElementAtOrDefault(k) + b.coefficients.ElementAtOrDefault(k)));

    /// <summary>The product.</summary>
    public static Polynomial operator *(Polynomial a, Polynomial b)
    {
        if (a.IsZero || b.IsZero) return new();
        var product = new Rational[a.Degree + b.Degree + 1];
        for (var i = 0; i <= a.Degree; i++)
            for (var j = 0; j <= b.Degree; j++)
                product[i + j] += a.coefficients[i] * b.coefficients[j];
        return new(product);
    }

    /// <summary>The derivative: k c x^(k - 1) for each term c x^k.</summary>
    private Polynomial Derivative() => new(coefficients.Select((c, k) => c * k).Skip(1));

    /// <summary>What is left of this polynomial after division by another that is not 0: of lower degree, or 0. If the work is too much, it is no result.</summary>
    internal Polynomial Remainder(Polynomial divisor, Work? work = null)
    {
        var rest = this;
        while (!rest.IsZero && rest.Degree >= divisor.Degree && work?.Allows(divisor.Degree + 1, Work.Length(rest) + Work.Length(divisor)) != false)
        {
            // Subtract the multiple of the divisor that takes away the highest term.
            var factor = rest.coefficients[^1] / divisor.coefficients[^1];
            var shift = rest.Degree - divisor.Degree;
            rest = new(rest.coefficients.Take(rest.Degree).Select((c, k) => k < shift ? c : c - factor * divisor.coefficients[k - shift]));
        }
        return rest;
    }

    /// <summary>The greatest common divisor, up to a constant factor, by Euclid's algorithm.</summary>
    private static Polynomial GreatestCommonDivisor(Polynomial a, Polynomial b)
    {
        while (!b.IsZero)
        {
            (a, b) = (b, a.Remainder(b));
            // Dividing by the highest coefficient changes no divisor and keeps the numbers short.
            if (!b.IsZero) { var highest = b.coefficients[^1]; b = new(b.coefficients.Select(c => c / highest)); }
        }
        return a;
    }

    /// <summary>Whether the polynomial is 0 at x.</summary>
    /// <remarks>
    /// If r is 0, x is a fraction and v below stays 0. Otherwise s = sqrt(r) is not a fraction, and the value is u + v s with fractions
    /// u and v, since s^2 = r. If v were not 0 and the value 0, s would be the fraction -u/v. So the value is 0 only for u = v = 0.
    /// </remarks>
    public bool IsZeroAt(QuadraticNumber x)
    {
        Rational u = 0, v = 0, c = x.Center, d = x.Radicand.IsZero ? 0 : x.HasMinus ? -1 : 1;
        // Horner's scheme: value := value * (c + d s) + the next coefficient.
        foreach (var coefficient in coefficients.Reverse())
            (u, v) = (u * c + v * d * x.Radicand + coefficient, u * d + v * c);
        return u.IsZero && v.IsZero;
    }

    /// <summary>The number of different complex roots of a polynomial that is not 0.</summary>
    /// <remarks>
    /// Over the complex numbers p = a (x - z1)^m1 ... (x - zk)^mk, with m1 + ... + mk = deg p. The derivative has the factor (x - zi)
    /// exactly mi - 1 times, so the greatest common divisor of p and p' has degree deg p - k. The algorithm of Euclid gives the same
    /// divisor over the fractions as over the complex numbers.
    /// </remarks>
    public int CountDifferentRoots() => Degree - GreatestCommonDivisor(this, Derivative()).Degree;

    /// <summary>The number of different real roots of a polynomial that is not 0.</summary>
    /// <remarks>
    /// Sturm's theorem. At a point, write down the signs of the polynomials of <see cref="SturmSequence"/>, leave out the zeros, and count
    /// how often neighbours differ. That count at a, minus that count at b, is the number of different roots between a and b, if a is below b
    /// and neither is a root. Repeated roots count once: with them, all polynomials of the sequence share the factor gcd(p, p'), and dividing
    /// it out changes all signs at a point or none.
    /// Far enough to the left and to the right each polynomial has the sign of its highest term, so no points have to be chosen here.
    /// </remarks>
    /// <exception cref="InvalidOperationException">This is the zero polynomial.</exception>
    public int CountDifferentRealRoots()
    {
        var sequence = SturmSequence();
        return SignChanges(sequence.Select(q => (q.Degree % 2 == 0 ? 1 : -1) * q.coefficients[^1].Sign)) - SignChanges(sequence.Select(q => q.coefficients[^1].Sign));
    }

    /// <summary>The same between a and b, for a below b, where neither is a root.</summary>
    /// <exception cref="ArgumentException">A hypothesis does not hold.</exception>
    public int CountDifferentRealRoots(Rational a, Rational b)
    {
        if (a >= b || At(a).IsZero || At(b).IsZero) throw new ArgumentException("a has to be below b, and neither may be a root.");
        var sequence = SturmSequence();
        return SignChanges(sequence.Select(q => q.At(a).Sign)) - SignChanges(sequence.Select(q => q.At(b).Sign));
    }

    /// <summary>The value at a fraction.</summary>
    public Rational At(Rational x) => coefficients.Reverse().Aggregate((Rational)0, (value, c) => value * x + c);

    /// <summary>This polynomial divided by x - a as often as that goes. Its roots are the other roots of this one.</summary>
    internal Polynomial WithoutRoot(Rational a)
    {
        var p = this;
        while (p.At(a).IsZero)
        {
            // Horner's scheme: the values on the way to p(a) are the coefficients of p/(x - a), from the highest down.
            var quotient = new Rational[p.Degree];
            Rational value = 0;
            for (var k = p.Degree; k > 0; k--) quotient[k - 1] = value = value * a + p.coefficients[k];
            p = new(quotient);
        }
        return p;
    }

    /// <summary>A polynomial with the same roots, each of them once. This polynomial is not 0.</summary>
    /// <remarks>
    /// With p = a (x - z1)^m1 ... (x - zk)^mk, the greatest common divisor of p and p' has the factor (x - zi) exactly mi - 1 times, as at
    /// <see cref="CountDifferentRoots"/>, and no others. So p divided by it is a constant times (x - z1) ... (x - zk).
    /// </remarks>
    internal Polynomial WithSimpleRoots()
    {
        var divisor = GreatestCommonDivisor(this, Derivative());
        var (rest, quotient) = (coefficients.ToArray(), new Rational[Degree - divisor.Degree + 1]);
        for (var k = quotient.Length - 1; k >= 0; k--)
        {
            // Subtract the multiple of the divisor that takes away the highest term.
            quotient[k] = rest[k + divisor.Degree] / divisor.coefficients[^1];
            for (var j = 0; j <= divisor.Degree; j++) rest[k + j] -= quotient[k] * divisor.coefficients[j];
        }
        return new(quotient);
    }

    private List<Polynomial>? sturmSequence;

    /// <summary>p, p', and then each time minus the remainder of the two before, until that is 0.</summary>
    private List<Polynomial> SturmSequence()
    {
        if (sturmSequence is not null) return sturmSequence;
        var sequence = new List<Polynomial> { this };
        for (var next = Derivative(); !next.IsZero; next = sequence[^2].Remainder(sequence[^1]).NegatedAndScaled()) sequence.Add(next);
        return sturmSequence = sequence;
    }

    /// <summary>-p divided by a number above 0. That has the signs of -p, and short numbers.</summary>
    private Polynomial NegatedAndScaled() => new(coefficients.Select(c => c / (coefficients[^1] * -coefficients[^1].Sign)));

    private static int SignChanges(IEnumerable<int> signs)
    {
        var all = signs.Where(sign => sign != 0).ToList();
        return all.Zip(all.Skip(1)).Count(pair => pair.First != pair.Second);
    }

    /// <summary>Such as "x^3 - 1/2*x + 5", the highest power first.</summary>
    public override string ToString()
    {
        var text = "";
        for (var k = coefficients.Length - 1; k >= 0; k--)
        {
            var c = coefficients[k];
            if (c.IsZero) continue;
            var size = c.Sign < 0 ? -c : c;
            var power = k switch { 0 => "", 1 => "x", _ => $"x^{k}" };
            text += (text, c.Sign) switch { ("", < 0) => "-", ("", _) => "", (_, < 0) => " - ", _ => " + " };
            text += k == 0 ? $"{size}" : size == 1 ? power : $"{size}*{power}";
        }
        return text == "" ? "0" : text;
    }
}
