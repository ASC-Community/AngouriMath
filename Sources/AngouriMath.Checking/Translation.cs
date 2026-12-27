//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Numerics;
using System.Runtime.CompilerServices;
using AngouriMath.Core;
using AngouriMath.Kernel;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Number;
using Fraction = AngouriMath.Kernel.Rational;
using Rational = AngouriMath.Entity.Number.Rational;

namespace AngouriMath.Checking;

/// <summary>Entities as terms of the kernel. All of them share one table of letters.</summary>
/// <remarks>
/// The rules are about entities without a codomain that changes something. <see cref="WhyNotRead"/> refuses all others first.
/// Rule 1. Give each variable a real number. If the term has a value then, the entity has the same value.
/// Rule 2. If the entity has a real value then and the term has none, <see cref="RealValues"/> says so.
/// A claim that is proved is about the terms. With both rules it is about the entities: where all have real values and nothing is left out,
/// these are the values of the terms.
/// </remarks>
internal sealed class Translation
{
    // Not e and i, which are numbers in the kernel's texts, nor x, which is the variable of the claim.
    private const string Free = "abcdfghjklmnopqrstuvwyzABCDFGHJKLMNOPQRSTUVWYZ";
    private const int Deepest = 200, MostParts = 2000, MostFunctions = 50, MostPartsInText = 100;
    internal const int HighestPower = 100, LongestNumber = 10_000;
    internal const string TooDeep = "it is nested too deeply";

    private readonly Dictionary<string, char> letters = [];
    // Equal parts become one object, as the kernel works out each object once.
    private readonly Dictionary<Term, (Term Term, int Depth, long Parts)> once = [];
    private int functions;
    private readonly Dictionary<Entity, Term?> known = new(ReferenceEqualityComparer.Instance);

    /// <param name="x">The name of the variable that becomes the x of the kernel.</param>
    /// <param name="all">All entities of the claim, as each variable in them needs a letter of its own.</param>
    public Translation(string x, params Entity[] all)
    {
        letters[x] = 'x';
        if (WhyNotRead(all) is { } why) { WhyNot = why; return; }
        // By name, as a variable is its name: x and domain(x, RR) are not equal as entities, and are the same x.
        // Names of one letter come first, so that they keep it.
        foreach (var name in NamesIn(all).OrderBy(name => name.Length).ThenBy(name => name, StringComparer.Ordinal))
            if (!letters.ContainsKey(name))
            {
                if (Free.Except(letters.Values).ToList() is not [var next, ..] free) { WhyNot = "it has too many variables"; return; }
                letters[name] = name.Length == 1 && free.Contains(name[0]) ? name[0] : next;
            }
    }

    /// <summary>Why these entities must not be read at all, or null. This is the first thing asked about whatever comes from outside, and about the whole of it: an answer with its conditions, and an equation.</summary>
    /// <remarks>
    /// The engine's own methods use up the stack if an entity is nested too deeply. And domain(e, D) has no value where that of e is not in D. No rule says this,
    /// so nothing that follows looks at a codomain.
    /// </remarks>
    internal static string? WhyNotRead(params Entity[] all)
    {
        var depth = 0;
        foreach (var level in Levels(all))
        {
            if (++depth > Deepest) return TooDeep;
            // Only its kind is written. The whole entity could use up the stack, as the depth is not known yet.
            if (level.FirstOrDefault(e => !CodomainChangesNothing(e)) is { } e) return $"a part of the kind {e.GetType().Name} has the codomain {e.Codomain}, which may change its value";
        }
        return null;
    }

    /// <summary>The same for claims about complex numbers. There domain(a, RR) has no value for a = i, so a variable with such a codomain is refused too.</summary>
    internal static string? WhyNotReadOverComplex(params Entity[] all)
        => WhyNotRead(all) ?? (Levels(all).SelectMany(level => level).FirstOrDefault(e => e is Variable and not Constant && e.Codomain < Domain.Complex) is { } v
            ? $"a variable has the codomain {v.Codomain}, and the claim is about complex numbers" : null);

    /// <summary>Whether the entity has the same value as with any other codomain, for real variables.</summary>
    private static bool CodomainChangesNothing(Entity e) => e.Codomain == Domain.Any || e switch
    {
        Integer => e.Codomain >= Domain.Integer,
        Rational => e.Codomain >= Domain.Rational,
        // A variable is a real number, and pi, e and |a| are real too, as is whatever the engine gives this codomain by itself.
        Real or Variable or Absf or Ref or Imf or Argf or Modf => e.Codomain >= Domain.Real,
        Statement => e.Codomain == Domain.Boolean,
        ContinuousNode => e.Codomain >= Domain.Complex,
        // Such as "a provided c", and sets. Some others, such as the number of elements of a set, have a smaller codomain by themselves. No rule reads those.
        _ => false
    };

    /// <summary>The names of all variables, in entities that can be read.</summary>
    internal static HashSet<string> NamesIn(params Entity[] all) => [.. PartsOf(all).OfType<Variable>().Where(v => v is not Constant).Select(v => v.Name)];

    /// <summary>The entities and all of their parts. One object that occurs often in a level comes once: an entity can have more parts than any computer can count.</summary>
    internal static IEnumerable<Entity> PartsOf(params Entity[] all) => Levels(all).SelectMany(level => level);

    // The entities, their parts, the parts of those, and so on.
    private static IEnumerable<IReadOnlyCollection<Entity>> Levels(Entity[] all)
    {
        for (IReadOnlyCollection<Entity> level = all; level.Count > 0; level = level.SelectMany(e => e.DirectChildren).ToHashSet<Entity>(ReferenceEqualityComparer.Instance)) yield return level;
    }

    /// <summary>Why there is no term.</summary>
    public string? WhyNot { get; private set; }

    /// <summary>The letters next to x.</summary>
    public string Letters => string.Concat(letters.Values.Where(letter => letter != 'x'));

    /// <summary>Which letter stands for which variable, where they are not the same, such as "a stands for a_1". Nothing else tells it, so it is in each claim.</summary>
    public string Meaning => MeaningWithout("");

    /// <summary>The same without one of the variables.</summary>
    public string MeaningWithout(string name) => string.Join(", ", letters.Where(pair => pair.Key != pair.Value.ToString() && pair.Key != name).Select(pair => $"{pair.Value} stands for {pair.Key}"));

    /// <summary>The letter of the variable with this name.</summary>
    public char LetterOf(string name) => letters[name];

    /// <summary>Whether it has one. A condition of an F that was given can be about a variable that is nowhere in the claim.</summary>
    public bool HasLetter(string name) => letters.ContainsKey(name);

    /// <summary>An entity as it is written next to a claim: with the letters of the claim, as the user's x can be another variable than the x there.</summary>
    public string TextOf(Entity e) => Meaning == "" || IsTooLong(e) ? Text(e) : $"{e.Replace(part => part is Variable v and not Constant ? MathS.Var($"{LetterOf(v.Name)}") : part)}";

    /// <summary>An entity as the user wrote it, for a text without a claim. If it is long, this is only what it is: an entity can have equal parts that are one object, and then its text can be longer than all memory.</summary>
    internal static string Text(Entity e) => IsTooLong(e) ? $"an expression of the kind {e.GetType().Name} with more than {MostPartsInText} parts" : $"{e}";

    /// <summary>The entity with a value in the place of a variable. Null if it is so long that it would take too much time.</summary>
    internal static Entity? With(Entity e, string name, Entity value) => IsTooLong(e, MostParts) ? null : e.Replace(part => part is Variable v and not Constant && v.Name == name ? value : part);

    private static bool IsTooLong(Entity e, int most = MostPartsInText)
    {
        var (count, next) = (0, new Stack<Entity>([e]));
        for (; next.TryPop(out var part) && count <= most; count++)
            foreach (var inside in part.DirectChildren) next.Push(inside);
        return count > most;
    }

    /// <summary>The entity as a term. Null if there is none, and then for all that follow too.</summary>
    public Term? Of(Entity e)
    {
        if (WhyNot is not null) return null;
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack()) return No(TooDeep);
        if (known.TryGetValue(e, out var before)) return before;
        return known[e] = New(e);
    }

    private Term? No(string why)
    {
        WhyNot ??= why;
        return null;
    }

    private Term? New(Entity e) => e switch
    {
        Rational { ERational: var q } => q is { IsFinite: true } r
            ? FractionOf(r) : No($"{Text(e)} is not a finite real number"),
        Real { IsFinite: true } => No($"{Text(e)} is a rounded number"),
        Number => No($"{Text(e)} is not a real number that can be written exactly"),
        Constant { Name: "pi" } => Term.Pi,
        Constant { Name: "e" } => Exp(1),
        Constant => No($"{Text(e)} has no counterpart in the kernel"),
        Variable v => HasLetter(v.Name) ? Term.Letter(LetterOf(v.Name)) : No($"{v.Name} is not a variable of the claim"),
        Sumf(var a, var b) => Map(a, b, Add),
        Minusf(var a, var b) => Map(a, b, (s, t) => Add(s, Times(-1, t))),
        Mulf(var a, var b) => Map(a, b, Times),
        Divf(var a, var b) => Map(a, b, Over),
        Powf(var a, var b) => Power(a, b),
        Logf(Constant { Name: "e" }, var a) => Map(a, Ln),
        Logf(var b, var a) => Map(a, b, (s, t) => Over(Ln(s), Ln(t))),
        Sinf(var a) => Map(a, Sin),
        Cosf(var a) => Map(a, Cos),
        Tanf(var a) => Map(a, t => Over(Sin(t), Cos(t))),
        Cotanf(var a) => Map(a, t => Over(Cos(t), Sin(t))),
        Secantf(var a) => Map(a, t => Over(1, Cos(t))),
        Cosecantf(var a) => Map(a, t => Over(1, Sin(t))),
        Arcsinf(var a) => Map(a, Arcsin),
        Arccosf(var a) => Map(a, Arccos),
        Arctanf(var a) => Map(a, Arctan),
        // From -pi/2 to pi/2, as the engine has it: arccot(-1) is -pi/4, and not 3/4 pi.
        Arccotanf(var a) => Map(a, t => Arctan(Over(1, t))),
        Arcsecantf(var a) => Map(a, t => Arccos(Over(1, t))),
        Arccosecantf(var a) => Map(a, t => Arcsin(Over(1, t))),
        Absf(var a) => Map(a, Abs),
        Signumf(var a) => Map(a, t => Over(t, Abs(t))),
        _ => No($"{e.GetType().Name} has no counterpart in the kernel")
    };

    // Not by way of a text, as some languages write a number below 0 with other signs.
    internal static Fraction FractionOf(PeterO.Numbers.ERational q) => new(new(q.Numerator.ToBytes(littleEndian: true)), new(q.Denominator.ToBytes(littleEndian: true)));

    private Term? Map(Entity a, Func<Term, Term?> f) => Of(a) is { } s ? f(s) : null;
    private Term? Map(Entity a, Entity b, Func<Term, Term, Term?> f) => Of(a) is { } s && Of(b) is { } t ? f(s, t) : null;

    /// <summary>What a^q is for a fraction q. <see cref="RealValues"/> asks this too.</summary>
    internal static PowerKind KindOf(Fraction q)
        => q.Denominator.IsOne ? PowerKind.Whole : q.Denominator == 2 && BigInteger.Abs(q.Numerator) <= HighestPower ? PowerKind.OfRoot : PowerKind.ByLogarithm;

    /// <summary>The exponent as a fraction, if it is one that is written out. <see cref="RealValues"/> asks this too.</summary>
    internal Fraction? Exponent(Entity b) => Of(b) is Term.Constant { Value: var q } ? q : null;

    private Term? Power(Entity a, Entity b)
    {
        if (a is Constant { Name: "e" }) return Map(b, Exp);
        if (Exponent(b) is not { } q) return Map(a, b, (s, t) => Exp(Times(t, Ln(s))));
        return KindOf(q) switch
        {
            // A fraction to a power is worked out: 2^1000 is one number.
            PowerKind.Whole => Map(a, s => BigInteger.Abs(q.Numerator) <= (s is Term.Constant(var value) ? LongestNumber / LengthOf(value) : HighestPower) ? WholePower(s, (int)q.Numerator) : No($"a power is above {HighestPower}")),
            PowerKind.OfRoot => Map(a, s => WholePower(Root(s), (int)q.Numerator)),
            _ => Map(a, s => Exp(Times(q, Ln(s))))
        };
    }

    // a^0 is a/a, so that it has no value where a has none or is 0. And (e^a)^n = e^(n a).
    private Term? WholePower(Term? s, int n)
        => s is null ? null
         : n == 0 ? Over(s, s)
         : s is Term.Exponential(var a) ? Exp(Times(n, a))
         : n < 0 ? Over(1, WholePower(s, -n))
         : Enumerable.Repeat<Term?>(s, n).Aggregate(Times);

    // Fractions are worked out at once.
    private Term? Add(Term? a, Term? b) => a is Term.Constant(var p) && b is Term.Constant(var q) ? p + q : Join(a, b, (s, t) => s + t);
    private Term? Times(Term? a, Term? b) => a is Term.Constant(var p) && b is Term.Constant(var q) ? p * q : Join(a, b, (s, t) => s * t);
    private Term? Over(Term? a, Term? b) => a is Term.Constant(var p) && b is Term.Constant { Value: { IsZero: false } q } ? p / q : Join(a, b, (s, t) => s / t);
    private Term? Root(Term? a) => One(a, Term.Sqrt);
    private Term? Exp(Term? a) => One(a, Term.Exp);
    private Term? Ln(Term? a) => One(a, Term.Ln);
    private Term? Sin(Term? a) => One(a, Term.Sin);
    private Term? Cos(Term? a) => One(a, Term.Cos);
    private Term? Arctan(Term? a) => One(a, Term.Arctan);
    // |a| is the root of a^2, that is at least 0.
    private Term? Abs(Term? a) => Root(Times(a, a));
    // As in AngouriMath.Kernel.Json. For t = arcsin a, from -pi/2 to pi/2, the root is cos t, and sin t/(1 + cos t) = tan(t/2).
    private Term? Arcsin(Term? a) => Times(2, Arctan(Over(a, Add(1, Root(Add(1, Times(-1, Times(a, a))))))));
    // As cos t = sin(pi/2 - t).
    private Term? Arccos(Term? a) => Add(Over(Term.Pi, 2), Times(-1, Arcsin(a)));

    private Term? One(Term? a, Func<Term, Term> f) => a is null ? null : One(f(a), a);
    private Term? Join(Term? a, Term? b, Func<Term, Term, Term> f) => a is null || b is null ? null : One(f(a, b), a, b);

    // The work of the kernel grows with the depth, the parts and the functions, and it has no clock. These are the limits of AngouriMath.Kernel.Json.
    private Term? One(Term term, params Term[] parts)
    {
        if (once.TryGetValue(term, out var same)) return same.Term;
        var inside = parts.Select(part => once.TryGetValue(part, out var found) ? (found.Depth, found.Parts) : (Depth: 1, Parts: part is Term.Constant(var value) ? 1 + LengthOf(value) / 64 : 1)).ToList();
        var (depth, count) = (1 + inside.Max(part => part.Depth), 1 + inside.Sum(part => part.Parts));
        if (depth > Deepest) return No(TooDeep);
        if (count > MostParts) return No($"it has more than {MostParts} parts");
        once[term] = (term, depth, count);
        if (term is not (Term.Sum or Term.Product or Term.Quotient)) functions++;
        return functions > MostFunctions ? No($"it has more than {MostFunctions} different functions and roots") : term;
    }

    internal static long LengthOf(Fraction value) => Math.Max(value.Numerator.GetBitLength(), value.Denominator.GetBitLength());
}

/// <summary>The three ways in which a^q becomes a term.</summary>
internal enum PowerKind
{
    /// <summary>a a a, for a whole number q.</summary>
    Whole,
    /// <summary>The square root of a, to a whole power.</summary>
    OfRoot,
    /// <summary>e^(q ln a), which has a value for a above 0 only.</summary>
    ByLogarithm
}
