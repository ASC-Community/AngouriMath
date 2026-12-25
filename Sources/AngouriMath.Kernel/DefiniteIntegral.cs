//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

namespace AngouriMath.Kernel;

/// <summary>Checks claims about integrals from a to b.</summary>
public static class DefiniteIntegral
{
    /// <summary>Whether the integral of f from a to b is the value.</summary>
    /// <remarks>
    /// Theorem. Let F, its derivative D by the rules, and f have a value for every x from a to b, both ends included, and let D = f wherever all three have one.
    /// Then the integral is F(b) - F(a). Proof: a term is made of functions that are continuous wherever they have a value, so f is continuous from a to b.
    /// F has the derivative D = f at each x there, see <see cref="Derivative"/>. The rest is the fundamental theorem of calculus. For a above b both sides change their
    /// sign, and for a = b both are 0.
    /// F is only a help for the proof. If it is not given or does not help, the bounds of f can still show that the value is wrong.
    /// </remarks>
    public static Finding Is(Term f, Term a, Term b, Term value, Term? F = null)
    {
        if (Enclosure.Of(a + b, 64) is not { } ends) return new Finding.Unknown("it is not shown that both ends have a value");
        var why = F is null ? "without an antiderivative this can only be refuted" : ForEveryX.IsAntiderivative(F, f, ends.Low / 2) switch
        {
            Finding.Refuted(var reason) => $"F' = f is false for the antiderivative F that was given: {reason}",
            Finding.Unknown(var reason) => $"F' = f is not proved for the antiderivative F that was given: {reason}",
            _ => Enclosure.OfIntegral(F + Derivative.Of(F)! + f, a, b, 0, out var near) is null ? $"near x = {near} it is not shown that F, F' and f have a value" : null
        };
        if (why is null)
            // V has no x in it. It is written with the same fractions as the other two.
            return Decide.SignOf(F!.At(b) - F.At(a) - value.At(Term.X)) switch
            {
                Sign.Zero => new Finding.Proved(),
                Sign.Positive => new Finding.Refuted("the integral is F(b) - F(a), and that is larger"),
                Sign.Negative => new Finding.Refuted("the integral is F(b) - F(a), and that is smaller"),
                _ => new Finding.Unknown("the integral is F(b) - F(a), and that is equal to the number given or very close to it and neither is proved, or that number may have no value")
            };
        if (Enclosure.Of(value, 64) is { } claimed)
            foreach (var depth in new[] { 4, 9 })
                if (Enclosure.OfIntegral(f, a, b, depth, out _) is not { } integral) break;
                else if ((integral.Low - claimed.High).Sign > 0) return new Finding.Refuted("the integral is larger, by the bounds of f");
                else if ((integral.High - claimed.Low).Sign < 0) return new Finding.Refuted("the integral is smaller, by the bounds of f");
        return new Finding.Unknown(why);
    }
}
