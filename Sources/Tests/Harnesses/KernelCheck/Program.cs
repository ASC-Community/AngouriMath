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

namespace KernelCheck
{
    /// <summary>
    /// Asks the engine for the integrals and the simplifications of CasBench, over the real numbers, and lets the
    /// proof kernel check the answers. A refuted answer fails the run. What is proved is a list, and a change of it
    /// fails the run too: https://github.com/asc-community/AngouriMath/issues/2766
    /// </summary>
    static class Program
    {
        private static readonly TimeSpan Budget = TimeSpan.FromSeconds(60);

        private sealed record Row(Problem Problem, string Answer, Checked Result, long EngineMs, long KernelMs)
        {
            public string Question => $"{(Problem.Op == Op.Integrate ? "integral" : "simplify")}\t{Baseline.Field(Problem.Input)}";
            // What is left out names parts of the answer, and is in the report only: the list is not about how an answer is written.
            public string Finding => $"{Question}\t{Result.Status}\t{Baseline.Field(Result.Reason)}";
        }

        static int Main()
        {
            var (rows, unmeasured) = (new List<Row>(), new List<string>());
            foreach (var problem in Corpus.All.Where(problem => problem.Op is Op.Integrate or Op.Simplify))
            {
                var row = new Row(problem, "", null, 0, 0);
                if (Run(problem) is { } measured) rows.Add(row = measured);
                else unmeasured.Add(row.Question);
                Console.Error.WriteLine($"{row.Result?.Status.ToString() ?? "Timeout",-16} {problem.Input}");
            }

            Report(rows, unmeasured);
            var refuted = rows.Where(row => row.Result.Status == CheckStatus.Refuted).ToList();
            foreach (var row in refuted) Console.WriteLine($"REFUTED  {row.Problem.Input}  =>  {row.Answer}: {row.Result.Reason}");
            var list = Baseline.Check("kernelcheck-baseline.tsv", "What the kernel says about the engine's answers: the problem, the status, and why it is not proved.",
                rows.Select(row => row.Finding), line => unmeasured.Any(question => line.StartsWith(question + "\t", StringComparison.Ordinal)));
            return refuted.Count > 0 ? 1 : list;
        }

        // On its own thread, as a problem can take too long. .NET cannot stop a thread, so it is left alone then. An exception is not caught: it ends the run.
        private static Row Run(Problem problem)
        {
            Row row = null;
            var thread = new Thread(() => row = Ask(problem), 64 * 1024 * 1024) { IsBackground = true };
            thread.Start();
            return thread.Join(Budget) ? row : null;
        }

        private static Row Ask(Problem problem)
        {
            // The claims of the kernel are about real numbers.
            using var overTheReals = MathS.Settings.Codomain.Set(Domain.Real);
            var question = problem.Input.ToEntity();
            var clock = Stopwatch.StartNew();
            var answer = problem.Op == Op.Integrate ? question.Integrate(problem.Variable) : question.Simplify();
            var engine = clock.ElapsedMilliseconds;
            clock.Restart();
            var result = problem.Op == Op.Integrate ? AnswerCheck.IsAntiderivative(answer, question, problem.Variable) : AnswerCheck.AreEqual(question, answer);
            return new Row(problem, answer.Stringize(), result, engine, clock.ElapsedMilliseconds);
        }

        private static void Report(List<Row> rows, List<string> unmeasured)
        {
            var text = new StringBuilder($"# The engine's answers, checked by the kernel\n\nMeasured against {Harness.Measured.Commit()}.\n\n");
            foreach (var kind in rows.GroupBy(row => row.Problem.Op))
            {
                text.Append($"## {kind.Key}: {kind.Count()} answers\n\n");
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
