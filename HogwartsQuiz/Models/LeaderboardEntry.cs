using System.Runtime.Serialization;

namespace HogwartsQuiz.Models
{
    [DataContract]
    public class LeaderboardEntry
    {
        [DataMember(Name = "rank")]
        public int Rank { get; set; }

        [DataMember(Name = "nickname")]
        public string Nickname { get; set; }
            = string.Empty;

        [DataMember(Name = "house")]
        public string House { get; set; }
            = string.Empty;

        [DataMember(Name = "score")]
        public int Score { get; set; }

        // Название факультета для интерфейса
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
        public string RankColor => Rank switch
        {
            1 => "#FFDB58",
            2 => "#C0C9D8",
            3 => "#CD9568",
            _ => "#FFFFFF"
        };
    }
}