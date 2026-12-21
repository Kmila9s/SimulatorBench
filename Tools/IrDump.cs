using Kmila.Frontend;
using Kmila.TestKit;
using Kmila.TestKit.Shape;

namespace SimulatorBench.Tools;

/// <summary>
/// The public IR of every design of the corpus (<see cref="ShapeSnapshot.Corpus"/> and the synthesis fixtures) as
/// canonical text (<see cref="IrCanon"/>), hashed per design (v3.3.1 0): a refactor of the IR that keeps what it
/// describes leaves every hash as it was. <c>--check</c> lists each design that differs and, with
/// <c>--baseline-dump</c>, the first lines that differ; <c>--dump</c> writes the texts to compare by hand.
/// </summary>
public static class IrDump
{
    /// <summary>Runs the dump: prints, writes, dumps or checks it.</summary>
    public static int Run(string benchRoot, string? only, string? check, string? write, string? dump, string? baselineDump)
    {
        var hashes = new SortedDictionary<string, string>(StringComparer.Ordinal);
        var texts = new Dictionary<string, string>(StringComparer.Ordinal);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        foreach (var item in ShapeSnapshot.Corpus(benchRoot).Concat(ShapeSnapshot.SynthesisFixtures(benchRoot)))
        {
            if (only != null && !item.Key.Contains(only, StringComparison.OrdinalIgnoreCase)) continue;
            string text;
            try
            {
                var design = Frontends.ForSources(item.Files).LoadDesign(new DesignRequest
                {
                    Files = item.Files, Entry = item.Entry, EntryIsExplicit = item.Entry is not null,
                });
                design.ThrowIfFailed();
                text = string.Concat(design.Units.Select(u => IrCanon.Of(u.Design)));
            }
            catch (Exception e)
            {
                // A design that does not load is recorded with its error: loading it later shows as a difference.
                text = $"error: {e.GetType().Name}: {e.Message.Split('\n')[0].Trim()}\n";
            }
            hashes[item.Key] = GoldenHashes.Of(text);
            texts[item.Key] = text;
            if (dump != null)
            {
                var path = Path.Combine(dump, item.Key.Replace(':', '_') + ".ir.txt");
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path, text);
            }
        }
        Console.WriteLine($"[irdump] {hashes.Count} designs in {sw.Elapsed.TotalSeconds:0.0} s");

        if (write != null)
        {
            if (File.Exists(write)) { Console.Error.WriteLine($"[irdump] {write} exists — a baseline is never overwritten"); return 2; }
            File.WriteAllText(write, GoldenHashes.Format(hashes));
            Console.WriteLine($"[irdump] wrote {hashes.Count} hashes to {write}");
            return 0;
        }
        if (check == null) return 0;

        var baseline = GoldenHashes.Parse(File.ReadAllText(check));
        var differing = GoldenHashes.DifferingKeys(baseline, hashes)
            .Where(k => only == null || k.Contains(only, StringComparison.OrdinalIgnoreCase)).ToList();
        foreach (var key in differing)
        {
            Console.WriteLine($"  differs: {key} ({(baseline.ContainsKey(key) ? hashes.ContainsKey(key) ? "changed" : "removed" : "added")})");
            Console.Write(FirstDifference(baselineDump, key, texts.GetValueOrDefault(key)));
        }
        Console.WriteLine($"[irdump] {differing.Count} difference(s) against {check}");
        return differing.Count == 0 ? 0 : 1;
    }

    /// <summary>The first differing line of <paramref name="key"/>'s text against the baseline dump, with its line number.</summary>
    private static string FirstDifference(string? baselineDump, string key, string? now)
    {
        if (baselineDump == null || now == null) return "";
        var path = Path.Combine(baselineDump, key.Replace(':', '_') + ".ir.txt");
        if (!File.Exists(path)) return $"    (no baseline text at {path})\n";
        var before = File.ReadAllLines(path);
        var after = now.Split('\n');
        for (int i = 0; i < Math.Max(before.Length, after.Length); i++)
        {
            string b = i < before.Length ? before[i] : "<end>", a = i < after.Length ? after[i] : "<end>";
            if (b != a) return $"    line {i + 1}:\n      before: {b}\n      now:    {a}\n";
        }
        return "    (texts equal; only the hash differs)\n";
    }
}
