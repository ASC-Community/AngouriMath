//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//

using System.Text.Json.Nodes;
using AngouriMath.Kernel;
using AngouriMath.Kernel.Json;
using Xunit;
using static AngouriMath.Kernel.Term;

namespace AngouriMath.KernelTests;

public class AlgebraTest
{
    private static string? Check(string left, string right) => (string?)JsonNode.Parse(Claims.Check(new JsonObject { ["left"] = left, ["relation"] = "=", ["right"] = right }.ToJsonString()))!["status"];

    [Theory]
    [InlineData("ln(2)", "ln(2)")]
    [InlineData("(pi + 1)^2", "pi^2 + 2pi + 1")]
    [InlineData("(e + pi)*(e - pi)", "e^2 - pi^2")]
    [InlineData("(e + pi)*(e - pi)", "e*e - pi^2")]
    [InlineData("pi*sin(1) - 3pi", "pi*(sin(1) - 3)")]
    // Fractions.
    [InlineData("1/pi + 1/ln(2)", "(pi + ln(2))/(pi*ln(2))")]
    [InlineData("(pi^2 - 1)/(pi - 1)", "pi + 1")]
    [InlineData("1/(1/pi)", "pi")]
    [InlineData("1/(pi + 1) - 1/(pi + 2)", "1/((pi + 1)*(pi + 2))")]
    // With roots of numbers.
    [InlineData("sqrt(2)*pi*sqrt(3)", "sqrt(6)*pi")]
    [InlineData("(pi + sqrt(2))*(pi - sqrt(2))", "pi^2 - 2")]
    // True, but nothing here finds the square of sqrt(2) + sqrt(3) in 5 + 2 sqrt(6).
    [InlineData("(sqrt(2) + sqrt(3) - sqrt(5 + 2sqrt(6)))*pi + 1", "1", "unknown")]
    // The same function of equal numbers.
    [InlineData("ln(sqrt(2)*sqrt(2))", "ln(2)")]
    [InlineData("sin((pi + 1)^2)", "sin(pi^2 + 2pi + 1)")]
    [InlineData("cos(sin(1 + ln(2)))", "cos(sin(ln(2) + 1))")]
    [InlineData("sqrt(pi + 1)", "sqrt(1 + pi)")]
    public void Equal(string left, string right, string status = "proved") => Assert.Equal(status, Check(left, right));

    // Each pair is very close, or equal by a rule that algebra does not know.
    [Theory]
    [InlineData("ln(2)", "ln(2 + 10^(-99)*10^(-99)*10^(-99))", "refuted")]
    [InlineData("pi*(1 + 10^(-99)*10^(-99)*10^(-99))", "pi", "refuted")]
    [InlineData("sin(1)", "cos(1)", "refuted")]
    [InlineData("pi*sqrt(2)", "pi*(sqrt(2) + 10^(-99)*sqrt(3))", "refuted")]
    [InlineData("pi*(sqrt(2) + 10^(-99)*sqrt(3))", "pi*sqrt(2)", "refuted")]
    [InlineData("pi + 10^(-99)*sin(1)", "pi + 10^(-99)*cos(1)", "refuted")]
    [InlineData("cos(pi/7) - cos(2pi/7) + cos(3pi/7)", "1/2", "unknown")]
    [InlineData("sin(sqrt(2)*pi)", "-sin((sqrt(2) + 1)*pi)", "proved")]
    // These have no value, so they are not equal to anything, not even to themselves.
    [InlineData("ln(-1)", "ln(-1)", "unknown")]
    [InlineData("0*(1/(pi - pi))", "0", "unknown")]
    [InlineData("(pi - pi)/(pi - pi)", "1", "unknown")]
    [InlineData("pi*ln(0) - pi*ln(0)", "0", "unknown")]
    public void NotShownEqual(string left, string right, string status) => Assert.Equal(status, Check(left, right));

    // 25 roots are too many for the bound, and 2^25 choices of signs.
    [Fact] public void ManyRoots() { var text = string.Join("+", Enumerable.Range(2, 25).Select(n => $"sqrt({n})")); Assert.Equal("proved", Check(text, text)); }

    // ---- rules for ln

    [Theory]
    [InlineData("ln(4)", "2ln(2)")]
    [InlineData("ln(12)", "2ln(2) + ln(3)")]
    [InlineData("ln(2/9)", "ln(2) - 2ln(3)")]
    [InlineData("ln(1)", "0")]
    [InlineData("ln(8)/ln(2)", "3")]
    [InlineData("ln(9)/ln(3)", "ln(4)/ln(2)")]
    [InlineData("ln(10007*10009) - ln(10009*10007)", "0")]
    [InlineData("ln(2*9973*10007)", "ln(2) + ln(9973) + ln(10007)")]
    [InlineData("ln(2pi)", "ln(2) + ln(pi)")]
    [InlineData("ln(pi/3)", "ln(pi) - ln(3)")]
    [InlineData("ln(pi^3)", "3ln(pi)")]
    [InlineData("ln(sqrt(2))", "ln(2)/2")]
    [InlineData("ln(sqrt(pi*ln(3)))", "(ln(pi) + ln(ln(3)))/2")]
    [InlineData("ln(1/(sqrt(2) + 1))", "-ln(sqrt(2) + 1)")]
    [InlineData("ln(e)", "1")]
    [InlineData("ln(e^(pi + 1))", "pi + 1")]
    [InlineData("ln(2^(1/3))", "ln(2)/3")]
    [InlineData("sin(ln(4))", "sin(2ln(2))")]
    public void RulesForLn(string left, string right) => Assert.Equal("proved", Check(left, right));

    [Theory]
    // Both parts are below 0. The product is not, so its ln has a value, but those of the parts have none.
    [InlineData("ln((-2)*(-pi))", "ln(2pi)", "proved")]
    [InlineData("ln((-pi)/(-2))", "ln(pi) - ln(2)", "proved")]
    [InlineData("ln((-2)*(-pi))", "ln(-2) + ln(-pi)", "unknown")]
    [InlineData("ln((-pi)/(-2))", "ln(-pi) - ln(-2)", "unknown")]
    [InlineData("ln((-pi)*(-pi))", "2ln(-pi)", "unknown")]
    [InlineData("ln((-ln(3))*(-pi))", "ln((-pi)*(-ln(3)))", "proved")]
    // ln(4) is 2 ln(2).
    [InlineData("ln(ln(4))", "ln(2) + ln(ln(2))", "proved")]
    // Nothing above 10,000 is looked for as a divisor.
    [InlineData("ln(10007*10009)", "ln(10007) + ln(10009)", "unknown")]
    [InlineData("ln(-2)", "ln(2)", "unknown")]
    // Close, but not equal.
    [InlineData("ln(4)", "2ln(2 + 10^(-99))", "refuted")]
    [InlineData("ln(4 + 10^(-99))", "2ln(2)", "refuted")]
    [InlineData("pi + 10^(-99)*ln(10007)", "pi + 10^(-99)*ln(10009)", "refuted")]
    [InlineData("ln(2^(1/3)) + 10^(-99)", "ln(2)/3", "refuted")]
    public void WhereTheRulesForLnEnd(string left, string right, string status) => Assert.Equal(status, Check(left, right));

    // ---- rules for powers of e and for roots

    [Theory]
    [InlineData("e^2", "e*e")]
    [InlineData("exp(pi)*exp(ln(3))", "3exp(pi)")]
    [InlineData("exp(1/3)*exp(1/2)", "exp(5/6)")]
    [InlineData("exp(pi)*exp(-pi)", "1")]
    [InlineData("exp(2) - 1", "(e - 1)*(e + 1)")]
    [InlineData("1/exp(pi)", "exp(-pi)")]
    [InlineData("exp((pi + 1)^2)", "exp(pi^2)*exp(2pi)*e")]
    [InlineData("e^(ln(2))", "2")]
    [InlineData("e^(-ln(2))", "1/2")]
    [InlineData("e^(2ln(pi) + 1)", "e*pi^2")]
    [InlineData("e^(ln(pi)/pi)", "pi^(1/pi)")]
    [InlineData("2^(1/3)*2^(2/3)", "2")]
    [InlineData("2^(1/3)*4^(1/3)", "2")]
    [InlineData("(2^(1/3))^3", "2")]
    [InlineData("54^(1/3)", "3*2^(1/3)")]
    [InlineData("4^(1/3)", "2^(2/3)")]
    [InlineData("8^(1/6)", "sqrt(2)")]
    [InlineData("2^(-1/6)*pi", "pi*2^(1/3)/sqrt(2)")]
    [InlineData("(2^(1/3) - 1)*(4^(1/3) + 2^(1/3) + 1)", "1")]
    [InlineData("sqrt(sqrt(3))", "3^(1/4)")]
    [InlineData("2^(5/12)", "2^(2/3)/2^(1/4)")]
    [InlineData("pi*5^(3/8)", "pi*sqrt(sqrt(5))*sqrt(sqrt(sqrt(5)))")]
    [InlineData("7^(1/32)*7^(1/32)", "7^(1/16)")]
    [InlineData("2^pi*3^pi", "6^pi")]
    [InlineData("(exp(2) + 1)^4*(exp(2) + 1)^(-13/3)", "(exp(2) + 1)^(-1/3)")]
    [InlineData("sqrt(pi)*sqrt(pi)", "pi")]
    [InlineData("sqrt(4pi)", "2sqrt(pi)")]
    [InlineData("sqrt(2pi)", "sqrt(2)*sqrt(pi)")]
    [InlineData("pi/sqrt(pi)", "sqrt(pi)")]
    [InlineData("sqrt(exp(2))", "e")]
    [InlineData("sqrt((1 - pi)*(1 - pi))", "pi - 1")]
    [InlineData("(sqrt(pi) + 1)*(sqrt(pi) - 1)", "pi - 1")]
    [InlineData("ln(sqrt(pi)*sqrt(pi))", "ln(pi)")]
    [InlineData("e^(ln((1 - pi)*(2 - pi)))", "(pi - 1)*(pi - 2)")]
    [InlineData("e^(ln((1 - pi)*(1 - sqrt(2)))/2)*sqrt(pi - 1)", "(pi - 1)*sqrt(sqrt(2) - 1)")]
    public void RulesForPowersOfE(string left, string right) => Assert.Equal("proved", Check(left, right));

    [Theory]
    // The root of a square is not below 0.
    [InlineData("sqrt((1 - pi)*(1 - pi))", "1 - pi", "refuted")]
    [InlineData("10^(-99)*sqrt((1 - pi)*(1 - pi))", "10^(-99)*(1 - pi)", "refuted")]
    [InlineData("10^(-99)*e^(ln((1 - pi)*(-1)))", "10^(-99)*(1 - pi)", "refuted")]
    [InlineData("pi + 10^(-99)*2^(1/3)", "pi + 10^(-99)*2^(2/3)", "refuted")]
    [InlineData("pi + 10^(-99)*exp(1/3)", "pi + 10^(-99)*exp(1/2)", "refuted")]
    [InlineData("exp(pi)*exp(ln(2))", "exp(pi)*(2 + 10^(-99))", "refuted")]
    [InlineData("1 + 10^(-99)*pi*exp(1/3)*exp(1/2)", "1 + 10^(-99)*ln(3)*exp(1/6)*exp(2/3)", "refuted")]
    [InlineData("1 + 10^(-99)*pi*2^(5/6)", "1 + 10^(-99)*pi*2^(7/12)", "refuted")]
    [InlineData("1 + 10^(-99)*10^(-99)*e^(101ln(pi))", "1 + 10^(-99)*10^(-99)*e^(102ln(pi))", "refuted")]
    [InlineData("1 + 10^(-99)*sin(1 - pi)", "1 + 10^(-99)*sin(pi - 1)", "refuted")]
    // The number under the root is the square of -10^(-40), and 64 binary digits do not show that this is below 0.
    [InlineData("1 + 10^(-99)*sqrt((pi - pi - 10^(-40))*(pi - pi - 10^(-40)))", "1 + 10^(-99)*(pi - pi - 10^(-40))", "refuted")]
    // No value.
    [InlineData("e^(ln(-2))", "-2", "unknown")]
    [InlineData("sqrt(-pi)*sqrt(-pi)", "-pi", "unknown")]
    [InlineData("0^pi*0", "0", "unknown")]
    [InlineData("(-8)^(1/3)", "-2", "unknown")]
    // 0 cannot be told from a small number, so the root of it stays a letter.
    [InlineData("sqrt(pi - pi)", "0", "unknown")]
    public void WhereTheRulesForPowersEnd(string left, string right, string status) => Assert.Equal(status, Check(left, right));

    [Theory]
    // Two of them are a sum.
    [InlineData("sin(1)^2 + cos(1)^2", "1")]
    [InlineData("2sin(1)*sin(2)", "cos(1) - cos(3)")]
    [InlineData("2cos(1)*cos(2)", "cos(1) + cos(3)")]
    [InlineData("2sin(1)*cos(2)", "sin(3) - sin(1)")]
    [InlineData("2cos(1)*sin(2)", "sin(3) + sin(1)")]
    [InlineData("sin(pi^2 + e)", "sin(pi^2)*cos(e) + cos(pi^2)*sin(e)")]
    [InlineData("cos(pi^2 + e)", "cos(pi^2)*cos(e) - sin(pi^2)*sin(e)")]
    [InlineData("sin(2)/cos(1)", "2sin(1)")]
    [InlineData("4sin(1)^3", "3sin(1) - sin(3)")]
    [InlineData("exp(sin(1)^2)*exp(cos(1)^2)", "e")]
    [InlineData("exp(1/3)*sin(1)*exp(2/3)*cos(1)*pi", "e*pi*sin(2)/2")]
    [InlineData("2^(1/3)*sin(1)*2^(2/3)*cos(1)*pi", "pi*sin(2)")]
    // An angle and the opposite one.
    [InlineData("sin(-1)", "-sin(1)")]
    [InlineData("cos(1 - ln(2))", "cos(ln(2) - 1)")]
    [InlineData("sin(pi^2 - e)*pi", "-pi*sin(e - pi^2)")]
    // k pi/12, for each k from 0 to 6, and then once around.
    [InlineData("sin(0*pi)", "0")]
    [InlineData("sin(pi/12)", "(sqrt(6) - sqrt(2))/4")]
    [InlineData("sin(pi/6)", "1/2")]
    [InlineData("sin(pi/4)", "sqrt(2)/2")]
    [InlineData("sin(pi/3)", "sqrt(3)/2")]
    [InlineData("sin(5pi/12)", "(sqrt(6) + sqrt(2))/4")]
    [InlineData("sin(pi/2)", "1")]
    [InlineData("sin(2pi/3)", "sqrt(3)/2")]
    [InlineData("sin(pi)", "0")]
    [InlineData("sin(7pi/6)", "-1/2")]
    [InlineData("sin(-7pi/4)", "sqrt(2)/2")]
    [InlineData("sin(1000001pi/2)", "1")]
    [InlineData("cos(0*pi)", "1")]
    [InlineData("cos(pi/3)", "1/2")]
    [InlineData("cos(2pi/3)", "-1/2")]
    [InlineData("cos(pi)", "-1")]
    [InlineData("cos(-17pi/6)", "-sqrt(3)/2")]
    // An angle with such a part.
    [InlineData("sin(1 + pi/3)", "sin(1)/2 + sqrt(3)*cos(1)/2")]
    [InlineData("cos(1 + pi/3)", "cos(1)/2 - sqrt(3)*sin(1)/2")]
    [InlineData("cos(pi/2 - 1)", "sin(1)")]
    [InlineData("sin(1/pi + pi/2)", "cos(1/pi)")]
    [InlineData("sin((1 - pi^2)/(2pi))", "-cos(1/(2pi))")]
    [InlineData("sin((1 + pi)*pi/(1 + pi))", "0")]
    [InlineData("sin(sqrt(2)*sqrt(3))*pi", "pi*sin(sqrt(6))")]
    // Other fractions of pi.
    [InlineData("sin(3pi/7)", "sin(4pi/7)")]
    [InlineData("sin(5pi/7)", "cos(3pi/14)")]
    [InlineData("sin(pi/8)", "cos(3pi/8)")]
    [InlineData("sin(pi/24)", "cos(11pi/24)")]
    [InlineData("sin(pi/8)^2", "(2 - sqrt(2))/4")]
    [InlineData("sin(pi/9) + sin(2pi/9)", "sin(4pi/9)")]
    [InlineData("8cos(pi/9)^3 - 6cos(pi/9)", "1")]
    public void RulesForSinAndCos(string left, string right) => Assert.Equal("proved", Check(left, right));

    // What would be equal with one sign or one function changed, hidden behind 10^(-99), so that only algebra could show it.
    [Theory]
    [InlineData("2sin(1)*sin(2)", "cos(1) + cos(3)")]
    [InlineData("2sin(1)*cos(2)", "sin(3) + sin(1)")]
    [InlineData("sin(1)^2", "1 + cos(1)^2")]
    [InlineData("sin(1)", "cos(1)")]
    [InlineData("sin(-1)", "sin(1)")]
    [InlineData("sin(1 + pi)", "sin(1)")]
    [InlineData("sin(1 + pi/2)", "-cos(1)")]
    [InlineData("cos(1 + pi/2)", "sin(1)")]
    [InlineData("sin(pi/7)", "sin(2pi/7)")]
    [InlineData("pi*exp(1/3)*sin(1)", "ln(3)*exp(1/3)*sin(1)")]
    [InlineData("exp(1/3)*sin(1)", "exp(1/2)*sin(1)")]
    [InlineData("exp(1/3)*sin(1)", "exp(1/3)*sin(2)")]
    [InlineData("sin(1/pi)", "sin(2/pi)")]
    [InlineData("sin(1/pi)", "sin(1/pi^2)")]
    [InlineData("sin(sqrt(2))", "sin(sqrt(2) + 10^(-99)*sqrt(3))")]
    public void NearlyRulesForSinAndCos(string left, string right) => Assert.Equal("refuted", Check($"1 + 10^(-99)*({left})", $"1 + 10^(-99)*({right})"));

    // x = e^(1/2^30), and that times itself 30 times over is e. There are 2^30 parts, but only 30 different ones.
    [Fact] public void LnOfAPartThatOccursOften() => Assert.Equal(Sign.Zero, Decide.SignOf(Ln(Enumerable.Range(0, 30).Aggregate(Exp(new Rational(1, 1 << 30)), (x, _) => x * x)) - 1));

    // The same functions inside each other, 20 deep, with their arguments in another order.
    [Fact] public void FunctionsInsideEachOther() => Assert.Equal("proved", Check(string.Concat(Enumerable.Repeat("ln(1+", 20)) + "pi" + new string(')', 20), string.Concat(Enumerable.Repeat("ln(", 20)) + "pi" + string.Concat(Enumerable.Repeat("+1)", 20))));

    // Its coefficients have parts that occur very often. Counted each time, this would never end.
    [Fact] public void CoefficientsWithPartsInCommon() => Assert.Equal("proved", Check("(pi+sqrt(2)+sqrt(3))^26", "(sqrt(3)+pi+sqrt(2))^26"));

    // x times itself, that times itself, and so on: 2^60 parts, but only 60 different ones.
    [Fact] public void ARootOfAPartThatOccursOften() => Is(Sign.Zero, Sqrt(Enumerable.Range(0, 60).Aggregate((Term)1, (x, _) => x * x)) - 1);

    // This is (pi/3)^1024, and a power above 1000 is not read. Then each sine of a sum with it gets a letter of its own.
    private static readonly Term Unread = Enumerable.Range(0, 10).Aggregate(Pi / 3, (x, _) => x * x);

    // Each new letter is compared with all others. With 500 letters that is too much work, and then nothing is shown, not even that pi is pi.
    [Fact] public void TooManyLetters() => Is(Sign.Unknown, Enumerable.Range(1, 500).Aggregate(Pi - Pi, (sum, k) => sum + 0 * Sin(Unread + k)));

    [Fact] public void NotTooManyLetters() => Is(Sign.Zero, Enumerable.Range(1, 100).Aggregate(Pi - Pi, (sum, k) => sum + 0 * Sin(Unread + k)));

    // Every x is the one before with 250 zeros added, so the last is nested 15,000 deep, but its enclosure is known from the ones before.
    // In each sine the first part is not read, and so the x beside it is not looked at before the end.
    [Fact] public void APartThatIsNestedTooDeeplyAndKnownInParts()
    {
        var (x, sum) = (Pi, (Term)0);
        for (var k = 0; k < 60; k++)
        {
            x = Enumerable.Range(0, 250).Aggregate(x, (y, _) => y + 0);
            sum += Sin(Unread + x);
        }
        var sign = Sign.Zero;
        var thread = new Thread(() => sign = Decide.SignOf(0 * sum + 0 * x + (Sin(1) - Sin(1))), 1536 * 1024);
        thread.Start();
        thread.Join();
        Assert.Equal(Sign.Unknown, sign);
    }

    // The deepest part is the number 1. The stack is filled so far that there is just no room to look whether it has a letter. It was taken for a function then.
    [Fact] public void TheDeepestPartHasNoRoomOnTheStack()
    {
        const int Stack = 1024 * 1024;
        var x = Enumerable.Range(0, 300).Aggregate(1 + Pi, (y, _) => y + 0);
        var term = x - x;
        // The compiler can make the frames smaller while this runs, so it is done more than once.
        for (var round = 0; round < 3; round++)
        {
            var (enough, tooMuch) = (0, Stack - 140_000);
            while (tooMuch - enough > 16)
            {
                var filled = (enough + tooMuch) / 2;
                if (IsShown(filled)) enough = filled;
                else tooMuch = filled;
            }
            Assert.True(enough > 0);
        }

        bool IsShown(int filled)
        {
            var shown = false;
            Exception? thrown = null;
            var thread = new Thread(() =>
            {
                Span<byte> used = stackalloc byte[filled];
                used[0] = 1;
                try { shown = Algebra.ShowsZero(term); }
                catch (Exception e) { thrown = e; }
            }, Stack);
            thread.Start();
            thread.Join();
            Assert.Null(thrown);
            return shown;
        }
    }

    private static void Is(Sign expected, Term term) => Assert.Equal(expected, Decide.SignOf(term));

    // The same limit for powers of e, as each new one is compared with all others too.
    [Fact] public void TooManyPowersOfE() => Is(Sign.Unknown, Enumerable.Range(1, 300).Aggregate(Pi - Pi, (sum, k) => sum + 0 * Exp(new Rational(k, 7))));
    [Fact] public void NotTooManyPowersOfE() => Is(Sign.Zero, Enumerable.Range(1, 100).Aggregate(Pi - Pi, (sum, k) => sum + 0 * Exp(new Rational(k, 7))));

    // c is ln(ln(10007)) to 38 decimal places, so e^c - ln(10007) is close to 0 but not 0.
    // With 3999 letters before it, ln(10007) once had the same letter as e^c, and then this was shown to be 0.
    [Fact] public void ManyLettersAndAPowerOfE()
    {
        var c = new Rational(System.Numerics.BigInteger.Parse("2220402778428099488647850123390556629938"), System.Numerics.BigInteger.Pow(10, 39));
        foreach (var many in new[] { 3997, 3998, 3999 })
        {
            // Added in pairs, and those in pairs, so that it is not nested deeply.
            var terms = Enumerable.Range(0, many).Select(k => Sin(Unread + k)).ToList();
            while (terms.Count > 1) terms = terms.Chunk(2).Select(pair => pair.Aggregate((a, b) => a + b)).ToList();
            Assert.NotEqual(Sign.Zero, Decide.SignOf(-1 * Exp(c) + Ln(1) * terms[0] + Ln(10007)));
        }
    }

    // Work is counted by the length of the fractions. Without that, this one took minutes with 250 digits.
    [Fact] public void LongFractions()
    {
        Assert.Equal("proved", Check("(pi + 1/3)^40", "((pi + 1/3)^20)^2"));
        Assert.Equal("unknown", Check($"(pi + 1/{new string('7', 250)})^90 - pi", $"((pi + 1/{new string('7', 250)})^45)^2 - pi"));
    }

    // The same sum of 11 roots in every coefficient. That is too many for the bound, so in each of them the roots become letters.
    [Fact] public void ManyRootsInEachCoefficient()
    {
        var roots = new[] { 2, 3, 5, 7, 11, 13, 17, 19, 23, 29, 31 }.Select(n => $"sqrt({n})").ToArray();
        Assert.Equal("proved", Check($"({string.Join("+", roots)})*(1 + pi)^20", $"({string.Join("+", roots.Reverse())})*(1 + pi)^20"));
    }

    // pi^101 is too long a product, and so a product of two powers of e once had to know itself first. That took all of a small stack.
    [Fact] public void AProductOfPowersThatNeedsItself()
        => OnAStackOf(1024, () => Assert.NotEqual("refuted", Check("exp(10^(-50)*pi*pi^(301/3)+(2+exp(10^(-50)*pi*pi^(301/3)/2))^(7/3))/exp((2+exp(10^(-50)*pi*pi^(301/3)/2))^(7/3))", "exp(10^(-50)*pi*pi^(301/3))")));

    [Fact] public void AProductOfSinesThatNeedsItself()
        => OnAStackOf(1024, () => Assert.NotEqual("refuted", Check("exp(sin(10^(-50)*pi*pi^(301/3))^(4/3))/exp(sin(10^(-50)*pi*pi^(301/3))^(4/3))+sin((4*10^(-50)*pi*pi^(301/3)+sin(3*10^(-50)*pi*pi^(301/3))*sin(10^(-50)*pi*pi^(301/3))^(4/3)))*cos((sin(3*10^(-50)*pi*pi^(301/3))*sin(10^(-50)*pi*pi^(301/3))^(4/3))) - cos((4*10^(-50)*pi*pi^(301/3)+sin(3*10^(-50)*pi*pi^(301/3))*sin(10^(-50)*pi*pi^(301/3))^(4/3)))*sin((sin(3*10^(-50)*pi*pi^(301/3))*sin(10^(-50)*pi*pi^(301/3))^(4/3)))", "1+sin(4*10^(-50)*pi*pi^(301/3))")));

    internal static void OnAStackOf(int kilobytes, Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() => { try { action(); } catch (Exception e) { failure = e; } }, kilobytes * 1024);
        thread.Start();
        thread.Join();
        if (failure is not null) throw failure;
    }

    [Fact] public void TooMuchWork() { var text = "(" + string.Join("+", Enumerable.Range(2, 20).Select(n => $"ln({n})")) + ")^20"; Assert.Equal("unknown", Check(text + " - pi", "-pi + " + text)); }

    // Two numbers without a bound of their own, and without a letter: these must not send the question round in circles.
    [Fact] public void AFractionThatIsTooLongForTheBound() => Assert.NotEqual(Sign.Zero, Decide.SignOf(Enumerable.Range(0, 15).Aggregate((Term)new Rational(1, 3), (x, _) => x * x) + new Rational(1, 7)));
    [Fact] public void ADifferenceOfLongFractions()
    {
        var x = Enumerable.Range(0, 14).Aggregate((Term)new Rational(1, 3), (y, _) => y * y);
        Assert.Contains(Decide.SignOf(x - x), new[] { Sign.Unknown, Sign.Zero });
    }
}
