//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System;
using System.Collections.Generic;
using System.Numerics;

namespace KnownRoots
{
    record Factor(string Text, Complex[] Roots);

    /// <summary>The equations of this harness: products of two or three factors whose roots are known. KernelCheck asks them too.</summary>
    static class Factors
    {
        static Factor Linear(double root, string text) => new(text, new[] { new Complex(root, 0) });

        // Every factor's roots are written down rather than solved for. Linear factors with
        // whole and with fractional roots; quadratics that are irreducible over the rationals
        // in the two ways that matters here -- real irrational roots, and complex ones --
        // because those reach the solver by different routes.
        public static readonly Factor[] Pool =
        {
            Linear(1, "(x - 1)"),
            Linear(-1, "(x + 1)"),
            Linear(2, "(x - 2)"),
            Linear(-2, "(x + 2)"),
            Linear(3, "(x - 3)"),
            Linear(0.5, "(2 * x - 1)"),
            new("(x ^ 2 - 2)", new[] { new Complex(Math.Sqrt(2), 0), new Complex(-Math.Sqrt(2), 0) }),
            new("(x ^ 2 - 3)", new[] { new Complex(Math.Sqrt(3), 0), new Complex(-Math.Sqrt(3), 0) }),
            new("(x ^ 2 - 5)", new[] { new Complex(Math.Sqrt(5), 0), new Complex(-Math.Sqrt(5), 0) }),
            new("(x ^ 2 + 1)", new[] { new Complex(0, 1), new Complex(0, -1) }),
            new("(x ^ 2 + 2)", new[] { new Complex(0, Math.Sqrt(2)), new Complex(0, -Math.Sqrt(2)) }),
            new("(x ^ 2 + x + 1)", new[]
            {
                new Complex(-0.5, Math.Sqrt(3) / 2), new Complex(-0.5, -Math.Sqrt(3) / 2)
            }),
        };

        /// <summary>All pairs and triples of factors, and each factor twice, as indices of <see cref="Pool"/>.</summary>
        public static List<int[]> Combinations()
        {
            var combinations = new List<int[]>();
            for (var i = 0; i < Pool.Length; i++)
                for (var j = i + 1; j < Pool.Length; j++)
                {
                    combinations.Add(new[] { i, j });
                    for (var k = j + 1; k < Pool.Length; k++)
                        combinations.Add(new[] { i, j, k });
                }
            // A repeated factor is one root, not two, and is worth asking about separately:
            // it is the case where the count of roots and the degree legitimately disagree.
            for (var i = 0; i < Pool.Length; i++)
                combinations.Add(new[] { i, i });
            return combinations;
        }
    }
}
