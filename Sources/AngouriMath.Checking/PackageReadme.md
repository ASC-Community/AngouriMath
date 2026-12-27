# AngouriMath.Checking

AngouriMath can be wrong, or give a part of the answer only. The methods here give its answer together with a check of it. The check is made by a small proof kernel, which does not trust how the answer was found.

```csharp
using AngouriMath.Checking;
using AngouriMath.Extensions;

Console.WriteLine("x^2 - 2 = 0".ToEntity().SolveChecked("x"));
// { sqrt(2), -sqrt(2) }
// Proved: the real roots of x^2 - 2 = 0 are exactly: 0 + sqrt(2); 0 - sqrt(2)

Console.WriteLine("a*x = b".ToEntity().SolveChecked("x"));
// { b / a }
// ProvedInPart: for all real a, b with a != 0, the real roots of a*x - b = 0 are exactly: b/a
//   not covered: a = 0: a is the highest coefficient of a*x - b

Console.WriteLine("1/(x^2 - 1)".ToEntity().IntegrateChecked("x"));
// ln(abs((2 * x - 2) / (2 * x + 2))) / 2 + C
// Proved: for every real x for which F = ln(sqrt((2*x - 2)/(2*x + 2)*((2*x - 2)/(2*x + 2))))/2, its derivative F' by the rules and f = 1/(x*x - 1) have a value: F' = f

Console.WriteLine("x^(1/3)".ToEntity().IntegrateChecked("x"));
// x ^ (4/3) / (4/3) + C
// ProvedInPart: for every real x for which F = exp(4/3*ln(x))/(4/3), its derivative F' by the rules and f = exp(1/3*ln(x)) have a value: F' = f
//   not covered: x < 0; x = 0: x ^ (4/3) is 0 or a real root

Console.WriteLine("e^(a*x)".ToEntity().IntegrateChecked("x", 0, 1));
// e ^ (a * 1) / a - e ^ (a * 0) / a
// ProvedInPart: for every real a with a != 0: the integral of exp(a*x) from 0 to 1 is exp(a*1)/a - exp(a*0)/a
//   not covered: with a = 0: the answer has no real value, and there is an integral

Console.WriteLine("sin(x)*x = 3".ToEntity().SolveChecked("x"));
```

The last equation has infinitely many solutions, and AngouriMath gives ten of them. The check says so (long numbers are cut here):

```
{ -194.7941..., -106.8422..., -44.0504..., -9.0883..., -6.7441..., 6.7441..., 9.0883..., 44.0504..., 106.8422..., 194.7941... }
ProvedInPart: real solutions of sin(x)*x = 3 are: one between -194.7941460245 and -194.7941459854; one between -106.842232708 and -106.8422326865; one between -44.05045363581 and -44.05045362699; one between -9.088376987788 and -9.088376985969; one between -6.744168353934 and -6.744168352584; one between 6.744168352584 and 6.744168353934; one between 9.088376985969 and 9.088376987788; one between 44.05045362699 and 44.05045363581; one between 106.8422326865 and 106.842232708; one between 194.7941459854 and 194.7941460245
  not covered: whether there are other solutions: it is not a polynomial equation for one function of x
```

There is also `SimplifyChecked()`.

| `answer.Check.Status` | |
|---|---|
| `Proved` | the claim is proved, and no number was found that it leaves out. Read the claim: for an integral it is about the x "for which ... have a value" |
| `ProvedInPart` | the claim is proved, and "not covered" says what it does not say |
| `CheckedByNumbers` | only compared by numbers. This is not a proof |
| `NotChecked` | nothing is known |
| `Refuted` | the claim is proved to be false. The answer is still there. Please report it |

- **Real numbers.** The question is asked over the real numbers, so x² + 1 = 0 has no solution here. `SolveChecked("x", Domain.Complex)` asks over the complex numbers, and then only equations between polynomials are checked.
- **Your settings** are used for the answer, and not by the check. They can also change how your question is read: if you take everything below 0.0001 for 0, then `0.00005 + x` is `0 + x`. The claim shows it.
- **Digits.** A rounded number needs 11 digits. With fewer it can be `NotChecked`, and it is only `Refuted` if no solution agrees with the digits that it has. If you set 10 digits or fewer, AngouriMath can also print more digits than are right, and such a number is `Refuted`.
- **Time.** A check can take some seconds. All methods take a `CancellationToken`. If it is cancelled before there is an answer, there is an `OperationCanceledException`. After that the answer comes without a check.
- **In a browser** .NET has one thread, so nothing can cancel a call that has begun. A check takes about 20 times as long as on a desktop there, so a few of them take more than 10 seconds.
