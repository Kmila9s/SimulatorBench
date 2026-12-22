using Kmila.Frontend;

namespace SimulatorBench.Tools;

/// <summary>
/// The report and baseline key of a case's variant (v3.3.2 G6): the case's own key for the VHDL variant, the language the
/// baselines up to v3.3.2 were written with (so their keys do not change), and <c>key@language</c> for every other one.
/// </summary>
public static class VariantKey
{
    /// <summary>The key of <paramref name="key"/>'s variant in <paramref name="language"/>.</summary>
    public static string Of(string key, HdlLanguage language) => language == HdlLanguages.Vhdl ? key : $"{key}@{language.Id}";

    /// <summary>The source files directly in (or under) <paramref name="dir"/> some supported language owns, in ordinal order.</summary>
    public static IEnumerable<string> Sources(string dir, SearchOption option = SearchOption.TopDirectoryOnly) =>
        Directory.EnumerateFiles(dir, "*", option).Where(f => HdlLanguages.FromPath(f) is not null).Order(StringComparer.Ordinal);
}
