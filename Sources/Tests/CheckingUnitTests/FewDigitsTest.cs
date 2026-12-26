//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath;
using AngouriMath.Checking;
using AngouriMath.Extensions;
using PeterO.Numbers;
using Xunit;
using static AngouriMath.Entity;

namespace AngouriMath.Tests.Checking;

/// <summary>Rounded numbers with too few digits. They are not called wrong if a solution agrees with the digits that they have.</summary>
public sealed class FewDigitsTest
{
    // Not by the setting for the digits: the engine keeps some numbers for as long as the process runs, and other tests would get them. A number that is written in a text such as "1.2" is a fraction, 6/5.
    private static Entity Rounded(string u, string v = "0")
    {
        using var _ = MathS.Settings.DowncastingEnabled.Set(false);
        return v == "0" ? Number.Real.Create(EDecimal.FromString(u)) : Number.Complex.Create(EDecimal.FromString(u), EDecimal.FromString(v));
    }

    // "~1.2" is a rounded number, and "~1.2 0.5" is 1.2 + 0.5 i.
    private static Set Numbers(string all)
        => new Set.FiniteSet(all.Split(", ").Select(one => one[0] != '~' ? one.ToEntity() : one[1..].Split(' ') is [var u, var v] ? Rounded(u, v) : Rounded(one[1..])));

    [Theory]
    // The solution is 1.16730397826...
    [InlineData("x^5 - x - 1 = 0", "~1.1673040", "NotChecked: 1.1673040 has only 8 digits, and 11 are needed")]
    [InlineData("x^5 - x - 1 = 0", "~1.1673", "NotChecked: 1.1673 has only 5 digits, and 11 are needed")]
    [InlineData("x^5 - x - 1 = 0", "~1.2", "NotChecked: 1.2 has only 2 digits, and 11 are needed")]
    // Cut after the first digit behind the point, and not rounded there.
    [InlineData("x^5 - x - 1 = 0", "~1.1", "NotChecked: 1.1 has only 2 digits, and 11 are needed")]
    [InlineData("x^5 - x - 1 = 0", "~1.3", "Refuted: 1.3 has only 2 digits, and even so no solution is close enough")]
    [InlineData("x^5 - x - 1 = 0", "~1.0", "Refuted: 1.0 has only 2 digits, and even so no solution is close enough")]
    [InlineData("x^5 - x - 1 = 0", "1.2", "Refuted: 6/5 is not a root")]
    // 10 digits are too few, as the solution is 2.6 10^(-10) away from this one. 11 are always enough.
    [InlineData("x^5 - x - 1 = 0", "~1.167303978", "NotChecked: 1.167303978 has only 10 digits, and 11 are needed")]
    [InlineData("x^5 - x - 1 = 0", "~1.1673039783", "Proved: ")]
    [InlineData("x^5 - x - 1 = 0", "~1.1673039785", "Refuted: (1167303978383/1000000000000, 1167303978617/1000000000000) holds 0 different roots")]
    // Before the point, and behind many zeros.
    [InlineData("x^2 - 1522756 = 0", "~1.23E+3, ~-1.23E+3", "NotChecked: 1.23E+3 has only 3 digits, and 11 are needed")]
    [InlineData("x^2 - 1522756 = 0", "~1.25E+3, ~-1.25E+3", "Refuted: 1.25E+3 has only 3 digits, and even so no solution is close enough")]
    [InlineData("x = 1/70000", "~0.000014", "NotChecked: 0.000014 has only 2 digits, and 11 are needed")]
    [InlineData("x = 1/70000", "~0.000016", "Refuted: 0.000016 has only 2 digits, and even so no solution is close enough")]
    [InlineData("3*x = 1", "~0.3", "NotChecked: 0.3 has only 1 digit, and 11 are needed")]
    // A fraction can be right with few digits.
    [InlineData("2*x = 3", "~1.5", "Proved: ")]
    // Next to it something else is wrong.
    [InlineData("x^2 - 2 = 0", "~1.41, ~-1.41", "NotChecked: 1.41 has only 3 digits, and 11 are needed")]
    [InlineData("x^2 - 2 = 0", "~1.41", "Refuted: there are 2 different real roots, and the numbers of the answer agree with 1 of them")]
    [InlineData("x^2 - 2 = 0", "~1.41, -3/2", "Refuted: -3/2 is not a root")]
    [InlineData("x^2 - 2 = 0", "~1.41, ~-1.4142135630", "Refuted: (-707106781571/500000000000, -707106781429/500000000000) holds 0 different roots")]
    [InlineData("x^2 - 2 = 0", "~1.41, -sqrt(2)", "NotChecked: 1.41 has only 3 digits, and 11 are needed")]
    // 1.21 and 1.22 are both 1.2. And 1.21 and 1.29 are 1.2 and 1.3.
    [InlineData("(100*x - 121)*(100*x - 122) = 0", "~1.2", "NotChecked: 1.2 has only 2 digits, and 11 are needed")]
    [InlineData("(100*x - 121)*(100*x - 129) = 0", "~1.2, ~1.3", "NotChecked: 1.2 has only 2 digits, and 11 are needed")]
    [InlineData("(100*x - 121)*(100*x - 129)*(x - 2) = 0", "~1.3, ~1.2", "Refuted: there are 3 different real roots, and the numbers of the answer agree with 2 of them")]
    // Between 1.1 and 1.4 every place counts, whichever number comes first.
    [InlineData("(100*x - 115)*(100*x - 135) = 0", "~1.3, ~1.2", "NotChecked: 1.3 has only 2 digits, and 11 are needed")]
    [InlineData("(100*x - 135)*(100*x - 145) = 0", "~1.4, 27/20", "NotChecked: 1.4 has only 2 digits, and 11 are needed")]
    // The solution is just as far away as 2.4 can be. It is not called wrong then.
    [InlineData("2*x = 5", "~2.4", "NotChecked: 2.4 has only 2 digits, and 11 are needed")]
    // Only the engine knows that (-8)^(1/3) is -2.
    [InlineData("(x^5 - x - 1)*(x + 2) = 0", "~1.1673040, (-8)^(1/3)", "NotChecked: the kernel finds no real number for (-8) ^ (1/3), and by numbers 1.1673040 is not close to a root; 1.1673040 has only 8 digits, and 11 are needed")]
    // Not a polynomial.
    [InlineData("ln(x) = 1", "~2.7182818", "NotChecked: 2.7182818 has only 8 digits, and 11 are needed")]
    [InlineData("ln(x) = 1", "~2.9", "Refuted: 2.9 is not close to a solution, also if it stands for all numbers with the same digits")]
    [InlineData("ln(x) = 1", "~2.7182818290", "Refuted: 2.7182818290 is not close to a solution")]
    [InlineData("ln(x)^2 = 1", "~2.718", "Refuted: exp(-1) is a solution too")]
    [InlineData("ln(x)^2 = 1", "~2.718, e^(-1)", "ProvedInPart: ")]
    [InlineData("ln(x)^2 = 1", "~2.718, 1/3", "Refuted: for x = 1/3 the left side is larger")]
    public void Real(string equation, string answer, string text)
    {
        var result = AnswerCheck.AreAllRealRoots(equation, "x", Numbers(answer));
        Assert.Equal(text, $"{result.Status}: {result.Reason}");
        // The claim for 10 digits is known to be false, so it is not named as one that is not known.
        if (result.Status == CheckStatus.NotChecked) Assert.Equal("", result.Claim);
    }

    /// <summary>The number is named, and nothing is said about it.</summary>
    [Fact]
    public void NextToASolution()
        => Assert.Equal("whether 2.718 is a solution: 2.718 has only 4 digits, and 11 are needed", AnswerCheck.AreAllRealRoots("ln(x)^2 = 1", "x", Numbers("~2.718, e^(-1)")).LeftOut[0]);

    [Theory]
    // The solutions are -1/2 + 0.866... i and -1/2 - 0.866... i.
    [InlineData("x^2 + x + 1 = 0", "~-0.50 0.87, ~-0.50 -0.87", "NotChecked: -0.50 + 0.87i is not close to a root, by numbers; -0.50 + 0.87i has only 2 digits, and 11 are needed")]
    // One part has enough digits, and the other has not.
    [InlineData("x^2 + x + 1 = 0", "~-0.51 0.866025403784, ~-0.51 -0.866025403784", "NotChecked: -0.51 + 0.866025403784i is not close to a root, by numbers; -0.51 + 0.866025403784i has only 2 digits, and 11 are needed")]
    // Two numbers for one solution, or one number for both.
    [InlineData("x^2 + x + 1 = 0", "~-0.50 0.87, ~-0.50 0.86, ~-0.50 -0.87", "NotChecked: -0.50 + 0.87i has only 2 digits, and 11 are needed")]
    [InlineData("x^2 + x + 1 = 0", "~-0.50 0.87", "NotChecked: -0.50 + 0.87i has only 2 digits, and 11 are needed")]
    [InlineData("x^2 + x + 1 = 0", "~-0.50 0.87, ~-0.50 -0.87, ~2.5 2.5", "Refuted: there are 2 such roots, and 3 are given")]
    // One solution is real: 1.2599... The other two are not.
    [InlineData("x^3 = 2", "~1.26, ~-0.63 1.09, ~-0.63 -1.09", "NotChecked: 1.26 has only 3 digits, and 11 are needed")]
    [InlineData("x^3 = 2", "~1.28, ~-0.63 1.09, ~-0.63 -1.09", "Refuted: 1.28 has only 3 digits, and even so no solution is close enough")]
    [InlineData("x^3 = 2", "~1.28, ~-0.63 1.09", "Refuted: 1.28 has only 3 digits, and even so no solution is close enough")]
    // A real number does not stand for one that is not real.
    [InlineData("x^3 = 2", "~1.26", "Refuted: there are 2")]
    [InlineData("(2*x - 3)*(x^2 + 1) = 0", "~1.5, i", "Refuted: there are 2")]
    [InlineData("(2*x - 3)*(x^2 + 1) = 0", "~1.5, i, -i", "Proved: ")]
    public void Complex(string equation, string answer, string text)
    {
        var result = AnswerCheck.AreAllComplexRoots(equation, "x", Numbers(answer));
        Assert.Equal(text, $"{result.Status}: {result.Reason}");
    }

    /// <summary>From 1 to 2 the integral of 1/x is ln(2) = 0.693147180559...</summary>
    [Theory]
    [InlineData("1/x", "~0.69314718", "NotChecked: 0.69314718 has only 8 digits, and 11 are needed")]
    [InlineData("1/x", "~0.69314720", "Refuted: the integral is F(b) - F(a), and that is smaller")]
    [InlineData("1/x", "~0.69314718060", "Proved: ")]
    [InlineData("1/x", "~0.69314718080", "Refuted: the integral is F(b) - F(a), and that is smaller")]
    // There is no integral, so no number is right.
    [InlineData("1/(x - 1)", "~0.7", "Refuted: ")]
    public void Integral(string f, string value, string text)
    {
        var result = AnswerCheck.IsDefiniteIntegral(f, "x", 1, 2, Numbers(value).DirectChildren[0]);
        Assert.StartsWith(text, $"{result.Status}: {result.Reason}");
    }
}
