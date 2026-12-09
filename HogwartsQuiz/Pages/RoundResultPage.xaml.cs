using HogwartsQuiz.Models;
using HogwartsQuiz.Services;
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace HogwartsQuiz.Pages
{
    public partial class RoundResultPage : Page
    {
        // Общая игровая сессия
        private readonly GameSessionService _session;

        // Текущий вопрос
        private Question? _currentQuestion;

        // Результаты текущего раунда
        private RoundResult? _currentResult;

        // Активна ли страница
        private bool _isPageActive;

        // Защита от повторной навигации
        private bool _isNavigating;

        // Ожидается ли завершение предыдущего перехода
        private bool _isNavigationPending;

        // Будет включено после согласования API
        private const bool RoundControlApiReady = false;

        public RoundResultPage()
        {
            InitializeComponent();

            _session = App.GameSession;
        }

        // Загрузка страницы
        private void Page_Loaded(
            object sender,
            RoutedEventArgs e)
        {
            if (_isPageActive)
            {
                return;
            }

            _isPageActive = true;
            _isNavigating = false;
            _isNavigationPending = false;

            SubscribeToEvents();

            UpdateConnectionStatus(
                _session.ConnectionStatus);

            if (!_session.HasRoom)
            {
                ShowError(
                    "Игровая комната отсутствует.");

                UpdateButtons();

                return;
            }
            // Проверяем, не завершилась ли уже игра
            if (_session.State == GameSessionState.GameFinished)
            {
                NavigateToFinalResults();

                return;
            }
            // Проверяем, не поступил ли новый вопрос
            // во время перехода между страницами
            if (_session.State ==
                    GameSessionState.RoundActive &&
                _session.CurrentQuestion != null)
            {
                OnQuestionReceived(
                    _session.CurrentQuestion);

                return;
            }

            // Получаем результаты из общей сессии
            if (_session.CurrentQuestion != null &&
                _session.CurrentRoundResult != null)
            {
                SetRoundResult(
                    _session.CurrentQuestion,
                    _session.CurrentRoundResult);
            }

            UpdateButtons();
        }

        // Выгрузка страницы
        private void Page_Unloaded(
            object sender,
            RoutedEventArgs e)
        {
            _isPageActive = false;

            UnsubscribeFromEvents();

            // WebSocket не закрываем
        }

        // Подписка на события
        private void SubscribeToEvents()
        {
            _session.QuestionReceived +=
                OnQuestionReceived;

            _session.RoundResultReceived +=
                OnRoundResultReceived;

            _session.ConnectionStateChanged +=
                OnConnectionStateChanged;

            _session.SessionStateChanged +=
                OnSessionStateChanged;

            _session.ErrorOccurred +=
                OnErrorOccurred;
        }

        // Отписка от событий
        private void UnsubscribeFromEvents()
        {
            _session.QuestionReceived -=
                OnQuestionReceived;

            _session.RoundResultReceived -=
                OnRoundResultReceived;

            _session.ConnectionStateChanged -=
                OnConnectionStateChanged;

            _session.SessionStateChanged -=
                OnSessionStateChanged;

            _session.ErrorOccurred -=
                OnErrorOccurred;
        }

        // Отображение результатов раунда
        public void SetRoundResult(
            Question question,
            RoundResult result)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.InvokeAsync(
                    () => SetRoundResult(
                        question,
                        result));

                return;
            }

            _currentQuestion = question;
            _currentResult = result;

            HideError();

            // Номер вопроса
            QuestionNumberText.Text =
                $"Вопрос {question.QuestionNumber} " +
                $"из {question.TotalQuestions}";

            // Текст вопроса
            QuestionText.Text = question.Text;

            // Поиск правильного ответа
            DisplayCorrectAnswer(
                question,
                result);

            // Отображение рейтинга
            DisplayLeaderboard(result);

            StatusText.Text =
                "Результаты раунда получены.";

            UpdateButtons();
        }

        // Отображение правильного ответа
        private void DisplayCorrectAnswer(
            Question question,
            RoundResult result)
        {
            var correctAnswer =
                question.Options?.FirstOrDefault(
                    option => option.Id ==
                        result.CorrectOptionId);

            if (correctAnswer == null)
            {
                CorrectAnswerText.Text =
                    "Правильный ответ не найден.";

                ShowError(
                    "Идентификатор правильного ответа " +
                    "не соответствует вариантам вопроса.");

                return;
            }

            CorrectAnswerText.Text =
                correctAnswer.Text;
        }

        // Отображение таблицы лидеров
        private void DisplayLeaderboard(
            RoundResult result)
        {
            if (result.Leaderboard == null ||
                !result.Leaderboard.Any())
            {
                LeaderboardItemsControl.ItemsSource =
                    null;

                EmptyLeaderboardText.Text =
                    "Нет данных о рейтинге участников.";

                EmptyLeaderboardText.Visibility =
                    Visibility.Visible;

                return;
            }

            var leaderboard =
                result.Leaderboard
                    .OrderBy(player => player.Rank)
                    .Select(player =>
                        new LeaderboardDisplayItem
                        {
                            Rank = player.Rank,

                            Nickname = player.Nickname,

                            House = TranslateHouse(
                                player.House),

                            Score = player.Score
                        })
                    .ToList();

            LeaderboardItemsControl.ItemsSource =
                leaderboard;

            EmptyLeaderboardText.Visibility =
                Visibility.Collapsed;
        }

        // Перевод названия факультета
        private static string TranslateHouse(
            string? house)
        {
            switch (house?.Trim().ToLowerInvariant())
            {
                case "gryffindor":
                    return "Гриффиндор";

                case "slytherin":
                    return "Слизерин";

                case "ravenclaw":
                    return "Когтевран";

                case "hufflepuff":
                    return "Пуффендуй";

                default:
                    return house ?? "—";
            }
        }

        // Получение обновлённых результатов
        private void OnRoundResultReceived(
            RoundResult result)
        {
            if (!Dispatcher.CheckAccess())
            {
                _ = Dispatcher.InvokeAsync(
                    () => OnRoundResultReceived(result));

                return;
            }

            if (!_isPageActive ||
                _isNavigating ||
                _isNavigationPending)
            {
                return;
            }

            if (!_session.HasRoom ||
                _session.State != GameSessionState.RoundFinished)
            {
                return;
            }

            var question = _session.CurrentQuestion;
            var currentResult = _session.CurrentRoundResult;

            if (question != null && currentResult != null)
            {
                SetRoundResult(
                    question,
                    currentResult);
            }
        }

        // Ожидание завершения предыдущей навигации
        private void DeferNavigation()
        {
            if (_isNavigationPending || !_isPageActive)
            {
                return;
            }

            _isNavigationPending = true;

            UpdateButtons();

            NavigationManager.RunWhenIdle(() =>
            {
                _isNavigationPending = false;

                if (!_isPageActive || _isNavigating)
                {
                    return;
                }

                if (_session.State ==
                    GameSessionState.GameFinished)
                {
                    NavigateToFinalResults();
                }
                else if (_session.State ==
                             GameSessionState.RoundActive &&
                         _session.CurrentQuestion != null)
                {
                    OnQuestionReceived(
                        _session.CurrentQuestion);
                }
                else
                {
                    UpdateButtons();
                }
            });
        }

        // Получение следующего вопроса
        private void OnQuestionReceived(
            Question question)
        {
            if (!Dispatcher.CheckAccess())
            {
                _ = Dispatcher.InvokeAsync(
                    () => OnQuestionReceived(question));

                return;
            }

            if (!_isPageActive || _isNavigating)
            {
                return;
            }

            if (!_session.HasRoom)
            {
                return;
            }

            // Завершение игры имеет приоритет
            if (_session.State == GameSessionState.GameFinished)
            {
                NavigateToFinalResults();

                return;
            }

            if (_session.State != GameSessionState.RoundActive ||
                _session.CurrentQuestion == null)
            {
                return;
            }

            // Ожидаем завершения предыдущего перехода
            if (NavigationManager.IsNavigating)
            {
                DeferNavigation();

                return;
            }

            try
            {
                _isNavigating = true;

                UpdateButtons();

                var gamePage = new GamePage();

                gamePage.SetQuestion(
                    _session.CurrentQuestion);

                if (!MainWindow.Navigate(
                        gamePage,
                        clearHistory: true,
                        onError: OnNavigationError))
                {
                    _isNavigating = false;

                    ShowError(
                        "Не удалось перейти к следующему вопросу.");

                    UpdateButtons();
                }
            }
            catch (Exception ex)
            {
                _isNavigating = false;

                if (_isPageActive)
                {
                    ShowError(
                        "Ошибка перехода к вопросу: " +
                        ErrorMessageService.GetMessage(ex));

                    UpdateButtons();
                }
            }
        }

        // Нажатие кнопки следующего вопроса
        private void NextQuestion_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (!_isPageActive ||
                _currentQuestion == null ||
                _currentResult == null ||
                _isNavigating ||
                _isNavigationPending ||
                NavigationManager.IsNavigating ||
                !_session.HasRoom ||
                _session.State != GameSessionState.RoundFinished)
            {
                return;
            }

            bool isLastQuestion =
                _currentQuestion.TotalQuestions > 0 &&
                _currentQuestion.QuestionNumber ==
                    _currentQuestion.TotalQuestions;

            if (isLastQuestion)
            {
                NavigateToFinalResults();

                return;
            }

            // Ожидаем согласования серверного API
            StatusText.Text =
                "Команда следующего вопроса " +
                "ещё не подключена.";
        }

        // Изменение состояния игровой сессии
        private void OnSessionStateChanged(
            GameSessionState state)
        {
            if (!Dispatcher.CheckAccess())
            {
                _ = Dispatcher.InvokeAsync(
                    () => OnSessionStateChanged(state));

                return;
            }

            if (!_isPageActive || _isNavigating)
            {
                return;
            }

            // Используем актуальное состояние сессии
            state = _session.State;

            if (state == GameSessionState.GameFinished)
            {
                NavigateToFinalResults();

                return;
            }

            UpdateButtons();
        }

        // Изменение состояния подключения
        private void OnConnectionStateChanged(
            ConnectionState state)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.InvokeAsync(
                    () => OnConnectionStateChanged(state));

                return;
            }

            if (!_isPageActive)
            {
                return;
            }

            UpdateConnectionStatus(
                _session.ConnectionStatus);

            UpdateButtons();
        }

        // Отображение состояния подключения
        private void UpdateConnectionStatus(
            ConnectionState state)
        {
            string message;
            string color;

            switch (state)
            {
                case ConnectionState.Connected:

                    message =
                        "Соединение установлено";

                    color = "#60D394";

                    break;

                case ConnectionState.Connecting:

                    message =
                        "Подключение к серверу...";

                    color = "#78B5FF";

                    break;

                case ConnectionState.Reconnecting:

                    message =
                        "Восстановление соединения...";

                    color = "#FFDB58";

                    break;

                case ConnectionState.Failed:

                    message =
                        "Сервер недоступен";

                    color = "#FF7676";

                    break;

                default:

                    message =
                        "Нет подключения";

                    color = "#8D9CB5";

                    break;
            }

            ConnectionStatusText.Text = message;

            var brush = new SolidColorBrush(
                (Color)ColorConverter
                    .ConvertFromString(color));

            ConnectionStatusText.Foreground =
                brush;

            ConnectionIndicator.Fill =
                brush;
        }

        // Управление доступностью кнопок
        private void UpdateButtons()
        {
            bool hasResults =
                _currentQuestion != null &&
                _currentResult != null;

            bool isLastQuestion =
                _currentQuestion != null &&
                _currentQuestion.TotalQuestions > 0 &&
                _currentQuestion.QuestionNumber ==
                    _currentQuestion.TotalQuestions;

            NextQuestionButton.Content =
                isLastQuestion
                    ? "ИТОГОВЫЕ РЕЗУЛЬТАТЫ"
                    : "СЛЕДУЮЩИЙ ВОПРОС";

            NextQuestionButton.IsEnabled =
             _isPageActive &&
             hasResults &&
             !_isNavigating &&
             !_isNavigationPending &&
             _session.HasRoom &&
             _session.State == GameSessionState.RoundFinished &&
             (
                 isLastQuestion ||
                 (
                     RoundControlApiReady &&
                     _session.CanSendCommands
                 )
             );

            if (!hasResults)
            {
                return;
            }

            if (_session.State == GameSessionState.GameFinished)
            {
                StatusText.Text =
                    "Викторина завершена.";

                return;
            }

            if (isLastQuestion && _session.State == GameSessionState.RoundFinished)
            {
                StatusText.Text =
                    "Можно запросить итоговые результаты.";

                return;
            }

            if (_session.RequiresSynchronization)
            {
                StatusText.Text =
                    "Необходимо восстановить " +
                    "состояние игровой сессии.";

                return;
            }

            if (_session.ConnectionStatus !=
                ConnectionState.Connected)
            {
                StatusText.Text =
                    "Ожидание подключения к серверу.";

                return;
            }

            if (!RoundControlApiReady)
            {
                StatusText.Text =
                    "Ожидание следующего события сервера.";
            }
        }

        // Получение ошибки
        private void OnErrorOccurred(string message)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.InvokeAsync(
                    () => OnErrorOccurred(message));

                return;
            }

            if (_isPageActive)
            {
                ShowError(message);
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

        // Модель отображения рейтинга
        public class LeaderboardDisplayItem
        {
            public int Rank { get; set; }

            public string Nickname { get; set; }
                = string.Empty;

            public string House { get; set; }
                = string.Empty;

            public int Score { get; set; }
        }

        // Переход к итоговым результатам
        private void NavigateToFinalResults()
        {
            if (!Dispatcher.CheckAccess())
            {
                _ = Dispatcher.InvokeAsync(
                    NavigateToFinalResults);

                return;
            }

            if (!_isPageActive ||
                _isNavigating ||
                !_session.HasRoom)
            {
                return;
            }

            bool isGameFinished =
                _session.State == GameSessionState.GameFinished;

            bool isLastRoundFinished =
                _session.State == GameSessionState.RoundFinished &&
                _session.CurrentRoundResult != null &&
                _session.CurrentQuestion != null &&
                _session.CurrentQuestion.TotalQuestions > 0 &&
                _session.CurrentQuestion.QuestionNumber ==
                    _session.CurrentQuestion.TotalQuestions;

            // Проверяем возможность открытия результатов
            if (!isGameFinished && !isLastRoundFinished)
            {
                return;
            }

            if (NavigationManager.IsNavigating)
            {
                DeferNavigation();

                return;
            }

            try
            {
                _isNavigating = true;

                UpdateButtons();

                var finalPage = new FinalResultPage();

                if (!MainWindow.Navigate(
                        finalPage,
                        clearHistory: true,
                        onError: OnNavigationError))
                {
                    _isNavigating = false;

                    ShowError(
                        "Не удалось открыть итоговые результаты.");

                    UpdateButtons();
                }
            }
            catch (Exception ex)
            {
                _isNavigating = false;

                if (_isPageActive)
                {
                    ShowError(
                        "Ошибка перехода к результатам: " +
                        ErrorMessageService.GetMessage(ex));

                    UpdateButtons();
                }
            }
        }

        // Обработка ошибки навигации
        private void OnNavigationError(string message)
        {
            _isNavigating = false;

            if (_isPageActive)
            {
                ShowError(message);

                UpdateButtons();
            }
        }
    }
}
