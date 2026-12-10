using System;
using System.Runtime.Serialization;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using HogwartsQuiz.Models;
using HogwartsQuiz.Services;

namespace HogwartsQuiz.Tests
{
    [TestClass]
    public class JsonServiceTests
    {
        [TestMethod]
        public void Serialize_CreateRoomResponse_ReturnsJson()
        {
            var response = new CreateRoomResponse
            {
                Pin = "123456"
            };

            string json = JsonService.Serialize(response);

            Assert.AreEqual(
                "{\"pin\":\"123456\"}", json);
        }

        [TestMethod]
        public void Deserialize_ValidJson_ReturnsRoomPin()
        {
            string json = "{\"pin\":\"123456\"}";

            var response =
                JsonService.Deserialize<CreateRoomResponse>(json);

            Assert.AreEqual("123456", response.Pin);
        }

        [TestMethod]
        public void Deserialize_Leaderboard_ReturnsPlayerData()
        {
            string json =
                "{\"leaderboard\":[{\"rank\":1," +
                "\"nickname\":\"Harry\"," +
                "\"house\":\"gryffindor\"," +
                "\"score\":3500}]}";

            var response =
                JsonService.Deserialize<LeaderboardResponse>(json);

            Assert.HasCount(1, response.Leaderboard);

            var player = response.Leaderboard[0];

            Assert.AreEqual(1, player.Rank);
            Assert.AreEqual("Harry", player.Nickname);
            Assert.AreEqual("gryffindor", player.House);
            Assert.AreEqual(3500, player.Score);
        }

        [TestMethod]
        public void Deserialize_EmptyLeaderboard_ReturnsEmptyList()
        {
            string json = "{\"leaderboard\":[]}";

            var response =
                JsonService.Deserialize<LeaderboardResponse>(json);

            Assert.IsEmpty(response.Leaderboard);
        }

        [TestMethod]
        public void SerializeDeserialize_PreservesData()
        {
            var original = new LeaderboardEntry
            {
                Rank = 1,
                Nickname = "Гарри",
                House = "gryffindor",
                Score = 2500
            };

            string json = JsonService.Serialize(original);

            var result =
                JsonService.Deserialize<LeaderboardEntry>(json);

            Assert.AreEqual(original.Rank, result.Rank);
            Assert.AreEqual(original.Nickname, result.Nickname);
            Assert.AreEqual(original.House, result.House);
            Assert.AreEqual(original.Score, result.Score);
        }

        [TestMethod]
        [DataRow("")]
        [DataRow("   ")]
        [DataRow(null)]
        public void Deserialize_EmptyJson_ThrowsException(
            string? json)
        {
            Assert.ThrowsExactly<SerializationException>(() =>
                JsonService.Deserialize<CreateRoomResponse>(json!));
        }

        [TestMethod]
        public void Deserialize_MissingPin_ThrowsException()
        {
            Assert.ThrowsExactly<SerializationException>(() =>
                JsonService.Deserialize<CreateRoomResponse>("{}"));
        }

        [TestMethod]
        public void Serialize_NullObject_ThrowsException()
        {
            Assert.ThrowsExactly<ArgumentNullException>(() =>
                JsonService.Serialize<CreateRoomResponse>(null!));
        }
    }
}