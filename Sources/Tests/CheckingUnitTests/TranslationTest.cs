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
using static AngouriMath.Entity;

namespace AngouriMath.Checking.Tests;

/// <summary>Single terms, letters and refusals.</summary>
public class TranslationTest
{
    private static Entity Read(string text) => MathS.FromString(text, useCache: false);
    private static (Term? Term, Translation By) Of(Entity e, string x = "x") => new Translation(x, e) is var by ? (by.Of(e), by) : default;

    // What the book of the kernel says is on the right. RulesTest compares the values.
    [Theory]
    [InlineData("3/4 - x", "3/4 - x")]
    [InlineData("e^(2x)", "exp(2*x)")]
    [InlineData("(e^x)^3", "exp(3*x)")]
    [InlineData("x^3", "x*x*x")]
    [InlineData("x^(-2)", "1/(x*x)")]
    [InlineData("x^0", "x/x")]
    [InlineData("x^(3/2)", "sqrt(x)*sqrt(x)*sqrt(x)")]
    [InlineData("x^(1/3)", "exp(1/3*ln(x))")]
    [InlineData("2^x", "exp(x*ln(2))")]
    [InlineData("2^(-3)", "1/8")]
    [InlineData("log(10, x)", "ln(x)/ln(10)")]
    [InlineData("ln(x)", "ln(x)")]
    [InlineData("tan(x)", "sin(x)/cos(x)")]
    [InlineData("cotan(x)", "cos(x)/sin(x)")]
    [InlineData("sec(x)", "1/cos(x)")]
    [InlineData("cosec(x)", "1/sin(x)")]
    [InlineData("arctan(x)", "arctan(x)")]
    [InlineData("arccotan(x)", "arctan(1/x)")]
    [InlineData("arcsin(x)", "2*arctan(x/(1 + sqrt(1 - x*x)))")]
    [InlineData("arccos(x)", "pi/2 - 2*arctan(x/(1 + sqrt(1 - x*x)))")]
    [InlineData("arcsec(x)", "pi/2 - 2*arctan(1/x/(1 + sqrt(1 - 1/x*(1/x))))")]
    [InlineData("arccosec(x)", "2*arctan(1/x/(1 + sqrt(1 - 1/x*(1/x))))")]
    [InlineData("abs(x)", "sqrt(x*x)")]
    [InlineData("sgn(x)", "x/sqrt(x*x)")]
    [InlineData("sinh(x)", "(exp(x) - exp(-x))/2")]
    public void EachNodeHasThisTerm(string entity, string term) => Assert.Equal(term, Of(Read(entity)).Term?.ToString());

    [Theory]
    [InlineData("piecewise(1 provided x > 0, 2)")]
    [InlineData("x provided x > 0")]
    [InlineData("erf(x)")]
    [InlineData("x!")]
    [InlineData("floor(x)")]
    [InlineData("i * x")]
    [InlineData("+oo")]
    [InlineData("NaN")]
    [InlineData("eulergamma")]
    [InlineData("integral(f(x), x)")]
    [InlineData("limit(x, x, 0)")]
    [InlineData("domain(x, ZZ)")]
    [InlineData("domain(sqrt(2), QQ)")]
    [InlineData("domain(1/2, ZZ)")]
    [InlineData("domain(3, BB)")]
    [InlineData("x > 0")]
    [InlineData("{ x }")]
    [InlineData("x^101")]
    [InlineData("3^100000")]
    public void EverythingElseIsRefused(string entity)
    {
        var (term, by) = Of(Read(entity));
        Assert.Null(term);
        Assert.NotNull(by.WhyNot);
    }

    /// <summary>Some languages write a number below 0 with other signs.</summary>
    [Fact]
    public void TheLanguageMakesNoDifference()
    {
        var before = CultureInfo.CurrentCulture;
        var other = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        other.NumberFormat.NegativeSign = "minus";
        try
        {
            CultureInfo.CurrentCulture = other;
            Assert.Equal("-3/2 + x*(-7)", Of(new Sumf(Number.Rational.Create(-3, 2), MathS.Var("x") * -7)).Term?.ToString());
        }
        finally { CultureInfo.CurrentCulture = before; }
    }

    /// <summary>A number that is rounded to 100 digits is not the number that it stands for.</summary>
    [Fact]
    public void ARoundedNumberIsRefused() => Assert.Contains("is a rounded number", Of(MathS.Sqrt(2).EvalNumerical()).By.WhyNot);

    /// <summary>A long input ends in an answer, and not in a stack overflow or a wait.</summary>
    [Fact]
    public void WhatIsTooLongIsRefused()
    {
        var (deep, sum, tower, functions) = ((Entity)"x", (Entity)"x", (Entity)"x", (Entity)"x");
        for (var k = 1; k < 250; k++) deep += "x";
        for (var k = 1; k < 5000; k++) sum += "x";
        for (var k = 1; k < 12; k++) tower = tower * tower + 1;
        for (var k = 1; k < 60; k++) functions += MathS.Sin(k * MathS.Var("x"));
        Assert.All([deep, sum, tower, functions], e => Assert.Null(Of(e).Term));
        Assert.Equal("it is nested too deeply", Of(deep).By.WhyNot);
        Assert.Equal("it is nested too deeply", Of(sum).By.WhyNot);
        Assert.Equal("it has more than 2000 parts", Of(tower).By.WhyNot);
        Assert.Equal("it has more than 50 different functions and roots", Of(functions).By.WhyNot);
    }

    [Theory]
    [InlineData("a_1 + a", "b + a", "b stands for a_1")]
    [InlineData("a + a_1", "a + b", "b stands for a_1")]
    [InlineData("alpha * beta", "b*a", "a stands for beta, b stands for alpha")]
    [InlineData("x_1 - x", "a - x", "a stands for x_1")]
    [InlineData("X - x", "a - x", "a stands for X")]
    [InlineData("a_1 + a_2 + a_3 + b + c", "a + d + f + b + c", "a stands for a_1, d stands for a_2, f stands for a_3")]
    public void EachNameHasALetterOfItsOwn(string entity, string term, string meaning)
    {
        var (found, by) = Of(Read(entity));
        Assert.Equal((term, meaning), (found?.ToString(), by.Meaning));
    }

    /// <summary>The variable of the integral is the x of the kernel, whatever its name is. Then x is another letter.</summary>
    [Fact]
    public void TheVariableOfTheClaimIsX()
    {
        var (term, by) = Of(Read("t * x^2"), "t");
        Assert.Equal(("x*(a*a)", "x stands for t, a stands for x"), (term?.ToString(), by.Meaning));
    }

    /// <summary>These are the same variable for the engine too, though they are not equal as entities.</summary>
    [Fact]
    public void AVariableIsItsName() => Assert.Equal("x - x", Of(Read("x") - Read("x").WithCodomain(Domain.Real)).Term?.ToString());

    /// <summary>A variable with the name of a constant is no constant. A binder can make one.</summary>
    [Fact]
    public void AVariableCanHaveTheNameOfAConstant()
    {
        var pi = Assert.IsType<Variable>(Assert.IsType<Summationf>(Read("sum(pi, pi, 1, 2)")).Var);
        Assert.Equal("a - pi", Of(pi - MathS.pi).Term?.ToString());
        // Here it is the x of the claim, as there is no other variable.
        Assert.Equal(CheckStatus.Refuted, AnswerCheck.AreEqual(pi, MathS.pi).Status);
    }

    [Fact]
    public void NoTwoNamesHaveOneLetter()
    {
        var names = Enumerable.Range(1, 23).SelectMany(k => new[] { $"a_{k}", ((char)('a' + k)).ToString() }).Where(name => name is not ("e" or "i" or "x")).ToList();
        var by = new Translation("x", names.Select(name => (Entity)MathS.Var(name)).ToArray());
        var terms = names.Select(name => by.Of(MathS.Var(name))).ToList();
        Assert.All(terms, Assert.NotNull);
        Assert.Equal(names.Count, terms.Distinct().Count());
        Assert.DoesNotContain(Term.X, terms);
        Assert.Equal(names.Count, by.Letters.Distinct().Count());
    }

    [Fact]
    public void ThereAreNotLettersForAnyNumberOfNames()
        => Assert.Equal("it has too many variables", new Translation("x", Enumerable.Range(1, 60).Select(k => (Entity)MathS.Var($"a_{k}")).ToArray()).WhyNot);

    /// <summary>Such as a condition of an F that was given. It is not read.</summary>
    [Fact]
    public void AVariableThatIsNotInTheClaim()
    {
        var (first, second) = (new Translation("x", "a * x"), new RootTranslation(new Translation("x", "a * x")));
        Assert.Equal((null, "n is not a variable of the claim"), (first.Of("a + n"), first.WhyNot));
        Assert.Equal((null, "n is not a variable of the claim"), (second.Of("a + n"), second.WhyNot));
    }
}
