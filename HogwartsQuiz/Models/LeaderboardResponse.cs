using System.Collections.Generic;
using System.Runtime.Serialization;

namespace HogwartsQuiz.Models
{
    [DataContract]
    public class LeaderboardResponse
    {
        [DataMember(Name = "leaderboard",
            IsRequired = true)]
        public List<LeaderboardEntry> Leaderboard
        {
            get;
            set;
        } = new List<LeaderboardEntry>();
    }
}