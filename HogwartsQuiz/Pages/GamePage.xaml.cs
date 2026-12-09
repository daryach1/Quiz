
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using HogwartsQuiz.Models;
using HogwartsQuiz.Services;

namespace HogwartsQuiz.Pages
{
    public partial class GamePage : Page
    {
        // Общая игровая сессия
        private readonly GameSessionService _session;

        // Таймер для обновления интерфейса
        private readonly DispatcherTimer _timer;

        // Текущий вопрос
        private Question? _currentQuestion;

        // Расчётное время окончания раунда
        private DateTimeOffset? _roundEndTime;

        // Активна ли страница
        private bool _isPageActive;

        // Защита от повторной навигации
        private bool _isNavigating;
        // Ожидается ли завершение предыдущего перехода
        private bool _isNavigationPending;

        // Цвета вариантов ответа
        private static readonly string[] AnswerColors =
        {
            "#922E43",
            "#075CA3",
            "#8C6819",
            "#216B50"
        };

        // Символы вариантов ответа
        private static readonly string[] AnswerSymbols =
        {
            "▲",
            "◆",
            "●",
            "■"
        };

        public GamePage()
        {
            InitializeComponent();

            _session = App.GameSession;

            // Обновляем отображение таймера
            // каждые 200 миллисекунд
            _timer = new DispatcherTimer
            {
                Interval =
                    TimeSpan.FromMilliseconds(200)
            };

            _timer.Tick += Timer_Tick;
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

                return;
            }

            // Проверяем, не завершился ли раунд
            // во время перехода между страницами
            if (_session.State ==
                    GameSessionState.RoundFinished &&
                _session.CurrentQuestion != null &&
                _session.CurrentRoundResult != null)
            {
                _currentQuestion =
                    _session.CurrentQuestion;

                OnRoundResultReceived(
                    _session.CurrentRoundResult);

                return;
            }

            // Отображаем сохранённый вопрос
            if (_session.CurrentQuestion != null)
            {
                SetQuestion(
                    _session.CurrentQuestion);
            }
            else
            {
                RoundStatusText.Text =
                    "Ожидание вопроса от сервера...";
            }
        }

        // Выгрузка страницы
        private void Page_Unloaded(
            object sender,
            RoutedEventArgs e)
        {
            _isPageActive = false;

            _timer.Stop();

            UnsubscribeFromEvents();

            // WebSocket не закрываем.
            // Соединение нужно следующим страницам.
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

            _session.ErrorOccurred -=
                OnErrorOccurred;
        }

        // Получение вопроса от сервера
        private void OnQuestionReceived(
            Question question)
        {
            if (!Dispatcher.CheckAccess())
            {
                _ = Dispatcher.InvokeAsync(
                    () => OnQuestionReceived(question));

                return;
            }

            if (!_isPageActive ||
                _isNavigating ||
                _isNavigationPending)
            {
                return;
            }

            if (!_session.HasRoom ||
                _session.State != GameSessionState.RoundActive ||
                _session.CurrentQuestion == null)
            {
                return;
            }

            SetQuestion(
                _session.CurrentQuestion);
        }

        // Отображение вопроса
        public void SetQuestion(Question question)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.InvokeAsync(
                    () => SetQuestion(question));

                return;
            }

            _timer.Stop();

            // Сбрасываем время предыдущего раунда
            _roundEndTime = null;

            _currentQuestion = question;

            HideError();

            // Проверяем полученные данные
            if (question.TimeLimitSeconds <= 0 ||
                question.TotalQuestions <= 0 ||
                question.QuestionNumber <= 0 ||
                question.QuestionNumber >
                    question.TotalQuestions ||
                question.Options == null ||
                question.Options.Count != 4)
            {
                QuestionText.Text =
                    "Получены некорректные данные вопроса.";

                AnswersItemsControl.ItemsSource = null;

                TimerText.Text = "—";

                TimerProgressBar.Value = 0;

                GameProgressBar.Value = 0;

                QuestionNumberText.Text =
                    "Вопрос — из —";

                AnsweredPlayersText.Text = "— / —";

                RoundStatusText.Text =
                    "Ожидание корректных данных.";

                ShowError(
                    "Проверьте формат вопроса, " +
                    "полученного от сервера.");

                return;
            }

            // Номер вопроса
            QuestionNumberText.Text =
                $"Вопрос {question.QuestionNumber} " +
                $"из {question.TotalQuestions}";

            // Общий прогресс игры
            GameProgressBar.Maximum =
                question.TotalQuestions;

            GameProgressBar.Value =
                question.QuestionNumber;

            // Текст вопроса
            QuestionText.Text = question.Text;

            // Формируем карточки ответов
            DisplayAnswers(question);

            // Сбрасываем статистику ответов
            AnsweredPlayersText.Text = "— / —";

            // Настраиваем визуальный таймер
            TimerProgressBar.Maximum =
                question.TimeLimitSeconds;

            TimerProgressBar.Foreground =
                CreateBrush("#FFDB58");

            TimerText.Foreground =
                CreateBrush("#FFDB58");

            // Используем время получения вопроса,
            // а не время открытия страницы
            DateTimeOffset receivedAt =
                _session.QuestionReceivedAt ??
                DateTimeOffset.UtcNow;

            _roundEndTime =
                receivedAt.AddSeconds(
                    question.TimeLimitSeconds);

            RoundStatusText.Text =
                "Ожидание ответов участников...";

            UpdateTimer();

            // Таймер запускается только
            // на активной странице
            if (_isPageActive &&
                !_isNavigating &&
                !_isNavigationPending &&
                _session.State == GameSessionState.RoundActive &&
                _roundEndTime.Value > DateTimeOffset.UtcNow &&
                _session.ConnectionStatus ==
                    ConnectionState.Connected &&
                !_session.RequiresSynchronization)
            {
                _timer.Start();
            }
        }

        // Формирование карточек ответов
        private void DisplayAnswers(
            Question question)
        {
            var answers =
                new List<AnswerDisplayItem>();

            for (int i = 0;
                 i < question.Options.Count;
                 i++)
            {
                AnswerOption option =
                    question.Options[i];

                answers.Add(
                    new AnswerDisplayItem
                    {
                        Id = option.Id,

                        Text = option.Text,

                        Symbol = AnswerSymbols[
                            i % AnswerSymbols.Length],

                        Background = CreateBrush(
                            AnswerColors[
                                i % AnswerColors.Length])
                    });
            }

            AnswersItemsControl.ItemsSource =
                answers;
        }

        // Событие таймера
        // Событие таймера
        private void Timer_Tick(
            object? sender,
            EventArgs e)
        {
            if (!_isPageActive ||
                _isNavigating ||
                _isNavigationPending ||
                _session.State != GameSessionState.RoundActive)
            {
                _timer.Stop();

                return;
            }

            UpdateTimer();
        }

        // Обновление оставшегося времени
        private void UpdateTimer()
        {
            if (_currentQuestion == null ||
                !_roundEndTime.HasValue)
            {
                return;
            }

            // При потере соединения точное
            // состояние раунда неизвестно
            if (_session.ConnectionStatus !=
                    ConnectionState.Connected ||
                _session.RequiresSynchronization)
            {
                _timer.Stop();

                TimerText.Text = "—";

                TimerProgressBar.Value = 0;

                RoundStatusText.Text =
                    "Ожидание синхронизации с сервером...";

                return;
            }

            double remainingSeconds =
                (_roundEndTime.Value -
                 DateTimeOffset.UtcNow)
                .TotalSeconds;

            remainingSeconds =
                Math.Max(0, remainingSeconds);

            remainingSeconds =
                Math.Min(
                    remainingSeconds,
                    _currentQuestion.TimeLimitSeconds);

            int displaySeconds =
                (int)Math.Ceiling(
                    remainingSeconds);

            TimerText.Text =
                displaySeconds.ToString();

            TimerProgressBar.Value =
                remainingSeconds;

            // Последние 5 секунд
            if (remainingSeconds <= 5)
            {
                TimerText.Foreground =
                    CreateBrush("#FF7676");

                TimerProgressBar.Foreground =
                    CreateBrush("#FF7676");
            }
            else
            {
                TimerText.Foreground =
                    CreateBrush("#FFDB58");

                TimerProgressBar.Foreground =
                    CreateBrush("#FFDB58");
            }

            // Локальное время закончилось
            if (remainingSeconds <= 0)
            {
                _timer.Stop();

                RoundStatusText.Text =
                    "Ожидание результатов от сервера...";

                // Здесь НЕ завершаем раунд.
                // Ждём событие round_result.
            }
        }

        // Получение результатов раунда
        private void OnRoundResultReceived(
            RoundResult result)
        {
            // Переходим в поток интерфейса WPF
            if (!Dispatcher.CheckAccess())
            {
                _ = Dispatcher.InvokeAsync(
                    () => OnRoundResultReceived(result));

                return;
            }

            // Проверяем состояние страницы
            if (!_isPageActive || _isNavigating)
            {
                return;
            }

            // Проверяем актуальность игровой сессии
            if (!_session.HasRoom ||
                _session.State != GameSessionState.RoundFinished)
            {
                return;
            }

            Question? question = _session.CurrentQuestion;

            RoundResult? currentResult =
                _session.CurrentRoundResult;

            if (question == null || currentResult == null)
            {
                ShowError(
                    "Не удалось получить данные " +
                    "завершённого раунда.");

                return;
            }

            // Останавливаем таймер
            _timer.Stop();

            TimerText.Text = "0";

            TimerProgressBar.Value = 0;

            RoundStatusText.Text =
                "Результаты раунда получены.";

            // Если предыдущая навигация ещё выполняется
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
                        !_isNavigating &&
                        _session.CurrentRoundResult != null)
                    {
                        OnRoundResultReceived(
                            _session.CurrentRoundResult);
                    }
                });

                return;
            }

            try
            {
                _isNavigating = true;

                var resultPage = new RoundResultPage();

                resultPage.SetRoundResult(
                    question,
                    currentResult);

                if (!MainWindow.Navigate(
                        resultPage,
                        clearHistory: true,
                        onError: message =>
                        {
                            _isNavigating = false;

                            if (_isPageActive)
                            {
                                ShowError(message);
                            }
                        }))
                {
                    _isNavigating = false;

                    ShowError(
                        "Не удалось открыть страницу результатов.");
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
                }
            }
        }


        // Обновление статистики ответов
        public void SetAnsweredPlayers(
            int answered,
            int total)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.InvokeAsync(
                    () => SetAnsweredPlayers(
                        answered,
                        total));

                return;
            }

            if (answered < 0 ||
                total < 0 ||
                answered > total)
            {
                return;
            }

            AnsweredPlayersText.Text =
                $"{answered} / {total}";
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

            // Используем актуальное состояние подключения
            state = _session.ConnectionStatus;

            UpdateConnectionStatus(state);

            // Не возобновляем таймер после завершения раунда
            if (_isNavigating ||
                _isNavigationPending ||
                _session.State != GameSessionState.RoundActive)
            {
                _timer.Stop();

                return;
            }

            if (state != ConnectionState.Connected ||
                _session.RequiresSynchronization)
            {
                _timer.Stop();

                TimerText.Text = "—";

                TimerProgressBar.Value = 0;

                RoundStatusText.Text =
                    "Ожидание синхронизации с сервером...";

                if (_session.RequiresSynchronization)
                {
                    ShowError(
                        "Необходимо восстановить " +
                        "состояние игрового раунда.");
                }
            }
            else
            {
                if (!_roundEndTime.HasValue)
                {
                    return;
                }

                HideError();

                UpdateTimer();

                if (_roundEndTime.Value >
                        DateTimeOffset.UtcNow)
                {
                    _timer.Start();

                    RoundStatusText.Text =
                        "Ожидание ответов участников...";
                }
            }
        }


        // Отображение состояния сети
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

            ConnectionStatusText.Foreground =
                CreateBrush(color);

            ConnectionIndicator.Fill =
                CreateBrush(color);
        }

        // Получение сетевой ошибки
        private void OnErrorOccurred(
            string message)
        {
            if (!Dispatcher.CheckAccess())
            {
                _ = Dispatcher.InvokeAsync(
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

        // Создание кисти из HEX-цвета
        private static SolidColorBrush CreateBrush(
            string color)
        {
            return new SolidColorBrush(
                (Color)ColorConverter
                    .ConvertFromString(color));
        }

        // Вспомогательная модель
        // для отображения карточки ответа
        public class AnswerDisplayItem
        {
            public int Id { get; set; }

            public string Text { get; set; }
                = string.Empty;

            public string Symbol { get; set; }
                = string.Empty;

            public Brush Background { get; set; }
                = Brushes.Transparent;
        }
    }
}
