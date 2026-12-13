using System.Diagnostics;
using System.Globalization;
using Kmila.TestKit.Cases;
using Kmila.TestKit.Runners;

namespace SimulatorBench.Tools;

/// <summary>
/// Kmila's own cost per case (no reference simulator): wall time and bytes allocated by the
/// in-process run of the author's testbench, after one warm-up pass, as the median of
/// <c>repeat</c> passes. Written as a TSV (<c>--out</c>) or checked against one (<c>--check</c>):
/// a case slower or heavier than the base by more than the tolerance is listed with both values.
/// </summary>
/// <remarks>
/// Time is measured with tiered compilation off (v3.2.8 P): with tiers, most of a 149-case pass runs
/// tier-0 code and the same tree measured 929–1437 ms; fully optimized code from the first call makes
/// passes comparable between stages. When the process was not started that way, <c>perf</c> starts
/// itself again with <c>DOTNET_TieredCompilation=0</c> (<c>--tiered</c> measures with tiers, as before).
/// </remarks>
public static class PerfProbe
{
    /// <summary>One case's median cost.</summary>
    public sealed record Sample(string Key, double Ms, long Bytes);

    /// <summary>The variable that turns tiered compilation off for the measuring process.</summary>
    public const string TieringVariable = "DOTNET_TieredCompilation";

    /// <summary>
    /// True when this process must measure in a child started with tiered compilation off: it was not started that
    /// way and <paramref name="tiered"/> (<c>--tiered</c>) was not asked for.
    /// </summary>
    public static bool NeedsUntieredChild(bool tiered) => !tiered && Environment.GetEnvironmentVariable(TieringVariable) != "0";

    /// <summary>
    /// Runs this same command again in a child process with tiered compilation off, forwarding its output and exit code.
    /// </summary>
    /// <exception cref="InvalidOperationException">The child cannot be started (the path of this process is unknown).</exception>
    public static async Task<int> RunUntieredAsync(string[] args)
    {
        string host = Environment.ProcessPath
            ?? throw new InvalidOperationException("perf: the path of this process is unknown, so it cannot start itself with tiered compilation off; set DOTNET_TieredCompilation=0 and run it again");
        var start = new ProcessStartInfo(host) { UseShellExecute = false };
        // Under `dotnet SimulatorBench.dll`, the host is dotnet and the first argument is the assembly.
        if (Path.GetFileNameWithoutExtension(host).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            start.ArgumentList.Add(typeof(PerfProbe).Assembly.Location);
        foreach (var a in args) start.ArgumentList.Add(a);
        start.Environment[TieringVariable] = "0";
        Console.WriteLine($"[perf] measuring with tiered compilation off ({TieringVariable}=0; --tiered measures with tiers)");
        using var child = Process.Start(start)
            ?? throw new InvalidOperationException($"perf: could not start {host} again with {TieringVariable}=0");
        await child.WaitForExitAsync();
        return child.ExitCode;
    }

    public static async Task<int> RunAsync(string casesRoot, string? only, int repeat, string? outPath, string? checkPath, double tolerance)
    {
        var cases = CaseLoader.FindAll(casesRoot)
            .Where(c => c.Spec.SkipReason == null && (only == null || c.Spec.Id.Contains(only, StringComparison.OrdinalIgnoreCase)))
            .ToList();
        if (cases.Count == 0)
        {
            Console.Error.WriteLine($"[perf] no case under {casesRoot}{(only != null ? $" matches --only {only}" : "")}");
            return 2;
        }
        var kmila = new InProcessKmilaRunner();
        var runs = new Dictionary<string, List<(double Ms, long Bytes)>>(StringComparer.Ordinal);
        for (int pass = 0; pass <= repeat; pass++)   // pass 0 warms the JIT and is discarded
        {
            foreach (var c in cases)
                foreach (var lang in c.Variants.Languages)
                {
                    var v = c.Variants.For(lang)!;
                    var sources = CaseSimulation.Read(v.SourcePaths);
                    var request = CaseSimulation.Request(c.Spec, v);
                    long before = GC.GetTotalAllocatedBytes(precise: true);
                    var sw = Stopwatch.StartNew();
                    await kmila.RunAsync(sources, request);
                    sw.Stop();
                    long bytes = GC.GetTotalAllocatedBytes(precise: true) - before;
                    if (pass == 0) continue;
                    string key = $"{c.Spec.Id}/{lang.Id}";
                    if (!runs.TryGetValue(key, out var list)) runs[key] = list = [];
                    list.Add((sw.Elapsed.TotalMilliseconds, bytes));
                }
            if (pass > 0) Console.WriteLine($"[perf] pass {pass}/{repeat} done");
        }
        var samples = runs.Select(kv => new Sample(kv.Key,
                Median(kv.Value.Select(r => r.Ms)), (long)Median(kv.Value.Select(r => (double)r.Bytes))))
            .OrderBy(s => s.Key, StringComparer.Ordinal).ToList();
        PrintSummary("current", samples);
        if (outPath != null)
        {
            if (File.Exists(outPath)) { Console.Error.WriteLine($"[perf] {outPath} exists — a base is never overwritten"); return 2; }
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath))!);
            File.WriteAllText(outPath, Format(samples));
            Console.WriteLine($"[perf] wrote {samples.Count} cases to {outPath}");
        }
        return checkPath == null ? 0 : Check(Parse(File.ReadAllText(checkPath)), samples, tolerance, checkPath);
    }

    private static int Check(IReadOnlyList<Sample> baseline, IReadOnlyList<Sample> current, double tolerance, string checkPath)
    {
        PrintSummary("base", baseline);
        var byKey = baseline.ToDictionary(s => s.Key, StringComparer.Ordinal);
        double baseMs = baseline.Sum(s => s.Ms), curMs = current.Sum(s => s.Ms);
        long baseBytes = baseline.Sum(s => s.Bytes), curBytes = current.Sum(s => s.Bytes);
        Console.WriteLine($"[perf] total time  {baseMs,10:F0} ms → {curMs,10:F0} ms  ({Ratio(curMs, baseMs)})");
        Console.WriteLine($"[perf] total bytes {baseBytes / 1048576.0,10:F1} MB → {curBytes / 1048576.0,10:F1} MB  ({Ratio(curBytes, baseBytes)})");
        var worse = current.Where(s => byKey.TryGetValue(s.Key, out var b) && s.Bytes > b.Bytes * (1 + tolerance))
            .Select(s => $"  bytes {s.Key}: {byKey[s.Key].Bytes / 1048576.0:F2} MB → {s.Bytes / 1048576.0:F2} MB")
            .ToList();
        foreach (var w in worse) Console.WriteLine(w);
        foreach (var k in current.Select(s => s.Key).Except(byKey.Keys)) Console.WriteLine($"  new case (not in base): {k}");
        foreach (var k in byKey.Keys.Except(current.Select(s => s.Key))) Console.WriteLine($"  missing case (in base only): {k}");
        // Per-case time is noisy (tens of ms); the gate is the total time and the bytes, which are stable.
        bool slower = curMs > baseMs * (1 + tolerance), heavier = curBytes > baseBytes * (1 + tolerance);
        Console.WriteLine(slower || heavier
            ? $"[perf] WORSE than {checkPath} beyond the {tolerance:P0} tolerance ({(slower ? "time" : "")}{(slower && heavier ? ", " : "")}{(heavier ? "bytes" : "")})"
            : $"[perf] within the {tolerance:P0} tolerance of {checkPath}");
        return slower || heavier ? 1 : 0;
    }

    private static void PrintSummary(string tag, IReadOnlyList<Sample> s)
    {
        var ms = s.Select(x => x.Ms).OrderBy(x => x).ToList();
        Console.WriteLine($"[perf] {tag}: {s.Count} cases, {ms.Sum():F0} ms, p50 {Pct(ms, 0.50):F1} / p95 {Pct(ms, 0.95):F1} / max {ms.LastOrDefault():F1} ms, {s.Sum(x => x.Bytes) / 1048576.0:F1} MB allocated");
    }

    private static string Ratio(double cur, double b) => b <= 0 ? "n/a" : $"{(cur / b - 1):+0.0%;-0.0%}";
    private static double Pct(List<double> sorted, double p) => sorted.Count == 0 ? 0 : sorted[Math.Min(sorted.Count - 1, (int)(p * sorted.Count))];
    private static double Median(IEnumerable<double> xs) { var a = xs.OrderBy(x => x).ToArray(); return a.Length == 0 ? 0 : a[a.Length / 2]; }

    private static string Format(IEnumerable<Sample> samples) =>
        "# case\tms\tbytes\n" + string.Concat(samples.Select(s => $"{s.Key}\t{s.Ms.ToString("F2", CultureInfo.InvariantCulture)}\t{s.Bytes}\n"));

    private static List<Sample> Parse(string text) =>
        text.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Where(l => !l.StartsWith('#'))
            .Select(l => l.Split('\t'))
            .Select(p => new Sample(p[0], double.Parse(p[1], CultureInfo.InvariantCulture), long.Parse(p[2], CultureInfo.InvariantCulture)))
            .ToList();
}
