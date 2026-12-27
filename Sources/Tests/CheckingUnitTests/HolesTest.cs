//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Kernel;
using Xunit;

namespace AngouriMath.Checking.Tests;

/// <summary>Where a term has no value.</summary>
public class HolesTest
{
    /// <summary>"Zero" is that there is no value where the polynomial is 0, and "derivative" that only the derivative by the rules has none.</summary>
    [Theory]
    [InlineData("1/(a - b)", "a - b Zero")]
    [InlineData("1/(a * (b - 1))", "b - 1 Zero, a Zero")]
    [InlineData("1/(a/b)", "a Zero, b Zero")]
    [InlineData("ln(a)", "a AtMostZero")]
    [InlineData("ln(abs(a))", "a Zero, a Zero derivative")]
    [InlineData("sqrt(a - 1)", "a - 1 Negative, a - 1 Zero derivative")]
    [InlineData("abs(a)", "a Zero derivative")]
    [InlineData("1/sqrt(a)", "a AtMostZero, a Zero derivative")]
    // 2 a - 2 b is another number than a - b, and has the same sign. b - a has the other one.
    [InlineData("1/(2 * a - 2 * b) + sqrt(a - b)", "a - b AtMostZero, a - b Zero derivative")]
    [InlineData("ln(a - b) + ln(b - a)", "-a + b AtMostZero, a - b AtMostZero")]
    [InlineData("1/(b + 0 * sin(a))", "b Zero")]
    // A square is above 0 or 0.
    [InlineData("ln((a - b)^2)", "a - b Zero")]
    [InlineData("ln((a - b)^2 * b)", "a^2*b - 2*a*b^2 + b^3 AtMostZero")]
    // 1/a + 1/b is (a + b)/(a b).
    [InlineData("1/(1/a + 1/b)", "a + b Zero, b Zero, a Zero")]
    [InlineData("1/(1/a - 2/a + b)", "a*b - 1 Zero, a Zero")]
    [InlineData("1/(a/b/(b/c) + 1)", "a*c + b^2 Zero, b Zero, c Zero")]
    [InlineData("ln(a/b)", "a*b AtMostZero, b Zero")]
    [InlineData("sqrt(a/b)", "a*b Negative, b Zero, a Zero derivative")]
    // It has no value for any numbers, so no others are named.
    [InlineData("1/(b + a/(c - c))", "0 Zero")]
    // Not a polynomial, and one with too many terms.
    [InlineData("1/(b + sin(a))", "")]
    [InlineData("1/((a + b + c)^10 + 1/a)", "a Zero")]
    [InlineData("a * b + e^a + sin(b)", "")]
    // This many terms are read if nothing is divided.
    [InlineData("1/((a + b)^60 - (a + b)^60 + a)", "a Zero")]
    public void Of(string term, string holes)
    {
        Entity e = term;
        var of = Holes.Of(new Translation("x", e, e).Of(e)!, true, new Work(1_000_000));
        Assert.Equal(holes, string.Join(", ", of.Select(hole => $"{hole.Polynomial} {hole.Signs}{(hole.OnlyDerivative ? " derivative" : "")}")));
        Assert.Equal(of.Where(hole => !hole.OnlyDerivative), Holes.Of(new Translation("x", e, e).Of(e)!, false, new Work(1_000_000)));
    }
}
