//
// Copyright (c) 2019-2026 Angouri.
// AngouriMath is licensed under MIT.
// Details: https://github.com/asc-community/AngouriMath/blob/master/LICENSE.md.
// Website: https://am.angouri.org.
//


using System.Diagnostics;
using System.Text;
using AngouriMath;
using AngouriMath.Checking;
using AngouriMath.Core;
using AngouriMath.Extensions;
using CasBench;
using Harness;
using KnownRoots;

namespace KernelCheck
{
    /// <summary>
    /// Asks the engine for the integrals, the simplifications and the solutions of CasBench, for the integrals from a to b of the unit tests, for the roots of RootCheck's products, and for
    /// some with letters, over the real numbers, and lets the proof kernel check the answers. The equations are asked over the complex numbers too. A refuted answer fails the run. What is proved is a list, and a change of it
    /// fails the run too: https://github.com/asc-community/AngouriMath/issues/2766
    /// </summary>
    static class Program
    {
        private static readonly TimeSpan Budget = TimeSpan.FromSeconds(60);
        private const string Product = "product of known factors", Definite = "integral from a to b";

        private static IEnumerable<(Problem Problem, Domain Domain)> Questions()
            => Problems().Select(problem => (problem, Domain.Real)).Concat(Problems().Where(problem => problem.Op == Op.Solve).Select(problem => (problem, Domain.Complex)));

        private static IEnumerable<Problem> Problems() =>
        [
            .. Corpus.All.Where(problem => problem.Op is Op.Integrate or Op.Simplify or Op.Solve),
            // The first ones are those of the plan, some with a pole, and other special cases. The last ones have letters. All others are from the unit tests, but for the slowest.
            .. File.ReadLines(Path.Combine(AppContext.BaseDirectory, "definite-integrals.tsv")).Select(line => line.Split('\t')).Select(parts => new Problem(Definite, Op.Integrate, $"integral({parts[0]}, x, {parts[1]}, {parts[2]})")),
            .. WithLetters.Select(equation => new Problem("letters", Op.Solve, equation)),
            .. WithOtherRoots.Select(equation => new Problem("other roots", Op.Solve, equation)),
            // As a product, and written out: the solver has to find the factors then.
            .. Factors.Combinations().Select(one => string.Join(" * ", one.Select(index => Factors.Pool[index].Text)))
                .SelectMany(product => new[] { product, product.ToEntity().Expand().Stringize() }).Select(p => new Problem(Product, Op.Solve, p + " = 0"))
        ];

        private static readonly string[] WithLetters =
        [
            "a * x = b", "a * x + b = c * x + d", "x / a = b", "a * (x ^ 2 - 3) = 0", "x ^ 2 = a", "x ^ 2 = a ^ 2", "x ^ 2 = a * b", "a * x ^ 2 = b", "x ^ 2 = a ^ 2 + b ^ 2", "x ^ 2 + b * x + c = 0",
            "a * x ^ 2 + b * x + c = 0", "x ^ 2 - 2 * a * x + a ^ 2 - b ^ 2 = 0", "x ^ 2 + a ^ 2 = 0", "x ^ 2 + a ^ 2 + 1 = 0", "(x - a) * (x - b) * (x - c) = 0", "(x ^ 2 - a) * (x ^ 2 - b) = 0",
            "x ^ 3 = a", "x ^ 4 = a", "x ^ 4 + b * x ^ 2 + c = 0", "x ^ 5 - x - a = 0"
        ];

        // Their roots are rounded, or are not a + b sqrt(c).
        private static readonly string[] WithOtherRoots = ["x ^ 5 - x - 1 = 0", "(x ^ 2 + 1) * (x ^ 5 - x - 1) = 0", "x ^ 3 = 2", "x ^ 3 - x - 1 = 0", "x ^ 3 - 3 * x + 1 = 0", "x ^ 4 + 1 = 0", "x ^ 4 + x + 1 = 0", "x ^ 4 - 10 * x ^ 2 + 1 = 0"];

        private sealed record Row(Problem Problem, Domain Domain, string Answer, Checked Result, long EngineMs, long KernelMs)
        {
            public string Question => $"{Problem.Op switch { Op.Integrate => Problem.Category == Definite ? Definite : "integral", Op.Simplify => "simplify", _ => Solve(Domain) }}\t{Baseline.Field(Problem.Input)}";
            // What is left out names parts of the answer, and is in the report only: the list is not about how an answer is written.
            public string Finding => $"{Question}\t{Result.Status}\t{Baseline.Field(Result.Reason)}";
        }

        private static string Solve(Domain domain) => domain == Domain.Real ? "solve" : "solve over the complex numbers";

        static int Main()
        {
            var (rows, unmeasured) = (new List<Row>(), new List<string>());
            foreach (var (problem, domain) in Questions())
            {
                var row = new Row(problem, domain, "", null, 0, 0);
                if (Run(problem, domain) is { } measured) rows.Add(row = measured);
                else unmeasured.Add(row.Question);
                Console.Error.WriteLine($"{row.Result?.Status.ToString() ?? "Timeout",-16} {domain} {problem.Input}");
            }

            Report(rows, unmeasured);
            var refuted = rows.Where(row => row.Result.Status == CheckStatus.Refuted).ToList();
            foreach (var row in refuted) Console.WriteLine($"REFUTED  {row.Problem.Input}  =>  {row.Answer}: {row.Result.Reason}");
            var list = Baseline.Check("kernelcheck-baseline.tsv", "What the kernel says about the engine's answers: the problem, the status, and why it is not proved.",
                // Of the many products and integrals from a to b only those that are not proved, and how many are.
                rows.Where(row => row.Problem.Category is not (Product or Definite) || row.Result.Status != CheckStatus.Proved).Select(row => row.Finding)
                    .Append($"{Definite}\t{CheckStatus.Proved}\t{rows.Count(row => row.Problem.Category == Definite && row.Result.Status == CheckStatus.Proved)}")
                    .Concat(new[] { Domain.Real, Domain.Complex }.Select(domain => $"{Solve(domain)}\t{Product}\t{CheckStatus.Proved}\t{rows.Count(row => row.Domain == domain && row.Problem.Category == Product && row.Result.Status == CheckStatus.Proved)}")), line => unmeasured.Any(question => line.StartsWith(question + "\t", StringComparison.Ordinal)));
            return refuted.Count > 0 ? 1 : list;
        }

        // On its own thread, as a problem can take too long. .NET cannot stop a thread, so it is left alone then. An exception is not caught: it ends the run.
        private static Row Run(Problem problem, Domain domain)
        {
            Row row = null;
            var thread = new Thread(() => row = Ask(problem, domain), 64 * 1024 * 1024) { IsBackground = true };
            thread.Start();
            return thread.Join(Budget) ? row : null;
        }

        private static Row Ask(Problem problem, Domain domain)
        {
            // The claims of the kernel are about real numbers, but for those about the roots of polynomials.
            using var over = MathS.Settings.Codomain.Set(domain);
            var question = problem.Input.ToEntity();
            if (question is Entity.Integralf { Expression: var f, Range: var (from, to) }) return AskDefinite(problem, f, from, to);
            var clock = Stopwatch.StartNew();
            var answer = problem.Op switch { Op.Integrate => question.Integrate(problem.Variable), Op.Simplify => question.Simplify(), _ => question.Solve(problem.Variable) };
            var engine = clock.ElapsedMilliseconds;
            clock.Restart();
            var result = problem.Op switch
            {
                Op.Integrate => AnswerCheck.IsAntiderivative(answer, question, problem.Variable),
                Op.Simplify => AnswerCheck.AreEqual(question, answer),
                _ when domain == Domain.Real => AnswerCheck.AreAllRealRoots(question, problem.Variable, answer),
                _ => AnswerCheck.AreAllComplexRoots(question, problem.Variable, answer)
            };
            return new Row(problem, domain, answer.Stringize(), result, engine, clock.ElapsedMilliseconds);
        }

        private static Row AskDefinite(Problem problem, Entity f, Entity from, Entity to)
        {
            var clock = Stopwatch.StartNew();
            var answer = f.Integrate(problem.Variable, from, to);
            var engine = clock.ElapsedMilliseconds;
            clock.Restart();
            var result = AnswerCheck.IsDefiniteIntegral(f, problem.Variable, from, to, answer);
            return new Row(problem, Domain.Real, answer.Stringize(), result, engine, clock.ElapsedMilliseconds);
        }

        private static void Report(List<Row> rows, List<string> unmeasured)
        {
            var text = new StringBuilder($"# The engine's answers, checked by the kernel\n\nMeasured against {Harness.Measured.Commit()}.\n\n");
            foreach (var kind in rows.GroupBy(row => (row.Problem.Op, row.Domain, IsDefinite: row.Problem.Category == Definite)))
            {
                text.Append($"## {kind.Key.Op}{(kind.Key.IsDefinite ? " from a to b" : "")}, over {(kind.Key.Domain == Domain.Real ? "the real numbers" : "the complex numbers")}: {kind.Count()} answers\n\n");
                foreach (var status in kind.GroupBy(row => row.Result.Status).OrderByDescending(status => status.Key)) text.Append($"- {status.Key}: {status.Count()}\n");
                text.Append($"\nEngine {kind.Sum(row => row.EngineMs)} ms, kernel {kind.Sum(row => row.KernelMs)} ms.\n\n");
                foreach (var row in kind)
                {
                    text.Append($"- `{row.Problem.Input}` gives `{row.Answer}`: **{row.Result.Status}**. {row.Result.Claim}{(row.Result.Reason == "" ? "" : $" ({row.Result.Reason})")}\n");
                    foreach (var part in row.Result.LeftOut) text.Append($"  - left out: {part}\n");
                }
                text.Append('\n');
            }
            foreach (var question in unmeasured) text.Append($"- no answer in {Budget.TotalSeconds:0} s: {question}\n");
            var path = Reports.PathFor("kernelcheck.md");
            File.WriteAllText(path, text.ToString());
            Console.WriteLine($"Report: {path}");
            foreach (var status in rows.GroupBy(row => row.Result.Status).OrderByDescending(status => status.Key)) Console.WriteLine($"{status.Key,-16} {status.Count()}");
        }
    }
}
