using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using HogwartsQuiz.Configuration;
using HogwartsQuiz.Models;
using HogwartsQuiz.Services;
using System.Windows.Threading;

namespace HogwartsQuiz.Pages
{
    public partial class LobbyPage : Page
    {
        // Общая игровая сессия
        private readonly GameSessionService _session;

        // Выполняется ли сетевая операция
        private bool _isBusy;

        // Активна ли страница
        private bool _isPageActive;

        // Защита от повторного перехода
        private bool _isNavigating;
        // Ожидание завершения навигации
        private bool _isNavigationPending;
        // Выполняется ли выход из игровой комнаты
        private bool _isLeaving;

        // Отмена операций при уходе со страницы
        private CancellationTokenSource? _pageCts;

        private int _playersRequestVersion;

        // Основной конструктор
        public LobbyPage()
        {
            InitializeComponent();

            _session = App.GameSession;
        }

        // Совместимость с CreateRoomPage
        public LobbyPage(string pin) : this()
        {
            // PIN берём из общей игровой сессии
        }

        // Совместимость с предыдущим конструктором
        public LobbyPage(
            string pin,
            int questionCount,
            int timeLimitSeconds) : this()
        {
            // Настройки берём из общей сессии
        }

        // Загрузка страницы
        private async void Page_Loaded(
            object sender,
            RoutedEventArgs e)
        {
            _isNavigationPending = false;
            if (_isPageActive)
            {
                return;
            }

            _isPageActive = true;
            _isNavigating = false;
            _isLeaving = false;

            _pageCts = new CancellationTokenSource();

            // Подписываемся на события сервиса
            SubscribeToEvents();

            OnPlayerCountChanged(_session.PlayerCount);

            // Загружаем данные комнаты
            LoadRoomInformation();

            UpdateConnectionStatus(
                _session.ConnectionStatus);

            UpdateButtons();

            if (!_session.HasRoom)
            {
                ShowError(
                    "Игровая комната отсутствует.");

                return;
            }

            // Если вопрос уже был получен
            if (_session.State ==
                    GameSessionState.RoundActive &&
                _session.CurrentQuestion != null)
            {
                OnQuestionReceived(
                    _session.CurrentQuestion);

                return;
            }

            // Подключаемся к WebSocket
            await ConnectToServerAsync();
        }

        // Выгрузка страницы
        private void Page_Unloaded(
            object sender,
            RoutedEventArgs e)
        {
            _isPageActive = false;

            UnsubscribeFromEvents();

            _pageCts?.Cancel();
            _pageCts?.Dispose();
            _pageCts = null;

            // WebSocket здесь не закрываем.
            // Он понадобится на GamePage.
        }

        // Подписка на события
        private void SubscribeToEvents()
        {
            _session.ConnectionStateChanged +=
                OnConnectionStateChanged;

            _session.QuestionReceived +=
                OnQuestionReceived;

            _session.SessionStateChanged +=
                OnSessionStateChanged;

            _session.ErrorOccurred +=
                OnErrorOccurred;
            _session.PlayerCountChanged +=
                OnPlayerCountChanged;
        }

        // Отписка от событий
        private void UnsubscribeFromEvents()
        {
            _session.ConnectionStateChanged -=
                OnConnectionStateChanged;

            _session.QuestionReceived -=
                OnQuestionReceived;

            _session.SessionStateChanged -=
                OnSessionStateChanged;

            _session.ErrorOccurred -=
                OnErrorOccurred;
            _session.PlayerCountChanged -=
                OnPlayerCountChanged;
        }

        // Отображение информации о комнате
        private void LoadRoomInformation()
        {
            PinText.Text = _session.HasRoom
                ? _session.RoomPin
                : "------";

            if (_session.RoomSettings != null)
            {
                QuestionCountText.Text =
                    _session.RoomSettings
                        .QuestionCount.ToString();

                TimeLimitText.Text =
                    _session.RoomSettings
                        .TimeLimitSeconds + " сек.";
            }
        }

        // Подключение к серверу
        private async Task ConnectToServerAsync()
        {
            if (_isBusy ||
                _isNavigating ||
                _isLeaving ||
                !_session.HasRoom ||
                !_isPageActive)
            {
                return;
            }

            if (_session.RequiresSynchronization)
            {
                ShowError(
                    "Необходимо восстановить " +
                    "состояние игровой комнаты.");

                UpdateButtons();
                return;
            }

            if (_session.ConnectionStatus ==
                ConnectionState.Connected)
            {
                UpdateButtons();
                return;
            }

            if (string.IsNullOrWhiteSpace(
                    ServerConfig.WebSocketUrl))
            {
                ShowError(
                    "Адрес WebSocket-сервера " +
                    "не настроен.");

                UpdateButtons();
                return;
            }

            CancellationToken token =
                _pageCts?.Token ??
                CancellationToken.None;

            HideError();

            SetBusy(
                true,
                "Подключение к серверу...");

            try
            {
                await _session.ConnectAsync(token);
            }
            catch (OperationCanceledException)
                when (token.IsCancellationRequested)
            {
                // Страница была закрыта
            }
            catch (Exception ex)
            {
                if (_isPageActive &&
                    !token.IsCancellationRequested)
                {
                    ShowError(
                        ErrorMessageService.GetMessage(ex));
                }
            }
            finally
            {
                SetBusy(false);
            }
        }

        // Повторное подключение
        private async void Reconnect_Click(
            object sender,
            RoutedEventArgs e)
        {
            await ConnectToServerAsync();
        }

        // Копирование PIN-кода
        private void CopyPin_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (!_session.HasRoom)
            {
                return;
            }

            try
            {
                Clipboard.SetText(
                    _session.RoomPin);

                CopyPinButton.Content =
                    "PIN СКОПИРОВАН";
            }
            catch (Exception)
            {
                ShowError(
                    "Не удалось скопировать PIN-код.");
            }
        }

        // Запуск викторины
        private async void StartGame_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (_session.PlayerCount == 0)
            {
                return;
            }
            if (!_isPageActive ||
                 _isBusy ||
                 _isNavigating ||
                 _isLeaving ||
                 NavigationManager.IsNavigating ||
                 !_session.CanSendCommands ||
                 _session.State !=
                    GameSessionState.WaitingForPlayers)
            {
                return;
            }

            CancellationToken token =
                _pageCts?.Token ??
                CancellationToken.None;

            HideError();

            SetBusy(
                true,
                "Отправка команды запуска...");

            try
            {
                await _session.StartGameAsync(token);

                // Ожидаем первый вопрос от сервера.
                // Самостоятельно игру не запускаем.
            }
            catch (OperationCanceledException)
                when (token.IsCancellationRequested)
            {
                // Страница была закрыта
            }
            catch (Exception ex)
            {
                if (_isPageActive &&
                    !token.IsCancellationRequested)
                {
                    ShowError(
                        "Не удалось запустить игру: " +
                        ErrorMessageService.GetMessage(ex));
                }
            }
            finally
            {
                SetBusy(false);
            }
        }

        // Получение первого вопроса

        // Получение первого вопроса
        private void OnQuestionReceived(
            Question question)
        {
            // Переходим в поток интерфейса WPF
            if (!Dispatcher.CheckAccess())
            {
                _ = Dispatcher.InvokeAsync(
                    () => OnQuestionReceived(question));

                return;
            }

            // Проверяем состояние страницы
            if (!_isPageActive ||
                _isNavigating ||
                _isLeaving)
            {
                return;
            }

            // Проверяем актуальность игровой сессии
            if (!_session.HasRoom ||
                _session.State != GameSessionState.RoundActive ||
                _session.CurrentQuestion == null)
            {
                return;
            }

            // Если лобби ещё загружается,
            // откладываем переход до завершения навигации
            if (NavigationManager.IsNavigating)
            {
                if (_isNavigationPending)
                {
                    return;
                }

                _isNavigationPending = true;

                NavigationManager.RunWhenIdle(() =>
                {
                    _isNavigationPending = false;

                    if (_isPageActive &&
                        !_isLeaving &&
                        !_isNavigating &&
                        _session.CurrentQuestion != null)
                    {
                        OnQuestionReceived(
                            _session.CurrentQuestion);
                    }
                });

                return;
            }

            try
            {
                _isNavigating = true;

                UpdateButtons();

                var gamePage = new GamePage();

                // Используем актуальный вопрос общей сессии
                gamePage.SetQuestion(
                    _session.CurrentQuestion);

                if (!MainWindow.Navigate(
                        gamePage,
                        clearHistory: true,
                        onError: message =>
                        {
                            _isNavigating = false;

                            if (_isPageActive)
                            {
                                ShowError(message);

                                UpdateButtons();
                            }
                        }))
                {
                    _isNavigating = false;

                    ShowError(
                        "Не удалось открыть страницу игры.");

                    UpdateButtons();
                }
            }
            catch (Exception ex)
            {
                _isNavigating = false;

                if (_isPageActive)
                {
                    ShowError(
                        "Ошибка перехода к игре: " +
                        ErrorMessageService.GetMessage(ex));

                    UpdateButtons();
                }
            }
        }

        // Изменение состояния подключения
        private void OnConnectionStateChanged(
            ConnectionState state)
        {
            if (!Dispatcher.CheckAccess())
            {
                _ = Dispatcher.InvokeAsync(
                    () => OnConnectionStateChanged(state));

                return;
            }

            if (!_isPageActive)
            {
                return;
            }

            UpdateConnectionStatus(state);

            if (state == ConnectionState.Connected)
            {
                if (_session.RequiresSynchronization)
                {
                    ShowError(
                        "Соединение восстановлено. " +
                        "Требуется синхронизация " +
                        "игровой комнаты.");
                }
                else
                {
                    HideError();
                }
            }

            UpdateButtons();
        }

        // Изменение состояния игры
        private void OnSessionStateChanged(
                GameSessionState state)
        {
            if (!Dispatcher.CheckAccess())
            {
                _ = Dispatcher.InvokeAsync(
                    () => OnSessionStateChanged(state));

                return;
            }

            if (!_isPageActive)
            {
                return;
            }

            UpdateButtons();
        }

        // Отображение сетевой ошибки
        private void OnErrorOccurred(string message)
        {
            if (!Dispatcher.CheckAccess())
            {
                _ = Dispatcher.InvokeAsync(
                    () => OnErrorOccurred(message));

                return;
            }

            if (!_isPageActive || _isLeaving)
            {
                return;
            }

            ShowError(message);

            UpdateButtons();
        }

        // Отображение состояния подключения
        private void UpdateConnectionStatus(
            ConnectionState state)
        {
            switch (state)
            {
                case ConnectionState.Connecting:

                    ConnectionStatusText.Text =
                        "Подключение к серверу...";

                    SetConnectionColor("#78B5FF");

                    break;

                case ConnectionState.Connected:

                    ConnectionStatusText.Text =
                        "Соединение установлено";

                    SetConnectionColor("#60D394");

                    break;

                case ConnectionState.Reconnecting:

                    ConnectionStatusText.Text =
                        "Восстановление соединения...";

                    SetConnectionColor("#FFDB58");

                    break;

                case ConnectionState.Failed:

                    ConnectionStatusText.Text =
                        "Сервер недоступен";

                    SetConnectionColor("#FF7676");

                    break;

                default:

                    ConnectionStatusText.Text =
                        "Нет подключения";

                    SetConnectionColor("#8D9CB5");

                    break;
            }
        }

        // Изменение цвета индикатора
        private void SetConnectionColor(string color)
        {
            var brush = new SolidColorBrush(
                (Color)ColorConverter.ConvertFromString(
                    color));

            ConnectionIndicator.Fill = brush;

            ConnectionStatusText.Foreground = brush;
        }

        // Обновление списка игроков
        public void SetPlayers(
            IReadOnlyList<Player> players)
        {
            PlayersListBox.ItemsSource = players;

            PlayerCountText.Text =
                _session.PlayerCount.ToString();

            PlayersListBox.Visibility =
                players.Count > 0
                    ? Visibility.Visible
                    : Visibility.Collapsed;

            EmptyPlayersText.Visibility =
                players.Count == 0
                    ? Visibility.Visible
                    : Visibility.Collapsed;

            EmptyPlayersText.Text =
                _session.PlayerCount == 0
                    ? "Ожидание подключения игроков..."
                    : "Ожидание данных участников...";

            UpdateButtons();
        }

        // Управление состоянием загрузки
        private void SetBusy(
            bool isBusy,
            string message = "")
        {
            _isBusy = isBusy;

            if (!_isPageActive)
            {
                return;
            }

            LoadingText.Text = message;

            UpdateButtons();
        }

        // Обновление доступности кнопок
        private void UpdateButtons()
        {
            bool isWaitingForQuestion =
                _session.State ==
                    GameSessionState.StartingGame &&
                !_session.RequiresSynchronization;

            StartGameButton.IsEnabled =
                !_isBusy &&
                !_isNavigating &&
                !_isLeaving &&
                _session.CanSendCommands &&
                _session.PlayerCount > 0 &&
                _session.State ==
                    GameSessionState.WaitingForPlayers;

            StartGameButton.Content =
                isWaitingForQuestion
                    ? "ОЖИДАНИЕ ПЕРВОГО ВОПРОСА..."
                    : "НАЧАТЬ ИГРУ";

            ExitButton.IsEnabled =
                !_isBusy &&
                !_isNavigating &&
                !_isLeaving;

            CopyPinButton.IsEnabled =
                _session.HasRoom &&
                !_isLeaving &&
                !_isNavigating;

            bool canReconnect =
                _session.HasRoom &&
                !_session.RequiresSynchronization &&
                (_session.ConnectionStatus ==
                    ConnectionState.Disconnected ||
                 _session.ConnectionStatus ==
                    ConnectionState.Failed);

            ReconnectButton.Visibility =
                canReconnect
                    ? Visibility.Visible
                    : Visibility.Collapsed;

            ReconnectButton.IsEnabled =
                !_isBusy &&
                !_isNavigating &&
                !_isLeaving;

            LoadingPanel.Visibility =
                _isBusy || isWaitingForQuestion
                    ? Visibility.Visible
                    : Visibility.Collapsed;

            if (!_isBusy && isWaitingForQuestion)
            {
                LoadingText.Text =
                    "Ожидание первого вопроса...";
            }
        }

        // Отображение ошибки
        private void ShowError(string message)
        {
            ErrorText.Text = message;

            ErrorPanel.Visibility =
                Visibility.Visible;
        }

        // Скрытие ошибки
        private void HideError()
        {
            ErrorText.Text = string.Empty;

            ErrorPanel.Visibility =
                Visibility.Collapsed;
        }

        // Выход из локальной игровой сессии
        private async void Exit_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (!_isPageActive ||
                _isBusy ||
                _isNavigating ||
                _isLeaving ||
                NavigationManager.IsNavigating)
            {
                return;
            }

            _isLeaving = true;

            UpdateButtons();

            MessageBoxResult result = MessageBox.Show(
                "Вы действительно хотите выйти из лобби?\n" +
                "Комната на сервере может остаться активной.",
                "Выход из лобби",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (result != MessageBoxResult.Yes)
            {
                _isLeaving = false;

                UpdateButtons();

                // Проверяем, не пришёл ли вопрос
                // во время отображения диалогового окна
                if (_session.State ==
                        GameSessionState.RoundActive &&
                    _session.CurrentQuestion != null)
                {
                    OnQuestionReceived(
                        _session.CurrentQuestion);
                }

                return;
            }

            HideError();

            SetBusy(
                true,
                "Отключение от сервера...");

            try
            {
                await _session.ResetSessionAsync();

                if (!_isPageActive)
                {
                    return;
                }

                if (!MainWindow.Navigate(
                        new MainPage(),
                        clearHistory: true))
                {
                    ShowError(
                        "Сессия завершена, но не удалось " +
                        "открыть главное меню. " +
                        "Попробуйте повторить выход.");
                }
            }
            catch (Exception ex)
            {
                if (_isPageActive)
                {
                    ShowError(
                        "Ошибка выхода из лобби: " +
                        ErrorMessageService.GetMessage(ex));
                }
            }
            finally
            {
                _isLeaving = false;

                SetBusy(false);
            }
        }
        private async void OnPlayerCountChanged(int count)
        {
            if (!Dispatcher.CheckAccess())
            {
                _ = Dispatcher.InvokeAsync(
                    () => OnPlayerCountChanged(count));

                return;
            }

            if (!_isPageActive || _isLeaving ||
                _pageCts == null)
            {
                return;
            }

            int version = ++_playersRequestVersion;

            var token = _pageCts.Token;

            PlayerCountText.Text = count.ToString();

            UpdateButtons();

            if (count == 0)
            {
                SetPlayers(new List<Player>());
                return;
            }

            try
            {
                var players =
                    await _session.GetPlayersAsync(token);

                if (!_isPageActive ||
                    _isLeaving ||
                    token.IsCancellationRequested ||
                    version != _playersRequestVersion)
                {
                    return;
                }

                SetPlayers(players);
            }
            catch (OperationCanceledException)
                when (token.IsCancellationRequested)
            {
            }
            catch (Exception ex)
            {
                if (_isPageActive &&
                    !_isLeaving &&
                    !token.IsCancellationRequested &&
                    version == _playersRequestVersion)
                {
                    ShowError(
                        ErrorMessageService.GetMessage(ex));
                }
            }
        }

    }
}
