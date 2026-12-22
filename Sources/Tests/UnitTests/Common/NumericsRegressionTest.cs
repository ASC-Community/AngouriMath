//
// Copyright (c) 2019-2022 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using AngouriMath;
using AngouriMath.Extensions;
using PeterO.Numbers;
using Xunit;

namespace AngouriMath.Tests.Common
{
    /// <summary>
    /// Regression tests for parsing, numeric precision and packaging.
    /// Each test names the issue it locks down, so a future refactor that
    /// reintroduces the bug fails loudly.
    /// </summary>
    [Trait("Area", "Common")]
    public sealed class NumericsRegressionTest
    {
        // https://github.com/asc-community/AngouriMath/issues/625
        // `pow(a, b)` used to throw UnhandledParseException, because `pow` was lexed
        // as the implicit product p*o*w and then `(a, b)` was not a valid operand.
        [Theory]
        [InlineData("pow(2, 3)", "2 ^ 3")]
        [InlineData("pow(a, b)", "a ^ b")]
        [InlineData("pow(x + 1, 2)", "(x + 1) ^ 2")]
        [InlineData("pow(2, pow(3, 4))", "2 ^ 3 ^ 4")]
        public void Issue625_PowParses(string input, string expected) =>
            Assert.Equal(expected.ToEntity(), input.ToEntity());

        [Fact]
        public void Issue625_PowEvaluates() =>
            Assert.Equal(8, "pow(2, 3)".EvalNumerical());

        [Fact]
        public void Issue625_PowRequiresTwoArguments() =>
            Assert.Throws<AngouriMath.Core.Exceptions.FunctionArgumentCountException>(
                () => "pow(2)".ToEntity());

        // https://github.com/asc-community/AngouriMath/issues/584
        // 0.125 has no terminating expansion in base 5 (it is 0.0303... repeating),
        // so the digit loop used to spin forever. Terminating expansions must stay exact,
        // and non-terminating ones must stop at the configured decimal precision.
        [Theory]
        [InlineData(2, "1101.001")]
        [InlineData(8, "15.1")]
        [InlineData(10, "13.125")]
        [InlineData(16, "D.2")]
        public void Issue584_TerminatingExpansionsStayExact(int radix, string expected) =>
            Assert.Equal(expected, MathS.ToBaseN(13.125m, radix));

        [Fact]
        public void Issue584_NonTerminatingExpansionTerminatesQuickly()
        {
            var actual = MathS.ToBaseN(13.125m, 5);
            Assert.StartsWith("23.0303030303", actual);
            // 100 decimal digits of precision is ~144 base-5 digits; assert we are
            // bounded rather than pinning the exact constant.
            Assert.InRange(actual.Length, 100, 200);
        }

        [Fact]
        public void Issue584_NonTerminatingExpansionRoundTrips()
        {
            var text = MathS.ToBaseN(13.125m, 5);
            var back = MathS.FromBaseN(text, 5);
            Assert.True((back - 13.125m).Abs() < 0.0001m,
                $"round-trip of {text} gave {back}");
        }

        // Adjacent to https://github.com/asc-community/AngouriMath/issues/584:
        // a zero integer part used to render as the empty string,
        // so ToBaseN(0.5m, 2) produced ".1" and ToBaseN(0m, 2) produced "".
        [Theory]
        [InlineData(0, 2, "0")]
        [InlineData(0, 16, "0")]
        public void Issue584_ZeroIntegerPartIsRendered(int value, int radix, string expected) =>
            Assert.Equal(expected, MathS.ToBaseN(value, radix));

        [Fact]
        public void Issue584_LeadingZeroBeforePoint() =>
            Assert.Equal("0.1", MathS.ToBaseN(0.5m, 2));

        [Fact]
        public void Issue584_NegativeLeadingZeroBeforePoint() =>
            Assert.Equal("-0.1", MathS.ToBaseN(-0.5m, 2));

        [Fact]
        public void Issue584_HonoursPrecisionSetting()
        {
            using var _ = MathS.Settings.DecimalPrecisionContext.Set(
                new PeterO.Numbers.EContext(10, PeterO.Numbers.ERounding.HalfUp, -100, 1000, false));
            var actual = MathS.ToBaseN(13.125m, 5);
            Assert.StartsWith("23.0303", actual);
            Assert.InRange(actual.Length, 10, 30);
        }

        // https://github.com/asc-community/AngouriMath/issues/602
        // https://github.com/asc-community/AngouriMath/issues/210
        // Downcasting used to collapse anything below PrecisionErrorZeroRange (1e-16)
        // onto the integer 0, which destroyed every legitimate small number even
        // though the working precision is 100 digits.
        [Theory]
        [InlineData("e ^ (-5.4 - 6.3 * 6.56)", 5.0849589e-21)]
        [InlineData("e ^ (-40)", 4.2483543e-18)]
        [InlineData("e ^ (-50)", 1.9287498e-22)]
        [InlineData("2 ^ (-100)", 7.8886091e-31)]
        public void Issue602_SmallMagnitudesSurviveEvaluation(string input, double expected)
        {
            var actual = input.ToEntity().EvalNumerical().RealPart.EDecimal.ToDouble();
            Assert.NotEqual(0, actual);
            Assert.Equal(1, actual / expected, 6);
        }

        [Theory]
        [InlineData("1e-20", 1e-20)]
        [InlineData("0.00000000000000000001", 1e-20)]
        [InlineData("1e-40", 1e-40)]
        public void Issue602_SmallLiteralsSurviveParsing(string input, double expected)
        {
            var actual = input.ToEntity().EvalNumerical().RealPart.EDecimal.ToDouble();
            Assert.NotEqual(0, actual);
            Assert.Equal(1, actual / expected, 6);
        }

        // A rational's decimal form is rounded into the precision context when it is built,
        // so 2^(-1000) flushes to zero and 2^10000 saturates to +oo. Taking the logarithm
        // off that decimal reported -oo / +oo for answers that are ordinary numbers.
        [Theory]
        [InlineData("ln(2 ^ 1000) / ln(2 ^ (-1000))")]
        [InlineData("ln(2 ^ 10000) / ln(2 ^ (-10000))")]
        public void Issue210_LogarithmOfExtremePowersIsNotInfinite(string input) =>
            Assert.Equal(-1, input.ToEntity().EvalNumerical().RealPart.EDecimal.ToDouble(), 10);

        [Theory]
        [InlineData("ln(2 ^ (-1000))", -693.14718055994531)]
        [InlineData("ln(2 ^ 10000)", 6931.4718055994531)]
        [InlineData("ln(2 ^ (-10000))", -6931.4718055994531)]
        public void Issue210_LogarithmOfExtremePowersIsAccurate(string input, double expected) =>
            Assert.Equal(1, input.ToEntity().EvalNumerical().RealPart.EDecimal.ToDouble() / expected, 10);

        // The ordinary logarithm paths must be untouched by the above.
        [Theory]
        [InlineData("log(2, 8)", 3)]
        [InlineData("log(10, 1000)", 3)]
        [InlineData("ln(e)", 1)]
        [InlineData("ln(1)", 0)]
        public void Issue210_OrdinaryLogarithmsAreUnaffected(string input, double expected) =>
            Assert.Equal(expected, input.ToEntity().EvalNumerical().RealPart.EDecimal.ToDouble(), 12);

        // The whole point of the downcasting tolerance is that residuals left by exact
        // cancellation still land on 0. Those sit around 1e-99, so tightening the
        // tolerance must not disturb them.
        [Theory]
        [InlineData("sin(pi)")]
        [InlineData("cos(pi / 2)")]
        [InlineData("sqrt(2) ^ 2 - 2")]
        [InlineData("e ^ ln(5) - 5")]
        public void Issue602_ExactCancellationStillReachesZero(string input) =>
            Assert.Equal(Entity.Number.Integer.Create(0), input.ToEntity().EvalNumerical());

        // An explicitly widened tolerance must still be honoured verbatim.
        [Fact]
        public void Issue602_ExplicitToleranceIsStillRespected()
        {
            using var _ = MathS.Settings.PrecisionErrorZeroRange.Set(EDecimal.Create(1, -10));
            Assert.Equal(Entity.Number.Integer.Create(0), "1e-20".ToEntity().EvalNumerical());
        }

        // The parse cache answered a string with whatever it had been parsed to first, under
        // whichever settings were then in force, though a literal is rounded by them as it is
        // parsed. https://github.com/asc-community/AngouriMath/issues/2478
        private static System.IDisposable ScopeOf(string setting) => setting switch
        {
            "zero range 1e-10" => MathS.Settings.PrecisionErrorZeroRange.Set(EDecimal.Create(1, -10)),
            "20 digits" => MathS.Settings.DecimalPrecisionContext.Set(new EContext(20, ERounding.HalfUp, -100000, 100000, false)),
            "max 100" => MathS.Settings.MaxAbsNumeratorOrDenominatorValue.Set(EInteger.FromInt32(100)),
            "no downcasting" => MathS.Settings.DowncastingEnabled.Set(false),
            _ => throw new System.ArgumentException(setting),
        };

        // The type with the value: an Integer and a Real of one value are different parses.
        private static (System.Type, Entity) Parse(string text, bool useCache = true)
        {
            var parsed = MathS.FromString(text, useCache);
            return (parsed.GetType(), parsed);
        }

        [Theory]
        [InlineData("1e-20", "zero range 1e-10")]
        [InlineData("0.333333333333333333333333", "zero range 1e-10")]
        [InlineData("0.333333333333333333333333", "20 digits")]
        [InlineData("1.00000000001", "zero range 1e-10")]
        [InlineData("0.142857142857142857142857142857", "20 digits")]
        [InlineData("0.12345679", "20 digits")]
        [InlineData("0.12345679", "max 100")]
        [InlineData("1", "no downcasting")]
        [InlineData("0.1", "no downcasting")]
        public void Issue2478_ACachedParseIsTheParseUnderTheSettingsInForce(string text, string setting)
        {
            var atDefaults = Parse(text, useCache: false);
            (System.Type, Entity) inScope;
            using (ScopeOf(setting))
                inScope = Parse(text, useCache: false);
            Assert.NotEqual(atDefaults, inScope);

            // Defaults first, then the scope, on one string object.
            var first = new string(text.ToCharArray());
            Assert.Equal(atDefaults, Parse(first));
            using (ScopeOf(setting))
                Assert.Equal(inScope, Parse(first));

            // The scope first, then the defaults.
            var second = new string(text.ToCharArray());
            using (ScopeOf(setting))
                Assert.Equal(inScope, Parse(second));
            Assert.Equal(atDefaults, Parse(second));

            // And the interned literal, which every assembly in the process shares.
            var interned = string.Intern(text);
            Assert.Equal(atDefaults, Parse(interned));
            using (ScopeOf(setting))
                Assert.Equal(inScope, Parse(interned));
            Assert.Equal(atDefaults, Parse(interned));
        }

        // An end the zero range reads as 0, against a member 10^-15 from it. Inside a zero range of 1e-10 the end
        // 1/3 - 0.333333333333, about 3.3e-13, evaluates to 0, and the member was read as above it. Evaluations
        // within the zero range of each other are compared past it, so the answer is the same under either
        // setting, and in either order. https://github.com/asc-community/AngouriMath/issues/2479
        // https://github.com/asc-community/AngouriMath/issues/2885
        [Fact]
        public void Issue2885_AnIntervalEndIsComparedPastTheZeroRange()
        {
            var interval = (Entity.Set)MathS.FromString("[1/3 - 0.333333333333; 1]", useCache: false);
            var member = MathS.FromString("1/10^15");
            Assert.False(interval.Contains(member));
            using (CacheScope("zero range 1e-10"))
                Assert.False(interval.Contains(member));
            Assert.False(interval.Contains(member));
        }

        // A scope is the calling flow's, so one thread's scope must not decide what another
        // thread's parse of the same string object is, in either order.
        // https://github.com/asc-community/AngouriMath/issues/2478
        [Fact]
        public void Issue2478_AScopeOnOneThreadDoesNotReachAnothersParse()
        {
            var atDefaults = Parse("1e-20", useCache: false);
            (System.Type, Entity) inScope;
            using (ScopeOf("zero range 1e-10"))
                inScope = Parse("1e-20", useCache: false);
            Assert.NotEqual(atDefaults, inScope);

            (System.Type, Entity) OnAThread(string text, bool scoped)
            {
                (System.Type, Entity) result = default;
                var thread = new System.Threading.Thread(() =>
                {
                    using var _ = scoped ? ScopeOf("zero range 1e-10") : null;
                    result = Parse(text);
                });
                thread.Start();
                thread.Join();
                return result;
            }

            var first = new string("1e-20".ToCharArray());
            Assert.Equal(atDefaults, OnAThread(first, scoped: false));
            Assert.Equal(inScope, OnAThread(first, scoped: true));

            var second = new string("1e-20".ToCharArray());
            Assert.Equal(inScope, OnAThread(second, scoped: true));
            Assert.Equal(atDefaults, OnAThread(second, scoped: false));
        }

        // https://github.com/asc-community/AngouriMath/issues/561
        // The reporter's 4x4 matrix spans 1e5 to 1e50, so entries of its inverse fall
        // below 1e-16 and downcasting rounded them to zero. Fixed by the same change as
        // https://github.com/asc-community/AngouriMath/issues/602;
        // pinned here because the matrix path reaches it by its own route.
        [Fact]
        public void Issue561_LargeValuedMatrixInvertsExactly()
        {
            var matrix = MathS.Matrix(new Entity[4, 4]
            {
                { 112085.589993654798036004649475216865539550781250, 637642819921.509799957275390625, 20692733745923116440.0, 985012471441596398530723840.0 },
                { 637642819921.509799957275390625, 20692733745923116440.0, 985012471441596398530723840.0, 53035823659846109665657533505732608.0 },
                { 20692733745923116440.0, 985012471441596398530723840.0, 53035823659846109665657533505732608.0, 3088144109088191970827418502918634458841088.0 },
                { 985012471441596398530723840.0, 53035823659846109665657533505732608.0, 3088144109088191970827418502918634458841088.0, 190454802288659943182846234171424053458511757049856.0 }
            });
            var product = (Entity.Matrix)(matrix * matrix.Inverse).InnerSimplified;
            Assert.Equal(MathS.IdentityMatrix(4), product);
        }

        // A value cached on a node was answered under whatever settings it had first been
        // computed under, though an evaluation rounds by them: 1/3 - 0.33333333333333333333
        // evaluated inside a zero range of 1e-10 was 0 afterwards at the defaults, where it is
        // 3.3E-21. https://github.com/asc-community/AngouriMath/issues/2479
        private static System.IDisposable CacheScope(string setting) => setting switch
        {
            "zero range 1e-10" => MathS.Settings.PrecisionErrorZeroRange.Set(EDecimal.Create(1, -10)),
            "20 digits" => MathS.Settings.DecimalPrecisionContext.Set(new EContext(20, ERounding.HalfUp, -100000, 100000, false)),
            _ => throw new System.ArgumentException(setting),
        };

        // Compared with Equals rather than Assert.Equal, which reads a matrix as a sequence and
        // recursed until the stack overflowed on a failure.
        private static void ValueIs(object expected, object actual)
            => Assert.True(Equals(expected, actual), $"{actual} where {expected}");

        private static (Entity Node, System.Func<Entity, object> Read) CachedValue(string cache) => cache switch
        {
            "Evaled" => (MathS.FromString("1/3 - 0.33333333333333333333", useCache: false), e => e.Evaled),
            "Evaled 1 + 1e-20" => (MathS.FromString("1 + 1e-20", useCache: false), e => e.Evaled),
            "InnerSimplified" => (MathS.FromString("x * (1/3 - 0.33333333333333333333)", useCache: false), e => e.InnerSimplified),
            "DomainCondition" => (MathS.FromString("1 / (x - (1/3 - 0.33333333333333333333))", useCache: false), e => e.DomainCondition),
            "Determinant" => (MathS.FromString("[[0.333333333333333333333333, 1], [1, 3]]", useCache: false), e => ((Entity.Matrix)e).Determinant!),
            "Rank" => (MathS.FromString("[[0.333333333333333333333333, 1], [1, 3]]", useCache: false), e => ((Entity.Matrix)e).Rank),
            "Inverse" => (MathS.FromString("[[0.333333333333333333333333, 1], [1, 3]]", useCache: false), e => (object?)((Entity.Matrix)e).Inverse ?? "none"),
            _ => throw new System.ArgumentException(cache),
        };

        [Theory]
        [InlineData("Evaled", "zero range 1e-10")]
        [InlineData("Evaled 1 + 1e-20", "zero range 1e-10")]
        [InlineData("Evaled 1 + 1e-20", "20 digits")]
        [InlineData("InnerSimplified", "zero range 1e-10")]
        [InlineData("DomainCondition", "zero range 1e-10")]
        [InlineData("Determinant", "zero range 1e-10")]
        [InlineData("Rank", "zero range 1e-10")]
        [InlineData("Inverse", "zero range 1e-10")]
        public void Issue2479_ACachedValueIsTheValueUnderTheSettingsInForce(string cache, string setting)
        {
            var atDefaults = CachedValue(cache).Read(CachedValue(cache).Node);
            object inScope;
            using (CacheScope(setting))
                inScope = CachedValue(cache).Read(CachedValue(cache).Node);
            Assert.False(Equals(atDefaults, inScope), $"{atDefaults} is the value in the scope too");

            // The defaults first, then the scope, then the defaults again, on one node.
            var (first, read) = CachedValue(cache);
            ValueIs(atDefaults, read(first));
            using (CacheScope(setting))
                ValueIs(inScope, read(first));
            ValueIs(atDefaults, read(first));

            // The scope first, then the defaults, then the scope again.
            var (second, _) = CachedValue(cache);
            using (CacheScope(setting))
                ValueIs(inScope, read(second));
            ValueIs(atDefaults, read(second));
            using (CacheScope(setting))
                ValueIs(inScope, read(second));
        }

        // A scope is the calling flow's, so one thread's scope must not decide what another
        // thread reads from the same node, in either order.
        // https://github.com/asc-community/AngouriMath/issues/2479
        [Fact]
        public void Issue2479_AScopeOnOneThreadDoesNotReachAnothersValue()
        {
            Entity Evaluated(Entity node, bool scoped)
            {
                Entity result = node;
                var thread = new System.Threading.Thread(() =>
                {
                    using var _ = scoped ? CacheScope("zero range 1e-10") : null;
                    result = node.Evaled;
                });
                thread.Start();
                thread.Join();
                return result;
            }
            const string expression = "1/3 - 0.33333333333333333333";
            var atDefaults = MathS.FromString(expression, useCache: false).Evaled;
            Entity inScope;
            using (CacheScope("zero range 1e-10"))
                inScope = MathS.FromString(expression, useCache: false).Evaled;
            Assert.False(Equals(atDefaults, inScope), $"{atDefaults} is the value in the scope too");

            var first = MathS.FromString(expression, useCache: false);
            ValueIs(atDefaults, Evaluated(first, scoped: false));
            ValueIs(inScope, Evaluated(first, scoped: true));

            var second = MathS.FromString(expression, useCache: false);
            ValueIs(inScope, Evaluated(second, scoped: true));
            ValueIs(atDefaults, Evaluated(second, scoped: false));
        }

        // Scopes opened and closed in order put the settings back as they were, so a value
        // computed before them is still the value after them, and is not computed again.
        // https://github.com/asc-community/AngouriMath/issues/2479
        [Fact]
        public void Issue2479_ABalancedScopeKeepsTheCachedValue()
        {
            var node = MathS.FromString("sin(1) + x", useCache: false);
            var before = node.Evaled;
            using (CacheScope("zero range 1e-10"))
            using (CacheScope("20 digits"))
            { }
            Assert.Same(before, node.Evaled);
        }

        // Threads opening and closing scopes of their own, nested, at once, over one node, each
        // read the value an evaluation from scratch gives under its own settings -- while the
        // states they reach are made, raced for and shared between them.
        // https://github.com/asc-community/AngouriMath/issues/2479
        [Fact]
        public void Issue2479_ThreadsInScopesOfTheirOwnReadTheirOwnValues()
        {
            const string expression = "1/3 - 0.33333333333333333333 + sqrt(2) / 10^30";
            var shared = MathS.FromString(expression, useCache: false);
            var scopes = new System.Func<System.IDisposable>[]
            {
                () => MathS.Settings.PrecisionErrorZeroRange.Set(EDecimal.Create(1, -10)),
                () => MathS.Settings.DecimalPrecisionContext.Set(new EContext(20, ERounding.HalfUp, -100000, 100000, false)),
                () => MathS.Settings.DecimalPrecisionContext.Set(new EContext(40, ERounding.HalfUp, -100000, 100000, false)),
                () => MathS.Settings.DowncastingEnabled.Set(false),
            };
            var failures = new System.Collections.Concurrent.ConcurrentBag<string>();
            var threads = new System.Threading.Thread[8];
            for (var t = 0; t < threads.Length; t++)
            {
                var seed = t;
                threads[t] = new System.Threading.Thread(() =>
                {
                    var random = new System.Random(seed);
                    for (var round = 0; round < 150; round++)
                    {
                        var open = new System.Collections.Generic.List<System.IDisposable>();
                        for (var depth = random.Next(4); depth > 0; depth--)
                        {
                            open.Add(scopes[random.Next(scopes.Length)]());
                            var expected = MathS.FromString(expression, useCache: false).Evaled;
                            var actual = shared.Evaled;
                            if (!Equals(expected, actual))
                                failures.Add($"{actual} where {expected}");
                        }
                        // Closed in a random order, so that some are out of order.
                        while (open.Count > 0)
                        {
                            var at = random.Next(open.Count);
                            open[at].Dispose();
                            open.RemoveAt(at);
                            var expected = MathS.FromString(expression, useCache: false).Evaled;
                            if (!Equals(expected, shared.Evaled))
                                failures.Add($"{shared.Evaled} where {expected}, after a close");
                        }
                    }
                });
            }
            foreach (var thread in threads)
                thread.Start();
            foreach (var thread in threads)
                thread.Join();
            Assert.Empty(failures);
        }

        // Tightening the tolerance above stops Newton's own noise from being rounded away
        // with it. The iteration works in double precision and starts from a grid, so the
        // same root reached from different starting points differs in the last digits;
        // left alone, the one real root of this quintic came back as four different
        // complex numbers with imaginary parts around 1e-19.
        [Fact]
        public void Issue602_NewtonRootsDoNotCarryIterationNoise()
        {
            var roots = "x ^ 5 + 3 * x + 1 = 0".ToEntity().Solve("x");
            var finite = Assert.IsType<Entity.Set.FiniteSet>(roots);
            Assert.Contains(finite, root => root is Entity.Number.Real);
            Assert.DoesNotContain(finite, root =>
                root is Entity.Number.Complex complex and not Entity.Number.Real
                && complex.ImaginaryPart.EDecimal.Abs().ToDouble() < 1e-15);
        }

        // An exact expression whose parts are below 10^-100 was evaluated in a context whose least
        // exponent was -100, so those parts flushed to 0 and the digits built on them were wrong:
        // sqrt(1/10^200 + 1/10^210) * 10^100 was 0. The fixed-point sine and arctangent had the same
        // floor at their absolute precision, and the sine's reduction by 2 pi lost a digit for each
        // the argument has before its point. The true values are mpmath's at sixty digits.
        // https://github.com/asc-community/AngouriMath/issues/2668
        [Theory]
        [InlineData("sqrt(1/10^200 + 1/10^210) * 10^100", "1.0000000000499999999987500000000624999999960937500002734375")]
        [InlineData("sqrt(10^(-300)) * 10^150", "1")]
        [InlineData("2^(-1000) * sqrt(2) * 2^1000", "1.41421356237309504880168872420969807856967187537694807317667973799")]
        [InlineData("exp(-1000) * 10^435", "5.07595889754945676529180947957433691930559928289283736183239")]
        [InlineData("sin(1/10^200) * 10^200", "1")]
        [InlineData("tan(1/10^200) * 10^200", "1")]
        [InlineData("arctan(1/10^200) * 10^200", "1")]
        [InlineData("arcsin(1/10^200) * 10^200", "1")]
        [InlineData("exp(3000) * exp(-3000)", "1")]
        // And the reduction of a large argument by 2 pi, in pi's working digits and the argument's.
        [InlineData("sin(10^60)", "0.830389765219342664664061785421328756641175851463071410787033")]
        [InlineData("sin(10^500)", "0.311026930907900280476371099336527312857391520496193130880434")]
        [InlineData("cos(10^5000)", "-0.727450551412833233187102017089898394988591219691054476349643")]
        [InlineData("sin(2^1000)", "-0.159201703086242438240048630820839033813686898777465015367511")]
        public void Issue2668_AnExactExpressionBelowTheExponentFloorKeepsItsDigits(string expression, string trueValue)
        {
            var value = Assert.IsAssignableFrom<Entity.Number.Real>(expression.ToEntity().EvalNumerical());
            var expected = EDecimal.FromString(trueValue);
            Assert.True(value.EDecimal.Subtract(expected).Abs().CompareTo(expected.Abs().Multiply(EDecimal.FromString("1E-55"))) <= 0,
                $"{expression} is {value}");
        }

        // A complex number's parts below the floor flushed too, and the imaginary part was lost:
        // (1/10^200 + i/10^200) * 10^200 was 1. https://github.com/asc-community/AngouriMath/issues/2668
        [Fact]
        public void Issue2668_AComplexNumberBelowTheExponentFloorKeepsBothParts()
        {
            var value = Assert.IsAssignableFrom<Entity.Number.Complex>("(1/10^200 + i/10^200) * 10^200".ToEntity().EvalNumerical());
            Assert.Equal(EDecimal.One, value.RealPart.EDecimal.RoundToPrecision(EContext.ForPrecision(50)));
            Assert.Equal(EDecimal.One, value.ImaginaryPart.EDecimal.RoundToPrecision(EContext.ForPrecision(50)));
        }

        // The exact roots Solve writes for an equation in 10^20 x evaluated to wrong digits, a residual
        // of 1.36, because their parts are below 10^-100; mpmath puts the root at
        // (0.393078192784 + 0.273588473883i) / 10^20. https://github.com/asc-community/AngouriMath/issues/2668
        [Fact]
        public void Issue2668_AnExactRootAtTenToTheMinusTwentyEvaluatesToARoot()
        {
            var equation = "((-2i) + 3y) + (-2 + 3y) abs(-3y) = 0".ToEntity().Substitute("y", "10^20 x");
            var roots = Assert.IsType<Entity.Set.FiniteSet>(equation.Solve("x"));
            Assert.NotEmpty(roots);
            foreach (var root in roots)
            {
                var scaled = Assert.IsAssignableFrom<Entity.Number.Complex>((root * "10^20").EvalNumerical());
                var residual = Assert.IsAssignableFrom<Entity.Number.Complex>(
                    "((-2i) + 3y) + (-2 + 3y) abs(-3y)".ToEntity().Substitute("y", scaled).EvalNumerical());
                Assert.True(residual.Abs().EDecimal.CompareTo(EDecimal.FromString("1E-80")) < 0, $"{root} leaves {residual}");
            }
        }

        // Past the exponents an exponential is +oo or 0 from its argument's size alone: worked through, sinh of
        // exp(10000), 8.8e4342, took 38 seconds to be +oo once the exponents reached a hundred thousand, and
        // erf(10^5000) did not finish in twenty.
        // https://github.com/asc-community/AngouriMath/issues/2668
        [Theory]
        [InlineData("sinh(exp(10000))", "+oo")]
        [InlineData("sinh(-10^5000)", "-oo")]
        [InlineData("cosh(exp(10000))", "+oo")]
        [InlineData("tanh(exp(10000))", "1")]
        [InlineData("tanh(-10^5000)", "-1")]
        // And a special function past 10^1000 is the value at the infinity it was there, not worked through its digits.
        [InlineData("erf(10^5000)", "1")]
        [InlineData("erfc(-10^5000)", "2")]
        [InlineData("Ei(-10^5000)", "0")]
        [InlineData("Shi(exp(10000))", "+oo")]
        [InlineData("gamma(exp(10000))", "+oo")]
        public void Issue2668_AFunctionPastTheExponentsTerminates(string expression, string expected)
        {
            Entity? value = null;
            var task = System.Threading.Tasks.Task.Run(() => value = expression.ToEntity().Evaled);
            Assert.True(task.Wait(System.TimeSpan.FromSeconds(30)), $"{expression} did not finish in thirty seconds");
            Assert.Equal(expected.ToEntity().Evaled, value);
        }

        // zeta past a double's range counted its terms through doubles, overflowed into a negative precision and
        // threw; it is left as written, as it is from a million. https://github.com/asc-community/AngouriMath/issues/2668
        [Theory]
        [InlineData("zeta(-10^900)")]
        [InlineData("zeta(-exp(3000))")]
        public void Issue2668_AZetaPastTheSummationIsLeftAsWritten(string expression)
            => Assert.IsType<Entity.Zetaf>(expression.ToEntity().Evaled);

        // A decimal argument is known to the working digits, and past 10^(precision - 16) its reduction by 2 pi leaves
        // fewer than sixteen of them: cos(exp(300)) was 0.23 where it is -0.98, and cos(exp(10000)), +oo before
        // the exponents were widened, was 0.31 where it is 0.92. Such a value has none to give.
        // https://github.com/asc-community/AngouriMath/issues/2668
        [Theory]
        [InlineData("cos(sinh(10000))")]
        [InlineData("cos(exp(10000))")]
        [InlineData("cos(exp(2000))")]
        [InlineData("cos(exp(300))")]
        [InlineData("cos(exp(250))")]
        [InlineData("sin(exp(300))")]
        [InlineData("cos(sinh(300))")]
        [InlineData("cos(sqrt(2)*10^200)")]
        [InlineData("cos(pi*10^200)")]
        [InlineData("tan(exp(500))")]
        [InlineData("cotan(exp(300))")]
        [InlineData("sin(exp(300) + i)")]
        [InlineData("e^(i*exp(300))")]
        [InlineData("(-1)^(exp(300))")]
        public void Issue2668_APeriodicFunctionOfADecimalPastItsDigitsHasNoValue(string expression)
            => Assert.Equal(MathS.NaN, expression.ToEntity().Evaled);

        // An exact argument is reduced exactly, at any size; and a function whose oscillating part is below its digits
        // keeps the rest. The values are mpmath's. https://github.com/asc-community/AngouriMath/issues/2668
        [Theory]
        [InlineData("cos(10^150 + 1/3)", "0.0181629167167074281157879688213")]
        [InlineData("cos(10^150/3)", "0.80881903093981837173")]
        [InlineData("sin(exp(190))", "-0.909399059783367503856902439782")]
        [InlineData("Si(exp(300))", "1.5707963267948966192313216916397514420985846996875529")]
        public void Issue2668_APeriodicFunctionKeepsTheDigitsItHas(string expression, string trueValue)
        {
            var value = Assert.IsAssignableFrom<Entity.Number.Real>(expression.ToEntity().Evaled);
            Assert.True(value.EDecimal.Subtract(EDecimal.FromString(trueValue)).Abs().CompareTo(EDecimal.FromString("1E-10")) <= 0,
                $"{expression} is {value}");
        }

        [Fact]
        public void Issue2668_TheExponentialIntegralFarUpTheImaginaryAxisIsIPi()
        {
            var value = Assert.IsAssignableFrom<Entity.Number.Complex>("Ei(i*exp(300))".ToEntity().Evaled);
            Assert.True(value.RealPart.EDecimal.IsZero, $"Ei(i exp(300)) is {value}");
            Assert.True(value.ImaginaryPart.EDecimal.Subtract(EDecimal.FromString("3.14159265358979323846")).Abs().CompareTo(EDecimal.FromString("1E-10")) <= 0,
                $"Ei(i exp(300)) is {value}");
        }

        // Past about 10^50 a complex path took a part for a residual against the size of the argument, which a sine,
        // a cosine or arcsin's imaginary part never reaches: arcsin(10^100) lost its imaginary part, tanh(10^60 i) kept
        // a real part of -2.2 that is 0, and Ci(10^50) was 0. And arcsin's real part was a difference of two moduli of
        // the argument's size, with no digits left past 10^110: arcsin(10^200) was 0. Each part is held to a relative
        // 1e-10 of mpmath's at 2000 digits, and a part that is 0 to 0; arcsin of a real past 1 is taken from below the
        // axis and of one below -1 from above, as mpmath takes them. https://github.com/asc-community/AngouriMath/issues/2675,
        // https://github.com/asc-community/AngouriMath/issues/2781
        [Theory]
        [InlineData("arcsin(10^100)", "1.57079632679489661923132169164", "-230.95165647996451371121637759")]
        [InlineData("arcsin(10^200)", "1.57079632679489661923132169164", "-461.210165779369082113015523058")]
        [InlineData("arcsin(10^500)", "1.57079632679489661923132169164", "-1151.98569367758278731841295946")]
        [InlineData("arcsin(10^999)", "1.57079632679489661923132169164", "-2300.97565508161158364339069535")]
        [InlineData("arcsin(-10^500)", "-1.57079632679489661923132169164", "1151.98569367758278731841295946")]
        [InlineData("arcsin(10^100 * i)", "0", "230.95165647996451371121637759")]
        [InlineData("arccos(10^500)", "0", "1151.98569367758278731841295946")]
        [InlineData("arccos(10^100 * i)", "1.57079632679489661923132169164", "-230.95165647996451371121637759")]
        [InlineData("arccos(-10^200)", "3.14159265358979323846264338328", "-461.210165779369082113015523058")]
        [InlineData("arcsin(10^1500)", "1.57079632679489661923132169164", "-3454.57078667162847133640441415")]
        [InlineData("arccos(10^1500 * i)", "1.57079632679489661923132169164", "-3454.57078667162847133640441415")]
        [InlineData("tanh(10^60 * i)", "0", "-1.4903359261613561946874765172")]
        [InlineData("tanh(10^50 * i)", "0", "1.28709970950297036450135358364")]
        [InlineData("coth(10^50 * i)", "0", "-0.7769405840252753186326085493")]
        [InlineData("e^(10^60 * i)", "-0.557182948248566708972916420591", "0.830389765219342664664061785421")]
        [InlineData("sin(10^60 + i)", "1.2813583660587445178598677057", "-0.654802065859688050757503200314")]
        [InlineData("cos(10^60 + i)", "-0.859778217491627438906842228781", "-0.975875043275367546817436179076")]
        [InlineData("Ci(10^50)", "-7.89672493429310082710289539917E-51", "0")]
        [InlineData("Ci(10^100)", "-3.72376123661276688262086695553E-101", "0")]
        [InlineData("Ci(10^500)", "3.11026930907900280476371099337E-501", "0")]
        [InlineData("Si(10^500)", "1.57079632679489661923132169164", "0")]
        [InlineData("Ei(10^50 * i)", "-7.89672493429310082710289539917E-51", "3.14159265358979323846264338328")]
        [InlineData("Ei(-10^60 * i)", "8.30389765219342664664061785421E-61", "-3.14159265358979323846264338328")]
        [InlineData("sqrt(10^50 + i)", "1.0E+25", "5.0E-26")]
        public void Issue2675_ALargeArgumentKeepsEveryPartOfItsValue(string expression, string trueReal, string trueImaginary)
        {
            var value = Assert.IsAssignableFrom<Entity.Number.Complex>(expression.ToEntity().Evaled);
            foreach (var (part, truth) in new[] { (value.RealPart.EDecimal, trueReal), (value.ImaginaryPart.EDecimal, trueImaginary) })
            {
                var expected = EDecimal.FromString(truth);
                Assert.True(part.IsFinite && part.Subtract(expected).Abs().CompareTo(expected.Abs().Multiply(EDecimal.FromString("1E-10"))) <= 0,
                    $"{expression} is {value}, where it is {trueReal} + {trueImaginary}i");
            }
        }

        // An infinite part leaves arcsin's imaginary part infinite and its real part the limit along the direction the
        // argument goes off in: arcsin(-oo) was pi/2 - oo i, where arcsin(-x) for a real x past 1 is -pi/2 + i arcosh x.
        // https://github.com/asc-community/AngouriMath/issues/2675, and the side below -1 from
        // https://github.com/asc-community/AngouriMath/issues/2781
        [Theory]
        [InlineData("arcsin(-oo)", "-pi/2", "+oo")]
        [InlineData("arcsin(+oo)", "pi/2", "-oo")]
        [InlineData("arccos(-oo)", "pi", "-oo")]
        [InlineData("arcsin(+oo * i)", "0", "+oo")]
        public void Issue2675_AnArcsineOfAnInfinityGoesOffAlongItsDirection(string expression, string real, string imaginary)
        {
            var value = Assert.IsAssignableFrom<Entity.Number.Complex>(expression.ToEntity().Evaled);
            var expectedReal = Assert.IsAssignableFrom<Entity.Number.Real>(real.ToEntity().Evaled).EDecimal;
            Assert.True(value.RealPart.EDecimal.Subtract(expectedReal).Abs().CompareTo(EDecimal.FromString("1E-50")) <= 0, $"{expression} is {value}");
            Assert.Equal(Assert.IsAssignableFrom<Entity.Number.Real>(imaginary.ToEntity().Evaled).EDecimal, value.ImaginaryPart.EDecimal);
        }

        // A rational root of an exact number is that root only where its power is the number exactly: one
        // within 1e-16 of it was taken, so the square root of 9 + 4/10^24 was 3, which made the quadratic
        // x^2 - 3x - 1/10^24 lose both its roots. The differences are worked out in mpmath at eighty digits.
        // https://github.com/asc-community/AngouriMath/issues/2482
        [Theory]
        [InlineData("sqrt(9 + 4/10^24) - 3", "6.66666666666666666666666592593e-25")]
        [InlineData("(8 + 1/10^30)^(1/3) - 2", "8.33333333333333333333333333333e-32")]
        public void Issue2482_ARootOfAnExactNumberIsRationalOnlyWhereItIsExact(string difference, string trueValue)
        {
            var value = Assert.IsAssignableFrom<Entity.Number.Real>(difference.ToEntity().EvalNumerical());
            var expected = EDecimal.FromString(trueValue);
            Assert.True(value.EDecimal.Subtract(expected).Abs().CompareTo(expected.Multiply(EDecimal.FromString("1E-25"))) <= 0,
                $"{difference} is {value}");
        }

        // A logarithm near 1 is taken with the digits it cancels, so a part far below the rest of the value, or below
        // the working digits, is kept: ln(1 + 10^(-60)) was 0, and with it every area function past 10^50, a square
        // root's imaginary part below 10^(-50) of its real part, and Ci's imaginary part, which its branch terms took for
        // a residual. A logarithm of 1 that is a residual is 0 still. Each part is held to a relative 1e-10 of mpmath's
        // at 1200 digits, and a part that is 0 to 0. https://github.com/asc-community/AngouriMath/issues/2677
        // These answer the downcasting's residuals, and go with it in v3:
        // https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
        [Theory]
        [InlineData("arcoth(10^60)", "1.0e-60", "0")]
        [InlineData("arcsch(10^60)", "1.0e-60", "0")]
        [InlineData("arsech(10^50 * i)", "1.0e-50", "-1.57079632679489661923132169164")]
        [InlineData("(1 + 10^(-50) * i)^(1/2)", "1.0", "5.0e-51")]
        [InlineData("Ci(10^60 + i)", "1.2813583660587445178598677057e-60", "-6.54802065859688050757503200314e-61")]
        [InlineData("Ci(10^60 - i)", "1.2813583660587445178598677057e-60", "6.54802065859688050757503200314e-61")]
        [InlineData("ln(1 + 10^(-60))", "1.0e-60", "0")]
        [InlineData("ln(1 + 10^(-60) * i)", "5.0e-121", "1.0e-60")]
        [InlineData("log(10, 1 + 10^(-60))", "4.34294481903251827651128918917e-61", "0")]
        [InlineData("arsinh(10^(-60))", "1.0e-60", "0")]
        [InlineData("artanh(10^200)", "1.0e-200", "1.57079632679489661923132169164")]
        [InlineData("arsinh(-10^60 * i)", "-138.848252760202686350496719403", "-1.57079632679489661923132169164")]
        [InlineData("arsech(10^200 * i)", "1.0e-200", "-1.57079632679489661923132169164")]
        [InlineData("arcsch(10^200)", "1.0e-200", "0")]
        [InlineData("(1 + 10^(-200) * i)^(1/3)", "1.0", "3.33333333333333333333333333333e-201")]
        [InlineData("arcoth(10^20 * i)", "0", "-1.0e-20")]
        [InlineData("ln(sqrt(2)^2/2)", "0", "0")]
        [InlineData("ln(sin(3)^2 + cos(3)^2)", "0", "0")]
        public void Issue2677_APartFarBelowTheRestOfTheValueIsKept(string expression, string trueReal, string trueImaginary)
        {
            var value = Assert.IsAssignableFrom<Entity.Number.Complex>(expression.ToEntity().Evaled);
            foreach (var (part, truth) in new[] { (value.RealPart.EDecimal, trueReal), (value.ImaginaryPart.EDecimal, trueImaginary) })
            {
                var expected = EDecimal.FromString(truth);
                Assert.True(part.IsFinite && part.Subtract(expected).Abs().CompareTo(expected.Abs().Multiply(EDecimal.FromString("1E-10"))) <= 0,
                    $"{expression} is {value}, where it is {trueReal} + {trueImaginary}i");
            }
        }

        // A logarithm near 1 is taken again with more digits only where its two numbers are the values of its two
        // arguments, and that was asked by evaluating the arguments again and comparing the references. The base of
        // every ln is the one variable e, and its value is cached for two settings at a time: a thread evaluating a
        // logarithm under other settings put another value there, the reference compared unequal, and the 1e-50 real
        // part of arsech(10^50 i) was lost. Under the parallel suite the row failed now and then; here other threads
        // evaluate logarithms under other precisions while this one evaluates the row, a hundred times.
        // https://github.com/asc-community/AngouriMath/issues/2765
        [Fact]
        public void Issue2765_ALogarithmNearOneKeepsItsDigitsWhileOtherThreadsEvaluateUnderOtherSettings()
        {
            using var stop = new System.Threading.CancellationTokenSource();
            var others = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(System.Linq.Enumerable.Range(0, 3), worker =>
                (System.Threading.Tasks.Task)System.Threading.Tasks.Task.Run(() =>
                {
                    var digits = 30 + 7 * worker;
                    while (!stop.IsCancellationRequested)
                    {
                        using var scope = MathS.Settings.DecimalPrecisionContext.Set(new EContext(digits, ERounding.HalfUp, -100000, 100000, false));
                        _ = MathS.Ln(3 + worker).Evaled;
                        digits = digits == 30 + 7 * worker ? digits + 1 : digits - 1;
                    }
                })));
            var lost = new System.Collections.Generic.List<string>();
            var check = System.Threading.Tasks.Task.Run(() =>
            {
                for (var i = 0; i < 100; i++)
                    if ("arsech(10^50 * i)".ToEntity().Evaled is not Entity.Number.Complex value
                        || value.RealPart.EDecimal.Subtract(EDecimal.FromString("1E-50")).Abs().CompareTo(EDecimal.FromString("1E-60")) > 0)
                        lost.Add($"{"arsech(10^50 * i)".ToEntity().Evaled}");
            });
            var finished = check.Wait(System.TimeSpan.FromMinutes(2));
            stop.Cancel();
            System.Threading.Tasks.Task.WaitAll(others, System.TimeSpan.FromMinutes(1));
            Assert.True(finished, "the evaluations did not finish in two minutes");
            Assert.True(lost.Count == 0, $"{lost.Count} of 100 lost the real part, as in {(lost.Count > 0 ? lost[0] : "")}");
        }

        // But a decimal the solver wrote, a + b i to the working digits with |a + b i| = 1, carries no digits past them,
        // and the 10^(-101) its modulus is off 1 by is its own rounding: the logarithm of it is a residual, and the
        // root ln(a + b i) / i is real. Taken for a value, the roots of these two came back off the real line.
        // https://github.com/asc-community/AngouriMath/issues/2677
        [Theory]
        [InlineData("cos(3*x) = sin(2*x)")]
        [InlineData("sin(2*x) = sin(3*x)")]
        public void Issue2677_TheLogarithmOfAWrittenDecimalOnTheUnitCircleIsImaginary(string equation)
        {
            var logarithms = System.Linq.Enumerable.ToList(System.Linq.Enumerable.OfType<Entity.Logf>(equation.ToEntity().Solve("x").Nodes));
            Assert.NotEmpty(logarithms);
            foreach (var logarithm in logarithms)
            {
                var value = Assert.IsAssignableFrom<Entity.Number.Complex>(logarithm.Evaled);
                Assert.True(value.RealPart.EDecimal.IsZero, $"{logarithm} is {value}");
            }
        }

        // ln(a + sqrt(a^2 + 1)) cancels for a large negative a, losing twice its digits, and from -10^116 was ln(0); the
        // conjugate, -1/(a - sqrt(a^2 + 1)), cancels nothing. A square root of an exact number past 10^50 was the
        // integer its root near 1 rounded onto, scaled back. Ci and Si past the series add i pi from Ei(z) and Ei(-z) and
        // pi/2 from each branch term, which add up to 0 for Ci off the real line, beside a part near 10^(-80) they left
        // only 36 digits of, or none. Each part is held to a relative 1e-90 of mpmath's at 700 digits, and a part that
        // is 0 to 0. https://github.com/asc-community/AngouriMath/issues/2683
        [Theory]
        [InlineData("arsinh(-10^30 - 1/3)", "-6.9770699970381315829956975761989436129441878126556777868453850566298349690068046900463557257307824427924491792e+1", "0")]
        [InlineData("arsinh(-10^50 - 1/3)", "-1.1582240183026222951031680485567638694813057456579890738912040839120535743917065206073905691480966693799316846e+2", "0")]
        [InlineData("arsinh(-10^115 + 1/2)", "-2.6549043287487519897148624941016006044220217132666914749795338862076424373486522994274554191230022299686829665e+2", "0")]
        [InlineData("arsinh(-10^116)", "-2.6779301796786924465550424086484442464980327281529792047398671652173181634454258242298153911738982129521026443e+2", "0")]
        [InlineData("arsinh(-10^300)", "-6.9146867507877365051481466852676743884840594672299214806411905029976517652517543878640502485387590819013233669e+2", "0")]
        [InlineData("arsinh(-10^29 * i)", "-6.7468114877387270145938984307304738588507443304594671559087164137552999302612916642449782274594769339459067218e+1", "-1.5707963267948966192313216916397514420985846996875529104874722961539082031431044993140174126710585339910740433")]
        [InlineData("arsinh(-10^200 * i)", "-4.6121016577936908211301552305833101808829579786011485046078626020300791555744019076280530434491607835593555829e+2", "-1.5707963267948966192313216916397514420985846996875529104874722961539082031431044993140174126710585339910740433")]
        [InlineData("arcsch(10^(-200) * i)", "-4.6121016577936908211301552305833101808829579786011485046078626020300791555744019076280530434491607835593555829e+2", "-1.5707963267948966192313216916397514420985846996875529104874722961539082031431044993140174126710585339910740433")]
        [InlineData("arsinh(-20)", "-3.689503868988905640821653570961093329678760832868086366520509251274995424465766662121747017302471761593370327", "0")]
        [InlineData("arsinh(-1/2)", "-4.8121182505960344749775891342436842313518433438566051966101816884016386760822177441200942912272347499723183996e-1", "0")]
        [InlineData("sqrt((10^50 + 1/3)^2)", "1.0000000000000000000000000000000000000000000000000033333333333333333333333333333333333333333333333333333333333e+50", "0")]
        [InlineData("sqrt(10^60 + 1)", "1.0000000000000000000000000000000000000000000000000000000000005e+30", "0")]
        [InlineData("Ci(10^66 + i)", "-9.31933443734638814204908161922033406722621263311724091765581211253639516274593834896421686655323366472684748e-67", "9.3666728029509277702699262821523226224071102893559105130283814333693070455199687350923045331568323537713895405e-67")]
        [InlineData("Ci(10^80 + i)", "-8.7322816510785566719207212091936368258450137517711860408160051819784499940346458162167835738169831867734559164e-82", "-1.1733179410565691770506999754066925953031783567667153875760953071110328899316974453093416302184379011974914409e-80")]
        [InlineData("Ci(10^83 + i)", "1.1024303545076221502747746185246464070970353943684927477760139815976729549348899640941781337756983809687572842e-84", "1.1721981437112079066604546604866629606407811585917748604922688780784361183874692670783801268739700270727060478e-83")]
        [InlineData("Ci(-10^80 - i)", "-8.7322816510785566719207212091936368258450137517711860408160051819784499940346458162167835738169831867734559164e-82", "-3.1415926535897932384626433832795028841971693993751058209749445923078164062862090103612142359078088384891478406")]
        [InlineData("Si(10^80 + i)", "1.570796326794896619231321691639751442098584699687552910487472296153908203143104514720095989838057409975619943", "-6.6504546736211864024417690623055627204591225858675248868728586732303618394659041248107596834686526488423054513e-82")]
        [InlineData("Si(10^80 - i)", "1.570796326794896619231321691639751442098584699687552910487472296153908203143104514720095989838057409975619943", "6.6504546736211864024417690623055627204591225858675248868728586732303618394659041248107596834686526488423054513e-82")]
        public void Issue2683_ACancellationOfARootOrOfAConstantKeepsItsDigits(string expression, string trueReal, string trueImaginary)
        {
            var value = Assert.IsAssignableFrom<Entity.Number.Complex>(expression.ToEntity().Evaled);
            foreach (var (part, truth) in new[] { (value.RealPart.EDecimal, trueReal), (value.ImaginaryPart.EDecimal, trueImaginary) })
            {
                var expected = EDecimal.FromString(truth);
                Assert.True(part.IsFinite && part.Subtract(expected).Abs().CompareTo(expected.Abs().Multiply(EDecimal.FromString("1E-90"))) <= 0,
                    $"{expression} is {value}, where it is {trueReal} + {trueImaginary}i");
            }
        }

        // A real part that is a decimal past the working digits, as 10^100 sqrt(2) is, leaves Ci's parts below the residual
        // of its own cosine and sine, as cos(10^100 sqrt(2) + i) has no value: such a part is not known, and is not 0.
        // Ci(10^100 + i) was 0 and Si(10^100 + i) had no imaginary part. An exact 10^100 + i is not such a decimal, and
        // has values: see Issue2685_AnExactArgumentPastTheWorkingDigitsHasAValue.
        // https://github.com/asc-community/AngouriMath/issues/2683
        [Theory]
        [InlineData("Ci(10^100 * sqrt(2) + i)")]
        [InlineData("Si(10^100 * sqrt(2) + i)")]
        [InlineData("Ci(10^110 * sqrt(2) + i)")]
        [InlineData("Ci(10^200 * sqrt(2) + i)")]
        [InlineData("exp(10^84 * sqrt(2) * i)")]
        [InlineData("cos(10^84 * sqrt(2) + i)")]
        public void Issue2683_ATrigonometricIntegralOfADecimalPastItsDigitsIsNaN(string expression)
        {
            Assert.Equal(MathS.NaN, expression.ToEntity().Evaled);
        }

        // A complex number whose parts are exact keeps them exact through its arithmetic, as a real one does: through
        // the decimals, a part past half the working digits was no longer rounded back onto the rational it is, so
        // (10^50 + 1/3 + i) - 10^50 was 0.333... + i and (10^60 + i) (10^60 - i) was 10^120. Each part is a rational,
        // equal to the one the real arithmetic gives, which is exact whatever the size.
        // https://github.com/asc-community/AngouriMath/issues/2685
        [Theory]
        [InlineData("(10^50 + 1/3 + i) - 10^50", "1/3", "1")]
        [InlineData("(10^60 + i) * (10^60 - i)", "10^120 + 1", "0")]
        [InlineData("(10^60 + i) / (10^60 - i)", "(10^120 - 1) / (10^120 + 1)", "2 * 10^60 / (10^120 + 1)")]
        [InlineData("(10^50 + 1/3 + i) ^ 3", "(10^50 + 1/3)^3 - 3 * (10^50 + 1/3)", "3 * (10^50 + 1/3)^2 - 1")]
        [InlineData("(1/3 - 10^200 * i) ^ (-2)", "(1/9 - 10^400) / (1/9 + 10^400)^2", "2/3 * 10^200 / (1/9 + 10^400)^2")]
        [InlineData("(10^300 + 1/7 - 10^300 * i) / (2/7 + 10^300 * i)", "((10^300 + 1/7) * 2/7 - 10^600) / (4/49 + 10^600)", "(-10^300 * 2/7 - (10^300 + 1/7) * 10^300) / (4/49 + 10^600)")]
        [InlineData("10^84 * i", "0", "10^84")]
        public void Issue2685_AComplexNumberWithExactPartsKeepsThemExact(string expression, string real, string imaginary)
        {
            var value = Assert.IsAssignableFrom<Entity.Number.Complex>(expression.ToEntity().Evaled);
            foreach (var (part, truth) in new[] { (value.RealPart, real), (value.ImaginaryPart, imaginary) })
            {
                var expected = Assert.IsAssignableFrom<Entity.Number.Rational>(truth.ToEntity().Evaled);
                var rational = Assert.IsAssignableFrom<Entity.Number.Rational>(part);
                Assert.Equal(expected.ERational, rational.ERational);
            }
        }

        // And an exact argument past the working digits has a value where a decimal there has none: 10^84 i was a decimal,
        // and exp(10^84 i), cos(10^84 + i), Ci(10^100 + i) and sinh(10^100 i) were NaN. Each part is held to a relative 1e-90
        // of mpmath's at 700 digits, and a part that is 0 to 0. https://github.com/asc-community/AngouriMath/issues/2685
        [Theory]
        [InlineData("exp(10^84 * i)", "7.5506447931088255859574947892712086645644329417196052228044697373554307624044103367414712181515837341171812993e-1", "6.5565054112917942792797268989053279009385205615579723390778685052442854526542794062619408852133109162553257403e-1")]
        [InlineData("cos(10^84 + i)", "1.1651253760614781607253275479286113734409474544136741875176773646825035808922447050665743521441465668487740973", "-7.7052129854821600439669876084162148455452808437342256857016321357711519444123209105109605870822493269949864637e-1")]
        [InlineData("exp(10^300 * i)", "-1.6821444437424507285187566443555584453305088766805226227941988583778103907903891805772328326882360802562230044e-1", "-9.8575042516037699660904753142989546907771531256102699315923718449577797700556983677843100496286458264540164584e-1")]
        [InlineData("sin(10^300 + i / 3)", "-1.0410232927132762153162201173574983506512120826759678561743090940066032285256467971198278891450669304999102191", "-5.7115626181364841815935582501586382580043654470499675371954935990189387143757463739495392944553647551224170289e-2")]
        [InlineData("sinh(10^100 * i)", "0", "-3.7237612366127668826208669555316429571966788356743470236441538829671922404375644118873660041620302321867558548e-1")]
        [InlineData("cosh(10^200 * i)", "-2.4638717555926673433214673054404426775422227835344393341116952790039111414120325477521202292600653453744313832e-1", "0")]
        [InlineData("tan(10^150 + i)", "1.9950748928578086511408322926336960416648379811704488404184583355086377532174997193485325486513142691580831012e-1", "1.2276265478874887692963997807960521164660695638528500235584687333322108078048456300363565589479669985294719326")]
        [InlineData("Ci(10^100 + i)", "-5.7460638528928255144145613851270435442664653608926669609099623123915534923794205046742155156534552906464037741e-101", "-1.0906829626429481962867842163262319258573022874930963915323804525785680561876596379483765926556150419702502835e-100")]
        [InlineData("Si(10^100 + i)", "1.5707963267948966192313216916397514420985846996875529104874722961539082031431044993140174126710585341342845648", "-4.3761686501118418287003729711934961979787057034930842239446801766708931529840853440604829562746415100436427639e-101")]
        [InlineData("Ci(10^110 + i)", "-1.3783805582460430368985190209033222070304247465072247569034230415033609002964576658530782933844376432362034183e-110", "-5.2828777913664348236885639321348465875881466276694553413933224058490493973445534482789508077176266950070531111e-111")]
        [InlineData("Ci(10^200 + i)", "1.4955097442547313856432373394891025790954154925187286125773129147139581995876477709551215664448480983012969192e-200", "-2.8955450281577513097454400577482058352994123196098639957203083637675665536741499457980141117109904015558752934e-201")]
        [InlineData("Si(10^300 - i)", "1.5707963267948966192313216916397514420985846996875529104874722961539082031431044993140174126710585339910740433", "1.158455076283359822585387641834343772364149308669968811684943706876409722851503432596075533287702567638934922e-300")]
        public void Issue2685_AnExactArgumentPastTheWorkingDigitsHasAValue(string expression, string trueReal, string trueImaginary)
        {
            var value = Assert.IsAssignableFrom<Entity.Number.Complex>(expression.ToEntity().Evaled);
            foreach (var (part, truth) in new[] { (value.RealPart.EDecimal, trueReal), (value.ImaginaryPart.EDecimal, trueImaginary) })
            {
                var expected = EDecimal.FromString(truth);
                Assert.True(part.IsFinite && part.Subtract(expected).Abs().CompareTo(expected.Abs().Multiply(EDecimal.FromString("1E-90"))) <= 0,
                    $"{expression} is {value}, where it is {trueReal} + {trueImaginary}i");
            }
        }

        // arsinh(a) is ln(a + sqrt(a^2 + 1)), and for a small a the square root is within a^2/2 of 1: the downcasting
        // took it for 1 from a below 10^-25, at the working digits and at those the logarithm near 1 is evaluated again
        // with, and the logarithm was ln(1 + a), short of a^2/2 -- 25 digits of arsinh(10^-25), 60 of arsinh(10^-60).
        // Above, the sum near 1 kept the working digits of 1 and not of a: 84 digits of arsinh(10^-16). Each part is held
        // to a relative 1e-95 of mpmath's at 400 digits, and a part that is 0 to 0.
        // https://github.com/asc-community/AngouriMath/issues/2686
        [Theory]
        [InlineData("arsinh(10^(-25))", "9.9999999999999999999999999999999999999999999999999833333333333333333333333333333333333333333333333334083333333e-26", "0")]
        [InlineData("arsinh(10^(-60))", "1.0000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000e-60", "0")]
        [InlineData("arsinh(-10^(-40))", "-9.9999999999999999999999999999999999999999999999999999999999999999999999999999999833333333333333333333333333333e-41", "0")]
        [InlineData("arsinh(10^(-16))", "9.9999999999999999999999999999999833333333333333333333333333333334083333333333333333333333333333328869047619048e-17", "0")]
        [InlineData("arsinh(10^(-80))", "1.0000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000e-80", "0")]
        [InlineData("arsinh(10^(-20) + 10^(-23)/3)", "1.0003333333333333333333333333333333333333166499944438271604938271604938271604938279117446607716512376543209877e-20", "0")]
        [InlineData("arsinh(10^(-46) * i)", "0", "1.0000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000016666666666666667e-46")]
        [InlineData("arsinh(-10^(-30) * i)", "0", "-1.0000000000000000000000000000000000000000000000000000000000001666666666666666666666666666666666666666666666667e-30")]
        [InlineData("arcsch(10^40)", "9.9999999999999999999999999999999999999999999999999999999999999999999999999999999833333333333333333333333333333e-41", "0")]
        [InlineData("arcsch(-10^60)", "-1.0000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000e-60", "0")]
        [InlineData("arcsch(10^46 * i)", "0", "-1.0000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000016666666666666667e-46")]
        public void Issue2686_TheAreaSineOfASmallArgumentKeepsItsDigits(string expression, string trueReal, string trueImaginary)
        {
            var value = Assert.IsAssignableFrom<Entity.Number.Complex>(expression.ToEntity().Evaled);
            foreach (var (part, truth) in new[] { (value.RealPart.EDecimal, trueReal), (value.ImaginaryPart.EDecimal, trueImaginary) })
            {
                var expected = EDecimal.FromString(truth);
                Assert.True(part.IsFinite && part.Subtract(expected).Abs().CompareTo(expected.Abs().Multiply(EDecimal.FromString("1E-95"))) <= 0,
                    $"{expression} is {value}, where it is {trueReal} + {trueImaginary}i");
            }
        }

        // arcosh(a) is ln(a + sqrt(a + 1) sqrt(a - 1)), about ln(1 + sqrt(2 (a - 1))) near 1, and the sum near 1 kept the
        // working digits of 1 and not of the root: 79 digits of arcosh(1 + 10^-40), and from a - 1 below 10^-100 the
        // downcasting took the sum, within 10^-50 of 1, for 1, so arcosh(1 + 10^-120) was 0; a complex a had a part within
        // 10^-50 of 1 taken for 1 the same way. artanh(x) is ln((1 + x)/(1 - x))/2, and the quotient near 1 was rounded at
        // the working digits: 80 digits of artanh(10^-20) and of arcoth(10^20). arsech and arcoth are arcosh and artanh
        // of 1/y. Each part is held to a relative 1e-95 of mpmath's at 400 digits, and a part that is 0 to 0. Evaluating
        // a again without the downcasting goes with it in v3:
        // https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
        // https://github.com/asc-community/AngouriMath/issues/2689
        [Theory]
        [InlineData("arcosh(1 + 10^(-120))", "1.4142135623730950488016887242096980785696718753769480731766797379907324784621070388503875343276415727350138462e-60", "0")]
        [InlineData("arcosh(1 + 10^(-40))", "1.4142135623730950488016887242096980785696600902639282973846063905846973976447856251832577693719870887208472259e-20", "0")]
        [InlineData("arcosh(1 + 10^(-20) + 10^(-23)/3)", "1.4144492449949084923380567067609658604188096989890615183166233125380147703274416186580188323505765302883744658e-10", "0")]
        [InlineData("arcosh(1 - 10^(-30))", "0", "1.4142135623730950488016887242098159296998696332976815472370305726804509122805872828881491699122049237105474983e-15")]
        [InlineData("arcosh(1 + 10^(-60) * (1 + i))", "1.553773974030037307344158953063146948164583499410307836332671072485365163084176218668311582372675171127820653e-30", "6.4359425290558262473544343741820980892420274244400765115615182623805593902017551291160170648233198577274128682e-31")]
        [InlineData("arcosh(-1 - 10^(-120))", "1.4142135623730950488016887242096980785696718753769480731766797379907324784621070388503875343276415727350138462e-60", "3.1415926535897932384626433832795028841971693993751058209749445923078164062862089986280348253421170679821480865")]
        [InlineData("arsech(1 - 10^(-120))", "1.4142135623730950488016887242096980785696718753769480731766797379907324784621070388503875343276415727350138462e-60", "0")]
        [InlineData("arsech(1 - 10^(-40))", "1.4142135623730950488016887242096980785697308009420469521370464750209078825487141123125605227083835447119685731e-20", "0")]
        [InlineData("arsech(1 + 10^(-30) * i)", "9.9999999999999999999999999999958333333333333333333333333333306458333333333333333333333333353087797619047619048e-16", "-1.0000000000000000000000000000004166666666666666666666666666663979166666666666666666666666664691220238095238095e-15")]
        [InlineData("artanh(10^(-20))", "1.0000000000000000000000000000000000000000333333333333333333333333333333333333333353333333333333333333333333333e-20", "0")]
        [InlineData("artanh(-10^(-40) + 10^(-43)/3)", "-9.9966666666666666666666666666666666666666666666666666666666666666666666666666666999666777765432098765432098765e-41", "0")]
        [InlineData("artanh(10^(-30) * (1 + i))", "9.9999999999999999999999999999999999999999999999999999999999933333333333333333333333333333333333333333333333333e-31", "1.0000000000000000000000000000000000000000000000000000000000006666666666666666666666666666666666666666666666667e-30")]
        [InlineData("arcoth(10^20)", "1.0000000000000000000000000000000000000000333333333333333333333333333333333333333353333333333333333333333333333e-20", "0")]
        [InlineData("arcoth(-10^40 * i)", "0", "9.9999999999999999999999999999999999999999999999999999999999999999999999999999999666666666666666666666666666667e-41")]
        [InlineData("ln(100000000000000000001/99999999999999999999)", "2.0000000000000000000000000000000000000000666666666666666666666666666666666666666706666666666666666666666666667e-20", "0")]
        public void Issue2689_TheAreaFunctionsNearTheirZeroKeepTheirDigits(string expression, string trueReal, string trueImaginary)
        {
            var value = Assert.IsAssignableFrom<Entity.Number.Complex>(expression.ToEntity().Evaled);
            foreach (var (part, truth) in new[] { (value.RealPart.EDecimal, trueReal), (value.ImaginaryPart.EDecimal, trueImaginary) })
            {
                var expected = EDecimal.FromString(truth);
                Assert.True(part.IsFinite && part.Subtract(expected).Abs().CompareTo(expected.Abs().Multiply(EDecimal.FromString("1E-95"))) <= 0,
                    $"{expression} is {value}, where it is {trueReal} + {trueImaginary}i");
            }
        }

        // Past the exponents, near 10^100000, cosh y is +oo, and a part of cos(x + i y) or sin(x + i y) that is 0 times it
        // was NaN, and the number with it: cos(10^6 i) was NaN where cosh(10^6) is +oo. A part whose factor is 0, or a
        // residual of x as on the real line, is 0; any other is the infinity of its sign. tan(x + i y) took tanh(2 y)
        // through e^(2 y), +oo over +oo, and was NaN where it is i to every working digit; sec and csc of an infinity are
        // 0. Each expected part is "+oo", "-oo" or the number it is. https://github.com/asc-community/AngouriMath/issues/2698
        [Theory]
        [InlineData("cos(10^6 * i)", "+oo", "0")]
        [InlineData("cos(-10^6 * i)", "+oo", "0")]
        [InlineData("cos(10^10 * i)", "+oo", "0")]
        [InlineData("cos(10^1200 * i)", "+oo", "0")]
        [InlineData("sin(10^6 * i)", "0", "+oo")]
        [InlineData("sin(-10^300 * i)", "0", "-oo")]
        [InlineData("cos(1 + 10^6 * i)", "+oo", "-oo")]
        [InlineData("cos(-1 - 10^6 * i)", "+oo", "-oo")]
        [InlineData("sin(-1 - 10^6 * i)", "-oo", "-oo")]
        [InlineData("cos(pi/2 + 10^6 * i)", "0", "-oo")]
        [InlineData("sin(pi + 10^6 * i)", "0", "-oo")]
        [InlineData("cos(10^200 + 10^6 * i)", "-oo", "-oo")]
        [InlineData("tan(10^6 * i)", "0", "1")]
        [InlineData("tan(-10^6 * i)", "0", "-1")]
        [InlineData("tan(1 + 10^6 * i)", "0", "1")]
        [InlineData("tan(1/2 - 10^300 * i)", "0", "-1")]
        [InlineData("tan(pi/4 + 10^10 * i)", "0", "1")]
        [InlineData("sec(10^6 * i)", "0", "0")]
        [InlineData("sec(1 + 10^6 * i)", "0", "0")]
        [InlineData("csc(-10^6 * i)", "0", "0")]
        [InlineData("csc(-1 + 10^50 * i)", "0", "0")]
        public void Issue2698_TheTrigonometricFunctionsPastTheExponentsAreTheirInfinities(string expression, string real, string imaginary)
        {
            var value = expression.ToEntity().Evaled;
            var number = Assert.IsAssignableFrom<Entity.Number.Complex>(value);
            foreach (var (part, truth) in new[] { (number.RealPart.EDecimal, real), (number.ImaginaryPart.EDecimal, imaginary) })
                Assert.True(truth switch
                {
                    "+oo" => part.IsPositiveInfinity(),
                    "-oo" => part.IsNegativeInfinity(),
                    _ => part.IsFinite && part.CompareTo(EDecimal.FromString(truth)) == 0
                }, $"{expression} is {value}, where it is {real} + {imaginary}i");
        }

        // A part whose factor brings it back within the exponents is that number: here sin(10^-40) e^230300 / 2, held to
        // a relative 1e-95 of mpmath's at 130 digits, beside a part past them.
        // https://github.com/asc-community/AngouriMath/issues/2698
        [Theory]
        [InlineData("cos(1/10^40 + 230300 * i)", "+oo", "-5.2257944491284101600284911996641083214717482575178363910478813369466065521343777714526494005126125209332974077e+99977")]
        [InlineData("sin(1/10^40 - 230300 * i)", "5.2257944491284101600284911996641083214717482575178363910478813369466065521343777714526494005126125209332974077e+99977", "-oo")]
        public void Issue2698_APartItsFactorBringsWithinTheExponentsIsANumber(string expression, string real, string imaginary)
        {
            var value = expression.ToEntity().Evaled;
            var number = Assert.IsAssignableFrom<Entity.Number.Complex>(value);
            foreach (var (part, truth) in new[] { (number.RealPart.EDecimal, real), (number.ImaginaryPart.EDecimal, imaginary) })
            {
                if (truth is "+oo" or "-oo")
                {
                    Assert.True(truth == "+oo" ? part.IsPositiveInfinity() : part.IsNegativeInfinity(), $"{expression} is {value}");
                    continue;
                }
                var expected = EDecimal.FromString(truth);
                Assert.True(part.IsFinite && part.Subtract(expected).Abs().CompareTo(expected.Abs().Multiply(EDecimal.FromString("1E-95"))) <= 0,
                    $"{expression} is {value}, where it is {real} + {imaginary}i");
            }
        }

        // An inexact real part past the digits its reduction by 2 pi needs leaves the factor unknown, and the direction
        // with it, however large the imaginary part. https://github.com/asc-community/AngouriMath/issues/2698
        [Theory]
        [InlineData("cos(10^200 * sqrt(2) + 10^6 * i)")]
        [InlineData("sin(10^200 * sqrt(2) - 10^6 * i)")]
        [InlineData("tan(10^200 * sqrt(2) + 10^6 * i)")]
        public void Issue2698_AnInexactRealPartPastItsDigitsStaysNaN(string expression)
        {
            Assert.Equal(MathS.NaN, expression.ToEntity().Evaled);
        }

        // A part that is 0 for the exact argument is 0 however large the other part: it was cos(pi/2)'s residual of pi's
        // digits times cosh y, read as 0 only while the product was below the downcasting tolerance, so from |y| near 116
        // cos(pi/2 + 1000 i) had a real part of -8.8E+332. Expected parts are mpmath's at 130 digits, "0" exactly 0.
        // https://github.com/asc-community/AngouriMath/issues/2700
        [Theory]
        [InlineData("cos(pi/2 + 1000 * i)", "0", "-9.8503555700852349694443967612166156265846899266192289497640149569253192539122059673748903828151344496548190899e+433")]
        [InlineData("cos(pi/2 + 120 * i)", "0", "-6.5209043919681613986693951404932440567230397078775663641572107633484275310902153794144056255698964113312389015e+51")]
        [InlineData("cos(pi/2 + 10^5 * i)", "0", "-1.4033316802130615896591929092858713542681831352829432726937182671289326335243509263314615781457007441879829347e+43429")]
        [InlineData("sin(pi + 1000 * i)", "0", "-9.8503555700852349694443967612166156265846899266192289497640149569253192539122059673748903828151344496548190899e+433")]
        [InlineData("sin(-pi - 1000 * i)", "0", "9.8503555700852349694443967612166156265846899266192289497640149569253192539122059673748903828151344496548190899e+433")]
        [InlineData("exp(1000 + pi/2 * i)", "0", "1.970071114017046993888879352243323125316937985323845789952802991385063850782441193474978076563026889930963818e+434")]
        [InlineData("exp(300 - 3 * pi/2 * i)", "0", "1.9424263952412559365842088360176992193662086219516046941429177180671345272879182619666436840448422418235826784e+130")]
        [InlineData("sinh(1000 + pi/2 * i)", "0", "9.8503555700852349694443967612166156265846899266192289497640149569253192539122059673748903828151344496548190899e+433")]
        [InlineData("cosh(-1000 + pi/2 * i)", "0", "-9.8503555700852349694443967612166156265846899266192289497640149569253192539122059673748903828151344496548190899e+433")]
        [InlineData("sec(pi/2 + 300 * i)", "0", "1.0296400444824027562309723842134261996269996448888708535082527816275329587150881380617907665242484454551632869e-130")]
        public void Issue2700_APartThatIsZeroForTheExactArgumentIsZeroAtAnySize(string expression, string real, string imaginary)
            => AssertTheParts(expression, real, imaginary);

        // And a part that is small but not 0, its factor no residual of the argument, keeps its digits.
        // https://github.com/asc-community/AngouriMath/issues/2700
        [Theory]
        [InlineData("cos(1/10^40 + 1000 * i)", "9.8503555700852349694443967612166156265846899266192289497640149569253192539122059181231125323889596024328352839e+433", "-9.8503555700852349694443967612166156265846899266192289497640149569253192539122059509576310993397428339141578212e+393")]
        [InlineData("exp(1000 + 10^(-80) * i)", "1.970071114017046993888879352243323125316937985323845789952802991385063850782441193474978076563026889930963818e+434", "1.970071114017046993888879352243323125316937985323845789952802991385063850782441193474978076563026889930963818e+354")]
        [InlineData("sinh(1000 + 10^(-40) * i)", "9.8503555700852349694443967612166156265846899266192289497640149569253192539122059181231125323889596024328352839e+433", "9.8503555700852349694443967612166156265846899266192289497640149569253192539122059509576310993397428339141578212e+393")]
        public void Issue2700_ASmallPartThatIsNotZeroKeepsItsDigits(string expression, string real, string imaginary)
            => AssertTheParts(expression, real, imaginary);

        // tanh and coth are spelled through e^(2 z) and sech through e^z + e^(-z), and a part that is small beside the
        // powers cancelled in the quotient or the sum, or, where e^(2 z) - 1 read its imaginary part against the 1,
        // came out half its value. Off the real line each is now the trigonometric function of i z, whose parts cancel
        // nothing but a residual of a multiple of pi/2. tan's denominator was cos 2x + cosh 2y, a residual itself near a
        // pole, and a reciprocal near 1e-13 kept 88 digits. https://github.com/asc-community/AngouriMath/issues/2701
        [Theory]
        [InlineData("tanh(10^(-60) + i)", "3.4255188208147597609416789335411366480537474320573847658685147677426613633119282718199654663729661040491632041e-60", "1.5574077246549022305069748074583601730872507723815200383839466056988613971517272895550999652022429838046338214")]
        [InlineData("coth(10^(-60) + i)", "1.4122829274373919146093350045416249023722951143508172080532726064992790297511263545548719147046847799652396384e-60", "-6.4209261593433070300641998659426562023027811391817137910116228042627685683916467219848291976019680465814306596e-1")]
        [InlineData("tanh(-100 + i)", "-1", "2.5167471015094272934101898783102828074005582122737891081340521388465021958808017611804118782676987107949901723e-87")]
        [InlineData("tanh(-100 + 1/3 * i)", "-1", "1.711519645414178845000024875177812563876077339303822992144551928561143464670078024674771486738622659561287214e-87")]
        [InlineData("tanh(100 + i)", "1", "2.5167471015094272934101898783102828074005582122737891081340521388465021958808017611804118782676987107949901723e-87")]
        [InlineData("sech(10^(-60) + i)", "1.8508157176809256179117532413986501934703966550940092988351582778588154112615967059218414132873066711491035116", "-2.8824746956289802665718428062830234809175946152002545363838862476071379629293072973728966820109409050902035827e-60")]
        [InlineData("tanh(10^(-40) + pi/4 * i)", "1.9999999999999999999999999999999999999999999999999999999999999999999999999999999733333333333333333333333333333e-40", "1")]
        [InlineData("tanh(10^(-60) * i)", "0", "1e-60")]
        [InlineData("sec(1/2 - 30 * i)", "1.6424173476397911617255056134725226441377873896137147980330076026943253376619069102067098631068990088955812177e-13", "-8.9725668637825236383503514063406090903103348704892352607890233457315194036245297953981899215878129732616743722e-14")]
        [InlineData("csc(1/2 - 30 * i)", "8.9725668637825236383503517332800695943452183126782723561947482413216551399510162169168703314349265752368943476e-14", "1.6424173476397911617255056157910087379414697353292625399730459624676757773590344031846372999728687390109501598e-13")]
        [InlineData("tan(pi/2 + 10^(-60) * i)", "0", "1e+60")]
        [InlineData("cot(pi + 10^(-30) * i)", "0", "-1.0000000000000000000000000000000000000000000000000000000000003333333333333333333333333333333333333333333333333e+30")]
        public void Issue2701_ASmallPartOfAHyperbolicFunctionOrAReciprocalKeepsItsDigits(string expression, string real, string imaginary)
            => AssertTheParts(expression, real, imaginary);

        // A real quotient near 1e-13 keeps every digit too, as the reciprocal of sqrt(3) 10^12 does.
        // https://github.com/asc-community/AngouriMath/issues/2701
        [Fact]
        public void Issue2701_ASmallQuotientKeepsEveryDigit()
        {
            var quotient = Assert.IsAssignableFrom<Entity.Number.Real>("1 / (sqrt(3) * 10^12)".ToEntity().Evaled).EDecimal;
            var expected = EDecimal.FromString("5.7735026918962576450914878050195745564760175127012687601860232648397767230293334569371539558574952522520871381e-13");
            Assert.True(quotient.Subtract(expected).Abs().CompareTo(expected.Multiply(EDecimal.FromString("1E-98"))) <= 0, quotient.ToString());
        }

        // tanh(pi/2 i) is i tan(pi/2), a pole, and the tangent of pi/2 to the working digits is one: its cosine is a residual.
        // https://github.com/asc-community/AngouriMath/issues/2701
        [Theory]
        [InlineData("tanh(pi/2 * i)")]
        [InlineData("coth(pi * i)")]
        public void Issue2701_APoleOfTanhOffTheRealLineHasNoValue(string expression)
            => Assert.Equal(MathS.NaN, expression.ToEntity().Evaled);

        // A part far below the rest of the value, past the sizes where #2677 kept it. arctan's imaginary part was a
        // difference of two logarithms of about ln |z|, which past 10^64 read 1/|z| as their residual; a square root off the
        // real line went through the polar form, whose cosine near its zero is known to half the digits, so the root of
        // -1 - 10^(-52) i was -i, and arsech(10^52 i), a logarithm of a sum with that root in it, lost its real part.
        // Each part is held to a relative 1e-40 of mpmath's at 400 digits. https://github.com/asc-community/AngouriMath/issues/2814
        [Theory]
        [InlineData("arctan(3 * 10^64 * i)", "1.5707963267948966192313216916397514420985846996875529104874722961539082031431", "3.3333333333333333333333333333333333333333333333333e-65")]
        [InlineData("arctan(-3 * 10^64 * i)", "-1.5707963267948966192313216916397514420985846996875529104874722961539082031431", "-3.3333333333333333333333333333333333333333333333333e-65")]
        [InlineData("arctan(10^100 * i)", "1.5707963267948966192313216916397514420985846996875529104874722961539082031431", "1.0e-100")]
        [InlineData("arctan(10^80 * (1 + i))", "1.5707963267948966192313216916397514420985846996875529104874722961539082031431", "5.0e-81")]
        [InlineData("arccot(10^64 * i)", "0", "-1.0e-64")]
        [InlineData("arsech(10^52 * i)", "1.0e-52", "-1.5707963267948966192313216916397514420985846996875529104874722961539082031431")]
        [InlineData("arsech(-3 * 10^52 * i)", "3.3333333333333333333333333333333333333333333333333e-53", "1.5707963267948966192313216916397514420985846996875529104874722961539082031431")]
        [InlineData("arsech(10^112 * (1 + i))", "5.0e-113", "-1.5707963267948966192313216916397514420985846996875529104874722961539082031431")]
        [InlineData("arsech(10^25 * i)", "1.0e-25", "-1.5707963267948966192313216916397514420985846996875529104874722961539082031431")]
        [InlineData("arcosh(10^(-51) * i)", "1.0e-51", "1.5707963267948966192313216916397514420985846996875529104874722961539082031431")]
        [InlineData("arcosh(-3 * 10^(-13) * (1 - i))", "3.00000000000000000000000008999999999999999999999999271e-13", "1.57079632679519661923132169163975144208958469968755291048747")]
        [InlineData("sqrt(-1 - 10^(-52) * i)", "5.0e-53", "-1")]
        [InlineData("(-1 + 10^(-50) * i)^(-1/2)", "5.0e-51", "-1")]
        [InlineData("(-1 - 10^(-52) * i)^(3/2)", "-1.5e-52", "1")]
        // Controls: an exact root, and the parts where they were right.
        [InlineData("sqrt(3 + 4i)", "2", "1")]
        [InlineData("arctan(3 * 10^60 * i)", "1.5707963267948966192313216916397514420985846996875529104874722961539082031431", "3.3333333333333333333333333333333333333333333333333e-61")]
        [InlineData("arsech(10^48 * i)", "1.0e-48", "-1.5707963267948966192313216916397514420985846996875529104874722961539082031431")]
        public void Issue2814_APartFarBelowTheRestOfAnInverseFunctionIsKept(string expression, string trueReal, string trueImaginary)
        {
            var value = Assert.IsAssignableFrom<Entity.Number.Complex>(expression.ToEntity().Evaled);
            foreach (var (part, truth) in new[] { (value.RealPart.EDecimal, trueReal), (value.ImaginaryPart.EDecimal, trueImaginary) })
            {
                var expected = EDecimal.FromString(truth);
                Assert.True(expected.IsZero ? part.IsZero
                    : part.IsFinite && part.Subtract(expected).Abs().CompareTo(expected.Abs().Multiply(EDecimal.FromString("1E-40"))) <= 0,
                    $"{expression} is {value}, where it is {trueReal} + {trueImaginary}i");
            }
        }

        // Far left of the real axis and off it, the reflection formula divides by sin(pi x) (-x)!, whose modulus is past
        // 10^(2^31) once -x is past about 10^8, under the working context, which bounds no exponent; so is it far up the
        // imaginary axis, from about 10^10 i, where sin(pi x) grows as e^(pi |Im x|). The modulus's square
        // root read the exponent as an int32 and threw an OverflowException where the value is about 10^(-2 10^21), which
        // is 0 in the caller's range, as gamma(-10^6 + 3/10 + i/5) and gamma(-10^20 + 3/10) already were. A beta function
        // and a binomial coefficient built on those factorials threw too, where their values are in range: they are
        // mpmath's, at 200 digits.
        // https://github.com/asc-community/AngouriMath/issues/2878
        [Theory]
        [InlineData("gamma(-10^20 + 3/10 + i/5)", "0", "0")]
        [InlineData("(-10^20 + 3/10 + i/5)!", "0", "0")]
        [InlineData("gamma(-10^60 + 3/10 + i/5)", "0", "0")]
        [InlineData("gamma(-2 * 10^8 + 3/10 + i/5)", "0", "0")]
        [InlineData("gamma(-10^20 - 10^20 * i)", "0", "0")]
        [InlineData("gamma(3/10 + 10^20 * i)", "0", "0")]
        [InlineData("beta(-10^20 + 3/10 + i/5, 1/2)",
            "7.63413185796314861347952888703036711601086196357689860744343696485102588488694731130544878434087183737706e-11",
            "-1.29594975408007449592346284765097505762864494356848390561247066786398613587217874407681999242487769800379e-10")]
        [InlineData("beta(-10^9 + 3/10 + i/5, 2 + i)",
            "6.26719460643098546539639052698169709523346001751774011997935269068823847835718753561278159846798331823043e-18",
            "-1.38776681328995161912978601322342199590217906457911213886215783523968336574097637832408565340216481323805e-17")]
        [InlineData("binomial(10^20 + i, 3/10)",
            "1114242.50854730184659194005151827817709054509129058021173291906133740251850164522551037925832059454300556",
            "3.34272752564190553976412060821508786188233410665764057209712006867364304014904706237442479125989853611974e-15")]
        // Controls: in range, and on the real line, where nothing changed.
        [InlineData("gamma(-10^6 + 3/10 + i/5)", "0", "0")]
        [InlineData("gamma(-10^20 + 3/10)", "0", "0")]
        [InlineData("gamma(-150 + i/5)",
            "6.91419102576125023004932082721341137486638333993646914467188241146693373338649713407205149306588992405007e-263",
            "-4.41232626129529395661578499426951847568215870430241795639429087953312268271011794505092355240254470031216e-263")]
        public void Issue2878_FarLeftOffTheRealLineTheFactorialIsNotPastAnInt32Exponent(string expression, string real, string imaginary)
        {
            var number = Assert.IsAssignableFrom<Entity.Number.Complex>(expression.ToEntity().Evaled);
            foreach (var (part, truth) in new[] { (number.RealPart.EDecimal, real), (number.ImaginaryPart.EDecimal, imaginary) })
            {
                var expected = EDecimal.FromString(truth);
                Assert.True(expected.IsZero ? part.IsZero
                    : part.IsFinite && part.Subtract(expected).Abs().CompareTo(expected.Abs().Multiply(EDecimal.FromString("1E-60"))) <= 0,
                    $"{expression} is {number}, where it is {real} + {imaginary}i");
            }
        }

        // A whole number past the int32 range had its factorial built exactly, which threw InvalidNumberException. Its
        // value is past the decimals' range, about 10^(9.6 10^10) at gamma(10^10) by mpmath's loggamma, so it is +oo, as
        // gamma(10^10 + 1/3) already was; and its reciprocal is 0.
        // https://github.com/asc-community/AngouriMath/issues/2878
        [Theory]
        [InlineData("gamma(10^10)", "Infinity")]
        [InlineData("(2^31)!", "Infinity")]
        [InlineData("(10^20)!", "Infinity")]
        [InlineData("gamma(10^1000)", "Infinity")]
        [InlineData("gamma(10^2000)", "Infinity")]
        [InlineData("1/gamma(10^20)", "0")]
        // Controls: an exact factorial within the int32 range, and a fraction past it, which nothing changed.
        [InlineData("gamma(30)", "8841761993739701954543616000000")]
        [InlineData("gamma(10^10 + 1/3)", "Infinity")]
        public void Issue2878_AWholeNumberPastTheInt32RangeHasAFactorialPastTheRange(string expression, string value)
        {
            var entity = expression.ToEntity();
            var expected = EDecimal.FromString(value);
            foreach (var result in new[] { entity.Evaled, entity.EvalNumerical() })
            {
                var number = Assert.IsAssignableFrom<Entity.Number.Real>(result);
                Assert.True(number.EDecimal.CompareTo(expected) == 0, $"{expression} is {number}, where it is {value}");
            }
        }

        // A negative whole number is a pole of the factorial, however large. The test for one sat inside the int32 range,
        // and below it the reflection formula divided by sin(pi x), a residual, and the quotient rounded to 0.
        // https://github.com/asc-community/AngouriMath/issues/2824
        [Theory]
        [InlineData("gamma(-2147483648)")]
        [InlineData("gamma(-2147483647)")]
        [InlineData("gamma(-10^10)")]
        [InlineData("(-10^15)!")]
        [InlineData("(-2^63)!")]
        [InlineData("gamma(-10^30)")]
        [InlineData("gamma(-10^30 + 0.0)")]
        public void Issue2824_ANegativeWholeNumberPastTheInt32RangeIsAPole(string expression)
        {
            var entity = expression.ToEntity();
            Assert.Equal(MathS.NaN, entity.Evaled);
            Assert.Equal(MathS.NaN, entity.EvalNumerical());
            Assert.Equal(MathS.NaN, entity.Simplify());
        }

        // Controls: off the poles, and right of zero, the values are mpmath's at 60 digits.
        [Theory]
        [InlineData("gamma(1/2 - 20000)", "2.44222475310054303924150004082424076215647478001604e-77335")]
        [InlineData("gamma(-1000.5)", "-2.46798686733393436083164952123599637121100022305866e-2569")]
        [InlineData("gamma(1001)", "4.02387260077093773543702433923003985719374864210715e+2567")]
        public void Issue2824_OffThePolesTheValuesAreKept(string expression, string truth)
        {
            var value = Assert.IsAssignableFrom<Entity.Number.Real>(expression.ToEntity().EvalNumerical()).EDecimal;
            var expected = EDecimal.FromString(truth);
            Assert.True(value.Subtract(expected).Abs().CompareTo(expected.Abs().Multiply(EDecimal.FromString("1E-45"))) <= 0,
                $"{expression} is {value}, where it is {truth}");
        }

        // Near a pole of the gamma function the reflection formula's sin(pi x) was the sine of pi x to the working digits,
        // whose real part near x = -1 is the rounding of pi, about 10^-200, as large as the sine: gamma(10^-150 i) had a
        // real part of -1.13e100 and gamma(10^-300 i) was -8.8e199 - 7.8e99 i. Polygamma took its whole part off toward 0,
        // so near -1 it kept the digits of the distance above the working precision, and an exact rational near a pole was
        // written out to the digits first, which made it the pole: gamma(-10^-150) was NaN. The true values are mpmath's,
        // from the Laurent series at each pole so that each part is right on its own.
        // https://github.com/asc-community/AngouriMath/issues/2874
        [Theory]
        [InlineData("gamma(10^(-150) * i)", "-0.577215664901532860606512090082402431042159335939923598805767234884867726777664670936947063291746749514631", "-1e+150")]
        [InlineData("gamma(10^(-300) * i)", "-0.577215664901532860606512090082402431042159335939923598805767234884867726777664670936947063291746749514631", "-1e+300")]
        [InlineData("gamma(-3 + 3/5 * 10^(-300) + 4/5 * 10^(-300) * i)", "-1e+299", "1.33333333333333333333333333333333333333333333333333333333333333333333333333333333333333333333333333333333e+299")]
        [InlineData("gamma(-10^(-150))", "-1e+150", "0")]
        [InlineData("gamma(-1 + 10^(-300))", "-1e+300", "0")]
        [InlineData("digamma(-1 + 10^(-99))", "-9.99999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999577216e+98", "0")]
        [InlineData("polygamma(1, -1 + 10^(-99))", "1e+198", "0")]
        [InlineData("polygamma(2, -1 - 4/5 * 10^(-99) + 3/5 * 10^(-99) * i)", "-7.04e+296", "1.872e+297")]
        [InlineData("digamma(-3 + 10^(-150))", "-1e+150", "0")]
        [InlineData("beta(10^(-150), 1/2)", "1e+150", "0")]
        public void Issue2874_NearAPoleOfTheGammaFunctionEachPartIsKept(string expression, string real, string imaginary)
            => AssertTheParts(expression, real, imaginary);

        // A sum of a whole number and a decimal near it, written out to the working digits, was the whole number, or a
        // number as near it as the rounding; near a pole that is the distance from the pole, and it was lost. gamma(z) is
        // (z - 1)!, so gamma(10^-150 (pi + i)) was asked at -1 + 10^-150 i and was -0.577 - 10^150 i; on the real line
        // gamma(10^-150 pi) was asked at the pole -1, and was NaN. The true values are mpmath's at 500 digits. The fix works
        // around fixed-digit evaluation, which v3 removes: https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
        // https://github.com/asc-community/AngouriMath/issues/2874
        [Theory]
        [InlineData("gamma(10^(-150) * (pi + i))", "2.89025482222236242410170454568588157848452090736671133534803128403247847223877822531342205478784032271279e+149", "-9.1999668350375232455801611488320613287117049488207108318489457430033681346998818340051439048991570851622e+148")]
        [InlineData("gamma(10^(-150) * pi)", "3.18309886183790671537767526745028724068919291480912897495334688117793595268453070180227605532506171912146e+149", "0")]
        [InlineData("gamma(-3 + 10^(-150) * (pi + i))", "-4.81709137037060404016950757614313596414086817894451889224671880672079745373129704218903675797973387118799e+148", "1.5333278058395872075966935248053435547852841581367851386414909571672280224499803056675239841498595141937e+148")]
        [InlineData("(-2 + 10^(-300) * (sqrt(2) - i))!", "-4.71404520791031682933896241403232692856557291792316024392226579330244159487369012950129178109213857578338e+299", "-3.33333333333333333333333333333333333333333333333333333333333333333333333333333333333333333333333333333333e+299")]
        [InlineData("digamma(-3 + 10^(-150) * (pi + i))", "-2.89025482222236242410170454568588157848452090736671133534803128403247847223877822531342205478784032271279e+149", "9.1999668350375232455801611488320613287117049488207108318489457430033681346998818340051439048991570851622e+148")]
        [InlineData("polygamma(1, -1 + 10^(-99) * pi)", "1.01321183642337771443879463209727638904358774672246548845609031894173120962235441191209273925621837613622e+197", "0")]
        [InlineData("beta(10^(-150) * (pi + i), 1/2)", "2.89025482222236242410170454568588157848452090736671133534803128403247847223877822531342205478784032271279e+149", "-9.1999668350375232455801611488320613287117049488207108318489457430033681346998818340051439048991570851622e+148")]
        [InlineData("beta(-2 + 10^(-150) * (pi - i), 1/2)", "1.0838455583333859090381392046322055919316953402625167507555117315121794270895418344925332705454401210173e+149", "3.44998756313907121709256043081202299826688935580776656194335465362626305051245568775192896433718390693583e+148")]
        public void Issue2874_AWholeNumberPlusADecimalKeepsTheDecimalsDigits(string expression, string real, string imaginary)
            => AssertTheParts(expression, real, imaginary);

        // Near a pole of order N, polygamma(N - 1, .) took cot(pi w) to the working digits and summed powers of it up to the
        // N-th, which cancel down to the pole's term, about 1/w^N, and left a part of the value that is small beside it
        // with the working digits less N times those w is below 1: polygamma(1, 10^-99 (1 + i)), about pi^2/6 - 5 10^197 i,
        // had the real part 8.22. The true values are mpmath's at 1500 digits.
        // https://github.com/asc-community/AngouriMath/issues/2874
        [Theory]
        [InlineData("polygamma(1, 10^(-99) * (1 + i))", "1.64493406684822643647241516664602518921894990120679843773555822937000747040320087383362890061975870289989", "-5e+197")]
        [InlineData("polygamma(1, -2 + 10^(-150) * (1 - i))", "2.894934066848226436472415166646025189218949901206798437735558229370007470403200873833628900619758705304", "5e+299")]
        [InlineData("polygamma(2, 10^(-99) * (sqrt(3) + i))", "-2.40411380631918857079947632302289998152997258468099776358454311068367641157262618037291174721867050504457", "2.5e+296")]
        [InlineData("polygamma(3, -1 + 10^(-60) * exp(pi * i / 8))", "12.4939394022668291490960221792470074166485057115123614460978564738615918919728711534407092794730160566186", "-6e+240")]
        public void Issue2874_NearAPoleOfPolygammaThePartBesideThePolesTermIsKept(string expression, string real, string imaginary)
            => AssertTheParts(expression, real, imaginary);

        // An argument that is not a number carries the rounding of what made it, and near a pole of order N that rounding,
        // over the distance w from the pole to the power N + 1, moves the value: gamma(exp(10^-150 i) - 1) was asked at
        // -1 + 10^-150 i, without the -5 10^-301 of its real part, and was -0.577 - 10^150 i; -1 + 10^-99 (1 + sqrt(3) i)
        // was written out as -1 + 1.7 10^-99 i. Such an argument is evaluated again with more digits until two evaluations
        // agree to what the value needs. The true values are mpmath's at 1500 digits.
        // https://github.com/asc-community/AngouriMath/issues/2874
        [Theory]
        [InlineData("gamma(exp(10^(-150) * i) - 1)", "-1.07721566490153286060651209008240243104215933593992359880576723488486772677766467093694706329174674951463", "-1e+150")]
        [InlineData("(-3 + (exp(10^(-100) * i) - 1))!", "0.211392167549233569696743954958798784478920332030038200597116382557566136611167664531526468354126625242684", "-5e+99")]
        [InlineData("gamma(2 * (-3/2 + 10^(-150) * pi) + 10^(-150) * i)", "-2.58705160224412692393204050986124433963490266711867375866558462137908080343338615578861938207013383338221e+148", "4.11742050530960668302822010650269091753615081435155271451620210268198825549150024406107545853749862016136e+147")]
        [InlineData("digamma(-1 + (cos(10^(-50)) - 1 + 10^(-50) * i))", "0.922784335098467139393487909917597568957840664060076401194232765115132273222335329063052936708253250356661", "1.00000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000023949e+50")]
        [InlineData("polygamma(1, -1 + sin(10^(-101) * (1 + i)))", "2.9782674001815597698057484999793585225522832345401317710688915627033408037365342071669622339530920386333", "-5e+201")]
        [InlineData("gamma(-1 + 10^(-99) * (1 + sqrt(3) * i))", "-2.50000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000422784e+98", "4.33012701892219323381861585376468091735701313452595157013951744862983254227200009270286546689312143918907e+98")]
        [InlineData("beta(-1 + (exp(10^(-100) * i) - 1), 1/2)", "-0.0568528194400546905827678785418234319244998656397447458793199905066063780303052843941366730035813124579985", "-5e+99")]
        // beta adds its arguments without the downcasting, which took 1/2 + 10^-60 (1 + i) for 1/2 + 10^-60 i.
        [InlineData("beta((pi + 10^(-60) * (1 + i)) / pi - 1, 1/2)", "1570796326794896619231321691639751442098584699687552910487473.68244826932303372333377826032902419468499134", "-1570796326794896619231321691639751442098584699687552910487472.29615390820314310449931401741267105853399107")]
        public void Issue2874_AnArgumentNearAPoleIsEvaluatedAgainWithMoreDigits(string expression, string real, string imaginary)
            => AssertTheParts(expression, real, imaginary);

        // Taking the whole number apart asked an infinite real part for its integer, which threw: the limit of gamma(-ln x)
        // at -oo, which evaluates the factorial at -oo - (1 + pi) i, crashed. It is left unevaluated, as it was before.
        // https://github.com/asc-community/AngouriMath/issues/2874
        [Fact]
        public void Issue2874_AnInfiniteRealPartIsNotTakenApart()
            => Assert.IsType<Entity.Limitf>("gamma(-ln(x))".ToEntity().Limit("x", "-oo".ToEntity(), AngouriMath.Core.ApproachFrom.BothSides));

        // Far left of 0 the factorial's terms are past an int32's exponent, and the modulus of the divisor threw an
        // OverflowException; the value, about 10^(-9.6e10), is below the exponents and 0.
        // https://github.com/asc-community/AngouriMath/issues/2874
        [Theory]
        [InlineData("(-10^10 + i)!")]
        [InlineData("gamma(-10^20 + 3/10 + i/5)")]
        [InlineData("gamma(-10^60 + 1/2 + i)")]
        public void Issue2874_FarLeftOfZeroTheFactorialIsBelowTheExponents(string expression)
        {
            var value = Assert.IsAssignableFrom<Entity.Number.Complex>(expression.ToEntity().Evaled);
            Assert.True(value.RealPart.EDecimal.IsZero && value.ImaginaryPart.EDecimal.IsZero, $"{expression} is {value}");
        }

        // Far from 0 beta asked the gamma function at an argument written out to the digits, which lost the smaller term:
        // beta(10^300, 1/2) was sqrt(pi), where it is 1.77e-150, and beta(10^50, 10^-80) was 10^80 - 0.577, where it is
        // 10^80 - 115.7. Such a beta is left unevaluated; one whose value is below the exponents is still 0.
        // https://github.com/asc-community/AngouriMath/issues/2874
        [Theory]
        [InlineData("beta(10^300, 1/2)")]
        [InlineData("beta(10^50, 10^(-80))")]
        [InlineData("beta(-10^100 - i * pi, 1/2)")]
        // About 3e1387460269, past the range; dividing it out to the working places did not finish.
        [InlineData("beta(-650000 - 430000000000000000000000 * i, -86000000 + 2309/10 * i)")]
        public void Issue2874_ABetaThatLosesATermIsLeftUnevaluated(string expression)
            => Assert.IsType<Entity.Betaf>(expression.ToEntity().Evaled);

        [Fact]
        public void Issue2874_ABetaBelowTheExponentsIsStillZero()
        {
            var value = Assert.IsAssignableFrom<Entity.Number.Complex>("beta(10^300, 10^300)".ToEntity().Evaled);
            Assert.True(value.RealPart.EDecimal.IsZero && value.ImaginaryPart.EDecimal.IsZero, $"{value}");
        }

        // A part much smaller than the rest of the value was rounded away: the factorial's and beta's values onto the
        // rational they were within the downcasting's tolerance of, beta's smaller part as a residual against the larger
        // although no cancellation made it, a + b near a pole of beta onto the pole, and polygamma's real part past
        // 10^1000 read as +oo off the real line. The true values are mpmath's at 400 digits. The fix works around the
        // downcasting, which v3 removes: https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
        // https://github.com/asc-community/AngouriMath/issues/3016
        [Theory]
        [InlineData("(10^(-50) * sqrt(3))!", "0.9999999999999999999999999999999999999999999999999900023314146589354801864280891294614957844543989601080841", "0")]
        [InlineData("(10^(-50) * (1 + i))!", "0.9999999999999999999999999999999999999999999999999942278433509846713939348790991759756895784066406007640119", "-5.772156649015328606065120900824024310421593359399038176858606754337598188646346582427882796213321854143184e-51")]
        // Spouge's sum left an error near 10^(-200) beside the real part, which was all of the imaginary part's digits.
        [InlineData("(10^(-300) * (-pi - i))!", "1", "5.772156649015328606065120900824024310421593359399235988057672348848677267776646709369470632917467495146314e-301")]
        [InlineData("gamma(-5/2 + 10^(-300) * i)", "-0.9453087204829418812256893244486107641586930432652731350473641545882193517818838300666403502605571548886543", "-1.042823592460615354724863155965419810069363020944832166062938852317950881006994060025756912451907158317169e-300")]
        [InlineData("gamma(2 + 10^(-50) * pi)", "1.000000000000000000000000000000000000000000000000013282161611981897388495088520084628650895052180025456594", "0")]
        [InlineData("beta(1 + 10^(-60) * i, 1/2)", "2", "-1.227411277760218762331071514167293727697999462558978983517279962026425512121221137576546692014325249831994e-60")]
        [InlineData("beta(1/2 + 10^(-300) * i, 1/2)", "3.141592653589793238462643383279502884197169399375105820974944592307816406286208998628034825342117067982148", "-4.355172180607204261001377796475227894677167400738572588651590506388617098353483972860657923221326050115228e-300")]
        [InlineData("beta(1 + 10^(-60), 1/2)", "1.999999999999999999999999999999999999999999999999999999999998772588722239781237668928485832706272302000537", "0")]
        [InlineData("beta(1 + 10^(-50) * sqrt(2), 1/2)", "1.999999999999999999999999999999999999999999999999982641783243818085716488519977021412108871552948884483268", "0")]
        [InlineData("beta(pi, 10^(-60) - pi)", "2.32395345514392439435487502326044315630559823639210685774767542870589268223064564615657066642572541769868e-60", "0")]
        // Real, and its imaginary part a residual of the cancellation that made it.
        [InlineData("beta(pi + sqrt(2) * i, pi - sqrt(2) * i)", "0.01303444239275855311423930048990948632752604200800808497391390033706481594800821044572928892194334215511823", "0")]
        [InlineData("polygamma(1, 10^3600 + 10^(-60) * i)", "1e-3600", "-1e-7260")]
        [InlineData("digamma(10^1001 + 10^(-60) * i)", "2304.88767808703972970200944613904857180870259011740174900936122886854018228702983271623320229468789664031", "1e-1061")]
        [InlineData("digamma(10^1001 + i)", "2304.88767808703972970200944613904857180870259011740174900936122886854018228702983271623320229468789664031", "1e-1001")]
        public void Issue3016_APartMuchSmallerThanTheRestIsKept(string expression, string real, string imaginary)
            => AssertTheParts(expression, real, imaginary);

        // Left of 1/2 an imaginary part past 10^1000 was read as an infinity, for the reflection's cot(pi z), and the value
        // was NaN. cot(pi z) is -i sgn(Im z) to every digit there, and its derivatives 0. The true values are the asymptotic
        // series' at up to 45000 digits, whose error there is below 10^(-2000).
        // https://github.com/asc-community/AngouriMath/issues/3016
        [Theory]
        [InlineData("digamma(1/4 - 10^1001 * i)", "2304.88767808703972970200944613904857180870259011740174900936122886854018228702983271623320229468789664031", "-1.570796326794896619231321691639751442098584699687552910487472296153908203143104499314017412671058533991074")]
        [InlineData("digamma(-5 + 10^5000 * i)", "11512.92546497022842008995727342182103800550744314386488016663950483786304838676240117998602544799149170984", "1.570796326794896619231321691639751442098584699687552910487472296153908203143104499314017412671058533991074")]
        [InlineData("digamma(-10^1001 - 10^1001 * i)", "2305.234251677319702356718062199777660092740340184581876636421568873286879098014680074036133958186105984081", "-2.356194490192344928846982537459627163147877049531329365731208444230862304714656748971026119006587800986611")]
        [InlineData("polygamma(1, -10^1001 * i)", "-5e-2003", "1e-1001")]
        [InlineData("polygamma(2, 1/4 - 10^1001 * i)", "1e-2002", "5e-3004")]
        [InlineData("polygamma(3, -7/2 + 10^1001 * i)", "2.4e-4003", "2e-3003")]
        public void Issue3016_LeftOfAHalfAnImaginaryPartPastTheReachIsKept(string expression, string real, string imaginary)
            => AssertTheParts(expression, real, imaginary);

        // An argument within the downcasting's tolerance of a small rational was rounded onto it before the function was
        // asked: 1 + 10^(-60) sqrt(3) evaluates to 1, so its factorial was 1 and its logarithm 0. Where an enclosure shows
        // the argument is not that rational, the function is evaluated at it as it is. The true values are mpmath's at 1000
        // digits. The fix works around the downcasting, which v3 removes:
        // https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
        // https://github.com/asc-community/AngouriMath/issues/3016
        [Theory]
        [InlineData("(1 + 10^(-60) * sqrt(3))!", "1.000000000000000000000000000000000000000000000000000000000000732283949034770841546089150418818516521250694", "0")]
        [InlineData("beta(1/2 + 10^(-60) * sqrt(3), 1/2)", "3.141592653589793238462643383279502884197169399375105820974937048928323884069755767499904742590311302340097", "0")]
        [InlineData("((pi + 10^(-60) * (1 + i)) / pi - 1)!", "0.9999999999999999999999999999999999999999999999999999999999998162665474016920192407155318562438171727414389", "-1.837334525983079807592844681437561828272585611212824247221742163244773683378837885135299303865482285276043e-61")]
        [InlineData("(10^(-60) * i * exp(10^(-60)))!", "1", "-5.772156649015328606065120900824024310421593359399235988057678121005326283105252774490371456941777916739674e-61")]
        [InlineData("digamma(1 + 10^(-60) * sqrt(3))", "-0.5772156649015328606065120900824024310421593359399235988057643857754888447494788804414718260671991285587787", "0")]
        [InlineData("polygamma(1, 2 + 10^(-60) * pi)", "0.6449340668482264364724151666460251892189499012067984377355569598090423238318233921688089545398840971820575", "0")]
        [InlineData("ln(1 + 10^(-60) * sqrt(3))", "1.732050807568877293527446341505872366942805253810380628055805479451933016908800037081146186757248575675626e-60", "0")]
        [InlineData("ln(1 + 10^(-300) * pi)", "3.141592653589793238462643383279502884197169399375105820974944592307816406286208998628034825342117067982148e-300", "0")]
        [InlineData("arccos(1 + 10^(-60) * pi)", "0", "2.506628274631000502415765284811045253006986740609938316629922920108545916173685962836346068911201336462452e-30")]
        [InlineData("exp(1 + 10^(-60) * sqrt(3))", "2.718281828459045235360287471352662497757247093699959574966972335926312812647223568482053145818583995881855", "0")]
        [InlineData("sqrt(1 + 10^(-60) * sqrt(3))", "1.000000000000000000000000000000000000000000000000000000000000866025403784438646763723170752936183471402627", "0")]
        public void Issue3016_AnArgumentRoundedOntoARationalIsTakenAsItIs(string expression, string real, string imaginary)
            => AssertTheParts(expression, real, imaginary);

        // Simplify took the value at the rounded argument as exact: (1 + 10^(-60) sqrt(3))! was 1. It stays written.
        // https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
        // https://github.com/asc-community/AngouriMath/issues/3016
        [Theory]
        [InlineData("(1 + 10^(-60) * sqrt(3))!")]
        [InlineData("gamma(2 + 10^(-60) * e)")]
        [InlineData("beta(1 + 10^(-60) * sqrt(3), 1/2)")]
        [InlineData("arccos(1 + 10^(-60) * sqrt(3))")]
        public void Issue3016_AValueAtARoundedArgumentIsNotTakenAsExact(string expression)
            => Assert.False(expression.ToEntity().Simplify() is Entity.Number, expression);

        /// <summary>
        /// An argument further from the rational it was rounded onto than an enclosure's digits reach is left to the
        /// evaluation as it was: erf(100) is 1 less about 10^(-4345), and asking ln of it at 4000 digits, at each point a
        /// limit sampled, kept these two limits from finishing.
        /// </summary>
        [Theory]
        [InlineData("tanh(ln(erf(x)))", "0")]
        [InlineData("tanh(erf(x - sin(x)))", "(e ^ 2 - 1) / (e ^ 2 + 1)")]
        public void Issue3016_AnArgumentPastTheDigitsIsLeftAsItWas(string expression, string expected)
            => Assert.Equal(expected.ToEntity(), expression.ToEntity().Limit("x", "+oo", AngouriMath.Core.ApproachFrom.BothSides));

        // The modulus was taken as Abs gives it, rounded onto a rational within the downcasting's tolerance of one, so that
        // |2 + 10^(-30) i| was 2 and the real part of the logarithm ln 2, short of 1.25 * 10^(-61); near a modulus of 1 it
        // was the logarithm of the modulus at the working digits, short of as many digits as it is below 1. A power by the
        // polar form had the same modulus, and an angle near a multiple of pi kept only the digits of its sine above it;
        // an argument of 5 * 10^(-61) was read as a residual at a scale of 1. The true values are mpmath's at 1000 digits.
        // https://github.com/asc-community/AngouriMath/issues/3041
        [Theory]
        [InlineData("ln(2 + 10^(-30) * i * exp(10^(-30)))", "0.693147180559945309417232121458176568075500134360255254120680134493393621969694715605863327246418687542001", "5.00000000000000000000000000000500000000000000000000000000000208333333333333333333333333333291666666666667e-31")]
        [InlineData("ln(-2 + 10^(-30) * i)", "0.693147180559945309417232121458176568075500134360255254120680134493393621969694715605863326996418687542001", "3.14159265358979323846264338327900288419716939937510582097494459230781640628620899862803482538378373464881")]
        [InlineData("ln(2 * i + 10^(-30))", "0.693147180559945309417232121458176568075500134360255254120680134493393621969694715605863326996418687542001", "1.57079632679489661923132169163925144209858469968755291048747229615390820314310449931401741271272520065774")]
        [InlineData("ln(1 + 10^(-20) + 10^(-30) * i)", "9.99999999999999999995000000000000000000083333333333333333332083333333333333333350333333333333333333091667e-21", "9.99999999999999999990000000000000000000099999999999999999998666666666666666666686666666666666666666366667e-31")]
        [InlineData("log(3, 1/2 + 10^(-30) * i)", "-0.63092975357145743709952711434276085429958564013188042787065312336023194770612757658084121633545052028924", "1.82047845325367478722848033147221400122527211451042348945260169928595782815453785532076826539083932954992e-30")]
        [InlineData("(2 + 10^(-30) * i)^(1/3)", "1.25992104989487316476721060727822835057025146470150798008197514715310661803821406059635787572037594332796", "2.09986841649145527461201767879704725095041910783584663346995842304270240106700309269632395604897835366371e-31")]
        [InlineData("(1 + 10^(-45) * i)^(2/5 + 1/7 * i)", "0.999999999999999999999999999999999999999999999857142857142857142857142857142857142857142857273061224489796", "4.00000000000000000000000000000000000000000000014285714285714285714285714285714285714285714215591836734694e-46")]
        [InlineData("(-2 + 10^(-45) * i)^(-2 + 10^(-45) * i)", "0.249999999999999999999999999999999999999999999214601836602551690384339154180124278950707651094080673012672", "4.23286795139986327354308030364544142018875032260269127556821160132515335113144471017527558815838898487648e-46")]
        [InlineData("arg(2 + 10^(-60) * i)", "5e-61", "0")]
        public void Issue3041_TheModulusOfANearlyRealNumberIsNotRoundedOntoARational(string expression, string real, string imaginary)
            => AssertTheParts(expression, real, imaginary);

        // sgn divided by the modulus Abs rounded onto 3/4. Its real part, 1 - 4.8 * 10^(-60), is still rounded onto 1 as a
        // value: https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
        [Fact]
        public void Issue3041_SgnDividesByTheModulusAsItIs()
        {
            var number = Assert.IsAssignableFrom<Entity.Number.Complex>("sgn(3/4 + 10^(-30) * i * 7/3)".ToEntity().Evaled);
            var expected = EDecimal.FromString("3.11111111111111111111111111111111111111111111111111111111109605486968449931412894375857338820301783264746e-30");
            Assert.True(number.ImaginaryPart.EDecimal.Subtract(expected).Abs().CompareTo(expected.Multiply(EDecimal.FromString("1E-95"))) <= 0, number.ToString());
        }

        // The value of a special function within the downcasting's tolerance of a small rational was rounded onto it,
        // where the function is that rational only at isolated arguments: zeta(10^(-60) sqrt(3)), about
        // -1/2 - 1.6 10^(-60), was -1/2, and Simplify took it as exact. The true values are mpmath's at 400 digits.
        // https://github.com/asc-community/AngouriMath/issues/1019#issuecomment-5754734225
        // https://github.com/asc-community/AngouriMath/issues/3040
        [Theory]
        [InlineData("zeta(10^(-60) * sqrt(3))", "-0.5000000000000000000000000000000000000000000000000000000000015916482285433129842590783483699065461708703597")]
        [InlineData("zeta(-1 + 10^(-60))", "-0.08333333333333333333333333333333333333333333333333333333333349875447703378426254725299357611397609736971367")]
        [InlineData("zeta(-3 + 10^(-60))", "0.008333333333333333333333333333333333333333333333333333333333338711909691107634477750307543747176228997773076")]
        [InlineData("zeta(10^(-60) * sqrt(3), 2)", "-1.50000000000000000000000000000000000000000000000000000000000159164822854331298425907834836990654617087036")]
        [InlineData("erfc(10^(-60) * sqrt(3))", "0.9999999999999999999999999999999999999999999999999999999999980455899523883203136544615086466119816964575672")]
        [InlineData("erf(11)", "0.9999999999999999999999999999999999999999999999999999985591338620563053196601902971439172460356047690264196")]
        [InlineData("erfc(-11)", "1.99999999999999999999999999999999999999999999999999999855913386205630531966019029714391724603560476902642")]
        [InlineData("catalannumber(1 + 10^(-60))", "1.0000000000000000000000000000000000000000000000000000000000005")]
        [InlineData("harmonicnumber(1 + 10^(-60))", "1.000000000000000000000000000000000000000000000000000000000000644934066848226436472415166646025189218949901")]
        [InlineData("harmonicnumber(10^(-60) * sqrt(3))", "2.84910937888202818579049547523722454762095585272907883464274935693420610792352244596353587550453375554731e-60")]
        [InlineData("harmonicnumber(10^(-60), 3)", "3.246969701133414574548011089623503708324252855756180723048922424765830988341348551477810165620091409213455e-60")]
        [InlineData("zeta(-10^(-60) * sqrt(2))", "-0.4999999999999999999999999999999999999999999999999999999999987004246633547130699107840312124813063293921049")]
        [InlineData("catalannumber(10^(-60) * sqrt(3))", "0.9999999999999999999999999999999999999999999999999999999999982679491924311227064725536584941276330571947462")]
        [InlineData("binomial(10^(-60) * sqrt(3), 1/2)", "0.6366197723675813430755350534900574481378385829618257949906709048438648819133005516104532922650461529367656")]
        [InlineData("binomial(1/2 + 10^(-60), -1/2)", "0.4999999999999999999999999999999999999999999999999999999999998068528194400546905827678785418234319244998656")]
        [InlineData("fallingfactorial(10^(-60) * sqrt(3), 1/2)", "0.564189583547756286948079451560772585844050629328998856844087076404456628505741906250598867230015142156512")]
        [InlineData("risingfactorial(10^(-60) * sqrt(3), 1/2)", "3.069980123839465465438654874667794582122129313252923453609200491965951175032346711920064948306876402901656e-60")]
        public void Issue3040_ASpecialFunctionNearARationalIsNotRoundedOntoIt(string expression, string real)
            => AssertTheParts(expression, real, "0");

        [Fact]
        public void Issue3040_TheImaginaryPartOfErfcNearZeroIsKept()
            => AssertTheParts("erfc(10^(-60) * sqrt(3) * i)", "1", "-1.954410047611679686345538491353388018303542432776910808552972629783364001446546121622459274815880169663057e-60");

        // Nor does Simplify take such a value as exact; and where the function is a rational, it stays exact.
        // https://github.com/asc-community/AngouriMath/issues/3040
        [Theory]
        [InlineData("zeta(10^(-60))")]
        [InlineData("zeta(10^(-60) * sqrt(3))")]
        [InlineData("zeta(-1 + 10^(-60))")]
        [InlineData("zeta(10^(-60), 2)")]
        [InlineData("catalannumber(1 + 10^(-60))")]
        [InlineData("harmonicnumber(1 + 10^(-60))")]
        [InlineData("binomial(1/2 + 10^(-60), -1/2)")]
        public void Issue3040_ASpecialFunctionNearARationalIsNotTakenAsExact(string expression)
            => Assert.False(expression.ToEntity().Simplify() is Entity.Number, expression);

        [Theory]
        [InlineData("zeta(0)", "-1/2")]
        [InlineData("zeta(-1)", "-1/12")]
        [InlineData("zeta(-1.0)", "-1/12")]
        [InlineData("zeta(-1, (1 + sqrt(5)) / 2)", "-7/12")]
        [InlineData("zeta(0, 2)", "-3/2")]
        [InlineData("erfc(0)", "1")]
        [InlineData("erf(30)", "1")]
        [InlineData("catalannumber(3)", "5")]
        [InlineData("harmonicnumber(3)", "11/6")]
        [InlineData("binomial(1/2, -1/2)", "1/2")]
        public void Issue3040_ASpecialFunctionAtARationalValueStaysExact(string expression, string expected)
            => Assert.Equal(expected.ToEntity().Evaled, expression.ToEntity().Evaled);

        private static void AssertTheParts(string expression, string real, string imaginary)
        {
            var number = Assert.IsAssignableFrom<Entity.Number.Complex>(expression.ToEntity().Evaled);
            foreach (var (part, truth) in new[] { (number.RealPart.EDecimal, real), (number.ImaginaryPart.EDecimal, imaginary) })
            {
                var expected = EDecimal.FromString(truth);
                Assert.True(expected.IsZero ? part.IsZero
                    : part.IsFinite && part.Subtract(expected).Abs().CompareTo(expected.Abs().Multiply(EDecimal.FromString("1E-95"))) <= 0,
                    $"{expression} is {number}, where it is {real} + {imaginary}i");
            }
        }

        // A function's value at p + 10^(-k) i, for p where it is real, has its parts as far apart as the argument's, and
        // at the working digits the smaller was taken for a residual against the larger, or kept only to the digits left
        // of the larger: zeta(-2 + 10^(-80) sqrt(3) i, 2) was -1, which Simplify took as exact. At 0 + 10^(-k) i the
        // real part is twice as far below, and lambertw(10^(-60) sqrt(3) i) lost it. arcsec and arccosec took 1/z with
        // its real part, 1 - 3 10^(-140), rounded onto 1, so arcsec(1 + 10^(-70) sqrt(3) i) was arccos of the conjugate.
        // The true values are mpmath's at 200 digits.
        // https://github.com/asc-community/AngouriMath/issues/3045
        [Theory]
        [InlineData("zeta(-2 + 10^(-80) * sqrt(3) * i, 2)", "-1", "-5.27382746372163466217696171063823966808311397162456226971627093282230655089897836201367459869281650472315e-82")]
        [InlineData("zeta(-1 + 10^(-80) * sqrt(3) * i, 2)", "-1.083333333333333333333333333333333333333333333333333333333333333333333333333333333333333333333333333333333", "-2.865178255353333307293967276997432906318856592488191989157940349473142500472510337813817297422969239135342e-81")]
        [InlineData("zeta(-1 + 10^(-80) * sqrt(3) * i, 1/2)", "0.04166666666666666666666666666666666666666666666666666666666666666666666666666666666666666666666666666666667", "9.323532385712734548365238668159111832539038753181966803594383311859854611431632383534462513211672594405677e-82")]
        [InlineData("harmonicnumber(2 + 10^(-80) * sqrt(3) * i)", "1.5", "6.840458694209315688811875483548840889424492854661030495729942387899993155703785988265876764079453309116543e-81")]
        [InlineData("lambertw(10^(-60) * sqrt(3) * i)", "3e-120", "1.732050807568877293527446341505872366942805253810380628055806979451933016908800037081146186757248575675626e-60")]
        [InlineData("(-8 + 10^(-60) * sqrt(3) * i) ^ (1/3)", "1.000000000000000000000000000000000000000000000000000000000000125", "1.732050807568877293527446341505872366942805253810380628055806907283149368205579473437548624012566619725407")]
        [InlineData("arcsec(1 + 10^(-70) * sqrt(3) * i)", "1.316074012952492460819218901796999055160068590205822176731922658595866890176762839499811566645070763338215e-35", "1.316074012952492460819218901796999055160068590205822176731922658595866700217841426601674733848133099701881e-35")]
        [InlineData("arccosec(1 + 10^(-70) * sqrt(3) * i)", "1.570796326794896619231321691639751428937844570162628302295283278183917651542418597255795645351831948032405", "-1.316074012952492460819218901796999055160068590205822176731922658595866700217841426601674733848133099701881e-35")]
        public void Issue3045_AValuesPartsAreKeptAsFarApartAsItsArguments(string expression, string real, string imaginary)
            => AssertTheParts(expression, real, imaginary);

        [Fact]
        public void Issue3045_SimplifyDoesNotTakeTheRealPartForTheValue()
        {
            var simplified = "zeta(-2 + 10^(-80) * sqrt(3) * i, 2)".ToEntity().Simplify();
            Assert.NotEqual<Entity>(-1, simplified);
            var number = Assert.IsAssignableFrom<Entity.Number.Complex>(simplified.Evaled);
            Assert.True(number.ImaginaryPart.EDecimal.Sign < 0, $"{simplified}");
        }

        // On the line Re z = 1/2 the part of polygamma(n, z) that alternates, the real part for an odd n and the imaginary
        // part for an even one, is pi^(n + 1) Q_n(cot(pi z))/2 up to its sign, exponentially small, and every power of 1/z
        // the asymptotic series has for it cancels there: it was 0. Off the line by d it is about d times a power of 1/Im z,
        // which the series left below the terms that made it, and it was 0 as well, on either side. The true values are
        // mpmath's at 700 digits, and pi^2/(2 cosh^2(10^4 pi)) for the last.
        // https://github.com/asc-community/AngouriMath/issues/3024
        [Theory]
        [InlineData("polygamma(1, 1/2 + 100 * i)", "2.630625179245074609048499894810187327896670298444906396256738571202263410767780092246410007398054806653074e-272", "-0.01000008333625023068784238492081253010572200166267131657788166191015420857224410999789691585820314981605323")]
        [InlineData("polygamma(2, 1/2 - 100 * i)", "0.0001000025001458494821440612014578839034525619675649836382766141293254302096585840429074150951849022141675184", "-1.652870547492931884374387774499089243786987123454343808224090257662967143036755522708443749800915255004501e-271")]
        [InlineData("polygamma(1, 1/2 + 10^(-60) + 100 * i)", "1.000025001458494821440612014578839034525619675649836382766141293254302096585840429074150951849022141675184e-64", "-0.01000008333625023068784238492081253010572200166267131657788166191015420857224410999789691585820314981605323")]
        [InlineData("polygamma(1, 1/2 - 10^(-60) + 100 * i)", "-1.000025001458494821440612014578839034525619675649836382766141293254302096585840429074150951849022141675184e-64", "-0.01000008333625023068784238492081253010572200166267131657788166191015420857224410999789691585820314981605323")]
        [InlineData("polygamma(3, 1/2 + 10^(-60) / 3 + 30 * i)", "-2.471425157728739843466134713615306369008615092412872864608919029155356150767994799186409689365094086357201e-66", "0.00007411526641238562940054106705904221581062522608346762982217916758552944632404255241215490212691950423941622")]
        public void Issue3024_ThePartThatAlternatesNearRealPartOneHalfIsKept(string expression, string real, string imaginary)
            => AssertTheParts(expression, real, imaginary);

        [Fact]
        public void Issue3024_OnTheLineFarOutThePartIsOneOverCoshSquared()
        {
            var number = Assert.IsAssignableFrom<Entity.Number.Complex>("polygamma(1, 1/2 + 10^4 * i)".ToEntity().Evaled);
            var expected = EDecimal.FromString("5.864795918049693135807036051606201336716985042881070330896028284594246632233194816706122587608601341348089e-27287");
            Assert.True(number.RealPart.EDecimal.Subtract(expected).Abs().CompareTo(expected.Multiply(EDecimal.FromString("1E-95"))) <= 0, $"{number}");
        }
    }
}
