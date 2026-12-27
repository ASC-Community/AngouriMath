//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

namespace AngouriMath.Kernel;

/// <summary>A polynomial in the unknown x and in other names, such as a x^2 + b x + c, with fractions as coefficients.</summary>
/// <remarks>A name is one letter. Which number it stands for is not known: what is shown for a name is shown for every number.</remarks>
public sealed class PolynomialInNames
{
    /// <summary>The letter of the unknown. All others are names.</summary>
    public const char X = 'x';

    // 3 a^2 x is the entry "aax" with 3: each letter as often as it is a factor, in the order of the alphabet. No coefficient is 0.
    private readonly Dictionary<string, Rational> terms = [];

    private PolynomialInNames(IEnumerable<KeyValuePair<string, Rational>> sum)
    {
        foreach (var (letters, c) in sum)
            if ((terms[letters] = terms.TryGetValue(letters, out var before) ? before + c : c).IsZero) terms.Remove(letters);
    }

    /// <summary>A fraction.</summary>
    public static implicit operator PolynomialInNames(Rational value) => new([new("", value)]);
    /// <summary>A whole number.</summary>
    public static implicit operator PolynomialInNames(int value) => (Rational)value;
    /// <summary>The unknown or a name.</summary>
    /// <exception cref="ArgumentException">It is not a letter from a to z or from A to Z.</exception>
    public static PolynomialInNames Letter(char letter) => char.IsAsciiLetter(letter) ? new([new($"{letter}", 1)]) : throw new ArgumentException($"'{letter}' is not a letter.");

    /// <summary>The sum.</summary>
    public static PolynomialInNames operator +(PolynomialInNames a, PolynomialInNames b) => new(a.terms.Concat(b.terms));
    /// <summary>The difference.</summary>
    public static PolynomialInNames operator -(PolynomialInNames a, PolynomialInNames b) => a + -1 * b;
    /// <summary>The product: each term times each term.</summary>
    public static PolynomialInNames operator *(PolynomialInNames a, PolynomialInNames b)
        => new(from s in a.terms from t in b.terms select KeyValuePair.Create(string.Concat((s.Key + t.Key).Order()), s.Value * t.Value));

    /// <summary>Whether this is the polynomial 0. Two polynomials are equal if their difference is.</summary>
    public bool IsZero => terms.Count == 0;

    /// <inheritdoc/>
    public override bool Equals(object? other) => ReferenceEquals(this, other) || other is PolynomialInNames { terms: var others } && terms.Count == others.Count && terms.All(term => others.TryGetValue(term.Key, out var c) && c == term.Value);
    /// <inheritdoc/>
    public override int GetHashCode() => hash ??= terms.Aggregate(0, (all, term) => all ^ HashCode.Combine(term.Key, term.Value));

    private int? hash;

    /// <summary>One of the coefficients, always at the same product of letters, or 1 for the polynomial 0. Divided by it, multiples by numbers become equal.</summary>
    internal Rational OneCoefficient => IsZero ? 1 : terms.MinBy(term => term.Key, StringComparer.Ordinal).Value;

    /// <summary>The coefficient of each product of letters: "aax" for a^2 x.</summary>
    public IReadOnlyDictionary<string, Rational> Terms => terms.AsReadOnly();

    /// <summary>How long its numbers are.</summary>
    internal long Length => length ??= Work.Length(terms.Values);
    private long? length;

    /// <summary>How many letters its longest product has: 3 for a^2 x.</summary>
    internal int MostLetters => mostLetters ??= terms.Keys.Select(letters => letters.Length).DefaultIfEmpty().Max();
    private int? mostLetters;

    /// <summary>The letters in this polynomial, in the order of the alphabet.</summary>
    public IEnumerable<char> Letters => terms.Keys.SelectMany(letters => letters).Distinct().Order();

    /// <summary>A number times a product of letters, written as "aax" for a^2 x.</summary>
    internal static PolynomialInNames Term(string letters, Rational c) => new([new(letters, c)]);

    /// <summary>What this power of the letter is multiplied by: 2b for a^1 in 3 a^2 + 2 a b + c.</summary>
    internal PolynomialInNames Coefficient(char letter, int power)
        => new(terms.Where(term => term.Key.Count(one => one == letter) == power).Select(term => KeyValuePair.Create(term.Key.Replace($"{letter}", ""), term.Value)));

    /// <summary>This with the value in the place of the letter.</summary>
    internal PolynomialInNames With(char letter, PolynomialInNames value, Work work)
        => terms.Keys.Select(letters => letters.Count(one => one == letter)).Distinct().Aggregate((PolynomialInNames)0, (sum, power) => work.Plus(sum, Enumerable.Repeat(value, power).Aggregate(Coefficient(letter, power), work.Times)));

    /// <summary>The polynomial q for which this is q times the other, by long division. Null if there is none, and also if the work is too much.</summary>
    /// <remarks>
    /// The first term is the one with the most letters a. If there are several, it is the one among them with the most b, and so on. So the first term of a product is the
    /// product of the first terms, and if there is a q, its first term is found by dividing first terms. That q times the other is this is seen at the end, as nothing remains.
    /// </remarks>
    internal PolynomialInNames? DividedBy(PolynomialInNames other, Work work)
    {
        if (other.IsZero) return null;
        var ((first, c), quotient, rest) = (other.FirstTerm, (PolynomialInNames)0, this);
        while (!rest.IsZero)
        {
            var (letters, d) = rest.FirstTerm;
            foreach (var letter in first)
                if (letters.IndexOf(letter) is >= 0 and var at) letters = letters.Remove(at, 1);
                else return null;
            var next = Term(letters, d / c);
            (quotient, rest) = (work.Plus(quotient, next), work.Plus(rest, work.Times(-1 * next, other)));
        }
        return work.TooMuch ? null : quotient;
    }

    // '~' comes after all letters.
    private KeyValuePair<string, Rational> FirstTerm => firstTerm ??= terms.MinBy(term => term.Key + '~', StringComparer.Ordinal);
    private KeyValuePair<string, Rational>? firstTerm;

    /// <summary>What the highest power of x is multiplied by: a for a x^2 + b x + c. It is 0 for the polynomial 0.</summary>
    public PolynomialInNames HighestCoefficient()
    {
        var degree = terms.Keys.Select(DegreeInX).DefaultIfEmpty().Max();
        return new(terms.Where(term => DegreeInX(term.Key) == degree).Select(term => KeyValuePair.Create(term.Key.Replace($"{X}", ""), term.Value)));
    }

    private static int DegreeInX(string letters) => letters.Count(letter => letter == X);

    /// <summary>The number k for which this is k times the other, which is not 0. Null if there is none.</summary>
    public Rational? Over(PolynomialInNames other)
    {
        if (!IsZero && terms.Count != other.terms.Count) return null;
        var (letters, c) = other.terms.First();
        var k = terms.GetValueOrDefault(letters) / c;
        return (this - k * other).IsZero ? k : null;
    }

    /// <summary>What this is with a polynomial in one unknown, or a number, in the place of each letter.</summary>
    public Polynomial At(Func<char, Polynomial> values) => new Values(values, new Work(double.PositiveInfinity)).Of(this);

    /// <summary>Such as "a*x^2 - 1/2*b*x + 5", the highest power of x first.</summary>
    public override string ToString()
    {
        var text = "";
        foreach (var (letters, c) in terms.OrderByDescending(term => DegreeInX(term.Key)).ThenByDescending(term => term.Key.Length).ThenBy(term => term.Key, StringComparer.Ordinal))
        {
            var factors = letters.GroupBy(letter => letter).Select(same => same.Count() == 1 ? $"{same.Key}" : $"{same.Key}^{same.Count()}");
            var size = c.Sign < 0 ? -c : c;
            text += (text, c.Sign) switch { ("", < 0) => "-", ("", _) => "", (_, < 0) => " - ", _ => " + " };
            text += string.Join("*", size == 1 && letters != "" ? factors : factors.Prepend($"{size}"));
        }
        return text == "" ? "0" : text;
    }
}

/// <summary>What polynomials in names are with these values in the place of the letters. Each is worked out once.</summary>
internal sealed class Values(Func<char, Polynomial> letters, Work work)
{
    private readonly Dictionary<string, Polynomial> products = new() { [""] = new(1) };
    private readonly Dictionary<PolynomialInNames, Polynomial> known = [];

    public Polynomial Of(PolynomialInNames p) => known.TryGetValue(p, out var value) ? value
        : known[p] = p.Terms.Aggregate(new Polynomial(), (sum, term) => work.Plus(sum, work.Times(Product(term.Key), new(term.Value))));

    private Polynomial Product(string all)
    {
        if (products.TryGetValue(all, out var value)) return value;
        value = products[""];
        for (var k = 1; k <= all.Length; k++)
            value = products.TryGetValue(all[..k], out var before) ? before : products[all[..k]] = work.Times(value, letters(all[k - 1]));
        return value;
    }
}
