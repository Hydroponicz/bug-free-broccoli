using System;
using System.Collections.Generic;

namespace GravedustGulch;

/// <summary>One console command. See DebugCommands.cs for the full list.</summary>
public class DebugCommand
{
    public string Name;
    public string Category;
    /// <summary>Arguments, e.g. "&lt;type&gt; [count]". &lt;required&gt;, [optional].</summary>
    public string Usage = "";
    public string Description;
    /// <summary>Runs the command with its arguments; returns the message to print (BBCode allowed).</summary>
    public Func<string[], string> Run;
    /// <summary>Tab-completion options for argument N (0-based). Optional.</summary>
    public Func<int, IEnumerable<string>> Suggest;
}
