//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Runtime.CompilerServices;

namespace AngouriMath.Kernel;

/// <summary>A real number, written with fractions, + * /, square roots, e^x, ln x, pi, sin x, cos x and arctan x. With letters in it, such as <see cref="X"/>, it is a number for each choice of numbers for them.</summary>
/// <remarks>It may have no value: a division by 0, the square root of a number below 0, and ln x for x at most 0 have none.</remarks>
public abstract record Term
{
    private Term() { }

    /// <summary>The term with b in the place of x. If b has a value, this has the value that the term has for that x, or none if it has none there.</summary>
    /// <remarks>
    /// A part that is shown to be a fraction is written as that fraction: 1 + 1 1 is 2, and sin 0 is 0. The algebra needs this. Its enclosure shows it, or for
    /// a multiple of 1/2, such as sin pi or cos(pi/3), the algebra.
    /// </remarks>
    internal Term At(Term b) => At(b, out _);

    /// <summary>The same, with the steps of work that the algebra took. After the most steps it is not asked again.</summary>
    internal Term At(Term b, out int steps, int most = int.MaxValue)
    {
        // A part that occurs more than once becomes one object again, and its enclosure is worked out once.
        var known = new Dictionary<Term, Term>(ReferenceEqualityComparer.Instance);
        var enclosures = new Dictionary<Term, Enclosure?>(ReferenceEqualityComparer.Instance);
        var (notShown, work) = (0, 0);
        var all = Of(this);
        steps = work;
        return all;

        Term Of(Term term)
        {
            if (known.TryGetValue(term, out var result)) return result;
            result = Worked(term);
            return known[term] = Enclosure.Of(result, 256, 0, enclosures) is { } number && Fraction(result, number) is { } fraction ? fraction : result;
        }

        Rational? Fraction(Term term, Enclosure number)
        {
            if (number.Low == number.High) return number.Low;
            var half = new Rational(Enclosure.Floor(2 * number.High), 2);
            // Asking the algebra can take a second, so not too often in vain.
            if ((half - number.Low).Sign < 0 || notShown == 3 || work > most) return null;
            var shown = Algebra.ShowsZero(term - half, null, out var taken);
            work += taken;
            if (shown) return half;
            notShown++;
            return null;
        }

        Term Worked(Term term) => term switch
        {
            // Nothing is shown about a term that is nested too deeply, so a term without a value takes its place.
            _ when !RuntimeHelpers.TryEnsureSufficientExecutionStack() => new Quotient(1, 0),
            Variable when term == X => b,
            Constant or CircleNumber or Variable => term,
            Sum(var c, var d) => Of(c) + Of(d),
            Product(var c, var d) => Of(c) * Of(d),
            Quotient(var c, var d) => Of(c) / Of(d),
            SquareRoot(var c) => Sqrt(Of(c)),
            Exponential(var c) => Exp(Of(c)),
            Logarithm(var c) => Ln(Of(c)),
            Sine(var c) => Sin(Of(c)),
            Cosine(var c) => Cos(Of(c)),
            Arctangent(var c) => Arctan(Of(c)),
            _ => throw new InvalidOperationException($"A term of an unknown kind: {term}.")
        };
    }

    /// <summary>The number as text, such as "sqrt(2) + 1/3*pi". Brackets are where the reading order needs them.</summary>
    public sealed override string ToString() => Text(0);

    // How tightly it holds together: 0 for a sum, 1 for a product, 2 for what needs no brackets.
    private string Text(int needed)
    {
        // An exception can be caught, and a full stack ends the program.
        RuntimeHelpers.EnsureSufficientExecutionStack();
        var (holds, text) = this switch
        {
            Constant(var value) => (value.Sign < 0 ? 0 : value.Denominator.IsOne ? 2 : 1, value.ToString()),
            Sum(var a, Product(Constant(var value), var b)) when value == -1 => (0, $"{a.Text(0)} - {b.Text(1)}"),
            Sum(var a, Constant(var value)) when value.Sign < 0 => (0, $"{a.Text(0)} - {-value}"),
            Sum(var a, var b) => (0, $"{a.Text(0)} + {b.Text(1)}"),
            Product(Constant(var value), var b) when value == -1 => (0, $"-{b.Text(1)}"),
            Product(var a, var b) => (1, $"{a.Text(1)}*{b.Text(2)}"),
            Quotient(var a, var b) => (1, $"{a.Text(1)}/{b.Text(2)}"),
            SquareRoot(var a) => (2, $"sqrt({a})"),
            Exponential(var a) => (2, $"exp({a})"),
            Logarithm(var a) => (2, $"ln({a})"),
            CircleNumber => (2, "pi"),
            Variable(var name) => (2, name.ToString()),
            Sine(var a) => (2, $"sin({a})"),
            Cosine(var a) => (2, $"cos({a})"),
            Arctangent(var a) => (2, $"arctan({a})"),
            _ => throw new InvalidOperationException("A term of an unknown kind.")
        };
        return holds < needed ? $"({text})" : text;
    }

    /// <summary>A fraction.</summary>
    public sealed record Constant(Rational Value) : Term;
    /// <summary>a + b.</summary>
    public sealed record Sum(Term A, Term B) : Term;
    /// <summary>a b.</summary>
    public sealed record Product(Term A, Term B) : Term;
    /// <summary>a / b.</summary>
    public sealed record Quotient(Term A, Term B) : Term;
    /// <summary>The square root of a, at least 0.</summary>
    public sealed record SquareRoot(Term A) : Term;

    /// <summary>e^a.</summary>
    public sealed record Exponential(Term A) : Term;
    /// <summary>ln a, for a above 0.</summary>
    public sealed record Logarithm(Term A) : Term;
    /// <summary>pi.</summary>
    public sealed record CircleNumber : Term;
    /// <summary>sin a, with a in radians.</summary>
    public sealed record Sine(Term A) : Term;
    /// <summary>cos a, with a in radians.</summary>
    public sealed record Cosine(Term A) : Term;
    /// <summary>arctan a: the angle between -pi/2 and pi/2 whose tangent is a.</summary>
    public sealed record Arctangent(Term A) : Term;
    /// <summary>A letter such as x, which stands for any real number.</summary>
    public sealed record Variable(char Name) : Term;

    /// <summary>A fraction.</summary>
    public static implicit operator Term(Rational value) => new Constant(value);
    /// <summary>A whole number.</summary>
    public static implicit operator Term(int value) => new Constant(value);
    /// <summary>The sum.</summary>
    public static Term operator +(Term a, Term b) => new Sum(a, b);
    /// <summary>The difference, a + (-1) b.</summary>
    public static Term operator -(Term a, Term b) => new Sum(a, new Product(-1, b));
    /// <summary>The product.</summary>
    public static Term operator *(Term a, Term b) => new Product(a, b);
    /// <summary>The quotient.</summary>
    public static Term operator /(Term a, Term b) => new Quotient(a, b);
    /// <summary>The square root, at least 0.</summary>
    public static Term Sqrt(Term a) => new SquareRoot(a);
    /// <summary>e^a.</summary>
    public static Term Exp(Term a) => new Exponential(a);
    /// <summary>ln a, for a above 0.</summary>
    public static Term Ln(Term a) => new Logarithm(a);
    /// <summary>pi.</summary>
    public static Term Pi { get; } = new CircleNumber();
    // One object for each name, as parts are known by their identity.
    private static readonly Term[] variables = [.. Enumerable.Range(0, 128).Select(name => new Variable((char)name))];
    /// <summary>A letter, which stands for any real number. The name is one of the 128 of ASCII.</summary>
    public static Term Letter(char name) => variables[name];
    /// <summary>x, which stands for any real number.</summary>
    public static Term X => Letter('x');
    /// <summary>sin a, with a in radians.</summary>
    public static Term Sin(Term a) => new Sine(a);
    /// <summary>cos a, with a in radians.</summary>
    public static Term Cos(Term a) => new Cosine(a);
    /// <summary>arctan a: the angle between -pi/2 and pi/2 whose tangent is a.</summary>
    public static Term Arctan(Term a) => new Arctangent(a);
}
