//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Runtime.CompilerServices;

namespace AngouriMath.Kernel;

/// <summary>The derivative of a term by x. Any other letter in it is a number that stays the same.</summary>
/// <remarks>
/// Theorem. If the term F and the term D that the rules give for it both have a value for some x, then F has a derivative there, and that is the value of D.
/// Proof, from the smallest parts of F outwards. For each part a of F, a and the term that the rules give for a are parts of F and D too. So they have
/// values, and by what is shown already, a has that derivative at x. Then a has values close to x too, and they come as close as wished to its value at x.
/// The rules for + * e^a sin a cos a arctan a need no more than that. In a/b, b is not 0 at x, and so not close to x either.
/// In ln a, a is above 0 at x, and so close to x. In the root of a, a is at least 0. As D is divided by the root, a is not 0. So it is above 0 close to x.
/// The proof is about F as a function of x alone. So another letter, such as n, is one number there, and the proof is done for each number n by itself.
/// This needs that nothing is left out, not even 0 times a part: for x = 0 the root of x has no derivative, and its D has no value.
/// </remarks>
internal static class Derivative
{
    /// <summary>The term that the rules give. Null if F is nested too deeply.</summary>
    public static Term? Of(Term term) => Of(term, new(ReferenceEqualityComparer.Instance));

    // A part that occurs more than once is worked out once, so D has at most some eight parts for each part of F.
    internal static Term? Of(Term term, Dictionary<Term, Term?> known)
    {
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack()) return null;
        if (!known.TryGetValue(term, out var result)) known[term] = result = Worked(term, known);
        return result;
    }

    private static Term? Worked(Term term, Dictionary<Term, Term?> known) => term switch
    {
        Term.Variable when term == Term.X => 1,
        Term.Constant or Term.CircleNumber or Term.Variable => 0,
        Term.Sum(var a, var b) => Of(a, known) is { } p && Of(b, known) is { } q ? p + q : null,
        Term.Product(var a, var b) => Of(a, known) is { } p && Of(b, known) is { } q ? p * b + a * q : null,
        Term.Quotient(var a, var b) => Of(a, known) is { } p && Of(b, known) is { } q ? (p * b - a * q) / (b * b) : null,
        Term.SquareRoot(var a) => Of(a, known) is { } p ? p / (2 * term) : null,
        Term.Exponential(var a) => Of(a, known) is { } p ? p * term : null,
        Term.Logarithm(var a) => Of(a, known) is { } p ? p / a : null,
        Term.Sine(var a) => Of(a, known) is { } p ? p * Term.Cos(a) : null,
        Term.Cosine(var a) => Of(a, known) is { } p ? p * (-1 * Term.Sin(a)) : null,
        Term.Arctangent(var a) => Of(a, known) is { } p ? p / (1 + a * a) : null,
        _ => throw new InvalidOperationException($"A term of an unknown kind: {term}.")
    };
}
