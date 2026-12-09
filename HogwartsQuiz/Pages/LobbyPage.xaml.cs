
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

        // Отмена операций при уходе со страницы
        private CancellationTokenSource? _pageCts;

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
            if (_isPageActive)
            {
                return;
            }

            _isPageActive = true;
            _isNavigating = false;

            _pageCts = new CancellationTokenSource();

            // Подписываемся на события сервиса
            SubscribeToEvents();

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
            if (_isBusy ||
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
        private void OnQuestionReceived(
            Question question)
        {
            if (!_isPageActive || _isNavigating)
            {
                return;
            }

            if (NavigationService == null)
            {
                ShowError(
                    "Не удалось открыть страницу игры.");

                return;
            }

            try
            {
                _isNavigating = true;

                var gamePage = new GamePage();

                gamePage.SetQuestion(question);

                NavigationService.Navigate(gamePage);
            }
            catch (Exception ex)
            {
                _isNavigating = false;

                ShowError(
                    "Ошибка перехода к игре: " +
                    ex.Message);

                UpdateButtons();
            }
        }

        // Изменение состояния подключения
        private void OnConnectionStateChanged(
            ConnectionState state)
        {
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
            if (!_isPageActive)
            {
                return;
            }

            UpdateButtons();
        }

        // Отображение сетевой ошибки
        private void OnErrorOccurred(string message)
        {
            if (!_isPageActive)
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
                players.Count.ToString();

            PlayersListBox.Visibility =
                players.Count > 0
                    ? Visibility.Visible
                    : Visibility.Collapsed;

            EmptyPlayersText.Visibility =
                players.Count == 0
                    ? Visibility.Visible
                    : Visibility.Collapsed;

            EmptyPlayersText.Text =
                "Ожидание подключения игроков...";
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
                _session.CanSendCommands &&
                _session.State ==
                    GameSessionState.WaitingForPlayers;

            StartGameButton.Content =
                isWaitingForQuestion
                    ? "ОЖИДАНИЕ ПЕРВОГО ВОПРОСА..."
                    : "НАЧАТЬ ИГРУ";

            ExitButton.IsEnabled =
                !_isBusy && !_isNavigating;

            CopyPinButton.IsEnabled =
                _session.HasRoom;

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

            ReconnectButton.IsEnabled = !_isBusy;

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
            if (_isBusy || _isNavigating)
            {
                return;
            }

            MessageBoxResult result = MessageBox.Show(
                "Вы действительно хотите выйти из лобби?\n" +
                "Комната на сервере может остаться активной.",
                "Выход из лобби",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (result != MessageBoxResult.Yes)
            {
                return;
            }

            SetBusy(
                true,
                "Отключение от сервера...");

            try
            {
                await _session.ResetSessionAsync();

                NavigationService?.Navigate(
                    new MainPage());
            }
            catch (Exception ex)
            {
                if (_isPageActive)
                {
                    ShowError(
                        "Ошибка отключения: " +
                        ErrorMessageService.GetMessage(ex));
                }
            }
            finally
            {
                SetBusy(false);
            }
        }
    }
}
