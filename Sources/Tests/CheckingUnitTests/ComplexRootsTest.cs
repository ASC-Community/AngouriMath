//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Globalization;
using AngouriMath.Core;
using AngouriMath.Extensions;
using AngouriMath.Kernel;
using Xunit;
using Xunit.Abstractions;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Number;
using Complex = System.Numerics.Complex;
using Fraction = AngouriMath.Kernel.Rational;

namespace AngouriMath.Checking.Tests;

/// <summary>Claims about all complex roots: rule 3 of <see cref="RootTranslation"/> against the engine's own values, and right and wrong answers against roots that are known.</summary>
public class ComplexRootsTest(ITestOutputHelper output)
{
    // More of them, or others, with these two variables.
    private static int Setting(string name, int otherwise) => int.TryParse(Environment.GetEnvironmentVariable(name), out var value) ? value : otherwise;

    /// <summary>u + v i with fractions, so that it is known whether something is 0, and on which side of the cut of a square root it is.</summary>
    private readonly record struct Gauss(Fraction U, Fraction V)
    {
        public bool IsZero => U.IsZero && V.IsZero;
        public static Gauss operator +(Gauss a, Gauss b) => new(a.U + b.U, a.V + b.V);
        public static Gauss operator *(Gauss a, Gauss b) => new(a.U * b.U - a.V * b.V, a.U * b.V + a.V * b.U);
        public static Gauss operator /(Gauss a, Gauss b) => a * new Gauss(b.U / (b.U * b.U + b.V * b.V), -b.V / (b.U * b.U + b.V * b.V));
        public Complex Near => new((double)U.Numerator / (double)U.Denominator, (double)V.Numerator / (double)V.Denominator);
        // The principal root of a number below 0 is above the real axis.
        public Complex Root => V.IsZero && U.Sign < 0 ? new(0, Math.Sqrt(-Near.Real)) : Complex.Sqrt(Near);
        public Entity Entity => $"({U}) + ({V}) * i".ToEntity();
        public static Gauss At(PolynomialInNames g, IReadOnlyDictionary<char, Gauss> point) => g.Terms.Aggregate(new Gauss(0, 0), (all, term) => all + term.Key.Aggregate(new Gauss(term.Value, 0), (product, letter) => product * point[letter]));
        public override string ToString() => $"{U} + {V} i";
    }

    private static readonly Fraction[] Parts = [0, 0, 0, 1, -1, 2, -2, new(1, 2), new(-3, 4)];
    private static readonly string[] Leaves = ["a", "b", "0", "1", "-1", "2", "-3", "1/2", "i", "-i", "1 + 2 * i", "3/4 * i", "sqrt(2)", "sqrt(-2)", "sqrt(-3)", "i * sqrt(3)"];
    private static readonly string[] OfRoot = ["sqrt(s)", "sqrt(4 * s)", "sqrt(s / 9)", "1 / sqrt(s)", "sqrt(1 / s)", "s^(-1/2)", "s^(3/2)", "sqrt(s * b / b)", "i * sqrt(s)"];
    private static readonly string[] OfTwo = ["u + v", "u - v", "u * v", "u * v", "u / v", "-u", "sqrt(u)", "u^2", "u^(-1)", "u^3", "u / u", "u - u"];

    private static Entity In(string text, Entity u, Entity v) => text.ToEntity().Replace(node => node is Variable { Name: "u" or "s" } ? u : node is Variable { Name: "v" } ? v : node);

    private static Entity Next(Random random, int depth, Entity s)
        => depth == 0 || random.Next(8) == 0 ? random.Next(2) == 0 ? In(OfRoot[random.Next(OfRoot.Length)], s, 0) : Leaves[random.Next(Leaves.Length)].ToEntity()
         : In(OfTwo[random.Next(OfTwo.Length)], Next(random, depth - 1, s), Next(random, depth - 1, s));

    private static Entity With(Entity e, IReadOnlyDictionary<char, Gauss> point) => point.Aggregate(e, (all, pair) => all.Substitute(pair.Key.ToString(), pair.Value.Entity));

    private static Complex? Value(Entity e) => e.Evaled is Entity.Number.Complex { IsFinite: true } value ? new((double)value.RealPart, (double)value.ImaginaryPart) : null;

    private List<string> Broken(int compositions, int seed, Func<Entity, Entity> change)
    {
        var (random, broken, equal, outside, refused) = (new Random(seed), new List<string>(), 0, 0, 0);
        for (var k = 0; k < compositions; k++)
        {
            var e = Next(random, 1 + k % 4, In(new[] { "a", "a + b", "a * b", "b / a", "a^2 - b", "-3", "2" }[random.Next(7)], 0, 0));
            if (new RootTranslation(new Translation("x", e, "a + b")).Of(change(e)) is not { } root) { refused++; continue; }
            for (var j = 0; j < 4; j++)
            {
                var point = new[] { 'a', 'b' }.ToDictionary(name => name, _ => new Gauss(Parts[random.Next(Parts.Length)], Parts[random.Next(Parts.Length)]));
                var (c, m, r, t, q) = (Gauss.At(root.Center, point), Gauss.At(root.Factor, point), Gauss.At(root.Radicand, point), Gauss.At(root.Under, point), Gauss.At(root.Below, point));
                if (q.IsZero || t.IsZero) { outside++; continue; }
                var expected = (c.Near + m.Near * (r / t).Root) / q.Near;
                equal++;
                if (Value(With(e, point)) is { } value && Complex.Abs(value - expected) <= 1e-7 * Math.Max(1, Complex.Abs((c / q).Near) + Complex.Abs(expected))) continue;
                broken.Add($"{e} at {string.Join(", ", point)}: engine {With(e, point).Evaled}, {root} is {expected}");
            }
        }
        output.WriteLine($"{compositions} compositions: {equal} equal values, {outside} points without a value by the rule, {refused} refused, {broken.Count} broken");
        foreach (var one in broken.Take(20)) output.WriteLine(one);
        return broken;
    }

    [Fact]
    public void Rule3HoldsForComplexNumbers() => Assert.Empty(Broken(Setting("CHECKING_COMPOSITIONS", 2000), Setting("CHECKING_SEED", 1), e => e));

    [Theory]
    [InlineData("a/a is 1")]
    [InlineData("i is -i")]
    [InlineData("sqrt(-2) is sqrt(2)")]
    [InlineData("sqrt(-3) is -sqrt(-3)")]
    public void AnErrorInRule3IsSeen(string error) => Assert.NotEmpty(Broken(1000, 1, e => e.Replace(node => (error, node) switch
    {
        ("a/a is 1", Divf(var u, var v)) when u == v => 1,
        ("i is -i", Entity.Number.Complex { ImaginaryPart: var v } i) when !v.IsZero => new Mulf(-1, i),
        ("sqrt(-2) is sqrt(2)", Powf(Integer(-2), var half)) => new Powf(2, half),
        ("sqrt(-3) is -sqrt(-3)", Powf(Integer(-3), var half)) => new Mulf(-1, new Powf(-3, half)),
        _ => node
    })));

    /// <summary>A number of an answer: how it is written, and its value.</summary>
    private sealed record Written(string Text, Complex Value, bool IsRounded = false)
    {
        public Entity Entity => IsRounded ? Entity.Number.Complex.Create(PeterO.Numbers.EDecimal.FromString(Decimal(Value.Real)), PeterO.Numbers.EDecimal.FromString(Decimal(Value.Imaginary))) : Text.ToEntity();
        public static Written Rounded(Complex value) => new($"{Decimal(value.Real)} + {Decimal(value.Imaginary)} i", value, IsRounded: true);
        private static string Decimal(double value) => value.ToString("R", CultureInfo.InvariantCulture);
    }

    /// <summary>A random factor of a polynomial with its roots.</summary>
    private static (string Text, Written[] Roots) NextFactor(Random random)
    {
        string Fraction(int most, int mostBelow, out double value)
        {
            var (above, below) = (random.Next(-most, most + 1), 1 + random.Next(mostBelow));
            value = (double)above / below;
            return $"({above}/{below})";
        }
        switch (random.Next(5))
        {
            case 0 or 1:
                var root = Fraction(9, 4, out var value);
                var k = 1 + random.Next(3);
                return ($"({k} * x - {k} * {root})", [new(root, value)]);
            case 2 or 3:
                var (c, r) = (Fraction(5, 2, out var center), Fraction(12, 3, out var square));
                var s = Complex.Sqrt(square);
                // sqrt(4 r)/2 is sqrt(r), and below 0 there is i sqrt(-r) too.
                var written = random.Next(3) switch { 0 => $"sqrt(4 * {r}) / 2", 1 when square < 0 => $"i * sqrt(-{r})", _ => $"sqrt({r})" };
                return ($"((x - {c})^2 - {r})", [new($"{c} + {written}", center + s), new($"{c} - {written}", center - s)]);
            default:
                // Of a higher degree, with rounded roots, worked out by Durand and Kerner's method.
                while (true)
                {
                    var coefficients = Enumerable.Range(0, 3 + random.Next(3)).Select(_ => random.Next(-5, 6)).Append(1).ToArray();
                    Complex At(Complex z) => coefficients.Reverse().Aggregate(Complex.Zero, (all, one) => all * z + one);
                    var roots = Enumerable.Range(0, coefficients.Length - 1).Select(j => Complex.Pow(new Complex(0.4, 0.9), j) * 2).ToArray();
                    for (var step = 0; step < 300; step++)
                        for (var m = 0; m < roots.Length; m++)
                            roots[m] -= At(roots[m]) / roots.Where((_, j) => j != m).Aggregate(Complex.One, (all, other) => all * (roots[m] - other));
                    // Of those, the ones that are easy to tell apart.
                    if (roots.Any(z => Complex.Abs(At(z)) > 1e-12 || roots.Count(other => Complex.Abs(z - other) < 0.05) > 1 || Math.Abs(z.Imaginary) is > 1e-12 and < 0.05 || Complex.Abs(z) < 0.05)) continue;
                    return ($"({string.Join(" + ", coefficients.Select((one, j) => $"({one}) * x^{j}")).Replace("x^0", "1")})", [.. roots.Select(z => Written.Rounded(Math.Abs(z.Imaginary) < 1e-12 ? z.Real : z))]);
                }
        }
    }

    private static readonly string[] Kinds = ["right", "right, one of them twice", "one is missing", "one too many", "one has the other sign", "one is twice as large", "one is wrong in the 9th digit"];

    /// <summary>Random polynomials without letters, over the real and over the complex numbers. No wrong answer may be proved, also not in part, and no right one may be refuted.</summary>
    [Fact]
    public void RightAndWrongAnswers()
    {
        var (random, counts, broken) = (new Random(Setting("CHECKING_SEED", 1)), new SortedDictionary<string, int>(StringComparer.Ordinal), new List<string>());
        for (var k = 0; k < Setting("CHECKING_COMPOSITIONS", 2000) / 4; k++)
        {
            var isComplex = k % 2 == 0;
            var factors = Enumerable.Range(0, 1 + random.Next(3)).Select(_ => NextFactor(random)).ToList();
            if (random.Next(5) == 0) factors.Add(factors[0]);
            var roots = new List<Written>();
            foreach (var one in factors.SelectMany(factor => factor.Roots))
                if ((isComplex || one.Value.Imaginary == 0) && !roots.Any(other => IsClose(one.Value, other.Value))) roots.Add(one);
            var (answer, kind) = (roots.ToList(), Kinds[random.Next(Kinds.Length)]);
            if (answer.Count == 0 && kind != "one too many") kind = "right";
            var at = random.Next(Math.Max(1, answer.Count));
            var isRounded = kind == "one is wrong in the 9th digit";
            switch (kind)
            {
                case "right, one of them twice": if (!answer[at].IsRounded) answer.Add(answer[at] with { Text = $"2 * ({answer[at].Text}) / 2" }); break;
                case "one is missing": answer.RemoveAt(at); break;
                case "one too many": answer.Add(random.Next(3) switch { 0 => new("1/7", 1.0 / 7), 1 => new("sqrt(17)", Math.Sqrt(17)), _ => isComplex ? new("1 - 7 * i", new(1, -7)) : Written.Rounded(Math.Sqrt(19)) }); break;
                case "one has the other sign": answer[at] = answer[at].IsRounded ? Written.Rounded(-answer[at].Value) : new($"-({answer[at].Text})", -answer[at].Value); break;
                case "one is twice as large": answer[at] = answer[at].IsRounded ? Written.Rounded(2 * answer[at].Value) : new($"2 * ({answer[at].Text})", 2 * answer[at].Value); break;
                case "one is wrong in the 9th digit": answer[at] = Written.Rounded(answer[at].Value * (1 + random.Next(1, 9) * 1e-9)); break;
            }
            // Such as -0, or -sqrt(2) for sqrt(2) where both are roots.
            var isRight = kind.StartsWith("right") || !isRounded && answer.All(one => roots.Any(root => IsClose(one.Value, root.Value))) && roots.All(root => answer.Any(one => IsClose(one.Value, root.Value)));
            if (isRounded && answer[at].Value == 0) isRight = true;
            Entity equation = new Equalsf(string.Join(" * ", factors.Select(factor => factor.Text)).ToEntity(), 0), set = new Set.FiniteSet(answer.Select(one => one.Entity));
            var result = isComplex ? AnswerCheck.AreAllComplexRoots(equation, "x", set) : AnswerCheck.AreAllRealRoots(equation, "x", set);
            var key = $"{(isComplex ? "complex" : "real   ")} | {(isRight ? "right" : $"wrong: {kind}")} | {result.Status}";
            counts[key] = counts.GetValueOrDefault(key) + 1;
            if (isRight ? result.Status == CheckStatus.Refuted : result.Status > CheckStatus.NotChecked) broken.Add($"{key}: {equation}, {set}: {result.Claim}. {result.Reason}");
        }
        foreach (var (key, number) in counts) output.WriteLine($"{key}: {number}");
        foreach (var one in broken.Take(20)) output.WriteLine(one);
        Assert.Empty(broken);

        static bool IsClose(Complex a, Complex b) => Complex.Abs(a - b) <= 1e-12 * Math.Max(1, Complex.Abs(a));
    }

    /// <summary>A factor with letters, what an answer can have for it, and its roots at a point. They are null if every x is one.</summary>
    private sealed record Factor(string Text, string[] Answer, Func<Gauss, Gauss, Complex[]?> Roots);

    private static Gauss N(int u, int v = 0) => new(u, v);

    private static Complex[]? Quadratic(Gauss p, Gauss q, Gauss r)
        => p.IsZero ? q.IsZero ? r.IsZero ? null : [] : [(N(-1) * r / q).Near] : (q * q + N(-4) * p * r).Root is var d ? [(-q.Near + d) / (2 * p.Near), (-q.Near - d) / (2 * p.Near)] : null;

    private static readonly Factor[] Factors =
    [
        new("(x - 1)", ["1"], (a, b) => [1]),
        new("(x^2 + 1)", ["i", "-i"], (a, b) => Quadratic(N(1), N(0), N(1))),
        new("(x^2 + x + 1)", ["-1/2 + i * 1/2 * sqrt(3)", "(-1 - sqrt(-3))/2"], (a, b) => Quadratic(N(1), N(1), N(1))),
        new("(x - a)", ["a"], (a, b) => Quadratic(N(0), N(1), N(-1) * a)),
        new("(a * x - b)", ["b/a"], (a, b) => Quadratic(N(0), a, N(-1) * b)),
        new("(a * x - b)", ["b/a provided not a = 0"], (a, b) => Quadratic(N(0), a, N(-1) * b)),
        new("(x * (a - 1) + b)", ["b/(1 - a)"], (a, b) => Quadratic(N(0), a + N(-1), b)),
        new("(x^2 - a)", ["sqrt(a)", "-sqrt(a)"], (a, b) => Quadratic(N(1), N(0), N(-1) * a)),
        new("(x^2 + b)", ["sqrt(-b)", "-sqrt(-b)"], (a, b) => Quadratic(N(1), N(0), b)),
        // i sqrt(b) and -i sqrt(b) are not sqrt(-b) and -sqrt(-b) one by one, but as a pair.
        new("(x^2 + b)", ["i * sqrt(b)", "-i * sqrt(b)"], (a, b) => Quadratic(N(1), N(0), b)),
        new("(x^2 + b^2)", ["i * b", "-i * b"], (a, b) => Quadratic(N(1), N(0), b * b)),
        new("(x^2 + b^2)", ["0 provided b = 0"], (a, b) => Quadratic(N(1), N(0), b * b)),
        new("(x^2 - b^2)", ["b", "-b provided not b = 0"], (a, b) => Quadratic(N(1), N(0), N(-1) * b * b)),
        new("(x - a)", ["a provided b = 1", "a provided not b = 1"], (a, b) => Quadratic(N(0), N(1), N(-1) * a)),
        new("(x - a)", ["a provided a = 0 and b = 0", "a provided not (a = 0 and b = 0)"], (a, b) => Quadratic(N(0), N(1), N(-1) * a)),
        new("(x/a - b)", ["b/(1/a)"], (a, b) => a.IsZero ? null : Quadratic(N(0), N(1), N(-1) * a * b)),
        new("(a * x^2 - b)", ["sqrt(b/a)", "-sqrt(b/a)"], (a, b) => Quadratic(a, N(0), N(-1) * b)),
        new("(a * x^2 + x + b)", ["(-1 - sqrt(1 - 4 * a * b))/(2 * a)", "(-1 + sqrt(1 - 4 * a * b))/(2 * a)"], (a, b) => Quadratic(a, N(1), b)),
        new("(x^2 - 2 * a * x + a^2 + b^2)", ["a - i * b", "a + i * b"], (a, b) => Quadratic(N(1), N(-2) * a, a * a + b * b))
    ];

    /// <summary>Right and wrong answers with letters. What is proved has to be right for all complex numbers that are not left out, and what is refuted has to be wrong for some.</summary>
    [Fact]
    public void WithLettersWhatIsProvedAgreesWithTheRoots()
    {
        var (random, counts, broken) = (new Random(Setting("CHECKING_SEED", 1)), new SortedDictionary<string, int>(StringComparer.Ordinal), new List<string>());
        Gauss[] numbers = [N(0), N(1), N(-1), N(2), N(0, 1), N(0, -1), N(-3, 2), new(new(-1, 4), 0)];
        for (var k = 0; k < Setting("CHECKING_COMPOSITIONS", 2000) / 10; k++)
        {
            var factors = Enumerable.Range(0, 1 + random.Next(3)).Select(_ => Factors[random.Next(Factors.Length)]).ToList();
            var answer = factors.SelectMany(factor => factor.Answer).Distinct().ToList();
            switch (random.Next(8))
            {
                case 0: answer.RemoveAt(random.Next(answer.Count)); break;
                case 1: answer.Add(new[] { "0", "7", "-a", "a * b", "i", "0 provided a = 0" }[random.Next(6)]); break;
                case 2 when random.Next(answer.Count) is var at: answer[at] = $"-({answer[at].Split(" provided ")[0]})"; break;
                // Without its condition.
                case 3 when answer.FindIndex(one => one.Contains("provided")) is >= 0 and var at: answer[at] = answer[at].Split(" provided ")[0]; break;
            }
            var set = new Set.FiniteSet(answer.Select(e => e.ToEntity()));
            var polynomial = string.Join(" * ", factors.Select(factor => factor.Text));
            var result = AnswerCheck.AreAllComplexRoots(new Equalsf(polynomial.ToEntity(), 0), "x", set);
            var (isWrong, isWrongOutside) = (false, false);
            foreach (var point in numbers.SelectMany(a => numbers.Select(b => new Dictionary<char, Gauss> { ['a'] = a, ['b'] = b })))
            {
                var isLeftOut = result.LeftOut.Any(part => part[..part.IndexOf(": ", StringComparison.Ordinal)].Split(" and ").All(one => one.Contains("!=") ? !IsZero(one.Replace("!= 0", "")) : IsZero(one.Replace("= 0", ""))));
                bool IsZero(string text) => With(text.ToEntity(), point).Evaled is Entity.Number.Complex { IsZero: true };
                var all = factors.Select(factor => factor.Roots(point['a'], point['b'])).ToList();
                // A number that has no value for the engine is not in the set, and one whose condition does not hold is not either.
                var given = answer.Select(e => Value(With(e.ToEntity(), point))).OfType<Complex>().ToList();
                var isRight = all.All(roots => roots is not null) && AreSame(given, [.. all.SelectMany(roots => roots!)]);
                (isWrong, isWrongOutside) = (isWrong || !isRight, isWrongOutside || !isRight && !isLeftOut);
                if (!isRight && !isLeftOut && result.Status >= CheckStatus.ProvedInPart) broken.Add($"{result.Status}, but wrong at {string.Join(", ", point)}: {polynomial} = 0, {set}: {string.Join(" | ", result.LeftOut)}");
            }
            if (result.Status == CheckStatus.Refuted && !isWrong) broken.Add($"refuted, and right at all points: {polynomial} = 0, {set}: {result.Reason}");
            var key = $"{(isWrong ? "wrong for some a, b" : "right")} | {result.Status}";
            counts[key] = counts.GetValueOrDefault(key) + 1;
        }
        foreach (var (key, number) in counts) output.WriteLine($"{key}: {number}");
        foreach (var one in broken.Take(20)) output.WriteLine(one);
        Assert.Empty(broken);

        static bool AreSame(List<Complex> one, List<Complex> other) => one.All(a => other.Any(b => Complex.Abs(a - b) < 1e-9)) && other.All(a => one.Any(b => Complex.Abs(a - b) < 1e-9));
    }

    private static Checked Roots(string equation, string answer) => AnswerCheck.AreAllComplexRoots(equation.ToEntity(), "x", answer.ToEntity());

    [Theory]
    [InlineData("x^2 + 1 = 0", "{ i, -i }", "the complex roots of x^2 + 1 = 0 are exactly: 0 + sqrt(-1); 0 - sqrt(-1)")]
    [InlineData("x^2 = 2", "{ sqrt(2), -sqrt(2) }", "the complex roots of x^2 - 2 = 0 are exactly: 0 + sqrt(2); 0 - sqrt(2)")]
    [InlineData("x^3 = 1", "{ 1, -1/2 + i * 1/2 * sqrt(3), (-1 - sqrt(-3))/2 }", "the complex roots of x^3 - 1 = 0 are exactly: 1; -1/2 + sqrt(-3/4); -1/2 - sqrt(-3/4)")]
    // sqrt(-2) sqrt(-3) is -sqrt(6).
    [InlineData("(x + sqrt(-2) * sqrt(-2)) * (x^2 - 6) = 0", "{ 2, sqrt(-2) * sqrt(-3), sqrt(2) * sqrt(3) }", "the complex roots of x^3 - 2*x^2 - 6*x + 12 = 0 are exactly: 2; 0 - sqrt(6); 0 + sqrt(6)")]
    [InlineData("5 = 0", "{ }", "5 = 0 has no complex roots")]
    // All roots are real, and two are not a + b sqrt(c).
    [InlineData("x^4 - 10x^2 + 1 = 0", "{ sqrt(3) - sqrt(2), sqrt(2) - sqrt(3), sqrt(2) + sqrt(3), -sqrt(2) - sqrt(3) }",
        "x^4 - 10*x^2 + 1 = 0 has 4 different complex roots, 4 of them real; and the real roots of x^4 - 10*x^2 + 1 = 0 are exactly: sqrt(3) - sqrt(2); sqrt(2) - sqrt(3); sqrt(2) + sqrt(3); -sqrt(2) - sqrt(3)")]
    // A real number that is rounded, and two that are not real and exact.
    [InlineData("(x^2 + 1) * (x^2 - 2) = 0", "{ i, -i, sqrt(2), -1.4142135623730950488 }",
        "x^4 - x^2 - 2 = 0 has 4 different complex roots, 2 of them real; and the real roots of x^4 - x^2 - 2 = 0 are exactly: 0 + sqrt(2); one between -1.414213562515 and -1.414213562231; and roots that are not real are: 0 + sqrt(-1); 0 - sqrt(-1)")]
    [InlineData("x^2 = a", "{ sqrt(a), -sqrt(a) }", "for all complex a, the complex roots of x^2 - a = 0 are exactly: sqrt(a); -sqrt(a)")]
    [InlineData("x^2 + a^2 = 0", "{ i * a, -i * a }", "for all complex a, the complex roots of x^2 + a^2 = 0 are exactly: a*sqrt(-1); (-a)*sqrt(-1)")]
    // Here a side does not have to be a real number.
    [InlineData("x + sqrt(a) = sqrt(a)", "{ 0 }", "for all complex a, the complex roots of x = 0 are exactly: 0")]
    [InlineData("a * x = 0", "{ 0 provided not a = 0 }", "")]
    [InlineData("x + b = 0", "{ -1 provided b = 1, -b provided not b = 1 }", "for all complex b with b - 1 = 0, the complex roots of x + b = 0 are exactly: -1; and for all complex b with b - 1 != 0, the complex roots of x + b = 0 are exactly: -b")]
    public void Proved(string equation, string answer, string claim)
    {
        var result = Roots(equation, answer);
        // For a = 0 every number is a root of a x = 0, and the answer has none.
        if (claim == "") { Assert.Equal((CheckStatus.ProvedInPart, "a = 0: it is not shown which roots there are"), (result.Status, Assert.Single(result.LeftOut))); return; }
        Assert.Equal((CheckStatus.Proved, "", claim), (result.Status, result.Reason, result.Claim));
        Assert.Empty(result.LeftOut);
    }

    [Theory]
    [InlineData("a * x = b", "{ b / a }", "for all complex a, b with a != 0, the complex roots of a*x - b = 0 are exactly: b/a", "a = 0: a is the highest coefficient of a*x - b")]
    [InlineData("a * (x^2 - 3) = 0", "{ sqrt(3), -sqrt(3) }", "for all complex a with a != 0, the complex roots of a*x^2 - 3*a = 0 are exactly: sqrt(3); -sqrt(3)", "a = 0: a is the highest coefficient of a*x^2 - 3*a")]
    [InlineData("a*x^2 + b*x + c = 0", "{ (-b - sqrt(b^2 - 4*a*c))/(2*a), (-b + sqrt(b^2 - 4*a*c))/(2*a) }",
        "for all complex a, b, c with a != 0, the complex roots of a*x^2 + b*x + c = 0 are exactly: (-b - sqrt(-4*a*c + b^2))/(2*a); (-b + sqrt(-4*a*c + b^2))/(2*a)", "a = 0: a is the highest coefficient of a*x^2 + b*x + c")]
    // For real a this is never 0. For a = i it is.
    [InlineData("(a^2 + 1) * x = b", "{ b / (a^2 + 1) }", "for all complex a, b with a^2 + 1 != 0, the complex roots of a^2*x + x - b = 0 are exactly: b/(a^2 + 1)", "a^2 + 1 = 0: a^2 + 1 is the highest coefficient of a^2*x + x - b")]
    [InlineData("x^3 = 2", "{ 2^(1/3), (-1/2 + i * 1/2 * sqrt(3)) * 2^(1/3), (-1/2 - i * 1/2 * sqrt(3)) * 2^(1/3) }",
        "x^3 - 2 = 0 has 3 different complex roots, 1 of them real; and the real roots of x^3 - 2 = 0 are exactly: exp(1/3*ln(2))",
        "whether (-1/2 + i * 1 / 2 * sqrt(3)) * 2 ^ (1/3); (-1/2 - i * 1 / 2 * sqrt(3)) * 2 ^ (1/3) are the other roots: by numbers, each is within 10^(-10) times its size of one, as the engine works out its value")]
    // That a^2 is 0 is not a condition that the kernel has. For a^2 != 0 the claim is proved.
    [InlineData("x^2 = a", "{ 0 provided a^2 = 0, sqrt(a) provided not a^2 = 0, -sqrt(a) provided not a^2 = 0 }", "for all complex a with a^2 != 0, the complex roots of x^2 - a = 0 are exactly: sqrt(a); -sqrt(a)", "a^2 = 0: it is not shown which roots there are")]
    public void ProvedInPart(string equation, string answer, string claim, string leftOut)
    {
        var result = Roots(equation, answer);
        Assert.Equal((CheckStatus.ProvedInPart, "", claim, leftOut), (result.Status, result.Reason, result.Claim, string.Join(" | ", result.LeftOut)));
    }

    /// <summary>The engine writes i as a power of -1 here, and only the engine knows that this is i. It can be the root next to -i, but next to i it is one too many. The list does not see that by itself if they differ by a little.</summary>
    [Fact]
    public void ANumberOfTheEngineThatIsEqualToAnExactOne()
    {
        const string roots = "2^(1/3), (-1/2 + i * 1/2 * sqrt(3)) * 2^(1/3), (-1/2 - i * 1/2 * sqrt(3)) * 2^(1/3)", i = "(-1)^(1/4) * (-1)^(1/4)";
        Assert.Equal(CheckStatus.ProvedInPart, Roots("(x^2 + 1) * (x^3 - 2) = 0", $"{{ -i, {i}, {roots} }}").Status);
        var twice = Roots("(x^2 + 1) * (x^3 - 2) = 0", $"{{ i, {i} + 10^(-30), {roots} }}");
        Assert.Equal((CheckStatus.NotChecked, "(-1) ^ (1/4) * (-1) ^ (1/4) + 10 ^ (-30) and 0 + sqrt(-1) are too close to each other"), (twice.Status, twice.Reason));
        // The same for a real number: -(-8)^(1/3) is 2 for the engine.
        var twiceReal = Roots("x^4 = 4", "{ sqrt(2), -(-8)^(1/3) * sqrt(2) / 2 + 10^(-30), sqrt(-2), -sqrt(-2) }");
        Assert.Equal((CheckStatus.NotChecked, "-(-8) ^ (1/3) * sqrt(2) / 2 + 10 ^ (-30) and 0 + sqrt(2) are too close to each other"), (twiceReal.Status, twiceReal.Reason));
    }

    /// <summary>A real number that only the engine knows, next to a rounded one: all are compared by numbers.</summary>
    [Fact]
    public void RealNumbersThatOnlyTheEngineKnows()
    {
        var result = Roots("(x^2 - 2) * (x^3 + 2) = 0", "{ 1.4142135623730950488, -sqrt(2), (-2)^(1/3), (-1/2 + i * 1/2 * sqrt(3)) * (-2)^(1/3), (-1/2 - i * 1/2 * sqrt(3)) * (-2)^(1/3) }");
        // -sqrt(2) is proved, so it is named, and the others are the other ones.
        Assert.Equal((CheckStatus.ProvedInPart, "", "x^5 - 2*x^3 + 2*x^2 - 4 = 0 has 5 different complex roots, 3 of them real; and among them is: 0 - sqrt(2)"), (result.Status, result.Reason, result.Claim));
        Assert.StartsWith("whether (-2) ^ (1/3); ", Assert.Single(result.LeftOut));
        Assert.EndsWith("; 1.41421356237 are the other roots: by numbers, each is within 10^(-10) times its size of one, as the engine works out its value", result.LeftOut[0]);
        // Nothing is proved about any of these.
        result = Roots("x^3 + 2 = 0", "{ (-2)^(1/3), (-1/2 + i * 1/2 * sqrt(3)) * (-2)^(1/3), (-1/2 - i * 1/2 * sqrt(3)) * (-2)^(1/3) }");
        Assert.Equal((CheckStatus.CheckedByNumbers, "x^3 + 2 = 0 has 3 different complex roots, 1 of them real"), (result.Status, result.Claim));
        Assert.EndsWith(" are the roots: by numbers, each is within 10^(-10) times its size of one, as the engine works out its value", Assert.Single(result.LeftOut));
    }

    /// <summary>A number of 10^(-60) is not named 0, as 0 is not close to a solution, by its size.</summary>
    [Fact]
    public void SmallNumbersAreNamed()
    {
        const string root = "1.41421356237309504880168872420969807856967187537694807317667973799073247846210703885038753432764157E-60 * i";
        var result = Roots("10^120 * x^2 = -2", $"{{ {root}, -{root} }}");
        Assert.Equal(CheckStatus.CheckedByNumbers, result.Status);
        Assert.StartsWith("whether 1.41421356237E-60i; -1.41421356237E-60i are the roots", Assert.Single(result.LeftOut));
    }

    /// <summary>With z = -1/2 + sqrt(3)/2 i + e there are 2 |z^2 + z + 1|/|2 z + 1| = 2 e to the closest root at most. So e can be half of 10^(-10) times the size of z.</summary>
    [Theory]
    [InlineData("0.866025403819", CheckStatus.CheckedByNumbers)]
    [InlineData("0.866025403834", CheckStatus.NotChecked)]
    public void HowCloseANumberHasToBe(string v, CheckStatus status)
    {
        Entity Rounded(string sign) => Entity.Number.Complex.Create(PeterO.Numbers.EDecimal.FromString("-0.500000000000000001"), PeterO.Numbers.EDecimal.FromString(sign + v));
        Assert.Equal(status, AnswerCheck.AreAllComplexRoots("x^2 + x + 1 = 0", "x", new Set.FiniteSet(Rounded(""), Rounded("-"))).Status);
    }

    /// <summary>Each of two numbers stands for all that is within its distance. So they are too close to each other up to the sum of both distances, here 2 * 0.866 * 10^(-10).</summary>
    [Theory]
    [InlineData("0.86602540395", "are too close to each other")]
    [InlineData("0.86602540396", "is not close to a root, by numbers")]
    public void HowCloseTwoNumbersCanBe(string v, string reason)
    {
        Entity Rounded(string v) => Entity.Number.Complex.Create(PeterO.Numbers.EDecimal.FromString("-0.500000000000000001"), PeterO.Numbers.EDecimal.FromString(v));
        Assert.EndsWith(reason, AnswerCheck.AreAllComplexRoots("x^2 + x + 1 = 0", "x", new Set.FiniteSet(Rounded("0.86602540378443864676372"), Rounded(v))).Reason);
    }

    /// <summary>What is not covered over the real numbers is said over the complex ones too.</summary>
    [Fact]
    public void WhatIsLeftOutOfTheRealOnesIsKept()
    {
        var result = Roots("x^3 = 2", "{ 2^(1/3) + (10^(-90))^20, (-1/2 + i * 1/2 * sqrt(3)) * 2^(1/3), (-1/2 - i * 1/2 * sqrt(3)) * 2^(1/3) }");
        Assert.Equal((CheckStatus.ProvedInPart, 2), (result.Status, result.LeftOut.Count));
        Assert.StartsWith("whether exp(1/3*ln(2)) + ", result.LeftOut[0]);
    }

    /// <summary>The engine's own answers.</summary>
    [Fact]
    public void AsTheEngineSolvesThem()
    {
        using var overTheComplex = MathS.Settings.Codomain.Set(Domain.Complex);
        foreach (var (equation, status) in new[]
        {
            ("x^2 + 1 = 0", CheckStatus.Proved), ("x^3 = 1", CheckStatus.Proved), ("a*x = b", CheckStatus.ProvedInPart), ("x^2 = a", CheckStatus.Proved), ("a*x^2 + b*x + c = 0", CheckStatus.ProvedInPart), ("a*(x^2 - 3) = 0", CheckStatus.ProvedInPart),
            // One rounded root is real. The other four are not.
            ("x^5 - x - 1 = 0", CheckStatus.ProvedInPart), ("x^4 + x + 1 = 0", CheckStatus.CheckedByNumbers), ("x^3 - 3*x + 1 = 0", CheckStatus.CheckedByNumbers)
        })
            Assert.Equal((equation, status), (equation, AnswerCheck.AreAllComplexRoots(equation.ToEntity(), "x", equation.ToEntity().Solve("x")).Status));
    }

    /// <summary>What is proved about x^5 - x - 1 is what is said, and it names the numbers about which nothing is proved.</summary>
    [Fact]
    public void RoundedNumbersThatAreNotReal()
    {
        Entity Rounded(string u, string v) => Entity.Number.Complex.Create(PeterO.Numbers.EDecimal.FromString(u), PeterO.Numbers.EDecimal.FromString(v));
        Entity[] roots = [Rounded("1.1673039782614186842560459", "0"), Rounded("0.18123244446987538390180024", "1.08395410131771066843034449"), Rounded("0.18123244446987538390180024", "-1.08395410131771066843034449"),
            Rounded("-0.76488443360058472602982319", "0.35247154603172624931794709"), Rounded("-0.76488443360058472602982319", "-0.35247154603172624931794709")];
        Checked Of(params Entity[] answer) => AnswerCheck.AreAllComplexRoots("x^5 - x - 1 = 0", "x", new Set.FiniteSet(answer));

        var result = Of(roots);
        Assert.Equal(CheckStatus.ProvedInPart, result.Status);
        Assert.Equal("x^5 - x - 1 = 0 has 5 different complex roots, 1 of them real; and the real roots of x^5 - x - 1 = 0 are exactly: one between 1.167303978144 and 1.167303978379", result.Claim);
        Assert.Equal("whether 0.181232444470 + 1.08395410132i; 0.181232444470 - 1.08395410132i; -0.764884433601 + 0.352471546032i; -0.764884433601 - 0.352471546032i are the other roots: by numbers, each is within 10^(-10) times its size of one", Assert.Single(result.LeftOut));

        Assert.Equal((CheckStatus.Refuted, "there are 5"), (Of(roots[..4]).Status, Of(roots[..4]).Reason));
        var withoutTheReal = Of([.. roots[1..], Rounded("1.25", "1.5000000000000000000000001")]);
        Assert.Equal((CheckStatus.Refuted, "there are 1 different real roots, and 0 are given"), (withoutTheReal.Status, withoutTheReal.Reason));
        var tooMany = Of([.. roots, Rounded("1.25", "1.5000000000000000000000001")]);
        Assert.Equal((CheckStatus.Refuted, "there are 4 such roots, and 5 are given"), (tooMany.Status, tooMany.Reason));
        // With a number that is not written out the same is not called refuted, as only the engine says that it is not real.
        Assert.Equal(CheckStatus.NotChecked, Of([.. roots[1..], 2 * roots[1]]).Status);
        // It is known that the claim about the real ones is false. So it is not named as one that is not known.
        Assert.Equal("NotChecked: there are 1 different real roots, and 0 are given", $"{Of([.. roots[1..], 2 * roots[1]])}");
        // In the 9th digit.
        var wrong = Of([.. roots[..4], Rounded("-0.76488443460058472602982319", "-0.35247154603172624931794709")]);
        Assert.Equal(CheckStatus.NotChecked, wrong.Status);
        Assert.EndsWith("is not close to a root, by numbers", wrong.Reason);
        // The same root twice, so one is missing.
        var twice = Of([.. roots[..4], Rounded("-0.76488443360058472602982320", "0.35247154603172624931794709")]);
        Assert.Equal(CheckStatus.NotChecked, twice.Status);
        Assert.EndsWith("are too close to each other", twice.Reason);
    }

    [Theory]
    [InlineData("x^2 + 1 = 0", "{ i }", "there are 2 different roots, and 1 are given")]
    [InlineData("x^2 + 1 = 0", "{ }", "there are 2 different roots, and 0 are given")]
    [InlineData("x^2 + 1 = 0", "{ i, -i, 1 }", "1 is not a root")]
    [InlineData("0 * x = 0", "{ 0, i }", "every number is a root of the zero polynomial")]
    [InlineData("0 * x = 0", "{ 2^(1/3) }", "every number is a root of the zero polynomial")]
    [InlineData("x^3 = 2", "{ 2^(1/3) }", "there are 3")]
    // Whatever 0^0 is, 3 is in the answer.
    [InlineData("x^2 = 1", "{ 3, 0^0 }", "3 is not a root")]
    [InlineData("x^3 = 2", "{ 2^(1/3), (-1/2 + i * 1/2 * sqrt(3)) * 2^(1/3), i }", "0 + sqrt(-1) is not a root")]
    [InlineData("(x^2 + 1) * (x^4 - 10x^2 + 1) = 0", "{ i, sqrt(3) - sqrt(2), sqrt(2) - sqrt(3), sqrt(2) + sqrt(3), -sqrt(2) - sqrt(3) }", "there are 6")]
    [InlineData("x^2 + a = 0", "{ sqrt(a), -sqrt(a) }", "")]
    [InlineData("x^2 = a", "{ sqrt(a) }", "")]
    [InlineData("x^2 + b^2 = 0", "{ 0 provided b = 0 }", "")]
    public void Refuted(string equation, string answer, string reason)
    {
        var result = Roots(equation, answer);
        Assert.Equal(CheckStatus.Refuted, result.Status);
        if (reason != "") Assert.Equal(reason, result.Reason);
    }

    [Theory]
    [InlineData("x > 2", "{ }", "x > 2 is not an equation")]
    [InlineData("x = 1", "{ 0^0 }", "no number was found for 0 ^ 0")]
    [InlineData("x^3 = 1", "{ 1, tan(pi/2) }", "no number was found for tan(pi / 2)")]
    [InlineData("0 * x = 0", "CC", "the answer is not a list of numbers")]
    [InlineData("x^2 = i", "{ sqrt(i), -sqrt(i) }", "x ^ 2 - i has i in it")]
    [InlineData("x^2 = sqrt(2)", "{ sqrt(sqrt(2)), -sqrt(sqrt(2)) }", "x ^ 2 - sqrt(2) has a square root")]
    [InlineData("x^4 = a", "{ sqrt(sqrt(a)) }", "it has a square root in a square root")]
    [InlineData("x^2 = a", "{ sqrt(a) provided a > 0, -sqrt(a) provided a > 0 }", "the condition a > 0 is not that two polynomials are equal, or not equal")]
    [InlineData("x^2 = a", "{ sqrt(a) provided a > 0 and b = 0 }", "the condition a > 0 and b = 0 is not that two polynomials are equal, or not equal")]
    // Of all three only the engine knows that they are not real, or real.
    [InlineData("x^3 = 2", "{ 2 * (-1/2 + i * 1/2 * sqrt(3)) * 2^(1/3), (-1/2 + i * 1/2 * sqrt(3)) * 2^(1/3), (-1/2 - i * 1/2 * sqrt(3)) * 2^(1/3) }", "there are 1 different real roots, and 0 are given")]
    [InlineData("x^3 = 2", "{ 2^(1/3), (1/2 + i * 1/2 * sqrt(3)) * 2^(1/3), (-1/2 - i * 1/2 * sqrt(3)) * 2^(1/3) }", "(1/2 + i * 1 / 2 * sqrt(3)) * 2 ^ (1/3) is not close to a root, by numbers")]
    [InlineData("x^3 = 2", "{ 2^(1/3), (-1/2 + i * 1/2 * sqrt(3)) * 2^(1/3), (-1/2 - i * 1/2 * sqrt(3)) * 2^(1/3), i * 2^(1/3) }", "there are 2 such roots, and 3 are given")]
    [InlineData("x^3 = 2", "{ 2^(1/3), ln(0) + i, i * ln(3) }", "no number was found for ln(0) + i")]
    // For complex a, domain(a, RR) has a value only where a is real.
    [InlineData("x = a", "{ domain(a, RR) }", "a variable has the codomain Real, and the claim is about complex numbers")]
    [InlineData("domain(x, RR)^2 = -1", "{ i, -i }", "a variable has the codomain Real, and the claim is about complex numbers")]
    [InlineData("x = 1", "{ domain(1, BB) }", "a part of the kind Integer has the codomain Boolean, which may change its value")]
    public void NotChecked(string equation, string answer, string reason)
        => Assert.Equal((CheckStatus.NotChecked, reason), (Roots(equation, answer).Status, Roots(equation, answer).Reason));

    /// <summary>An answer that is right over the real numbers is wrong over the complex ones, and the other way around. Each method says for which numbers its claim is.</summary>
    [Fact]
    public void TheTwoMethodsAskDifferentQuestions()
    {
        Assert.Equal((CheckStatus.Proved, CheckStatus.Refuted), (AnswerCheck.AreAllRealRoots("x^2 + 1 = 0", "x", "{ }").Status, Roots("x^2 + 1 = 0", "{ }").Status));
        Assert.Equal((CheckStatus.NotChecked, CheckStatus.Proved), (AnswerCheck.AreAllRealRoots("x^2 + 1 = 0", "x", "{ i, -i }").Status, Roots("x^2 + 1 = 0", "{ i, -i }").Status));
    }
}
