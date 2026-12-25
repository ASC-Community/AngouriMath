//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Kernel;
using Xunit;
using Xunit.Abstractions;
using static AngouriMath.Entity;
using Fraction = AngouriMath.Kernel.Rational;
using Rational = AngouriMath.Entity.Number.Rational;

namespace AngouriMath.Checking.Tests;

/// <summary>The two rules of the translation, for compositions of all nodes that have a term, against the engine's own values.</summary>
public class RulesTest(ITestOutputHelper output)
{
    private static readonly Fraction[] Numbers = [0, 1, -1, 2, -2, 3, -3, new(1, 2), new(-1, 2), new(1, 8), -8, 8, new(-7, 3)];

    private static readonly string[] OfOne =
        ["sin(u)", "cos(u)", "tan(u)", "cotan(u)", "sec(u)", "cosec(u)", "arcsin(u)", "arccos(u)", "arctan(u)", "arccotan(u)", "arcsec(u)", "arccosec(u)", "abs(u)", "sgn(u)",
         "ln(u)", "e^u", "log(2, u)", "log(u, 2)", "log(1/3, u)", "2^u", "sqrt(u)", "u^2", "u^3", "u^0", "u^(-1)", "u^(-2)", "u^(-1/2)", "u^(3/2)", "u^(1/3)", "u^(2/3)", "u^(-1/3)", "u^(1/4)", "u^(1/6)",
         "u^(2/11)", "u^pi", "-u"];
    private static readonly string[] OfTwo = ["u + v", "u - v", "u * v", "u / v", "u + v", "u * v", "u ^ v", "log(u, v)"];
    private static readonly string[] Leaves = ["x", "x", "x", "y", "x_1", "0", "1", "-1", "2", "1/2", "-3/2", "pi", "e", "ln(0)", "ln(-1)", "log(-1, 0)"];

    private static Entity Read(string text) => MathS.FromString(text, useCache: true);

    private static Entity Random(Random random, int depth)
    {
        if (depth == 0 || random.Next(8) == 0) return Read(Leaves[random.Next(Leaves.Length)]);
        var u = Random(random, depth - 1);
        return random.Next(5) < 3 ? In(OfOne[random.Next(OfOne.Length)], u, 0) : In(OfTwo[random.Next(OfTwo.Length)], u, Random(random, depth - 1));
    }

    private static Entity In(string text, Entity u, Entity v) => Read(text).Replace(node => node is Variable { Name: "u" } ? u : node is Variable { Name: "v" } ? v : node);

    // The nodes are taken as they are, as the engine does not simplify them here.
    private List<string> Broken(int compositions, int seed, Func<Entity, Entity>? change = null)
    {
        var (random, counts, broken) = (new Random(seed), new Rules.Counts(), new List<string>());
        for (var k = 0; k < compositions && (change is null || broken.Count == 0); k++)
        {
            var e = Random(random, 1 + k % 3);
            for (var point = 0; point < 4; point++)
                if (Rules.Broken(e, new[] { "x", "y", "x_1" }.ToDictionary(name => name, _ => Numbers[random.Next(Numbers.Length)]), counts, change) is { } what) { broken.Add(what); break; }
        }
        output.WriteLine($"{compositions} compositions: {counts.Equal} equal values, {counts.LeftOut} values of the engine that are said to be left out, {counts.NoValue} without a real value, {counts.NotDecided} not decided, {counts.RoundedAway} too large or small for the engine, {counts.Refused} refused, {broken.Count} broken");
        foreach (var one in broken.Take(40)) output.WriteLine(one);
        return broken;
    }

    // More of them, or others, with these two variables.
    private static int Setting(string name, int otherwise) => int.TryParse(Environment.GetEnvironmentVariable(name), out var value) ? value : otherwise;

    [Fact]
    public void TheRulesHoldForCompositions() => Assert.Empty(Broken(Setting("CHECKING_COMPOSITIONS", 3000), Setting("CHECKING_SEED", 1)));

    /// <summary>Each function of what can be 0, not real, infinite, or infinite times i. These are the values that go wrong most easily, so they are not left to chance.</summary>
    [Theory]
    [InlineData("x")]
    [InlineData("ln(x)")]
    [InlineData("sqrt(x)")]
    [InlineData("log(-1, x)")]
    public void TheRulesHoldForSpecialValues(string inside)
    {
        Fraction[] numbers = [0, 1, -1, new(1, 2), 8, -8];
        var counts = new Rules.Counts();
        Assert.Empty(OfOne.SelectMany(f => numbers.Select(x => Rules.Broken(In(f, Read(inside), 0), new Dictionary<string, Fraction> { ["x"] = x }, counts))).OfType<string>());
        Assert.Equal(0, counts.Refused);
    }

    /// <summary>Each function of each function of a value that is infinite, 0, not real, or none, and each two of these together. The engine has 0 for ln(1/ln(0)) times 0.</summary>
    [Fact]
    public void TheRulesHoldForFunctionsOfInfinities()
    {
        var (counts, broken) = (new Rules.Counts(), new List<string>());
        var special = new[] { "ln(0)", "-ln(0)", "log(-1, 0)", "1/0", "0", "ln(-1)", "1" }.Select(Read).ToList();
        foreach (var inside in special.Concat(special.SelectMany(s => OfOne.Select(f => In(f, s, 0)))))
        {
            foreach (var f in OfOne) Look(In(f, inside, 0));
            foreach (var f in OfTwo.Distinct()) foreach (var s in special) { Look(In(f, inside, s)); Look(In(f, s, inside)); }
        }
        output.WriteLine($"{counts.LeftOut} left out, {broken.Count} broken");
        foreach (var one in broken.Take(40)) output.WriteLine(one);
        Assert.Empty(broken);

        void Look(Entity e) { if (Rules.Broken(e, new Dictionary<string, Fraction>(), counts) is { } what) broken.Add(what); }
    }

    /// <summary>Whether the first test sees an error. Each of these is made in what the translation gets, while the engine gets the entity as it is.</summary>
    [Theory]
    [InlineData("arccot(u) from 0 to pi, as many books have it", "arccotan(u)", "pi/2 - arctan(u)")]
    [InlineData("the two functions with similar names", "sec(u)", "cosec(u)")]
    [InlineData("base and number of a logarithm the wrong way around", "log(u, v)", "log(v, u)")]
    [InlineData("nothing is said about sgn(0)", "sgn(u)", "u / abs(u)")]
    [InlineData("nothing is said about a base below 0", "log(u, v)", "ln(abs(v)) / ln(abs(u))")]
    [InlineData("the sides of a difference", "u - v", "v - u")]
    [InlineData("two names become one letter", "y", "x")]
    public void AnErrorIsSeen(string error, string right, string wrong)
    {
        var (from, to) = (Read(right), Read(wrong));
        Assert.True(Broken(3000, 1, e => e.Replace(node => Changed(node) ?? node)).Count > 0, error);

        Entity? Changed(Entity node)
        {
            if (from is Variable) return node == from ? to : null;
            if (node.GetType() != from.GetType()) return null;
            var (u, v) = (node.DirectChildren[0], node.DirectChildren.Count > 1 ? node.DirectChildren[1] : 0);
            return to.Replace(leaf => leaf is Variable { Name: "u" } ? u : leaf is Variable { Name: "v" } ? v : leaf);
        }
    }

    [Fact]
    public void AChangeOfNothingIsNotSeen() => Assert.Empty(Broken(300, 1, e => e.Replace(node => node)));
}
