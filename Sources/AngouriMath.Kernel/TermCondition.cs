//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

namespace AngouriMath.Kernel;

/// <summary>A condition in a claim for every x, such as a &gt; 0. It holds where both sides have a value and the relation is true.</summary>
/// <param name="Left">For = this is a letter other than x, and the claim is already written with the right side in its place. So a letter can have one such condition only.</param>
/// <param name="Relation">One of &gt; &lt; &gt;= &lt;= != =.</param>
/// <param name="Right">Any term with letters of the claim.</param>
/// <remarks>
/// Theorem. The term <see cref="Holds"/> has a value exactly where the condition holds: ln u has one for u above 0 only, the root of u for u at least 0, and 1/u for u other than 0. Here u is the difference of the sides.
/// So a claim with conditions is a claim without any, for the points where one more term has a value. Nothing new has to be shown about signs: they follow from having a value, see <see cref="Algebra"/>.
/// If a letter is equal to a term, a point is a choice of numbers for the other letters for which this term has a value.
/// </remarks>
public sealed record TermCondition(Term Left, string Relation, Term Right)
{
    /// <summary>A term that has a value where all of them hold, and nowhere else.</summary>
    internal static Term AllHold(TermCondition[] conditions)
        // The claim is written with one term in the place of a letter. With a = 1 and a = 2 nothing would say that the two are different.
        => conditions.Where(condition => condition.Relation == "=").GroupBy(condition => condition.Left).Any(values => values.Count() > 1) ? throw new ArgumentException("A letter has two values.")
         : conditions.Aggregate((Term)0, (all, condition) => all + condition.Holds);

    private Term Holds => Relation switch
    {
        ">" => WithSign(Term.Ln(Left - Right), Left, Right),
        "<" => WithSign(Term.Ln(Right - Left), Right, Left),
        ">=" => WithSign(Term.Sqrt(Left - Right), Left, Right),
        "<=" => WithSign(Term.Sqrt(Right - Left), Right, Left),
        "!=" => 1 / (Left - Right),
        "=" when Left is Term.Variable && Left != Term.X => Right,
        _ => throw new ArgumentException($"This is not a condition: {this}.")
    };

    // This one has a value only if a is at least b. If b is a number above 0, a is above 0 too, so ln a has a value. If a is one below 0, so is b.
    private static Term WithSign(Term holds, Term a, Term b)
        => Enclosure.Of(b, 64)?.Low.Sign > 0 ? holds + Term.Ln(a) : Enclosure.Of(a, 64)?.High.Sign < 0 ? holds + Term.Ln(-1 * b) : holds;

    /// <summary>Such as "a > 0".</summary>
    public override string ToString() => $"{Left} {Relation} {Right}";
}
