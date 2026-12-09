
namespace HogwartsQuiz.Models
{
    public class Player
    {
        public string Id { get; set; } = string.Empty;

        public string Nickname { get; set; } = string.Empty;

        public string House { get; set; } = string.Empty;

        // Название факультета для отображения в интерфейсе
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
