//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Kernel;
using Xunit;
using static AngouriMath.Kernel.QuadraticNumber;

namespace AngouriMath.KernelTests;

public sealed class RootSetTest
{
    // Coefficients are written from the constant term up: -2 + 0 x + 1 x^2.
    private static readonly Polynomial XSquaredMinus2 = new(-2, 0, 1);

    private static void Proved(Polynomial p, params QuadraticNumber[] claimed) => Assert.IsType<Finding.Proved>(RootSet.CheckComplex(p, claimed));
    private static void Refuted(string reason, Polynomial p, params QuadraticNumber[] claimed) => Assert.Equal(new Finding.Refuted(reason), RootSet.CheckComplex(p, claimed));

    // ---- by hand

    [Fact] public void BothRootsOfXSquaredMinus2() => Proved(XSquaredMinus2, Plus(0, 2), Minus(0, 2));
    [Fact] public void OneRootIsNotAll() => Refuted("there are 2 different roots, and 1 are given", XSquaredMinus2, Plus(0, 2));
    [Fact] public void AWrongRoot() => Refuted("0 + sqrt(3) is not a root", XSquaredMinus2, Plus(0, 3), Minus(0, 3));

    // At sqrt(2) the polynomial x is 0 + 1 sqrt(2), and x^2 - 2x - 2 is 0 - 2 sqrt(2): the fraction in front is 0 and the value is not.
    [Fact] public void AValueWithAnIrrationalPartOnly() => Refuted("0 + sqrt(2) is not a root", new(0, 1), Plus(0, 2));
    [Fact] public void AValueWithAnIrrationalPartOnlyInAQuadratic() => Refuted("0 + sqrt(2) is not a root", new(-2, -2, 1), Plus(0, 2));

    // 3 +- sqrt(4) are the fractions 5 and 1.
    [Fact] public void ARootThatIsAFractionIsAddedToTheCenter() => Assert.Equal((5, 1), (Plus(3, 4), Minus(3, 4)));

    // x^2 + x + 1 = 0 at (-1 +- i sqrt(3)) / 2, which is -1/2 +- sqrt(-3/4).
    [Fact] public void ComplexRoots() => Proved(new(1, 1, 1), Plus(new Rational(-1, 2), new Rational(-3, 4)), Minus(new Rational(-1, 2), new Rational(-3, 4)));

    // (x - 1)^2 has one root, and so has (x - 1)^2 written as 1 - 2x + x^2 with 1 given twice, once as sqrt(1).
    [Fact] public void ADoubleRootIsOneRoot() => Proved(new(1, -2, 1), 1);
    [Fact] public void ANumberWrittenTwiceIsOneNumber() => Proved(new(1, -2, 1), 1, Plus(0, 1));
    [Fact] public void ANumberWrittenTwiceIsNotTwoRoots() => Refuted("there are 2 different roots, and 1 are given", new(-1, 0, 1), 1, Plus(0, 1));

    [Fact] public void AConstantHasNoRoots() => Proved(new(5));
    [Fact] public void AConstantHasNoRootsSoNoneCanBeGiven() => Refuted("0 is not a root", new(5), 0);
    [Fact] public void EveryNumberIsARootOfZero() => Refuted("every number is a root of the zero polynomial", new(0, 0), 0);

    // The equation that RootCheck was written for: v2 once answered { 1, sqrt(2), -sqrt(2) } and left out the complex pair.
    // x^5 - 2x^3 - x^2 + 2 = (x - 1)(x^2 + x + 1)(x^2 - 2)
    [Fact]
    public void TheAnswerThatWasTwoRootsShort()
    {
        var p = new Polynomial(2, 0, -1, -2, 0, 1);
        Refuted("there are 5 different roots, and 3 are given", p, 1, Plus(0, 2), Minus(0, 2));
        Proved(p, 1, Plus(0, 2), Minus(0, 2), Plus(new Rational(-1, 2), new Rational(-3, 4)), Minus(new Rational(-1, 2), new Rational(-3, 4)));
    }

    // ---- real roots

    private static void ProvedReal(Polynomial p, params QuadraticNumber[] claimed) => Assert.IsType<Finding.Proved>(RootSet.CheckReal(p, claimed));
    private static void RefutedReal(string reason, Polynomial p, params QuadraticNumber[] claimed) => Assert.Equal(new Finding.Refuted(reason), RootSet.CheckReal(p, claimed));

    // x^3 - 1 has the real root 1 and two others. Its sequence is x^3 - 1, 3x^2, 1: the signs are -, +, + on the left and +, +, + on the right.
    [Fact] public void TheRealRootOfXCubedMinus1() => ProvedReal(new(-1, 0, 0, 1), 1);
    [Fact] public void ARealRootIsMissing() => RefutedReal("there are 1 different real roots, and 0 are given", new(-1, 0, 0, 1));
    [Fact] public void XSquaredPlus1HasNoRealRoots() => ProvedReal(new(1, 0, 1));
    [Fact] public void IIsNotReal() => RefutedReal("0 + sqrt(-1) is not real", new(1, 0, 1), Plus(0, -1), Minus(0, -1));
    [Fact] public void AllComplexRootsAreNotAllReal() => Refuted("there are 3 different roots, and 1 are given", new(-1, 0, 0, 1), 1);
    [Fact] public void ADoubleRealRootIsOneRoot() => ProvedReal(new(1, -2, 1), 1);
    [Fact] public void AConstantHasNoRealRoots() => ProvedReal(new(-5));
    [Fact] public void EveryRealNumberIsARootOfZero() => RefutedReal("every real number is a root of the zero polynomial", new(), 0);
    [Fact] public void TheRootsOfZeroCannotBeCounted() => Assert.Throws<InvalidOperationException>(() => new Polynomial().CountDifferentRealRoots());

    // x^4 - 2 has the real roots +-2^(1/4), which are not of the form c +- sqrt(r). The count is right, so nothing that can be given is complete.
    [Fact] public void ASetThatCannotBeWrittenIsNotProved() => RefutedReal("there are 2 different real roots, and 0 are given", new(-2, 0, 0, 0, 1));

    // ---- products of factors whose roots are known, as in Tests/Harnesses/RootCheck

    private static readonly (Polynomial Factor, QuadraticNumber[] Roots)[] Pool =
    [
        (new(-1, 1), [1]), (new(1, 1), [-1]), (new(-2, 1), [2]), (new(2, 1), [-2]), (new(-3, 1), [3]), (new(-1, 2), [new Rational(1, 2)]),
        (new(-2, 0, 1), [Plus(0, 2), Minus(0, 2)]), (new(-3, 0, 1), [Plus(0, 3), Minus(0, 3)]), (new(-5, 0, 1), [Plus(0, 5), Minus(0, 5)]),
        (new(1, 0, 1), [Plus(0, -1), Minus(0, -1)]), (new(2, 0, 1), [Plus(0, -2), Minus(0, -2)]),
        (new(1, 1, 1), [Plus(new Rational(-1, 2), new Rational(-3, 4)), Minus(new Rational(-1, 2), new Rational(-3, 4))]),
    ];

    /// <summary>Every product of one to four factors from the pool, repeated factors included.</summary>
    private static IEnumerable<(Polynomial, HashSet<QuadraticNumber>)> Products(int from = 0, int left = 4)
    {
        for (var k = from; left > 0 && k < Pool.Length; k++)
        {
            yield return (Pool[k].Factor, [.. Pool[k].Roots]);
            foreach (var (p, roots) in Products(k, left - 1)) yield return (Pool[k].Factor * p, [.. Pool[k].Roots, .. roots]);
        }
    }

    [Fact]
    public void AllProductsAndEveryDamagedAnswer()
    {
        var products = 0;
        foreach (var (p, roots) in Products())
        {
            products++;
            Assert.IsType<Finding.Proved>(RootSet.CheckComplex(p, roots));
            var real = roots.Where(r => r.IsReal).ToList();
            Assert.IsType<Finding.Proved>(RootSet.CheckReal(p, real));
            foreach (var root in real) Assert.IsType<Finding.Refuted>(RootSet.CheckReal(p, real.Where(r => r != root)));
            if (real.Count < roots.Count) Assert.IsType<Finding.Refuted>(RootSet.CheckReal(p, roots));
            foreach (var root in roots)
            {
                Assert.IsType<Finding.Refuted>(RootSet.CheckComplex(p, roots.Where(r => r != root)));
                // 7 + root is no root of any factor: all roots lie within 3 of 0.
                var moved = root.HasMinus ? Minus(root.Center + 7, root.Radicand) : Plus(root.Center + 7, root.Radicand);
                Assert.IsType<Finding.Refuted>(RootSet.CheckComplex(p, roots.Where(r => r != root).Append(moved)));
                Assert.IsType<Finding.Refuted>(RootSet.CheckComplex(p, roots.Append(moved)));
            }
        }
        Assert.Equal(1819, products);           // 12 + 78 + 364 + 1365 ways to choose 1 to 4 of 12 with repetition
    }

    // ---- the promise that makes the folder worth reading

    [Fact]
    public void TheKernelReferencesOnlyTheRuntime() =>
        Assert.All(typeof(RootSet).Assembly.GetReferencedAssemblies(), a => Assert.StartsWith("System.", a.Name));
}
