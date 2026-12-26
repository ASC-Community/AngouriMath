//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Core;
using AngouriMath.Extensions;
using AngouriMath.Kernel;
using Xunit;
using Xunit.Abstractions;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Number;
using Fraction = AngouriMath.Kernel.Rational;
using Rational = AngouriMath.Entity.Number.Rational;

namespace AngouriMath.Checking.Tests;

/// <summary>Rule 3 of <see cref="RootTranslation"/>, against the engine's own values, and claims about roots against roots that are known.</summary>
public class RootsTest(ITestOutputHelper output)
{
    private static readonly string[] Leaves = ["a", "b", "0", "1", "-1", "2", "-3", "1/2", "sqrt(2)", "sqrt(8)", "sqrt(-2)", "sqrt(-3)", "sqrt(1/2)", "i", "2 - i"];
    // Two different roots are refused, so the roots in one number are of the same s.
    private static readonly string[] OfRoot = ["sqrt(s)", "sqrt(4 * s)", "sqrt(s / 9)", "1 / sqrt(s)", "sqrt(1 / s)", "s^(-1/2)", "s^(3/2)", "sqrt(s * b / b)", "sqrt(s * (a - 1) / (4 * a - 4))"];
    private static readonly string[] OfTwo = ["u + v", "u - v", "u * v", "u * v", "u / v", "u + v", "-u", "sqrt(u)", "u^2", "u^(-1)", "u^(-2)", "u^3", "u / u", "u - u"];
    private static readonly Fraction[] Numbers = [0, 0, 1, -1, 2, -2, 3, -4, 9, new(1, 2), new(-1, 3), new(9, 4)];

    private static Entity In(string text, Entity u, Entity v) => text.ToEntity().Replace(node => node is Variable { Name: "u" or "s" } ? u : node is Variable { Name: "v" } ? v : node);

    private static Entity Next(Random random, int depth, Entity s)
        => depth == 0 || random.Next(8) == 0 ? random.Next(2) == 0 ? In(OfRoot[random.Next(OfRoot.Length)], s, 0) : Leaves[random.Next(Leaves.Length)].ToEntity()
         : In(OfTwo[random.Next(OfTwo.Length)], Next(random, depth - 1, s), Next(random, depth - 1, s));

    private static Entity With(Entity e, IReadOnlyDictionary<string, Fraction> point)
        => point.Aggregate(e, (all, pair) => all.Substitute(pair.Key, Rational.Create(PeterO.Numbers.ERational.FromString(pair.Value.ToString()))));

    private static double Near(Fraction q) => (double)q.Numerator / (double)q.Denominator;

    // More of them, or others, with these two variables.
    private static int Setting(string name, int otherwise) => int.TryParse(Environment.GetEnvironmentVariable(name), out var value) ? value : otherwise;

    private List<string> Broken(int compositions, int seed, Func<Entity, Entity> change)
    {
        using var overTheReals = MathS.Settings.Codomain.Set(Domain.Real);
        var (random, broken, equal, outside, refused) = (new Random(seed), new List<string>(), 0, 0, 0);
        for (var k = 0; k < compositions; k++)
        {
            var e = Next(random, 1 + k % 4, In(new[] { "a", "a + b", "a * b", "b / a", "a^2 - b", "1 - a" }[random.Next(6)], 0, 0));
            var translation = new Translation("x", e, "a + b");
            if (new RootTranslation(translation).Of(change(e)) is not { } root) { refused++; continue; }
            for (var j = 0; j < 4; j++)
            {
                var point = new[] { "a", "b" }.ToDictionary(name => name, _ => Numbers[random.Next(Numbers.Length)]);
                Fraction At(PolynomialInNames g) => g.At(letter => new(point[letter.ToString()])).At(0);
                var (c, m, r, t, q) = (At(root.Center), At(root.Factor), At(root.Radicand), At(root.Under), At(root.Below));
                if (q.IsZero || t.IsZero || !root.Factor.IsZero && (r / t).Sign < 0) { outside++; continue; }
                var expected = (Near(c) + (root.Factor.IsZero ? 0 : Near(m) * Math.Sqrt(Near(r / t)))) / Near(q);
                equal++;
                if (With(e, point).Evaled is Real { IsFinite: true } value && Math.Abs((double)value - expected) <= 1e-7 * Math.Max(1, Math.Abs(Near(c / q)) + Math.Abs(expected))) continue;
                broken.Add($"{e} at a = {point["a"]}, b = {point["b"]}: engine {With(e, point).Evaled}, {root} is {expected}");
            }
        }
        output.WriteLine($"{compositions} compositions: {equal} equal values, {outside} points without a value by the rule, {refused} refused, {broken.Count} broken");
        foreach (var one in broken.Take(20)) output.WriteLine(one);
        return broken;
    }

    [Fact]
    public void Rule3Holds() => Assert.Empty(Broken(Setting("CHECKING_COMPOSITIONS", 3000), Setting("CHECKING_SEED", 1), e => e));

    [Theory]
    [InlineData("a/a is 1")]
    [InlineData("u - v is v - u")]
    [InlineData("1/u is u")]
    [InlineData("sqrt(-2) is sqrt(2)")]
    public void AnErrorInRule3IsSeen(string error) => Assert.NotEmpty(Broken(1000, 1, e => e.Replace(node => (error, node) switch
    {
        ("a/a is 1", Divf(var u, var v)) when u == v => 1,
        ("u - v is v - u", Minusf(var u, var v)) => v - u,
        ("1/u is u", Powf(var u, Integer(-1))) => u,
        ("sqrt(-2) is sqrt(2)", Powf(Integer(-2), var half)) => new Powf(2, half),
        _ => node
    })));

    /// <summary>A factor of a polynomial, the roots that an answer can have for it, and its real roots for some numbers. The roots are null if every x is one.</summary>
    private sealed record Factor(string Text, string[] Answer, Func<Fraction, Fraction, double[]?> Roots);

    private static double[]? Quadratic(Fraction p, Fraction q, Fraction r)
        => p.IsZero ? q.IsZero ? r.IsZero ? null : [] : [Near(-r / q)] : Near(q * q - 4 * p * r) is var d && d < 0 ? [] : [(-Near(q) - Math.Sqrt(d)) / (2 * Near(p)), (-Near(q) + Math.Sqrt(d)) / (2 * Near(p))];

    private static readonly Factor[] Factors =
    [
        new("(x - 1)", ["1"], (a, b) => Quadratic(0, 1, -1)),
        new("(2 * x + 3)", ["-3/2"], (a, b) => Quadratic(0, 2, 3)),
        new("(x^2 - 2)", ["sqrt(2)", "-sqrt(2)"], (a, b) => Quadratic(1, 0, -2)),
        new("(x^2 + x + 1)", [], (a, b) => []),
        new("(x - a)", ["a"], (a, b) => Quadratic(0, 1, -a)),
        new("(a * x - b)", ["b/a"], (a, b) => Quadratic(0, a, -b)),
        new("(x * (a - 1) + b)", ["b/(1 - a)"], (a, b) => Quadratic(0, a - 1, b)),
        new("(x^2 - a)", ["sqrt(a) provided a >= 0", "-sqrt(a) provided a >= 0"], (a, b) => Quadratic(1, 0, -a)),
        new("(x^2 - a)", ["sqrt(a)", "-sqrt(a)"], (a, b) => Quadratic(1, 0, -a)),
        new("(x^2 - a)", ["sqrt(a) provided a > 0", "-sqrt(a) provided a > 0"], (a, b) => Quadratic(1, 0, -a)),
        new("(x^2 + b)", ["sqrt(-b) provided not b > 0", "-sqrt(-b) provided not b > 0"], (a, b) => Quadratic(1, 0, b)),
        new("(x^2 + b)", ["sqrt(-b) provided b <= 0", "-sqrt(-b) provided b < 0"], (a, b) => Quadratic(1, 0, b)),
        new("(x^2 + b^2)", ["0 provided b = 0"], (a, b) => Quadratic(1, 0, b * b)),
        new("(x - a)", ["a provided a >= 0 and b > 0", "a provided b <= 0"], (a, b) => Quadratic(0, 1, -a)),
        new("(x^2 - a^2 - b^2)", ["sqrt(a^2 + b^2) provided a^2 + b^2 >= 0", "-sqrt(a^2 + b^2) provided a^2 + b^2 >= 0"], (a, b) => Quadratic(1, 0, -a * a - b * b)),
        new("(x/a - b)", ["b/(1/a)"], (a, b) => a.IsZero ? null : Quadratic(0, 1, -a * b)),
        new("(a * x^2 - b)", ["sqrt(b/a) provided b/a >= 0", "-sqrt(b/a) provided b/a >= 0"], (a, b) => Quadratic(a, 0, -b)),
        new("(x^2 + a * x + b)", ["(-a - sqrt(a^2 - 4 * b))/2 provided a^2 - 4 * b >= 0", "(-a + sqrt(a^2 - 4 * b))/2 provided a^2 - 4 * b >= 0"], (a, b) => Quadratic(1, a, b)),
        new("(a * x^2 + x + b)", ["(-1 - sqrt(1 - 4 * a * b))/(2 * a) provided 1 - 4 * a * b >= 0", "(-1 + sqrt(1 - 4 * a * b))/(2 * a) provided 1 - 4 * a * b >= 0"], (a, b) => Quadratic(a, 1, b)),
        new("(x^2 + a^2 + 1)", [], (a, b) => [])
    ];

    /// <summary>Right and wrong answers. What is proved has to be right for all numbers that are not left out, and what is refuted has to be wrong for some numbers.</summary>
    [Fact]
    public void WhatIsProvedAgreesWithTheRoots()
    {
        using var overTheReals = MathS.Settings.Codomain.Set(Domain.Real);
        var (random, counts, broken) = (new Random(Setting("CHECKING_SEED", 1)), new Dictionary<CheckStatus, int>(), new List<string>());
        for (var k = 0; k < Setting("CHECKING_COMPOSITIONS", 3000) / 5; k++)
        {
            var factors = Enumerable.Range(0, 1 + random.Next(3)).Select(_ => Factors[random.Next(Factors.Length)]).ToList();
            var answer = factors.SelectMany(factor => factor.Answer).Distinct().ToList();
            if (random.Next(4) == 0 && answer.Count > 0) answer.RemoveAt(random.Next(answer.Count));
            if (random.Next(5) == 0) answer.Add(new[] { "0", "7", "-a", "a * b", "sqrt(3)", "0 provided a = 0" }[random.Next(6)]);
            var polynomial = string.Join(" * ", factors.Select(factor => factor.Text));
            Entity set = new Set.FiniteSet(answer.Select(e => e.ToEntity()));
            var result = AnswerCheck.AreAllRealRoots(new Equalsf(polynomial.ToEntity(), 0), "x", set);
            counts[result.Status] = counts.GetValueOrDefault(result.Status) + 1;
            if (result.Status == CheckStatus.NotChecked) continue;
            var isWrong = false;
            foreach (var (a, b) in Numbers.Distinct().SelectMany(a => Numbers.Distinct().Select(b => (a, b))))
            {
                var point = new Dictionary<string, Fraction> { ["a"] = a, ["b"] = b };
                if (result.LeftOut.Any(part => With(part[..part.IndexOf(": ", StringComparison.Ordinal)].Replace("!=", "<>").ToEntity(), point).Evaled is not Entity.Boolean { } holds || (bool)holds)) continue;
                var all = factors.Select(factor => factor.Roots(a, b)).ToList();
                var given = answer.Select(e => With(e.ToEntity(), point).Evaled).ToList();
                // A number that has no value for the engine is not in the set, and one whose condition does not hold is not either.
                var numbers = given.OfType<Real>().Where(number => number.IsFinite).Select(number => (double)number).ToList();
                var isRight = all.All(roots => roots is not null) && AreSame(numbers, [.. all.SelectMany(roots => roots!)]) && !given.Any(e => e is Complex and not Real);
                isWrong |= !isRight;
                if (!isRight && result.Status is CheckStatus.Proved or CheckStatus.ProvedInPart && !isRight) broken.Add($"{result.Status}, but wrong for a = {a}, b = {b}: {polynomial} = 0, {set}: {string.Join(" | ", result.LeftOut)}");
            }
            if (result.Status == CheckStatus.Refuted && !isWrong) broken.Add($"refuted, and right at all points: {polynomial} = 0, {set}: {result.Reason}");
        }
        output.WriteLine(string.Join(", ", counts.Select(pair => $"{pair.Key}: {pair.Value}")) + $"; broken: {broken.Count}");
        foreach (var one in broken.Take(20)) output.WriteLine(one);
        Assert.Empty(broken);

        static bool AreSame(List<double> one, List<double> other) => one.All(a => other.Any(b => Math.Abs(a - b) < 1e-9)) && other.All(a => one.Any(b => Math.Abs(a - b) < 1e-9));
    }

    private static Checked Roots(string equation, string answer) => AnswerCheck.AreAllRealRoots(equation.ToEntity(), "x", answer.ToEntity());

    [Theory]
    [InlineData("x^2 = 2", "{ sqrt(2), -sqrt(2) }", "the real roots of x^2 - 2 = 0 are exactly: 0 + sqrt(2); 0 - sqrt(2)")]
    [InlineData("x^2 + 1 = 0", "{ }", "x^2 + 1 = 0 has no real roots")]
    [InlineData("x^4 - 10x^2 + 1 = 0", "{ sqrt(3) - sqrt(2), sqrt(2) - sqrt(3), sqrt(2) + sqrt(3), -sqrt(2) - sqrt(3) }", "the real roots of x^4 - 10*x^2 + 1 = 0 are exactly: sqrt(3) - sqrt(2); sqrt(2) - sqrt(3); sqrt(2) + sqrt(3); -sqrt(2) - sqrt(3)")]
    [InlineData("x^5 - x - 1 = 0", "{ 1.1673039782614186842560458998548 }", "the real roots of x^5 - x - 1 = 0 are exactly: one between 1.167303978144 and 1.167303978379")]
    [InlineData("x^3 = 2", "{ 2^(1/3) }", "the real roots of x^3 - 2 = 0 are exactly: exp(1/3*ln(2))")]
    [InlineData("(x-a)*(x-b) = 0", "{ a, b }", "for all real a, b, the real roots of x^2 - a*x - b*x + a*b = 0 are exactly: a; b")]
    [InlineData("x^2 = a", "{ sqrt(a) provided a >= 0, -sqrt(a) provided a >= 0 }", "for all real a with a >= 0, the real roots of x^2 - a = 0 are exactly: sqrt(a); -sqrt(a); and for all real a with a < 0, x^2 - a = 0 has no real roots")]
    [InlineData("(x^2 + b^2) * (x - a) = 0", "{ a, 0 provided b = 0 }", "for all real a, b with b = 0, the real roots of x^3 - a*x^2 + b^2*x - a*b^2 = 0 are exactly: a; 0; and for all real a, b with b != 0, the real roots of x^3 - a*x^2 + b^2*x - a*b^2 = 0 are exactly: a")]
    [InlineData("x^2 + a^2 + b^2 = 0", "{ 0 provided a = 0 and b = 0 }", "for all real a, b with a = 0 and b = 0, the real roots of x^2 + a^2 + b^2 = 0 are exactly: 0; and for all real a, b with a != 0, x^2 + a^2 + b^2 = 0 has no real roots; and for all real a, b with a = 0 and b != 0, x^2 + a^2 + b^2 = 0 has no real roots")]
    // Not both a >= 0 and -a > 0, so there are two cases and not four.
    [InlineData("x = a", "{ a provided a >= 0, a provided -a > 0 }", "for all real a with a >= 0, the real roots of x - a = 0 are exactly: a; and for all real a with a < 0, the real roots of x - a = 0 are exactly: a")]
    [InlineData("x^2 = a^2 + b^2", "{ sqrt(a^2 + b^2) provided a^2 + b^2 >= 0, -sqrt(a^2 + b^2) provided a^2 + b^2 >= 0 }", "for all real a, b, the real roots of x^2 - a^2 - b^2 = 0 are exactly: sqrt(a^2 + b^2); -sqrt(a^2 + b^2)")]
    [InlineData("x^2 = 2", "{ 1.4142135623730950488, -1.4142135623730950488 }", "the real roots of x^2 - 2 = 0 are exactly: one between 1.414213562231 and 1.414213562515; one between -1.414213562515 and -1.414213562231")]
    [InlineData("(x^2 - 2) * (x^3 - x - 1) = 0", "{ sqrt(2), -sqrt(2), 1.3247179572447460259609 }", "the real roots of x^5 - 3*x^3 - x^2 + 2*x + 2 = 0 are exactly: 0 + sqrt(2); 0 - sqrt(2); one between 1.324717957112 and 1.324717957378")]
    [InlineData("x^2 = 2 * 10^20", "{ 14142135623.730950488, -14142135623.730950488 }", "the real roots of x^2 - 200000000000000000000 = 0 are exactly: one between 14142135622.31 and 14142135625.15; one between -14142135625.15 and -14142135622.31")]
    [InlineData("x^3 = 2 * 10^(-30)", "{ 0.000000000125992104989487316476721 }", "the real roots of x^3 - 1/500000000000000000000000000000 = 0 are exactly: one between 0.0000000001259921049768 and 0.0000000001259921050021")]
    [InlineData("x^2 = 2 * 10^40", "{ 141421356237309504880.16887242096980785, -141421356237309504880.16887242096980785 }", "the real roots of x^2 - 20000000000000000000000000000000000000000 = 0 are exactly: one between 141421356223100000000 and 141421356251500000000; one between -141421356251500000000 and -141421356223100000000")]
    [InlineData("x^3 - x^2 = 0", "{ 0 * 2^(1/3), 1 }", "the real roots of x^3 - x^2 = 0 are exactly: 0*exp(1/3*ln(2)); 1")]
    // These codomains change nothing for real numbers.
    [InlineData("domain(x, RR) = domain(a + 1, CC)", "{ domain(domain(a, RR) + 1, Any) }", "for all real a, the real roots of x - a - 1 = 0 are exactly: a + 1")]
    [InlineData("x + b = 0", "{ -1 provided b = 1, -b provided not b = 1 }", "for all real b with b - 1 = 0, the real roots of x + b = 0 are exactly: -1; and for all real b with b - 1 != 0, the real roots of x + b = 0 are exactly: -b")]
    [InlineData("x^2 + 1 = 0", "{ 0 provided 1 > 2 }", "x^2 + 1 = 0 has no real roots")]
    [InlineData("x + a = 0", "{ i * i * a }", "for all real a, the real roots of x + a = 0 are exactly: -a")]
    // All four cases, though ten pairs of conditions cannot hold together.
    [InlineData("x = 1", "{ 1 provided a > 0, 1 provided not a > 0, 1 provided a^2 + b^2 + 1 > 0 and a > 0, 1 provided not -b^2 - 1 < 0 }", "for all real a, b with a > 0, the real roots of x - 1 = 0 are exactly: 1; and for all real a, b with a <= 0, the real roots of x - 1 = 0 are exactly: 1")]
    [InlineData("x = 1", "{ 0 provided not a^2 + 1 > 0, 1 }", "for all real a, the real roots of x - 1 = 0 are exactly: 1")]
    [InlineData("x = a", "{ 1 provided a = 1, 2 provided a = 2, a provided not a = 1 and not a = 2 }", "")]
    [InlineData("x = 1/10^200", "{ 10^(-200) }", "")]
    [InlineData("x_1 = x", "{ x_1 }", "for all real a, the real roots of -x + a = 0 are exactly: a. Here a stands for x_1")]
    public void Proved(string equation, string answer, string claim)
    {
        var result = Roots(equation, answer);
        Assert.Equal((CheckStatus.Proved, "", claim == "" ? result.Claim : claim), (result.Status, result.Reason, result.Claim));
        Assert.Empty(result.LeftOut);
    }

    [Theory]
    [InlineData("a * x = b", "{ b / a }", "a = 0: a is the highest coefficient of a*x - b")]
    [InlineData("a * (x^2 - 3) = 0", "{ sqrt(3), -sqrt(3) }", "a = 0: a is the highest coefficient of a*x^2 - 3*a")]
    [InlineData("a*x^2 + b*x + c = 0", "{ (-b - sqrt(b^2 - 4*a*c))/(2*a) provided b^2 - 4*a*c >= 0, (-b + sqrt(b^2 - 4*a*c))/(2*a) provided b^2 - 4*a*c >= 0 }", "a = 0: a is the highest coefficient of a*x^2 + b*x + c")]
    [InlineData("x^2 = a", "{ sqrt(a), -sqrt(a) }", "a < 0: sqrt(a) is not a real number")]
    // The number has no value for a = 0, though the equation has the root 0 there.
    [InlineData("x = a", "{ a^2 / a }", "a = 0: a^2/a has no value")]
    [InlineData("x = a", "{ 1/(1/a) }", "a = 0: a^2/a has no value")]
    [InlineData("a^2 * x^2 = b", "{ sqrt(b/a^2) provided b/a^2 >= 0, -sqrt(b/a^2) provided b/a^2 >= 0 }", "a^2 = 0: a condition in the answer has no value")]
    [InlineData("(x^2 - a) * (x^2 - b) * (x^2 - c) * (x^2 - k) = 0", "{ sqrt(a) provided a >= 0, -sqrt(a) provided a >= 0, sqrt(b) provided b >= 0, -sqrt(b) provided b >= 0, sqrt(c) provided c >= 0, -sqrt(c) provided c >= 0, sqrt(k) provided k >= 0, -sqrt(k) provided k >= 0 }",
        "not (a >= 0) or not (b >= 0) or not (c >= 0) or not (k >= 0): it is not shown which roots there are")]
    // There are 2^10 cases.
    [InlineData("x = 1", "{ 1 provided a = 0, 1 provided b = 0, 1 provided c = 0, 1 provided f = 0, 1 provided g = 0, 1 provided h = 0, 1 provided j = 0, 1 provided k = 0, 1 provided m = 0, 1 provided n = 0 }",
        "not (a = 0) or not (b = 0) or not (c = 0) or not (f = 0) or not (g = 0) or not (h = 0) or not (j = 0) or not (k = 0) or not (m = 0) or not (n = 0): it is not shown which roots there are")]
    [InlineData("x^2 = 4 * b", "{ sqrt(b) + sqrt(b * a / a) provided b >= 0, -sqrt(b) - sqrt(b * a / a) provided b >= 0 }", "a = 0: (2*a)*sqrt(b)/a has no value")]
    [InlineData("x^2 + b^2 = 0", "{ 0 provided b = 0 and b/a = 0 }", "a = 0: a condition in the answer has no value")]
    [InlineData("a * x = b", "{ a * b / a^2 }", "a = 0: a is the highest coefficient of a*x - b")]
    // That a is not 0 follows from a^2, so it is not said too.
    [InlineData("(a * x - 1) * (x^2 - b) = 0", "{ a / a^2, sqrt(b), -sqrt(b) }", "a^2 = 0: a/(a^2) has no value | b < 0: sqrt(b) is not a real number")]
    [InlineData("x/a = b", "{ b / (1/a) }", "a = 0: the equation has no value")]
    // What is proved is said by its name, and not as an interval, also next to a number that only the engine knows.
    [InlineData("x^4 + 2*x = 0", "{ 0, (-2)^(1/3) }", "whether the other one is (-2) ^ (1/3): only the engine says so", "the real roots of x^4 + 2*x = 0 are exactly: 0; one between -1.259921050021 and -1.259921049768")]
    [InlineData("(x^3 + 2) * (x^3 + 3) * (x^2 - 2) = 0", "{ (-2)^(1/3), sqrt(2), (-3)^(1/3), -sqrt(2) }", "whether the other ones are (-2) ^ (1/3); (-3) ^ (1/3): only the engine says so",
        "the real roots of x^8 - 2*x^6 + 5*x^5 - 10*x^3 + 6*x^2 - 12 = 0 are exactly: 0 + sqrt(2); 0 - sqrt(2); one between -1.259921050021 and -1.259921049768; one between -1.442249570452 and -1.442249570163")]
    public void ProvedInPart(string equation, string answer, string leftOut, string? claim = null)
    {
        var result = Roots(equation, answer);
        Assert.Equal((CheckStatus.ProvedInPart, "", leftOut), (result.Status, result.Reason, string.Join(" | ", result.LeftOut)));
        if (claim is not null) Assert.Equal(claim, result.Claim);
    }

    [Theory]
    [InlineData("x^2 = 2", "{ sqrt(2) }", "there are 2 different real roots, and 1 are given")]
    [InlineData("x^2 = 2", "{ sqrt(2), -sqrt(2), 1 }", "1 is not a root")]
    [InlineData("x^3 = 2", "{ 1.26 }", "63/50 is not a root")]
    [InlineData("x^3 = 2", "{ 3^(1/3) }", "exp(1/3*ln(3)) is not a root")]
    // Of these two one is a root, and the other is not, though it is as close as 10^(-40).
    [InlineData("x^3 = 2", "{ 2^(1/3), 2^(1/3) + 10^(-40) }", "exp(1/3*ln(2)) + 1/10000000000000000000000000000000000000000 is not a root")]
    [InlineData("x^5 - x - 1 = 0", "{ 1.167303979261418684256 }", "")]
    // 10 digits are asked of a small number too. 10^(-20) is not 1.41 10^(-11).
    [InlineData("x = 10^(-20)", "{ 0.0000000000141421356237309504880168872420969807 }", "")]
    [InlineData("0 * x = 0", "{ 0 }", "every real number is a root of the zero polynomial")]
    [InlineData("(x^2 - 2) * (x^3 - x - 1) = 0", "{ sqrt(2 + 10^(-40)), -sqrt(2), 1.3247179572447460259609 }", "0 + sqrt(20000000000000000000000000000000000000001/10000000000000000000000000000000000000000) is not a root")]
    [InlineData("a * x = b", "{ a / b }", "")]
    [InlineData("x^2 = a", "{ sqrt(a) provided a > 0, -sqrt(a) provided a > 0 }", "for a = 0: there are 1 different real roots, and 0 are given")]
    [InlineData("x^2 = a", "{ -sqrt(a) provided a >= 0 }", "")]
    [InlineData("x = a", "{ a provided a >= 0 and b > 0, a provided b <= 0 }", "")]
    [InlineData("a * x = 1", "{ 1/a provided a > 0 }", "")]
    [InlineData("x^2 = 2 * a", "{ sqrt(a), -sqrt(a) }", "")]
    [InlineData("(x + 2 * a) * (x - 1) = 0", "{ a provided 2 * a + 1 = 0, 1 }", "")]
    // Each letter of the claim has a number, also one that the kernel did not get.
    [InlineData("x = b", "{ 0 provided a = c, b provided not a = c }", "for a = 0, b = 1, c = 0: 0 is not a root")]
    [InlineData("x = b", "{ 0 provided a = 4/5, b provided not a = 4/5 }", "for a = 4/5, b = 1: 0 is not a root")]
    [InlineData("x = b", "{ 0 provided c = k^2/4 + 1 and k = b + 2 and a = c, b provided not a = c }", "for a = 1, b = -2, c = 1, k = 0: 0 is not a root")]
    [InlineData("x = b", "{ 0 provided a = c and c = b^2, b provided not a = c }", "for a = 1, b = 1, c = 1: 0 is not a root")]
    // This is above 0 for all numbers but one.
    [InlineData("x = 1", "{ 1 provided a^2 > 0 }", "for a = 0: there are 1 different real roots, and 0 are given")]
    // Nothing is known of the other number, but 1 is in the answer, and is shown to be no solution.
    [InlineData("x^3 = -2", "{ (-2)^(1/3), 1 }", "1 is not a root")]
    public void Refuted(string equation, string answer, string reason)
    {
        var result = Roots(equation, answer);
        Assert.Equal(CheckStatus.Refuted, result.Status);
        if (reason != "") Assert.Equal(reason, result.Reason);
    }

    [Theory]
    [InlineData("x > 2", "{ }", "x > 2 is not an equation")]
    // The engine has no value for these, so nothing is shown to be wrong.
    [InlineData("x = 1", "{ 0^0 }", "the kernel finds no real number for 0 ^ 0")]
    [InlineData("x^2 = 1", "{ 1, tan(pi/2) }", "the kernel finds no real number for tan(pi / 2)")]
    [InlineData("x^2 + 1 = 0", "{ 1/((-8)^(1/3) + 2) }", "the kernel finds no real number for 1 / ((-8) ^ (1/3) + 2)")]
    [InlineData("0 * x = 0", "RR", "the answer is not a list of numbers")]
    [InlineData("x = 1", "{ x }", "the answer has x in it")]
    [InlineData("x^2 = -1", "{ i, -i }", "i is not a real number, and the claim is about real ones")]
    [InlineData("x^2 = -2", "{ sqrt(-2), -sqrt(-2) }", "sqrt(-2) is not a real number, and the claim is about real ones")]
    [InlineData("sin(x) = a", "{ 0 }", "sin(x) is not made of letters, fractions and one square root")]
    [InlineData("x^2 = pi * a", "{ sqrt(pi * a), -sqrt(pi * a) }", "pi is not a fraction")]
    // 0^0 has no value, so 0 is no solution of this one.
    [InlineData("x^0 = a", "{ }", "0^0 has no value")]
    [InlineData("x = 1.4142135623730950488 * a", "{ 1.4142135623730950488 * a }", "1.4142135623730950488 is a rounded number")]
    [InlineData("domain(x, ZZ) = 2 * a", "{ 2 * a }", "a part of the kind Variable has the codomain Integer, which may change its value")]
    // domain(e, D) has no value where that of e is not in D. This is found wherever it is: around a number, a rounded one, a sum, a condition, "provided", the equation or the answer.
    [InlineData("x = a", "{ domain(sqrt(a), RR)^2 }", "a part of the kind Powf has the codomain Real, which may change its value")]
    [InlineData("domain(sqrt(x), RR)^2 = -4", "{ -4 }", "a part of the kind Powf has the codomain Real, which may change its value")]
    [InlineData("domain(x = a, ZZ)", "{ a }", "a part of the kind Equalsf has the codomain Integer, which may change its value")]
    [InlineData("x = a", "domain({ a }, ZZ)", "a part of the kind FiniteSet has the codomain Integer, which may change its value")]
    [InlineData("x = a", "{ domain(a, ZZ) }", "a part of the kind Variable has the codomain Integer, which may change its value")]
    [InlineData("x = a", "{ domain(a + 1, QQ) - 1 }", "a part of the kind Sumf has the codomain Rational, which may change its value")]
    [InlineData("x = a", "{ domain(a provided 1 > 0, ZZ) }", "a part of the kind Providedf has the codomain Integer, which may change its value")]
    [InlineData("x = a", "{ a provided domain(a > 0, ZZ), a provided a <= 0 }", "a part of the kind Greaterf has the codomain Integer, which may change its value")]
    [InlineData("x = a", "{ a provided domain(a > 0 and a > 1, ZZ), a provided a <= 1 }", "a part of the kind Andf has the codomain Integer, which may change its value")]
    [InlineData("x = a", "{ a provided domain(a, ZZ) > 0, a provided a <= 0 }", "a part of the kind Variable has the codomain Integer, which may change its value")]
    [InlineData("x = 1/2", "{ domain(1/2, ZZ) }", "a part of the kind Rational has the codomain Integer, which may change its value")]
    [InlineData("x^5 - x - 1 = 0", "{ domain(1.1673039782614186842560458998548, ZZ) }", "a part of the kind Real has the codomain Integer, which may change its value")]
    [InlineData("x = 1", "{ 1.234567E-24000 }", "1.234567E-24000 is too large or too small")]
    [InlineData("x^40 = 2", "{ 1.234567E-2000 }", "the degree is too high for numbers of this length")]
    // The engine writes this. The imaginary part is real by itself, so its codomain changes nothing.
    [InlineData("x = a", "{ a provided Im(sqrt(a)) = 0 }", "Im(sqrt(a)) is not made of letters, fractions and one square root")]
    // For a = -1 a side is not real, and then the comparison has no value.
    [InlineData("x = 5", "{ 5 provided sqrt(a) >= sqrt(a) }", "the condition sqrt(a) >= sqrt(a) does not compare two polynomials")]
    [InlineData("x = 5", "{ 5 provided sqrt(-2) > sqrt(-2) - 1 }", "the condition sqrt(-2) > sqrt(-2) - 1 does not compare two polynomials")]
    [InlineData("x = 5", "{ 5 provided not sqrt(a) < sqrt(a) }", "the condition not sqrt(a) < sqrt(a) does not compare two polynomials")]
    [InlineData("x^2 = a", "{ sqrt(a) provided a >= 0, -sqrt(a) provided a >= 0, 7 provided sqrt(a) < sqrt(a) + 1 and a < 0 }", "the condition sqrt(a) < sqrt(a) + 1 and a < 0 does not compare two polynomials")]
    // The root of a number below 0 has no term, and the engine's number is not close to a solution.
    [InlineData("x^3 = -2", "{ (-2)^(1/3) + 10^(-9) }", "")]
    [InlineData("x^3 = -2", "{ (-2)^(1/3), (-3)^(1/3) }", "the kernel finds no real number for (-2) ^ (1/3), and by numbers (-3) ^ (1/3) is not close to a root")]
    // The second one is not a solution. Both stand for the same one, so the claim would name it twice.
    [InlineData("x^3 = -2", "{ (-2)^(1/3), (-2)^(1/3) + 1/10^14 }", "the kernel finds no real number for (-2) ^ (1/3), and by numbers (-2) ^ (1/3) and (-2) ^ (1/3) + 1 / 10 ^ 14 are too close to each other")]
    [InlineData("(x^3 + 2) * (x^3 + 3) = 0", "{ (-2)^(1/3), (-3)^(1/3), (-2)^(1/3) + 1/10^14 }", "the kernel finds no real number for (-2) ^ (1/3), and by numbers (-2) ^ (1/3) and (-2) ^ (1/3) + 1 / 10 ^ 14 are too close to each other")]
    [InlineData("0 * x = 0", "{ (-2)^(1/3) }", "the kernel finds no real number for (-2) ^ (1/3)")]
    [InlineData("x^40 = 2", "{ (-2)^(1/3) * 10^(-2000) }", "the degree is too high for numbers of this length")]
    [InlineData("x = 2^10001", "{ 2^10001 }", "a power is above 100")]
    [InlineData("x^3 = 2", "{ 2^(1/3), 1.2599210498948731647672106072782283505702514647015 }", "2 ^ (1/3) and 1.25992104989 are too close to each other")]
    // Multiplied out, a^99 has 71523144 terms.
    [InlineData("x = a^99", "{ a^99 provided a = b + c + d + f + g + h }", "it is too long")]
    [InlineData("x = 1", "{ 1 provided b = (a + c + d + f + g + h + j)^20 }", "it is too long")]
    // Wrong where a is the sum and a^99 is 1. With 0 for what was not multiplied out that case would not be there any more.
    [InlineData("x = 1", "{ 1 provided not a = b + c + d + f + g + h, 1 provided not a^99 = 1 }", "it is too long")]
    // It is 0 for all a that are not above 0.
    [InlineData("x = -1/(2 * a)", "{ -1/(a + sqrt(a^2)) }", "it has a division by a number that can be 0")]
    [InlineData("x = -1/(2 * a)", "{ -1/(a - a) }", "it has a division by 0")]
    [InlineData("x = a", "{ 1 provided a = 1, 2 provided a = 2, 3 provided a = 3, 4 provided a = 4, 5 provided a = 5, 6 provided a = 6, 7 provided a = 7, 8 provided a = 8 }", "with its conditions there are more than 8 cases")]
    [InlineData("x^3 = -2", "{ (-2)^(1/3), (-2)^(1/3) * i }", "the kernel finds no real number for (-2) ^ (1/3)")]
    // 1 + i is a solution, and there is a real one next to it, at 1. But it is not real itself.
    [InlineData("(x^3 + 2) * (x - 1) * (x^2 - 2 * x + 2) = 0", "{ (-2)^(1/3), 1 + i }", "the kernel finds no real number for (-2) ^ (1/3)")]
    [InlineData("(x^3 + 2) * (x - 1) = 0", "{ (-2)^(1/3) }", "the kernel finds no real number for (-2) ^ (1/3), and by numbers these are not the 2 different real roots")]
    [InlineData("x^2 + a^2 = 0", "{ i * a, -i * a }", "i * a is not a real number, and the claim is about real ones")]
    [InlineData("x = a", "{ sqrt(1 + sqrt(a)) }", "it has a square root in a square root")]
    [InlineData("(x^2 + x + 1) * (x - a) = 0", "{ a, (-1 - sqrt(-3))/2, (-1 + sqrt(-3))/2 }", "(-1 - sqrt(-3)) / 2 is not a real number, and the claim is about real ones")]
    [InlineData("(x^2 - 2)^40 = 0", "{ sqrt(2), -sqrt(2) }", "the degree is too high for numbers of this length")]
    // Without a, these are in SolutionsTest.
    [InlineData("1/x = 2 * a", "{ 1/(2 * a) }", "1 / x - 2 * a has x below a line")]
    [InlineData("x/x = a * x", "{ 1/a }", "x / x - a * x has x below a line")]
    [InlineData("x^3 = a", "{ a^(1/3) }", "a ^ (1/3) is not made of letters, fractions and one square root")]
    [InlineData("x^101 = 0", "{ 0 }", "a power is above 100")]
    public void NotChecked(string equation, string answer, string reason)
    {
        var result = Roots(equation, answer);
        Assert.Equal(CheckStatus.NotChecked, result.Status);
        if (reason != "") Assert.Equal(reason, result.Reason);
    }

    /// <summary>The root of a number below 0 has no term. So the kernel knows where the solutions are, but not that the numbers of the answer are there.</summary>
    [Fact]
    public void OnlyTheEngineKnowsTheNumber()
    {
        var result = Roots("x^3 = -2", "{ (-2)^(1/3) }");
        Assert.Equal((CheckStatus.CheckedByNumbers, "the real roots of x^3 + 2 = 0 are exactly: one between -1.259921050021 and -1.259921049768", "the kernel finds no real number for (-2) ^ (1/3)"), (result.Status, result.Claim, result.Reason));
        Assert.Equal("whether these are (-2) ^ (1/3): only the engine says so", Assert.Single(result.LeftOut));
        // 0 has no interval. That it is a solution is proved, and that the first number is 0 only the engine says.
        result = Roots("x^4 + 2 * x = 0", "{ 0 * (-2)^(1/3), (-2)^(1/3) }");
        Assert.Equal((CheckStatus.CheckedByNumbers, "the real roots of x^4 + 2*x = 0 are exactly: 0; one between -1.259921050021 and -1.259921049768"), (result.Status, result.Claim));
        Assert.Equal("whether these are 0 * (-2) ^ (1/3); (-2) ^ (1/3): only the engine says so", Assert.Single(result.LeftOut));
    }

    /// <summary>All that is said next to a claim has its letters, and the claim says which variable each of them is.</summary>
    [Fact]
    public void OneNameForOneVariable()
    {
        Assert.Equal("the real roots of x^2 - 4 = 0 are exactly: 2; -2. Here x stands for y", AnswerCheck.AreAllRealRoots("y^2 = 4", "y", "{ 2, -2 }").Claim);
        // The user's x is a here.
        var result = AnswerCheck.AreAllRealRoots("x * y = 1", "y", "{ 1/x provided x > 0, 1/x provided not x = 0, 1/x provided x > -1, 1/x provided x > -2 }");
        Assert.EndsWith(". Here x stands for y, a stands for x", result.Claim);
        Assert.Equal("not (a > 0) or not (a != 0) or not (a + 1 > 0) or not (a + 2 > 0): it is not shown which roots there are", Assert.Single(result.LeftOut));
        // There is no claim, so the names are the user's.
        var none = AnswerCheck.AreAllRealRoots("y = x", "y", "{ sin(x) }");
        Assert.Equal(("", "sin(x) is not made of letters, fractions and one square root"), (none.Claim, none.Reason));
        // Not only ". Here x stands for y".
        var unknown = AnswerCheck.AreAllRealRoots("y^2 + a^4 + b^4 + 3 - 4 * a * b = 0", "y", "{ 1 provided a > b and a^4 + b^4 + 3 - 4 * a * b = 0, 0 provided a^4 + b^4 + 3 - 4 * a * b = 0 }");
        Assert.Equal(CheckStatus.NotChecked, unknown.Status);
        Assert.StartsWith("for all real a, b", unknown.Claim);
        // The same for the other two methods.
        var ofIntegral = AnswerCheck.IsAntiderivative("-cos(x * y)/x provided x > 0", "sin(x * y)", "y");
        Assert.EndsWith(". Here x stands for y, a stands for x", ofIntegral.Claim);
        Assert.Contains("whether the condition a > 0 is right", ofIntegral.LeftOut);
        Assert.Contains("x < 0, a = 0; x = 0, a = 0; x > 0, a = 0: F has no real value", ofIntegral.LeftOut);
        Assert.Contains("x = 0: 1 / ln(x) can be a real number though a part of it is infinite", AnswerCheck.AreEqual("1/ln(x_1)", "1/ln(x_1)").LeftOut);
    }

    /// <summary>If each sum has the same object twice, a text or a walk without a memory would take 2^60 steps.</summary>
    [Fact]
    public void PartsThatAreOneObject()
    {
        static Entity Twice(Entity e) { for (var k = 0; k < 60; k++) e += e; return e; }
        Assert.Equal((CheckStatus.Proved, $"the real roots of {1L << 60}*x = 0 are exactly: 0"), (AnswerCheck.AreAllRealRoots(new Equalsf(Twice("x"), 0), "x", "{ 0 }").Status, AnswerCheck.AreAllRealRoots(new Equalsf(Twice("x"), 0), "x", "{ 0 }").Claim));
        Assert.Equal("an expression of the kind Sumf with more than 100 parts is not an equation", AnswerCheck.AreAllRealRoots(Twice("x"), "x", "{ 0 }").Reason);
        Assert.Equal("an expression of the kind Minusf with more than 100 parts has x below a line", AnswerCheck.AreAllRealRoots(new Equalsf(Twice("1/x"), "a"), "x", "{ 0 }").Reason);
        Assert.Equal("it has more than 2000 parts", AnswerCheck.AreAllRealRoots(new Equalsf(Twice("1/x"), 0), "x", "{ 0 }").Reason);
        Assert.Equal(CheckStatus.ProvedInPart, AnswerCheck.AreEqual(new Providedf("x", new Greaterf(Twice("x_1"), 0)), "x").Status);
    }

    /// <summary>The solutions of x^2 = 2 that are whole numbers are none. The claim is about all real ones.</summary>
    [Fact]
    public void AVariableWithACodomain()
    {
        Variable x = "x";
        foreach (var answer in new Entity[] { "{ }", "{ sqrt(2), -sqrt(2) }" })
            Assert.Equal((CheckStatus.NotChecked, "a part of the kind Variable has the codomain Integer, which may change its value"),
                (AnswerCheck.AreAllRealRoots("x^2 = 2", (Variable)x.WithCodomain(Domain.Integer), answer).Status, AnswerCheck.AreAllRealRoots("x^2 = 2", (Variable)x.WithCodomain(Domain.Integer), answer).Reason));
        Assert.Equal(CheckStatus.Proved, AnswerCheck.AreAllRealRoots("x^2 = 2", (Variable)x.WithCodomain(Domain.Real), "{ sqrt(2), -sqrt(2) }").Status);
        Assert.Equal(CheckStatus.NotChecked, AnswerCheck.AreAllComplexRoots("x^2 = 2", (Variable)x.WithCodomain(Domain.Real), "{ sqrt(2), -sqrt(2) }").Status);
    }

    /// <summary>All of its digits would be a text of thousands of them.</summary>
    [Theory]
    [InlineData("1.2E+2400", "one between 1.19999999988E+2400 and 1.20000000012E+2400")]
    [InlineData("-1.2E-2400", "one between -1.20000000012E-2400 and -1.19999999988E-2400")]
    [InlineData("1.5E+100000", "")]
    public void AVeryLargeOrSmallNumberIsShort(string number, string claim)
    {
        Entity rounded;
        using (MathS.Settings.DowncastingEnabled.Set(false)) rounded = Entity.Number.Real.Create(PeterO.Numbers.EDecimal.FromString(number));
        var result = AnswerCheck.AreAllRealRoots("x = 1", "x", new Set.FiniteSet(rounded));
        Assert.Equal((claim == "" ? CheckStatus.NotChecked : CheckStatus.Refuted, claim == "" ? "" : $"the real roots of x - 1 = 0 are exactly: {claim}"), (result.Status, result.Claim));
        Assert.Contains(claim == "" ? "1.5E+100000 is too large or too small" : "digits", result.Reason);
    }

    /// <summary>What the engine gives for x^5 - x - 1 = 0 with a DecimalPrecisionContext of so many digits. With 10 or less no solution is within 10^(-10) times the number, and the reason says what is the matter.</summary>
    [Theory]
    [InlineData("1.1673", CheckStatus.Refuted, "holds 0 different roots; 1.1673 has only 5 digits, and it is right here only if a solution is within 10^(-10) times its size")]
    [InlineData("1.167303978", CheckStatus.Refuted, "holds 0 different roots; 1.167303978 has only 10 digits, and it is right here only if a solution is within 10^(-10) times its size")]
    [InlineData("1.1673039783", CheckStatus.Proved, "")]
    // The last digit is wrong.
    [InlineData("1.1673039785", CheckStatus.Refuted, "holds 0 different roots")]
    public void AnAnswerWithFewDigits(string number, CheckStatus status, string reason)
    {
        // Not with the setting itself: the engine keeps some numbers for as long as the process runs, and other tests would get them.
        Entity rounded;
        using (MathS.Settings.DowncastingEnabled.Set(false)) rounded = Entity.Number.Real.Create(PeterO.Numbers.EDecimal.FromString(number));
        var result = AnswerCheck.AreAllRealRoots("x^5 - x - 1 = 0", "x", new Set.FiniteSet(rounded));
        Assert.Equal(status, result.Status);
        Assert.EndsWith(reason, result.Reason);
    }

    /// <summary>A number that is not a solution, but too close to one for the kernel to see it.</summary>
    [Fact]
    public void AlmostARoot()
    {
        var result = Roots("x^3 = 2", "{ 2^(1/3) + (10^(-90))^20 }");
        Assert.Equal(CheckStatus.ProvedInPart, result.Status);
        Assert.Equal("the real roots of x^3 - 2 = 0 are exactly: one between 1.259921049768 and 1.259921050021", result.Claim);
        Assert.StartsWith("whether exp(1/3*ln(2)) + ", Assert.Single(result.LeftOut));
    }

    /// <summary>The claim is false then, and so it has to name the number: there is a root of x^3 - 2 in an interval of 10^(-10) around it.</summary>
    [Fact]
    public void ANumberThatIsShownToBeNoRootIsNamed()
    {
        var result = AnswerCheck.AreAllRealRoots("x^3 = 2", "x", "{ 2^(1/3) + 10^(-12) }");
        Assert.Equal(CheckStatus.Refuted, result.Status);
        Assert.DoesNotContain("one between", result.Claim);
        Assert.Contains("1/1000000000000", result.Claim);
    }

    /// <summary>True, as a^4 + b^4 + 2 is never below 4 a b, but not proved. The claim is said then too.</summary>
    [Fact]
    public void NotProved()
    {
        var result = Roots("x^2 + a^4 + b^4 + 3 - 4 * a * b = 0", "{ }");
        Assert.Equal(CheckStatus.NotChecked, result.Status);
        Assert.Equal("for all real a, b, x^2 + a^4 + b^4 - 4*a*b + 3 = 0 has no real roots", result.Claim);
        Assert.NotEqual("", result.Reason);
    }

    /// <summary>Two solutions that are closer to each other than 10^(-10).</summary>
    [Fact]
    public void RoundedNumbersThatAreClose()
    {
        // (x^2 - 2) (x^2 - 2 - 10^(-20)) = 0
        var result = Roots("(x^2 - 2) * (x^2 - 2 - 10^(-20)) = 0", "{ sqrt(2), -sqrt(2), 1.4142135623730950488052, -1.4142135623730950488052 }");
        Assert.NotEqual(CheckStatus.Refuted, result.Status);
    }

    [Fact]
    public void AsTheEngineSolvesThem()
    {
        using var overTheReals = MathS.Settings.Codomain.Set(Domain.Real);
        foreach (var (equation, status) in new[] { ("x^2 = 2", CheckStatus.Proved), ("a*x = b", CheckStatus.ProvedInPart), ("x^2 = a", CheckStatus.Proved), ("a*x^2 + b*x + c = 0", CheckStatus.ProvedInPart), ("x^5 - x - 1 = 0", CheckStatus.Proved) })
            Assert.Equal(status, AnswerCheck.AreAllRealRoots(equation.ToEntity(), "x", equation.ToEntity().Solve("x")).Status);
    }
}
