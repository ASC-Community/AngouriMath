//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//
using System.Runtime.CompilerServices;

namespace AngouriMath.Kernel;

/// <summary>All x of a part of the line but one end c of it, and what is shown for all of them at once.</summary>
/// <param name="part">The part.</param><param name="end">What terms do close to c, on the side of the part.</param><param name="far">The other end.</param>
internal sealed class PartWithoutEnd(Part part, OneSidedLimit end, Term far)
{
    // Each turn asks about a derivative, and that is some eight times as long.
    private const int MostTurns = 2;
    private readonly Part atFar = part.Only(far);
    private readonly Dictionary<Term, bool> known = new(ReferenceEqualityComparer.Instance);

    /// <summary>Whether it is shown that t has a value for each of these x, and its derivative by the rules too.</summary>
    /// <remarks>The rules divide by b^2 for a/b, by a for ln a, by the root of a for that root, and by 1 + a^2. None of these is 0 here.</remarks>
    public bool HasSlope(Term t, int turns = MostTurns)
    {
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack()) return false;
        if (!known.TryGetValue(t, out var result))
            known[t] = result = t switch
            {
                Term.Constant or Term.CircleNumber => true,
                Term.Variable => t == Term.X,
                Term.Sum(var a, var b) => HasSlope(a, turns) && HasSlope(b, turns),
                Term.Product(var a, var b) => HasSlope(a, turns) && HasSlope(b, turns),
                Term.Quotient(var a, var b) => HasSlope(a, turns) && HasSlope(b, turns) && SignOf(b, turns) is 1 or -1,
                Term.SquareRoot(var a) => HasSlope(a, turns) && SignOf(a, turns) is 1,
                Term.Logarithm(var a) => HasSlope(a, turns) && SignOf(a, turns) is 1,
                Term.Exponential(var a) => HasSlope(a, turns),
                Term.Sine(var a) => HasSlope(a, turns),
                Term.Cosine(var a) => HasSlope(a, turns),
                Term.Arctangent(var a) => HasSlope(a, turns),
                _ => false
            };
        return result;
    }

    /// <summary>1, 0 or -1 if t is above 0, is 0, or is below 0 for each of these x. Null if none of that is shown.</summary>
    /// <remarks>
    /// Before this is asked for t, HasSlope(t) has to be shown. Then it can also be asked for the derivative of t.
    /// Without a sign from its parts: if the derivative is above 0 for each x, or below 0 for each, then t only rises or only falls from c to the far end.
    /// If it rises, it is above its limit at c, and nowhere above its value at the far end. If it falls, it is below its limit, and nowhere below that value.
    /// </remarks>
    private int? SignOf(Term t, int turns)
    {
        if (part.Of(t) is { } y && (y.Low.Sign * y.High.Sign > 0 || y.Low.IsZero && y.High.IsZero)) return y.Low.Sign;
        if (!part.MayAsk()) return null;
        var sign = t switch
        {
            Term.Sum(var a, var b) => (SignOf(a, turns), SignOf(b, turns)) switch { (0, var s) => s, (var s, 0) => s, (var r, var s) => r == s ? r : null },
            Term.Product(var a, var b) => (SignOf(a, turns), SignOf(b, turns)) switch { (0, _) or (_, 0) => 0, var (r, s) => r * s },
            Term.Quotient(var a, var b) => SignOf(a, turns) * SignOf(b, turns),
            // What is under the root is above 0 here, see above.
            Term.SquareRoot or Term.Exponential => 1,
            _ => null
        };
        if (sign is not null || turns == 0 || !HasSlope(t, turns) || end.SlopeOf(t) is not { } slope) return sign;
        // 1 if t rises on the way from c to the far end, and -1 if it falls.
        var way = end.Side * SignOf(slope, turns - 1);
        if (way is not (1 or -1)) return null;
        if (atFar.Of(t) is { } last && (way == 1 ? last.High.Sign < 0 : last.Low.Sign > 0)) return -way;
        return end.SizeOf(t) is { Limit: not null, Sign: var atEnd } && (atEnd == Sign.Zero || atEnd == (way == 1 ? Sign.Positive : Sign.Negative)) ? way : null;
    }
}
