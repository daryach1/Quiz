using System.Collections.Generic;
using System.Runtime.Serialization;

namespace HogwartsQuiz.Models
{
    [DataContract]
    public class Question
    {
        [DataMember(Name = "question_id")]
        public int Id { get; set; }

        [DataMember(Name = "question_number")]
        public int QuestionNumber { get; set; }

        [DataMember(Name = "total_questions")]
        public int TotalQuestions { get; set; }

        [DataMember(Name = "text")]
        public string Text { get; set; } = string.Empty;

        [DataMember(Name = "options")]
        public List<AnswerOption> Options { get; set; }
            = new List<AnswerOption>();

        [DataMember(Name = "time_limit_sec")]
        public int TimeLimitSeconds { get; set; }
    }
}
