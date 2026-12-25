//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//
using System.Runtime.CompilerServices;

namespace AngouriMath.Kernel;

/// <summary>What terms do close to a number c, on one side of it: how fast they grow or vanish there, and which limit they have.</summary>
/// <remarks>
/// Here x = c + h if the side is 1, and x = c - h if it is -1, with h above 0. All limits are for h going to 0. L stands for ln(1/h), which goes to infinity, but more slowly than
/// each power of 1/h. So h^p L^q goes to 0 if p is above 0, or if p is 0 and q is below 0. It goes to infinity if p is below 0, or if p is 0 and q is above 0.
/// </remarks>
/// <param name="c">The number, without x.</param><param name="side">1 for the x above c, and -1 for those below.</param>
internal sealed class OneSidedLimit(Term c, int side)
{
    /// <summary>What is shown for a term t: it has a value for all x close enough to c on this side, and t / (h^Power L^LogPower) goes to the Factor.</summary>
    /// <param name="Factor">A number without x. It may be 0.</param><param name="Power">The power of h.</param><param name="LogPower">The power of L.</param><param name="Sign">What is shown for the sign of the Factor.</param>
    internal sealed record Size(Term Factor, Rational Power, Rational LogPower, Sign Sign)
    {
        /// <summary>-1 if h^Power L^LogPower goes to 0, 1 if it goes to infinity, and 0 if it is 1.</summary>
        public int Order => Power.IsZero ? LogPower.Sign : -Power.Sign;
        /// <summary>The limit of t, or null if none is shown.</summary>
        public Term? Limit => Order < 0 ? 0 : Order == 0 ? Factor : null;
    }

    // To ask for more turns takes longer.
    private const int MostTurns = 2, MostSizes = 2000, MostWork = 20_000;
    private readonly Dictionary<Term, Size?>[] known = [.. Enumerable.Range(0, MostTurns + 1).Select(_ => new Dictionary<Term, Size?>(ReferenceEqualityComparer.Instance))];
    private readonly Dictionary<Term, Term?> slopes = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<Term, Enclosure?> enclosures = new(ReferenceEqualityComparer.Instance);
    // How many sizes were asked for, and the steps of the algebra.
    private int sizes, work;

    /// <summary>1 for the x above c, and -1 for those below.</summary>
    public int Side => side;

    /// <summary>The steps of work until now.</summary>
    public int Work => sizes + work;

    /// <summary>The derivative of t by the rules, or null if t is nested too deeply.</summary>
    public Term? SlopeOf(Term t) => Derivative.Of(t, slopes);

    /// <summary>How fast t grows or vanishes, or null if nothing is shown.</summary>
    /// <remarks>
    /// If t goes to 0, its derivative t' by the rules can tell more. Theorem: let t go to 0, let t' / (h^p L^q) go to K, and let p be above -1.
    /// Then t / (h^(p + 1) L^q) goes to K/(p + 1), and on the side -1 to -K/(p + 1).
    /// Proof: g = h^(p + 1) L^q goes to 0 too. Its derivative by h is h^p L^q (p + 1 - q/L), and the last factor goes to p + 1, which is not 0. The derivative of t by h is t', or -t' on the
    /// side -1. So the quotient of the two derivatives goes to that number, and by the rule of l'Hopital t/g does.
    /// </remarks>
    public Size? SizeOf(Term t, int turns = MostTurns)
    {
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack()) return null;
        if (known[turns].TryGetValue(t, out var size)) return size;
        if (++sizes > MostSizes) return null;
        size = Worked(t, turns);
        if (turns > 0 && t is not Term.Constant && size is { Sign: Sign.Zero, Limit: not null } && SlopeOf(t) is { } slope && SizeOf(slope, turns - 1) is { } s && (s.Power + 1).Sign > 0)
            size = New(new Rational(side, 1) / (s.Power + 1) * s.Factor, s.Power + 1, s.LogPower);
        return known[turns][t] = size;
    }

    private Size? Worked(Term t, int turns)
    {
        return t switch
        {
            Term.Variable when t == Term.X => New(c, 0, 0),
            Term.Constant or Term.CircleNumber => New(t, 0, 0),
            Term.Sum(var a, var b) => Of(a) is { } p && Of(b) is { } q ? Sum(p, q) : null,
            Term.Product(var a, var b) => Of(a) is { } p && Of(b) is { } q ? New(p.Factor * q.Factor, p.Power + q.Power, p.LogPower + q.LogPower) : null,
            // The Factor of b is not 0. So b is not 0 for x close to c.
            Term.Quotient(var a, var b) => Of(a) is { } p && Of(b) is { Sign: Sign.Positive or Sign.Negative } q ? New(p.Factor / q.Factor, p.Power - q.Power, p.LogPower - q.LogPower) : null,
            // The Factor of a is above 0. So a is above 0 for x close to c. The same for the next one and for ln a.
            Term.SquareRoot(var a) => Of(a) is { Sign: Sign.Positive } p ? New(Term.Sqrt(p.Factor), p.Power / 2, p.LogPower / 2) : null,
            // This is a^k.
            Term.Exponential(Term.Product(Term.Constant(var k), Term.Logarithm(var a))) => Of(a) is { Sign: Sign.Positive } p ? New(Term.Exp(k * Term.Ln(p.Factor)), k * p.Power, k * p.LogPower) : null,
            // If a goes to -infinity, e^a goes to 0.
            Term.Exponential(var a) => Of(a) is not { } p ? null : p.Limit is { } limit ? New(Term.Exp(limit), 0, 0) : p.Sign == Sign.Negative ? New(0, 0, 0) : null,
            // For a close to K h^p L^q, ln a is close to ln K - p L + q ln L. And (ln L)/L goes to 0.
            Term.Logarithm(var a) => Of(a) is not { Sign: Sign.Positive } p ? null : p.Order == 0 ? New(Term.Ln(p.Factor), 0, 0) : New(-p.Power, 0, 1),
            // They are from -1 to 1, so divided by L they go to 0, also where a has no limit.
            Term.Sine(var a) => Of(a) is not { } p ? null : p.Limit is { } limit ? New(Term.Sin(limit), 0, 0) : New(0, 0, 1),
            Term.Cosine(var a) => Of(a) is not { } p ? null : p.Limit is { } limit ? New(Term.Cos(limit), 0, 0) : New(0, 0, 1),
            // If a goes to infinity, arctan a goes to pi/2, and if a goes to -infinity, to -pi/2.
            Term.Arctangent(var a) => Of(a) is not { } p ? null : p.Limit is { } limit ? New(Term.Arctan(limit), 0, 0)
                : p.Sign switch { Sign.Positive => New(Term.Pi / 2, 0, 0), Sign.Negative => New(-1 * Term.Pi / 2, 0, 0), _ => null },
            _ => null
        };

        Size? Of(Term part) => SizeOf(part, turns);
    }

    // Divided by the larger h^p L^q of the two, the other term goes to 0.
    private Size Sum(Size a, Size b) => (a.Power == b.Power ? (a.LogPower - b.LogPower).Sign : (b.Power - a.Power).Sign) switch { > 0 => a, < 0 => b, _ => New(a.Factor + b.Factor, a.Power, a.LogPower) };

    private Size New(Term factor, Rational power, Rational logPower) => new(factor, power, logPower, SignOf(factor));

    // Finer enclosures, as in Decide, would show little more here.
    private Sign SignOf(Term number)
    {
        if (Enclosure.Of(number, 64, 0, enclosures) is not { } y) return Sign.Unknown;
        if (y.Low.Sign > 0) return Sign.Positive;
        if (y.High.Sign < 0) return Sign.Negative;
        if (y.Low.IsZero && y.High.IsZero) return Sign.Zero;
        if (work > MostWork) return Sign.Unknown;
        var isZero = Algebra.ShowsZero(number, null, out var steps);
        work += steps;
        return isZero ? Sign.Zero : Sign.Unknown;
    }
}
