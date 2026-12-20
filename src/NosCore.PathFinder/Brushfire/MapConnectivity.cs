//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
// -----------------------------------

using System;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.Caching.Memory;
using NosCore.PathFinder.Interfaces;

namespace NosCore.PathFinder.Brushfire
{
    /// <summary>
    /// Connected areas of a grid, labelled once with a flood fill so that an unreachable goal is rejected
    /// in constant time instead of by searching the whole area around the start.
    /// Cached per grid for the same ten seconds as the other pathfinding caches.
    /// </summary>
    internal sealed class MapConnectivity
    {
        private static readonly MemoryCache Cache = new(new MemoryCacheOptions());
        private static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(10);
        private static readonly ConditionalWeakTable<IMapGrid, object> BuildLocks = new();

        private readonly int[] _labels;

        /// <summary>The grid's walkable cells, read once so that a search does not ask the grid for each cell.</summary>
        public WalkableCells Cells { get; }
        private readonly int _width;
        private readonly int _height;

        private MapConnectivity(IMapGrid grid)
        {
            _width = grid.Width;
            _height = grid.Height;
            _labels = new int[_width * _height];
            var queue = new int[_labels.Length];
            var label = 0;
            var walkable = new bool[_labels.Length];
            for (var cell = 0; cell < walkable.Length; cell++)
            {
                walkable[cell] = grid.IsWalkable((short)(cell % _width), (short)(cell / _width));
            }

            Cells = new WalkableCells(walkable, _width, _height);

            for (var origin = 0; origin < _labels.Length; origin++)
            {
                if (_labels[origin] != 0 || !walkable[origin])
                {
                    continue;
                }

                label++;
                _labels[origin] = label;
                var head = 0;
                var tail = 0;
                queue[tail++] = origin;
                while (head < tail)
                {
                    var cell = queue[head++];
                    var x = cell % _width;
                    var y = cell / _width;
                    for (var direction = 0; direction < GridMoves.Count; direction++)
                    {
                        var dx = GridMoves.Dx[direction];
                        var dy = GridMoves.Dy[direction];
                        var next = cell + dy * _width + dx;
                        if ((uint)(x + dx) < (uint)_width && (uint)(y + dy) < (uint)_height && _labels[next] == 0 &&
                            Cells.CanStep(x, y, dx, dy))
                        {
                            _labels[next] = label;
                            queue[tail++] = next;
                        }
                    }
                }
            }
        }

        public static MapConnectivity For(IMapGrid grid)
        {
            if (TryGetCached(grid, out var connectivity))
            {
                return connectivity;
            }

            // Concurrent misses on one grid share a single flood fill; other grids build independently.
            lock (BuildLocks.GetValue(grid, _ => new object()))
            {
                if (TryGetCached(grid, out connectivity))
                {
                    return connectivity;
                }

                connectivity = new MapConnectivity(grid);
                Cache.Set(grid, connectivity, Lifetime);
                return connectivity;
            }
        }

        private static bool TryGetCached(IMapGrid grid, [NotNullWhen(true)] out MapConnectivity? connectivity)
        {
            if (Cache.TryGetValue(grid, out MapConnectivity? cached) && cached != null &&
                cached._width == grid.Width && cached._height == grid.Height)
            {
                connectivity = cached;
                return true;
            }

            connectivity = null;
            return false;
        }

        public bool AreConnected(int startX, int startY, int endX, int endY)
        {
            if ((uint)startX >= (uint)_width || (uint)startY >= (uint)_height ||
                (uint)endX >= (uint)_width || (uint)endY >= (uint)_height)
            {
                return false;
            }

            var label = _labels[startY * _width + startX];
            return label != 0 && label == _labels[endY * _width + endX];
        }
    }

    internal readonly struct WalkableCells
    {
        private readonly bool[] _walkable;
        private readonly int _width;
        private readonly int _height;

        // For each cell and each straight direction, how many cells a straight jump from it goes before it
        // stops: on a blocked cell, just past the edge, or on a cell with a forced neighbour in that direction.
        private readonly short[] _right;
        private readonly short[] _left;
        private readonly short[] _down;
        private readonly short[] _up;

        public WalkableCells(bool[] walkable, int width, int height)
        {
            _walkable = walkable;
            _width = width;
            _height = height;
            _right = new short[walkable.Length];
            _left = new short[walkable.Length];
            _down = new short[walkable.Length];
            _up = new short[walkable.Length];
            for (var y = 0; y < height; y++)
            {
                for (var x = width - 1; x >= 0; x--)
                {
                    _right[y * width + x] = (short)(StopsStraight(x, y, 1, 0) ? 0 : x == width - 1 ? 1 : _right[y * width + x + 1] + 1);
                }

                for (var x = 0; x < width; x++)
                {
                    _left[y * width + x] = (short)(StopsStraight(x, y, -1, 0) ? 0 : x == 0 ? 1 : _left[y * width + x - 1] + 1);
                }
            }

            for (var x = 0; x < width; x++)
            {
                for (var y = height - 1; y >= 0; y--)
                {
                    _down[y * width + x] = (short)(StopsStraight(x, y, 0, 1) ? 0 : y == height - 1 ? 1 : _down[(y + 1) * width + x] + 1);
                }

                for (var y = 0; y < height; y++)
                {
                    _up[y * width + x] = (short)(StopsStraight(x, y, 0, -1) ? 0 : y == 0 ? 1 : _up[(y - 1) * width + x] + 1);
                }
            }
        }

        public bool IsWalkable(int x, int y) => (uint)x < (uint)_width && (uint)y < (uint)_height && _walkable[y * _width + x];

        // The same rule as GridMoves.CanStep.
        public bool CanStep(int x, int y, int dx, int dy) =>
            IsWalkable(x + dx, y + dy) && (dx == 0 || dy == 0 || IsWalkable(x + dx, y) || IsWalkable(x, y + dy));

        private bool StopsStraight(int x, int y, int dx, int dy) =>
            !IsWalkable(x, y) || (dx != 0
                ? (IsWalkable(x + dx, y + 1) && !IsWalkable(x, y + 1)) || (IsWalkable(x + dx, y - 1) && !IsWalkable(x, y - 1))
                : (IsWalkable(x + 1, y + dy) && !IsWalkable(x + 1, y)) || (IsWalkable(x - 1, y + dy) && !IsWalkable(x - 1, y)));

        /// <summary>
        /// A straight jump from the walkable cell (x, y): the first cell, from (x, y) on, that is the goal
        /// or has a forced neighbour. False when a blocked cell or the edge comes first.
        /// </summary>
        public bool JumpStraight(int x, int y, int dx, int dy, int endX, int endY, out int jumpX, out int jumpY)
        {
            var index = y * _width + x;
            var run = dx > 0 ? _right[index] : dx < 0 ? _left[index] : dy > 0 ? _down[index] : _up[index];
            var stopX = x + dx * run;
            var stopY = y + dy * run;
            if (IsWalkable(endX, endY) && (dx != 0
                    ? endY == y && (endX - x) * dx >= 0 && (stopX - endX) * dx >= 0
                    : endX == x && (endY - y) * dy >= 0 && (stopY - endY) * dy >= 0))
            {
                jumpX = endX;
                jumpY = endY;
                return true;
            }

            jumpX = stopX;
            jumpY = stopY;
            return IsWalkable(stopX, stopY);
        }
    }
}
