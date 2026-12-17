using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Dayweft;

// Only a member of this fixed vocabulary can reach a preview or the ledger.
// A topic describes evidence visible in one image, never an action or outcome.
internal sealed record VisualFact(string Topic)
{
    private static readonly Dictionary<string, string[]> Cues = new(StringComparer.Ordinal)
    {
        ["GitHub Actions"] = ["github actions", "workflow", "workflows", "jobs", "runner", "artifacts"],
        ["Git review"] = ["pull request", "merge request", "commits", "changes requested", "files changed", "reviewers"],
        ["C# development"] = ["c#", "dotnet", "csproj", "namespace", "using system", "nuget"],
        ["Python development"] = ["python", "pytest", "pip install", "pyproject", "venv", "import pandas"],
        ["Web development"] = ["javascript", "typescript", "react", "npm", "webpack", "html", "css"],
        ["SQL queries"] = ["sql", "select", "group by", "order by", "left join", "where", "from"],
        ["Containers"] = ["docker", "dockerfile", "kubernetes", "kubectl", "pods", "containers"],
        ["Spreadsheet formulas"] = ["formulas", "vlookup", "xlookup", "sumif", "pivot table", "worksheet"],
        ["Presentation design"] = ["slides", "slide master", "slide show", "transitions", "animations", "speaker notes"],
        ["Video editing"] = ["timeline", "keyframe", "video track", "audio track", "frame rate", "render queue"],
        ["Machine learning"] = ["neural network", "training", "inference", "dataset", "epochs", "transformers", "pytorch"],
        ["Trip planning"] = ["flights", "departure", "arrival", "round trip", "layover", "destinations"]
    };

    // Refuse common sensitive surfaces even though no OCR words are ever
    // copied into a fact. OCR and this list are fallible, not a safety guarantee.
    private static readonly string[] Sensitive =
    [
        "password", "passcode", "passwd", "accesscode", "passphrase", "privatekey", "apikey",
        "secret", "token", "credential", "recoveryphrase", "seedphrase", "onetime", "2fa",
        "securitycode", "verificationcode", "signin", "login", "incognito", "inprivate",
        "privatebrowsing", "creditcard", "cardnumber", "bankaccount", "patient", "medicalrecord",
        "ghp", "githubpat", "bearer", "confidential"
    ];

    internal bool Valid => Topic != null && Cues.ContainsKey(Topic);
    internal string Summary => $"Visual topic · {Topic}";

    internal static VisualFact? Classify(string text, Action<string[]>? showMatches = null)
    {
        var normalized = ScreenText(text);
        if (normalized == null) return null;
        bool Found(string term) => normalized.Contains($" {term} ", StringComparison.Ordinal);
        string? topic = null;
        int best = 1;
        foreach (var (label, terms) in Cues)
        {
            int score = terms.Count(Found);
            if (score < 2 || score < best) continue;
            bool anchored = label switch
            {
                "GitHub Actions" => Found("github") && (Found("actions") || Found("workflow") || Found("workflows")),
                "Git review" => Found("pull request") || Found("merge request"),
                "C# development" => Found("c#") || Found("dotnet") || Found("csproj"),
                "Python development" => Found("python") || Found("pytest") || Found("pyproject"),
                "SQL queries" => Found("sql") || (Found("select") && Found("from") && score >= 3),
                _ => true
            };
            if (!anchored) continue;
            topic = score == best ? null : label;
            best = score;
        }
        if (topic == null) return null;
        // Demo highlights use only fixed terms, never substrings copied from OCR.
        if (showMatches != null)
        {
            var matches = Cues[topic].Where(Found);
            if (topic == "GitHub Actions" && !Found("github actions"))
                matches = matches.Prepend("github");
            showMatches(matches.ToArray());
        }
        return new(topic);
    }

    // Screen the transcript independently of the closed topic vocabulary.
    internal static string? ScreenText(string text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > 32_768 || text.Contains('@')) return null;
        var words = new StringBuilder(" ");
        var compact = new StringBuilder();
        int digits = 0;
        foreach (char ch in text)
        {
            if (char.IsLetterOrDigit(ch) || ch == '#')
            {
                digits = char.IsDigit(ch) ? digits + 1 : 0;
                if (digits >= 6) return null;
                words.Append(char.ToLowerInvariant(ch));
                compact.Append(char.ToLowerInvariant(ch));
            }
            else if (words[^1] != ' ') words.Append(' ');
        }
        string joined = compact.ToString();
        if (Sensitive.Any(term => joined.Contains(term, StringComparison.Ordinal))) return null;

        // Require distinct terms, use whole words and abstain on ties. Generic
        // terms alone cannot identify a product or language.
        return words.Append(' ').ToString();
    }
}
