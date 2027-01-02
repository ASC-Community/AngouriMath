//
// Copyright (c) 2019-2027 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Diagnostics;
using AngouriMath;
using AngouriMath.Numerics;
using PeterO.Numbers;
using static AngouriMath.Entity;

namespace AngouriMath.Mcp;

/// <summary>What was shown about two expressions. Each of these is a different claim.</summary>
internal enum Verdict
{
    /// <summary>Their difference simplifies to 0, and no point tried speaks against it. It holds under <see cref="Comparison.Conditions"/>.</summary>
    Equal,

    /// <summary>There is a point where both have a value and the two values differ.</summary>
    NotEqual,

    /// <summary>The two agree at every point where both could be evaluated. That is not a proof.</summary>
    NoDifferenceFound,

    /// <summary>Nothing was shown either way.</summary>
    Unknown,
}

/// <summary>
/// A point, and what the two expressions are there. <paramref name="IsSlight"/> is whether they
/// differ by less than a millionth of the larger, as a number and a decimal rounded from it do.
/// </summary>
internal sealed record PointOfDifference(
    IReadOnlyDictionary<Variable, Entity> At, string Left, string Right, string Difference, bool IsSlight);

/// <summary>
/// Whether two expressions are equal, and no more than was shown: equal with every condition named,
/// different with a point to check, or no difference found at so many points.
/// </summary>
/// <remarks>
/// <para>
/// The variables are real. Values are the library's, so a logarithm or an even root of a negative
/// number is its principal value, a complex number. A few complex points are tried as well, and a
/// difference there is reported apart.
/// </para>
/// <para>
/// A difference is looked for where one is likely: at the numbers written in the expressions, at the
/// zeros of the sums in them, where the arguments of <c>abs</c>, <c>sgn</c>, roots, logarithms and
/// divisors change sign, and on both sides of each of these. Five fixed points between 0 and 4 see
/// nothing of <c>abs(x - 10)</c>'s bend.
/// </para>
/// <para>
/// Two rational values are compared exactly. Other values are compared by the library's enclosures,
/// which hold the exact value, so a difference they show is one. Only where there is no enclosure,
/// as for the gamma function, are two decimals compared with a tolerance.
/// </para>
/// </remarks>
internal sealed record Comparison
{
    public required Verdict Verdict { get; init; }

    /// <summary>The simplified difference of the two sides.</summary>
    public required Entity Difference { get; init; }

    /// <summary>Whether the difference simplifies to 0. With <see cref="Verdict.NotEqual"/> this is a conflict.</summary>
    public required bool SimplifiedToZero { get; init; }

    /// <summary>
    /// What has to hold for both sides to have a value, without what they both ask for. Where one of
    /// these fails, at least one side has no value.
    /// </summary>
    public IReadOnlyList<Entity> Conditions { get; init; } = [];

    /// <summary>Whether <see cref="Conditions"/> was worked out, rather than left empty for want of time.</summary>
    public bool ConditionsAreKnown { get; init; } = true;

    /// <summary>Of <see cref="Conditions"/>, those of the right side alone: what a step to it loses.</summary>
    public IReadOnlyList<Entity> ConditionsOfTheRight { get; init; } = [];

    public PointOfDifference? Witness { get; init; }

    /// <summary>A complex point where the two differ, looked for only where no real one was found.</summary>
    public PointOfDifference? ComplexWitness { get; init; }

    /// <summary>A point where one side alone has a value and no condition of <see cref="Conditions"/> says so.</summary>
    public IReadOnlyDictionary<Variable, Entity>? OneSided { get; init; }

    /// <summary>At how many real points both sides were evaluated and agreed.</summary>
    public int PointsAgreeing { get; init; }

    /// <summary>At how many real points both have a value, and the digits known of them do not decide.</summary>
    public int PointsUndecided { get; init; }

    /// <summary>At how many real points one side alone has a value.</summary>
    public int PointsOneSided { get; init; }

    /// <summary>The first points where one side has a value and the other has none.</summary>
    private IReadOnlyList<IReadOnlyDictionary<Variable, Entity>> OneSidedPoints { get; init; } = [];

    /// <summary>Whether no point with every variable positive shows a difference, and some agree.</summary>
    public bool AgreesOnPositives { get; init; }

    /// <summary>The digits two values that no enclosure tells apart agree to.</summary>
    public const int Digits = 50;

    // What bounds the points is how much is evaluated, which is the same on every machine: nodes of
    // the two sides, over the points. The clock is for what takes long all the same.
    private const int MostPoints = 160;
    private const int NodesOverAllPoints = 4_000;
    public const int MillisecondsForThePoints = 2_000;
    // Each of these points is compared to fifty digits, and the later ones by doubles where those do.
    private const int PointsToEveryDigit = 24;
    // Points compared as two decimals of a hundred digits, for want of an enclosure: the gamma function.
    private const int PointsByDecimals = 10;
    private const int MostDigits = 1000;

    // Decimals without an enclosure: what differs by more than this is different, and what agrees
    // to half the evaluator's digits agrees. Between the two nothing is said, since a special
    // function is not computed to every digit it prints.
    private const double ToleranceOfADifference = 1e-6;
    private const double ToleranceOfDoubles = 1e-9;

    /// <summary>
    /// How much a comparison may cost. It is never more than asked for: what is not reached is not
    /// shown, and the verdict says so.
    /// </summary>
    /// <param name="Milliseconds">For everything together.</param>
    /// <param name="MillisecondsPerPart">For one part of it: the conditions, or one simplification.</param>
    /// <param name="LargestToSimplify">The nodes of a difference that is still simplified, which is the proof, and
    /// searched for the places where a side bends or jumps.</param>
    /// <param name="FewestPoints">How many points are tried, if the clock lets them, however large the two are.</param>
    /// <param name="ShowsTheDifference">Whether the simplified difference is part of the answer, and not only the proof.</param>
    public sealed record Effort(int Milliseconds, int MillisecondsPerPart, int LargestToSimplify, int FewestPoints, bool ShowsTheDifference)
    {
        /// <summary>Of a question whether two expressions are equal. The comparison is the answer.</summary>
        public static readonly Effort OfAQuestion = new(Guard.DefaultTimeoutMs, Guard.DefaultTimeoutMs, int.MaxValue, 30, true);

        /// <summary>Of a check of an answer that was found already, which is worth less than the answer.</summary>
        public static readonly Effort OfAnAnswer = new(3_000, 400, 150, 8, false);
    }

    private sealed record Simplification(Entity Difference, bool IsZero);

    private sealed record Domains(List<Entity> Conditions, List<Entity> OfTheRight, bool HasNoValue);

    /// <summary>
    /// Compares the two. Each part has a thread and a bound of its own, so that one the library does
    /// not come back from loses what it would have shown and nothing else.
    /// </summary>
    public static Comparison Of(Entity left, Entity right, Effort effort)
    {
        var clock = Stopwatch.StartNew();
        int Left() => Math.Clamp(effort.Milliseconds - (int)clock.ElapsedMilliseconds, 0, effort.MillisecondsPerPart);

        var difference = left - right;
        var (raw, zero) = (difference, false);
        var isSmall = raw.Nodes.Count() <= effort.LargestToSimplify;

        var domains = Guard.Check(() =>
        {
            var (all, ofTheRight) = ConditionsOf(left, right, 0, real: true);
            return new Domains(all, ofTheRight, HasNoValueAnywhere(left) || HasNoValueAnywhere(right));
        }, Left());

        // 1 / 0 is not equal to itself: neither side is anything.
        if (domains is { HasNoValue: true })
            return new() { Verdict = Verdict.Unknown, Difference = MathS.NaN, SimplifiedToZero = false };
        if (left.Equals(right) && domains is not null)
            return new() { Verdict = Verdict.Equal, Difference = 0, SimplifiedToZero = true };
        List<Entity>? conditions = domains?.Conditions, ofTheRight = domains?.OfTheRight;

        // A derivative or an integral has a value once it is carried out.
        var carriedOut = Guard.Check(() => Tuple.Create(CarriedOut(left, isSmall), CarriedOut(right, isSmall)), Left());

        // False where it was not simplified at all.
        bool Simplify(Func<Entity> expression)
        {
            var done = Guard.Check(() =>
            {
                var simplified = Simplified(expression());
                return new Simplification(simplified, Numeric.IsZero(simplified));
            }, Left());
            if (done is null) return false;
            if (done.IsZero || !zero) (difference, zero) = (done.Difference, done.IsZero);
            return true;
        }

        var isSimplified = effort.ShowsTheDifference && Simplify(() => raw);
        var found = Searched(new Sides(carriedOut?.Item1 ?? left, carriedOut?.Item2 ?? right, Numeric.Strip(difference)), effort,
            inFull: isSmall, Math.Max(0, effort.Milliseconds - (int)clock.ElapsedMilliseconds));

        if (!isSimplified && found.Witness is null && !effort.ShowsTheDifference && isSmall)
            isSimplified = Simplify(() => raw);

        // Simplify keeps a product it finds tidier, and x * (-1/2 + (1 + 2 * ln(x)) / 2 - ln(x)) is 0.
        if (isSimplified && !zero && found.Witness is null && difference.Nodes.Count() <= LargestToExpand)
        {
            var kept = difference;
            Simplify(() => kept.Expand());
            if (!zero) difference = kept;
        }

        // What the simplification to 0 rested on is a condition as well.
        if (zero && difference is Providedf && Guard.Check(() => ConditionsOf(left, right, difference, real: true).ToTuple(), Left()) is var all)
            (conditions, ofTheRight) = (all?.Item1, all?.Item2);

        // A point where one side has no value and no condition says so.
        var unexplained = found.PointsOneSided == 0 ? null
            : Guard.Check(() => found.OneSidedPoints.Where(point => !(conditions ?? []).Any(condition => FailsAt(condition, point))).Take(1).ToList(), Left());
        var oneSided = unexplained?.FirstOrDefault();

        // Simplify answers for complex values as well, so a complex point against it is evidence
        // against the simplification, and what is left is the points. And where one side or the
        // other has no value at every point tried, agreeing where both have one says nothing. An
        // equality whose conditions are not known is not called one.
        var shown = zero && conditions is not null && found is { Witness: null, ComplexWitness: null }
            && (found.PointsOneSided == 0 || unexplained is { Count: 0 })
            && (found.PointsAgreeing > 0 || found.PointsOneSided == 0);
        var verdict = found.Witness is not null ? Verdict.NotEqual
            : shown ? Verdict.Equal
            : found.PointsAgreeing > 0 ? Verdict.NoDifferenceFound
            : Verdict.Unknown;
        if (verdict is not (Verdict.Equal or Verdict.NoDifferenceFound)) (conditions, ofTheRight) = ([], []);

        return found with
        {
            Verdict = verdict,
            Difference = difference,
            SimplifiedToZero = zero,
            OneSided = oneSided,
            Conditions = conditions ?? [],
            ConditionsAreKnown = conditions is not null,
            ConditionsOfTheRight = ofTheRight ?? [],
        };
    }

    private const int LargestToExpand = 60;

    /// <summary>
    /// The search, <paramref name="inFull"/> with the places where a side bends or jumps and with
    /// complex points, and where it is stopped within a point, what the points before that one showed.
    /// </summary>
    private static Comparison Searched(Sides sides, Effort effort, bool inFull, int milliseconds)
    {
        var allowed = Math.Min(milliseconds, MillisecondsForThePoints);
        var soFar = new SoFar<Comparison>(new() { Verdict = Verdict.Unknown, Difference = sides.Difference, SimplifiedToZero = false });
        return Guard.Check(() => Search(sides, PointsFor(sides, effort), inFull, allowed, soFar), allowed + allowed / 2) ?? soFar.Value;
    }

    private sealed record Sides(Entity Left, Entity Right, Entity Difference)
    {
        public Sides At(IReadOnlyDictionary<Variable, Entity> point) =>
            new(Put(Left, point), Put(Right, point), Put(Difference, point));

        private static Entity Put(Entity expression, IReadOnlyDictionary<Variable, Entity> point)
        {
            foreach (var (variable, value) in point)
                expression = expression.Substitute(variable, value);
            return expression;
        }
    }

    private static Entity Simplified(Entity expression)
    {
        try { return expression.Simplify(); }
        catch (Exception failure) when (failure is not OperationCanceledException) { return expression; }
    }

    private static Entity CarriedOut(Entity side, bool simplify = true)
    {
        if (!side.Nodes.Any(node => node is CalculusOperator)) return side;
        var carried = side.InnerSimplified;
        return simplify && carried.Nodes.Any(node => node is CalculusOperator) ? Simplified(carried) : carried;
    }

    // ---------------------------------------------------------------- conditions

    /// <summary>
    /// What one side asks for to have a value and the other does not, with what the simplification to
    /// 0 rested on. What both ask for is no condition of their equality: where it fails, neither has a value.
    /// </summary>
    /// <remarks>Where the variables are <paramref name="real"/>, what every real number meets is left out.</remarks>
    private static (List<Entity> All, List<Entity> OfTheRight) ConditionsOf(Entity left, Entity right, Entity difference, bool real)
    {
        var (ofLeft, ofRight) = (Conjuncts(left.DomainCondition, real), Conjuncts(right.DomainCondition, real));
        var all = ofLeft.Except(ofRight).Concat(ofRight.Except(ofLeft)).ToList();
        if (difference is Providedf provided)
            all.AddRange(Conjuncts(provided.Predicate, real).Where(c => !ofLeft.Contains(c) && !ofRight.Contains(c)));
        return ([.. all.Distinct()], [.. ofRight.Except(ofLeft)]);
    }

    /// <summary>What one side asks for to have a value and the other does not.</summary>
    public static IReadOnlyList<Entity> ConditionsOf(Entity left, Entity right, bool real) => ConditionsOf(left, right, 0, real).All;

    /// <summary>Whether an expression has no value whatever its variables are, as <c>x / 0</c> has none.</summary>
    public static bool HasNoValueAnywhere(Entity side) => side.DomainCondition == MathS.Boolean.False;

    /// <summary>What has to hold for <paramref name="expression"/> to have a value.</summary>
    public static IReadOnlyList<Entity> DefinedWhere(Entity expression) => Conjuncts(expression.DomainCondition, real: true);

    /// <summary>What has to hold for <paramref name="expression"/>, and everything in it, to be a real number.</summary>
    public static IReadOnlyList<Entity> RealWhere(Entity expression) =>
        Conjuncts(expression.DomainConditionIn(AngouriMath.Core.Domain.Real), real: true);

    /// <summary>The parts of a condition, as the lists of conditions here are written.</summary>
    public static IReadOnlyList<Entity> Parts(Entity condition) => Conjuncts(condition, real: true);

    private static List<Entity> Conjuncts(Entity condition, bool real)
    {
        var found = new List<Entity>();
        var pending = new Stack<Entity>([condition]);
        while (pending.Count > 0)
            switch (pending.Pop())
            {
                case Andf(var left, var right):
                    pending.Push(right);
                    pending.Push(left);
                    break;
                // A product is not 0 where no factor is, a quotient where its dividend is not, and a
                // power where its base is not.
                case Notf(Equalsf(Mulf(var left, var right), Number.Integer { EInteger.IsZero: true })):
                    pending.Push(!right.Equalizes(0));
                    pending.Push(!left.Equalizes(0));
                    break;
                case Notf(Equalsf(Divf(var dividend, var divisor), Number.Integer { EInteger.IsZero: true })):
                    pending.Push(!divisor.Equalizes(0));
                    pending.Push(!dividend.Equalizes(0));
                    break;
                case Notf(Equalsf(Powf(var @base, Number.Rational { ERational.Sign: > 0 }), Number.Integer { EInteger.IsZero: true })):
                    pending.Push(!@base.Equalizes(0));
                    break;
                case var one:
                    var written = Written(one, real);
                    if (written != MathS.Boolean.True && !found.Contains(written)) found.Add(written);
                    break;
            }
        return found;
    }

    /// <summary>
    /// <c>not 2 * x - 2 = 0</c> as <c>not x = 1</c>, so that two writings of one condition are one
    /// condition, and <c>not 1 + x ^ 2 = 0</c> as <c>True</c> where the variables are real.
    /// </summary>
    private static Entity Written(Entity condition, bool real)
    {
        if (condition is Impliesf) return Simplified(condition);
        if (condition is Notf(Equalsf(var side, var other)) && (side - other) is var zero && zero.Vars.ToList() is [var variable])
        {
            if (RootOfALine(zero, variable) is { } root) return !variable.Equalizes(root);
            if (real && IntervalEvaluation.IsNeverZero(zero, variable, Number.Real.NegativeInfinity, Number.Real.PositiveInfinity))
                return MathS.Boolean.True;
        }
        return condition.InnerSimplified;
    }

    // ---------------------------------------------------------------- points

    private static readonly Entity[] Positives = ["0.37", "1.31", "2.17", "0.59", "3.43"];

    // Both signs, the small integers, past pi and 2 pi, small and large.
    private static readonly Entity[] Reals =
    [
        "-3.1", "-1.7", "-0.4", "0.8", "2.6", "0", "1", "-1", "2", "-2", "1/2", "-1/2", "4", "-5", "7", "-9",
        "pi", "-pi/2", "1/1000", "-1/1000", "10^(-9)", "-10^(-9)", "1000 + 1/3", "-1000 - 1/3", "10^6 + 1/7", "-10^6 - 1/7",
    ];

    // Irregular, and past pi off the real line, where ln(e^x) and x part.
    private static readonly Entity[] Complexes =
        ["i", "2/3 + 5/4 * i", "-7/6 + 1/3 * i", "1/5 - 9/7 * i", "-2/7 + 19/5 * i"];

    private static IEnumerable<Dictionary<Variable, Entity>> Rotated(List<Variable> variables, Entity[] values)
    {
        // Rotating gives each variable a different value, so x * y is not mistaken for x^2.
        for (var offset = 0; offset < values.Length; offset++)
            yield return Enumerable.Range(0, variables.Count)
                .ToDictionary(i => variables[i], i => values[(offset + 3 * i) % values.Length]);
    }

    private static IEnumerable<Dictionary<Variable, Entity>> RealPoints(Sides sides, List<Variable> variables, bool inFull)
    {
        if (variables.Count == 0)
        {
            yield return [];
            yield break;
        }
        var given = new HashSet<string>();
        foreach (var point in Rotated(variables, Positives)
            .Concat(Rotated(variables, [.. Reals.Take(5)]))
            .Concat(inFull ? PointsOfInterest(sides, variables) : [])
            .Concat(Rotated(variables, [.. Reals.Skip(5)])))
            if (given.Add(string.Join(", ", variables.Select(variable => point[variable].Evaled.Stringize()))))
                yield return point;
    }

    /// <summary>
    /// One variable at a time where something happens to either side, the others at a fixed value. To
    /// find the places takes more than the points do where the sides are large.
    /// </summary>
    private static IEnumerable<Dictionary<Variable, Entity>> PointsOfInterest(Sides sides, List<Variable> variables)
    {
        var bases = Rotated(variables, ["1.31", "-1.7", "0.8", "-3.1", "2.6"]).Take(variables.Count == 1 ? 1 : 2).ToList();
        var byVariable = new List<List<Dictionary<Variable, Entity>>>();
        foreach (var others in bases)
            foreach (var variable in variables)
            {
                var fixedOthers = others.Where(pair => pair.Key != variable).ToDictionary(pair => pair.Key, pair => pair.Value);
                var at = sides.At(fixedOthers);
                byVariable.Add([.. ValuesOfInterest(at, variable)
                    .Select(value => new Dictionary<Variable, Entity>(fixedOthers) { [variable] = value })]);
            }
        // In turn, so that a limit on the points does not starve the last variable.
        for (var i = 0; byVariable.Any(list => i < list.Count); i++)
            foreach (var list in byVariable)
                if (i < list.Count) yield return list[i];
    }

    private static List<Entity> ValuesOfInterest(Sides at, Variable variable)
    {
        var nodes = new[] { at.Left, at.Right, at.Left.InnerSimplified, at.Right.InnerSimplified }
            .SelectMany(side => side.Nodes).Distinct().ToList();

        var centres = new List<ERational>();
        void Centre(ERational value)
        {
            if (!centres.Any(centre => centre.CompareTo(value) == 0)) centres.Add(value);
        }

        // The zeros of the sums: where x - 10 is 0, whatever the sum stands in.
        foreach (var node in nodes)
            if (node is Sumf or Minusf or Equalsf or Greaterf or GreaterOrEqualf or Lessf or LessOrEqualf
                && RootOfALine(node is ComparisonSign ? node.DirectChildren[0] - node.DirectChildren[1] : node, variable) is Number.Rational root)
                Centre(root.ERational);

        // What bends, jumps or has no value where its argument passes 0.
        var arguments = nodes.SelectMany(node => node switch
        {
            Absf or Signumf => [node.DirectChildren[0]],
            Logf(_, var antilogarithm) => [antilogarithm],
            Divf(_, var divisor) => [divisor],
            Powf(_, Number.Integer { EInteger.Sign: > 0 }) => [],
            Powf(var @base, _) => [@base],
            Maxf or Minf => [node.DirectChildren[0] - node.DirectChildren[1]],
            // A rounding jumps at the integers and the halves, and stays put between them.
            Floorf or Ceilf or Roundf => [node.DirectChildren[0], node.DirectChildren[0] - 1, node.DirectChildren[0] + 1],
            Modf(var dividend, var divisor) => [dividend, dividend - divisor],
            ComparisonSign => [node.DirectChildren[0] - node.DirectChildren[1]],
            _ => Array.Empty<Entity>(),
        }).Where(argument => argument.Vars.Contains(variable)).Distinct().Take(12).ToList();

        var between = new List<Entity>();
        foreach (var argument in arguments)
            if (RootOfALine(argument, variable) is Number.Rational root)
                Centre(root.ERational);
            else
                foreach (var (below, above) in SignChanges(argument, variable).Take(4))
                    between.AddRange([(Entity)below, above]);

        foreach (var node in nodes)
            if (node is Number.Rational { ERational: var number } && !number.IsZero && centres.Count < 24)
            {
                Centre(number);
                Centre(number.Negate());
            }

        // A zero first, a little beside it, and well away from it on both sides.
        var values = new List<Entity>(between);
        foreach (var centre in centres.Take(24))
        {
            var step = centre.IsZero ? ERational.Create(1, 1000) : centre.Abs().Divide(1000);
            values.AddRange([centre, centre.Subtract(step), centre.Add(step), centre.Subtract(ERational.Create(13, 10)), centre.Add(ERational.Create(13, 10))]);
        }
        return [.. values.Distinct()];
    }

    /// <summary>The value of <paramref name="variable"/> where a line in it with rational coefficients is 0, or null.</summary>
    private static Number.Rational? RootOfALine(Entity line, Variable variable)
    {
        if (RationalAt(line, variable, 0) is not { } atZero || RationalAt(line, variable, 1) is not { } atOne) return null;
        var slope = atOne.Subtract(atZero);
        if (slope.IsZero) return null;
        Number.Rational root = Number.Rational.Create(atZero.Divide(slope).Negate());
        // Two points are on a line whatever the expression is; the zero itself is what shows it.
        return RationalAt(line, variable, root) is { IsZero: true }
            && RationalAt(line, variable, 2) is { } atTwo && atTwo.Subtract(atOne).CompareTo(slope) == 0 ? root : null;
    }

    private static ERational? RationalAt(Entity expression, Variable variable, Entity value) =>
        expression.Substitute(variable, value).InnerSimplified is Number.Rational { ERational: var rational } && rational.IsFinite
            ? rational : null;

    /// <summary>Close values of the variable between which the expression changes sign.</summary>
    private static IEnumerable<(Number.Rational Below, Number.Rational Above)> SignChanges(Entity expression, Variable variable)
    {
        EDecimal[] grid = [.. new[] { "-1E6", "-1E3", "-50", "-12", "-5", "-2.3", "-1.1", "-0.3", "-0.01", "0.01", "0.3", "1.1", "2.3", "5", "12", "50", "1E3", "1E6" }
            .Select(EDecimal.FromString)];
        var signs = grid.Select(value => SignAt(value)).ToArray();
        for (var i = 1; i < grid.Length; i++)
        {
            if (signs[i - 1] is not { } before || signs[i] is not { } after || before * after >= 0) continue;
            var (below, above) = (grid[i - 1], grid[i]);
            for (var halvings = 0; halvings < 14; halvings++)
            {
                var middle = below.Add(above).Divide(2, EContext.ForPrecision(12));
                if (SignAt(middle) is not { } sign) break;
                if (sign * before > 0) below = middle;
                else above = middle;
            }
            yield return (Number.Rational.Create(ERational.FromEDecimal(below)), Number.Rational.Create(ERational.FromEDecimal(above)));
        }

        int? SignAt(EDecimal value) =>
            IntervalEvaluation.Of(expression.Substitute(variable, Number.Rational.Create(ERational.FromEDecimal(value)))) is { IsReal: true, Re: var range }
                ? range.Low > 0 ? 1 : range.High < 0 ? -1 : 0
                : null;
    }

    // ---------------------------------------------------------------- the search

    private static Comparison Search(Sides sides, int mostPoints, bool inFull, int milliseconds, SoFar<Comparison> soFar)
    {
        var clock = Stopwatch.StartNew();
        var variables = VariablesOf(sides);

        PointOfDifference? witness = null, complexWitness = null;
        var oneSided = new List<IReadOnlyDictionary<Variable, Entity>>();
        int agreeing = 0, undecided = 0, positive = 0, tried = 0, missing = 0, byDecimals = 0;
        var agreesOnPositives = true;
        (Entity Left, Entity Right)? domains = null;

        // These have no enclosure either, and take no time.
        var rounds = sides.Left.Nodes.Concat(sides.Right.Nodes).Any(node => node is Floorf or Ceilf or Roundf or Modf or Maxf or Minf);

        foreach (var (point, at, isSlow) in CheapFirst(sides, variables, inFull))
        {
            // The first point is always tried, and after a witness only the positive ones, which
            // say whether the two part on the positives too.
            var isPositive = variables.Count > 0 && point.Values.All(value => value.Evaled is Number.Real { EDecimal.Sign: > 0 });
            if (witness is not null && !(isPositive && agreesOnPositives)) continue;
            if (tried > 0 && (isSlow && agreeing > 0 || tried >= mostPoints || byDecimals >= PointsByDecimals || clock.ElapsedMilliseconds > milliseconds)) break;
            tried++;

            switch (At(at, toEveryDigit: tried <= PointsToEveryDigit))
            {
                case (Finding.Agree or Finding.AgreeAsDecimals, _) and (var how, _):
                    agreeing++;
                    if (how == Finding.AgreeAsDecimals && !rounds) byDecimals++;
                    if (isPositive) positive++;
                    break;
                // The value the library gives ln(0) is an infinity, and arctan(1 / ln(0)) has one then. It
                // is nothing to compare: the expression has no value there.
                case (Finding.Differ, { } values):
                    domains ??= (sides.Left.DomainCondition, sides.Right.DomainCondition);
                    if (!HasAValueAt(domains.Value.Left, point) || !HasAValueAt(domains.Value.Right, point)) break;
                    witness ??= new(point, values.Left, values.Right, values.Difference, IsSlight(at));
                    if (isPositive) agreesOnPositives = false;
                    break;
                case (Finding.Undecided, _):
                    undecided++;
                    break;
                case (Finding.OneSided, _):
                    missing++;
                    if (oneSided.Count < 12) oneSided.Add(point);
                    break;
            }
            soFar.Value = Found();
        }

        // Evidence against a simplification to 0, which there is none of where the sides are large.
        if (witness is null && inFull && variables.Count > 0)
            foreach (var point in Rotated(variables, Complexes))
            {
                if (clock.ElapsedMilliseconds > milliseconds) break;
                if (At(sides.At(point), toEveryDigit: true) is not (Finding.Differ, { } values)) continue;
                complexWitness = new(point, values.Left, values.Right, values.Difference, IsSlight(sides.At(point)));
                break;
            }

        return Found();

        Comparison Found() => new()
        {
            Verdict = Verdict.Unknown, Difference = sides.Difference, SimplifiedToZero = false,
            Witness = witness, ComplexWitness = complexWitness, OneSidedPoints = [.. oneSided],
            PointsAgreeing = agreeing, PointsUndecided = undecided, PointsOneSided = missing,
            AgreesOnPositives = agreesOnPositives && positive > 0,
        };
    }

    private static int PointsFor(Sides sides, Effort effort) =>
        Math.Clamp(NodesOverAllPoints / (sides.Left.Nodes.Count() + sides.Right.Nodes.Count()), effort.FewestPoints, MostPoints);

    /// <summary>
    /// The value of one expression at the points a comparison of it would try, null where it has none.
    /// A point where its value is out of reach is left out.
    /// </summary>
    public static IEnumerable<(IReadOnlyDictionary<Variable, Entity> At, Number.Complex? Value)> ValuesOf(Entity expression)
    {
        var clock = Stopwatch.StartNew();
        var carriedOut = CarriedOut(expression);
        var sides = new Sides(carriedOut, carriedOut, 0);
        var mostPoints = PointsFor(sides, Effort.OfAQuestion);
        var tried = 0;
        foreach (var (point, sidesAt, isSlow) in CheapFirst(sides, VariablesOf(sides), inFull: true))
        {
            if (tried > 0 && (isSlow || tried >= mostPoints || clock.ElapsedMilliseconds > MillisecondsForThePoints)) yield break;
            tried++;
            var at = sidesAt.Left;
            if (ValueOf(at.Evaled) is { } value) yield return (point, value);
            else if (HasNoValue(at, at.Evaled)) yield return (point, null);
        }
    }

    private const int MillisecondsForLargeExponents = 1000;
    private const double LargeExponent = 100, ExponentOutOfReach = 1e5;

    private static List<Variable> VariablesOf(Sides sides) =>
        [.. sides.Left.Vars.Concat(sides.Right.Vars).Concat(sides.Difference.Vars)
            .Distinct().OrderBy(variable => variable.Name, StringComparer.Ordinal)];

    private static bool FailsAt(Entity condition, IReadOnlyDictionary<Variable, Entity> point) =>
        At(condition, point) != MathS.Boolean.True;

    private static bool HasAValueAt(Entity domainCondition, IReadOnlyDictionary<Variable, Entity> point) =>
        At(domainCondition, point) != MathS.Boolean.False;

    private static Entity At(Entity condition, IReadOnlyDictionary<Variable, Entity> point)
    {
        foreach (var (variable, value) in point)
            condition = condition.Substitute(variable, value);
        return condition.Evaled;
    }

    /// <summary>
    /// The points, those at which a power has a large exponent last and no longer than
    /// <see cref="MillisecondsForLargeExponents"/>: <c>e^(1000 + 1/3)</c> to a hundred digits takes long,
    /// and seconds inside another function. First of those the ones where doubles show a difference. Slow
    /// are those that doubles do not reach, which are worth it only where nothing else could be compared.
    /// Left out where an exponent is out of reach of the decimals, and where the two agree as far as doubles go.
    /// </summary>
    private static IEnumerable<(Dictionary<Variable, Entity> Point, Sides At, bool IsSlow)> CheapFirst(Sides sides, List<Variable> variables, bool inFull)
    {
        var later = new List<(Dictionary<Variable, Entity>, Sides, bool)>();
        foreach (var point in RealPoints(sides, variables, inFull))
        {
            var at = sides.At(point);
            var exponent = Math.Max(LargestExponent(at.Left), LargestExponent(at.Right));
            if (exponent <= LargeExponent) yield return (point, at, false);
            else if (exponent > ExponentOutOfReach) continue;
            else if (IntervalEvaluation.Of(at.Left) is not { } left || IntervalEvaluation.Of(at.Right) is not { } right)
                later.Add((point, at, true));
            else if (IntervalEvaluation.Agree(left, right, 0) == false) later.Insert(0, (point, at, false));
        }
        var clock = Stopwatch.StartNew();
        foreach (var point in later)
        {
            if (clock.ElapsedMilliseconds > MillisecondsForLargeExponents) yield break;
            yield return point;
        }

        static double LargestExponent(Entity expression) => expression.Nodes.OfType<Powf>()
            .Select(power => IntervalEvaluation.Of(power.Exponent) is { } exponent
                ? Math.Max(exponent.Re.Magnitude, exponent.Im.Magnitude)
                // Past the doubles where there is a large exponent in it, and otherwise not read by the
                // intervals, which is not to say that it is large: floor(x) is not.
                : LargestExponent(power.Exponent) > LargeExponent ? double.PositiveInfinity
                : ValueOf(power.Exponent.Evaled) is { } value ? Magnitude(value).ToDouble() : 0)
            .DefaultIfEmpty(0).Max();
    }

    private enum Finding { Agree, AgreeAsDecimals, Differ, Undecided, OneSided, NoValue }

    /// <summary>Whether the two have different values at the point.</summary>
    public static bool DifferAt(Entity left, Entity right, IReadOnlyDictionary<Variable, Entity> point) =>
        At(new Sides(CarriedOut(left), CarriedOut(right), 0).At(point), toEveryDigit: true).Item1 == Finding.Differ;

    private static (Finding, (string Left, string Right, string Difference)?) At(Sides at, bool toEveryDigit)
    {
        try
        {
            return CompareValues(at, toEveryDigit);
        }
        // A point the library cannot evaluate says nothing about the others.
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            return (Finding.NoValue, null);
        }
    }

    private static (Finding, (string, string, string)?) CompareValues(Sides at, bool toEveryDigit)
    {
        // Two rational numbers are equal or they are not.
        if (ExactlyOf(at.Left) is { } exactLeft && ExactlyOf(at.Right) is { } exactRight)
            return exactLeft == exactRight ? (Finding.Agree, null)
                : (Finding.Differ, (exactLeft.Stringize(), exactRight.Stringize(), (exactLeft - exactRight).InnerSimplified.Stringize()));

        // The enclosures first: where they hold both values, the evaluator's hundred digits of each
        // are not needed to see that the two agree.
        var written = at;
        at = new(ForTheEnclosures(at.Left), ForTheEnclosures(at.Right), ForTheEnclosures(at.Difference));
        double? apartByDoubles = null;
        (PreciseComplexInterval Left, PreciseComplexInterval Right)? sharp = null;
        if (IntervalEvaluation.Of(at.Left) is { } roughLeft && IntervalEvaluation.Of(at.Right) is { } roughRight)
        {
            var apart = roughLeft - roughRight;
            if (IntervalEvaluation.Agree(roughLeft, roughRight, 0) == false)
                apartByDoubles = Math.Max(apart.Re.Mignitude, apart.Im.Mignitude);
            // Small of itself and not only beside the two: a difference of 1 is there next to 10^18 as well.
            else if (!toEveryDigit && Math.Max(apart.Re.Magnitude, apart.Im.Magnitude) < ToleranceOfDoubles
                && IntervalEvaluation.Agree(roughLeft, roughRight, ToleranceOfDoubles) == true)
                return (Finding.Agree, null);
        }
        if (apartByDoubles is null)
        {
            if (PreciseEvaluation.Of(at.Left, Digits) is { } sharpLeft && PreciseEvaluation.Of(at.Right, Digits) is { } sharpRight)
            {
                if (PreciseEvaluation.Agree(sharpLeft, sharpRight, 0) != false)
                    return ATinyDifference(at, sharpLeft, sharpRight)
                        ?? (PreciseEvaluation.Agree(sharpLeft, sharpRight, 1e-30) == true ? (Finding.Agree, null) : (Finding.Undecided, null));
                sharp = (sharpLeft, sharpRight);
            }
        }

        var (left, right) = (written.Left.Evaled, written.Right.Evaled);
        if (ValueOf(left) is not { } l)
            return (ValueOf(right) is not null && HasNoValue(written.Left, left) ? Finding.OneSided : Finding.NoValue, null);
        if (ValueOf(right) is not { } r)
            return (HasNoValue(written.Right, right) ? Finding.OneSided : Finding.NoValue, null);

        var gap = l - r;
        var values = (Shown(l, 20), Shown(r, 20), Shown(gap, 10));
        if (apartByDoubles is { } least)
            return BothReadingsDiffer(EDecimal.FromDouble(least)) ? (Finding.Differ, values) : (Finding.Undecided, null);

        if (sharp is not { } enclosures)
        {
            var (separation, scale) = (Magnitude(gap), EDecimal.Max(Magnitude(l), Magnitude(r)));
            var relative = scale.IsZero ? EDecimal.Zero : separation.Divide(scale, EContext.ForPrecision(20));
            return relative.CompareTo(EDecimal.FromDouble(ToleranceOfADifference)) > 0 && separation.CompareTo(AbsoluteTolerance) > 0 ? (Finding.Differ, values)
                : relative.CompareTo(AbsoluteTolerance) <= 0 || separation.CompareTo(AbsoluteTolerance) <= 0 ? (Finding.AgreeAsDecimals, null)
                : (Finding.Undecided, null);
        }

        return BothReadingsDiffer(EDecimal.Max(Least(enclosures.Left.Re, enclosures.Right.Re), Least(enclosures.Left.Im, enclosures.Right.Im)))
            ? (Finding.Differ, values) : (Finding.Undecided, null);

        // The enclosures and the evaluator are two readings of one expression, and a difference that
        // only the enclosures show is a fault in one of them, not a difference.
        bool BothReadingsDiffer(EDecimal atLeast) => Magnitude(gap).Multiply(2).CompareTo(atLeast) >= 0;

        static EDecimal Least(PreciseInterval a, PreciseInterval b) =>
            EDecimal.Max(EDecimal.Zero, EDecimal.Max(
                a.Low.Subtract(b.High, EContext.ForPrecision(Digits)), b.Low.Subtract(a.High, EContext.ForPrecision(Digits))));
    }

    /// <summary>
    /// The simplified difference can show one too small for the digits taken, as 10^(-60) is. The
    /// sides themselves confirm it, since a simplification alone is not believed.
    /// </summary>
    private static (Finding, (string, string, string)?)? ATinyDifference(Sides at, PreciseComplexInterval sharpLeft, PreciseComplexInterval sharpRight)
    {
        if (at.Difference is Minusf(var left, var right) && left == at.Left && right == at.Right) return null;
        if (PreciseEvaluation.Of(at.Difference, Digits) is { } tiny && !(tiny.Re.ContainsZero && tiny.Im.ContainsZero)
            && DigitsToSee(tiny, sharpLeft) is { } enough
            && PreciseEvaluation.Of(at.Left, enough) is { } finerLeft && PreciseEvaluation.Of(at.Right, enough) is { } finerRight
            && PreciseEvaluation.Agree(finerLeft, finerRight, 0) == false
            && ValueOf(at.Left.Evaled) is { } l && ValueOf(at.Right.Evaled) is { } r)
            return (Finding.Differ, (Shown(l, 20), Shown(r, 20), ValueOf(at.Difference.Evaled) is { } small ? Shown(small, 10) : at.Difference.Stringize()));
        return null;
    }

    private static bool IsSlight(Sides at) =>
        ValueOf(at.Left.Evaled) is { } l && ValueOf(at.Right.Evaled) is { } r
        && Magnitude(l - r).Multiply(1_000_000).CompareTo(EDecimal.Max(Magnitude(l), Magnitude(r))) < 0;

    private static int? DigitsToSee(PreciseComplexInterval tiny, PreciseComplexInterval side)
    {
        static long Exponent(PreciseComplexInterval value) =>
            EDecimal.Max(value.Re.Magnitude, value.Im.Magnitude) is { IsZero: false } size
                ? size.Exponent.ToInt64Checked() + size.Precision().ToInt64Checked() : 0;
        var digits = Exponent(side) - Exponent(tiny) + Digits;
        return digits is > Digits and <= MostDigits ? (int)digits : null;
    }

    /// <summary>
    /// The rational value of an expression made of arithmetic and roundings of rational numbers, or
    /// null. Not asked of one with any other function in it, whose exact value takes long to
    /// not find: <c>erf(1000) + erfc(1000)</c> takes seconds.
    /// </summary>
    private static Number.Complex? ExactlyOf(Entity expression) =>
        expression.Nodes.All(node => node is Number or Sumf or Minusf or Mulf or Divf or Powf or Absf or Signumf or Providedf or Piecewise
            or Statement or Set.SpecialSet || IsRounding(node))
        && expression.InnerSimplified is Number.Complex { RealPart: Number.Rational, ImaginaryPart: Number.Rational } number && number.IsFinite
            ? number : null;

    private static bool IsRounding(Entity node) => node is Floorf or Ceilf or Roundf or Modf or Maxf or Minf;

    /// <summary>
    /// With what the enclosures do not read carried out: a rounding, and a sum in an exponent, for which
    /// they take the principal root of a negative number where the evaluator takes the real one.
    /// <c>(-8)^(1/3)</c> is -2, and <c>(-8)^(2/3 - 1/3)</c> was enclosed at <c>1 + sqrt(3) i</c>.
    /// </summary>
    private static Entity ForTheEnclosures(Entity expression) => expression.Replace(node => node switch
    {
        Powf(var @base, var exponent and not Number) when ExactlyOf(exponent) is { } value => @base.Pow(value),
        _ when IsRounding(node) && ExactlyOf(node) is { } value => value,
        _ => node,
    });

    private static Number.Complex? ValueOf(Entity evaluated) =>
        evaluated is Number.Complex number && !number.IsNaN && number.IsFinite ? number : null;

    /// <summary>
    /// Whether an expression has no value, rather than one that is out of reach: <c>e^(10^6)</c>
    /// evaluates to an infinity, being past the decimals, and has a value.
    /// </summary>
    private static bool HasNoValue(Entity expression, Entity evaluated) =>
        evaluated == MathS.NaN || evaluated is Number.Complex { IsFinite: false } && expression.DomainCondition.Evaled == MathS.Boolean.False;

    private static EDecimal AbsoluteTolerance =>
        EDecimal.Create(1, -MathS.Settings.DecimalPrecisionContext.Value.Precision.ToInt32Checked() / 2);

    private static EDecimal Magnitude(Number.Complex value) =>
        EDecimal.Max(value.RealPart.EDecimal.Abs(), value.ImaginaryPart.EDecimal.Abs());

    private static string Shown(Number.Complex value, int digits)
    {
        var context = EContext.ForPrecision(digits);
        var (real, imaginary) = (value.RealPart.EDecimal.RoundToPrecision(context), value.ImaginaryPart.EDecimal.RoundToPrecision(context));
        return imaginary.IsZero ? real.ToString() : $"{real} + {imaginary}i";
    }
}
