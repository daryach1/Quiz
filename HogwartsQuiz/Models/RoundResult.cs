
using System.Collections.Generic;
using System.Runtime.Serialization;

namespace HogwartsQuiz.Models
{
    [DataContract]
    public class RoundResult
    {
        // Идентификатор правильного ответа
        [DataMember(Name = "correct_option_id",
                    IsRequired = true)]
        public int CorrectOptionId { get; set; }

        // Рейтинг участников после завершения раунда
        [DataMember(Name = "leaderboard",
                    IsRequired = true)]
        public List<LeaderboardEntry> Leaderboard { get; set; }
            = new List<LeaderboardEntry>();
    }
}
