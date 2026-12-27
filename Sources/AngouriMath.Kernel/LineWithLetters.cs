//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Runtime.CompilerServices;

namespace AngouriMath.Kernel;

/// <summary>Shows that terms have a value for every x from a to b, whatever real numbers the letters are for which the conditions hold.</summary>
/// <remarks>
/// A point is such a number for each letter, and an x from a to b. All that is shown here is shown for each point by itself.
/// A term is read as P/Q for two polynomials in letters. Each root, logarithm or other function in it becomes a new letter, for its value at the point, with what is known of that value:
/// e^u and pi are above 0, sqrt(u) has the sign of u, ln(u) has that of u - 1, and sin(u) and cos(u) are from -1 to 1.
/// So a term has a value if each u under a root is at least 0, each u in a logarithm is above 0, and each u below a line is not 0. For the sign of P/Q, those of P and Q are enough.
/// <see cref="SignsWithNames"/> can find the sign of a polynomial, but there x may be any number. That x is from a to b is used by this
/// theorem: a number x from a to b is s a + t b, with s and t at least 0 and s + t = 1. Let P = c0 + c1 x + ... + cn x^n. As s + t = 1, P is also the sum of all cj (s a + t b)^j (s + t)^(n - j).
/// Multiplied out, this is the sum of all dk s^k t^(n - k), for k from 0 to n, with no s, t or x in dk. If all dk are above 0, P is above 0. The same is true for "at least 0", "at most 0" and "below 0".
/// Proof: no s^k t^(n - k) is below 0, and not all of them are 0, as (s + t)^n = 1.
/// Nothing is asked about which of a and b is larger. For a sine and a cosine it is the same, with -1 and 1 for a and b.
/// </remarks>
internal sealed class LineWithLetters
{
    private readonly record struct Fraction(PolynomialInNames Above, PolynomialInNames Below);

    private readonly HashSet<char> letters;
    private readonly Stack<char> spare;
    private readonly char s, t;
    private readonly Dictionary<Term, Fraction> known = new(ReferenceEqualityComparer.Instance);
    private readonly List<Condition> conditions = [];
    private SignsWithNames? signs;
    private readonly SortedDictionary<char, (Fraction From, Fraction To)> ranges = [];
    private readonly HashSet<char> dependOnX = ['x'];
    private readonly Work work = new(2_000_000);
    private bool exceptForFew;
    private string whyNot = "";

    private LineWithLetters(IEnumerable<char> letters)
    {
        this.letters = [.. letters.Where(letter => letter != 'x')];
        // For s and t of the theorem, and for the values of functions.
        spare = new(Enumerable.Range(0, 128).Select(letter => (char)letter).Where(char.IsAsciiLetter).Except(this.letters.Append('x')));
        (s, t) = (spare.Pop(), spare.Pop());
    }

    // Null if this shows, for all numbers for the letters for which the conditions hold: a, b and the value have a value, F and f have one for every x from a to b, both ends included,
    // and the slope has one for all of these x but finitely many. Otherwise what is not shown.
    // It is not shown if a term has a letter that is not in the list, or if a, b, the value or a condition has an x.
    public static string? WhyNotShown(Term a, Term b, Term value, Term F, Term f, Term slope, IEnumerable<char> letters, IEnumerable<TermCondition> conditions)
    {
        // The 52 letters from a to z and A to Z are also used for x, for s and t, and for the values of functions.
        if (letters.Count(letter => letter != 'x') > 49 || !letters.All(char.IsAsciiLetter)) return "it is not shown that all of it has a value, as there are more than 49 letters other than x, or one that is not from a to z or from A to Z";
        var line = new LineWithLetters(letters);
        var isShown = line.Shows(a, b, value, F, f, slope, [.. conditions]);
        // With too much work some signs are wrong.
        return line.work.TooMuch ? "the work was stopped before it was shown that all of it has a value" : isShown ? null : line.whyNot;
    }

    private bool Shows(Term a, Term b, Term value, Term F, Term f, Term slope, List<TermCondition> left)
    {
        // That ln(b/a) > 1 has a value may follow from a condition after it.
        while (left.RemoveAll(Use) > 0) { }
        if (left.Count > 0 || Read(a) is not { } from || Read(b) is not { } to || Read(value) is null) return false;
        letters.Add('x');
        ranges['x'] = (from, to);
        if (Read(F) is null || Read(f) is null) return false;
        // This comes last: what is read from here on may have no value for a few x.
        exceptForFew = true;
        return Read(slope) is not null;
    }

    // False if it is not shown that both sides have a value.
    private bool Use(TermCondition condition)
    {
        // The letter that is equal to a term is not in the claim any more.
        if (condition.Relation == "=") return Read(condition.Right) is not null;
        if (Read(condition.Left - condition.Right) is not { } difference) return false;
        var its = condition.Relation switch { ">" => Signs.Positive, "<" => Signs.Negative, ">=" => Signs.AtLeastZero, "<=" => Signs.AtMostZero, _ => Signs.NotZero };
        Add(difference.Above, SignsWithNames.Times(its, SignsOf(difference.Below)));
        return true;
    }

    private void Add(PolynomialInNames p, Signs its)
    {
        conditions.Add(new(p, its));
        signs = null;
    }

    // Null if it is not shown that the term has a value. A part that occurs more than once is read once.
    private Fraction? Read(Term term)
        => known.TryGetValue(term, out var before) ? before
         : !RuntimeHelpers.TryEnsureSufficientExecutionStack() ? Not("it all has a value, as it is nested too deeply")
         : !work.TooMuch && Worked(term) is { } result ? known[term] = result : null;

    private Fraction? Worked(Term term) => term switch
    {
        Term.Constant(var value) => new(value, 1),
        Term.Variable(var name) => letters.Contains(name) ? new(PolynomialInNames.Letter(name), 1) : Not($"{name} has a value here"),
        Term.Sum(var a, var b) => Read(a) is { } p && Read(b) is { } q ? Plus(p, q) : null,
        Term.Product(var a, var b) => Read(a) is { } p && Read(b) is { } q ? new(work.Times(p.Above, q.Above), work.Times(p.Below, q.Below)) : null,
        Term.Quotient(var a, var b) => Read(a) is { } p && Read(b) is { } q ? IsNotZero(b) ? new(work.Times(p.Above, q.Below), work.Times(p.Below, q.Above)) : Not($"{b} is not 0") : null,
        Term.SquareRoot(var a) => Read(a) is { } u ? IsAtLeast0(u) ? NewLetter(SignsOf(u), u) : Not($"{a} is at least 0") : null,
        Term.Logarithm(var a) => Read(a) is { } u ? IsAtLeast0(u) && IsNotZero(a) ? NewLetter(SignsOf(Plus(u, new(-1, 1))), u) : Not($"{a} is above 0") : null,
        Term.Exponential(var a) => Read(a) is { } u ? NewLetter(Signs.Positive, u) : null,
        Term.CircleNumber => NewLetter(Signs.Positive, new(1, 1)),
        Term.Sine(var a) => Read(a) is { } u ? NewLetter(Signs.All, u, 1) : null,
        Term.Cosine(var a) => Read(a) is { } u ? NewLetter(Signs.All, u, 1) : null,
        Term.Arctangent(var a) => Read(a) is { } u ? NewLetter(Signs.All, u) : null,
        _ => throw new InvalidOperationException($"A term of an unknown kind: {term}.")
    };

    private Fraction? Not(string what)
    {
        whyNot = $"it is not shown that {what}";
        return null;
    }

    private Fraction Plus(Fraction p, Fraction q)
        => p.Below.Equals(q.Below) ? new(work.Plus(p.Above, q.Above), p.Below) : new(work.Plus(work.Times(p.Above, q.Below), work.Times(q.Above, p.Below)), work.Times(p.Below, q.Below));

    // For the value of a function of the argument. It has one of these signs, and if a largest value is given, it is not beyond that, and not below the opposite number.
    private Fraction? NewLetter(Signs its, Fraction argument, Rational? largest = null)
    {
        if (!spare.TryPop(out var name)) return Not("it all has a value, as it has too many functions");
        var letter = PolynomialInNames.Letter(name);
        Add(letter, its);
        if (largest is { } end) ranges[name] = (new(-end, 1), new(end, 1));
        if (argument.Above.Letters.Concat(argument.Below.Letters).Any(dependOnX.Contains)) dependOnX.Add(name);
        return new(letter, 1);
    }

    /// <summary>Whether this part, which was read before, is not 0 at any point. With exceptions: for each choice of numbers for the letters, it may be 0 for finitely many x.</summary>
    /// <remarks>A product is 0 only where a factor is, and a root only where what is under it is. A polynomial in x with a coefficient that is not 0 has finitely many roots.</remarks>
    private bool IsNotZero(Term part)
    {
        var p = known[part].Above;
        return !SignsOf(p).HasFlag(Signs.Zero) || exceptForFew && part switch
        {
            Term.Product(var a, var b) => IsNotZero(a) && IsNotZero(b),
            Term.SquareRoot(var a) => IsNotZero(a),
            _ => p.Letters.All(letter => letter == 'x' || !dependOnX.Contains(letter)) && Enumerable.Range(0, Degree(p, 'x') + 1).Any(power => !SignsOf(p.Coefficient('x', power)).HasFlag(Signs.Zero))
        };
    }

    private bool IsAtLeast0(Fraction u) => !SignsOf(u).HasFlag(Signs.Negative);

    // What is below a line is not 0.
    private Signs SignsOf(Fraction p) => SignsWithNames.Times(SignsOf(p.Above), SignsOf(p.Below));

    private Signs SignsOf(PolynomialInNames p)
    {
        var its = (signs ??= new(conditions, work)).Of(p);
        foreach (var (letter, (from, to)) in ranges)
            if (p.Letters.Contains(letter)) return its & Between(from, to, p, letter);
        return its;
    }

    // The theorem, with the letter for x, a/q for a and b/r for b. This works out P (q r)^n, with s a r + t b q in the place of x q r.
    private Signs Between(Fraction a, Fraction b, PolynomialInNames p, char letter)
    {
        var (n, qr) = (Degree(p, letter), work.Times(a.Below, b.Below));
        var x = work.Plus(work.Times(PolynomialInNames.Letter(s), work.Times(a.Above, b.Below)), work.Times(PolynomialInNames.Letter(t), work.Times(b.Above, a.Below)));
        var one = work.Times(PolynomialInNames.Letter(s) + PolynomialInNames.Letter(t), qr);
        var (sum, power) = (p.Coefficient(letter, n), (PolynomialInNames)1);
        for (var j = n - 1; j >= 0; j--)
        {
            power = work.Times(power, one);
            sum = work.Plus(work.Times(sum, x), work.Times(p.Coefficient(letter, j), power));
        }
        var all = Enumerable.Range(0, n + 1).Aggregate(Signs.None, (some, k) => some | SignsOf(sum.Coefficient(s, k).Coefficient(t, n - k)));
        return all.HasFlag(Signs.NotZero) ? Signs.All : Enumerable.Repeat(SignsOf(qr), n).Aggregate(all, SignsWithNames.Times);
    }

    private static int Degree(PolynomialInNames p, char letter) => p.Terms.Keys.Select(product => product.Count(one => one == letter)).DefaultIfEmpty().Max();
}
