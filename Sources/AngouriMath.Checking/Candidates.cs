//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Numerics;
using AngouriMath.Kernel;
using static AngouriMath.Entity;
using Fraction = AngouriMath.Kernel.Rational;

namespace AngouriMath.Checking;

public static partial class AnswerCheck
{
    /// <summary>A number that can be a solution. If it is not known exactly, there is one number in the interval that can be one, and no other there can.</summary>
    private sealed record Candidate(Term? Exact, Interval Near);

    /// <summary>Finds all numbers x for which T(x) = c is possible, for a term T with x in it and a term c without.</summary>
    /// <remarks>
    /// Theorem. Let x be a number for which T has a value, and let that be c. If the result is not null, x is one of the candidates. Not each candidate has to be such an x.
    /// Proof, by one rule after another. Each says what a part a of T is for this x, and in the end that part is x itself. a, b and k have values if T has one.
    /// - e^a = c: then a = ln c. ln a = c: then a = e^c. arctan a = c: then a = tan c. sqrt(a) = c: then a = c^2. a a = c: then a is sqrt(c) or -sqrt(c).
    /// - a + k = c, a k = c with k not 0, a/k = c, and k/a = c with k not 0, for a number k: then a is c - k, c/k, c k, and k/c.
    /// - ln a + ln b = c: then a and b are above 0, and ln(a b) = c. In the same way n ln a is ln(a^n) for a whole number n.
    /// - A polynomial equation for some t(x), such as x itself or e^x, see <see cref="InOneFunction"/>: then t(x) is one of its real roots. The kernel checks that the list of those is complete.
    /// In each rule the new number has a value if there is such an x. So if it is shown to have none, such as ln(-1), there is no such x.
    /// </remarks>
    private sealed class Candidates(Work work)
    {
        private const int Most = 50;
        private int steps;

        /// <summary>Why there is no list.</summary>
        public string WhyNot { get; private set; } = "";

        /// <summary>Whether they are the real roots of a polynomial in x, by <see cref="InOneFunction"/>, and no other rule was used.</summary>
        public bool AreRootsForX { get; private set; }

        public List<Candidate>? Of(Term left, Term right) => !HasX(right) ? Where(left, right) : !HasX(left) ? Where(right, left) : Where(left - right, 0);

        private List<Candidate>? No(string why)
        {
            if (WhyNot == "") WhyNot = why;
            return null;
        }

        private List<Candidate>? Where(Term T, Term c)
        {
            if (++steps > Most) return No("there are too many numbers that can be solutions");
            if (!HasX(T)) return No("x is not in it");
            c = Shorter(c, work);
            if (HasNoValue(c, work)) return [];
            if (Enclosure.Of(c, 256) is not { } near) return No($"the kernel finds no number for {c}");
            switch (T)
            {
                case Term.Variable: return [new(c, Around(near.Low, near.High, 30))];
                case Term.Exponential(var a): return Where(a, c is Term.Exponential(var same) ? same : Term.Ln(c));
                case Term.Logarithm(var a): return Where(a, c is Term.Logarithm(var inside) ? inside : Term.Exp(c));
                case Term.Arctangent(var a): return Where(a, Term.Sin(c) / Term.Cos(c));
                case Term.SquareRoot(var a): return Where(a, c * c);
            }
            var inOne = new InOneFunction();
            if (inOne.Equation(T, c) is var (p, t) && t != T)
            {
                AreRootsForX = steps == 1 && t is Term.Variable;
                return p.IsZero ? No("each number can be a solution, as far as it is shown")
                     : RootsOf(p) is not { } roots ? No($"not all roots of {TextOf(p)} are found")
                     : t is Term.Variable ? roots
                     : roots.Find(root => root.Exact is null) is { } unknown ? No($"a root of {TextOf(p)} is not known exactly")
                     : All(roots.Select(root => Where(t, root.Exact!)));
            }
            if (LogarithmOf(T) is { } product) return Where(product, Term.Exp(c));
            switch (T)
            {
                case Term.Sum(var a, var k) when !HasX(k): return Where(a, c - k);
                case Term.Sum(var k, var a) when !HasX(k): return Where(a, c - k);
                case Term.Product(var a, var k) when !HasX(k) && IsNot0(k, work): return Where(a, c / k);
                case Term.Product(var k, var a) when !HasX(k) && IsNot0(k, work): return Where(a, c / k);
                case Term.Product(var a, var b) when a == b: return All([Where(a, Term.Sqrt(c)), Where(a, -1 * Term.Sqrt(c))]);
                case Term.Quotient(var a, var k) when !HasX(k): return Where(a, c * k);
                case Term.Quotient(var k, var a) when !HasX(k) && IsNot0(k, work): return Where(a, k / c);
                // Whether k is 0 was not asked.
                case Term.Product(var a, var b) when work.TooMuch && !(HasX(a) && HasX(b)): return No(UsedUp);
                case Term.Quotient(var k, _) when work.TooMuch && !HasX(k): return No(UsedUp);
                default:
                    return No(inOne.IsTooMuch ? "it is too much work to see whether it is a polynomial equation for one function of x" : "it is not a polynomial equation for one function of x");
            }
        }

        private static List<Candidate>? All(IEnumerable<List<Candidate>?> parts) => parts.ToList() is var all && all.Contains(null) ? null : [.. all.SelectMany(part => part!)];

        /// <summary>u, if the term is ln u wherever it has a value.</summary>
        public static Term? LogarithmOf(Term term) => term switch
        {
            Term.Logarithm(var a) => a,
            Term.Constant(var q) => q.IsZero ? 1 : Term.Exp(q),
            Term.Sum(var a, var b) when LogarithmOf(a) is { } u && LogarithmOf(b) is { } v => u * v,
            Term.Product(Term.Constant(var n), var a) when n.Denominator.IsOne && !n.IsZero && BigInteger.Abs(n.Numerator) <= 10 && LogarithmOf(a) is { } u
                => Enumerable.Repeat(u, (int)BigInteger.Abs(n.Numerator)).Aggregate((p, q) => p * q) is var power && n.Sign < 0 ? 1 / power : power,
            _ => null
        };

        private static string TextOf(Polynomial p) => $"{p}" is { Length: <= 200 } text ? text : $"a polynomial of degree {p.Degree}";

        /// <summary>All real roots of a polynomial. The engine finds them, and the kernel shows that these are all: each number is a root or has exactly one next to it, and there are no more. Null if it does not.</summary>
        private List<Candidate>? RootsOf(Polynomial p)
        {
            if ((long)p.Degree * p.Degree * p.Coefficients.Max(Translation.LengthOf) > 100_000) return null;
            var (all, exact, others) = (new List<Candidate>(), new List<QuadraticNumber>(), new List<Interval>());
            foreach (var root in p.Degree == 0 ? [] : Engine.Zeros($"{p}", "x"))
            {
                // What is left away here is missing in the end, or was not a real root.
                if (Translation.WhyNotRead(root) is not null || Translation.NamesIn(root).Count > 0) continue;
                if (new RootTranslation(new Translation("x")).Of(root) is { } number)
                {
                    var known = WithoutLetters(number);
                    var term = known.HasMinus ? -1 * Term.Sqrt(known.Radicand) : Term.Sqrt(known.Radicand);
                    term = known.Radicand.IsZero ? known.Center : known.Center.IsZero ? term : known.Center + term;
                    if (Enclosure.Of(term, 256) is not { } near) continue;
                    exact.Add(known);
                    all.Add(new(term, Around(near.Low, near.High, 30)));
                }
                else if (new Translation("x").Of(root) is { } term && Enclosure.Of(term, 256) is { } near && SignOf(p.Coefficients.Reverse().Aggregate((Term)0, (value, c) => value * term + c), work) == Sign.Zero) Add(term, near.Low, near.High);
                else if (Near.Of(root) is { IsNotReal: false } value) Add(null, value.U, value.U);
            }
            return !AreTooLong(p, others) && RootSet.CheckRealIntervals(p, others, exact) is Finding.Proved ? all : null;

            void Add(Term? number, Fraction low, Fraction high)
            {
                all.Add(new(number, Around(low, high, 30)));
                others.Add(all[^1].Near);
            }
        }
    }

    private static bool HasX(Term term) => LeftOut.Parts(term).Contains(Term.X);

    /// <summary>The sign of a term without x, as <see cref="Decide.SignOf"/>, with two more ways to show it.</summary>
    /// <remarks>If it has a value, it is 0 if it is 0 for each x for which it has one. The kernel has more rules for that claim. And ln u has the sign of u - 1, where often no logarithm is left.</remarks>
    private static Sign SignOf(Term number, Work work)
    {
        if (work.TooMuch) return Sign.Unknown;
        var sign = Decide.SignOf(number);
        if (sign != Sign.Unknown || Enclosure.Of(number, 256) is null) return Asked(sign, number, work);
        if (ForEveryX.AreEqual(number, 0) is Finding.Proved) return Asked(Sign.Zero, number, work);
        return Asked(Candidates.LogarithmOf(number) is { } u ? Decide.SignOf(u - 1) : Sign.Unknown, number, work);
    }

    private const string UsedUp = "the work for one check is used up";

    // Counts the microseconds that this takes, roughly. A sign that is not found takes much longer.
    private static Sign Asked(Sign sign, Term number, Work work)
    {
        work.Allows(StepsFor(number) * (sign == Sign.Unknown ? 8000 : 40), 0);
        return sign;
    }

    // As the kernel counts: a function is some ten steps.
    private static double StepsFor(Term term) => LeftOut.Parts(term).Sum(part => IsFunction(part) ? 10 : 1);

    private static bool IsFunction(Term part) => part is Term.Exponential or Term.Logarithm or Term.Sine or Term.Cosine or Term.Arctangent;

    private static bool IsNot0(Term number, Work work) => SignOf(number, work) is Sign.Positive or Sign.Negative;

    /// <summary>Whether it is shown that a term without x has no value: it is divided by 0 somewhere, or has the root of a number below 0, or the logarithm of one that is not above 0.</summary>
    private static bool HasNoValue(Term term, Work work) => Enclosure.Of(term, 256) is null && LeftOut.Parts(term).Any(part => part switch
    {
        Term.Quotient(_, var b) => SignOf(b, work) == Sign.Zero,
        Term.SquareRoot(var a) => SignOf(a, work) == Sign.Negative,
        Term.Logarithm(var a) => SignOf(a, work) is Sign.Negative or Sign.Zero,
        _ => false
    });

    /// <summary>The same number as a fraction, if it is made of fractions, or if it is a multiple of 1/60 and the kernel shows that. The kernel shows more about those.</summary>
    private static Term Shorter(Term number, Work work)
    {
        if (number is Term.Constant || Enclosure.Of(number, 256) is not { } near) return number;
        if (near.Low == near.High) return near.Low;
        var sixty = 60 * near.Low + new Fraction(1, 2);
        var guess = new Fraction(BigInteger.Divide(sixty.Numerator - (sixty.Sign < 0 ? sixty.Denominator - 1 : 0), sixty.Denominator), 60);
        return Size(near.Low - guess) < 1 / Ten(30) && SignOf(number - guess, work) == Sign.Zero ? guess : number;
    }

    /// <summary>An equation T(x) = c as a polynomial equation P(t) = 0 for one function t of x, such as x itself, e^x or ln(x).</summary>
    /// <remarks>
    /// Theorem. For each x for which T has the value c, P is 0 at t(x).
    /// Proof. Each part of T is written as n/d, where n and d are polynomials in t and in one letter for each square root. Where the part has a value, this is its value, and d is not 0: this is so for t, for a fraction,
    /// and for sums, products and quotients by n/d + m/e = (n e + m d)/(d e), n/d m/e = n m/(d e) and (n/d)/(m/e) = n e/(d m). A letter s for the root of n/d has s^2 d = n.
    /// So where T - c is 0, its n is 0. A letter s goes away like this. By s^2 = n/d, a power of d times the polynomial is A + B s, without s in A and B. If that is 0, then A^2 d = B^2 s^2 d = B^2 n. So A^2 d - B^2 n is 0.
    /// The last root goes first, as the others can be in it. In the end there is only t.
    /// All powers of e in T are whole powers of one, and that is t: e^(2 x) + e^x has t = e^x. This is so for 4^x + 2^x too, as 4^x is e^(2 x ln 2).
    /// P can be 0 for more numbers: for those where d is 0, and those that solve the equation with another sign of a root. Such as x = 0 for sqrt(x + 1) = x - 1.
    /// |u| is sqrt(u^2) in the kernel, so this is about |x - 2| = 3 too.
    /// With other letters than x each term without x is a letter of the polynomials, if it is not a sum, product or quotient. So a and ln(2) are letters in a x - ln(2). What holds for all numbers in their place holds for the one that the term has.
    /// </remarks>
    /// <param name="withLetters">Whether there are other letters than x.</param><param name="rootsAreFunctions">Whether t can be a square root too. Then no root goes away.</param>
    private sealed class InOneFunction(bool withLetters = false, bool rootsAreFunctions = false)
    {
        private const int MostRoots = 8, MostUnit = 100;
        // In microseconds. After too much of it nothing is concluded.
        private readonly Work work = new(1_000_000);
        private readonly Dictionary<Term, (PolynomialInNames N, PolynomialInNames D)?> known = new(ReferenceEqualityComparer.Instance);
        private readonly List<(char Letter, PolynomialInNames N, PolynomialInNames D)> roots = [];
        private readonly Dictionary<char, Term> others = [];
        private readonly Stack<char> free = new("ABCDFGHJKLMNOPQRSTUVWYZabcdfghjklmnopqrstuvwyz".Reverse());
        private Term? t;
        // If t is a power of e, it is e^(w/unit), and e^(q w) is t^(q unit).
        private Term? w;
        private int unit = 1;

        /// <summary>Whether one of the limits was reached. Without them there may be an equation.</summary>
        public bool IsTooMuch { get; private set; }

        /// <summary>P and t, or null if there are none. If P is 0, nothing is known about t.</summary>
        public (Polynomial P, Term T)? Equation(Term T, Term c) => WithNames(T, c) is var (p, t) ? (p.At(_ => new(0, 1)), t) : null;

        /// <summary>The coefficients of P as terms, that of t^0 first, and t. The last one can be 0 for some numbers.</summary>
        public (List<Term> Coefficients, Term T)? WithLetters(Term T, Term c)
        {
            if (WithNames(T, c) is not var (p, t)) return null;
            var degree = p.Terms.Keys.Select(letters => letters.Count(letter => letter == PolynomialInNames.X)).DefaultIfEmpty().Max();
            return ([.. Enumerable.Range(0, degree + 1).Select(power => LeftOut.With(Given.TermOf(Given.Coefficient(p, PolynomialInNames.X, power)), letter => others[letter], []))], t);
        }

        /// <summary>A shorter term than one without x: e^3 for b (e^3/b). Where the first one has a value, the other has the same. Null if it is not found.</summary>
        public Term? Shorter(Term term)
        {
            if (HasX(term) || Read(term) is not var (n, d)) return null;
            // Where n/d has a value, d is not 0. So a letter that is in all terms of d is not 0 either.
            foreach (var letter in d.Letters)
                while (!n.IsZero && n.Terms.Concat(d.Terms).All(one => one.Key.Contains(letter))) (n, d) = (Given.Less(n, letter), Given.Less(d, letter));
            return !work.TooMuch && RootsWithLetters.Number(d) is { IsZero: false } k ? LeftOut.With(Given.TermOf(1 / k * n), letter => others[letter], []) : null;
        }

        // t is the x of P.
        private (PolynomialInNames P, Term T)? WithNames(Term T, Term c)
        {
            var exponents = LeftOut.Parts(T).OfType<Term.Exponential>().Where(HasX).Select(power => Split(power.A)).ToList();
            if (exponents.Count > 0)
            {
                w = exponents[0].Other;
                foreach (var (factor, _) in exponents.Where(one => one.Other == w))
                    if ((unit * factor).Denominator > MostUnit) return TooMuch();
                    else unit *= (int)(unit * factor).Denominator;
            }
            if (!CanBeRead(c) || Read(T - c) is not var (n, _) || t is null) return null;
            foreach (var (letter, above, below) in Enumerable.Reverse(roots)) n = Without(letter, above, below, n);
            return work.TooMuch ? TooMuch() : (n, t);
        }

        private (PolynomialInNames, Term)? TooMuch()
        {
            IsTooMuch = true;
            return null;
        }

        private PolynomialInNames Without(char s, PolynomialInNames above, PolynomialInNames below, PolynomialInNames n)
        {
            // How often s is in a term.
            static int Power(string letters, char s) => letters.Count(letter => letter == s);
            var most = n.Terms.Keys.Select(letters => Power(letters, s) / 2).DefaultIfEmpty().Max();
            PolynomialInNames[] parts = [0, 0];
            foreach (var (letters, c) in n.Terms)
            {
                var power = Power(letters, s);
                PolynomialInNames term = c;
                foreach (var letter in letters.Where(letter => letter != s)) term = work.Times(term, PolynomialInNames.Letter(letter));
                for (var k = 0; k < most; k++) term = work.Times(term, k < power / 2 ? above : below);
                parts[power % 2] = work.Plus(parts[power % 2], term);
            }
            var (a, b) = (parts[0], parts[1]);
            return b.IsZero ? a : work.Plus(work.Times(work.Times(a, a), below), work.Times(-1, work.Times(work.Times(b, b), above)));
        }

        // The rational factors of a product, and the rest of it: 2 and x ln(3) for 2 x ln(3).
        private static (Fraction Factor, Term Other) Split(Term term)
        {
            switch (term)
            {
                case Term.Constant(var value): return (value, 1);
                case Term.Product(var a, var b):
                    var ((p, u), (q, v)) = (Split(a), Split(b));
                    return (p * q, u is Term.Constant ? v : v is Term.Constant ? u : u * v);
                case Term.Logarithm(Term.Constant(var power)) when BaseOf(power) is var (k, one): return (k, Term.Ln(one));
                case Term.Quotient(var a, Term.Constant(var under)) when !under.IsZero:
                    var (r, rest) = Split(a);
                    return (r / under, rest);
                default: return (1, term);
            }
        }

        // k and b with b^k = q, such as 2 and 3 for 9, and -1 and 2 for 1/2. So 4^x is (2^x)^2. The numbers are small ones.
        private static (Fraction K, Fraction B)? BaseOf(Fraction q)
        {
            if (q.Sign > 0 && q.Numerator.IsOne && !q.Denominator.IsOne) return BaseOf(q.Denominator) is var (k, b) ? (-k, b) : (-1, q.Denominator);
            if (!q.Denominator.IsOne) return null;
            for (var b = 2; b * b <= q.Numerator && b < 100; b++)
                for (var (k, power) = (1, (BigInteger)b); power <= q.Numerator; k++, power *= b)
                    if (power == q.Numerator) return (k, b);
            return null;
        }

        // What has x in it can be read as t, if as nothing else. What has none has to be made of fractions and square roots.
        private bool CanBeRead(Term term) => withLetters || LeftOut.Parts(term) is var parts && (parts.Contains(Term.X) || parts.All(part => part is Term.Constant or Term.Sum or Term.Product or Term.Quotient or Term.SquareRoot));

        private (PolynomialInNames N, PolynomialInNames D)? Read(Term term) => known.TryGetValue(term, out var before) ? before : known[term] = New(term);

        private (PolynomialInNames N, PolynomialInNames D)? New(Term term)
        {
            switch (term)
            {
                case Term.Constant(var value): return (value, 1);
                case Term.Sum(var a, var b) when CanBeRead(a) && CanBeRead(b):
                    return Read(a) is var (n, d) && Read(b) is var (m, e) ? d.Equals(e) ? (work.Plus(n, m), d) : (work.Plus(work.Times(n, e), work.Times(m, d)), work.Times(d, e)) : null;
                case Term.Product(var a, var b) when CanBeRead(a) && CanBeRead(b):
                    return Read(a) is var (p, q) && Read(b) is var (r, s) ? (work.Times(p, r), work.Times(q, s)) : null;
                case Term.Quotient(var a, var b) when CanBeRead(a) && CanBeRead(b):
                    return Read(a) is var (f, g) && Read(b) is var (h, i) ? (work.Times(f, i), work.Times(g, h)) : null;
                case not (Term.Sum or Term.Product or Term.Quotient) when withLetters && !HasX(term):
                    if (others.FirstOrDefault(other => other.Value == term) is { Value: not null } same) return (PolynomialInNames.Letter(same.Key), 1);
                    if (!free.TryPop(out var name)) { IsTooMuch = true; return null; }
                    others[name] = term;
                    return (PolynomialInNames.Letter(name), 1);
                case Term.SquareRoot(var a) when !rootsAreFunctions && CanBeRead(a):
                    if (Read(a) is not var (above, below)) return null;
                    if (roots.Count == MostRoots || !free.TryPop(out var letter)) { IsTooMuch = true; return null; }
                    roots.Add((letter, above, below));
                    return (PolynomialInNames.Letter(roots[^1].Letter), 1);
                case Term.Exponential(var a) when Split(a) is var (factor, rest) && rest == w && (unit * factor).Denominator.IsOne:
                    if (BigInteger.Abs((unit * factor).Numerator) > Translation.HighestPower) { IsTooMuch = true; return null; }
                    if (!IsT(Term.Exp(new Fraction(1, unit) * rest))) return null;
                    PolynomialInNames power = Enumerable.Repeat(PolynomialInNames.Letter('x'), (int)BigInteger.Abs((unit * factor).Numerator)).Aggregate((PolynomialInNames)1, work.Times);
                    return factor.Sign < 0 ? (1, power) : (power, 1);
                default: return CanBeRead(term) && IsT(term) ? (PolynomialInNames.Letter('x'), 1) : null;
            }
        }

        private bool IsT(Term term) => (t ??= term) == term;
    }
}
