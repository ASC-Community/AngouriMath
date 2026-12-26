//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Numerics;
using AngouriMath.Kernel;
using static AngouriMath.Checking.Sort;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Number;
using Rational = AngouriMath.Entity.Number.Rational;

namespace AngouriMath.Checking;

/// <summary>What the engine can give for an entity, for one choice of numbers for the letters. No value at all is always possible too, and is not said.</summary>
[Flags]
internal enum Sort
{
    /// <summary>Nothing but no value.</summary>
    None = 0,
    /// <summary>A real number below 0, and the term has it too. This and the next two are the same as in <see cref="Signs"/>.</summary>
    Negative = 1,
    /// <summary>0, and the term has it too.</summary>
    Zero = 2,
    /// <summary>A real number above 0, and the term has it too.</summary>
    Positive = 4,
    /// <summary>A complex number that is not real. No term has such a value.</summary>
    NotReal = 8,
    /// <summary>Infinite, such as ln(0), or with an infinite part. No term has such a value.</summary>
    Infinite = 16,
    /// <summary>A real number, where the term has no value. These three are the first three, times 32.</summary>
    NegativeOnlyEngine = 32, ZeroOnlyEngine = 64, PositiveOnlyEngine = 128,

    /// <summary>A real number that the term has too.</summary>
    InBoth = Negative | Zero | Positive,
    /// <summary>A real number that the term does not have.</summary>
    OnlyEngine = NegativeOnlyEngine | ZeroOnlyEngine | PositiveOnlyEngine
}

/// <summary>Finds where the engine has a real value for an entity and the kernel has none for its term.</summary>
/// <remarks>
/// The kernel works with real numbers only. The engine also goes through complex numbers and infinities: for x = -2 it gives -2 for e^ln(x), and for x = 0 it
/// gives 0 for 1/ln(x). And for some functions it has a value where the term has none, such as 0 for sgn(0).
/// So the line is cut into x &lt; 0, x = 0 and x > 0, and so on for each letter. For each part this goes through the entity, from the inside out,
/// and keeps all sorts of values that are possible there. It may keep too many, and then too much is called left out. It must not keep too few.
/// Each case below is about numbers a and b of one sort each.
/// If conditions are given, it is about the numbers for which they hold. Then a part such as 4 - a^2 can have a sign that does not follow from those of its letters.
/// </remarks>
internal sealed class RealValues(Translation translation, IReadOnlyDictionary<string, Sort> region, Given? given = null)
{
    private const Sort Any = InBoth | NotReal;
    /// <summary>What an infinite part gives, unless it is sure to give an infinity. The engine has 0 for ln(0) times 0, and 1 for a tanh of an infinity that is written with powers of e.</summary>
    private const Sort Anything = Any | Infinite;

    private readonly Dictionary<Entity, Sort> known = new(ReferenceEqualityComparer.Instance);

    /// <summary>The parts where the engine can have a real value that the term does not have, each with what the reason is.</summary>
    public List<string> Reasons { get; } = [];

    // The inner parts come first. So New finds each part it asks for in the table, and deep nesting does not use up the stack.
    public Sort Of(Entity e)
    {
        if (known.TryGetValue(e, out var sorts)) return sorts;
        var next = new Stack<Entity>([e]);
        while (next.TryPeek(out var part))
        {
            var before = next.Count;
            foreach (var inside in part.DirectChildren) if (!known.ContainsKey(inside)) next.Push(inside);
            if (next.Count == before) known[next.Pop()] = given?.SignsOf(part, translation) is { } signs ? New(part) & (signs | ~InBoth) : New(part);
        }
        return known[e];
    }

    private Sort New(Entity e) => e switch
    {
        Number n => n is Real { IsFinite: true } r ? r.IsNegative ? Negative : r.IsZero ? Zero : Positive : throw NotTranslated(e),
        Constant => Positive,
        Variable v => region[v.Name],
        Sumf(var a, var b) => Each(e, a, b, Sum),
        Minusf(var a, var b) => Each(e, a, b, (p, q) => Sum(p, Minus(q))),
        Mulf(var a, var b) => Each(e, a, b, Product),
        Divf(var a, var b) => Each(e, a, b, Quotient),
        Powf(Constant { Name: "e" }, var b) => Each(e, b, ExpOf),
        Powf(var a, var b) when translation.Exponent(b) is { } q => Translation.KindOf(q) switch
        {
            PowerKind.Whole => Each(e, a, p => WholePower(p, q.Numerator), ofInfinity: q.Sign > 0 ? Infinite : Anything),
            PowerKind.OfRoot => Each(e, a, p => PowerOfRoot(p, q.Numerator)),
            _ => Each(e, a, p => OtherPower(p, q), p => p != Positive, "is 0 or a real root")
        },
        Powf(var a, var b) => Each(e, a, b, Power, (p, _) => p != Positive, "can have a value for a base that is not above 0"),
        Logf(Constant { Name: "e" }, var a) => Each(e, a, LnOf, ofInfinity: Infinite),
        // ln(a)/ln(b). The engine has log(-2, -2) = 1, from two logarithms that are not real.
        Logf(var b, var a) => Each(e, a, b, (p, q) => All(LnOf(p), LnOf(q), Quotient), (p, q) => p != Positive || q != Positive, "can have a value for a number or a base that is not above 0"),
        Sinf(var a) => Each(e, a, p => p == Zero ? Zero : Wave(p)),
        Cosf(var a) => Each(e, a, p => p == Zero ? Positive : Wave(p)),
        Tanf(var a) => Each(e, a, p => p == Zero ? Zero : Wave(p)),
        Cotanf(var a) => Each(e, a, p => p == Zero ? None : Wave(p)),
        Secantf(var a) => Each(e, a, p => p == Zero ? Positive : p == NotReal ? Any : Negative | Positive),
        Cosecantf(var a) => Each(e, a, p => p == Zero ? None : p == NotReal ? Any : Negative | Positive),
        Arcsinf(var a) => Each(e, a, ArcsinOf),
        Arccosf(var a) => Each(e, a, ArccosOf),
        // arctan(i) is infinite.
        Arctanf(var a) => Each(e, a, p => p == NotReal ? NotReal | Infinite : p),
        Arccotanf(var a) => Each(e, a, p => p == NotReal ? NotReal | Infinite : p == Zero ? Positive : p, p => p == Zero, "is pi/2 for 0"),
        Arcsecantf(var a) => Each(e, a, p => All(Quotient(Positive, p), ArccosOf)),
        Arccosecantf(var a) => Each(e, a, p => All(Quotient(Positive, p), ArcsinOf)),
        Absf(var a) => Each(e, a, p => p == Zero ? Zero : Positive, ofInfinity: Infinite),
        Signumf(var a) => Each(e, a, p => p, p => p == Zero, "is 0 for 0"),
        _ => throw NotTranslated(e)
    };

    private static InvalidOperationException NotTranslated(Entity e) => new($"This has no term: {Translation.Text(e)}.");

    private static Sort Minus(Sort a) => a == Negative ? Positive : a == Positive ? Negative : a;

    internal static Sort Sum(Sort a, Sort b) => (a, b) switch
    {
        (Infinite, Infinite) => Anything,
        (Infinite, _) or (_, Infinite) => Infinite,
        (NotReal, NotReal) => Any,
        (NotReal, _) or (_, NotReal) => NotReal,
        (Zero, _) => b,
        (_, Zero) => a,
        _ => a == b ? a : InBoth
    };

    internal static Sort Product(Sort a, Sort b) => (a, b) switch
    {
        (Infinite, Zero) or (Zero, Infinite) => Anything,
        (Infinite, _) or (_, Infinite) => Infinite,
        (Zero, _) or (_, Zero) => Zero,
        (NotReal, NotReal) => Any,
        (NotReal, _) or (_, NotReal) => NotReal,
        _ => a == b ? Positive : Negative
    };

    // Nothing has a value if it is divided by 0, not even an infinity.
    private static Sort Quotient(Sort a, Sort b) => b == Zero ? None : b == Infinite ? Anything : Product(a, b);

    private static Sort ExpOf(Sort a) => a == NotReal ? Any : Positive;

    // For a below 0 it is ln|a| + pi i.
    private static Sort LnOf(Sort a) => a == Positive ? InBoth : a == Negative ? NotReal : a == Zero ? Infinite : a;

    private static Sort WholePower(Sort a, BigInteger n) => a switch
    {
        // a^0 = 1
        Zero => n.Sign > 0 ? Zero : None,
        _ when n.IsZero => Positive,
        NotReal => BigInteger.Abs(n).IsOne ? NotReal : Any,
        _ => n.IsEven ? Positive : a
    };

    // n is odd. For a below 0 the root is |a|^(1/2) i, and i^n is i or -i.
    private static Sort PowerOfRoot(Sort a, BigInteger n) => a switch
    {
        Zero => n.Sign > 0 ? Zero : None,
        NotReal => BigInteger.Abs(n).IsOne ? NotReal : Any,
        _ => a == Positive ? Positive : NotReal
    };

    // For a below 0 the engine takes the real root for a denominator of 3, 5, 7 and 9. This says so for each odd one, in case that changes.
    private static Sort OtherPower(Sort a, Kernel.Rational q) => a switch
    {
        Zero => q.Sign > 0 ? Zero : None,
        NotReal => Any,
        _ => a == Positive ? Positive : q.Denominator.IsEven ? NotReal : Any
    };

    private static Sort Power(Sort a, Sort b) => b is NotReal or Infinite || a is not (Positive or Zero) ? Anything : a == Zero ? Zero : Positive;

    private static Sort Wave(Sort a) => a == NotReal ? Any : InBoth;

    // Beyond -1 and 1 it is not real.
    private static Sort ArcsinOf(Sort a) => a is Zero or NotReal ? a : a | NotReal;
    private static Sort ArccosOf(Sort a) => a == Zero ? Positive : a == NotReal ? NotReal : a == Negative ? Positive | NotReal : Zero | Positive | NotReal;

    /// <summary>All that f gives, for each sort that a can be.</summary>
    private static Sort All(Sort a, Func<Sort, Sort> f)
    {
        var all = None;
        for (var one = Negative; one <= Infinite; one = (Sort)((int)one * 2))
            if (a.HasFlag(one)) all |= f(one);
        return all;
    }

    internal static Sort All(Sort a, Sort b, Func<Sort, Sort, Sort> f) => All(a, p => All(b, q => f(p, q)));

    private Sort Each(Entity e, Entity a, Func<Sort, Sort> f, Func<Sort, bool>? hasNoTerm = null, string why = "", Sort ofInfinity = Anything)
        => Each(e, a, Integer.Zero, (p, _) => p == Infinite ? ofInfinity : f(p), hasNoTerm is null ? null : (p, _) => hasNoTerm(p), why);

    // The term has a value if those of a and b have one, and if this function of them has one.
    private Sort Each(Entity e, Entity a, Entity b, Func<Sort, Sort, Sort> f, Func<Sort, Sort, bool>? hasNoTerm = null, string why = "")
    {
        var (of, and, all) = (Of(a), Of(b), None);
        foreach (var (p, pHasTerm) in Ones(of))
            foreach (var (q, qHasTerm) in Ones(and))
            {
                var value = f(p, q);
                var isLost = hasNoTerm?.Invoke(p, q) ?? false;
                all |= pHasTerm && qHasTerm && !isLost ? value : value & (NotReal | Infinite) | (Sort)((int)(value & InBoth) * 32);
                // Only where it begins.
                if ((value & InBoth) != None)
                    if (pHasTerm && qHasTerm && isLost) Say($"{translation.TextOf(e)} {why}");
                    else if (p is NotReal or Infinite || q is NotReal or Infinite) Say($"{translation.TextOf(e)} can be a real number though a part of it is {(p == Infinite || q == Infinite ? "infinite" : "not real")}");
            }
        return all;

        void Say(string reason) { if (!Reasons.Contains(reason)) Reasons.Add(reason); }

        static IEnumerable<(Sort, bool)> Ones(Sort sorts)
        {
            for (var one = Negative; one <= PositiveOnlyEngine; one = (Sort)((int)one * 2))
                if (sorts.HasFlag(one)) yield return one >= NegativeOnlyEngine ? ((Sort)((int)one / 32), false) : (one, one <= Positive);
        }
    }
}
