//
// Copyright (c) 2019-2022 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath.Core.Exceptions;

namespace AngouriMath
{
    partial record Entity
    {
        partial record Boolean
        {
            internal override string ToSymPy()
                => this ? "True" : "False";
        }

        // Python's `not`, `and` and `or` ask a symbol for its truth value and answer with it, and `==` compares two
        // expressions as they are written, so none of them keeps a statement about the symbols one.
        // https://github.com/asc-community/AngouriMath/issues/3126
        partial record Notf
        {
            internal override string ToSymPy()
                => $"sympy.Not({Argument.ToSymPy()})";
        }

        partial record Andf
        {
            internal override string ToSymPy()
                => $"sympy.And({Left.ToSymPy()}, {Right.ToSymPy()})";
        }

        partial record Orf
        {
            internal override string ToSymPy()
                => $"sympy.Or({Left.ToSymPy()}, {Right.ToSymPy()})";
        }

        partial record Xorf
        {
            internal override string ToSymPy()
                => $"sympy.Xor({Left.ToSymPy()}, {Right.ToSymPy()})";
        }

        partial record Impliesf
        {
            internal override string ToSymPy()
                => $"sympy.Implies({Assumption.ToSymPy()}, {Conclusion.ToSymPy()})";
        }

        partial record Equalsf
        {
            internal override string ToSymPy()
                => $"sympy.Eq({Left.ToSymPy()}, {Right.ToSymPy()})";
        }

        partial record Dividesf
        {
            // SymPy has no divisibility statement; `b mod a = 0` is its definition for integers,
            // and `Eq` keeps it a statement where `==` would force a bool.
            internal override string ToSymPy()
                => $"sympy.Eq(sympy.Mod({Dividend.ToSymPy()}, {Divisor.ToSymPy()}), 0)";
        }

        partial record Quantifier
        {
            // SymPy has no quantifiers: its assumptions are per symbol, and there is nothing a
            // statement about every member of a set translates to.
            internal override string ToSymPy()
                => throw new NotSufficientlySupportedException("SymPy has no quantifiers; decide the statement here and export the answer");
        }

        partial record Congruentf
        {
            // SymPy has no congruence relation either; `Eq(Mod(a - b, n), 0)` is its definition.
            internal override string ToSymPy()
                => $"sympy.Eq(sympy.Mod({Left.ToSymPy(Left.SymPyPriority < Priority.Minus)} - {Right.ToSymPy(Right.SymPyPriority <= Priority.Minus)}, {Modulus.ToSymPy()}), 0)";
        }

        partial record Greaterf
        {
            internal override string ToSymPy()
                => $"{Left.ToSymPy(Left.Priority < Priority)} > {Right.ToSymPy(Right.Priority < Priority)}";
        }

        partial record GreaterOrEqualf
        {
            internal override string ToSymPy()
                => $"{Left.ToSymPy(Left.Priority < Priority)} >= {Right.ToSymPy(Right.Priority < Priority)}";
        }

        partial record Lessf
        {
            internal override string ToSymPy()
                => $"{Left.ToSymPy(Left.Priority < Priority)} < {Right.ToSymPy(Right.Priority < Priority)}";
        }

        partial record LessOrEqualf
        {
            internal override string ToSymPy()
                => $"{Left.ToSymPy(Left.Priority < Priority)} <= {Right.ToSymPy(Right.Priority < Priority)}";
        }
    }
}
