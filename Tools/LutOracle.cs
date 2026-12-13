using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using Kmila.Frontend;
using Kmila.TestKit.Reference;
using Kmila.TestKit.Shape;

namespace SimulatorBench.Tools;

/// <summary>
/// 4-input LUTs per design, Kmila's estimate (<c>LutMapper</c>) against yosys (v3.2.5 G): every
/// entity of the corpus that has a body and ports is synthesized by GHDL to Verilog
/// (<c>ghdl synth --out=verilog</c>) and mapped by yosys to iCE40 (<c>synth_ice40</c>, whose LUTs are
/// 4-input <c>SB_LUT4</c> cells, like the devices Kmila ships). yosys is a verification oracle of the
/// CI only — it is not part of the App, the CLI or the binaries, and is not needed locally:
/// <c>--from</c> compares against a table the CI wrote. Rows <c>key\tyosys\tkmila</c>
/// (<c>n/a:…</c> when GHDL or yosys cannot map the design). A design is within tolerance when
/// <c>|kmila − yosys| ≤ max(<see cref="AbsoluteSlack"/>, tolerance × yosys)</c> (default tolerance
/// 0.5: the mapping is an estimate, not yosys's ABC); <c>--strict</c> fails on any design outside it.
/// </summary>
public static partial class LutOracle
{
    /// <summary>LUTs of difference always accepted (small designs: a handful of LUTs either way).</summary>
    public const int AbsoluteSlack = 4;

    /// <summary>yosys's mapping of one design gives up after this long (<c>--timeout</c>, seconds).</summary>
    public const int DefaultTimeoutSeconds = 300;

    public static async Task<int> RunAsync(IEnumerable<ShapeSnapshot.Item> corpus, string? only, string? output, string? from,
        double tolerance, bool strict, int timeoutSeconds = DefaultTimeoutSeconds, bool why = false, string? ratchet = null,
        string? detail = null)
    {
        var oracle = from is null ? null : ReadTable(from);
        if (detail is not null && oracle is not null)
        {
            Console.Error.WriteLine($"[lutcheck] --detail {detail}: the cells per type come from yosys's own mapping, and --from {from} reads a table instead of mapping (use --detail where yosys runs: the CI's lutcheck job)");
            return 2;
        }
        if (oracle is null && !YosysAvailable(out string missing))
        {
            Console.Error.WriteLine($"[lutcheck] {missing}: lutcheck maps with yosys, which only the CI has (ci-templates .yosys); locally use --from <oracle-lut.tsv> (a table the CI wrote)");
            return 2;
        }
        // Kmila's side first, in order (it is fast); then yosys, the slow side, in parallel.
        var entries = new List<Entry>();
        var unmapped = new List<(string Key, string Kmila)>();   // with --from: entities the table has no row for (Kmila's count or its error)
        foreach (var item in corpus)
        {
            if (only != null && !item.Key.Contains(only, StringComparison.OrdinalIgnoreCase)) continue;
            DesignResult design;
            try
            {
                design = Frontends.ForSources(item.Files).LoadDesign(new DesignRequest
                {
                    Files = item.Files, Entry = item.Entry, EntryIsExplicit = item.Entry is not null,
                });
                design.ThrowIfFailed();
            }
            catch (Exception e) { entries.Add(new Entry(item.Key, $"{e.GetType().Name}: {OneLine(e.Message)}", item.Files, "") { Yosys = "n/a:kmila-load" }); continue; }

            foreach (var entity in design.Entities.Where(e => e.Architecture is not null && e.Ports.Count > 0))
            {
                string key = $"{item.Key}/{entity.Name}";
                string kmila;
                string breakdown = "";
                try
                {
                    kmila = DesignShape.Luts(entity, design).ToString(CultureInfo.InvariantCulture);
                    if (why) breakdown = DesignShape.LutBreakdown(entity, design);
                }
                catch (Exception e) { kmila = $"error:{e.GetType().Name}: {OneLine(e.Message)}"; }
                if (oracle is null) entries.Add(new Entry(key, kmila, item.Files, entity.Name) { Why = breakdown });
                else if (oracle.TryGetValue(key, out var known)) entries.Add(new Entry(key, kmila, item.Files, entity.Name) { Yosys = known, Why = breakdown });
                else unmapped.Add((key, kmila));
            }
        }
        if (oracle is not null) ReportUnmatched(oracle, entries, unmapped, only);
        await MapAllAsync(entries.Where(e => e.Yosys is null).ToList(), TimeSpan.FromSeconds(timeoutSeconds));

        var rows = new List<string> { why ? "key\tyosys\tkmila\twhy" : "key\tyosys\tkmila" };
        var outside = new List<string>();
        var outsideKeys = new HashSet<string>(StringComparer.Ordinal);
        int compared = 0;
        long sumAbs = 0;
        foreach (var e in entries)
        {
            rows.Add(why ? $"{e.Key}\t{e.Yosys}\t{e.Kmila}\t{e.Why}" : $"{e.Key}\t{e.Yosys}\t{e.Kmila}");
            if (!int.TryParse(e.Yosys, out int y) || !int.TryParse(e.Kmila, out int k)) continue;
            compared++;
            sumAbs += Math.Abs(k - y);
            if (!Within(y, k, tolerance))
            {
                outsideKeys.Add(e.Key);
                outside.Add($"  {e.Key}: yosys (synth_ice40) {y} SB_LUT4, Kmila {k} ({(k > y ? "+" : "")}{k - y}; tolerance ±{Math.Max(AbsoluteSlack, (int)(tolerance * y))})"
                    + (why ? $" [{e.Why}]" : ""));
            }
        }
        if (output != null) File.WriteAllLines(output, rows);
        if (detail != null) WriteDetail(detail, entries);
        else if (oracle is null) foreach (var r in rows) Console.WriteLine(r);
        foreach (var d in outside) Console.WriteLine(d);
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"[lutcheck] {compared} designs mapped by yosys, {outside.Count} outside the tolerance (max({AbsoluteSlack}, {tolerance:0.##} × yosys)); mean |difference| {(compared == 0 ? 0 : (double)sumAbs / compared):0.#} LUTs"));
        bool ratchetFails = ratchet is not null && !RatchetHolds(ratchet, entries, outsideKeys, tolerance);
        return strict && outside.Count > 0 || ratchetFails ? 1 : 0;
    }

    /// <summary>
    /// The cells yosys's <c>stat</c> gave for each mapped design (v3.2.7 L0), one row per cell type: <c>key\tcell\tcount</c>
    /// (<c>SB_LUT4</c>, <c>SB_CARRY</c>, <c>SB_DFF*</c>, <c>SB_RAM40_4K</c>, <c>SB_MAC16</c>…), so a difference in LUTs is read
    /// against what yosys mapped instead (carry chains, block RAM, DSP).
    /// </summary>
    private static void WriteDetail(string path, List<Entry> entries)
    {
        var rows = new List<string> { "key\tcell\tcount" };
        foreach (var e in entries.OrderBy(e => e.Key, StringComparer.Ordinal))
            foreach (var (cell, count) in e.Cells.OrderBy(c => c.Key, StringComparer.Ordinal))
                rows.Add(string.Create(CultureInfo.InvariantCulture, $"{e.Key}\t{cell}\t{count}"));
        File.WriteAllLines(path, rows);
        Console.WriteLine($"[lutcheck] cells per type of {entries.Count(e => e.Cells.Count > 0)} mapped designs written to {path}");
    }

    private static bool Within(int yosys, int kmila, double tolerance) => Math.Abs(kmila - yosys) <= Math.Max(AbsoluteSlack, tolerance * yosys);

    /// <summary>
    /// The ratchet against a baseline table (v3.2.6 L9), over the designs the baseline mapped: yosys's count of each is
    /// the baseline's (a change means GHDL or yosys changed, and the baseline must be written again), and none is
    /// outside the tolerance that was inside there. A design the baseline did not map (a timeout then) is listed,
    /// not counted. Each difference is listed with both values.
    /// </summary>
    private static bool RatchetHolds(string path, List<Entry> entries, HashSet<string> outsideNow, double tolerance)
    {
        var baseline = File.ReadLines(path).Skip(1).Select(l => l.Split('\t')).Where(p => p.Length >= 3)
            .GroupBy(p => p[0]).ToDictionary(g => g.Key, g => (Yosys: g.First()[1], Kmila: g.First()[2]), StringComparer.Ordinal);
        bool Mapped(string key) => baseline.TryGetValue(key, out var b) && int.TryParse(b.Yosys, out _) && int.TryParse(b.Kmila, out _);
        bool OutsideBefore(string key) => Mapped(key) && !Within(int.Parse(baseline[key].Yosys, CultureInfo.InvariantCulture), int.Parse(baseline[key].Kmila, CultureInfo.InvariantCulture), tolerance);
        var yosysChanged = entries.Where(e => Mapped(e.Key) && int.TryParse(e.Yosys, out _) && baseline[e.Key].Yosys != e.Yosys)
            .Select(e => $"  {e.Key}: yosys maps {e.Yosys} SB_LUT4, the baseline {baseline[e.Key].Yosys}").ToList();
        var newlyOutside = outsideNow.Where(k => Mapped(k) && !OutsideBefore(k)).Order(StringComparer.Ordinal).ToList();
        var unmappedBefore = outsideNow.Where(k => !Mapped(k)).Order(StringComparer.Ordinal).ToList();
        foreach (var line in yosysChanged) Console.WriteLine(line);
        foreach (var key in newlyOutside)
            Console.WriteLine($"  {key}: newly outside the tolerance (baseline: yosys {baseline[key].Yosys}, Kmila {baseline[key].Kmila})");
        foreach (var key in unmappedBefore)
            Console.WriteLine($"  {key}: outside the tolerance, not compared by the ratchet (the baseline has no yosys count for it: {baseline.GetValueOrDefault(key).Yosys ?? "no row"})");
        bool holds = yosysChanged.Count == 0 && newlyOutside.Count == 0;
        Console.WriteLine($"[lutcheck] ratchet against {path}: {outsideNow.Count - unmappedBefore.Count} outside now among the designs the baseline mapped, " +
            $"{baseline.Keys.Count(OutsideBefore)} there; {newlyOutside.Count} newly outside, {yosysChanged.Count} where yosys's count changed — " +
            (holds ? "OK" : "FAILED (a design left the tolerance, or a yosys count changed: the toolchain changed and the baseline must be written again)"));
        return holds;
    }

    /// <summary>One entity of the corpus: Kmila's count now, yosys's once mapped (or read from a table).</summary>
    private sealed record Entry(string Key, string Kmila, IReadOnlyList<string> Files, string Top)
    {
        public string? Yosys { get; set; }

        /// <summary>The cells of yosys's mapping by type (<c>--detail</c>); empty when it was not mapped here.</summary>
        public IReadOnlyDictionary<string, int> Cells { get; set; } = new Dictionary<string, int>();

        /// <summary>Where Kmila's LUTs come from (<c>--why</c>), empty otherwise.</summary>
        public string Why { get; init; } = "";
    }

    /// <summary>
    /// The rows of <c>--from</c>'s table no entity of the corpus matches, and the entities with no row (v3.2.6 L0):
    /// a renamed case or a table of another corpus is said, not compared silently on fewer designs.
    /// </summary>
    private static void ReportUnmatched(IReadOnlyDictionary<string, string> oracle, List<Entry> entries, List<(string Key, string Kmila)> unmapped, string? only)
    {
        foreach (var (key, kmila) in unmapped)
            Console.WriteLine($"  {key}: no row in the table (Kmila {kmila}): not compared — a design added after the table was written; the CI's lutcheck job maps it with yosys");
        if (unmapped.Count > 0)
            Console.WriteLine($"[lutcheck] {unmapped.Count} entities of the corpus have no row in the table: they are not compared");
        var compared = entries.Select(e => e.Key).ToHashSet(StringComparer.Ordinal);
        var stale = oracle.Keys.Where(k => !compared.Contains(k) && (only is null || k.Contains(only, StringComparison.OrdinalIgnoreCase)))
            .Order(StringComparer.Ordinal).ToList();
        foreach (var k in stale)
            Console.WriteLine($"  {k}: in the table (yosys {oracle[k]}) but no entity of the corpus has this key (renamed or removed case, or the entity does not load: see n/a:kmila-load rows)");
        if (stale.Count > 0)
            Console.WriteLine($"[lutcheck] {stale.Count} rows of the table match no entity of the corpus: they are not compared");
    }

    /// <summary>
    /// Maps every entry with yosys, one process per core. Each design's result and time go to stderr
    /// as it finishes, so a CI log shows where a slow run spends its time.
    /// </summary>
    private static async Task MapAllAsync(List<Entry> pending, TimeSpan timeout)
    {
        if (pending.Count == 0) return;
        int done = 0;
        var total = Stopwatch.StartNew();
        Console.Error.WriteLine($"[lutcheck] mapping {pending.Count} designs with yosys, {Environment.ProcessorCount} at a time (each gives up after {timeout.TotalSeconds:0} s)");
        await Parallel.ForEachAsync(pending, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, async (e, _) =>
        {
            var sw = Stopwatch.StartNew();
            (e.Yosys, e.Cells) = await MapAsync(e.Files, e.Top, timeout);
            Console.Error.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"[lutcheck] {Interlocked.Increment(ref done)}/{pending.Count} {e.Key}: yosys {e.Yosys} ({sw.Elapsed.TotalSeconds:0.0} s)"));
        });
        Console.Error.WriteLine(string.Create(CultureInfo.InvariantCulture, $"[lutcheck] yosys done in {total.Elapsed.TotalMinutes:0.0} min"));
    }

    /// <summary>yosys's 4-input LUTs for <paramref name="top"/> (or <c>n/a:…</c> with the reason) and its cells by type.</summary>
    private static async Task<(string Luts, IReadOnlyDictionary<string, int> Cells)> MapAsync(IReadOnlyList<string> files, string top, TimeSpan timeout)
    {
        var none = new Dictionary<string, int>();
        var language = HdlLanguages.FromPath(files[0]);
        if (language is null || ReferenceSimulators.SynthesizerFor(language) is not { } synth)
            return ($"n/a:synth: no reference synthesis for {(language?.Id ?? Path.GetExtension(files[0]))} sources ({Path.GetFileName(files[0])})", none);
        var (verilog, log) = await synth.SynthVerilogAsync(files, top);
        if (verilog is null) return ($"n/a:{synth.ToolName}: {OneLine(log.Split('\n').FirstOrDefault(l => l.Contains("error", StringComparison.OrdinalIgnoreCase)) ?? log)}", none);
        string dir = Directory.CreateTempSubdirectory("kmila-lutcheck-").FullName;
        try
        {
            string v = Path.Combine(dir, "design.v");
            await File.WriteAllTextAsync(v, verilog);
            // GHDL writes the top module with the identifier's own case (`module DFF`), in plain Verilog
            // (no -sv: `priority`, `unique`… are SystemVerilog keywords). No -q: it silences the log,
            // where `stat` writes the cell count.
            string module = ModuleName().Matches(verilog).Select(m => m.Groups[1].Value)
                .FirstOrDefault(n => n.Equals(top, StringComparison.OrdinalIgnoreCase)) ?? top;
            int rc;
            string output;
            using (var cts = new CancellationTokenSource(timeout))
            {
                try { (rc, output) = await RunAsync("yosys", ["-p", $"read_verilog {v}; synth_ice40 -top {module}; stat"], cts.Token); }
                catch (OperationCanceledException) { return ($"n/a:yosys: synth_ice40 of {module} gave no result in {timeout.TotalSeconds:0} s (process killed; raise --timeout)", none); }
            }
            if (rc != 0) return ($"n/a:yosys: {OneLine(output.Split('\n').FirstOrDefault(l => l.Contains("ERROR", StringComparison.Ordinal)) ?? output)}", none);
            int stat = output.LastIndexOf("Number of cells", StringComparison.Ordinal);
            // A design without logic has a stat with no SB_LUT4 line: 0 only when stat ran.
            if (stat < 0) return ("n/a:yosys: stat printed no cell count", none);
            // The last stat block is the whole design's (synth_ice40 flattens it); a type listed twice keeps its last count.
            var cells = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (Match c in StatCell().Matches(output[stat..])) cells[c.Groups[1].Value] = int.Parse(c.Groups[2].Value, CultureInfo.InvariantCulture);
            return (cells.GetValueOrDefault("SB_LUT4").ToString(CultureInfo.InvariantCulture), cells);
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    // `module DFF(clk, d, q);` in GHDL's Verilog output.
    [GeneratedRegex(@"^module\s+(\S+?)\s*[(;]", RegexOptions.Multiline)]
    private static partial Regex ModuleName();

    // `     SB_LUT4                       12` in yosys's stat: a cell type and its count.
    [GeneratedRegex(@"^\s+(SB_\w+|\$\w+)\s+(\d+)\s*$", RegexOptions.Multiline)]
    private static partial Regex StatCell();

    private static bool YosysAvailable(out string why)
    {
        try
        {
            var (rc, _) = RunAsync("yosys", ["-V"]).GetAwaiter().GetResult();
            why = rc == 0 ? string.Empty : $"yosys -V exited with {rc}";
            return rc == 0;
        }
        catch (System.ComponentModel.Win32Exception e) { why = $"yosys is not installed ({e.Message})"; return false; }
    }

    /// <summary>Runs <paramref name="program"/>; when <paramref name="ct"/> fires, the process tree is killed and the cancellation propagates.</summary>
    private static async Task<(int Code, string Output)> RunAsync(string program, string[] args, CancellationToken ct = default)
    {
        var psi = new ProcessStartInfo(program) { RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var a in args) psi.ArgumentList.Add(a);
        using var p = Process.Start(psi)!;
        var stdout = p.StandardOutput.ReadToEndAsync();
        var stderr = p.StandardError.ReadToEndAsync();
        try { await p.WaitForExitAsync(ct); }
        catch (OperationCanceledException)
        {
            p.Kill(entireProcessTree: true);
            throw;
        }
        return (p.ExitCode, await stdout + await stderr);
    }

    /// <summary>The <c>key → yosys</c> column of a table this command wrote (<c>--out</c>).</summary>
    private static Dictionary<string, string> ReadTable(string path) =>
        File.ReadLines(path).Skip(1).Select(l => l.Split('\t')).Where(p => p.Length >= 2)
            .GroupBy(p => p[0]).ToDictionary(g => g.Key, g => g.First()[1], StringComparer.Ordinal);

    private static string OneLine(string text) => text.Split('\n')[0].Replace('\t', ' ').Trim();
}
