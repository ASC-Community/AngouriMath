# AngouriMath.Kernel

A small program that checks mathematics and does not search for it. You give it a claim, and it says `Proved`, `Refuted` with a reason, or `Unknown` with a reason. It has no dependencies, and it does not refer to AngouriMath.

```csharp
using AngouriMath.Kernel;

// x^2 - 2, written from the constant up
var p = new Polynomial(-2, 0, 1);
Console.WriteLine(RootSet.CheckReal(p, [QuadraticNumber.Plus(0, 2), QuadraticNumber.Minus(0, 2)]));
// Proved { }
Console.WriteLine(RootSet.CheckReal(p, [QuadraticNumber.Plus(0, 2)]));
// Refuted { Reason = there are 2 different real roots, and 1 are given }

var x = Term.X;
Console.WriteLine(ForEveryX.IsAntiderivative(x * Term.Ln(x) - x, Term.Ln(x)));
// Proved { }
Console.WriteLine(ForEveryX.AreEqual(Term.Sqrt(x * x), x));
// Refuted { Reason = for x = -2 the left side is larger }
Console.WriteLine(DefiniteIntegral.Is(1 / x, 1, Term.Exp(1), 1, Term.Ln(x)));
// Proved { }
```

| | the claim |
|---|---|
| `RootSet` | these are all the roots of a polynomial, over the real or the complex numbers |
| `RootSetWithNames` | the same with letters in the coefficients |
| `ForEveryX` | two terms are equal, or one is an antiderivative of the other, for every x for which they have a value |
| `DefiniteIntegral` | an integral from a to b, also to infinity, has this value |
| `IntegralWithPole`, `IntegralThatGrows` | there is no such integral |
| `Inequality` | an inequality between quotients of polynomials holds, or has these solutions |
| `Decide.SignOf` | the sign of a number |

- **`Proved` is about the claim that you made**, and about real numbers for which all of it has a value. For 1/x the antiderivative ln(x) is `Proved`, though ln(x) has no value for x < 0. The documentation of each method says what it claims.
- **`Unknown` says nothing**. The kernel counts its work and gives up at a limit. It also gives up if the thread has little stack left, so a thread with a small stack can get `Unknown` where another one gets a verdict.
- To get answers of AngouriMath with such a check, use the package AngouriMath.Checking.
