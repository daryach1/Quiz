using System.Net.Http;
using System.Runtime.Serialization;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using HogwartsQuiz.Models;

namespace HogwartsQuiz.Services
{
    public class GameSessionService : IAsyncDisposable
    {
        // Сетевые сервисы
        private readonly ApiService _apiService;
        private readonly WebSocketService _webSocketService;

        // Диспетчер интерфейса WPF
        private readonly Dispatcher _dispatcher;

        // Защита от одновременного выполнения команд
        private readonly SemaphoreSlim _operationLock =
            new SemaphoreSlim(1, 1);

        // Признак необходимости синхронизации с сервером
        private bool _requiresSynchronization;

        // Идентификатор локальной сессии
        private int _sessionVersion;

        // PIN-код текущей комнаты
        public string RoomPin { get; private set; }
            = string.Empty;
       
        // Настройки игровой комнаты
        public CreateRoomRequest? RoomSettings
        {
            get;
            private set;
        }

        // Текущий вопрос, полученный от сервера
        public Question? CurrentQuestion
        {
            get;
            private set;
        }

        // Локальное время получения текущего вопроса
        public DateTimeOffset? QuestionReceivedAt
        {
            get;
            private set;
        }

        // Последние результаты раунда
        public RoundResult? CurrentRoundResult
        {
            get;
            private set;
        }

        // Итоговый рейтинг
        public IReadOnlyList<LeaderboardEntry> FinalLeaderboard
        {
            get;
            private set;
        } = Array.Empty<LeaderboardEntry>();

        // Состояние игровой сессии
        public GameSessionState State
        {
            get;
            private set;
        } = GameSessionState.None;

        // Состояние сетевого подключения
        public ConnectionState ConnectionStatus
        {
            get;
            private set;
        } = ConnectionState.Disconnected;

        // Проверка наличия комнаты
        public bool HasRoom =>
            !string.IsNullOrWhiteSpace(RoomPin);

        // Неизвестен ли результат создания комнаты
        public bool CreationOutcomeUnknown
        {
            get;
            private set;
        }

        // Был ли успешно получен рейтинг
        public bool HasFinalLeaderboard
        {
            get;
            private set;
        }

        // Возможность отправлять игровые команды
        public bool CanSendCommands =>
            HasRoom &&
            _webSocketService.IsConnected &&
            ConnectionStatus == ConnectionState.Connected &&
            !_requiresSynchronization;

        // Необходимость восстановления состояния игры
        public bool RequiresSynchronization =>
            _requiresSynchronization;

        // События для страниц приложения
        public event Action<GameSessionState>?
            SessionStateChanged;

        public event Action<ConnectionState>?
            ConnectionStateChanged;

        public event Action<string>?
            RoomCreated;

        public event Action<Question>?
            QuestionReceived;

        public event Action<RoundResult>?
            RoundResultReceived;

        public event Action<IReadOnlyList<LeaderboardEntry>>?
            GameFinished;

        public event Action<string>?
            ErrorOccurred;

        public event Action?
            SessionReset;
        public int PlayerCount { get; private set; } = 0;

        public event Action<int>? PlayerCountChanged;
        // Конструктор
        public GameSessionService()
        {
            _dispatcher = Dispatcher.CurrentDispatcher;

            _apiService = new ApiService();

            _webSocketService =
                new WebSocketService();

            _webSocketService.GameFinished += OnGameFinished;

            // Подписываемся на сетевые события
            _webSocketService.NewQuestionReceived +=
                OnNewQuestionReceived;

            _webSocketService.RoundResultReceived +=
                OnRoundResultReceived;

            _webSocketService.ConnectionStateChanged +=
                OnConnectionStateChanged;

            _webSocketService.ErrorOccurred +=
                OnErrorOccurred;
            _webSocketService.PlayerCountChanged +=
                OnPlayerCountChanged;
        }

        // Выполнение действия в потоке интерфейса
        private void RunOnUiThread(Action action)
        {
            if (_dispatcher.CheckAccess())
            {
                action();
            }
            else
            {
                _dispatcher.InvokeAsync(action);
            }
        }

        // Выполнение события только для текущей сессии
        private void RunForCurrentSession(Action action)
        {
            int version = Volatile.Read(
                ref _sessionVersion);

            RunOnUiThread(() =>
            {
                if (version == _sessionVersion)
                {
                    action();
                }
            });
        }

        // Изменение состояния игры
        private void SetState(GameSessionState state)
        {
            if (State == state)
            {
                return;
            }

            State = state;

            SessionStateChanged?.Invoke(state);
        }


        // Создание игровой комнаты
        public async Task<string> CreateRoomAsync(
            int questionCount,
            int timeLimitSeconds,
            CancellationToken cancellationToken = default)
        {
            await _operationLock.WaitAsync(
                cancellationToken);

            try
            {
                if (HasRoom)
                {
                    throw new InvalidOperationException(
                        "Игровая комната уже создана.");
                }

                // Запрещаем повторный POST,
                // если результат предыдущего неизвестен
                if (CreationOutcomeUnknown)
                {
                    throw new InvalidOperationException(
                        "Комната могла быть создана на сервере. " +
                        "Необходимо уточнить её состояние.");
                }

                if (questionCount <= 0 ||
                    timeLimitSeconds <= 0)
                {
                    throw new ArgumentException(
                        "Некорректные настройки игровой комнаты.");
                }

                cancellationToken.ThrowIfCancellationRequested();

                SetState(GameSessionState.CreatingRoom);

                var request = new CreateRoomRequest
                {
                    QuestionCount = questionCount,
                    TimeLimitSeconds = timeLimitSeconds
                };

                CreateRoomResponse response;

                try
                {
                    response = await _apiService.CreateRoomAsync(
                        request,
                        cancellationToken);

                    // Проверяем полученный PIN
                    if (string.IsNullOrWhiteSpace(response.Pin))
                    {
                        throw new SerializationException(
                            "Сервер не вернул PIN-код комнаты.");
                    }
                }
                catch (ApiException ex)
                {
                    CreationOutcomeUnknown =
                        (int)ex.StatusCode >= 500 ||
                        (int)ex.StatusCode == 408;

                    SetState(GameSessionState.None);

                    throw;
                }
                catch (HttpRequestException)
                {
                    CreationOutcomeUnknown = true;

                    SetState(GameSessionState.None);

                    throw;
                }
                catch (OperationCanceledException)
                {
                    CreationOutcomeUnknown = true;

                    SetState(GameSessionState.None);

                    throw;
                }
                catch (SerializationException)
                {
                    CreationOutcomeUnknown = true;

                    SetState(GameSessionState.None);

                    throw;
                }
                catch (InvalidOperationException)
                {
                    SetState(GameSessionState.None);

                    throw;
                }
                catch
                {
                    CreationOutcomeUnknown = true;

                    SetState(GameSessionState.None);

                    throw;
                }

                // Сохраняем подтверждённые данные комнаты
                RoomPin = response.Pin;
                RoomSettings = request;

                CreationOutcomeUnknown = false;

                SetState(GameSessionState.WaitingForPlayers);

                RoomCreated?.Invoke(RoomPin);

                return RoomPin;
            }
            finally
            {
                _operationLock.Release();
            }
        }

        // Подключение к WebSocket-серверу
        public async Task ConnectAsync(
            CancellationToken cancellationToken = default)
        {
            await _operationLock.WaitAsync(
                cancellationToken);

            try
            {
                if (!HasRoom)
                {
                    throw new InvalidOperationException(
                        "Сначала необходимо создать комнату.");
                }

                if (_webSocketService.IsConnected)
                {
                    return;
                }

                await _webSocketService.ConnectAsync(
                    RoomPin,
                    cancellationToken);
            }
            finally
            {
                _operationLock.Release();
            }
        }
        // Запуск викторины
        public async Task StartGameAsync(
            CancellationToken cancellationToken = default)
        {
            await _operationLock.WaitAsync(
                cancellationToken);

            try
            {
                if (State !=
                    GameSessionState.WaitingForPlayers)
                {
                    throw new InvalidOperationException(
                        "Викторину нельзя запустить " +
                        "в текущем состоянии.");
                }

                if (!CanSendCommands)
                {
                    throw new InvalidOperationException(
                        "Соединение с сервером недоступно " +
                        "или требует синхронизации.");
                }
                if (PlayerCount == 0)
                {
                    throw new InvalidOperationException(
                        "Для начала игры необходим хотя бы один участник.");
                }
                SetState(GameSessionState.StartingGame);

                try
                {
                    await _webSocketService.StartGameAsync(
                        RoomPin,
                        cancellationToken);
                }
                catch
                {
                    // Не повторяем команду автоматически:
                    // сервер мог уже получить её.
                    _requiresSynchronization = true;

                    throw;
                }

                // Ожидаем событие new_question.
                // Самостоятельно вопрос не создаём.
            }
            finally
            {
                _operationLock.Release();
            }
        }


        // Получение нового вопроса от сервера
        private void OnNewQuestionReceived(
            Question question)
        {
            DateTimeOffset receivedAt =
                DateTimeOffset.UtcNow;

            RunForCurrentSession(() =>
            {
                if (!HasRoom ||
                    State == GameSessionState.GameFinished)
                {
                    return;
                }

                // Проверяем основные данные вопроса
                if (question.QuestionNumber <= 0 ||
                    question.TotalQuestions <= 0 ||
                    question.QuestionNumber >
                        question.TotalQuestions ||
                    question.TimeLimitSeconds <= 0 ||
                    question.Options == null ||
                    question.Options.Count != 4)
                {
                    ErrorOccurred?.Invoke(
                        "Сервер передал некорректные данные вопроса.");

                    return;
                }

                if (CurrentQuestion != null)
                {
                    // Игнорируем устаревшие вопросы
                    if (question.QuestionNumber <
                        CurrentQuestion.QuestionNumber)
                    {
                        return;
                    }

                    // Не перезапускаем таймер
                    // при повторном получении вопроса
                    if (CurrentQuestion.Id == question.Id &&
                        CurrentQuestion.QuestionNumber ==
                            question.QuestionNumber)
                    {
                        return;
                    }
                }

                CurrentQuestion = question;

                QuestionReceivedAt = receivedAt;

                CurrentRoundResult = null;

                // Предыдущий рейтинг больше не актуален
                FinalLeaderboard =
                    Array.Empty<LeaderboardEntry>();

                HasFinalLeaderboard = false;

                SetState(GameSessionState.RoundActive);

                QuestionReceived?.Invoke(question);
            });
        }

        // Получение результатов раунда

        // Получение результатов раунда
        private void OnRoundResultReceived(
            RoundResult result)
        {
            RunForCurrentSession(() =>
            {
                if (!HasRoom ||
                    State == GameSessionState.GameFinished)
                {
                    return;
                }

                if (CurrentQuestion == null)
                {
                    ErrorOccurred?.Invoke(
                        "Получены результаты без текущего вопроса.");

                    return;
                }

                if (State != GameSessionState.RoundActive &&
                    State != GameSessionState.RoundFinished)
                {
                    return;
                }

                CurrentRoundResult = result;

                // Ранее загруженный рейтинг мог устареть
                FinalLeaderboard =
                    Array.Empty<LeaderboardEntry>();

                HasFinalLeaderboard = false;

                SetState(GameSessionState.RoundFinished);

                RoundResultReceived?.Invoke(result);
            });
        }

        // Получение итогового рейтинга
        public async Task<IReadOnlyList<LeaderboardEntry>>
            LoadFinalLeaderboardAsync(
                CancellationToken cancellationToken = default)
        {
            await _operationLock.WaitAsync(
                cancellationToken);

            try
            {
                if (!HasRoom)
                {
                    throw new InvalidOperationException(
                        "Игровая комната отсутствует.");
                }

                cancellationToken.ThrowIfCancellationRequested();

                // Используем сохранённый рейтинг,
                // если завершение игры подтверждено
                if (HasFinalLeaderboard &&
                    State == GameSessionState.GameFinished)
                {
                    return FinalLeaderboard;
                }

                List<LeaderboardEntry> leaderboard =
                    await _apiService.GetLeaderboardAsync(
                        RoomPin,
                        cancellationToken);

                // Не сохраняем результат отменённого запроса
                cancellationToken.ThrowIfCancellationRequested();

                FinalLeaderboard =
                    leaderboard.AsReadOnly();

                HasFinalLeaderboard = true;

                return FinalLeaderboard;
            }
            finally
            {
                _operationLock.Release();
            }
        }

        // Изменение состояния подключения
        private void OnConnectionStateChanged(
            ConnectionState state)
        {
            RunForCurrentSession(() =>
            {
                // Если ранее соединение существовало,
                // необходимо восстановить состояние комнаты
                if (HasRoom &&
                    (state == ConnectionState.Reconnecting ||
                     state == ConnectionState.Failed ||
                     (state == ConnectionState.Disconnected &&
                      ConnectionStatus ==
                          ConnectionState.Connected)))
                {
                    _requiresSynchronization = true;
                }

                ConnectionStatus = state;
                if (state != ConnectionState.Connected)
                {
                    PlayerCount = 0;

                    PlayerCountChanged?.Invoke(PlayerCount);
                }

                ConnectionStateChanged?.Invoke(state);
            });
        }

        // Обработка сетевых ошибок
        private void OnErrorOccurred(string message)
        {
            RunForCurrentSession(() =>
            {
                if (State == GameSessionState.StartingGame &&
                    message.Contains("NO_PLAYERS"))
                {
                    PlayerCount = 0;

                    SetState(GameSessionState.WaitingForPlayers);

                    PlayerCountChanged?.Invoke(PlayerCount);

                    ErrorOccurred?.Invoke(
                        "Для начала игры необходим хотя бы один участник.");

                    return;
                }
                ErrorOccurred?.Invoke(message);
            });
        }

        // Завершение локальной игровой сессии
        public async Task ResetSessionAsync()
        {
            await _operationLock.WaitAsync();

            try
            {
                await _webSocketService.DisconnectAsync();

                // Игнорируем старые отложенные события
                Interlocked.Increment(
                    ref _sessionVersion);

                RoomPin = string.Empty;

                RoomSettings = null;

                CurrentQuestion = null;

                QuestionReceivedAt = null;

                CurrentRoundResult = null;

                PlayerCount = 0;

                FinalLeaderboard =
                    Array.Empty<LeaderboardEntry>();

                HasFinalLeaderboard = false;

                _requiresSynchronization = false;

                ConnectionStatus =
                    ConnectionState.Disconnected;

                SetState(GameSessionState.None);

                SessionReset?.Invoke();
            }
            finally
            {
                _operationLock.Release();
            }
        }

        // Освобождение ресурсов
        public async ValueTask DisposeAsync()
        {
            await ResetSessionAsync();

            // Отписываемся от событий
            _webSocketService.NewQuestionReceived -=
                OnNewQuestionReceived;

            _webSocketService.RoundResultReceived -=
                OnRoundResultReceived;

            _webSocketService.ConnectionStateChanged -=
                OnConnectionStateChanged;

            _webSocketService.ErrorOccurred -=
                OnErrorOccurred;

            _webSocketService.GameFinished -= OnGameFinished;

            _webSocketService.PlayerCountChanged -=
                OnPlayerCountChanged;
            await _webSocketService.DisposeAsync();

            _operationLock.Dispose();
        }
        private void OnGameFinished()
        {
            RunForCurrentSession(() =>
            {
                if (!HasRoom ||
                    State == GameSessionState.GameFinished)
                {
                    return;
                }

                HasFinalLeaderboard = false;

                FinalLeaderboard =
                    Array.Empty<LeaderboardEntry>();

                SetState(GameSessionState.GameFinished);
            });
        }
        private void OnPlayerCountChanged(int count)
        {
            RunForCurrentSession(() =>
            {
                if (!HasRoom)
                {
                    return;
                }

                PlayerCount = Math.Max(0, count);

                PlayerCountChanged?.Invoke(PlayerCount);
            });
        }
        public async Task<List<Player>> GetPlayersAsync(
                CancellationToken cancellationToken = default)
        {
            if (!HasRoom)
            {
                return new List<Player>();
            }

            var leaderboard =
                await _apiService.GetLeaderboardAsync(
                    RoomPin,
                    cancellationToken);

            var players = new List<Player>();

            foreach (var entry in leaderboard)
            {
                players.Add(new Player
                {
                    Nickname = entry.Nickname,
                    House = entry.House
                });
            }

            return players;
        }
    }
}
