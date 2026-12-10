
using System;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.WebSockets;
using System.Runtime.Serialization;
using System.Text.Json;

namespace HogwartsQuiz.Services
{
    public static class ErrorMessageService
    {
        // Получение понятного сообщения об ошибке
        public static string GetMessage(Exception exception)
        {
            return exception.ToString();
            // Тип ошибки для диагностики разработчиком
            Debug.WriteLine(exception.GetType().FullName);

            switch (exception)
            {
                case ApiException apiException:

                    return GetHttpErrorMessage(
                        apiException.StatusCode);

                case HttpRequestException httpException:

                    if (httpException.StatusCode.HasValue)
                    {
                        return GetHttpErrorMessage(
                            httpException.StatusCode.Value);
                    }

                    return "Не удалось подключиться к серверу. " +
                           "Проверьте сетевое подключение.";

                case WebSocketException:

                    return "Соединение с игровым сервером " +
                           "недоступно или было потеряно.";

                case TimeoutException:

                    return "Превышено время ожидания сервера.";

                case OperationCanceledException:

                    return "Операция отменена или превышено " +
                           "время ожидания сервера.";

                case JsonException:

                    return "Сервер вернул данные " +
                           "в некорректном формате.";

                case SerializationException:

                    return "Не удалось обработать данные, " +
                           "полученные от сервера.";

                case InvalidOperationException:

                    return exception.Message;

                case ArgumentException:

                    return exception.Message;

                default:

                    return "Произошла непредвиденная ошибка. " +
                           "Попробуйте выполнить действие позже.";
            }
        }

        // Обработка HTTP-кодов
        private static string GetHttpErrorMessage(
            HttpStatusCode statusCode)
        {
            switch ((int)statusCode)
            {
                case 400:

                    return "Сервер отклонил запрос. " +
                           "Проверьте введённые данные.";

                case 401:

                    return "Необходима авторизация.";

                case 403:

                    return "Недостаточно прав для " +
                           "выполнения действия.";

                case 404:

                    return "Запрашиваемый ресурс " +
                           "не найден на сервере.";

                case 408:

                    return "Превышено время ожидания запроса.";

                case 409:

                    return "Действие невозможно " +
                           "в текущем состоянии игры.";

                case 422:

                    return "Сервер не смог обработать " +
                           "переданные данные.";

                case 429:

                    return "Слишком много запросов. " +
                           "Попробуйте немного позже.";

                case 500:

                    return "Внутренняя ошибка сервера.";

                case 502:

                    return "Ошибка взаимодействия серверов.";

                case 503:

                    return "Сервер временно недоступен.";

                case 504:

                    return "Сервер не ответил вовремя.";

                default:

                    return $"Ошибка сервера. " +
                           $"Код: {(int)statusCode}.";
            }
        }
    }
}
