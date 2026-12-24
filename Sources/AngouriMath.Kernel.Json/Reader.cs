//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Numerics;

namespace AngouriMath.Kernel.Json;

/// <summary>What sums, products and powers mean for one kind of value.</summary>
internal interface IArithmetic<T>
{
    T Number(Rational value);
    /// <summary>The value of a name or of sqrt(argument), or a <see cref="NotReadException"/>.</summary>
    T Name(string name, T? argument);
    T Add(T a, T b);
    T Multiply(T a, T b);
    T Divide(T a, T b);
    /// <summary>The binary digits of its longest number.</summary>
    long Size(T value);
}

/// <summary>The text is not in the language of claims. It never leaves this assembly: the answer is then "declined".</summary>
internal sealed class NotReadException(string reason) : Exception(reason);

/// <summary>Reads + - * / ^ and brackets, with the usual order: ^ first, then * and /, then + and -. So -x^2 is -(x^2).</summary>
/// <remarks>There is no multiplication without a sign, except of a number and what follows it: 2x is 2*x, and 1/2x is not read.</remarks>
internal sealed class Reader<T>(string text, IArithmetic<T> arithmetic) where T : class
{
    private const int LongestText = 2000, HighestPower = 100, LongestNumber = 2_000;
    private int at;

    public T Read()
    {
        if (text.Length > LongestText) throw new NotReadException($"the text is longer than {LongestText} characters");
        var value = Sum(0);
        Peek();
        return at == text.Length ? value : throw Unexpected();
    }

    private T Sum(int depth)
    {
        if (depth > 50) throw new NotReadException("the brackets are nested too deeply");
        var value = Signed(depth);
        while (true)
            if (Take('+')) value = Short(arithmetic.Add(value, Signed(depth)));
            else if (Take('-')) value = Short(arithmetic.Add(value, Opposite(Signed(depth))));
            else return value;
    }

    private T Signed(int depth) => Take('-') ? Opposite(Product(depth)) : Product(depth);

    private T Product(int depth)
    {
        var value = Power(depth, out var isNumber);
        var divided = false;
        while (true)
            if (Take('*')) value = Short(arithmetic.Multiply(value, SignedPower(depth, out isNumber)));
            else if (Take('/')) (value, divided) = (Short(arithmetic.Divide(value, SignedPower(depth, out isNumber))), true);
            else if (isNumber && (char.IsAsciiLetter(Peek()) || Peek() == '('))
                value = divided ? throw new NotReadException("a multiplication sign is missing after a division") : Short(arithmetic.Multiply(value, Power(depth, out isNumber)));
            else return value;
    }

    private T SignedPower(int depth, out bool isNumber) => Take('-') ? Opposite(Power(depth, out isNumber)) : Power(depth, out isNumber);

    private T Power(int depth, out bool isNumber)
    {
        var value = Atom(depth, out isNumber);
        if (!Take('^')) return value;
        isNumber = false;
        // A whole number, or one in brackets, which may be below 0: 3^2, 3^(2) and 10^(-2).
        var bracket = Take('(');
        var below0 = bracket && Take('-');
        if (!char.IsAsciiDigit(Peek())) throw new NotReadException("a power has to be a whole number");
        var power = Digits();
        if (Peek() == '^') throw new NotReadException("a power of a power needs brackets");
        if (Peek() == '.' || bracket && Peek() == '/') throw new NotReadException("a power has to be a whole number");
        if (power > HighestPower) throw new NotReadException($"a power is above {HighestPower}");
        if (bracket && !Take(')')) throw Unexpected();
        var result = arithmetic.Number(1);
        for (var k = 0; k < power; k++) result = Short(arithmetic.Multiply(result, value));
        return below0 ? arithmetic.Divide(arithmetic.Number(1), result) : result;
    }

    private T Atom(int depth, out bool isNumber)
    {
        isNumber = char.IsAsciiDigit(Peek());
        if (isNumber) return arithmetic.Number(Decimal());
        if (Take('('))
        {
            var inside = Sum(depth + 1);
            return Take(')') ? inside : throw Unexpected();
        }
        var start = at;
        while (at < text.Length && char.IsAsciiLetterOrDigit(text[at])) at++;
        if (start == at) throw Unexpected();
        var name = text[start..at];
        if (!Take('(')) return arithmetic.Name(name, null);
        var argument = Sum(depth + 1);
        return Take(')') ? arithmetic.Name(name, argument) : throw Unexpected();
    }

    /// <summary>A decimal is the fraction it is written as: 1.25 is 5/4.</summary>
    private Rational Decimal()
    {
        var whole = Digits();
        if (at >= text.Length || text[at] != '.') return whole;
        at++;
        var start = at;
        if (at >= text.Length || !char.IsAsciiDigit(text[at])) throw Unexpected();
        var part = Digits();
        var one = BigInteger.Pow(10, at - start);
        return new(whole * one + part, one);
    }

    private BigInteger Digits()
    {
        var start = at;
        while (at < text.Length && char.IsAsciiDigit(text[at])) at++;
        return BigInteger.Parse(text.AsSpan(start, at - start));
    }

    private T Short(T value) => arithmetic.Size(value) <= LongestNumber ? value : throw new NotReadException("a number gets too long");

    private T Opposite(T value) => arithmetic.Multiply(arithmetic.Number(-1), value);

    private char Peek()
    {
        while (at < text.Length && text[at] == ' ') at++;
        return at < text.Length ? text[at] : '\0';
    }

    private bool Take(char expected)
    {
        if (Peek() != expected) return false;
        at++;
        return true;
    }

    private NotReadException Unexpected() => new(at < text.Length ? $"'{text[at]}' was not expected at position {at + 1} of '{text}'" : $"'{text}' ends too early");
}
