using System.Collections.Generic;
using Godot;

namespace GravedustGulch;

/// <summary>
/// Horde pathfinding. A grid over the arena stores each cell's walking distance to the player
/// (Dijkstra, 8 directions, no corner cutting through walls). Every zombie just steps toward a
/// neighbouring cell with a lower distance, so hundreds of zombies path around buildings and in
/// through doors for the price of one search. Recomputed a few times a second when the player moves.
/// </summary>
public class FlowField
{
    public const float CellSize = 1f;
    private const float Inflate = 0.45f;   // typical zombie radius: cells closer than this to a wall are blocked

    public readonly int Size;
    private readonly float _origin;
    private readonly bool[] _blocked;
    private readonly float[] _dist;
    private readonly PriorityQueue<int, float> _queue = new();
    private int _targetCell = -1;
    private int _mapVersion = -1;
    private readonly ObstacleMap _map;

    public bool Enabled = true;
    public int ComputeCount { get; private set; }
    public double LastComputeMs { get; private set; }

    private static readonly int[] DX = { 1, -1, 0, 0, 1, 1, -1, -1 };
    private static readonly int[] DZ = { 0, 0, 1, -1, 1, -1, 1, -1 };
    private static readonly float[] Cost = { 1, 1, 1, 1, 1.4142f, 1.4142f, 1.4142f, 1.4142f };

    public FlowField(ObstacleMap map, float halfSize)
    {
        _map = map;
        _origin = -halfSize;
        Size = Mathf.CeilToInt(halfSize * 2f / CellSize);
        _blocked = new bool[Size * Size];
        _dist = new float[Size * Size];
    }

    private void RebuildBlocked()
    {
        for (int z = 0; z < Size; z++)
        for (int x = 0; x < Size; x++)
            _blocked[z * Size + x] = !_map.IsClear(CellCenter(x, z), Inflate);
        _mapVersion = _map.Version;
        _targetCell = -1;
    }

    public Vector2 CellCenter(int x, int z) => new(_origin + (x + 0.5f) * CellSize, _origin + (z + 0.5f) * CellSize);

    public int CellOf(Vector3 p)
    {
        int x = Mathf.FloorToInt((p.X - _origin) / CellSize), z = Mathf.FloorToInt((p.Z - _origin) / CellSize);
        if (x < 0 || z < 0 || x >= Size || z >= Size) return -1;
        return z * Size + x;
    }

    public bool IsBlocked(int cell) => cell >= 0 && _blocked[cell];

    /// <summary>Recompute distances toward target if it moved to a new cell (or force).</summary>
    public void Update(Vector3 target, bool force = false)
    {
        if (_mapVersion != _map.Version) RebuildBlocked();
        int t = CellOf(target);
        if (t < 0 || (!force && t == _targetCell)) return;
        _targetCell = t;

        ulong start = Time.GetTicksUsec();
        System.Array.Fill(_dist, float.PositiveInfinity);
        _queue.Clear();
        _dist[t] = 0f;
        _queue.Enqueue(t, 0f);
        while (_queue.TryDequeue(out int c, out float d))
        {
            if (d > _dist[c]) continue;
            int cx = c % Size, cz = c / Size;
            for (int i = 0; i < 8; i++)
            {
                int nx = cx + DX[i], nz = cz + DZ[i];
                if (nx < 0 || nz < 0 || nx >= Size || nz >= Size) continue;
                int n = nz * Size + nx;
                if (_blocked[n]) continue;
                // No cutting corners past a wall
                if (i >= 4 && (_blocked[cz * Size + nx] || _blocked[nz * Size + cx])) continue;
                float nd = d + Cost[i];
                if (nd < _dist[n])
                {
                    _dist[n] = nd;
                    _queue.Enqueue(n, nd);
                }
            }
        }
        ComputeCount++;
        LastComputeMs = (Time.GetTicksUsec() - start) / 1000.0;
    }

    /// <summary>Distance (in metres of walking) from p to the player, or infinity if unreachable.</summary>
    public float DistanceAt(Vector3 p)
    {
        int c = CellOf(p);
        return c < 0 ? float.PositiveInfinity : _dist[c];
    }

    /// <summary>
    /// Direction a zombie at p should walk. Returns Vector3.Zero when the field has no answer
    /// (off-grid / unreachable) so the caller can fall back to walking straight at the player.
    /// </summary>
    public Vector3 Direction(Vector3 p)
    {
        int c = CellOf(p);
        if (c < 0) return Vector3.Zero;
        int cx = c % Size, cz = c / Size;
        float here = _dist[c];
        int best = -1;
        float bestD = here;
        for (int i = 0; i < 8; i++)
        {
            int nx = cx + DX[i], nz = cz + DZ[i];
            if (nx < 0 || nz < 0 || nx >= Size || nz >= Size) continue;
            int n = nz * Size + nx;
            if (_blocked[n]) continue;
            if (i >= 4 && (_blocked[cz * Size + nx] || _blocked[nz * Size + cx])) continue;
            if (_dist[n] < bestD) { bestD = _dist[n]; best = n; }
        }
        if (best < 0) return Vector3.Zero;
        var target = CellCenter(best % Size, best / Size);
        var dir = new Vector3(target.X - p.X, 0, target.Y - p.Z);
        return dir.LengthSquared() > 0.0001f ? dir.Normalized() : Vector3.Zero;
    }

    /// <summary>Is the straight line between a and b free of blocked cells? (Then just walk straight.)</summary>
    public bool LineClear(Vector3 a, Vector3 b)
    {
        var d = b - a;
        d.Y = 0;
        float len = d.Length();
        int steps = Mathf.CeilToInt(len / (CellSize * 0.5f));
        for (int i = 1; i < steps; i++)
        {
            int c = CellOf(a + d * (i / (float)steps));
            if (c >= 0 && _blocked[c]) return false;
        }
        return true;
    }

    public int BlockedCount
    {
        get { int n = 0; foreach (var b in _blocked) if (b) n++; return n; }
    }
}
