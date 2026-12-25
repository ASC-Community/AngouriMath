//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Kernel;
using Xunit;
using static AngouriMath.Kernel.Term;

namespace AngouriMath.KernelTests;

/// <summary>Claims for every x with more letters than x.</summary>
public class LettersTest
{
    private const string All = "abcdfghjklmnopqrstuvwyzABCDFGHJKLMNOPQRSTUVWYZ";

    // ---- the kernel without the texts

    private static readonly Term a = Letter('a'), b = Letter('b');

    [Fact] public void LettersAreTheSameByName()
    {
        Assert.Same(X, Letter('x'));
        Assert.Same(a, Letter('a'));
        Assert.NotEqual(a, b);
        Assert.Equal("(a + b)*x", ((a + b) * X).ToString());
    }
    [Fact] public void ALetterHasNoValueByItself()
    {
        Assert.Null(Enclosure.Of(a, 64));
        Assert.Null(Enclosure.Of(a, 64, 3));
        Assert.Null(Enclosure.Of(X + 0 * a, 64, 3));
        Assert.Equal(Sign.Unknown, Decide.SignOf(a - a));
        Assert.Equal(new Finding.Unknown("no x was found for which all of it has a value"), ForEveryX.AreEqual(a, a));
        Assert.Equal(new Finding.Unknown("no numbers for the letters were found for which all of it has a value"), ForEveryX.AreEqual(a * b, a * b, "a"));
        Assert.IsType<Finding.Proved>(ForEveryX.AreEqual(a * b, b * a, "ab"));
        Assert.IsType<Finding.Proved>(ForEveryX.AreEqual(a * b, b * a, "xabxa"));
    }
    // A copy is another object with the same name. It is never taken for another number.
    [Fact] public void ACopy()
    {
        var copy = (Variable)a with { };
        Assert.IsType<Finding.Unknown>(ForEveryX.AreEqual(a, copy, "a"));
        Assert.IsType<Finding.Unknown>(ForEveryX.AreEqual(a, copy + 1, "a"));
        Assert.True(Algebra.ShowsZero(X + a - copy - X));
        Assert.False(Algebra.ShowsZero(X + a - b - X));
    }
    [Fact] public void TheDerivativeIsByX()
    {
        Assert.Equal((Term)0, Derivative.Of(a));
        Assert.Equal((Term)1, Derivative.Of(X));
        Assert.IsType<Finding.Proved>(ForEveryX.IsAntiderivative(Arctan(X / a) / a, 1 / (a * a + X * X), letters: "a"));
        Assert.IsType<Finding.Refuted>(ForEveryX.IsAntiderivative(a * X, X, letters: "a"));
    }
    [Fact] public void ProductsOfLetters()
    {
        Assert.IsType<Finding.Proved>(ForEveryX.AreEqual((X - a) * (X + a), X * X - a * a, "a"));
        Assert.IsType<Finding.Proved>(ForEveryX.AreEqual(Sin(a + b), Sin(a) * Cos(b) + Cos(a) * Sin(b), "ab"));
        Assert.Equal(new Finding.Refuted("for x = 2, a = -1 the left side is larger"), ForEveryX.AreEqual(Sqrt(a * a * X), a * Sqrt(X), "a"));
    }
    [Fact] public void ANumberForXOnly() => Assert.Equal("a*2 + b", (a * X + b).At(2).ToString());
    [Fact] public void ADefiniteIntegralWithALetterIsUnknown()
    {
        Assert.IsType<Finding.Unknown>(DefiniteIntegral.Is(a * X, 0, 1, a / 2, a * X * X / 2));
        Assert.IsType<Finding.Unknown>(DefiniteIntegral.Is(X, 0, a, a * a / 2, X * X / 2));
        Assert.IsType<Finding.Unknown>(DefiniteIntegral.Is(X, 0, 1, a, X * X / 2));
        Assert.IsType<Finding.Unknown>(DefiniteIntegral.Is(X, 0, 1, new Rational(1, 2), X * X / 2 + a));
        Assert.IsType<Finding.Unknown>(DefiniteIntegral.Is(X, 0, 1, a));
    }
    // The numbers for the letters begin again after some of them. But no two have the same ones each time.
    [Fact] public void NoTwoLettersAreEqual()
    {
        foreach (var one in All)
            foreach (var other in All.Append('x'))
                if (one != other) Assert.IsType<Finding.Refuted>(ForEveryX.AreEqual(Letter(one), Letter(other), All));
    }

    [Fact] public void OnASmallStack()
    {
        var left = a;
        for (var k = 0; k < 20_000; k++) left += b;
        Finding? finding = null;
        var thread = new Thread(() => finding = ForEveryX.AreEqual(left, left, "ab"), 1 << 18);
        thread.Start();
        thread.Join();
        Assert.IsType<Finding.Unknown>(finding);
    }
}
