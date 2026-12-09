using System.Runtime.Serialization;

namespace HogwartsQuiz.Models
{
    [DataContract]
    public class LeaderboardEntry
    {
        // Место участника в рейтинге
        [DataMember(Name = "rank")]
        public int Rank { get; set; }

        // Никнейм участника
        [DataMember(Name = "nickname")]
        public string Nickname { get; set; } = string.Empty;

        // Факультет участника
        [DataMember(Name = "house")]
        public string House { get; set; } = string.Empty;

        // Общее количество набранных баллов
        [DataMember(Name = "score")]
        public int Score { get; set; }

        // Название факультета на русском языке
        public string HouseName
        {
            get
            {
                switch (House)
                {
                    case "Gryffindor":
                        return "Гриффиндор";

                    case "Slytherin":
                        return "Слизерин";

                    case "Ravenclaw":
                        return "Когтевран";

                    case "Hufflepuff":
                        return "Пуффендуй";

                    default:
                        return House;
                }
            }
        }
    }
}
