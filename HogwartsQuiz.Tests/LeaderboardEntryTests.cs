using Microsoft.VisualStudio.TestTools.UnitTesting;
using HogwartsQuiz.Models;

namespace HogwartsQuiz.Tests
{
    [TestClass]
    public class LeaderboardEntryTests
    {
        [TestMethod]
        [DataRow("gryffindor", "Гриффиндор")]
        [DataRow("slytherin", "Слизерин")]
        [DataRow("ravenclaw", "Когтевран")]
        [DataRow("hufflepuff", "Пуффендуй")]
        [DataRow("GRYFFINDOR", "Гриффиндор")]
        [DataRow("Unknown", "Unknown")]
        public void HouseDisplayName_ReturnsCorrectName(
            string house, string expected)
        {
            var entry = new LeaderboardEntry
            {
                House = house
            };

            Assert.AreEqual(expected, entry.HouseDisplayName);
        }

        [TestMethod]
        public void HouseDisplayName_NullHouse_ReturnsDash()
        {
            var entry = new LeaderboardEntry
            {
                House = null!
            };

            Assert.AreEqual("—", entry.HouseDisplayName);
        }

        [TestMethod]
        [DataRow(1, "#FFDB58")]
        [DataRow(2, "#C0C9D8")]
        [DataRow(3, "#CD9568")]
        [DataRow(4, "#FFFFFF")]
        [DataRow(5, "#FFFFFF")]
        public void RankColor_ReturnsCorrectColor(
            int rank, string expected)
        {
            var entry = new LeaderboardEntry
            {
                Rank = rank
            };

            Assert.AreEqual(expected, entry.RankColor);
        }

        [TestMethod]
        public void LeaderboardEntry_StoresCorrectValues()
        {
            var entry = new LeaderboardEntry
            {
                Rank = 1,
                Nickname = "Harry",
                House = "gryffindor",
                Score = 3500
            };

            Assert.AreEqual(1, entry.Rank);
            Assert.AreEqual("Harry", entry.Nickname);
            Assert.AreEqual("gryffindor", entry.House);
            Assert.AreEqual(3500, entry.Score);
        }
    }
}