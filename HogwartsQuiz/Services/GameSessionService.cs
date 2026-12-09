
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

        // Конструктор
        public GameSessionService()
        {
            _dispatcher = Dispatcher.CurrentDispatcher;

            _apiService = new ApiService();

            _webSocketService =
                new WebSocketService();

            // Подписываемся на сетевые события
            _webSocketService.NewQuestionReceived +=
                OnNewQuestionReceived;

            _webSocketService.RoundResultReceived +=
                OnRoundResultReceived;

            _webSocketService.ConnectionStateChanged +=
                OnConnectionStateChanged;

            _webSocketService.ErrorOccurred +=
                OnErrorOccurred;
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

                SetState(GameSessionState.CreatingRoom);

                var request = new CreateRoomRequest
                {
                    QuestionCount = questionCount,
                    TimeLimitSeconds = timeLimitSeconds
                };

                CreateRoomResponse response;

                try
                {
                    // Отправляем запрос серверу
                    response = await _apiService
                        .CreateRoomAsync(
                            request,
                            cancellationToken);
                }
                catch
                {
                    SetState(GameSessionState.None);
                    throw;
                }

                // Сохраняем полученные данные
                RoomPin = response.Pin;
                RoomSettings = request;

                SetState(
                    GameSessionState.WaitingForPlayers);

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
                    cancellationToken);

                // TODO:
                // Добавить привязку соединения к комнате
                // и авторизацию ведущего после согласования
                // протокола с разработчиком сервера.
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

                // Не перезапускаем таймер при повторном
                // получении того же вопроса
                if (CurrentQuestion?.Id ==
                        question.Id &&
                    CurrentQuestion?.QuestionNumber ==
                        question.QuestionNumber)
                {
                    return;
                }

                CurrentQuestion = question;

                QuestionReceivedAt = receivedAt;

                CurrentRoundResult = null;

                SetState(GameSessionState.RoundActive);

                QuestionReceived?.Invoke(question);
            });
        }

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

                CurrentRoundResult = result;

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

                List<LeaderboardEntry> leaderboard =
                    await _apiService.GetLeaderboardAsync(
                        RoomPin,
                        cancellationToken);

                FinalLeaderboard =
                    leaderboard.AsReadOnly();

                SetState(GameSessionState.GameFinished);

                GameFinished?.Invoke(FinalLeaderboard);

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

                ConnectionStateChanged?.Invoke(state);
            });
        }

        // Обработка сетевых ошибок
        private void OnErrorOccurred(string message)
        {
            RunForCurrentSession(() =>
            {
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

                // Старые отложенные события игнорируются
                Interlocked.Increment(
                    ref _sessionVersion);

                RoomPin = string.Empty;
                RoomSettings = null;
                CurrentQuestion = null;
                QuestionReceivedAt = null;
                CurrentRoundResult = null;

                FinalLeaderboard =
                    Array.Empty<LeaderboardEntry>();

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

            await _webSocketService.DisposeAsync();

            _operationLock.Dispose();
        }
    }
}
