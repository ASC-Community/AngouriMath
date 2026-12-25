//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Numerics;

namespace AngouriMath.Kernel.Json;

/// <summary>Polynomials in x.</summary>
internal sealed class PolynomialArithmetic : IArithmetic<Polynomial>
{
    private const int HighestDegree = 100;

    public Polynomial Number(Rational value) => new(value);
    public Polynomial Name(string name, Polynomial? argument) => name == "x" && argument is null ? new(0, 1) : throw new NotReadException($"'{name}' is not known here: a polynomial has the unknown x and fractions");
    public Polynomial Add(Polynomial a, Polynomial b) => a + b;
    public Polynomial Multiply(Polynomial a, Polynomial b)
        => !a.IsZero && !b.IsZero && a.Degree + b.Degree > HighestDegree ? throw new NotReadException($"the degree is above {HighestDegree}") : a * b;
    public Polynomial Divide(Polynomial a, Polynomial b)
        => b.IsZero ? throw new NotReadException("a division by 0")
         : b.Degree > 0 ? throw new NotReadException("a division by something with x is not a polynomial")
         : a * new Polynomial(1 / b.At(0));
    // x^0 is the polynomial 1.
    public Polynomial? SpecialPower(Polynomial value, int power) => power > 0 ? null : value.IsZero ? throw new NotReadException("0^0 has no value") : Number(1);
    public long Size(Polynomial value) => value.Coefficients.Select(Length.Of).DefaultIfEmpty().Max();
}

/// <summary>The number Fraction + Factor * sqrt(Radicand), where Radicand is 0 or not the square of a fraction.</summary>
/// <remarks>A <see cref="QuadraticNumber"/> can only be compared. While a text is read, numbers have to be added and multiplied, and that is done here.</remarks>
internal sealed record Surd(Rational Fraction, Rational Factor, Rational Radicand)
{
    public QuadraticNumber Number => Factor.Sign < 0 ? QuadraticNumber.Minus(Fraction, Factor * Factor * Radicand) : QuadraticNumber.Plus(Fraction, Factor * Factor * Radicand);
}

/// <summary>Numbers with one square root.</summary>
internal sealed class SurdArithmetic : IArithmetic<Surd>
{
    public Surd Number(Rational value) => new(value, 0, 0);

    public Surd Name(string name, Surd? argument) => (name, argument) switch
    {
        ("i", null) => new(0, 1, -1),
        ("sqrt", { Factor.IsZero: true } a) => a.Fraction.ExactSquareRoot() is { } root ? Number(root) : new(0, 1, a.Fraction),
        ("sqrt", not null) => throw new NotReadException("a square root inside a square root cannot be stated yet: give the root as an interval"),
        _ => throw new NotReadException($"'{name}' is not known here: a root is written with fractions, sqrt and i, or as an interval (a, b)")
    };

    public Surd Add(Surd a, Surd b)
    {
        (a, b) = SameRadicand(a, b);
        return Of(a.Fraction + b.Fraction, a.Factor + b.Factor, a.Radicand);
    }

    public Surd Multiply(Surd a, Surd b)
    {
        // sqrt(q) sqrt(r) = sqrt(q r), with a minus sign if both are below 0: i sqrt(2) times i sqrt(3) is -sqrt(6).
        if (a.Fraction.IsZero && b.Fraction.IsZero && !a.Factor.IsZero && !b.Factor.IsZero)
            return Multiply(Number(a.Factor * b.Factor * (a.Radicand.Sign < 0 && b.Radicand.Sign < 0 ? -1 : 1)), Name("sqrt", Number(a.Radicand * b.Radicand)));
        // sqrt(r) sqrt(r) = r, also for r below 0.
        (a, b) = SameRadicand(a, b);
        return Of(a.Fraction * b.Fraction + a.Factor * b.Factor * a.Radicand, a.Fraction * b.Factor + a.Factor * b.Fraction, a.Radicand);
    }

    // 1/(c + k s) = (c - k s)/(c^2 - k^2 r) with s = sqrt(r). The bottom is 0 only for the number 0, as s is not a fraction.
    public Surd Divide(Surd a, Surd b)
    {
        var bottom = b.Fraction * b.Fraction - b.Factor * b.Factor * b.Radicand;
        return bottom.IsZero ? throw new NotReadException("a division by 0") : Multiply(a, Of(b.Fraction / bottom, -b.Factor / bottom, b.Radicand));
    }

    public Surd? SpecialPower(Surd value, int power) => power > 0 ? null : value.Number == 0 ? throw new NotReadException("0^0 has no value") : Number(1);

    public long Size(Surd value) => new[] { value.Fraction, value.Factor, value.Radicand }.Max(Length.Of);

    private static Surd Of(Rational fraction, Rational factor, Rational radicand) => factor.IsZero ? new(fraction, 0, 0) : new(fraction, factor, radicand);

    /// <summary>The same two numbers with one radicand: sqrt(8) is 2 sqrt(2), as 8/2 is the square of 2.</summary>
    private static (Surd, Surd) SameRadicand(Surd a, Surd b)
    {
        if (a.Factor.IsZero) return (a with { Radicand = b.Radicand }, b);
        if (b.Factor.IsZero) return (a, b with { Radicand = a.Radicand });
        // sqrt(q r) = sqrt(q) sqrt(r) for q above 0. As q is a square here, it is.
        return (b.Radicand / a.Radicand).ExactSquareRoot() is { } scale
            ? (a, new(b.Fraction, b.Factor * scale, a.Radicand))
            : throw new NotReadException("two different square roots in one number cannot be stated yet: give the root as an interval");
    }
}

/// <summary>A real number, how many parts its text has, and how deeply they are nested.</summary>
internal sealed record CountedTerm(Term Term, long Parts, int Depth);

/// <summary>Real numbers with roots, e^x, ln, the functions of angles and those of e^x and e^(-x), and the inverses of sin, cos, tan and of those of e^x and e^(-x).</summary>
/// <remarks>Equal parts become one object, as the kernel works out each object once. In claims about every real x there is also x, and the letters that the claim names.</remarks>
internal sealed class TermArithmetic(bool withX = false, string letters = "") : IArithmetic<CountedTerm>
{
    private const int DeepestTerm = 200;
    private readonly Dictionary<Term, Term> seen = [];

    /// <summary>The letters that a condition such as c = 0 gives a value, which is read in their place. Null for a letter that cannot be used now.</summary>
    public Dictionary<string, CountedTerm?> Given { get; } = [];

    private Term Once(Term term) => seen.TryGetValue(term, out var same) ? same : seen[term] = term;

    /// <summary>Whether some a^b was read as e^(b ln a) where a is not known to be above 0. The claim says so, as it says nothing about x where a is below 0.</summary>
    public bool HasPowerForAbove0Only { get; private set; }

    /// <summary>A name such as "asin" that was read, if a is a letter of the claim. The claim says that it is arcsin, as a*sin could be meant.</summary>
    public string? InverseNextToA { get; private set; }

    /// <summary>The number of different functions and roots that were read.</summary>
    public int Functions => seen.Keys.Count(term => term is not (Term.Constant or Term.Sum or Term.Product or Term.Quotient));

    public CountedTerm Number(Rational value) => new(value, 1 + Length.Of(value) / 64, 1);

    public CountedTerm Name(string name, CountedTerm? argument) => (name, argument) switch
    {
        (_, null) when Given.TryGetValue(name, out var value) => value ?? throw new NotReadException($"'{name}' cannot be in the value that a condition gives a letter, as {(name == "x" ? "the derivative is by x" : "it is given a value itself")}"),
        ("x", null) when withX => new(Term.X, 1, 1),
        (var one, _) when one.Length == 1 && letters.Contains(one) => argument is null ? new(Term.Letter(one[0]), 1, 1) : throw new NotReadException($"a multiplication sign is missing after {one}"),
        // |a| is the root of a^2, that is at least 0.
        ("abs", { } a) => Name("sqrt", Multiply(a, a)),
        ("pi", null) => new(Term.Pi, 1, 1),
        ("e", null) => new(Once(Term.Exp(1)), 1, 2),
        ("sqrt", { } a) => Of(Term.Sqrt(a.Term), a),
        ("exp", { } a) => Of(Term.Exp(a.Term), a),
        ("ln", { } a) => Of(Term.Ln(a.Term), a),
        ("sin", { } a) => Of(Term.Sin(a.Term), a),
        ("cos", { } a) => Of(Term.Cos(a.Term), a),
        ("tan", { } a) => Of(Once(Term.Sin(a.Term)) / Once(Term.Cos(a.Term)), a, a),
        ("cot", { } a) => Divide(Name("cos", a), Name("sin", a)),
        ("sec", { } a) => Divide(Number(1), Name("cos", a)),
        ("csc", { } a) => Divide(Number(1), Name("sin", a)),
        ("sinh", { } a) => Divide(ExpMinus(a), Number(2)),
        ("cosh", { } a) => Divide(ExpPlus(a), Number(2)),
        ("tanh", { } a) => Divide(ExpMinus(a), ExpPlus(a)),
        ("coth", { } a) => Divide(ExpPlus(a), ExpMinus(a)),
        ("sech", { } a) => Divide(Number(2), ExpPlus(a)),
        ("csch", { } a) => Divide(Number(2), ExpMinus(a)),
        ("arctan", { } a) => Of(Term.Arctan(a.Term), a),
        ("arcsin", { } a) => Arcsin(a),
        // arccos x = pi/2 - arcsin x, as cos t = sin(pi/2 - t).
        ("arccos", { } a) => Add(Divide(Name("pi", null), Number(2)), Multiply(Number(-1), Arcsin(a))),
        // For every x: x + sqrt(x^2 + 1) is above 0.
        ("arcsinh", { } a) => Name("ln", Add(a, Name("sqrt", Add(Multiply(a, a), Number(1))))),
        // The one that is at least 0, for x from 1 on. For x from -1 down, x + sqrt(x^2 - 1) is below 0 and has no logarithm.
        ("arccosh", { } a) => Name("ln", Add(a, Name("sqrt", Add(Multiply(a, a), Number(-1))))),
        // For x between -1 and 1. For all others the quotient is at most 0 or has no value.
        ("arctanh", { } a) => Divide(Name("ln", Divide(Add(Number(1), a), Add(Number(1), Multiply(Number(-1), a)))), Number(2)),
        // y = arccoth x is x = coth y, and so 1/x = tanh y. The other two are alike, and arcsech is at least 0, as arccosh is.
        ("arccoth", { } a) => Name("arctanh", Divide(Number(1), a)),
        ("arcsech", { } a) => Name("arccosh", Divide(Number(1), a)),
        ("arccsch", { } a) => Name("arcsinh", Divide(Number(1), a)),
        // Other names for these. artanh is the one in the standard ISO 80000-2, and atanh the one in most programs.
        ("arsinh" or "arcosh" or "artanh" or "arcoth" or "arsech" or "arcsch", _) => Name("arc" + name[2..], argument),
        ("asin" or "acos" or "atan" or "asinh" or "acosh" or "atanh" or "acoth" or "asech" or "acsch", _) => Inverse(name, argument),
        ("arccot" or "acot", _) => throw new NotReadException($"'{name}' is not read, as its values below 0 differ between books: write arctan(1/x), or pi/2 - arctan(x)"),
        ("arcsec" or "arccsc" or "asec" or "acsc", _) => throw new NotReadException($"'{name}' is not read, as its values below 0 differ between books: write arccos(1/x) for arcsec(x), and arcsin(1/x) for arccsc(x)"),
        // x/abs(x) has no value for x = 0. So sign(x)^2 = 1 would be proved, and it is false for x = 0 if sign(0) is 0.
        ("sign" or "sgn", _) => throw new NotReadException($"'{name}' is not read, as many take 0 for {name}(0): write x/abs(x), which has no value for x = 0"),
        ("log", _) => throw new NotReadException("'log' is not read, as its base differs between books: write ln(x), or ln(x)/ln(10)"),
        ("i", null) => throw new NotReadException("'i' is not known here: these are claims about real numbers"),
        ("x", null) => throw new NotReadException("'x' is not known here, as this has to be a number. An equation for every x also has \"for_all\": \"x\""),
        ("x", { }) when withX => throw new NotReadException("a multiplication sign is missing after x"),
        _ => throw new NotReadException($"'{name}' is not known here: a number is written with fractions, {(withX ? "x, " : "")}{string.Concat(letters.Select(letter => $"{letter}, "))}pi, e, abs, sqrt, exp, ln, sin, cos, tan, cot, sec, csc, arcsin, arccos, arctan, sinh, cosh, tanh, coth, sech, csch, arcsinh, arccosh and arctanh")
    };

    private CountedTerm Inverse(string name, CountedTerm? argument)
    {
        if (letters.Contains('a')) InverseNextToA = name;
        return Name("arc" + name[1..], argument);
    }

    // arcsin x = 2 arctan(x/(1 + sqrt(1 - x^2))). For t = arcsin x, from -pi/2 to pi/2, the root is cos t, as that is at least 0. And
    // sin t/(1 + cos t) = tan(t/2), with t/2 from -pi/4 to pi/4. For x beyond -1 and 1 the root has no value, and so all of it has none.
    private CountedTerm Arcsin(CountedTerm x)
    {
        var root = Name("sqrt", Add(Number(1), Multiply(Number(-1), Multiply(x, x))));
        return Multiply(Number(2), Name("arctan", Divide(x, Add(Number(1), root))));
    }

    // e^a + e^(-a) and e^a - e^(-a), which are 2 cosh a and 2 sinh a.
    private CountedTerm ExpPlus(CountedTerm a) => Add(Name("exp", a), Name("exp", Multiply(Number(-1), a)));
    private CountedTerm ExpMinus(CountedTerm a) => Add(Name("exp", a), Multiply(Number(-1), Name("exp", Multiply(Number(-1), a))));

    // Fractions are worked out at once.
    public CountedTerm Add(CountedTerm a, CountedTerm b) => Fractions(a, b) is var (x, y) ? Number(x + y) : Of(a.Term + b.Term, a, b);
    public CountedTerm Multiply(CountedTerm a, CountedTerm b) => Fractions(a, b) is var (x, y) ? Number(x * y) : Of(a.Term * b.Term, a, b);

    public CountedTerm Divide(CountedTerm a, CountedTerm b)
        => b.Term is Term.Constant { Value.IsZero: true } ? throw new NotReadException("a division by 0")
         : Fractions(a, b) is var (x, y) ? Number(x / y) : Of(a.Term / b.Term, a, b);

    // a^0 is a/a, so that it has no value where a has none or is 0. And (e^a)^n = e^(n a).
    public CountedTerm? SpecialPower(CountedTerm value, int power)
        => power == 0 ? (value.Term is Term.Constant { Value.IsZero: true } ? throw new NotReadException("0^0 has no value") : Divide(value, value))
         : value.Term is Term.Exponential(var a) ? Name("exp", Multiply(Number(power), value with { Term = a }))
         : null;

    // a^(n/2) is the square root to the power n, and otherwise a^b = e^(b ln a). For a below 0 neither has a value, so nothing is proved about it.
    // But x^(6/2) has a value for x below 0, and (-2)^(4/2) is 4. So a whole number is a whole power, however it is written.
    public CountedTerm Power(CountedTerm value, CountedTerm exponent)
    {
        if (value.Term == Term.Exp(1)) return Of(Term.Exp(exponent.Term), exponent);
        if (exponent.Term is Term.Constant { Value: { Denominator.IsOne: true, Numerator: var whole } } && (withX || BigInteger.Abs(whole) <= 100)) return WholePower(value, whole);
        if (exponent.Term is Term.Constant { Value: var half } && half.Denominator == 2 && BigInteger.Abs(half.Numerator) <= 100) return PowerOfRoot(value, (int)half.Numerator);
        HasPowerForAbove0Only |= withX && !(Enclosure.Of(value.Term, 64)?.Low.Sign > 0);
        return Of(Term.Exp(Once(exponent.Term * Once(Term.Ln(value.Term)))), value, exponent);
    }

    private CountedTerm WholePower(CountedTerm value, BigInteger n)
    {
        if (BigInteger.Abs(n) > 100) throw new NotReadException("a power is above 100");
        var power = SpecialPower(value, (int)BigInteger.Abs(n)) ?? Enumerable.Repeat(value, (int)BigInteger.Abs(n)).Aggregate(Multiply);
        return n.Sign < 0 ? Divide(Number(1), power) : power;
    }

    private CountedTerm PowerOfRoot(CountedTerm value, int n)
    {
        var root = Of(Term.Sqrt(value.Term), value);
        var power = Enumerable.Repeat(root, Math.Abs(n)).Aggregate((a, b) => Of(a.Term * b.Term, a, b));
        return n > 0 ? power : Of(1 / power.Term, power);
    }

    public long Size(CountedTerm value) => value.Parts;

    // In a + b + c + ... each + is one deeper. What follows goes through a number from the outside in, and a small stack has room for this much.
    private CountedTerm Of(Term term, params CountedTerm[] from)
        => from.Max(part => part.Depth) is var depth && depth >= DeepestTerm ? throw new NotReadException($"the number is nested too deeply, or has more than {DeepestTerm} parts in a row") : new(Once(term), 1 + from.Sum(part => part.Parts), depth + 1);

    private static (Rational, Rational)? Fractions(CountedTerm a, CountedTerm b) => a.Term is Term.Constant x && b.Term is Term.Constant y ? (x.Value, y.Value) : null;
}

internal static class Length
{
    /// <summary>The bits of the numerator, or of the denominator if that is longer.</summary>
    public static long Of(Rational value) => Math.Max(value.Numerator.GetBitLength(), value.Denominator.GetBitLength());

    /// <summary>The bits of the longest one, or of the common denominator of all if that is longer.</summary>
    public static long Of(IEnumerable<Rational> values)
        => Math.Max(values.Max(Of), values.Aggregate(BigInteger.One, (all, c) => all / BigInteger.GreatestCommonDivisor(all, c.Denominator) * c.Denominator).GetBitLength());
}
