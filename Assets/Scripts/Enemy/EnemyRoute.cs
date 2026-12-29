using System.Collections.Generic;
using UnityEngine;

// A shared, lazily sampled grid for static walls. Each enemy owns its search and route.
public sealed class EnemyRoute
{
    public enum Result { Searching, Moving, Unreachable }

    private sealed class Grid
    {
        public readonly Dictionary<(Vector2Int, Vector2Int), bool> Edges = new();
        public Rect Bounds;

        public Grid(float[] walls, float margin)
        {
            if (walls.Length == 0) return;
            Bounds = Rect.MinMaxRect(walls[0], walls[1], walls[2], walls[3]);
            for (int i = 0; i < walls.Length; i += 4)
            {
                Bounds.xMin = Mathf.Min(Bounds.xMin, walls[i]);
                Bounds.yMin = Mathf.Min(Bounds.yMin, walls[i + 1]);
                Bounds.xMax = Mathf.Max(Bounds.xMax, walls[i + 2]);
                Bounds.yMax = Mathf.Max(Bounds.yMax, walls[i + 3]);
            }
            Bounds.min -= Vector2.one * margin;
            Bounds.max += Vector2.one * margin;
        }
    }

    private static readonly Dictionary<(int, Vector2, float), Grid> Grids = new();
    private static float[] _snapshot;

    private readonly SortedSet<(float priority, int x, int y)> _open = new();
    private readonly Dictionary<Vector2Int, float> _cost = new();
    private readonly Dictionary<Vector2Int, Vector2Int> _parent = new();
    private readonly Stack<Vector2> _path = new();
    private Grid _grid;
    private Vector2 _goal;
    private Vector2 _size;
    private float _cell;
    private int _mask;
    private Rect _bounds;
    private bool _searching;
    private float _nextSearch;

    public void Cancel()
    {
        _searching = false;
        _path.Clear();
        _open.Clear();
        _cost.Clear();
        _parent.Clear();
    }

    private bool Clear(Vector2 a, Vector2 b)
    {
        Vector2 delta = b - a;
        if (delta == Vector2.zero) return !Physics2D.OverlapBox(a, _size, 0f, _mask);
        return !Physics2D.BoxCast(a, _size, 0f, delta.normalized, delta.magnitude, _mask);
    }

    private Vector2 World(Vector2Int node) => (Vector2)node * _cell;

    private void Offer(Vector2Int node, Vector2Int parent, float cost)
    {
        float estimate = Vector2.Distance(World(node), _goal);
        if (_cost.TryGetValue(node, out float old))
        {
            if (old <= cost) return;
            _open.Remove((old + estimate, node.x, node.y));
        }
        _cost[node] = cost;
        _parent[node] = parent;
        _open.Add((cost + estimate, node.x, node.y));
    }

    private void Begin(Vector2 start, Vector2 goal)
    {
        Cancel();
        _goal = goal;
        _searching = true;
        _bounds = _grid.Bounds;
        _bounds.min = Vector2.Min(_bounds.min, Vector2.Min(start, goal) - Vector2.one * _cell);
        _bounds.max = Vector2.Max(_bounds.max, Vector2.Max(start, goal) + Vector2.one * _cell);
        if (Physics2D.OverlapBox(goal, _size, 0f, _mask)) return;
        var origin = Vector2Int.RoundToInt(start / _cell);
        for (int x = -1; x <= 1; x++)
        for (int y = -1; y <= 1; y++)
        {
            var node = origin + new Vector2Int(x, y);
            if (Clear(start, World(node)))
                Offer(node, node, Vector2.Distance(start, World(node)));
        }
    }

    private void Expand(Vector2Int node)
    {
        Vector2 here = World(node);
        if (Vector2.Distance(here, _goal) <= _cell * 2 && Clear(here, _goal))
        {
            _path.Push(_goal);
            while (true)
            {
                _path.Push(World(node));
                if (_parent[node] == node) break;
                node = _parent[node];
            }
            _searching = false;
            return;
        }

        for (int x = -1; x <= 1; x++)
        for (int y = -1; y <= 1; y++)
        {
            if (x == 0 && y == 0) continue;
            var next = node + new Vector2Int(x, y);
            Vector2 point = World(next);
            if (!_bounds.Contains(point)) continue;
            float cost = _cost[node] + Vector2.Distance(here, point);
            if (_cost.TryGetValue(next, out float old) && old <= cost) continue;
            if (!_grid.Edges.TryGetValue((node, next), out bool passable))
            {
                // Sweep the entire footprint along diagonals as well as straight edges.
                passable = Clear(here, point);
                _grid.Edges[(node, next)] = passable;
                _grid.Edges[(next, node)] = passable;
            }
            if (passable) Offer(next, node, cost);
        }
    }

    public Result Next(Vector2 start, Vector2 goal, Vector2 size, int mask,
        EnemyBaseSettings settings, out Vector2 waypoint)
    {
        waypoint = goal;
        var walls = WallPolygonProvider.ColliderAabbs;
        if (_snapshot != walls)
        {
            Grids.Clear();
            _snapshot = walls;
        }
        var key = (mask, size, settings.NavigationCell);
        if (!Grids.TryGetValue(key, out var grid))
        {
            grid = new Grid(walls, size.magnitude + settings.NavigationCell);
            Grids.Add(key, grid);
        }
        if (_grid != grid || goal != _goal)
        {
            Cancel();
            _grid = grid;
            _mask = mask;
            _size = size;
            _cell = settings.NavigationCell;
            _goal = goal;
        }
        if (!_searching && Clear(start, goal))
        {
            if (_searching || _path.Count > 0) Cancel();
            return Result.Moving;
        }
        if (!_searching && _path.Count == 0)
        {
            if (Time.fixedTime < _nextSearch) return Result.Searching;
            Begin(start, goal);
            _nextSearch = Time.fixedTime + settings.RepathInterval;
        }
        for (int i = 0; _searching && i < settings.NodesPerStep; i++)
        {
            if (_open.Count == 0)
            {
                Cancel();
                return Result.Unreachable;
            }
            var best = _open.Min;
            _open.Remove(best);
            Expand(new Vector2Int(best.x, best.y));
        }
        if (_searching) return Result.Searching;
        while (_path.Count > 0 && start == _path.Peek()) _path.Pop();
        if (_path.Count == 0) return Result.Unreachable;
        waypoint = _path.Peek();
        if (Clear(start, waypoint)) return Result.Moving;
        Cancel();
        return Result.Searching;
    }
}
