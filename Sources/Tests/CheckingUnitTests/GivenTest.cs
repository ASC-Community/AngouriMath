//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Kernel;
using Xunit;

namespace AngouriMath.Checking.Tests;

/// <summary>Conditions on the letters, and the solution of the equations among them.</summary>
public class GivenTest
{
    private static Given? Of(string conditions)
    {
        Entity e = conditions;
        return Given.Of(RootsWithLetters.Read(e, new(new Translation("x", e, "a + b + c")))!.Holds);
    }

    [Theory]
    [InlineData("a * b = 0", "a = 0 | b = 0")]
    [InlineData("a * b = 0 and not b = 0", "b != 0 and a = 0")]
    [InlineData("a = b + 1 and b = 2", "a = b + 1 and b = 2")]
    // (a - b)^2 = 0
    [InlineData("a^2 - 2 * a * b + b^2 = 0", "a = b")]
    [InlineData("a^2 = 4", "a = -2 | a = 2")]
    [InlineData("a^2 = 4 and a > 0", "a = 2")]
    [InlineData("a^2 = a + 2 and b > a", "b > -1 and a = -1 | b > 2 and a = 2")]
    [InlineData("a^2 = 20", "a = -sqrt(20) | a = sqrt(20)")]
    [InlineData("a^2 = 20 and a > 4", "a = sqrt(20)")]
    // sqrt(20)^3 is about 89.4.
    [InlineData("a^2 = 20 and a^3 > 90", "")]
    [InlineData("a^2 = 20 and a^3 > 89", "a = sqrt(20)")]
    // The second one is known from the first, or is about another letter.
    [InlineData("a^2 = 2 and a^3 = 2 * a", "a = -sqrt(2) | a = sqrt(2)")]
    [InlineData("a^2 = 2 and a = b", "a = b and b = -sqrt(2) | a = b and b = sqrt(2)")]
    [InlineData("a^2 = 2 and a * b = 0", "b = 0 and a = -sqrt(2) | b = 0 and a = sqrt(2)")]
    [InlineData("a^2 = 2 and b^2 = 3 and b > 0", "a = -sqrt(2) and b = sqrt(3) | a = sqrt(2) and b = sqrt(3)")]
    [InlineData("a^2 - 2 * a * b + b^2 = 3", "a = b - sqrt(3) | a = b + sqrt(3)")]
    [InlineData("a^2 - 2 * a * b + b^2 = 3 and b = 1", "b = 1 and a = 1 - sqrt(3) | b = 1 and a = 1 + sqrt(3)")]
    [InlineData("a^2 = 2 and a * b = 1", "not solved")]
    [InlineData("a^2 = 4 * b^2 and b > 1", "b > 1 and a = -2*b | b > 1 and a = 2*b")]
    [InlineData("a^2 = b", "b = a^2")]
    [InlineData("a^2 + a * b + b^2 = 1", "not solved")]
    [InlineData("a^2 = b^3", "not solved")]
    [InlineData("a^3 + a^2 = 4", "not solved")]
    // a = 0 or b = -1
    [InlineData("a * b + a = 0 and not a = 0", "a != 0 and b = -1")]
    // (a - 1)^2 = 2
    [InlineData("a^2 - 2 * a - 1 = 0", "a = 1 - sqrt(2) | a = 1 + sqrt(2)")]
    // Which one is right depends on b, so both stay.
    [InlineData("a^2 = 20 and b > a", "a < b and a = -sqrt(20) | a < b and a = sqrt(20)")]
    [InlineData("a^2 = 20 and b < a", "a > b and a = -sqrt(20) | a > b and a = sqrt(20)")]
    // With a = b + 1 it is b^2 + b + 1, which is always above 0.
    [InlineData("a = b + 1 and a * b + 1 > 0", "b^2 + b + 1 > 0 and a = b + 1")]
    [InlineData("a = b + 1 and a * b + 1 < 0", "")]
    [InlineData("a^5 = a + 1", "not solved")]
    // This is too much work. Then it must not be said that there are no such numbers.
    [InlineData("a = b + c + d + g + h + k + m + n and a^16 + b > 1", "not solved")]
    public void Ways(string conditions, string ways)
        => Assert.Equal(ways, Of(conditions)!.Ways() is { } all ? string.Join(" | ", all.Select(way => way.Text)) : "not solved");

    [Theory]
    [InlineData("a^2 < 0")]
    [InlineData("a^2 + 1 = 0")]
    [InlineData("a > 0 and -2 * a > 0")]
    [InlineData("a > 0 and b > 0 and a * b < 0")]
    [InlineData("2 * a * b > a^2 + b^2")]
    [InlineData("a > 0 and b > 0 and c > 0 and k > 0 and a * b * c * k < 0")]
    // By the ends of the letters, by an equation in the other condition, and by a discriminant.
    [InlineData("a > 2 and a < 1")]
    [InlineData("a^2 = 2 and a^4 = 5")]
    [InlineData("a > 1 and b > 1 and a * b = 1")]
    [InlineData("a < -1 and b < -1 and a * b = 1")]
    [InlineData("a^2 > 4 and a^2 + b^2 = 2")]
    [InlineData("a * b = 1 and not a^2 * b^2 - 2 * a * b + 1 = 0")]
    [InlineData("a^2 - a * b + b^2 = 0 and not b = 0")]
    [InlineData("a^2 - a * b + b^2 < 0 and not b = 0")]
    [InlineData("-a^2 + a * b - b^2 > 0")]
    [InlineData("a^2 - 2 * a * b + b^2 + c < 0 and c >= 0")]
    // The kernel is asked for these. One without x is decided before, when it is read.
    [InlineData("x^2 + b^2 + c^2 - x * b - b * c - c * x < 0")]
    [InlineData("x^2 * b^2 - x * b + 1 < 0")]
    public void Never(string conditions) => Assert.Null(Of(conditions));

    /// <summary>Random conditions at many points, compared with what fractions say.</summary>
    [Fact]
    public void RandomConditions()
    {
        (string Text, Func<Rational, Rational, Rational, Rational> Of)[] parts =
        [
            ("a", (a, _, _) => a), ("b", (_, b, _) => b), ("(-2) * a", (a, _, _) => -2 * a), ("a - b", (a, b, _) => a - b), ("b - 1", (_, b, _) => b - 1), ("3 - 2 * a", (a, _, _) => 3 - 2 * a), ("a * b", (a, b, _) => a * b),
            ("a * b * c", (a, b, c) => a * b * c), ("a^2", (a, _, _) => a * a), ("(-3) * b^3", (_, b, _) => -3 * b * b * b), ("a^2 - 4", (a, _, _) => a * a - 4), ("a^2 - a - 2", (a, _, _) => a * a - a - 2),
            ("4 * b^2 - 1", (_, b, _) => 4 * b * b - 1), ("a^2 + b^2 - 2 * a * b", (a, b, _) => (a - b) * (a - b)), ("a^2 + 1", (a, _, _) => a * a + 1), ("a * b + c", (a, b, c) => a * b + c), ("c - a^2", (a, _, c) => c - a * a), ("c + 2 * b", (_, b, c) => c + 2 * b)
        ];
        (string Text, Func<int, bool> Holds)[] relations = [("=", sign => sign == 0), ("=", sign => sign == 0), (">", sign => sign > 0), (">=", sign => sign >= 0), ("<", sign => sign < 0), ("<=", sign => sign <= 0)];
        Rational[] numbers = [-4, -2, -1, new(-1, 2), 0, new(1, 2), 1, 2, 4];
        var points = numbers.SelectMany(a => numbers.SelectMany(b => numbers.Select(c => (a, b, c)))).ToList();
        var (random, solved) = (new Random(1), 0);
        for (var run = 0; run < 400; run++)
        {
            var all = Enumerable.Range(0, random.Next(1, 4)).Select(_ => (Part: parts[random.Next(parts.Length)], Relation: relations[random.Next(relations.Length)])).ToList();
            var text = string.Join(" and ", all.Select(one => $"{one.Part.Text} {one.Relation.Text} 0"));
            var given = Of(text);
            var ways = given?.Ways();
            if (ways is not null) solved++;
            foreach (var (a, b, c) in points)
            {
                Rational At(char letter) => letter switch { 'a' => a, 'b' => b, _ => c };
                Rational ValueOf(PolynomialInNames g) => g.At(letter => new(At(letter))).At(0);
                bool HoldsHere(IEnumerable<Condition> conditions) => conditions.All(one => ValueOf(one.Polynomial).Sign is var sign && one.Signs.HasFlag(sign < 0 ? Signs.Negative : sign == 0 ? Signs.Zero : Signs.Positive));
                var holds = all.TrueForAll(one => one.Relation.Holds(one.Part.Of(a, b, c).Sign));
                var where = $"{text} at a = {a}, b = {b}, c = {c}";
                if (given is null) { Assert.False(holds, where); continue; }
                Assert.True(given.Hold(At) == holds, where);
                if (!holds) continue;
                Assert.True(given.CanHold(letter => (Sort)(At(letter).Sign < 0 ? Signs.Negative : At(letter).IsZero ? Signs.Zero : Signs.Positive)), where);
                // The numbers are in one of the ways, and no way has other numbers.
                if (ways is not null) Assert.Contains(ways, IsHere);
                bool IsHere(Given.Way way) => HoldsHere(way.Others) && way.Values.TrueForAll(one => Number(way.Put(Term.Letter(one.Letter)), At) == At(one.Letter));
            }
        }
        Assert.True(solved > 200, $"{solved}");
    }

    // The value of a term, for whole powers and no functions. A letter that a way has a value for must not be in it any more.
    private static Rational Number(Term term, Func<char, Rational> at) => ((Entity)$"{term}").Substitute("a", $"({at('a')})").Substitute("b", $"({at('b')})").Substitute("c", $"({at('c')})").Evaled is Entity.Number.Rational q ? Translation.FractionOf(q.ERational) : throw new InvalidOperationException($"{term}");

    /// <summary>The sign of a part of an entity, where the conditions say it.</summary>
    [Theory]
    [InlineData("20 - a^2 > 0", "20 - a^2", ">")]
    [InlineData("20 - a^2 > 0", "a^2 - 20", "<")]
    [InlineData("20 - a^2 >= 0", "2 * a^2 - 40", "<=")]
    [InlineData("not a = b", "3 * (b - a)", "!=")]
    public void SignOfAPart(string condition, string part, string signs)
        => Assert.Equal(signs switch { ">" => Sort.Positive, "<" => Sort.Negative, "<=" => Sort.Negative | Sort.Zero, _ => Sort.Negative | Sort.Positive }, Of(condition)!.SignsOf(part, new Translation("x", condition, part)));

    [Theory]
    [InlineData("20 - a^2 > 0", "21 - a^2")]
    [InlineData("a > b", "(a - b) / b")]
    public void NothingIsKnown(string condition, string part) => Assert.Null(Of(condition)!.SignsOf(part, new Translation("x", condition, part)));
}
