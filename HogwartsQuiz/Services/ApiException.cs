using System;
using System.Net;

namespace HogwartsQuiz.Services
{
    public class ApiException : Exception
    {
        // HTTP-код ошибки
        public HttpStatusCode StatusCode { get; }

        // Исходный ответ сервера
        public string ResponseBody { get; }

        public ApiException(
            HttpStatusCode statusCode,
            string responseBody)
            : base(GetErrorMessage(statusCode))
        {
            StatusCode = statusCode;
            ResponseBody = responseBody;
        }

        // Получение понятного сообщения об ошибке
        private static string GetErrorMessage(
            HttpStatusCode statusCode)
        {
            switch ((int)statusCode)
            {
                case 400:
                    return "Некорректный запрос к серверу.";

                case 401:
                    return "Необходима авторизация.";

                case 403:
                    return "Недостаточно прав для выполнения действия.";

                case 404:
                    return "Игровая комната или ресурс не найдены.";

                case 409:
                    return "Конфликт данных на сервере.";

                case 410:
                    return "Время выполнения действия истекло.";

                case 429:
                    return "Повторный запрос или превышение лимита.";

                case 500:
                    return "Внутренняя ошибка сервера.";

                case 502:
                    return "Сервер временно недоступен.";

                case 503:
                    return "Сервис временно недоступен.";

                default:
                    return $"Ошибка сервера: {(int)statusCode}.";
            }
        }
    }
}