using System.Runtime.Serialization;

namespace HogwartsQuiz.Models
{
    [DataContract]
    public class CreateRoomRequest
    {
        // Количество вопросов в викторине
        [DataMember(Name = "question_count")]
        public int QuestionCount { get; set; }

        // Время на ответ в секундах
        [DataMember(Name = "time_limit_sec")]
        public int TimeLimitSeconds { get; set; }
    }
}
