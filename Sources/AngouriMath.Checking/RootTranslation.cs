//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Numerics;
using AngouriMath.Core;
using AngouriMath.Kernel;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Number;
using Complex = AngouriMath.Entity.Number.Complex;
using Fraction = AngouriMath.Kernel.Rational;
using Rational = AngouriMath.Entity.Number.Rational;

namespace AngouriMath.Checking;

/// <summary>Entities as (c + m sqrt(r/t))/q, where all five are polynomials in letters. Polynomials are such numbers too, with m = 0 and q = 1.</summary>
/// <remarks>
/// Rule 3. Give each variable a real number. If q and t are not 0 then, and r/t is at least 0 if m is not the polynomial 0, the entity has this value.
/// An entity can have no value for three reasons, and this is where each of them is seen:
/// - Something is divided by 0. Whatever has to be different from 0 is kept in q and t: a/a stays a/a, and b/(1/a) is a b/a.
/// - A part is not in its codomain. <see cref="Translation.WhyNotRead"/> refuses such an entity before anything is read.
/// - A side of a comparison is not real. <see cref="RootsWithLetters"/> takes only sides without a root, each by itself.
/// A part of a number may be not real. Then the engine goes through complex numbers, and each step is right there too: sqrt(s) sqrt(s) = s also for s below 0,
/// and sqrt(k^2 s) = k sqrt(s) for a number k above 0. So sqrt(a) - sqrt(a) is 0 for a = -1, but sqrt(a) >= sqrt(a) has no value.
///
/// Over the complex numbers rule 3 is: give each variable a complex number. If q and t are not 0 then, the entity has this value, with the principal square root.
/// The steps are the same. Each is an identity of fractions, or one of the two about roots above, or sqrt(r) sqrt(s) = sqrt(r s) for numbers r and s that are not both below 0,
/// and -sqrt(r s) if both are.
/// </remarks>
internal sealed class RootTranslation(Translation translation)
{
    private const int MostTerms = 200, MostWork = 1_000_000;
    private static readonly PolynomialInNames One = 1;

    private int work;
    // One object can be in many places. Without this e + e with e = f + f, and so on, would take twice as long each time.
    private readonly Dictionary<Entity, RootWithNames> known = new(ReferenceEqualityComparer.Instance);

    /// <summary>Why an entity is not such a number, or not a polynomial.</summary>
    public string? WhyNot { get; private set; }

    /// <summary>The entity as such a number. Null if it is none, and then for all that follow too.</summary>
    public RootWithNames? Of(Entity e) => New(e) is var number && WhyNot is null ? number : null;

    /// <summary>The entity as p/q with a polynomial q without x. Null if it is none, and then for all that follow too.</summary>
    public (PolynomialInNames P, PolynomialInNames Q)? Polynomial(Entity e)
    {
        if (Of(e) is not { } number) return null;
        if (number.Factor.IsZero && !number.Below.Letters.Contains(PolynomialInNames.X)) return number.Below.Over(1) is { } q ? (1 / q * number.Center, 1) : (number.Center, number.Below);
        WhyNot = number.Factor.IsZero ? $"{Translation.Text(e)} has x below a line" : $"{Translation.Text(e)} has {(number.Radicand.Over(number.Under) == -1 ? "i in it" : "a square root")}";
        return null;
    }

    // What is returned after No does not matter, as WhyNot is asked at the end.
    private RootWithNames No(string why)
    {
        WhyNot ??= why;
        return new(0, 1);
    }

    private RootWithNames New(Entity e) => WhyNot is not null ? No("") : known.TryGetValue(e, out var before) ? before : known[e] = e switch
    {
        Rational { ERational: var q } => q is { IsFinite: true } r ? new(Limited(Translation.FractionOf(r)), 1) : No($"{Translation.Text(e)} is not a finite real number"),
        Real { IsFinite: true } => No($"{Translation.Text(e)} is a rounded number"),
        // u + v i is u + v sqrt(-1).
        Complex { RealPart: Rational { IsFinite: true } u, ImaginaryPart: Rational { IsFinite: true } v } => new(Limited(Translation.FractionOf(u.ERational)), Limited(Translation.FractionOf(v.ERational)), -1, 1, 1),
        Complex { IsFinite: true } => No($"{Translation.Text(e)} is a rounded number"),
        Number => No($"{Translation.Text(e)} is not a real number"),
        Constant => No($"{Translation.Text(e)} is not a fraction"),
        Variable v => translation.HasLetter(v.Name) ? new(PolynomialInNames.Letter(translation.LetterOf(v.Name)), 1) : No($"{v.Name} is not a variable of the claim"),
        Sumf(var a, var b) => Add(New(a), New(b)),
        Minusf(var a, var b) => Add(New(a), Times(new(-1, 1), New(b))),
        Mulf(var a, var b) => Times(New(a), New(b)),
        Divf(var a, var b) => Times(New(a), OneOver(New(b))),
        Powf(var a, var b) when translation.Exponent(b) is { } q && Translation.KindOf(q) is not PowerKind.ByLogarithm
            => Power(q.Denominator.IsOne ? New(a) : SquareRoot(New(a)), q.Numerator),
        _ => No($"{Translation.Text(e)} is not made of letters, fractions and one square root")
    };

    private RootWithNames Add(RootWithNames a, RootWithNames b)
    {
        if (a.Factor.IsZero) (a, b) = (b, a);
        if (!b.Factor.IsZero)
        {
            if (Times(b.Radicand, a.Under).Over(Times(a.Radicand, b.Under))?.ExactSquareRoot() is not { IsZero: false } k) return No("it has two different square roots");
            b = Keep(b with { Factor = k * b.Factor, Radicand = a.Radicand, Under = a.Under }, b.Under);
        }
        // With equal q there is no need for q q.
        return b.Below.Over(a.Below) is { IsZero: false } same
            ? Simple(same * a.Center + b.Center, same * a.Factor + b.Factor, a.Radicand, a.Under, b.Below)
            : Simple(Plus(Times(a.Center, b.Below), Times(b.Center, a.Below)), Plus(Times(a.Factor, b.Below), Times(b.Factor, a.Below)), a.Radicand, a.Under, Times(a.Below, b.Below));
    }

    private RootWithNames Times(RootWithNames a, RootWithNames b)
    {
        if (a.Factor.IsZero) (a, b) = (b, a);
        var q = Times(a.Below, b.Below);
        if (b.Factor.IsZero) return Simple(Times(a.Center, b.Center), Times(a.Factor, b.Center), a.Radicand, a.Under, q);
        if (Times(b.Radicand, a.Under).Over(Times(a.Radicand, b.Under))?.ExactSquareRoot() is { IsZero: false } k)
        {
            // (c + m sqrt(s)) (d + k n sqrt(s)) = c d + k m n s + (k c n + d m) sqrt(s), with s = r/t.
            var (c, d, m, n, t) = (a.Center, b.Center, a.Factor, k * b.Factor, a.Under);
            return Keep(Simple(Plus(Times(Times(c, d), t), Times(Times(m, n), a.Radicand)), Times(Plus(Times(c, n), Times(d, m)), t), a.Radicand, t, Times(q, t)), b.Under);
        }
        // sqrt(2) sqrt(3) = sqrt(6), and i sqrt(3) = sqrt(-3). With both numbers below 0 it has the other sign: sqrt(-2) sqrt(-3) = -sqrt(6).
        return a.Center.IsZero && b.Center.IsZero && Ratio(a) is { } r && Ratio(b) is { } s
            ? Simple(0, Times(r.Sign < 0 && s.Sign < 0 ? -1 : 1, Times(a.Factor, b.Factor)), r * s, 1, q) : No("it has two different square roots");

        static Fraction? Ratio(RootWithNames number) => number.Under.Over(1) is { } t ? number.Radicand.Over(t) : null;
    }

    private RootWithNames OneOver(RootWithNames a)
    {
        // 1/(c + m sqrt(s)) = (c - m sqrt(s))/(c^2 - m^2 s). The denominator is 0 if c + m sqrt(s) is.
        var under = a.Factor.IsZero ? a.Center : Plus(Times(Times(a.Center, a.Center), a.Under), -1 * Times(Times(a.Factor, a.Factor), a.Radicand));
        if (under.IsZero) return No(a.Factor.IsZero ? "it has a division by 0" : "it has a division by a number that can be 0");
        return Keep(a.Factor.IsZero ? new(a.Below, under) : Simple(Times(Times(a.Center, a.Under), a.Below), -1 * Times(Times(a.Factor, a.Under), a.Below), a.Radicand, a.Under, under), a.Below);
    }

    private RootWithNames SquareRoot(RootWithNames a)
        => !a.Factor.IsZero ? No("it has a square root in a square root")
         : a.Center.Over(1) is { } c && a.Below.Over(1) is { } q && (c / q).ExactSquareRoot() is { } root ? new(root, 1)
         : Simple(0, 1, a.Center, a.Below, 1);

    private RootWithNames Power(RootWithNames a, BigInteger n)
    {
        if (n.IsZero) return No("0^0 has no value");
        // A fraction to a power is one number, as in Translation.
        if (a.Factor.IsZero && a.Center.Over(1) is { } c && a.Below.Over(1) is { } q && BigInteger.Abs(n) <= Translation.LongestNumber / Math.Max(1, Translation.LengthOf(c / q)))
        {
            var (value, size) = (c / q, (int)BigInteger.Abs(n));
            RootWithNames number = new(new Fraction(BigInteger.Pow(value.Numerator, size), BigInteger.Pow(value.Denominator, size)), 1);
            return n.Sign < 0 ? OneOver(number) : number;
        }
        if (BigInteger.Abs(n) > Translation.HighestPower) return No($"a power is above {Translation.HighestPower}");
        var power = a;
        for (var k = 1; k < BigInteger.Abs(n) && WhyNot is null; k++) power = Times(power, a);
        return n.Sign < 0 ? OneOver(power) : power;
    }

    /// <summary>With no square root, t is not lost: 0 sqrt(1/a) has no value for a = 0.</summary>
    private RootWithNames Simple(PolynomialInNames c, PolynomialInNames m, PolynomialInNames r, PolynomialInNames t, PolynomialInNames q)
        => m.IsZero || r.IsZero ? Keep(new(c, q), t) : new(c, m, r, t, q);

    /// <summary>The same number, and it has no value where g is 0.</summary>
    private RootWithNames Keep(RootWithNames a, PolynomialInNames g)
        => g.Over(1) is not null ? a : a with { Center = Times(a.Center, g), Factor = Times(a.Factor, g), Below = Times(a.Below, g) };

    private PolynomialInNames Plus(PolynomialInNames a, PolynomialInNames b) => WhyNot is null ? Limited(a + b) : One;

    private PolynomialInNames Times(PolynomialInNames a, PolynomialInNames b)
    {
        if (WhyNot is null && (work += a.Terms.Count * b.Terms.Count) > MostWork) No("it is too long");
        return WhyNot is null ? Limited(a * b) : One;
    }

    private PolynomialInNames Limited(PolynomialInNames a)
    {
        if (a.Terms.Count > MostTerms || a.Terms.Any(term => term.Key.Length > Translation.HighestPower || Translation.LengthOf(term.Value) > Translation.LongestNumber)) No("it is too long");
        return a;
    }
}
