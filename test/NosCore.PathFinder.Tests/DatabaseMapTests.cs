//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
// -----------------------------------

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.PathFinder.Api;

namespace NosCore.PathFinder.Tests
{
    [TestClass]
    public class DatabaseMapTests
    {
        [TestMethod]
        [DataRow(0, true)]
        [DataRow(1, false)]
        [DataRow(2, true)]
        [DataRow(4, true)]
        [DataRow(8, true)]
        [DataRow(9, false)]
        [DataRow(16, true)]
        [DataRow(17, false)]
        [DataRow(19, false)]
        public void OnlyTheObstacleBitStopsAWalker(int cell, bool walkable)
        {
            var map = new DatabaseMap([1, 0, 1, 0, (byte)cell]);

            Assert.AreEqual(walkable, map.IsWalkable(0, 0));
        }
    }
}
