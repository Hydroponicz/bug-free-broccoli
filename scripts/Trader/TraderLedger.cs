using System.Collections.Generic;

namespace GravedustGulch;

/// <summary>
/// What the player has bought from Doc this run and this visit. Prices climb with every purchase of
/// the same tonic (for the whole run), and each tonic has a per-visit limit (TraderStock.Ware.MaxPerVisit).
/// </summary>
public class TraderLedger
{
    private readonly Dictionary<string, int> _run = new();
    private readonly Dictionary<string, int> _visit = new();

    public int BoughtThisRun(string id) => _run.TryGetValue(id, out int n) ? n : 0;
    public int BoughtThisVisit(string id) => _visit.TryGetValue(id, out int n) ? n : 0;
    public int TotalThisRun { get; private set; }

    public void Record(string id)
    {
        _run[id] = BoughtThisRun(id) + 1;
        _visit[id] = BoughtThisVisit(id) + 1;
        TotalThisRun++;
    }

    public void StartVisit() => _visit.Clear();

    public void Reset()
    {
        _run.Clear();
        _visit.Clear();
        TotalThisRun = 0;
    }

    public IEnumerable<KeyValuePair<string, int>> RunCounts => _run;
}
