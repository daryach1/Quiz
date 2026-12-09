using System.Runtime.Serialization;

namespace HogwartsQuiz.Models
{
    [DataContract]
    public class CreateRoomResponse
    {
        // PIN-код созданной комнаты
        [DataMember(Name = "pin", IsRequired = true)]
        public string Pin { get; set; } = string.Empty;
    }
}