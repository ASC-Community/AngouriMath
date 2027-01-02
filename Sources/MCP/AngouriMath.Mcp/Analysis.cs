//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Collections.Immutable;
using AngouriMath;
using AngouriMath.Core;
using static AngouriMath.Entity;

namespace AngouriMath.Mcp;

/// <summary>
/// Answers two questions the raw library does not: "what should I watch out for in this
/// expression?" and "is this answer real, or merely correct?".
///
/// AngouriMath has no step engine — there is no derivation output anywhere in the library —
/// so the honest substitute is to check a chain of working the caller supplies, and say
/// which step broke. See <see cref="CheckSteps"/>.
/// </summary>
internal static class Analysis
{
    public sealed record Caution(string Where, string Risk);

    /// <summary>
    /// Structural hazards, found by walking the tree. These are the classic ways an
    /// expression means less than it appears to.
    /// </summary>
    public static List<Caution> Hazards(Entity e)
    {
        var found = new List<Caution>();

        foreach (var node in e.Nodes)
        {
            switch (node)
            {
                case Divf:
                    var divisor = node.DirectChildren.Count > 1
                        ? node.DirectChildren[1].Stringize()
                        : "?";
                    found.Add(new Caution(node.Stringize(),
                        $"division: undefined where {divisor} = 0. Any cancellation of this " +
                        "term silently widens the domain unless a `provided` guard survives."));
                    break;

                case Logf:
                    found.Add(new Caution(node.Stringize(),
                        "logarithm: real only for a positive argument. Combining " +
                        "ln(a)+ln(b) into ln(a*b) widens the domain and is a documented " +
                        "source of extraneous roots."));
                    break;

                // A power of e, or of another positive number, is real for every real exponent.
                case Powf pow when pow.Exponent is not Number.Integer && pow.Base.Evaled is not Number.Real { EDecimal.Sign: > 0 }:
                    found.Add(new Caution(node.Stringize(),
                        "fractional or symbolic power: of a negative number it is the real root only " +
                        "where the exponent is a fraction with an odd denominator below 10, so (-8)^(1/3) " +
                        "is -2, and the principal complex value elsewhere, so (-4)^(1/2) is 2i. For real x, " +
                        "sqrt(x^2) is abs(x), not x."));
                    break;

                case Arcsinf or Arccosf:
                    found.Add(new Caution(node.Stringize(),
                        "inverse trig: real only for an argument in [-1, 1], and the " +
                        "principal branch is returned — the full solution family is periodic."));
                    break;

                case Factorialf:
                    found.Add(new Caution(node.Stringize(),
                        "factorial: defined via the gamma function, so it returns values for " +
                        "non-integers and poles at the negative integers."));
                    break;

                case Absf:
                    found.Add(new Caution(node.Stringize(),
                        "absolute value: not differentiable at 0, and it hides a sign change " +
                        "that matters when solving."));
                    break;
            }
        }

        return found;
    }

    /// <summary>The guards the library left in an expression, as written.</summary>
    public static List<string> Guards(Entity simplified) =>
        [.. simplified.Nodes.OfType<Providedf>().Select(provided => provided.Predicate.Stringize()).Distinct()];

    /// <summary>
    /// What has to hold for the expression to have a value: the library's domain condition, with the
    /// guards its simplified form carries.
    /// </summary>
    public static List<string> Conditions(Entity e, Entity simplified) =>
        [.. Comparison.DefinedWhere(e)
            .Concat(simplified.Nodes.OfType<Providedf>().SelectMany(provided => Comparison.Parts(provided.Predicate)))
            .Select(condition => condition.Stringize())
            .Distinct()];

    public sealed record RealityReport(
        ImmutableList<IReadOnlyDictionary<Variable, Entity>> ComplexAt,
        ImmutableList<IReadOnlyDictionary<Variable, Entity>> UndefinedAt,
        int Sampled);

    /// <summary>
    /// Where does this expression stop being a real number? A result can be perfectly
    /// correct and still be useless as a length, a resistance or a time.
    /// </summary>
    public static RealityReport Reality(Entity e)
    {
        // What was seen before a point that takes too long is not lost to it.
        var soFar = new SoFar<RealityReport>(new([], [], 0));
        Guard.Check(() =>
        {
            foreach (var (point, value) in Comparison.ValuesOf(e))
            {
                var report = soFar.Value;
                soFar.Value = new(
                    value is { ImaginaryPart.EDecimal.IsZero: false } ? report.ComplexAt.Add(point) : report.ComplexAt,
                    value is null ? report.UndefinedAt.Add(point) : report.UndefinedAt,
                    report.Sampled + 1);
            }
            return soFar;
        }, Comparison.MillisecondsForThePoints);
        return soFar.Value;
    }

    /// <summary>
    /// Whether a set of solutions still asks the question: a condition in it is an equation or an
    /// inequality in its own variable other than that variable against a bound.
    /// </summary>
    public static bool IsLeftUnsolved(Set solutions)
    {
        return solutions.Nodes.OfType<Set.ConditionalSet>().Any(set => set.Var is Variable variable && Asks(set.Predicate, variable));

        static bool Asks(Entity predicate, Variable variable) => predicate switch
        {
            Andf(var left, var right) => Asks(left, variable) || Asks(right, variable),
            Orf(var left, var right) => Asks(left, variable) || Asks(right, variable),
            ComparisonSign => (predicate.DirectChildren[0], predicate.DirectChildren[1]) is var (left, right)
                && !(left == variable && !right.Vars.Contains(variable)) && !(right == variable && !left.Vars.Contains(variable))
                && predicate.Vars.Contains(variable),
            _ => false,
        };
    }

    /// <summary>
    /// Whether the solutions are decimals of an equation that is not a polynomial in the variable.
    /// Those come from a search from a grid of starting points, and not from a rule that has all of them.
    /// </summary>
    public static bool IsFromANumericalSearch(Set.FiniteSet solutions, Entity question, Variable variable) =>
        solutions.Any(root => root.Nodes.Any(IsADecimal) && !question.Nodes.Any(IsADecimal))
        && question.Nodes.OfType<Equalsf>().Any(equation => !MathS.TryPolynomial(equation.Left - equation.Right, variable, out _));

    private static bool IsADecimal(Entity node) => node is Number.Complex { RealPart: not Number.Rational } or Number.Complex { ImaginaryPart: not Number.Rational };

    /// <summary>Force an expression to be real-valued: anything complex becomes NaN.</summary>
    public static Entity AsReal(Entity e) =>
        e.Replace(node => node.WithCodomain(Domain.Real));

    public sealed record StepCheck(int Index, string From, string To, Comparison Comparison);

    /// <summary>
    /// Check a chain of working, one step at a time, and say of each what was shown: that it holds
    /// and under which conditions, a point where it changes the value, or neither.
    ///
    /// This is the useful form of "show me the steps". The library cannot produce a
    /// derivation — but a model is perfectly good at PROPOSING one and unreliable at
    /// EXECUTING it, so having it write the steps and having this check each transition
    /// puts each side on the task it is actually good at. A wrong step is located, not just
    /// detected.
    /// </summary>
    public static List<StepCheck> CheckSteps(List<Entity> steps)
    {
        // What one step does not use of its share is there for those after it.
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var checks = new List<StepCheck>();
        for (var i = 1; i < steps.Count; i++)
        {
            var share = (Comparison.Effort.OfAQuestion.Milliseconds - (int)clock.ElapsedMilliseconds) / (steps.Count - i);
            checks.Add(new StepCheck(i, steps[i - 1].Stringize(), steps[i].Stringize(),
                Comparison.Of(steps[i - 1], steps[i], Comparison.Effort.OfAQuestion with { Milliseconds = Math.Max(0, share) })));
        }
        return checks;
    }
}
