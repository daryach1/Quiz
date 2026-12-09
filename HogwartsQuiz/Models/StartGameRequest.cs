using System.Runtime.Serialization;

namespace HogwartsQuiz.Models
{
    [DataContract]
    public class StartGameRequest
    {
        // PIN-код игровой комнаты
        [DataMember(Name = "room_pin")]
        public string RoomPin { get; set; } = string.Empty;
    }
}