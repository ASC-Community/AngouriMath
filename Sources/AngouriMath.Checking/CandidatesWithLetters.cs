//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Kernel;
using static AngouriMath.Checking.Sort;

namespace AngouriMath.Checking;

public static partial class AnswerCheck
{
    /// <summary>A term that can be a solution. It is one only where all of the conditions hold.</summary>
    private sealed record CandidateWithLetters(Term Value, List<Condition> Needs);

    /// <summary>Finds all x for which T(x) = c is possible, as <see cref="Candidates"/> does, for a term T with x and other letters in it and a term c without x.</summary>
    /// <remarks>
    /// Theorem. Give each letter a number, so that both sides have a value and are equal. If the result is not null, x is the value of a candidate and all of its conditions hold, or it is in <see cref="Everywhere"/>.
    /// Proof, by one rule after another. Each says what a part a of T is for these numbers, and what else holds for them.
    /// - e^a = c: then c is above 0, and a = ln c. ln a = c: then a = e^c. |a| = c: then c is at least 0, and a is c or -c. |a| = |c|: then a is c or -c too. sqrt(a) = c: then c is at least 0, and a = c^2.
    /// - a b = 0: then a = 0 or b = 0.
    /// - sin a = c or cos a = c: then c is from -1 to 1. If this is never so, there is no such x. If it can be so, there is no list.
    /// - A polynomial equation c_n t^n + ... + c_0 = 0 for some t(x), see <see cref="InOneFunction"/>. If c_n is 0, it is one with a term less, down to c_0 = 0: then each x can be one. If c_n is not 0, then
    ///   for n = 1: t is -c_0/c_1. For n = 2: c_1^2 - 4 c_2 c_0 is at least 0, and t is one of the two known numbers.
    ///   For c_n t^n + c_0 = 0: let c = -c_0/c_n. If c is above 0, t is e^(ln(c)/n), or for an even n the same with a minus. If c is below 0, n is odd, and t is -e^(ln(-c)/n). If c is 0, t is 0. For n = 2 it is sqrt(c) or -sqrt(c).
    /// A condition that is not one about polynomials is left away. Then there can be more candidates, and not fewer.
    /// </remarks>
    private sealed class CandidatesWithLetters(Work work)
    {
        private const int Most = 50;
        private static readonly Condition Never = new(1, Signs.Zero);
        private readonly Dictionary<Term, Sort> known = new(ReferenceEqualityComparer.Instance);
        private int steps;

        /// <summary>Why there is no list.</summary>
        public string WhyNot { get; private set; } = "";

        /// <summary>Where each x can be a solution, as far as it is shown.</summary>
        public List<List<Condition>> Everywhere { get; } = [];

        public List<CandidateWithLetters>? Of(Term left, Term right) => !HasX(right) ? Where(left, right, []) : !HasX(left) ? Where(right, left, []) : Where(left - right, 0, []);

        private List<CandidateWithLetters>? No(string why)
        {
            if (WhyNot == "") WhyNot = why;
            return null;
        }

        private List<CandidateWithLetters>? Where(Term T, Term c, List<Condition> needs)
        {
            if (++steps > Most) return No("there are too many numbers that can be solutions");
            if (!HasX(T)) return No("x is not in it");
            if (Given.Of(needs, work) is null) return [];
            switch (T)
            {
                case Term.Variable: return [new(c, needs)];
                case Term.Exponential(var a): return Where(a, c is Term.Exponential(var same) ? same : Term.Ln(c), [.. needs, .. Need(c, Signs.Positive)]);
                case Term.Logarithm(var a): return Where(a, c is Term.Logarithm(var inside) ? inside : Term.Exp(c), needs);
                case Term.SquareRoot(Term.Product(var a, var b)) when a == b && c is Term.SquareRoot(Term.Product(var p, var q)) && p == q: return All([Where(a, p, needs), Where(a, Times(-1, p), needs)]);
                case Term.SquareRoot(Term.Product(var a, var b)) when a == b: return All([Where(a, c, [.. needs, .. Need(c, Signs.AtLeastZero)]), Where(a, Times(-1, c), [.. needs, .. Need(c, Signs.AtLeastZero)])]);
                case Term.SquareRoot(var a): return Where(a, Times(c, c), [.. needs, .. Need(c, Signs.AtLeastZero)]);
                case Term.Product(var a, var b) when c is Term.Constant { Value.IsZero: true } && HasX(a) && HasX(b): return All([Where(a, 0, needs), Where(b, 0, needs)]);
                case Term.Sine or Term.Cosine when Given.Of([.. needs, .. Need(1 - c, Signs.AtLeastZero), .. Need(1 + c, Signs.AtLeastZero)], work) is null: return [];
            }
            // The first one keeps |x| and sqrt(x) as they are, and then more is known about c.
            foreach (var one in new[] { new InOneFunction(withLetters: true, rootsAreFunctions: true), new InOneFunction(withLetters: true) })
                if (one.WithLetters(T, c) is var (coefficients, t) && t != T) return Roots(coefficients, t, needs);
                else if (one.IsTooMuch) return No("it is too much work to see whether it is a polynomial equation for one function of x");
            return No("it is not a polynomial equation for one function of x");
        }

        private static List<CandidateWithLetters>? All(IEnumerable<List<CandidateWithLetters>?> parts) => parts.ToList() is var all && all.Contains(null) ? null : [.. all.SelectMany(part => part!)];

        /// <summary>All x for which c[n] t(x)^n + ... + c[0] = 0.</summary>
        private List<CandidateWithLetters>? Roots(List<Term> c, Term t, List<Condition> needs)
        {
            if (Given.Of(needs, work) is null) return [];
            var (n, highest) = (c.Count - 1, c[^1]);
            if (n == 0)
            {
                Everywhere.AddRange((Places(highest, Signs.Zero) ?? [new(0, Signs.Zero)]).Select(zero => (List<Condition>)[.. needs, zero]).Where(place => Given.Of(place, work) is not null));
                return [];
            }
            // Without a condition if it is not known where the highest one is 0.
            var all = (Places(highest, Signs.Zero)?.Select(zero => new[] { zero }) ?? [[]]).Select(zero => Roots(c[..^1], t, [.. needs, .. zero])).ToList();
            needs = [.. needs, .. Need(highest, Signs.NotZero)];
            Term Over(Term a, Term b) => b == 1 ? a : a / b;
            if (n == 1) all.Add(Where(t, Over(Times(-1, c[0]), highest), needs));
            else if (c[0] is Term.Constant { Value.IsZero: true }) all.AddRange([Where(t, 0, needs), Roots(c[1..], t, needs)]);
            else if (c[1..^1].TrueForAll(one => one is Term.Constant { Value.IsZero: true }))
            {
                var power = Over(Times(-1, c[0]), highest);
                Term Root(Term a) => n == 2 ? Term.Sqrt(a) : Term.Exp(new Rational(1, n) * Term.Ln(a));
                all.Add(Where(t, Root(power), [.. needs, .. Need(power, n == 2 ? Signs.AtLeastZero : Signs.Positive)]));
                all.Add(n % 2 == 0 ? Where(t, Times(-1, Root(power)), [.. needs, .. Need(power, n == 2 ? Signs.AtLeastZero : Signs.Positive)]) : Where(t, Times(-1, Root(Times(-1, power))), [.. needs, .. Need(power, Signs.Negative)]));
                if (n > 2) all.AddRange((Places(power, Signs.Zero)?.Select(zero => new[] { zero }) ?? [[]]).Select(zero => Where(t, 0, [.. needs, .. zero])));
            }
            else if (n == 2)
            {
                var size = Times(c[1], c[1]) - Times(4, Times(c[2], c[0]));
                needs.AddRange(Need(size, Signs.AtLeastZero));
                foreach (var sign in new[] { 1, -1 }) all.Add(Where(t, Over(Times(-1, c[1]) + Times(sign, Term.Sqrt(size)), Times(2, c[2])), needs));
            }
            else return No($"it is a polynomial equation of degree {n} for one function of x");
            return All(all);
        }

        private static Term Times(Term a, Term b) => (a, b) switch { (Term.Constant(var p), Term.Constant(var q)) => p * q, (Term.Constant(var p), Term.Product(Term.Constant(var q), var c)) => Times(p * q, c), (Term.Constant { Value: var one }, _) when one == 1 => b, (_, Term.Constant { Value: var one }) when one == 1 => a, _ => a * b };

        // What holds if the term has one of these signs. It can be less than that.
        private List<Condition> Need(Term term, Signs signs) => Places(term, signs) switch { [] => [Never], [var one] => [one], _ => [] };

        /// <summary>Conditions of which one holds wherever the term has a value with one of these signs. Null if there is no such list. If it is empty, the term has none of these signs anywhere.</summary>
        public List<Condition>? Places(Term term, Signs signs)
        {
            var possible = SignsOf(term) & (Sort)signs;
            if (possible == None) return [];
            // Such as -sqrt(a) >= 0.
            if (possible == Zero) signs = Signs.Zero;
            switch (term)
            {
                // It has the sign of u - 1, and it has a value for u above 0 only.
                case Term.Logarithm(var u): return Places(u - 1, signs);
                case Term.SquareRoot(var a) when signs is Signs.Zero or Signs.Positive: return Places(a, signs);
                case Term.Product(var a, var b) when signs == Signs.Zero: return Places(a, signs) is { } one && Places(b, signs) is { } other ? [.. one.Concat(other).Distinct()] : null;
                case Term.Quotient(var a, _) when signs == Signs.Zero: return Places(a, signs);
                case Term.Product(var a, var b) when SignsOf(a) is Positive or Negative: return Places(b, SignsOf(a) == Positive ? signs : Given.Turned(signs));
                case Term.Product(var a, var b) when SignsOf(b) is Positive or Negative: return Places(a, SignsOf(b) == Positive ? signs : Given.Turned(signs));
                case Term.Quotient(var a, var b) when SignsOf(b) is Positive or Negative: return Places(a, SignsOf(b) == Positive ? signs : Given.Turned(signs));
            }
            if (Holes.AsFraction(term, work) is not var (p, q)) return null;
            return signs == Signs.Zero ? [.. Given.Factors(p, work).Distinct().Select(factor => new Condition(factor, signs))] : [new(signs == Signs.NotZero ? p : work.Times(p, q), signs)];
        }

        // The signs that the term can have, by those of its parts.
        private Sort SignsOf(Term term) => known.TryGetValue(term, out var signs) ? signs : known[term] = term switch
        {
            Term.Constant(var value) => value.Sign switch { < 0 => Negative, 0 => Zero, _ => Positive },
            Term.Exponential => Positive,
            Term.SquareRoot(var a) => SignsOf(a) & (Zero | Positive),
            Term.Product(var a, var b) when a == b => (SignsOf(a) & Zero) | (SignsOf(a) == Zero ? None : Positive),
            Term.Sum(var a, var b) => RealValues.All(SignsOf(a), SignsOf(b), RealValues.Sum),
            Term.Product(var a, var b) => RealValues.All(SignsOf(a), SignsOf(b), RealValues.Product),
            Term.Quotient(var a, var b) => RealValues.All(SignsOf(a), SignsOf(b) & ~Zero, RealValues.Product),
            _ => InBoth
        } & (LeftOut.Parts(term).Any(part => part is Term.Variable) ? InBoth : SignOf(term, work) switch { Sign.Negative => Negative, Sign.Zero => Zero, Sign.Positive => Positive, _ => InBoth });
    }
}
