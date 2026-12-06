//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
// -----------------------------------
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.PathFinder.Brushfire;
using NosCore.PathFinder.Heuristic;
using NosCore.PathFinder.Pathfinder;

namespace NosCore.PathFinder.Tests
{
    [TestClass]
    public class SearchBoundaryTests
    {
        private static readonly OctileDistanceHeuristic Heuristic = new();

        private static TestMap SplitMap() => new(
        [
            [0, 0, 1, 0, 0],
            [0, 0, 1, 0, 0],
            [0, 0, 1, 0, 0],
        ]);

        private static TestMap OpenMap() => new(
        [
            [0, 0, 0, 0, 0],
            [0, 0, 0, 0, 0],
            [0, 0, 0, 0, 0],
        ]);

        private static TestMap OpenMap(int size)
        {
            var rows = new byte[size][];
            for (var y = 0; y < size; y++)
            {
                rows[y] = new byte[size];
            }

            return new TestMap(rows);
        }

        [TestMethod]
        public void JumpListIsEmptyFromAnUnwalkableStart()
        {
            var pathfinder = new JumpPointSearchPathfinder(SplitMap(), Heuristic);

            Assert.IsFalse(pathfinder.GetJumpList((2, 1), (0, 1)).Any());
        }

        [TestMethod]
        public void JumpListIsEmptyToAnUnwalkableEnd()
        {
            var pathfinder = new JumpPointSearchPathfinder(SplitMap(), Heuristic);

            Assert.IsFalse(pathfinder.GetJumpList((0, 1), (2, 1)).Any());
        }

        [TestMethod]
        public void JumpListIsEmptyWhenTheSearchExhaustsTheArea()
        {
            var pathfinder = new JumpPointSearchPathfinder(SplitMap(), Heuristic);

            Assert.IsFalse(pathfinder.GetJumpList((0, 1), (4, 1)).Any());
        }

        [TestMethod]
        public void JumpReachesTheGoalInAStraightLine()
        {
            var pathfinder = new JumpPointSearchPathfinder(OpenMap(), Heuristic);

            Assert.AreEqual(((short)4, (short)1), pathfinder.Jump((1, 1), (0, 1), (4, 1)));
        }

        [TestMethod]
        public void JumpStopsAtAWall()
        {
            var pathfinder = new JumpPointSearchPathfinder(SplitMap(), Heuristic);

            Assert.IsNull(pathfinder.Jump((1, 1), (0, 1), (4, 1)));
        }

        [TestMethod]
        public void JumpWithoutADirectionFindsNothing()
        {
            var pathfinder = new JumpPointSearchPathfinder(OpenMap(), Heuristic);

            Assert.IsNull(pathfinder.Jump((1, 1), (1, 1), (4, 1)));
        }

        [TestMethod]
        public void SearchesKeepWorkingAfterAMapTooLargeToRetainBuffers()
        {
            var large = new JumpPointSearchPathfinder(OpenMap(600), Heuristic);
            var small = new JumpPointSearchPathfinder(OpenMap(), Heuristic);

            var largeJumps = large.GetJumpList((0, 0), (5, 5));
            var smallJumps = small.GetJumpList((0, 0), (4, 2));

            Assert.AreEqual(((short)5, (short)5), largeJumps.Last());
            Assert.AreEqual(((short)4, (short)2), smallJumps.Last());
            Assert.AreEqual(((short)5, (short)5), large.GetJumpList((0, 0), (5, 5)).Last());
        }

        [TestMethod]
        public void ConnectivityRejectsCellsOutsideTheMap()
        {
            var connectivity = MapConnectivity.For(OpenMap());

            Assert.IsFalse(connectivity.AreConnected(-1, 0, 0, 0));
            Assert.IsFalse(connectivity.AreConnected(0, 0, 5, 0));
            Assert.IsFalse(connectivity.AreConnected(0, 3, 0, 0));
            Assert.IsFalse(connectivity.AreConnected(0, 0, 0, -1));
            Assert.IsTrue(connectivity.AreConnected(0, 0, 4, 2));
        }

        [TestMethod]
        public void ConnectivityOfOneGridIsBuiltOnce()
        {
            var map = OpenMap();

            Assert.AreSame(MapConnectivity.For(map), MapConnectivity.For(map));
        }

        [TestMethod]
        public void FlowFieldKeepsTheBrushFireOriginAndSize()
        {
            var map = OpenMap();
            var brushFire = map.LoadBrushFire((2, 1), Heuristic);

            var flowField = brushFire.GetFlowField(map);

            Assert.AreEqual(((short)2, (short)1), flowField.Origin);
            Assert.AreEqual(brushFire.Width, flowField.Width);
            Assert.AreEqual(brushFire.Length, flowField.Height);
            Assert.IsNull(flowField[2, 1]);
        }

        [TestMethod]
        public void GoalBasedStopsWhenTheBrushFireOffersNoCloserCell()
        {
            var map = OpenMap();
            var brushFire = new BrushFire((4, 1), new Dictionary<(short X, short Y), double> { [(0, 1)] = 4 }, map.Width, map.Height);
            var pathfinder = new GoalBasedPathfinder(map, Heuristic, brushFire);

            Assert.IsFalse(pathfinder.FindPath((0, 1), (4, 1)).Any());
        }
    }
}
