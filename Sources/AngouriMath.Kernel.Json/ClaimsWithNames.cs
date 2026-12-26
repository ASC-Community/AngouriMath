//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace AngouriMath.Kernel.Json;

/// <summary>Claims about polynomials with names in their coefficients, such as a*x - b.</summary>
internal static class ClaimsWithNames
{
    private const int MostRoots = 40, MostConditions = 10;

    // For reading all of a request, in microseconds.
    private const double MostWork = 2_000_000;

    private static readonly Regex Word = new("[A-Za-z][A-Za-z0-9]*");

    /// <summary>Whether one of the words in the text is a name.</summary>
    public static bool HasName(string text) => Word.Matches(text).Any(word => IsName(word.Value));

    /// <summary>One letter, but not x, i or e, which have a meaning already, and not X, I or E, which are easily taken for them.</summary>
    internal static bool IsName(string word) => word is [var letter] && char.IsAsciiLetter(letter) && !"xieXIE".Contains(letter);

    /// <summary>The name, or a <see cref="NotReadException"/> that says why it is none.</summary>
    public static PolynomialInNames Name(string name, bool hasArgument)
        => name == "sqrt" ? throw new NotReadException(hasArgument ? "a square root can only be in a root" : "'sqrt' needs brackets: write sqrt(a)")
         : name.Length > 1 ? throw new NotReadException($"'{name}' is not known here: a name is one letter, and a product is written a*b")
         : hasArgument ? throw new NotReadException($"a multiplication sign is missing after '{name}'")
         : !IsName(name) ? throw new NotReadException($"'{name}' cannot be used here: x is the unknown, i and e are numbers, and neither these nor X, I and E can be names")
         : PolynomialInNames.Letter(name[0]);

    public static string Check(JsonObject json)
    {
        var work = new Work(MostWork);
        var p = Polynomial(Claims.Text(json["polynomial"], "polynomial"), work);
        var texts = List("roots", "a root");
        var real = Claims.Text(json["over"], "over") switch { "real" => true, "complex" => false, _ => throw new NotReadException("\"over\" has to be \"real\" or \"complex\"") };
        if (!real && json.ContainsKey("factors")) throw new NotReadException("\"factors\" are a help for claims about real roots only");
        if (texts.Any(Claims.IsInterval)) throw new NotReadException(real ? "with names or conditions a root cannot be an interval" : "an interval holds real roots only, and with names all complex roots are asked for");
        var ifs = json.ContainsKey("if") ? List("if", "a condition") : [];
        if (texts.Count > MostRoots || ifs.Count > MostConditions) throw new NotReadException($"with names there may be up to {MostRoots} roots and {MostConditions} conditions");
        var conditions = ifs.Select(text => ReadCondition(text, real, work)).Distinct().ToList();
        // A root that is written twice is one root, and the claim says it once.
        var roots = texts.Select(root => new Reader<RootWithNames>(root, new RootWithNamesArithmetic(work)).Read()).Distinct().ToList();

        var factors = json.ContainsKey("factors") ? List("factors", "a factor") : [];
        if (factors.Count > MostRoots) throw new NotReadException($"there may be up to {MostRoots} factors");

        var names = roots.SelectMany(root => root.Parts).Concat(conditions.Select(one => one.Condition.Polynomial)).Append(p).SelectMany(part => part.Letters).Where(letter => letter != PolynomialInNames.X).Distinct().Order().ToList();
        var kind = real ? "real" : "complex";
        var claim = (names.Count == 0 ? "" : $"for all {kind} {string.Join(", ", names)}{(conditions.Count == 0 ? "" : $" with {string.Join(" and ", conditions.Select(one => $"{one.Condition.Polynomial} {one.Relation} 0"))}")}, ")
            + (roots.Count == 0 ? $"{p} = 0 has no {kind} roots" : $"the {kind} roots of {p} = 0 are exactly: {string.Join("; ", roots)}");
        return Claims.Answer(real ? RootSetWithNames.CheckReal(p, [.. conditions.Select(one => one.Condition)], roots, [.. factors.Select(factor => Polynomial(factor, work))]) : RootSetWithNames.Check(p, [.. conditions.Select(one => one.Condition.Polynomial)], roots), claim);

        List<string> List(string key, string what) => (json[key] as JsonArray ?? throw new NotReadException($"\"{key}\" has to be a list")).Select(one => Claims.Text(one, what)).ToList();
    }

    /// <summary>g != 0 for "g != 0", and g - h != 0 for "g != h". Real numbers can also be above and below: "g > h" is g - h > 0.</summary>
    private static (Condition Condition, string Relation) ReadCondition(string text, bool real, Work work)
    {
        var relation = real ? Relation.Match(text).Value : "!=";
        if (relation == "" || text.Split(relation) is not [var left, var right]) throw new NotReadException($"'{text}' is not a condition: write a != 0{(real ? ", a < 0, a > 0, a <= 0 or a >= 0" : "")}");
        var signs = relation switch { "!=" => Signs.NotZero, "<" => Signs.Negative, ">" => Signs.Positive, "<=" => Signs.AtMostZero, _ => Signs.AtLeastZero };
        var g = Polynomial(left, work) - Polynomial(right, work);
        return g.Letters.Contains(PolynomialInNames.X) ? throw new NotReadException($"'{text}' has the unknown x: a condition is about the names")
             : g.Letters.Any() ? (new(g, signs), relation) : throw new NotReadException($"'{text}' is not about a name");
    }

    private static readonly Regex Relation = new("!=|[<>]=?");

    private static PolynomialInNames Polynomial(string text, Work work) => new Reader<PolynomialInNames>(text, new PolynomialInNamesArithmetic(work)).Read();
}

/// <summary>Polynomials in x and in names.</summary>
internal sealed class PolynomialInNamesArithmetic(Work work) : IArithmetic<PolynomialInNames>
{
    private const int MostTerms = 200, HighestDegree = 40;

    public PolynomialInNames Number(Rational value) => value;
    public PolynomialInNames Name(string name, PolynomialInNames? argument) => name == "x" && argument is null ? PolynomialInNames.Letter('x') : ClaimsWithNames.Name(name, argument is not null);
    public PolynomialInNames Add(PolynomialInNames a, PolynomialInNames b) => Limited(work.Plus(a, b));
    public PolynomialInNames Multiply(PolynomialInNames a, PolynomialInNames b) => Limited(work.Times(a, b));
    public PolynomialInNames Divide(PolynomialInNames a, PolynomialInNames b)
        => b.Over(1) is not { } number ? throw new NotReadException("a division by something with a letter is not a polynomial")
         : number.IsZero ? throw new NotReadException("a division by 0") : Multiply(a, 1 / number);

    // x^0 is the polynomial 1. But a^0 has no value for a = 0.
    public PolynomialInNames? SpecialPower(PolynomialInNames value, int power) => power > 0 ? null : value.Letters.Any(letter => letter != PolynomialInNames.X) ? throw PowerOfName() : value.IsZero ? throw new NotReadException("0^0 has no value") : 1;
    public static NotReadException PowerOfName() => new("0^0 has no value, so a power with the exponent 0 is not read if there is a name below it");

    public long Size(PolynomialInNames value) => value.Terms.Values.Select(Length.Of).DefaultIfEmpty().Max();

    /// <summary>The same polynomial, if it is not too large.</summary>
    private PolynomialInNames Limited(PolynomialInNames value)
        => work.TooMuch ? throw new NotReadException("reading this takes too much work")
         : value.Terms.Count > MostTerms ? throw new NotReadException($"a polynomial has more than {MostTerms} terms")
         : value.Terms.Keys.Any(letters => letters.Length > HighestDegree) ? throw new NotReadException($"with names the degree may be up to {HighestDegree}, and the powers of all letters count together")
         : value;
}

/// <summary>Numbers with names and one square root. The result has no value exactly where the text has none: so a/a is not 1.</summary>
internal sealed class RootWithNamesArithmetic(Work work) : IArithmetic<RootWithNames>
{
    private readonly PolynomialInNamesArithmetic polynomials = new(work);

    public RootWithNames Number(Rational value) => new(value, 1);

    public RootWithNames Name(string name, RootWithNames? argument) => (name, argument) switch
    {
        ("i", null) => SquareRoot(-1, 1),
        ("sqrt", { Factor.IsZero: true } a) => SquareRoot(a.Center, a.Below),
        ("sqrt", not null) => throw new NotReadException("a square root inside a square root cannot be stated yet"),
        _ => new(ClaimsWithNames.Name(name, argument is not null), 1)
    };

    public RootWithNames Add(RootWithNames a, RootWithNames b)
    {
        (a, b) = SameRadicand(a, b);
        return a.Below.Equals(b.Below)
            ? Of(Plus(a.Center, b.Center), Plus(a.Factor, b.Factor), a.Radicand, a.Under, a.Below)
            : Of(Plus(Times(a.Center, b.Below), Times(b.Center, a.Below)), Plus(Times(a.Factor, b.Below), Times(b.Factor, a.Below)), a.Radicand, a.Under, Times(a.Below, b.Below));
    }

    public RootWithNames Multiply(RootWithNames a, RootWithNames b)
    {
        // sqrt(q) sqrt(r) = sqrt(q r) if one of them is above 0. If both are below 0 there is a minus sign. If neither is known, there may be one.
        if (a.Center.IsZero && b.Center.IsZero && !a.Factor.IsZero && !b.Factor.IsZero && (KnownSign(a), KnownSign(b)) is var (s, t) && (s > 0 || t > 0 || s * t > 0))
            return Multiply(Of(Times(s < 0 && t < 0 ? -1 : 1, Times(a.Factor, b.Factor)), 0, 0, 1, Times(a.Below, b.Below)), SquareRoot(Times(a.Radicand, b.Radicand), Times(a.Under, b.Under)));
        (a, b) = SameRadicand(a, b);
        var below = Times(a.Below, b.Below);
        var (fractions, mixed, roots) = (Times(a.Center, b.Center), Plus(Times(a.Center, b.Factor), Times(a.Factor, b.Center)), Times(a.Factor, b.Factor));
        // The square of sqrt(r/t) is r/t.
        return roots.IsZero ? Of(fractions, mixed, a.Radicand, a.Under, below)
             : Of(Plus(Times(fractions, a.Under), Times(roots, a.Radicand)), Times(mixed, a.Under), a.Radicand, a.Under, Times(below, a.Under));
    }

    // With s = sqrt(r/t): q/n, q/(m s) = q t s/(m r), and q/(n + m s) = q t (n - m s)/(n^2 t - m^2 r). The last may have 0 below where
    // the text has not, so it is only used where that is a number. All are written with q^2 above and q below, as they have no value for q = 0.
    public RootWithNames Divide(RootWithNames a, RootWithNames b)
    {
        var (n, m, r, t, q) = (b.Center, b.Factor, b.Radicand, b.Under, b.Below);
        if (n.IsZero && m.IsZero) throw new NotReadException("a division by 0");
        if (m.IsZero) return Multiply(a, Of(Times(q, q), 0, 0, 1, Times(n, q)));
        var above = Times(Times(q, q), t);
        if (n.IsZero) return Multiply(a, Of(0, above, r, t, Times(Times(m, r), q)));
        var bottom = Plus(Times(Times(n, n), t), Times(-1, Times(Times(m, m), r)));
        return bottom.Over(1) is { IsZero: false } ? Multiply(a, Of(Times(above, n), Times(-1, Times(above, m)), r, t, Times(bottom, q)))
             : throw new NotReadException("a division by a sum with a square root of a name cannot be stated yet");
    }

    public RootWithNames? SpecialPower(RootWithNames value, int power)
        => power > 0 ? null : value.Parts.Any(part => part.Letters.Any()) ? throw PolynomialInNamesArithmetic.PowerOfName()
         : value.Center.IsZero && value.Factor.IsZero ? throw new NotReadException("0^0 has no value") : Number(1);

    public long Size(RootWithNames value) => value.Parts.Max(polynomials.Size);

    /// <summary>sqrt(radicand/under).</summary>
    private static RootWithNames SquareRoot(PolynomialInNames radicand, PolynomialInNames under)
        => radicand.IsZero ? new(0, under)
         : (under.Over(1), radicand.Over(1)) is ({ }, { } number) && number.ExactSquareRoot() is { } root ? new(root, 1)
         : new(0, 1, radicand, under, 1);

    private RootWithNames Of(PolynomialInNames center, PolynomialInNames factor, PolynomialInNames radicand, PolynomialInNames under, PolynomialInNames below)
        => below.Over(1) is { } number && number != 1 ? Of(Times(center, 1 / number), Times(factor, 1 / number), radicand, under, 1)
         : factor.IsZero ? new(Times(center, under), Times(below, under))
         : new(center, factor, radicand, under, below);

    /// <summary>The same two numbers with one radicand, which the first has then: sqrt(4a) is 2 sqrt(a).</summary>
    private (RootWithNames, RootWithNames) SameRadicand(RootWithNames a, RootWithNames b)
        => b.Factor.IsZero ? (a, b)
         : a.Factor.IsZero ? (a with { Radicand = b.Radicand, Under = b.Under }, b)
         : a.Under.Equals(b.Under) && b.Radicand.Over(a.Radicand)?.ExactSquareRoot() is { } scale ? (a, b with { Factor = Times(b.Factor, scale) })
         : throw new NotReadException("two different square roots in one number cannot be stated yet");

    /// <summary>The sign of the radicand if it is a number, and otherwise 0.</summary>
    private static int KnownSign(RootWithNames a) => (a.Under.Over(1), a.Radicand.Over(1)) is ({ } under, { } radicand) ? under.Sign * radicand.Sign : 0;

    private PolynomialInNames Times(PolynomialInNames a, PolynomialInNames b) => polynomials.Multiply(a, b);
    private PolynomialInNames Plus(PolynomialInNames a, PolynomialInNames b) => polynomials.Add(a, b);
}
