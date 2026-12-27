//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Text.Json;
using System.Text.Json.Nodes;

namespace AngouriMath.Kernel.Json;

/// <summary>Claims in, verdicts out, both as JSON.</summary>
/// <remarks>
/// A request is {"polynomial": "x^3 - 2", "over": "real", "roots": ["(1, 2)"]}, and claims that these are all the roots.
/// With other letters in the coefficients it may have conditions: {"polynomial": "a*x - b", "over": "complex", "if": ["a != 0"], "roots": ["b/a"]}.
/// With "over": "real" these letters are real numbers, and conditions can also have > >= &lt; and &lt;=: {"polynomial": "x^2 - a", "over": "real", "if": ["a > 0"], "roots": ["sqrt(a)", "-sqrt(a)"]}.
/// Then "factors": ["x^2 + a^2 + 1"] can help the proof: these are factors of the polynomial that have no real root.
/// Or it is {"left": "e^pi", "relation": ">", "right": "pi^e"}, and compares two real numbers.
/// With "for_all": "x" the two sides have an x in them, and the claim is about every real x for which both have a value.
/// With "for_all": ["x", "a", "b"] they can have these letters too, and the claim is about every real number for each of them. If x is not in the list, it is added.
/// Such a claim can also be {"left": "x^4 + 1", "relation": ">", "right": "x", "for_all": "x"}, with quotients of polynomials in x.
/// {"left": "x^2", "relation": ">=", "right": "2", "solution": ["(-infinity, -sqrt(2)]", "[sqrt(2), infinity)"]} claims that these are all the real solutions.
/// Next to intervals there can be single numbers, and an end without a formula is written as the interval that it is in: "((1, 2), infinity)" for x^3 > 2.
/// And {"antiderivative": "x*ln(x) - x", "of": "ln(x)", "for_all": "x"} claims that the derivative of the first by x is the second. Here the list begins with x.
/// This one and an equality for all x may have conditions, as in "if": ["a > 0", "x != 1", "c = 0"]. Then they are about the numbers for which all of these hold.
/// {"integral_of": "ln(x)", "from": "1", "to": "e", "is": "1", "antiderivative": "x*ln(x) - x"} is about a definite integral. The last one is a help for the proof. "from" and "to" can also be "infinity" and "-infinity".
/// f may have no value for a few x, such as 1/sqrt(x) for 0. The integral is an improper one then, and the claim says so.
/// {"integral_of": "1/x", "from": "-1", "to": "1", "is": "none", "pole": "0"} claims that there is no such integral either, as f has a pole at that x.
/// {"integral_of": "1/x", "from": "1", "to": "infinity", "is": "none"} is the same claim for an integral that grows without limit at an end. An "antiderivative" that does so can help.
/// With other letters than x, "for_all" is a list of these, and there may be conditions: {"integral_of": "1/x", "from": "a", "to": "b", "is": "ln(b/a)", "antiderivative": "ln(x)", "for_all": ["a", "b"], "if": ["a > 0", "b > 0"]}.
/// Then the claim is that for all numbers for the letters for which the conditions hold, f has a value for every x from a to b, and the integral is this. It needs the "antiderivative", and no end may be infinity.
/// The answer has a "status": "proved", "refuted" with a "reason", "unknown" where neither is proved, or "declined" with a "reason" where
/// the request cannot be read.
/// "claim" says in full what was checked, from what was read and not from the request, so that a misreading is visible.
/// </remarks>
public static class Claims
{
    /// <summary>The verdict on one request.</summary>
    public static string Check(string request)
    {
        try
        {
            var json = Object(request);
            if (json.FirstOrDefault(part => HasNextArgument(part.Value)).Key is { } both)
                throw new NotReadException($"\"{both}\" has '</' in it, so it seems to hold the next argument too: send each argument by itself");
            if (json.ContainsKey("integral_of")) return json.ContainsKey("for_all") ? IntegralWithLetters(json) : Integral(json);
            if (json.ContainsKey("solution")) return ClaimsAboutInequalities.Check(json);
            if (json.ContainsKey("for_all")) return EqualForEveryX(json);
            if (json.ContainsKey("relation")) return Comparison(json);
            if (json.ContainsKey("antiderivative")) throw new NotReadException("a claim with \"antiderivative\" also has \"of\" and \"for_all\": \"x\", or it is about an integral and has \"integral_of\"");
            foreach (var (key, _) in json)
                if (key is not ("polynomial" or "over" or "roots" or "if" or "factors")) throw new NotReadException($"'{key}' is not known: a request has \"polynomial\", \"over\" and \"roots\", or \"left\", \"relation\" and \"right\"");
            if (json.ContainsKey("if") && json["if"] is not JsonArray { Count: 0 } || json.ContainsKey("factors") || Texts(json).Any(ClaimsWithNames.HasName)) return ClaimsWithNames.Check(json);
            var p = new Reader<Polynomial>(Text(json["polynomial"], "polynomial"), new PolynomialArithmetic()).Read();
            var roots = (json["roots"] as JsonArray ?? throw new NotReadException("\"roots\" has to be a list")).Select(root => Text(root, "a root")).ToList();
            return Text(json["over"], "over") switch
            {
                "complex" when roots.Any(IsInterval) => throw new NotReadException("an interval holds real roots only: use it with \"over\": \"real\""),
                "complex" => All(p, "complex", roots.Select(Number), Size, RootSet.CheckComplex),
                "real" when roots.Any(IsInterval) => All(p, "real", roots.Select(IntervalOrNumber), Size, (p, all) => RootSet.CheckRealIntervals(p, all.OfType<Interval>(), all.OfType<QuadraticNumber>())),
                "real" => All(p, "real", roots.Select(Number), Size, RootSet.CheckReal),
                _ => throw new NotReadException("\"over\" has to be \"real\" or \"complex\"")
            };
        }
        catch (NotReadException notRead) { return Answer("declined", notRead.Message, null); }
        catch (InsufficientExecutionStackException) { return Answer("declined", "the stack is too small for a number that is nested this deeply", null); }
    }

    /// <summary>Every relation is one about the sign of left - right.</summary>
    internal static Sign[] SignsFor(string relation) => relation switch
    {
        "=" => [Sign.Zero],
        "!=" => [Sign.Negative, Sign.Positive],
        "<" => [Sign.Negative],
        ">" => [Sign.Positive],
        "<=" => [Sign.Negative, Sign.Zero],
        ">=" => [Sign.Positive, Sign.Zero],
        _ => throw new NotReadException("\"relation\" has to be =, !=, <, >, <= or >=")
    };

    private static string Comparison(JsonObject json)
    {
        foreach (var (key, _) in json)
            if (key is not ("left" or "relation" or "right")) throw new NotReadException($"'{key}' is not known: a comparison has \"left\", \"relation\" and \"right\"");
        var arithmetic = new TermArithmetic();
        var (left, right) = (Side("left"), Side("right"));
        var relation = Text(json["relation"], "relation");
        var holds = SignsFor(relation);
        // Each function takes some 10 ms at most, so 50 of them take about three seconds with all the numbers of bits that are tried. With the algebra, which has a limit of its own, it is some ten seconds at most.
        if (Functions(left).Concat(Functions(right)).Distinct().Count() > 50) throw new NotReadException("checking this would take too long: it has more than 50 different functions and roots");
        var claim = $"{left} {relation} {right}";
        var sign = Decide.SignOf(left - right);
        return sign == Sign.Unknown ? Answer("unknown", "neither the claim nor its opposite is proved: the sides may be equal or too close to tell, one may have no value, or a number is beyond the limits", claim)
             : holds.Contains(sign) ? Answer("proved", null, claim)
             : Answer("refuted", sign switch { Sign.Zero => "the two sides are equal", Sign.Positive => "the left side is larger", _ => "the right side is larger" }, claim);

        static IEnumerable<Term> Functions(Term term) => term switch
        {
            Term.Sum(var a, var b) => Functions(a).Concat(Functions(b)),
            Term.Product(var a, var b) => Functions(a).Concat(Functions(b)),
            Term.Quotient(var a, var b) => Functions(a).Concat(Functions(b)),
            Term.SquareRoot(var a) => Functions(a).Append(term),
            Term.Exponential(var a) => Functions(a).Append(term),
            Term.Logarithm(var a) => Functions(a).Append(term),
            Term.Sine(var a) => Functions(a).Append(term),
            Term.Cosine(var a) => Functions(a).Append(term),
            Term.Arctangent(var a) => Functions(a).Append(term),
            Term.CircleNumber => [term],
            _ => []
        };

        Term Side(string side) => new Reader<CountedTerm>(Text(json[side], side), arithmetic).Read().Term;
    }

    // The words are others where a and b can be letters of the claim.
    private static string PowerNote(string a, string b) => $". Here {a}^{b} is exp({b}*ln({a})) where {b} is not a whole number that is written out, so {a} has to be above 0";

    private static string EqualForEveryX(JsonObject json)
    {
        var isAntiderivative = json.ContainsKey("antiderivative");
        foreach (var (key, _) in json)
            if (!(key is "for_all" or "if" || (isAntiderivative ? key is "antiderivative" or "of" : key is "left" or "relation" or "right")))
                throw new NotReadException($"'{key}' is not known: a claim for all x has \"left\", \"relation\" and \"right\", or \"antiderivative\" and \"of\"");
        var letters = json["for_all"] is JsonArray list ? Letters([.. list.Select(letter => Text(letter, "a letter"))], isAntiderivative)
            : Text(json["for_all"], "for_all") == "x" ? "" : throw new NotReadException("\"for_all\" has to be \"x\", or a list of letters as in [\"x\", \"a\"]");
        if (!isAntiderivative && Text(json["relation"], "relation") != "=") return letters == "" ? ClaimsAboutInequalities.Check(json) : throw new NotReadException("with other letters than x, \"relation\" has to be = for now");
        var arithmetic = new TermArithmetic(withX: true, letters);
        var conditions = json.ContainsKey("if") ? Conditions.Read(json["if"], arithmetic, letters, isAntiderivative) : [];
        var (left, right) = isAntiderivative ? (Side("antiderivative"), Side("of")) : (Side("left"), Side("right"));
        // As for two numbers, this is some ten seconds at most.
        if (arithmetic.Functions > 50) throw new NotReadException("checking this would take too long: it has more than 50 different functions and roots");
        var note = arithmetic.HasPowerForAbove0Only ? letters == "" ? PowerNote("a", "b") : PowerNote("base", "exponent") : "";
        var (all, byX) = (string.Join(", ", letters.Prepend('x')) + Conditions.Text(conditions, ref note), letters == "" ? "" : " with respect to x");
        if (!isAntiderivative) return Answer(ForEveryX.AreEqual(left, right, letters, conditions), $"for every real {all} for which both sides have a value: {left} = {right}{note}");
        var finding = ForEveryX.IsAntiderivative(left, right, null, letters, conditions);
        // ln(x) fits 1/x, but it is no answer to 1/x for all x. The claim does not say that it is, and so that this is seen, it names an example.
        if (finding is Finding.Proved && ForEveryX.ExampleWithoutF(left, right, letters, conditions) is { } example) note += $". For {example}, f has a value and F has none";
        return Answer(finding, $"for every real {all} for which F = {left}, its derivative F'{byX} by the rules and f = {right} have a value: F' = f{note}");

        Term Side(string side) => new Reader<CountedTerm>(Text(json[side], side), arithmetic).Read().Term;
    }

    // "ab" for ["x", "a", "b"]. An equality for all of these numbers is the same for ["a", "b", "x"], and to add an x that the list lacks only makes it say more.
    // But ["a"] can mean the derivative by a.
    private static string Letters(string[] names, bool isAntiderivative)
        => isAntiderivative && names is not ["x", ..] ? throw new NotReadException("a list for \"for_all\" has to begin with \"x\", as in [\"x\", \"a\", \"b\"], as the derivative is by x: if your variable has another name, write x for it")
         : names.Where(name => name != "x").FirstOrDefault(name => !ClaimsWithNames.IsName(name)) is { } other ? throw new NotReadException($"'{other}' cannot be a letter here: one is a letter from a to z or A to Z, but not e or i, which are numbers, nor X, E or I. x is the first")
         : names.Distinct().Count() < names.Length ? throw new NotReadException("a letter is twice in \"for_all\"")
         : string.Concat(names.Where(name => name != "x"));

    private static string Integral(JsonObject json)
    {
        foreach (var (key, _) in json)
            if (key is not ("integral_of" or "from" or "to" or "is" or "antiderivative" or "pole")) throw new NotReadException($"'{key}' is not known: an integral has \"integral_of\", \"from\", \"to\", \"is\", \"antiderivative\" and \"pole\"");
        var (withX, numbers) = (new TermArithmetic(withX: true), new TermArithmetic());
        var f = Read("integral_of", withX);
        // The claim is not about F, so a power in F is not part of it.
        var note = withX.HasPowerForAbove0Only ? PowerNote("a", "b") : "";
        var (a, b) = (End("from"), End("to"));
        var value = Text(json["is"], "is") == "none" ? null : Read("is", numbers);
        var pole = json.ContainsKey("pole") ? Read("pole", numbers) : null;
        var F = json.ContainsKey("antiderivative") ? Read("antiderivative", withX) : null;
        if (withX.Functions + numbers.Functions > 50) throw new NotReadException("checking this would take too long: it has more than 50 different functions and roots");
        // The ends and 0 are tried without being named.
        IntegralPlace? named = pole is null ? null : new(a, b, pole);
        IntegralPlace[] places = [new(a, b, a), new(a, b, b), new(a, b, 0)];
        var atPole = new Dictionary<IntegralPlace, Finding>();
        if (value is null)
        {
            var none = $"f = {f} has no integral from {a} to {b}, also no improper one";
            return WhyNone(named is null ? places : [named, .. places]) is { } why ? Answer(new Finding.Proved(), $"{none}, {why}{note}") : Answer(new Finding.Unknown(NothingGrows()), none + note);
        }
        // Where there is no integral, each value is wrong.
        var reason = named is null ? null : WhyNone([named]);
        var finding = reason is null ? DefiniteIntegral.Is(f, a, b, value, F) : new Finding.Unknown("");
        if (finding is Finding.Unknown && (reason ?? WhyNone(places)) is { } noValue) finding = new Finding.Refuted($"f has no integral, also no improper one, {noValue}");
        if (a.Number is not { } from || b.Number is not { } to) note += ". It is meant as an improper integral: a limit at infinity, and at each x where f has no value";
        else if (finding is not Finding.Unknown && !DefiniteIntegral.HasValues(f, from, to, out var near)) note += $". It is meant as an improper integral where f has no value. Near x = {near} no value is shown";
        return Answer(finding, $"the integral of {f} from {a} to {b} is {value}{note}");

        string? WhyNone(IntegralPlace[] places)
        {
            if (places.FirstOrDefault(place => AtPole(place) is Finding.Proved)?.Place is { } p) return $"as |f| is at least k/|{Term.X - p.Number!}| near x = {p} for some k > 0, wherever f has a value";
            if (IntegralThatGrows.HasNoIntegral(f, places, out var where) is Finding.Proved)
                return where!.Place.Number is { } c ? $"as |f| is at least k/(h*ln(1/h)) for h = |{Term.X - c}| near x = {c}, on one side of it, for some k > 0" : $"as |f| is at least k/(|x|*ln|x|) near x = {where.Place} for some k > 0";
            if (F is not null && IntegralThatGrows.HasNoIntegral(f, places, out where, F) is Finding.Proved)
                return $"as an antiderivative of f goes to infinity or -infinity for x that go to {where!.Place}{(where.Place.Number is null ? "" : " from one side")}, wherever f has a value";
            return null;
        }

        Finding AtPole(IntegralPlace place) => atPole.TryGetValue(place, out var known) ? known : atPole[place] = IntegralWithPole.HasNoIntegral(f, place);

        string NothingGrows()
        {
            const string NotShown = "not shown that the integral grows without limit at", NotProved = "F' = f is not proved for the antiderivative F that was given";
            var wrong = F is null ? null : ForEveryX.IsAntiderivative(F, f) switch { Finding.Proved => null, Finding.Refuted(var example) => $"{NotProved}, as {example}", _ => NotProved };
            if (named is not null) return $"{((Finding.Unknown)AtPole(named)).Reason}. It is also {NotShown} this point, at an end or at 0{(wrong is null ? "" : $". {wrong}")}";
            return wrong is not null ? $"{wrong}, and it is {NotShown} an end or at 0"
                : $"it is {NotShown} an end or at 0, and there may be one. {(F is null ? "An \"antiderivative\" can help, and so can" : "What can help is")} a point from a to b where f has a pole, such as \"pole\": \"pi/2\"";
        }

        Term Read(string part, TermArithmetic arithmetic) => new Reader<CountedTerm>(Text(json[part], part), arithmetic).Read().Term;

        IntegralEnd End(string part) => InfiniteEnd(Text(json[part], part)) ?? Read(part, numbers);
    }

    private static string IntegralWithLetters(JsonObject json)
    {
        foreach (var (key, _) in json)
            if (key is not ("integral_of" or "from" or "to" or "is" or "antiderivative" or "for_all" or "if")) throw new NotReadException($"'{key}' is not known: an integral with letters has \"integral_of\", \"from\", \"to\", \"is\", \"antiderivative\", \"for_all\" and \"if\"");
        // x is the variable of the integral, and the claim is not for all x. If it is in the list, that says nothing.
        var letters = Letters([.. (json["for_all"] as JsonArray ?? throw new NotReadException("for an integral, \"for_all\" has to be a list of the letters in it other than x, as in [\"a\", \"b\"]")).Select(letter => Text(letter, "a letter"))], false);
        if (letters == "") throw new NotReadException("\"for_all\" has no letter other than x: leave it out if there is none, as x is the variable of the integral");
        var (withX, others) = (new TermArithmetic(withX: true, letters), new TermArithmetic(letters: letters));
        var conditions = Conditions.Read(json["if"] ?? new JsonArray(), others, letters, false);
        foreach (var (letter, given) in others.Given) withX.Given[letter] = given;
        var f = Read("integral_of", withX);
        var (a, b, value) = (End("from"), End("to"), Read("is", others));
        // The claim is not about F, so a power in F is not part of it.
        var note = withX.HasPowerForAbove0Only || others.HasPowerForAbove0Only ? PowerNote("base", "exponent") : "";
        var F = json.ContainsKey("antiderivative") ? Read("antiderivative", withX) : null;
        if (withX.Functions + others.Functions > 50) throw new NotReadException("checking this would take too long: it has more than 50 different functions and roots");
        var all = string.Join(", ", letters.AsEnumerable()) + Conditions.Text(conditions, ref note);
        return Answer(Kernel.IntegralWithLetters.Is(f, a, b, value, F, letters, conditions), $"for every real {all}: the integral of {f} by x from {a} to {b} is {value}{note}");

        Term Read(string part, TermArithmetic arithmetic) => new Reader<CountedTerm>(Text(json[part], part), arithmetic).Read().Term;

        IntegralEnd End(string part) => InfiniteEnd(Text(json[part], part)) ?? Read(part, others);
    }

    // Null for a number.
    private static IntegralEnd? InfiniteEnd(string text) => text.Trim().ToLowerInvariant() switch
    {
        "infinity" or "+infinity" or "inf" or "+inf" or "oo" or "+oo" or "\u221e" or "+\u221e" => IntegralEnd.Infinity,
        "-infinity" or "-inf" or "-oo" or "-\u221e" => IntegralEnd.MinusInfinity,
        _ => null
    };

    private static string All<T>(Polynomial p, string kind, IEnumerable<T> roots, Func<T, long> size, Func<Polynomial, IEnumerable<T>, Finding> check)
    {
        // A root that is written twice is one root, and the claim says it once.
        var all = roots.Distinct().ToList();
        // The time grows with the square of the degree and with the length of the numbers. Within these limits it is a few seconds at most.
        if (!p.IsZero && ((long)p.Degree * p.Degree * Length.Of(p.Coefficients) > 100_000 || (long)p.Degree * p.Degree * all.Sum(size) > 4_000_000))
            throw new NotReadException("checking this would take too long: the degree is too high for numbers of this length");
        var claim = all.Count == 0 ? $"{p} = 0 has no {kind} roots" : $"the {kind} roots of {p} = 0 are exactly: {string.Join("; ", all.Select(root => root is Interval ? $"one in {root}" : $"{root}"))}";
        return Answer(check(p, all), claim);
    }

    internal static string Answer(Finding finding, string claim) => finding switch
    {
        Finding.Refuted(var reason) => Answer("refuted", reason, claim),
        Finding.Unknown(var reason) => Answer("unknown", reason, claim),
        Finding.Proved => Answer("proved", null, claim),
        var other => throw new InvalidOperationException($"A finding of an unknown kind: {other}.")
    };

    /// <summary>The polynomial and the roots, as far as they are texts.</summary>
    private static IEnumerable<string> Texts(JsonObject json)
    {
        foreach (var node in (json["roots"] as JsonArray ?? []).Prepend(json["polynomial"]))
        {
            string? text;
            try { text = Text(node, ""); }
            catch (NotReadException) { continue; }
            yield return text;
        }
    }

    // A program that writes </antiderivative><parameter name="of"> between two arguments has not taken them apart. No formula has '</' in it.
    private static bool HasNextArgument(JsonNode? node)
    {
        try { return node is JsonValue && Text(node, "").Contains("</"); }
        catch (NotReadException) { return false; }
    }

    private static JsonObject Object(string request)
    {
        try
        {
            var json = JsonNode.Parse(request, documentOptions: new() { AllowDuplicateProperties = false }) as JsonObject;
            _ = json?.Count;    // the names are read here, and not before
            return json ?? throw new NotReadException("the request has to be a JSON object");
        }
        // The last two are for half of a surrogate pair, which is not a text.
        catch (Exception e) when (e is JsonException or ArgumentException or InvalidOperationException) { throw new NotReadException("the request is not valid JSON, or has a name twice"); }
    }

    internal static string Text(JsonNode? node, string what)
    {
        try { return node is JsonValue value && value.TryGetValue<string>(out var text) ? text : throw new NotReadException($"{what} has to be a text"); }
        catch (InvalidOperationException) { throw new NotReadException($"{what} is not a valid text"); }
    }

    internal static QuadraticNumber Number(string root) => new Reader<Surd>(root, new SurdArithmetic()).Read().Number;

    private static long Size(QuadraticNumber x) => Math.Max(Length.Of(x.Center), Length.Of(x.Radicand));
    private static long Size(object x) => x is Interval(var from, var to) ? Math.Max(Length.Of(from), Length.Of(to)) : Size((QuadraticNumber)x);

    internal static bool IsInterval(string root) => root.Contains(',');

    /// <summary>An <see cref="Interval"/> or a <see cref="QuadraticNumber"/>. An interval with two equal ends stands for that number.</summary>
    internal static object IntervalOrNumber(string root)
    {
        if (!IsInterval(root)) return Number(root);
        var inside = root.Trim();
        return inside.StartsWith('(') && inside.EndsWith(')') && inside[1..^1].Split(',') is [var from, var to]
            ? (Fraction(from), Fraction(to)) is var (a, b) && a != b ? new Interval(a, b) : (QuadraticNumber)a
            : throw new NotReadException($"'{root}' is not an interval: write (a, b)");
    }

    private static Rational Fraction(string text)
        => Number(text) is { Radicand.IsZero: true, Center: var value } ? value : throw new NotReadException($"'{text}' is not a fraction: write an interval between two fractions");

    private static string Answer(string status, string? reason, string? claim)
    {
        var answer = new JsonObject { ["status"] = status };
        if (reason is not null) answer["reason"] = reason;
        if (claim is not null) answer["claim"] = claim;
        return answer.ToJsonString(new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
    }
}
