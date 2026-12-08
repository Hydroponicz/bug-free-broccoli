using System;
using System.Collections.Generic;

namespace GravedustGulch;

/// <summary>
/// One page of conversation on the train: who's talking, what they say and the replies you can pick.
/// A reply's action may open another Dialogue (to chain pages) or a train panel; null just closes.
/// Shown by <see cref="DialogueBox"/>.
/// </summary>
public class Dialogue
{
    public string Speaker = "";
    public string Subtitle = "";
    public string Text = "";
    /// <summary>Optional: whose face to show (null = none, e.g. for objects).</summary>
    public CharacterDef Portrait;
    public readonly List<(string Label, Action Do)> Options = new();

    public Dialogue(string speaker, string subtitle, string text, CharacterDef portrait = null)
    {
        Speaker = speaker;
        Subtitle = subtitle;
        Text = text;
        Portrait = portrait;
    }

    public Dialogue Option(string label, Action action = null)
    {
        Options.Add((label, action));
        return this;
    }
}
