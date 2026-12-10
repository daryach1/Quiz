using Microsoft.VisualStudio.TestTools.UnitTesting;
using HogwartsQuiz.Models;

namespace HogwartsQuiz.Tests
{
    [TestClass]
    public class PlayerTests
    {
        [TestMethod]
        [DataRow("gryffindor", "Гриффиндор")]
        [DataRow("slytherin", "Слизерин")]
        [DataRow("ravenclaw", "Когтевран")]
        [DataRow("hufflepuff", "Пуффендуй")]
        public void HouseName_KnownHouse_ReturnsRussianName(
            string house, string expected)
        {
            var player = new Player
            {
                House = house
            };

            Assert.AreEqual(expected, player.HouseName);
        }

        [TestMethod]
        public void HouseName_UpperCase_ReturnsRussianName()
        {
            var player = new Player
            {
                House = "GRYFFINDOR"
            };

            Assert.AreEqual("Гриффиндор", player.HouseName);
        }

        [TestMethod]
        public void HouseName_UnknownHouse_ReturnsOriginalName()
        {
            var player = new Player
            {
                House = "Unknown"
            };

            Assert.AreEqual("Unknown", player.HouseName);
        }

        [TestMethod]
        public void HouseName_NullHouse_ReturnsDash()
        {
            var player = new Player
            {
                House = null!
            };

            Assert.AreEqual("—", player.HouseName);
        }

        [TestMethod]
        public void Nickname_SetValue_ReturnsCorrectNickname()
        {
            var player = new Player
            {
                Nickname = "Harry"
            };

            Assert.AreEqual("Harry", player.Nickname);
        }
    }
}