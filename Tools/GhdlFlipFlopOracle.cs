using System.Text.RegularExpressions;
using Kmila.Frontend;
using Kmila.TestKit.Reference;
using Kmila.TestKit.Shape;

namespace SimulatorBench.Tools;

/// <summary>
/// Register bits per design, Kmila's estimate against <c>ghdl synth</c> (v3.2.4): every entity
/// of the corpus that has a body and ports is synthesized by GHDL as top and the bits of its
/// registers (<c>$dff</c>, <c>$adff</c>, <c>$idff</c>, … cells) are summed. Writes
/// <c>key\tghdl\tkmila</c> rows (<c>n/a:…</c> when GHDL cannot synthesize the design); with
/// <c>--strict</c> any difference fails (the synthesis fixtures, where both must agree).
/// </summary>
public static partial class GhdlFlipFlopOracle
{
    public static async Task<int> RunAsync(IEnumerable<ShapeSnapshot.Item> corpus, string? only, string? output, bool strict)
    {
        var rows = new List<string> { "key\tghdl\tkmila" };
        int compared = 0, differ = 0;
        var differences = new List<string>();
        foreach (var item in corpus)
        {
            if (only != null && !item.Key.Contains(only, StringComparison.OrdinalIgnoreCase)) continue;
            DesignResult design;
            IHdlFrontend frontend;
            try
            {
                frontend = Frontends.ForSources(item.Files);
                design = frontend.LoadDesign(new DesignRequest
                {
                    Files = item.Files, Entry = item.Entry, EntryIsExplicit = item.Entry is not null,
                });
                design.ThrowIfFailed();
            }
            catch (Exception e) { rows.Add($"{item.Key}\tn/a:kmila-load\t{e.GetType().Name}: {OneLine(e.Message)}"); continue; }

            foreach (var entity in design.Units.Where(u => u.HasBody && u.PortCount > 0))
            {
                string key = $"{item.Key}/{entity.Name}";
                string kmila;
                try { kmila = DesignShape.FlipFlops(entity, design).ToString(); }
                catch (Exception e) { kmila = $"error:{e.GetType().Name}: {OneLine(e.Message)}"; }
                if (ReferenceSimulators.SynthesizerFor(frontend.Language) is not { } synth)
                {
                    rows.Add($"{key}\tn/a:no reference synthesizer for {frontend.Language.Id}\t{kmila}");
                    continue;
                }
                var (raw, log) = await synth.SynthRawAsync(item.Files, entity.Name);
                if (raw is null) { rows.Add($"{key}\tn/a:{synth.ToolName}: {FirstError(log)}\t{kmila}"); continue; }
                int bits = RegisterBits(raw);
                compared++;
                if (bits.ToString() != kmila) { differ++; differences.Add($"  {key}: {synth.ToolName} synth {bits} register bit(s), Kmila {kmila}"); }
                rows.Add($"{key}\t{bits}\t{kmila}");
            }
        }
        if (output != null) File.WriteAllLines(output, rows);
        else foreach (var r in rows) Console.WriteLine(r);
        foreach (var d in differences) Console.WriteLine(d);
        Console.WriteLine($"[ffcheck] {compared} designs synthesized by the reference synthesizer, {differ} with a different register count");
        return strict && differ > 0 ? 1 : 0;
    }

    /// <summary>Why GHDL did not synthesize: its first error line (the whole log's first line otherwise).</summary>
    private static string FirstError(string log) =>
        OneLine(log.Split('\n').FirstOrDefault(l => l.Contains("error", StringComparison.OrdinalIgnoreCase)) ?? log.Split('\n')[0]);

    private static string OneLine(string text) => text.Split('\n')[0].Replace('\t', ' ').Trim();

    /// <summary>The register bits of a <c>ghdl synth --out=raw</c> netlist.</summary>
    public static int RegisterBits(string raw) =>
        RegisterCell().Matches(raw).Sum(m => int.Parse(m.Groups[1].Value));

    // `%12:$q{n11w8} := $iadff{i11} (` — a register cell's output of width 8.
    [GeneratedRegex(@"\$q\{n\d+w(\d+)\}\s*:=\s*\$\w*dff\w*\{")]
    private static partial Regex RegisterCell();
}
