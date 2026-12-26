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

namespace AngouriMath.Checking;

/// <summary>The value of an answer that has an infinity, a division by 0, a condition or the size of 0 in it. The engine is not asked for it, and signs are those that the kernel shows.</summary>
/// <remarks>
/// A part that has a term with an enclosure stays as it is. For the others there are these rules. a is a real number, n a whole one above 0, and oo is infinity:
/// - a + oo = oo, oo + oo = oo, and oo - oo has no value. a * oo and oo/a are oo or -oo by the sign of a, for a that is not 0. a/oo = 0.
/// - a/0, oo/0, oo/oo and 0^(-c) have no value, 0^c = oo^(-c) = 0, and oo^c = oo, for a real number c above 0. The kernel has no term for 0^(4/3).
/// - ln(0) = -oo, ln(oo) = oo, and log(b, a) = ln(a)/ln(b). a^oo is oo for a above 1, and 0 for a from 0 to 1. a^(-oo) is the other one. (-oo)^n is oo or -oo by the sign of (-1)^n, and (-oo)^(-n) = 0.
/// - arctan(oo) = pi/2, |oo| = oo, sgn(oo) = 1, and for -oo in the same way. Ei(0) = Ci(0) = li(1) = -oo.
/// - |a| is a, 0 or -a, and sgn(a) is 1, 0 or -1.
/// - "a provided c" is a if c holds, and has no value if it does not. If that is not shown, it is a, and c is one of the <see cref="Conditions"/>.
/// What is made of a part without a value by one of these has none. And where there is no rule, such as for 0 * oo, cos(oo) or a limit, nothing is worked out: that part stays as it is, and the kernel cannot read it.
/// </remarks>
/// <param name="x">The name of the variable of the claim.</param>
internal sealed class AnswerValue(string x)
{
    // One object can be in many places.
    private readonly Dictionary<Entity, Entity> known = new(ReferenceEqualityComparer.Instance);
    private static readonly Entity None = Real.NaN, Infinity = Real.PositiveInfinity, MinusInfinity = Real.NegativeInfinity;

    /// <summary>What is not shown to hold. If one of them does not, the answer has no value.</summary>
    public List<Entity> Conditions { get; } = [];

    /// <summary>A condition that is shown not to hold, or null if there is none. With it, the answer has no value.</summary>
    public Entity? False { get; private set; }

    /// <summary>Whether there was no rule for something with an infinity, such as 0 * oo.</summary>
    public bool IsStuck { get; private set; }

    public Entity Of(Entity e) => known.TryGetValue(e, out var value) ? value : known[e] = IsRead(e) ? e : New(e);

    private Entity New(Entity e)
    {
        if (e is Providedf(var bare, var condition))
        {
            var holds = Holds(condition);
            if (holds is null) Conditions.Add(condition);
            if (holds is false) False ??= condition;
            return holds is false ? None : Of(bare);
        }
        return e switch
        {
            Sumf(var a, var b) => Two(a, b, Sum),
            Minusf(var a, var b) => Two(a, b, (p, q) => Infinite(q) != 0 ? Sum(p, WithSign(-Infinite(q))) : q == Integer.Zero || Infinite(p) != 0 && IsFinite(q) ? p : p - q),
            Mulf(var a, var b) => Two(a, b, Product),
            Divf(var a, var b) => Two(a, b, Quotient),
            Powf(var a, var b) => Two(a, b, Power),
            Logf(var b, var a) => Two(a, b, (p, q) => LnOfEnd(p) is { } ln ? Quotient(ln, MathS.Ln(q)) : MathS.Log(q, p)),
            Absf(var a) => One(a, p => Sign(p) switch { 1 => p, 0 => 0, -1 => Infinite(p) == 0 ? -1 * p : Infinity, _ => MathS.Abs(p) }),
            Signumf(var a) => One(a, p => Sign(p) ?? MathS.Signum(p)),
            Arctanf(var a) => One(a, p => Infinite(p) switch { 1 => MathS.pi / 2, -1 => -MathS.pi / 2, _ => MathS.Arctan(p) }),
            Eif(var a) => One(a, p => Sign(p) == 0 ? MinusInfinity : e),
            Cif(var a) => One(a, p => Sign(p) == 0 ? MinusInfinity : e),
            Lif(var a) => One(a, p => Sign(p - 1) == 0 ? MinusInfinity : e),
            // Only what has no value is worked out. An infinity or a condition in it is seen.
            Function and IUnaryNode { NodeChild: var a } => One(a, _ => e),
            _ => e
        };
    }

    private Entity One(Entity a, Func<Entity, Entity> f) => Of(a) is var p && p == None ? None : Seen(f(p), p);
    private Entity Seen(Entity value, Entity of)
    {
        IsStuck |= Infinite(of) != 0 && !IsRead(value);
        return value;
    }

    private Entity Two(Entity a, Entity b, Func<Entity, Entity, Entity> f) => One(a, p => One(b, q => f(p, q)));

    private Entity Sum(Entity a, Entity b) => (Infinite(a), Infinite(b)) switch
    {
        (0, 0) => b == Integer.Zero ? a : a == Integer.Zero ? b : a + b,
        (0, _) => IsFinite(a) ? b : a + b,
        (_, 0) => IsFinite(b) ? a : a + b,
        var (s, t) => s == t ? a : None
    };

    private Entity Product(Entity a, Entity b)
        => (Infinite(a) != 0 || Infinite(b) != 0) && Sign(a) * Sign(b) is { } sign and not 0 ? WithSign(sign)
         : a == Integer.Zero && IsFinite(b) || b == Integer.Zero && IsFinite(a) ? 0 : a * b;

    private Entity Quotient(Entity a, Entity b)
        => Infinite(b) != 0 ? Infinite(a) != 0 ? None : IsFinite(a) ? 0 : a / b
         : Sign(b) is not { } sign ? a / b
         : sign == 0 ? None
         : Infinite(a) != 0 ? WithSign(Infinite(a) * sign) : a / b;

    private Entity Power(Entity a, Entity b)
    {
        // ln(a) has a value for a above 0 only, and its sign says whether a is above 1.
        if (Infinite(b) != 0) return Sign(MathS.Ln(a)) is { } sign and not 0 ? sign == Infinite(b) ? Infinity : 0 : MathS.Pow(a, b);
        if (Infinite(a) == 0 && Sign(a) != 0 || Sign(b) is not { } signOfB || signOfB == 0) return MathS.Pow(a, b);
        // 6/3 is a quotient when it is written, and its term is the number.
        if (Infinite(a) == -1) return new Translation(x, b).Exponent(b) is not { Denominator.IsOne: true } n ? MathS.Pow(a, b) : signOfB < 0 ? 0 : n.Numerator.IsEven ? Infinity : MinusInfinity;
        return signOfB > 0 ? a : Infinite(a) == 1 ? 0 : None;
    }

    private Entity? LnOfEnd(Entity a) => Infinite(a) == 1 ? Infinity : Infinite(a) == 0 && Sign(a) == 0 ? MinusInfinity : null;

    private static Entity WithSign(int sign) => sign > 0 ? Infinity : MinusInfinity;

    /// <summary>1 for infinity, -1 for -infinity, and 0 for all others.</summary>
    private static int Infinite(Entity e) => e is Real { IsFinite: false, IsNaN: false } number ? number.IsNegative ? -1 : 1 : 0;

    private bool IsFinite(Entity e) => e is not Real { IsFinite: false } && IsRead(e);

    /// <summary>1, 0 or -1, or null if none is shown.</summary>
    private int? Sign(Entity e) => e switch
    {
        Real { IsNaN: true } => null,
        Real number => number.IsNegative ? -1 : number.IsPositive ? 1 : 0,
        _ => new Translation(x, e).Of(e) is not { } term ? null : Decide.SignOf(term) switch { Kernel.Sign.Positive => 1, Kernel.Sign.Zero => 0, Kernel.Sign.Negative => -1, _ => null }
    };

    // A real number, or infinite, or without a value: NaN.
    private bool IsRead(Entity e) => e is Real || new Translation(x, e).Of(e) is { } term && Enclosure.Of(term, 256) is not null;

    /// <summary>Whether a condition about numbers holds, or null if it is not shown.</summary>
    private bool? Holds(Entity condition) => condition switch
    {
        Entity.Boolean(var value) => value,
        Notf(var a) => !Holds(a),
        // If one side has no value, the engine has none for some of these. So both have to be known.
        Andf(var a, var b) => Holds(a) is { } p && Holds(b) is { } q ? p && q : null,
        Orf(var a, var b) => Holds(a) is { } p && Holds(b) is { } q ? p || q : null,
        Equalsf(var a, var b) => Compare(a, b, sign => sign == 0),
        Greaterf(var a, var b) => Compare(a, b, sign => sign > 0),
        GreaterOrEqualf(var a, var b) => Compare(a, b, sign => sign >= 0),
        Lessf(var a, var b) => Compare(a, b, sign => sign < 0),
        LessOrEqualf(var a, var b) => Compare(a, b, sign => sign <= 0),
        _ => null
    };

    private bool? Compare(Entity a, Entity b, Func<int, bool> holds) => IsFinite(a) && IsFinite(b) && Sign(a - b) is { } sign ? holds(sign) : null;
}
