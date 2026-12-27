//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

// Examples of answers with their check, as a user of the packages writes them. run.py runs this file, and compares
// what is printed with the comment under each line.
using AngouriMath;
using AngouriMath.Checking;
using AngouriMath.Core;
using AngouriMath.Extensions;
using AngouriMath.Kernel;
using PeterO.Numbers;

Console.WriteLine("a*x = b".ToEntity().SolveChecked("x"));
// { b / a }
// ProvedInPart: for all real a, b with a != 0, the real roots of a*x - b = 0 are exactly: b/a
//   not covered: a = 0: a is the highest coefficient of a*x - b

Console.WriteLine("1/x".ToEntity().IntegrateChecked("x"));
// ln(abs(x)) + C
// Proved: for every real x for which F = ln(sqrt(x*x)), its derivative F' by the rules and f = 1/x have a value: F' = f

Console.WriteLine("x^x".ToEntity().IntegrateChecked("x"));
// integral(x ^ x, x)
// NotChecked: the engine has no full answer: there is still an integral in it

using (MathS.Settings.PrecisionErrorZeroRange.Set(EDecimal.FromString("0.0001")))
    Console.WriteLine("ln(x) = 1/20000".ToEntity().SolveChecked("x"));
// {  }
// REFUTED, do not use this answer: exp(1/20000) is a solution too
//   what is false: ln(x) = 1/20000 has no real solutions

Console.WriteLine("x^2 + 1 = 0".ToEntity().SolveChecked("x"));
// {  }
// Proved: x^2 + 1 = 0 has no real roots

Console.WriteLine("x^2 + 1 = 0".ToEntity().SolveChecked("x", Domain.Complex));
// { i, -i }
// Proved: the complex roots of x^2 + 1 = 0 are exactly: 0 + sqrt(-1); 0 - sqrt(-1)

Console.WriteLine("x^2".ToEntity().IntegrateChecked("x", 0, 1));
// 1 ^ 3 / 3 - 0 ^ 3 / 3
// Proved: the integral of x*x from 0 to 1 is 1/3

Console.WriteLine("ln(e^x)".ToEntity().SimplifyChecked());
// x
// Proved: for every real x for which both sides have a value: ln(exp(x)) = x

Console.WriteLine(typeof(CheckedAnswers).Assembly.FullName);
// AngouriMath.Checking, Version=3.0.0.0, Culture=neutral, PublicKeyToken=bccdab90849ccf86

Console.WriteLine(typeof(RootSet).Assembly.FullName);
// AngouriMath.Kernel, Version=3.0.0.0, Culture=neutral, PublicKeyToken=bccdab90849ccf86
