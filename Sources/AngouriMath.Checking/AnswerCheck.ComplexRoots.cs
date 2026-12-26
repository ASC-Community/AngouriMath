//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Core;
using AngouriMath.Kernel;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Number;
using Fraction = AngouriMath.Kernel.Rational;

namespace AngouriMath.Checking;

public static partial class AnswerCheck
{
    /// <summary>Checks that an answer lists all complex solutions x of an equation between two polynomials, and nothing else. Other variables are complex numbers too.</summary>
    /// <remarks>
    /// Theorem. If the status is <see cref="CheckStatus.Proved"/>, take any complex numbers for the other variables. Then the numbers in the answer are the complex solutions of the equation.
    /// A rounded real number stands for a solution, as in <see cref="AreAllRealRoots"/>.
    /// Proof. As there, with rule 3 for complex numbers. If there are real numbers in the answer that are not a + b sqrt(c) with fractions, the kernel shows two things: the real ones are all of the real solutions,
    /// and each of the others is a solution. If there are as many of these as p has roots that are not real, there are no more.
    ///
    /// The kernel has no claim about a rounded number that is not real. Such numbers are only compared with the equation, and then the status is <see cref="CheckStatus.ProvedInPart"/> at best:
    /// the claim is about the real solutions, and says how many others there are. If only the engine knows that a number is real, it says how many there are, and which numbers of the answer are among them.
    /// The theorem about <see cref="CheckStatus.Refuted"/> is the one of <see cref="AreAllRealRoots"/>. For rounded numbers there is one more case: no two are close to each other, and there are more of them than solutions.
    /// </remarks>
    public static Checked AreAllComplexRoots(Entity equation, Variable x, Entity answer, CancellationToken cancellationToken = default)
        => Alone.Do(() => Translation.WhyNotReadOverComplex(equation, x, answer) is { } why ? NotChecked(why) : AreAllRoots(equation, x, answer, isComplex: true), cancellationToken);

    private static Checked ComplexRootsWithoutLetters(Polynomial p, List<Entity> answer, Translation translation)
    {
        var numbers = answer.Select(e => (Entity: e, Exact: new RootTranslation(translation).Of(e) is { } root ? WithoutLetters(root) : (QuadraticNumber?)null)).ToList();
        var exact = numbers.Where(one => one.Exact is not null).Select(one => one.Exact!.Value).ToHashSet();
        var others = numbers.Where(one => one.Exact is null).Select(one => one.Entity).ToList();
        if (others.Count == 0)
        {
            var claim = exact.Count == 0 ? $"{p} = 0 has no complex roots" : $"the complex roots of {p} = 0 are exactly: {string.Join("; ", exact)}";
            return RootSet.CheckComplex(p, exact) is Finding.Refuted(var whyNot) ? Refuted(claim, whyNot) : new(CheckStatus.Proved, claim, [], "");
        }
        if (p.IsZero) return Refuted("0 = 0 has only the complex roots of the answer", "every number is a root of the zero polynomial");
        foreach (var one in exact)
            if (!p.IsZeroAt(one)) return Refuted($"{one} is a root of {p} = 0", $"{one} is not a root");

        // Whether one of the others is real is known if it is a rounded number, or if it has a term with a value. If not, the engine works it out.
        var (real, near) = (new List<Entity>(), new List<Near>());
        foreach (var e in others)
            if (e is Real { IsFinite: true } || new Translation("x", e).Of(e) is { } term && Enclosure.Of(term, 256) is not null) real.Add(e);
            else if (Near.Of(e) is { } number) near.Add(number);
            else return NotChecked($"no number was found for {Translation.Text(e)}");

        var (count, countReal, notReal) = (p.CountDifferentRoots(), p.CountDifferentRealRoots(), exact.Where(one => !one.IsReal).ToList());
        var howMany = $"{p} = 0 has {count} different complex roots, {countReal} of them real";
        // Two that are written differently can be equal, so there can be fewer different ones, and not more.
        if (exact.Count + others.Count < count)
        {
            if (!others.OfType<Complex>().Any(e => FewDigits.Of(e) is not null)) return Refuted($"{p} = 0 has at most {exact.Count + others.Count} different complex roots", $"there are {count}");
            // A number with few digits can stand for two roots. But a real number stands for real roots only.
            if (notReal.Count + near.Count is var given && given < count - countReal && near.All(one => one.Few is null)) return Refuted($"{p} = 0 has at most {given} different roots that are not real", $"there are {count - countReal}");
        }

        if (near.Any(one => !one.IsNotReal))
        {
            // Then only the engine says which real numbers there are.
            foreach (var e in real)
                if (Near.Of(e) is { } number) near.Add(number);
                else return NotChecked($"no number was found for {Translation.Text(e)}");
            return ByNumbers([.. exact], count, exact.Count == 0 ? howMany : $"{howMany}; and among them {(exact.Count == 1 ? "is" : "are")}: {string.Join("; ", exact)}", [], exact.Count > 0, $"the complex roots of {p} = 0");
        }
        // The real ones by themselves. If one is missing there, the engine may call it not real by mistake. So that refutes only answers in which each number is written out.
        var ofReal = RealRootsWithoutLetters(p, [.. numbers.Where(one => one.Exact?.IsReal ?? real.Contains(one.Entity)).Select(one => one.Entity)], translation);
        if (ofReal.Status == CheckStatus.Refuted && near.All(one => one.IsWritten)) return ofReal;
        // Without its claim, as that is known to be false. Not known is which numbers are real.
        if (ofReal.Status == CheckStatus.Refuted) return NotChecked(ofReal.Reason);
        if (ofReal.Status == CheckStatus.NotChecked) return ofReal;
        var proved = $"{howMany}; and {ofReal.Claim}{(notReal.Count == 0 ? "" : $"; and roots that are not real are: {string.Join("; ", notReal)}")}";
        // The real ones are as many as p has, and each is there once. So at least count - countReal are not real, and each of those is a root.
        if (near.Count == 0) return ofReal with { Claim = proved };
        return ByNumbers(notReal, count - countReal, proved, ofReal.LeftOut, real.Count + exact.Count > 0, $"the complex roots of {p} = 0 that are not real");

        static Checked Refuted(string claim, string why) => new(CheckStatus.Refuted, claim, [], why);

        // Whether those in near and these together are so many different roots. The claim names those that are proved, if there are any. If it comes to nothing, what is not known is whether these are all of "the roots".
        Checked ByNumbers(List<QuadraticNumber> known, int count, string claim, IReadOnlyList<string> leftOut, bool isInPart, string theRoots)
        {
            var notProved = $"{theRoots} are exactly those close to: {string.Join("; ", known.Select(one => $"{one}").Concat(near.Select(one => one.Text)))}";
            if (known.Select(Near.Of).ToList() is var others && others.Contains(null)) return NotChecked("a number is too large");
            if (TwoThatAreClose(near) is var (one, other)) return new(CheckStatus.NotChecked, notProved, [], $"{one.Text} and {other.Text} are too close to each other");
            // A number with few digits can stand for two roots, and two such numbers for the same one.
            if (near.Count + known.Count != count && near.Find(one => one.Few is not null) is { Few: var few }
                && (near.Count + known.Count < count || TwoThatAreClose([.. near.Select(one => one.ByItsDigits)]) is not null)) return NotChecked(few!.Why);
            if (near.Count + known.Count != count)
                return new(near.All(one => one.IsWritten) ? CheckStatus.Refuted : CheckStatus.NotChecked, notProved, [], $"there are {count} such roots, and {near.Count + known.Count} are given");
            if (near.Find(one => !one.IsCloseToARootOf(p)) is { } far) return new(CheckStatus.NotChecked, notProved, [], $"{far.Text} is not close to a root, by numbers{far.WhyNotClose}");
            return new(isInPart ? CheckStatus.ProvedInPart : CheckStatus.CheckedByNumbers, claim,
                [.. leftOut, $"whether {string.Join("; ", near.Select(one => one.Text))} {(near.Count == 1 ? "is" : "are")} the {(isInPart ? "other " : "")}root{(near.Count == 1 ? "" : "s")}: by numbers, {(near.Count == 1 ? "it" : "each")} is within 10^(-10) times its size of one{(near.All(one => one.IsWritten) ? "" : ", as the engine works out its value")}"],
                isInPart ? "" : "numbers of the answer are only compared with the equation");

            (Near, Near)? TwoThatAreClose(List<Near> all)
            {
                for (var k = 0; k < all.Count; k++)
                    if (all.Skip(k + 1).Concat(others).FirstOrDefault(other => all[k].IsCloseTo(other!)) is { } other) return (all[k], other);
                return null;
            }
        }
    }

    /// <summary>A number u + v i as the engine works it out, with a distance d that is at most 10^(-10) times its size.</summary>
    /// <param name="Text">How it is named to the user.</param>
    /// <param name="IsWritten">Whether it is in the answer as it is, and not worked out from something else.</param>
    /// <param name="U">The real part.</param>
    /// <param name="V">The imaginary part, without i.</param>
    /// <param name="D">The distance.</param>
    /// <param name="Few">If it is written with too few digits.</param>
    private sealed record Near(string Text, bool IsWritten, Fraction U, Fraction V, Fraction D, FewDigits? Few = null)
    {
        /// <summary>This number with the distance that its digits say. Both parts can be off by one in the last place, and the square root of 1 + 1 is below 3/2.</summary>
        public Near ByItsDigits => Few is null ? this : this with { D = 3 * Few.LastPlace / 2 };

        public string WhyNotClose => Few is null ? "" : $"; {Few.Why}";

        /// <summary>Whether no real number is as close as d.</summary>
        public bool IsNotReal => Size(V) > D;

        public static Near? Of(Entity e)
        {
            // A number that is written is read as it is.
            if ((e as Complex ?? Engine.Value(e)) is not { IsFinite: true } value || FractionOf(value.RealPart) is not { } u || FractionOf(value.ImaginaryPart) is not { } v) return null;
            return new(TextOf(e), e is Complex, u, v, (Size(u) > Size(v) ? Size(u) : Size(v)) / Ten(10), e is Complex written ? FewDigits.Of(written) : null);
        }

        /// <summary>The number as it is written, or 12 digits of its value if that is long: the first part of a long text can be that of another number too.</summary>
        public static string TextOf(Entity e)
        {
            if (e is not Complex or Entity.Number.Rational && Translation.Text(e) is { Length: <= 60 } text || (e as Complex ?? Engine.Value(e)) is not { IsFinite: true } value) return Translation.Text(e);
            var (u, v) = (Short(value.RealPart), Short(value.ImaginaryPart));
            // Not as an entity: the engine takes a number for 0 if it is small enough.
            return v.IsZero ? $"{u}" : u.IsZero ? $"{v}i" : $"{u} {(v.IsNegative ? "-" : "+")} {v.Abs()}i";

            static PeterO.Numbers.EDecimal Short(Real part) => part.EDecimal.RoundToPrecision(PeterO.Numbers.EContext.ForPrecision(12));
        }

        public static Near? Of(QuadraticNumber one)
        {
            if (Enclosure.Of(Term.Sqrt(Size(one.Radicand)), 256) is not { } near) return null;
            var root = one.HasMinus ? -near.Low : near.Low;
            return one.IsReal ? new($"{one}", false, one.Center + root, 0, near.High - near.Low) : new($"{one}", false, one.Center, root, near.High - near.Low);
        }

        public bool IsCloseTo(Near other)
        {
            var (u, v, d) = (U - other.U, V - other.V, D + other.D);
            return u * u + v * v <= d * d;
        }

        /// <summary>Whether a root of p is as close to this number z as d.</summary>
        /// <remarks>
        /// With the roots r1, ..., rn of p, p'(z)/p(z) is the sum of all 1/(z - rk). So if the root that is closest to z has the distance s, this is at most n/s, and s is at most n |p(z)/p'(z)|.
        /// But z is what the engine works out. And this is not a check of the kernel. So nothing is called proved because of it.
        /// </remarks>
        public bool IsCloseToARootOf(Polynomial p)
        {
            var (value, slope) = ((U: (Fraction)0, V: (Fraction)0), (U: (Fraction)0, V: (Fraction)0));
            // Horner's rule for p and p' at once.
            foreach (var c in p.Coefficients.Reverse())
            {
                slope = (slope.U * U - slope.V * V + value.U, slope.U * V + slope.V * U + value.V);
                value = (value.U * U - value.V * V + c, value.U * V + value.V * U);
            }
            return p.Degree * p.Degree * (value.U * value.U + value.V * value.V) <= D * D * (slope.U * slope.U + slope.V * slope.V);
        }
    }
}
