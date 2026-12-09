using System.Runtime.Serialization;

namespace HogwartsQuiz.Models
{
    [DataContract]
    public class AnswerOption
    {
        [DataMember(Name = "id")]
        public int Id { get; set; }

        [DataMember(Name = "text")]
        public string Text { get; set; } = string.Empty;
    }
}

