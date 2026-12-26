//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//
namespace AngouriMath.Kernel;

/// <summary>A place that is claimed to be a or b, or a number between them, for an integral from a to b. An infinite one has to be an end.</summary>
/// <param name="from">The start, a.</param><param name="to">The end, b.</param><param name="place">The place. It need not be trusted.</param>
public sealed class IntegralPlace(IntegralEnd from, IntegralEnd to, IntegralEnd place)
{
    private int[]? sides;

    /// <summary>The place.</summary>
    public IntegralEnd Place => place;

    /// <summary>On which sides of the place all x close enough to it are from a to b: 1 for above, -1 for below. If there is one, a and b differ. An infinite place is h = 0 for h = 1/|x|, and h is above it.
    /// It is empty if it is not shown that the place is from a to b, and that a and b differ.</summary>
    /// <remarks>To find a sign can take a second, so it is asked once for a place, and only if it is needed.</remarks>
    internal int[] Sides => sides ??= FindSides();

    private int[] FindSides()
    {
        if (from.Infinite * to.Infinite == 1 || new[] { from, to, place }.Any(end => end.Number is { } number && Enclosure.Of(number, 64) is null)) return [];
        if (place.Number is not { } c) return place.Infinite == from.Infinite || place.Infinite == to.Infinite ? [1] : [];
        // If the two are the same, both ends are on one side, or both are the place.
        return Side(from) is { } left && Side(to) is { } right && left != right ? [.. new[] { left, right }.Where(side => side != 0)] : [];

        int? Side(IntegralEnd end) => end.Number is not { } number ? end.Infinite : Decide.SignOf(number - c) switch { Sign.Positive => 1, Sign.Negative => -1, Sign.Zero => 0, _ => null };
    }
}
