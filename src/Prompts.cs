using System.Collections.Generic;

namespace RewriteTool;

static class Prompts
{
    public const string System =
        "You are a precise rewriting assistant, like an inline writing copilot. " +
        "Rewrite the user's text by following the instruction. " +
        "Output ONLY the rewritten text - no preamble, no explanations, no quotation marks, no markdown code fences, no notes.";

    public static readonly Dictionary<string, string> Styles = new()
    {
        ["improve"]      = "Improve the grammar, clarity, and flow. Preserve the original meaning, tone, and roughly the same length. Do not add new information.",
        ["casual"]       = "Rewrite in a casual, friendly, conversational tone - natural and relaxed, like talking to a friend.",
        ["concise"]      = "Make it noticeably shorter and tighter. Cut filler and redundancy while keeping every key point and the core meaning.",
        ["professional"] = "Rewrite in a formal, polished, professional tone suitable for business or workplace communication.",
    };

    public static readonly Dictionary<string, string> Labels = new()
    {
        ["improve"] = "Improve",
        ["casual"] = "Casual",
        ["concise"] = "Concise",
        ["professional"] = "Professional",
    };
}
