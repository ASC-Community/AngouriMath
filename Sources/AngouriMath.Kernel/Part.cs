//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Runtime.CompilerServices;

namespace AngouriMath.Kernel;

/// <summary>All x from one number to another, both included, and what is shown for all of them at once. It holds the enclosures that were worked out.</summary>
/// <remarks>
/// x is known by an enclosure too, and that may be a little wider than the part. What is shown here is about the x of the part only.
/// Where the derivative of a term is used, the term and its derivative by the rules have a value for each x of the part. So by the theorem at
/// <see cref="Derivative"/> the term is continuous, and that is its derivative.
/// </remarks>
internal sealed class Part : Dictionary<Term, Enclosure?>
{
    // The questions below ask each other. Without a limit, a few of them could take hours.
    private const int MostQuestions = 1000, MostWorkForEnds = 20_000;
    private readonly Term from, to;
    private readonly int digits;
    private readonly bool asksForSigns;
    private readonly Dictionary<Term, Term?> derivatives = new(ReferenceEqualityComparer.Instance);
    private int questions, workForEnds;

    /// <param name="from">One end.</param><param name="to">The other end.</param><param name="x">An enclosure of all x.</param><param name="digits">The digits of the enclosures.</param>
    /// <param name="asksForSigns">Whether <see cref="IsAtLeast0"/> is asked about what is under a root. That finds more, and takes longer.</param>
    public Part(Term from, Term to, Enclosure? x, int digits, bool asksForSigns) : base(ReferenceEqualityComparer.Instance)
        => (this.from, this.to, this.digits, this.asksForSigns, this[Term.X]) = (from, to, digits, asksForSigns, x);

    /// <summary>One end.</summary>
    public Term From => from;
    /// <summary>The other end.</summary>
    public Term To => to;
    /// <summary>One number as a part of its own, for enclosures with as many digits.</summary>
    public Part Only(Term x) => new(x, x, Enclosure.Of(x, digits), digits, false);

    /// <summary>The steps of work until now. A function is some ten steps. A term with a number in the place of x is a hundred, and what the algebra needs for it.</summary>
    public int Work => Keys.Sum(part => part is Term.Constant or Term.Sum or Term.Product or Term.Quotient or Term.SquareRoot ? 1 : 10) + questions + workForEnds;

    /// <summary>Whether <see cref="IsAtLeast0"/> was needed and not asked. If not, asking for signs changes nothing.</summary>
    public bool LacksASign { get; private set; }

    /// <summary>If this is not null, t has a value for each x, and all these values are in it.</summary>
    public Enclosure? Of(Term t) => Enclosure.Of(t, digits, 0, this);

    /// <summary>Whether it is shown that t has a value for all x but finitely many.</summary>
    public bool HasValueExceptForFew(Term t) => Of(t) is not null || MayAsk() && t switch
    {
        Term.Sum(var a, var b) => HasValueExceptForFew(a) && HasValueExceptForFew(b),
        Term.Product(var a, var b) => HasValueExceptForFew(a) && HasValueExceptForFew(b),
        Term.Quotient(var a, var b) => HasValueExceptForFew(a) && HasValueExceptForFew(b) && HasFewZeros(b),
        _ => false
    };

    /// <summary>Whether it is shown that t is 0 for finitely many x at most.</summary>
    /// <remarks>Between two x for which t is 0 there is one for which its derivative is 0. So if that is 0 for n of them, then t is 0 for at most n + 1.</remarks>
    private bool HasFewZeros(Term t, int turns = 2) => Of(t) is { } y && y.Low.Sign * y.High.Sign > 0 || MayAsk() && t switch
    {
        Term.Product(var a, var b) => HasFewZeros(a, turns) && HasFewZeros(b, turns),
        Term.SquareRoot(var a) => HasFewZeros(a, turns),
        _ => turns > 0 && Of(t) is not null && Derivative.Of(t, derivatives) is { } slope && Of(slope) is not null && HasFewZeros(slope, turns - 1)
    };

    /// <summary>Whether it is shown that t has a value for each x, and that this is at least 0.</summary>
    /// <remarks>A square is at least 0, and so is a product of two numbers that are. And if the derivative of t has the same sign for all x, or is 0, then t only rises or only falls.
    /// So it is at least as large as at one of the two ends.</remarks>
    public bool IsAtLeast0(Term t, int turns = 2)
    {
        LacksASign |= !asksForSigns;
        return Of(t) is { } y && (y.Low.Sign >= 0 || asksForSigns && MayAsk() && (t is Term.Product(var a, var b) && (ReferenceEquals(a, b) || IsAtLeast0(a, turns) && IsAtLeast0(b, turns))
            || turns > 0 && HasOneSign() && IsAtLeast0For(from) && IsAtLeast0For(to)));

        bool HasOneSign() => Derivative.Of(t, derivatives) is { } slope && (IsAtLeast0(slope, turns - 1) || IsAtLeast0(-1 * slope, turns - 1));

        // For all x next to 1 at once, the enclosure of x - x^2 has numbers below 0 in it. With 1 in the place of x the term is written as 0.
        bool IsAtLeast0For(Term x)
        {
            if (workForEnds > MostWorkForEnds) return false;
            var number = t.At(x, out var steps);
            workForEnds += 100 + steps;
            return Enclosure.Of(number, digits) is { Low.Sign: >= 0 };
        }
    }

    /// <summary>Whether one more question is allowed.</summary>
    public bool MayAsk() => ++questions <= MostQuestions && RuntimeHelpers.TryEnsureSufficientExecutionStack();
}
