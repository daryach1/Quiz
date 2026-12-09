using System;
using System.IO;
using System.Text;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace HogwartsQuiz.Services
{
    public static class JsonService
    {
        // Преобразование объекта C# в JSON
        public static string Serialize<T>(T data)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            var serializer =
                new DataContractJsonSerializer(typeof(T));

            using (var stream = new MemoryStream())
            {
                serializer.WriteObject(stream, data);

                return Encoding.UTF8.GetString(
                    stream.ToArray());
            }
        }

        // Преобразование JSON в объект C#
        public static T Deserialize<T>(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                throw new SerializationException(
                    "Сервер вернул пустой JSON.");
            }

            var serializer =
                new DataContractJsonSerializer(typeof(T));

            byte[] bytes = Encoding.UTF8.GetBytes(json);

            using (var stream = new MemoryStream(bytes))
            {
                object? result = serializer.ReadObject(stream);

                if (result is T typedResult)
                {
                    return typedResult;
                }

                throw new SerializationException(
                    "Не удалось преобразовать JSON в объект.");
            }
        }
    }
}