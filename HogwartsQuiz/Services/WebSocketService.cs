
using System;
using System.IO;
using System.Linq;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using HogwartsQuiz.Configuration;
using HogwartsQuiz.Models;

namespace HogwartsQuiz.Services
{
    public class WebSocketService : IAsyncDisposable
    {
        // Текущее WebSocket-соединение
        private ClientWebSocket? _socket;

        // Управление временем жизни соединения
        private CancellationTokenSource? _connectionCts;

        // Фоновая задача получения сообщений
        private Task? _receiveTask;

        // Защита от одновременной отправки сообщений
        private readonly SemaphoreSlim _sendLock =
            new SemaphoreSlim(1, 1);

        // Защита операций подключения и отключения
        private readonly SemaphoreSlim _lifecycleLock =
            new SemaphoreSlim(1, 1);

        // Текущее состояние подключения
        public ConnectionState State { get; private set; }
            = ConnectionState.Disconnected;

        // Проверка подключения
        public bool IsConnected =>
            _socket?.State == WebSocketState.Open;

        // Событие изменения состояния подключения
        public event Action<ConnectionState>?
            ConnectionStateChanged;

        // Получение нового вопроса
        public event Action<Question>?
            NewQuestionReceived;

        // Получение результатов раунда
        public event Action<RoundResult>?
            RoundResultReceived;

        // Получение исходного JSON
        public event Action<string>?
            MessageReceived;

        // Получение сообщения об ошибке
        public event Action<string>?
            ErrorOccurred;

        public event Action? GameFinished;

        public event Action<int>? PlayerCountChanged;

        // Максимальный размер одного сообщения
        private const int MaxMessageSize = 1024 * 1024;

        // Изменение состояния подключения
        private void SetState(ConnectionState state)
        {
            if (State == state)
            {
                return;
            }

            State = state;

            ConnectionStateChanged?.Invoke(state);
        }

        // Проверка адреса WebSocket
        private static Uri GetServerUri(string pin)
        {
            string url =
                $"ws://185.81.182.35:8000/api/ws/host/{pin}";

            return new Uri(url);
        }        // Подключение к серверу
        public async Task ConnectAsync(
            string pin,
            CancellationToken cancellationToken = default)
        {
            await _lifecycleLock.WaitAsync(cancellationToken);

            try
            {
                // Проверяем адрес сервера
                Uri uri = GetServerUri(pin);

                // Завершаем предыдущее соединение
                await DisconnectCoreAsync();

                _connectionCts =
                    new CancellationTokenSource();

                SetState(ConnectionState.Connecting);

                try
                {
                    using var timeoutCts =
                        CancellationTokenSource
                            .CreateLinkedTokenSource(
                                cancellationToken,
                                _connectionCts.Token);

                    timeoutCts.CancelAfter(
                        TimeSpan.FromSeconds(
                            ServerConfig.RequestTimeoutSeconds));

                    _socket = await OpenSocketAsync(
                        uri,
                        timeoutCts.Token);

                    SetState(ConnectionState.Connected);

                    // Запускаем фоновое получение сообщений
                    _receiveTask = Task.Run(() =>
                        ReceiveLoopAsync(
                            uri,
                            _connectionCts.Token));
                }
                catch (Exception ex)
                {
                    _socket?.Dispose();
                    _socket = null;

                    _connectionCts.Dispose();
                    _connectionCts = null;

                    if (cancellationToken.IsCancellationRequested)
                    {
                        SetState(ConnectionState.Disconnected);
                    }
                    else
                    {
                        SetState(ConnectionState.Failed);

                        ErrorOccurred?.Invoke(
                            "Ошибка подключения: " +
                            ErrorMessageService.GetMessage(ex));
                    }

                    throw;
                }
            }
            finally
            {
                _lifecycleLock.Release();
            }
        }

        // Создание нового WebSocket-соединения
        private static async Task<ClientWebSocket>
            OpenSocketAsync(
                Uri uri,
                CancellationToken cancellationToken)
        {
            var socket = new ClientWebSocket();

            socket.Options.KeepAliveInterval =
                TimeSpan.FromSeconds(5);

            try
            {
                await socket.ConnectAsync(
                    uri,
                    cancellationToken);

                return socket;
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        }

        // Основной цикл получения сообщений
        private async Task ReceiveLoopAsync(
            Uri uri,
            CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                ClientWebSocket? socket = _socket;

                if (socket == null)
                {
                    break;
                }

                try
                {
                    // Получаем одно полное сообщение
                    string? json = await ReceiveMessageAsync(
                        socket,
                        cancellationToken);

                    // Сервер закрыл соединение
                    if (json == null)
                    {
                        if (socket.CloseStatus ==
                            WebSocketCloseStatus.NormalClosure)
                        {
                            SetState(
                                ConnectionState.Disconnected);

                            break;
                        }

                        throw new WebSocketException(
                            "Соединение с сервером закрыто.");
                    }

                    // Обрабатываем полученное сообщение
                    ProcessMessage(json);
                }
                catch (OperationCanceledException)
                    when (cancellationToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    if (cancellationToken.IsCancellationRequested)
                    {
                        break;
                    }

                    ErrorOccurred?.Invoke(
                        "Ошибка получения сообщений: " +
                        ErrorMessageService.GetMessage(ex));

                    bool restored = await ReconnectAsync(
                        uri,
                        cancellationToken);

                    if (!restored)
                    {
                        break;
                    }
                }
            }
        }

        // Получение полного WebSocket-сообщения
        private static async Task<string?>
            ReceiveMessageAsync(
                ClientWebSocket socket,
                CancellationToken cancellationToken)
        {
            byte[] buffer = new byte[4096];

            using var stream = new MemoryStream();

            WebSocketReceiveResult result;

            do
            {
                result = await socket.ReceiveAsync(
                    new ArraySegment<byte>(buffer),
                    cancellationToken);

                // Сервер отправил команду закрытия
                if (result.MessageType ==
                    WebSocketMessageType.Close)
                {
                    return null;
                }

                // Работаем только с текстовыми JSON-сообщениями
                if (result.MessageType !=
                    WebSocketMessageType.Text)
                {
                    throw new WebSocketException(
                        "Получен неподдерживаемый тип сообщения.");
                }

                stream.Write(
                    buffer,
                    0,
                    result.Count);

                // Защита от слишком больших сообщений
                if (stream.Length > MaxMessageSize)
                {
                    throw new WebSocketException(
                        "Превышен допустимый размер сообщения.");
                }

            } while (!result.EndOfMessage);

            return Encoding.UTF8.GetString(
                stream.ToArray());
        }

        // Обработка полученного JSON
        private void ProcessMessage(string json)
        {
            try
            {
                using JsonDocument document =
                    JsonDocument.Parse(json);

                JsonElement root =
                    document.RootElement;

                if (root.ValueKind != JsonValueKind.Object ||
                    !root.TryGetProperty(
                        "event",
                        out JsonElement eventElement) ||
                    eventElement.ValueKind !=
                        JsonValueKind.String)
                {
                    ErrorOccurred?.Invoke(
                        "Получено сообщение без названия события.");

                    return;
                }

                string? eventName =
                    eventElement.GetString();

                // Передаём исходное сообщение
                MessageReceived?.Invoke(json);
                Debug.WriteLine("WS получено: " + json);

                switch (eventName)
                {
                    // Новый игровой вопрос
                    case "new_question":

                        var questionMessage =
                            JsonService.Deserialize<
                                WebSocketMessage<Question>>(json);

                        if (questionMessage.Data == null)
                        {
                            ErrorOccurred?.Invoke(
                                "Сервер не передал данные вопроса.");

                            return;
                        }

                        NewQuestionReceived?.Invoke(
                            questionMessage.Data);

                        break;
                    case "game_finished":
                        GameFinished?.Invoke();
                        break;
                    // Результаты завершённого раунда
                    case "round_result":

                        var resultMessage =
                            JsonService.Deserialize<
                                WebSocketMessage<RoundResult>>(json);

                        if (resultMessage.Data == null)
                        {
                            ErrorOccurred?.Invoke(
                                "Сервер не передал результаты раунда.");

                            return;
                        }

                        RoundResultReceived?.Invoke(
                            resultMessage.Data);

                        break;
                    case "error":

                        ErrorOccurred?.Invoke(
                            "Ошибка сервера: " +
                            root.GetRawText());

                        break;
                    case "player_count":

                        int count = root
                            .GetProperty("data")
                            .GetProperty("count")
                            .GetInt32();

                        PlayerCountChanged?.Invoke(count);

                        break;
                    default:

                        Debug.WriteLine(
                            $"Необработанное событие: {eventName}");

                        break;
                }
            }
            catch (Exception ex)
            {
                ErrorOccurred?.Invoke(
                    "Ошибка обработки сообщения: " +
                    ErrorMessageService.GetMessage(ex));
            }
        }

        // Универсальная отправка команды серверу
        public async Task SendAsync<T>(
            string eventName,
            T data,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(eventName))
            {
                throw new ArgumentException(
                    "Название события не указано.",
                    nameof(eventName));
            }

            var message = new WebSocketMessage<T>
            {
                Event = eventName,
                Data = data
            };

            // Преобразуем сообщение в JSON
            string json =
                JsonService.Serialize(message);

            byte[] bytes =
                Encoding.UTF8.GetBytes(json);

            await _sendLock.WaitAsync(cancellationToken);

            try
            {
                ClientWebSocket? socket = _socket;

                if (socket == null ||
                    socket.State != WebSocketState.Open)
                {
                    throw new InvalidOperationException(
                        "Нет подключения к серверу.");
                }

                // Отправляем текстовое сообщение
                await socket.SendAsync(
                    new ArraySegment<byte>(bytes),
                    WebSocketMessageType.Text,
                    true,
                    cancellationToken);
            }
            finally
            {
                _sendLock.Release();
            }
        }

        // Команда запуска викторины
        public Task StartGameAsync(
            string pin,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(pin) ||
                pin.Length != 6 ||
                !pin.All(c => c >= '0' && c <= '9'))
            {
                throw new ArgumentException(
                    "PIN-код должен содержать 6 цифр.",
                    nameof(pin));
            }

            var request = new StartGameRequest
            {
                RoomPin = pin
            };

            return SendAsync(
                "start_game",
                request,
                cancellationToken);
        }

        // Автоматическое переподключение
        private async Task<bool> ReconnectAsync(
            Uri uri,
            CancellationToken cancellationToken)
        {
            SetState(ConnectionState.Reconnecting);

            // Освобождаем старое соединение
            await _sendLock.WaitAsync();

            try
            {
                _socket?.Dispose();
                _socket = null;
            }
            finally
            {
                _sendLock.Release();
            }

            // Ограничиваем время переподключения
            using var reconnectCts =
                CancellationTokenSource
                    .CreateLinkedTokenSource(
                        cancellationToken);

            reconnectCts.CancelAfter(
                TimeSpan.FromSeconds(
                    ServerConfig.ReconnectTimeoutSeconds));

            CancellationToken reconnectToken =
                reconnectCts.Token;

            try
            {
                while (!reconnectToken.IsCancellationRequested)
                {
                    try
                    {
                        _socket = await OpenSocketAsync(
                            uri,
                            reconnectToken);

                        SetState(ConnectionState.Connected);

                        // TODO: Восстановление игровой сессии
                        // и получение актуального состояния
                        // после согласования API с сервером.

                        return true;
                    }
                    catch (WebSocketException)
                    {
                        await Task.Delay(
                            TimeSpan.FromSeconds(
                                ServerConfig.ReconnectDelaySeconds),
                            reconnectToken);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // Время переподключения истекло
                // или пользователь отключился
            }
            catch (Exception ex)
            {
                if (!cancellationToken.IsCancellationRequested)
                {
                    ErrorOccurred?.Invoke(
                        "Ошибка переподключения: " +
                        ErrorMessageService.GetMessage(ex));
                }
            }

            if (!cancellationToken.IsCancellationRequested)
            {
                SetState(ConnectionState.Failed);

                ErrorOccurred?.Invoke(
                    "Не удалось восстановить соединение.");
            }

            return false;
        }

        // Отключение от сервера
        public async Task DisconnectAsync()
        {
            await _lifecycleLock.WaitAsync();

            try
            {
                await DisconnectCoreAsync();
            }
            finally
            {
                _lifecycleLock.Release();
            }
        }

        // Внутреннее завершение соединения
        private async Task DisconnectCoreAsync()
        {
            // Останавливаем получение сообщений
            // и автоматическое переподключение
            _connectionCts?.Cancel();

            if (_receiveTask != null)
            {
                try
                {
                    await _receiveTask;
                }
                catch (OperationCanceledException)
                {
                    // Обычное завершение задачи
                }
                finally
                {
                    _receiveTask = null;
                }
            }

            await _sendLock.WaitAsync();

            try
            {
                if (_socket != null)
                {
                    try
                    {
                        if (_socket.State == WebSocketState.Open ||
                            _socket.State == WebSocketState.CloseReceived)
                        {
                            using var closeCts =
                                new CancellationTokenSource(
                                    TimeSpan.FromSeconds(3));

                            await _socket.CloseAsync(
                                WebSocketCloseStatus.NormalClosure,
                                "Client disconnected",
                                closeCts.Token);
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine(
                            $"Ошибка закрытия WebSocket: {ex}");
                    }
                    finally
                    {
                        _socket.Dispose();
                        _socket = null;
                    }
                }
            }
            finally
            {
                _sendLock.Release();

                _connectionCts?.Dispose();
                _connectionCts = null;

                SetState(ConnectionState.Disconnected);
            }
        }

        // Освобождение ресурсов сервиса
        public async ValueTask DisposeAsync()
        {
            await DisconnectAsync();

            _sendLock.Dispose();
            _lifecycleLock.Dispose();
        }
    }
}

