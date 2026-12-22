//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
// -----------------------------------

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.PathFinder.Heuristic;
using NosCore.PathFinder.Interfaces;
using NosCore.PathFinder.Pathfinder;
using VerifyMSTest;

namespace NosCore.PathFinder.Tests
{
    [TestClass]
    public class JumpPointSearchPathfinderTests : VerifyBase
    {
        private readonly TestMap _map = TestHelper.SimpleMap;

        private readonly JumpPointSearchPathfinder _jumpPointSearchPathfinder;
        private readonly (short X, short Y) _characterPosition;

        public JumpPointSearchPathfinderTests()
        {
            _characterPosition = (6, 10);
            _jumpPointSearchPathfinder = new JumpPointSearchPathfinder(_map, new OctileDistanceHeuristic());
        }

        [TestMethod]
        public Task Test_JumpPointSearchPathfinder()
        {
            var image = new MapCanvas(_map.Width * TestHelper.Scale, _map.Height * TestHelper.Scale);
            (short X, short Y) target = (15, 16);
            var listPixel = new List<Rgba>();
            TestHelper.DrawMap(_map, TestHelper.Scale, listPixel, image, target, _characterPosition);

            var jumps = _jumpPointSearchPathfinder.GetJumpList(target, _characterPosition).ToList();
            var path = _jumpPointSearchPathfinder.FindPath(target, _characterPosition).ToList();

            foreach (var (x, y) in path)
            {
                if ((x, y) != target && (x, y) != _characterPosition)
                {
                    var color = jumps.Contains((x, y)) ? Colors.DeepPink : Colors.LightPink;
                    image.FillRect(x * TestHelper.Scale, y * TestHelper.Scale, TestHelper.Scale, TestHelper.Scale, color);
                    image.DrawTextCentered(x * TestHelper.Scale + TestHelper.Scale / 2f,
                        y * TestHelper.Scale + TestHelper.Scale / 2f,
                        Array.IndexOf(path.ToArray(), (x, y)).ToString(), Colors.Black);
                    listPixel.Add(color);
                }
            }

            return TestHelper.VerifyFile("jump-point-search-pathfinder.png", image, listPixel, "Jump Point Search Pathfinder (break at walls)");
        }

        [TestMethod]
        public void ACachedPathStartsOnTheFirstStepLikeAFreshOne()
        {
            var pathfinder = new JumpPointSearchPathfinder(Walled(new[]
            {
                new byte[] { 0, 0, 0, 0, 0, 0 },
            }), new OctileDistanceHeuristic());
            var fresh = pathfinder.FindPath((1, 1), (6, 1)).ToList();

            var cached = pathfinder.FindPath(fresh[0], (6, 1)).ToList();

            CollectionAssert.AreEqual(fresh.Skip(1).ToList(), cached);
        }

        [TestMethod]
        public void PathsFromTwoStartsToOneGoalAreBothReused()
        {
            var heuristic = new CountingHeuristic();
            var pathfinder = new JumpPointSearchPathfinder(Walled(new[]
            {
                new byte[] { 0, 0, 0, 0, 0, 0 },
                new byte[] { 0, 1, 1, 1, 1, 0 },
                new byte[] { 0, 0, 0, 0, 0, 0 },
            }), heuristic);
            var top = pathfinder.FindPath((1, 1), (6, 3)).ToList();
            var bottom = pathfinder.FindPath((1, 3), (6, 3)).ToList();
            var searched = heuristic.Calls;

            CollectionAssert.AreEqual(top.Skip(1).ToList(), pathfinder.FindPath(top[0], (6, 3)).ToList());
            CollectionAssert.AreEqual(bottom.Skip(1).ToList(), pathfinder.FindPath(bottom[0], (6, 3)).ToList());
            Assert.AreEqual(searched, heuristic.Calls, "both answers must come from the cache, not a new search");
        }

        [TestMethod]
        public void AJumpWithALongerStrideStillWalksCellByCell()
        {
            var pathfinder = new JumpPointSearchPathfinder(Walled(new[]
            {
                new byte[] { 0, 0, 0, 0, 0, 0 },
            }), new OctileDistanceHeuristic());

            Assert.IsNull(pathfinder.Jump((3, 1), (1, 1), (6, 1)));
        }

        [TestMethod]
        public void AJumpTowardABlockedGoalFindsNothing()
        {
            var pathfinder = new JumpPointSearchPathfinder(Walled(new[]
            {
                new byte[] { 0, 0, 1, 0 },
            }), new OctileDistanceHeuristic());

            Assert.IsNull(pathfinder.Jump((2, 1), (1, 1), (3, 1)));
        }

        private sealed class CountingHeuristic : IHeuristic
        {
            private readonly OctileDistanceHeuristic _inner = new();

            public int Calls { get; private set; }

            public double GetDistance((short X, short Y) fromValuedCell, (short X, short Y) toValuedCell)
            {
                Calls++;
                return _inner.GetDistance(fromValuedCell, toValuedCell);
            }
        }

        [TestMethod]
        public void TwoMapsDoNotShareCachedPaths()
        {
            var open = new JumpPointSearchPathfinder(Walled(new[]
            {
                new byte[] { 0, 0, 0, 0, 0 },
                new byte[] { 0, 0, 0, 0, 0 },
            }), new OctileDistanceHeuristic());
            var blocked = new JumpPointSearchPathfinder(Walled(new[]
            {
                new byte[] { 0, 0, 1, 0, 0 },
                new byte[] { 0, 0, 0, 0, 0 },
            }), new OctileDistanceHeuristic());

            var straight = open.FindPath((1, 1), (5, 1)).ToList();
            var around = blocked.FindPath(straight[0], (5, 1)).ToList();

            Assert.Contains(((short)3, (short)1), straight);
            Assert.DoesNotContain(((short)3, (short)1), around, "the blocked map must not reuse the open map's path through its wall");
            Assert.AreEqual(((short)5, (short)1), around.Last());
        }

        private static TestMap Walled(byte[][] inside)
        {
            var width = inside[0].Length + 2;
            var wall = Enumerable.Repeat((byte)1, width).ToArray();
            return new TestMap(new[] { wall }
                .Concat(inside.Select(row => new byte[] { 1 }.Concat(row).Append((byte)1).ToArray()))
                .Append(wall)
                .ToArray());
        }
    }
}
