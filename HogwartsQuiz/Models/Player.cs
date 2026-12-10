
namespace HogwartsQuiz.Models
{
    public class Player
    {
        public string Id { get; set; } = string.Empty;

        public string Nickname { get; set; } = string.Empty;

        public string House { get; set; } = string.Empty;

        // Название факультета для отображения в интерфейсе
        public string HouseName =>
            House?.ToLowerInvariant() switch
            {
                "gryffindor" => "Гриффиндор",
                "slytherin" => "Слизерин",
                "ravenclaw" => "Когтевран",
                "hufflepuff" => "Пуффендуй",
                _ => House ?? "—"
            };
    }
}
