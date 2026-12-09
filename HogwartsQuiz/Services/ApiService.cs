using HogwartsQuiz.Configuration;
using HogwartsQuiz.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.Serialization;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace HogwartsQuiz.Services
{
    public class ApiService
    {
        // Один HTTP-клиент для всего приложения
        private static readonly HttpClient _httpClient =
            new HttpClient
            {
                Timeout = TimeSpan.FromSeconds(
                    ServerConfig.RequestTimeoutSeconds)
            };

        // Формирование полного адреса запроса
        private static Uri BuildUrl(string endpoint)
        {
            string baseUrl = ServerConfig.ApiBaseUrl;

            if (string.IsNullOrWhiteSpace(baseUrl))
            {
                throw new InvalidOperationException(
                    "Адрес API-сервера не настроен.");
            }

            if (!Uri.TryCreate(
                    baseUrl.TrimEnd('/') + "/",
                    UriKind.Absolute,
                    out Uri? baseUri))
            {
                throw new InvalidOperationException(
                    "Указан некорректный адрес сервера.");
            }

            if (baseUri.Scheme != Uri.UriSchemeHttp &&
                baseUri.Scheme != Uri.UriSchemeHttps)
            {
                throw new InvalidOperationException(
                    "Адрес API должен использовать HTTP или HTTPS.");
            }

            return new Uri(
                baseUri,
                endpoint.TrimStart('/'));
        }

        // Универсальный метод отправки HTTP-запроса
        private async Task<TResponse> SendAsync<TResponse>(
            HttpMethod method,
            string endpoint,
            string? json = null,
            CancellationToken cancellationToken = default)
        {
            Uri url = BuildUrl(endpoint);

            using (var request =
                new HttpRequestMessage(method, url))
            {
                // Ожидаем ответ в формате JSON
                request.Headers.Accept.Add(
                    new MediaTypeWithQualityHeaderValue(
                        "application/json"));

                // Добавляем тело запроса при необходимости
                if (json != null)
                {
                    request.Content = new StringContent(
                        json,
                        Encoding.UTF8,
                        "application/json");
                }

                // Отправляем запрос серверу
                using (HttpResponseMessage response =
                    await _httpClient.SendAsync(
                        request,
                        cancellationToken))
                {
                    // Получаем тело ответа
                    string responseBody =
                        await response.Content.ReadAsStringAsync(
                            cancellationToken);

                    // Проверяем HTTP-код ответа
                    if (!response.IsSuccessStatusCode)
                    {
                        throw new ApiException(
                            response.StatusCode,
                            responseBody);
                    }

                    // Преобразуем JSON в объект C#
                    return JsonService.Deserialize<TResponse>(
                        responseBody);
                }
            }
        }

        // Универсальный GET-запрос
        private Task<TResponse> GetAsync<TResponse>(
            string endpoint,
            CancellationToken cancellationToken = default)
        {
            return SendAsync<TResponse>(
                HttpMethod.Get,
                endpoint,
                null,
                cancellationToken);
        }

        // Универсальный POST-запрос
        private Task<TResponse> PostAsync<TRequest, TResponse>(
            string endpoint,
            TRequest data,
            CancellationToken cancellationToken = default)
        {
            string json = JsonService.Serialize(data);

            return SendAsync<TResponse>(
                HttpMethod.Post,
                endpoint,
                json,
                cancellationToken);
        }

        // Создание новой игровой комнаты
        public async Task<CreateRoomResponse> CreateRoomAsync(
            CreateRoomRequest request,
            CancellationToken cancellationToken = default)
        {
            if (request == null)
            {
                throw new ArgumentNullException(
                    nameof(request));
            }

            // Проверяем параметры интерфейса
            if (request.QuestionCount <= 0)
            {
                throw new ArgumentException(
                    "Количество вопросов должно быть больше нуля.");
            }

            if (request.TimeLimitSeconds <= 0)
            {
                throw new ArgumentException(
                    "Время на ответ должно быть больше нуля.");
            }

            CreateRoomResponse response =
                await PostAsync<
                    CreateRoomRequest,
                    CreateRoomResponse>(
                        "api/rooms",
                        request,
                        cancellationToken);

            // Проверяем полученный от сервера PIN
            if (!IsValidPin(response.Pin))
            {
                throw new SerializationException(
                    "Сервер вернул некорректный PIN-код.");
            }

            return response;
        }

        // Получение итогового рейтинга
        public async Task<List<LeaderboardEntry>>
            GetLeaderboardAsync(
                string pin,
                CancellationToken cancellationToken = default)
        {
            if (!IsValidPin(pin))
            {
                throw new ArgumentException(
                    "PIN-код должен содержать 6 цифр.",
                    nameof(pin));
            }

            string endpoint =
                $"api/rooms/{pin}/leaderboard";

            // Предварительно ожидаем JSON-массив участников.
            // Формат необходимо согласовать с backend.
            return await GetAsync<List<LeaderboardEntry>>(
                endpoint,
                cancellationToken);
        }

        // Проверка формата PIN-кода
        private static bool IsValidPin(string? pin)
        {
            return pin != null &&
                   pin.Length == 6 &&
                   pin.All(symbol =>
                       symbol >= '0' && symbol <= '9');
        }


        public Task<List<LeaderboardEntry>>
        GetFinalLeaderboardAsync(string pin,
            CancellationToken cancellationToken = default)
        {
            return GetLeaderboardAsync(
                pin,
                cancellationToken);
        }

    }
}

