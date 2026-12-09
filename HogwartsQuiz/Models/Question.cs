
namespace HogwartsQuiz.Models
{
    public class Question
    {
        public int Id { get; set; }
        public string Text { get; set; } = "";
        public string[] Options { get; set; } = [];
        public int CorrectOptionId { get; set; }
        public int Difficulty { get; set; }
    }
}
