
namespace HogwartsQuiz.Models
{
    public class Player
    {
        public string Id { get; set; } = "";
        public string Nickname { get; set; } = "";
        public string House { get; set; } = "";
        public int Score { get; set; }
        public int Rank { get; set; }
        public int CorrectAnswers { get; set; }
        public string HouseName => House switch
        {
            "Gryffindor" => "Гриффиндор",
            "Slytherin" => "Слизерин",
            "Ravenclaw" => "Когтевран",
            "Hufflepuff" => "Пуффендуй",
            _ => House
        };
    }
}
