//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Core;
using AngouriMath.Extensions;
using Xunit;
using static AngouriMath.Entity;

namespace AngouriMath.Checking.Tests;

/// <summary>The solutions of equations with a letter that are not polynomials, over the real numbers.</summary>
public class SolutionsWithLettersTest
{
    private static Checked Check(string equation, string answer)
    {
        using var overTheReals = MathS.Settings.Codomain.Set(Domain.Real);
        return AnswerCheck.AreAllRealRoots(equation, "x", answer);
    }

    [Theory]
    // sqrt(u) = a
    [InlineData("sqrt(x) = a", "{ a^2 provided a >= 0 }")]
    [InlineData("sqrt(x) = a", "{ a^2 provided a > 0, 0 provided a = 0 }")]
    [InlineData("sqrt(x) = a + b", "{ (a + b)^2 provided a + b >= 0 }")]
    [InlineData("sqrt(x) + a = 0", "{ a^2 provided a <= 0 }")]
    [InlineData("sqrt(x) = -a^2 - 1", "{ }")]
    [InlineData("sqrt(x) = -a^2", "{ 0 provided a = 0 }")]
    [InlineData("sqrt(x) = -sqrt(a)", "{ 0 provided a = 0 }")]
    [InlineData("sqrt(x - a) = sqrt(b - x)", "{ (a + b)/2 provided b >= a }")]
    // |u| = a
    [InlineData("abs(x) = a", "{ a provided a >= 0, -a provided a >= 0 }")]
    [InlineData("abs(x - b) = a", "{ b + a provided a >= 0, b - a provided a >= 0 }")]
    [InlineData("abs(x) = abs(a)", "{ a, -a }")]
    [InlineData("abs(x + b) = -a^2", "{ -b provided a = 0 }")]
    // e^u = a and ln(u) = a
    [InlineData("e^x = a", "{ ln(a) provided a > 0 }")]
    [InlineData("2^(x - b) = a", "{ log(2, a) + b provided a > 0 }")]
    [InlineData("e^x = -a^2", "{ }")]
    [InlineData("ln(x) = a", "{ e^a }")]
    [InlineData("ln(b * x) = 3", "{ e^3/b }")]
    [InlineData("ln(x) = ln(a)", "{ a provided a > 0 }")]
    // u/v = a
    [InlineData("1/x = a", "{ 1/a }")]
    [InlineData("1/x = 2 * a", "{ 1/(2 * a) }")]
    [InlineData("x/x = a * x", "{ 1/a }")]
    [InlineData("1/(x - a) = 0", "{ }")]
    [InlineData("x + 1/x = a", "{ (a + sqrt(a^2 - 4))/2 provided a^2 >= 4, (a - sqrt(a^2 - 4))/2 provided a^2 >= 4 }")]
    [InlineData("1/x + 1/(x - a) = 0", "{ a/2 provided not a = 0 }")]
    [InlineData("e^(2 * x) + b * e^x = 0", "{ ln(-b) provided b < 0 }")]
    [InlineData("abs(x)^2 + a * abs(x) = 0", "{ 0, a provided a <= 0, -a provided a <= 0 }")]
    // t^n = a
    [InlineData("x^4 = a^4 + 1", "{ (a^4 + 1)^(1/4), -(a^4 + 1)^(1/4) }")]
    [InlineData("x^3 = e^a", "{ e^(a/3) }")]
    // There is no list of the solutions of sin(x) = a, but here there is none.
    [InlineData("sin(x) = a^2 + 2", "{ }")]
    [InlineData("cos(a * x) = -2", "{ }")]
    // A condition that never holds. So 7 is in no answer.
    [InlineData("sqrt(x) = a", "{ a^2 provided a >= 0, 7 provided a^2 < 0 }")]
    public void Proved(string equation, string answer)
    {
        var result = Check(equation, answer);
        Assert.Equal((CheckStatus.Proved, ""), (result.Status, string.Join(" | ", result.LeftOut)));
    }

    [Theory]
    [InlineData("sqrt(x) = a", "{ a^2 provided a >= 0 }", "the real solutions of sqrt(x) = a are exactly these numbers, where they have a value: a*a for every real a with a >= 0")]
    [InlineData("sqrt(x) = -a^2 - 1", "{ }", "sqrt(x) = -a*a - 1 has no real solutions")]
    [InlineData("sin(x) = a", "{ arcsin(a) }", "real solutions of sin(x) = a are: 2*arctan(a/(1 + sqrt(1 - a*a))) for every real a")]
    public void Claim(string equation, string answer, string claim) => Assert.Equal(claim, Check(equation, answer).Claim);

    [Theory]
    // For a below 0 the engine can have a real value where a part is not real.
    [InlineData("e^x = a", "{ ln(a) }", "a < 0: e ^ ln(a) can be a real number though a part of it is not real", "a = 0: e ^ ln(a) can be a real number though a part of it is infinite")]
    // For a = 0 the number has no value, and 0 is a solution.
    [InlineData("sqrt(x) = a", "{ a^3/a provided a >= 0 }", "with a = 0: it is not shown whether a*a is a solution")]
    [InlineData("sqrt(x) = a", "{ a^2 + ln(a) - ln(a) provided a >= 0 }", "with a >= 0: a = 0: a ^ 2 + ln(a) - ln(a) can be a real number though a part of it is infinite", "with a = 0: it is not shown whether a*a is a solution")]
    [InlineData("sqrt(x) = a", "{ a^2 + sqrt(a - 1) - sqrt(a - 1) provided a >= 0 }", "with a >= 0: a = 0; a > 0: a ^ 2 + sqrt(a - 1) - sqrt(a - 1) can be a real number though a part of it is not real", "with a >= 0 and a < 1: it is not shown whether a*a is a solution")]
    [InlineData("e^(a * x) = 1", "{ 0 provided not a = 0 }", "with a = 0: each number can be a solution, as far as it is shown")]
    // For a = 0 each number that is not below 0 is a solution.
    [InlineData("a * sqrt(x) = 0", "{ 0 }", "with a = 0: each number can be a solution, as far as it is shown", "x < 0, a = 0: a * sqrt(x) can be a real number though a part of it is not real")]
    [InlineData("b^2 * abs(x) = 0", "{ 0 }", "with b = 0: each number can be a solution, as far as it is shown")]
    [InlineData("sqrt(a^2 + b^2) * abs(x) = 0", "{ 0 }", "with a^2 + b^2 = 0: each number can be a solution, as far as it is shown")]
    [InlineData("sin(x) = a", "{ arcsin(a) }", "a < 0; a > 0: sin(arcsin(a)) can be a real number though a part of it is not real", "whether there are other solutions: it is not a polynomial equation for one function of x")]
    [InlineData("x^x = a", "{ 1 provided a = 1 }", "whether there are other solutions: it is not a polynomial equation for one function of x")]
    [InlineData("ln(x) * (e^x - a) = 0", "{ ln(a) provided a > 1 }", "with a > 1: a > 0: ln(ln(a)) * (e ^ ln(a) - a) can be a real number though a part of it is not real", "whether there are other solutions: it is not shown whether exp(0) is a solution")]
    [InlineData("ln(x) * (e^x - a) = 0", "{ 1 }", "with a > 0: it is not shown whether ln(a) is a solution", "x < 0, a > 0: ln(x) * (e ^ x - a) can be a real number though a part of it is not real", "x = 0, a > 0: ln(x) * (e ^ x - a) can be a real number though a part of it is infinite")]
    // For the engine 1/ln(0) is 0. That is no value of the number, so this is not wrong.
    [InlineData("1/x = ln(a)", "{ 1/ln(a) }", "a < 0: 1 / (1 / ln(a)) - ln(a) can be a real number though a part of it is not real", "a = 0: 1 / ln(a) can be a real number though a part of it is infinite")]
    // Two letters stand for sqrt(a) and sqrt(b).
    [InlineData("sqrt(x) + sqrt(a) = sqrt(b) + sqrt(a)", "{ b provided a >= 0 and b >= 0 }", "x < 0, a < 0, b < 0: sqrt(x) + sqrt(a) can be a real number though a part of it is not real")]
    [InlineData("a * e^x = b", "{ ln(b/a) provided b/a > 0 }", "with a = 0: nothing is shown, as the condition b / a > 0 has a division by 0", "with a = 0 and b = 0: each number can be a solution, as far as it is shown")]
    // These conditions are not read. So the claim is made without them.
    [InlineData("x = a", "{ a provided Im(sqrt(a)) = 0 }", "whether the condition Im(sqrt(a)) = 0 is right")]
    [InlineData("x = 5", "{ 5 provided not sqrt(a) < sqrt(a) }", "whether the condition not sqrt(a) < sqrt(a) is right")]
    [InlineData("x^2 = a", "{ sqrt(a) provided a >= 0, -sqrt(a) provided a >= 0, 7 provided sqrt(a) < sqrt(a) + 1 and a < 0 }", "whether 7 is a solution: without the condition sqrt(a) < sqrt(a) + 1 and a < 0 it is false: for x = 2, a = 2 the left side is larger")]
    // The place has no name if there is no letter in it.
    [InlineData("e^x = ln(2)", "{ ln(ln(2)) provided a > 0, ln(ln(2)) provided a <= 0 }", "with a > 0: e ^ ln(ln(2)) can be a real number though a part of it is not real", "with a <= 0: e ^ ln(ln(2)) can be a real number though a part of it is not real")]
    // It is wrong for a = 0 and x = 1, as 0^1 = 0. That comes first. And (-1)^1 is not 0.
    [InlineData("a^x = 0", "{ }", "x > 0, a = 0; x < 0, a < 0; x < 0, a = 0; and 3 more parts: a ^ x can have a value for a base that is not above 0")]
    // For a = -1 it is wrong for x = 2, and not for x = 0.
    [InlineData("a^x = 1", "{ 0 }", "a = 0: the equation has no real value", "a = 0, and perhaps others: the number has a value there, and the equation has none", "with a = 1: each number can be a solution, as far as it is shown",
        "x < 0, a < 0; x > 0, a < 0; x < 0, a = 0; and 3 more parts: a ^ x can have a value for a base that is not above 0")]
    // a = b and a = -b is a part of a = b.
    [InlineData("sqrt(x) * (a - b) = a^2 - b^2", "{ (a + b)^2 provided a + b >= 0 }", "with a = b: each number can be a solution, as far as it is shown",
        "with a != b and a^3 - a^2*b - a*b^2 + b^3 >= 0 and a < -b: it is not shown whether (-((-a)*a + b*b))/(a - b)*((-((-a)*a + b*b))/(a - b)) is a solution",
        "x < 0, a < 0, b < 0; x < 0, a = 0, b = 0; x < 0, a > 0, b > 0: sqrt(x) * (a - b) can be a real number though a part of it is not real")]
    // A polynomial, and no root that the kernel knows for those.
    [InlineData("x^3 = a", "{ a^(1/3) }", "a < 0; a = 0: a ^ (1/3) is 0 or a real root", "with a < 0: it is not shown whether -exp(1/3*ln(-a)) is a solution", "with a = 0: it is not shown whether 0 is a solution")]
    [InlineData("x^2 = pi * a", "{ sqrt(pi * a), -sqrt(pi * a) }", "a < 0: (sqrt(pi * a)) ^ 2 can be a real number though a part of it is not real", "a < 0: (-sqrt(pi * a)) ^ 2 can be a real number though a part of it is not real")]
    [InlineData("(x^2 + x + 1) * (x - a) = 0", "{ a, (-1 + sqrt(-3))/2 }", "whether (-1 + sqrt(-3)) / 2 is a solution: no numbers for the letters were found for which all of it has a value")]
    public void ProvedInPart(string equation, string answer, params string[] leftOut)
    {
        var result = Check(equation, answer);
        Assert.Equal((CheckStatus.ProvedInPart, string.Join(" | ", leftOut)), (result.Status, string.Join(" | ", result.LeftOut)));
    }

    /// <summary>A number is no solution where a side has no value. Such places are named also if they are not given by polynomials: 2 is no solution of (x^2 - 4)/(x - 2) = 0.</summary>
    [Theory]
    [InlineData("(x^2 - a)/(x - 2) = 0", "{ sqrt(a) provided a >= 0, -sqrt(a) provided a >= 0 }", "with sqrt(a) - 2 = 0: the equation has no value")]
    [InlineData("(x - a)/(abs(x) - 77) = 0", "{ a }", "with sqrt(a*a) - 77 = 0: the equation has no value")]
    [InlineData("(x - a)/(cos(a) - 1/3) = 0", "{ a }", "with cos(a) - 1/3 = 0: the equation has no value")]
    [InlineData("(ln(x) - a)/(a - ln(2)) = 0", "{ e^a }", "with a - ln(2) = 0: the equation has no value")]
    public void WhereTheEquationHasNoValue(string equation, string answer, string place)
    {
        var result = Check(equation, answer);
        Assert.Equal(CheckStatus.ProvedInPart, result.Status);
        Assert.Equal([place], result.LeftOut);
    }

    /// <summary>Here it is shown that there is no such place.</summary>
    [Theory]
    [InlineData("(x^2 - a)/(x^2 + 1) = 0", "{ sqrt(a) provided a >= 0, -sqrt(a) provided a >= 0 }")]
    [InlineData("(abs(x) - a)/(sqrt(a) + 1) = 0", "{ a provided a >= 0, -a provided a >= 0 }")]
    [InlineData("(e^x - a)/(e^x + 1) = 0", "{ ln(a) provided a > 0 }")]
    public void WhereTheEquationHasAValue(string equation, string answer) => Assert.Equal((CheckStatus.Proved, 0), (Check(equation, answer).Status, Check(equation, answer).LeftOut.Count));

    [Theory]
    // Not a solution for all a.
    [InlineData("sqrt(x) = a", "{ a^2 }", "a real solution of sqrt(x) = a is: a*a for every real a", "for x = 1, a = -1 the left side is larger")]
    [InlineData("abs(x) = a", "{ a, -a }", "a real solution of sqrt(x*x) = a is: a for every real a", "for x = -1, a = -1 the left side is larger")]
    [InlineData("sqrt(x) = a", "{ a^2 provided a >= 0, 7 provided a = 1000 }", "a real solution of sqrt(x) = a is: 7 for a = 1000", "for x = 7 the right side is larger")]
    [InlineData("e^x = a", "{ ln(a) provided a > 0, 0 }", "a real solution of exp(x) = a is: 0 for every real a", "for x = 0, a = 2 the right side is larger")]
    // The solution 0 is missing for a = 0, and so on.
    [InlineData("sqrt(x) = a", "{ a^2 provided a > 0 }", "with a = 0: sqrt(x) = 0 has no real solutions", "0 is a solution too")]
    [InlineData("sqrt(x) = a", "{ a^2 provided a >= 0 and not a = 7/3 }", "with a = 7/3: sqrt(x) = 7/3 has no real solutions", "49/9 is a solution too")]
    [InlineData("sqrt(x) = a", "{ }", "with a = 0: sqrt(x) = 0 has no real solutions", "0 is a solution too")]
    [InlineData("abs(x) = a", "{ a provided a >= 0 }", "with a = 3: the real solutions of sqrt(x*x) = 3 are exactly: 3", "-3 is a solution too")]
    [InlineData("sqrt(x) = a + b", "{ (a + b)^2 provided a + b > 0 }", "with a = 0 and b = 0: sqrt(x) = 0 has no real solutions", "0 is a solution too")]
    [InlineData("abs(x) = abs(a)", "{ a }", "with a = 1: the real solutions of sqrt(x*x) = sqrt(1) are exactly: 1", "-1 is a solution too")]
    [InlineData("e^x = a", "{ }", "with a = 3: exp(x) = 3 has no real solutions", "ln(3) is a solution too")]
    [InlineData("e^x = a/b", "{ ln(a/b) provided a > 0 and b > 0 }", "with a = -3 and b = -1/2: exp(x) = 6 has no real solutions", "ln(6) is a solution too")]
    [InlineData("x^4 = a^4 + 1", "{ (a^4 + 1)^(1/4) }", "with a = 0: the real solutions of x*x*x*x = 1 are exactly: exp(1/4*ln(1))", "-1 is a solution too")]
    [InlineData("abs(x)^2 + a * abs(x) = 0", "{ a provided a <= 0, -a provided a <= 0 }", "with a = 1: sqrt(x*x)*sqrt(x*x) + 1*sqrt(x*x) = 0 has no real solutions", "0 is a solution too")]
    [InlineData("abs(x)^2 + a * abs(x) = 0", "{ 0 }", "with a = -3: the real solutions of sqrt(x*x)*sqrt(x*x) + (-3)*sqrt(x*x) = 0 are exactly: 0", "3 is a solution too")]
    [InlineData("e^(2 * x) + 1 = a * e^x", "{ ln((a + sqrt(a^2 - 4))/2) provided a >= 2 }", "with a = 3: the real solutions of exp(2*x) + 1 = 3*exp(x) are exactly: ln((3 + sqrt(5))/2)", "ln(3/2 - sqrt(5/4))/1 is a solution too")]
    [InlineData("x + 1/x = a", "{ (a + sqrt(a^2 - 4))/2 provided a^2 >= 4 }", "with a = -3: the real solutions of x + 1/x = -3 are exactly: (-3 + sqrt(5))/2", "-3/2 - sqrt(5/4) is a solution too")]
    [InlineData("a * sqrt(x) = 0", "{ 0 provided a = 5 }", "with a = -3: (-3)*sqrt(x) = 0 has no real solutions", "0 is a solution too")]
    // The equation has no value there. For the engine these are answers.
    [InlineData("x^2/x = b", "{ b }", "with b = 0: the real solutions of x*x/x = 0 are exactly: 0", "for x = 0 the left side has no real value")]
    [InlineData("a/x = 1", "{ a }", "with a = 0: the real solutions of 0/x = 1 are exactly: 0", "for x = 0 the left side has no real value")]
    [InlineData("((b - 7) * x + b^2)/(1/(x - a)) = 0", "{ -b^2/(b - 7) }", "with a = 0 and b = 0: the real solutions of ((-7)*x + 0)/(1/(x + 0)) = 0 are exactly: 0", "for x = 0 the left side has no real value")]
    public void Refuted(string equation, string answer, string claim, string reason)
    {
        var result = Check(equation, answer);
        Assert.Equal((CheckStatus.Refuted, claim, reason), (result.Status, result.Claim, result.Reason));
    }

    [Theory]
    // Each number but 0 is a solution for a = 1.
    [InlineData("x/x = a", "{ }", "it is not shown that there are no solutions: with a = 1: each number can be a solution, as far as it is shown")]
    [InlineData("sin(x) = a * x + 3", "{ }", "it is not shown that there are no solutions: it is not a polynomial equation for one function of x")]
    [InlineData("sqrt(a) = 1", "{ }", "it is not shown that there are no solutions: x is not in it")]
    [InlineData("sqrt(x) = a", "{ x }", "the answer has x in it")]
    [InlineData("sqrt(x) = a", "{ a^2 provided b }", "without the condition b it is false: for x = 2, a = -1, b = 2 the left side is larger")]
    [InlineData("sqrt(x) = a", "{ 1/0 }", "no numbers for the letters were found for which all of it has a value")]
    [InlineData("sqrt(x) = a", "{ i }", "i is not a real number that can be written exactly")]
    // Without i this is the right answer.
    [InlineData("e^x = -a^2", "{ i }", "i is not a real number that can be written exactly")]
    [InlineData("floor(x) = a", "{ a }", "Floorf has no counterpart in the kernel")]
    public void NotChecked(string equation, string answer, string reason)
    {
        var result = Check(equation, answer);
        Assert.Equal((CheckStatus.NotChecked, "", reason), (result.Status, result.Claim, result.Reason));
    }

    [Fact]
    public void OverTheComplexNumbers()
        => Assert.Equal((CheckStatus.NotChecked, "1 / x - a has x below a line"), AnswerCheck.AreAllComplexRoots("1/x = a", "x", "{ 1/a }") is var result ? (result.Status, result.Reason) : default);

    /// <summary>The claim has the letters of the kernel, and says which variables these are.</summary>
    [Fact]
    public void OtherNames()
        => Assert.Equal("the real solutions of sqrt(x) = a are exactly these numbers, where they have a value: a*a for every real a with a >= 0. Here x stands for y, a stands for x_1", AnswerCheck.AreAllRealRoots("sqrt(y) = x_1", "y", "{ x_1^2 provided x_1 >= 0 }").Claim);

    /// <summary>The first number is missing at 18 places. That is more than are kept, and the others are there at 17 of these. So it is missing for a = 18.</summary>
    [Fact]
    public void ManyPlaces()
    {
        var answer = $"{{ a^2 provided a >= 0 and {string.Join(" and ", Enumerable.Range(1, 18).Select(k => $"not a = {k}"))}, {string.Join(", ", Enumerable.Range(1, 17).Select(k => $"a^2 provided a = {k}"))} }}";
        var result = Check("sqrt(x) = a", answer);
        Assert.Equal(CheckStatus.ProvedInPart, result.Status);
        Assert.EndsWith(" and a != 17: it is not shown whether a*a is a solution", result.LeftOut[^1]);
    }

    /// <summary>The work is counted, so a long question ends.</summary>
    [Fact]
    public void TooMuch()
    {
        Assert.Equal("it has more than 40 numbers", Check("sqrt(x) = a", $"{{ {string.Join(", ", Enumerable.Range(0, 41).Select(k => $"a + {k}"))} }}").Reason);
        // Without a limit there would be 4^8 places where a solution can be missing.
        Assert.Equal(CheckStatus.Refuted, Check("sqrt(x) = a", $"{{ {string.Join(", ", Enumerable.Range(0, 8).Select(k => $"a^2 provided a > {k} and b < {k} and c^2 > {k} and a * b * c > {k}"))} }}").Status);
        var sum = string.Join(" + ", Enumerable.Range(0, 9).Select(k => $"sqrt(x + {k} * a)"));
        Assert.NotEqual(CheckStatus.Proved, Check($"{sum} = b", "{ }").Status);
        // The kernel does not find that (a + b)^4 + 1 is above 0, and that is much work each time.
        var conditions = "abcdfg".SelectMany(one => "abcdfg".Where(other => other > one).Select(other => $"({one} + {other})^4 + 1 > 0"));
        Assert.Contains("whether there are other solutions: the work for one check is used up", Check("sqrt(x) = a", $"{{ a^2 provided a >= 0 and {string.Join(" and ", conditions)} }}").LeftOut);
    }
}
