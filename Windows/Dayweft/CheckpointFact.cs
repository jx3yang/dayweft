using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace Dayweft;

// This is the only free text the user can deliberately put in history.
// No clipboard, visual evidence, query or UIA output can fill these fields.
internal sealed record CheckpointFact(string Note, string Next)
{
    private static readonly Regex Risk = new(
        @"password|passwd|passphrase|private[ _-]?key|api[ _-]?key|access[ _-]?token|bearer\s|secret|github_pat_|gh[pousr]_|sk-[a-z0-9]|https?://|www\.|[\\@=]|\d{6}|(?:\d[ -]?){13}|[a-z0-9_\-]{24}",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

    private static bool Safe(string? line) =>
        line is { Length: <= 120 } && line == line.Trim() &&
        line.All(c => !char.IsControl(c) && !char.IsSurrogate(c) &&
            char.GetUnicodeCategory(c) is not (System.Globalization.UnicodeCategory.Format
                or System.Globalization.UnicodeCategory.LineSeparator or System.Globalization.UnicodeCategory.ParagraphSeparator))
        && !Risk.IsMatch(line);

    internal bool Valid => !string.IsNullOrWhiteSpace(Note) && Safe(Note) && Safe(Next);
    internal string Summary => $"Checkpoint · {Note}" + (Next.Length == 0 ? "" : $" · Next · {Next}");
}
