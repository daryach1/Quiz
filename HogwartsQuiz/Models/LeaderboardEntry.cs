
using System.Text.Json.Serialization;

namespace HogwartsQuiz.Models
{
    public class LeaderboardEntry
    {
        [JsonPropertyName("rank")]
        public int Rank { get; set; }

        [JsonPropertyName("nickname")]
        public string Nickname { get; set; }
            = string.Empty;

        [JsonPropertyName("house")]
        public string House { get; set; }
            = string.Empty;

        [JsonPropertyName("score")]
        public int Score { get; set; }

        // Название факультета для интерфейса
        [JsonIgnore]
        public string HouseDisplayName =>
            House?.ToLowerInvariant() switch
            {
                "gryffindor" => "Гриффиндор",
                "slytherin" => "Слизерин",
                "ravenclaw" => "Когтевран",
                "hufflepuff" => "Пуффендуй",
                _ => House ?? "—"
            };

        // Цвет призового места
        [JsonIgnore]
        public string RankColor => Rank switch
        {
            1 => "#FFDB58",
            2 => "#C0C9D8",
            3 => "#CD9568",
            _ => "#FFFFFF"
        };
    }
}
