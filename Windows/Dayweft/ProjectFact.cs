using System;
using System.Linq;

namespace Dayweft;

internal sealed record ProjectFact(string Alias, string Focus, string Kind, string Language, int Count)
{
    // Fixed choices keep arbitrary user text out of history.
    internal static readonly string[] Aliases = ["Atlas", "Orbit", "Cedar", "River", "Dawn", "Maple", "Harbor", "Luna", "Slate", "Pine"];
    internal static readonly string[] Goals = ["Unspecified", "Debugging", "Feature work", "Writing tests", "Refactoring", "Documentation", "Maintenance"];

    internal static bool Allowed(string alias, string focus) => Aliases.Contains(alias) && Goals.Contains(focus);
    internal bool Valid => Allowed(Alias, Focus) && (Kind == "revision"
        ? Language == "" && Count == 1
        : Count is > 0 and <= 4096 && ProjectWatcher.Valid(Language, Kind));

    internal string Summary
    {
        get
        {
            var goal = Focus == Goals[0] ? "" : $" · Goal: {Focus}";
            var type = Kind switch { "ui" => "UI", "docs" => "documentation", _ => Kind };
            var change = Kind == "revision" ? "Git revision changed"
                : $"{Count} {Language} {type} file{(Count == 1 ? "" : "s")} changed";
            return $"{Alias}{goal} · {change}";
        }
    }
}
