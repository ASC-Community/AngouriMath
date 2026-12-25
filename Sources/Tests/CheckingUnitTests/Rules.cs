//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Globalization;
using AngouriMath.Core;
using AngouriMath.Kernel;
using static AngouriMath.Entity;
using static AngouriMath.Entity.Number;
using Fraction = AngouriMath.Kernel.Rational;
using Rational = AngouriMath.Entity.Number.Rational;

namespace AngouriMath.Checking.Tests;

/// <summary>Compares the terms with the engine's own values, at points where each variable is a fraction.</summary>
internal static class Rules
{
    /// <summary>How often a point told something.</summary>
    public sealed class Counts
    {
        public int Refused, Equal, NoValue, LeftOut, NotDecided, RoundedAway;
    }

    /// <summary>What is wrong with the translation of e at this point, or null. The engine gets e, and the translation gets what <paramref name="change"/> makes of it.</summary>
    public static string? Broken(Entity e, IReadOnlyDictionary<string, Fraction> point, Counts counts, Func<Entity, Entity>? change = null)
    {
        using var overTheReals = MathS.Settings.Codomain.Set(Domain.Real);
        var translated = change is null ? e : change(e);
        var translation = new Translation("x", translated, e);
        if (translation.Of(translated) is not { } term) { counts.Refused++; return null; }
        var letters = translation.Letters.Prepend('x').ToList();
        var names = translation.Meaning.Split(", ", StringSplitOptions.RemoveEmptyEntries).Select(pair => pair.Split(" stands for ")).ToDictionary(pair => pair[0][0], pair => pair[1]);
        var there = LeftOut.With(term, letters.ToDictionary(letter => letter, letter => point.TryGetValue(names.GetValueOrDefault(letter, letter.ToString()), out var number) ? number : 0), []);
        var expected = new RealValues(translation, point.ToDictionary(pair => pair.Key, pair => pair.Value.Sign < 0 ? Sort.Negative : pair.Value.IsZero ? Sort.Zero : Sort.Positive)).Of(translated);

        var at = point.Aggregate(e, (all, pair) => all.Substitute(pair.Key, Rational.Create(PeterO.Numbers.ERational.FromString(pair.Value.ToString()))));
        if (at.Evaled is not Complex value) { counts.NotDecided++; return null; }
        if (IsRoundedAway(at)) { counts.RoundedAway++; return null; }
        var where = $"{e} at {string.Join(", ", point.Select(pair => $"{pair.Key} = {pair.Value}"))}: engine {Short(value)}";
        var isInfinite = value.RealPart.EDecimal.IsInfinity() || value.ImaginaryPart.EDecimal.IsInfinity();
        var isNaN = value.RealPart.IsNaN || value.ImaginaryPart.IsNaN;
        var sort = isNaN ? Sort.None : isInfinite ? Sort.Infinite : value is not Real r ? Sort.NotReal : r.IsNegative ? Sort.Negative : r.IsZero ? Sort.Zero : Sort.Positive;
        var isReal = (sort & Sort.InBoth) != 0;
        var number = Enclosure.Of(there, 256) ?? Enclosure.Of(there, 4096);

        // Rule 1.
        if (number is { } n)
        {
            if (!isReal) return $"rule 1: {where}, term {n}";
            // The kernel's fraction with 60 digits, against the engine's 100. A tiny result of a difference has fewer.
            var (low, high, engine) = (Decimal(n.Low), Decimal(n.High), value.RealPart.EDecimal);
            var room = PeterO.Numbers.EDecimal.FromString("1e-20").Multiply(engine.Abs()).Add(PeterO.Numbers.EDecimal.FromString("1e-60"));
            if (engine.CompareTo(low.Subtract(room)) < 0 || engine.CompareTo(high.Add(room)) > 0) return $"rule 1: {where}, term {Short(low)}";
            if ((expected & sort) == 0) return $"signs: {where}, expected {expected}";
            counts.Equal++;
            return null;
        }

        // Rule 2.
        if (sort == Sort.None) { counts.NoValue++; return null; }
        var onlyEngine = (Sort)((int)(sort & Sort.InBoth) * 32);
        if (isReal && HasNoValue(there))
        {
            if ((expected & onlyEngine) == 0) return $"rule 2: {where}, the term has no value, expected {expected}";
            counts.LeftOut++;
            return null;
        }
        if ((expected & (sort | onlyEngine)) == 0) return $"signs: {where}, expected {expected}";
        if (isReal) counts.NotDecided++; else counts.NoValue++;
        return null;

        static PeterO.Numbers.EDecimal Decimal(Fraction q)
            => PeterO.Numbers.EDecimal.FromString(q.Numerator.ToString(CultureInfo.InvariantCulture)).Divide(PeterO.Numbers.EDecimal.FromString(q.Denominator.ToString(CultureInfo.InvariantCulture)), PeterO.Numbers.EContext.ForPrecision(200));
        static string Short(object number) => number.ToString() is { Length: > 30 } text ? text[..30] + "..." : number.ToString()!;
    }

    /// <summary>Whether some part is 0 or infinite for the engine only because it is too small or too large for it.</summary>
    /// <remarks>
    /// The engine's decimals end at 10^100000 and 10^(-100000), and a power with an irrational exponent below 10^(-50) is 0. The rules are about the values
    /// that are meant. What infinity a pole has, or a logarithm of 0, is not such a case.
    /// </remarks>
    private static bool IsRoundedAway(Entity at) => at.Nodes.Any(node => node.Evaled is Complex value && node.DirectChildren.All(part => part.Evaled is Complex { IsFinite: true }) && node switch
    {
        Powf(var a, _) => value.IsFinite ? value.IsZero && !((Complex)a.Evaled).IsZero : !((Complex)a.Evaled).IsZero,
        Secantf or Cosecantf => !value.IsFinite || value.IsZero,
        Sinf or Cosf or Tanf or Cotanf => !value.IsFinite,
        _ => false
    });

    /// <summary>Whether it is sure that a number has no value. An enclosure that is not found does not say that.</summary>
    private static bool HasNoValue(Term term) => LeftOut.Parts(term).Any(part => part switch
    {
        Term.Quotient(_, var b) => Enclosure.Of(b, 256) is { } number && number.Low.IsZero && number.High.IsZero,
        Term.SquareRoot(var a) => Enclosure.Of(a, 256) is { } number && number.High.Sign < 0,
        Term.Logarithm(var a) => Enclosure.Of(a, 256) is { } number && number.High.Sign <= 0,
        _ => false
    });
}
