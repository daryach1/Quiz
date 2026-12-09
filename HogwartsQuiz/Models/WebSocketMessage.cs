using System.Runtime.Serialization;

namespace HogwartsQuiz.Models
{
    [DataContract]
    public class WebSocketMessage<T>
    {
        // Название события
        [DataMember(Name = "event", IsRequired = true)]
        public string Event { get; set; } = string.Empty;

        // Данные события
        [DataMember(Name = "data", IsRequired = true)]
        public T Data { get; set; } = default!;
    }
}