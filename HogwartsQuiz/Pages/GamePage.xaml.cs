
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using HogwartsQuiz.Models;

namespace HogwartsQuiz.Pages
{
    public partial class GamePage : Page
    {
        // Текущий вопрос, полученный от сервера
        private Question? _currentQuestion = null;

        // Состояние текущего раунда
        private bool _isRoundActive = false;

        public GamePage()
        {
            InitializeComponent();
        }

        // Отображение нового вопроса от сервера
        public void SetQuestion(Question question)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.Invoke(() => SetQuestion(question));
                return;
            }

            if (question == null)
            {
                return;
            }

            // Проверка полученных данных
            if (question.Options == null ||
                question.Options.Count != 4 ||
                question.Options.Exists(option => option == null) ||
                question.TotalQuestions <= 0 ||
                question.QuestionNumber <= 0 ||
                question.QuestionNumber > question.TotalQuestions ||
                question.TimeLimitSeconds <= 0)
            {
                RoundStatusText.Text =
                    "Получены некорректные данные вопроса";

                return;
            }

            _currentQuestion = question;
            _isRoundActive = true;

            // Отображаем номер вопроса
            QuestionNumberText.Text =
                $"ВОПРОС {question.QuestionNumber} " +
                $"ИЗ {question.TotalQuestions}";

            // Обновляем общий прогресс викторины
            QuestionProgressBar.Value =
                (double)question.QuestionNumber /
                question.TotalQuestions * 100;

            // Отображаем текст вопроса
            QuestionText.Text = question.Text;

            // Отображаем варианты ответа
            AnswerAText.Text = question.Options[0].Text;
            AnswerBText.Text = question.Options[1].Text;
            AnswerCText.Text = question.Options[2].Text;
            AnswerDText.Text = question.Options[3].Text;

            // Отображаем начальное время от сервера
            SetRemainingTime(
                question.Id,
                question.TimeLimitSeconds);

            // Ожидаем статистику нового раунда
            AnswerCountText.Text = "— / —";
            AnswerProgressBar.Value = 0;

            AnswerStatusText.Text =
                "Ожидание данных об ответах";

            RoundStatusText.Text =
                "Раунд в процессе";
        }

        // Обновление оставшегося времени
        public void SetRemainingTime(
            int questionId,
            int remainingSeconds)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.Invoke(() =>
                    SetRemainingTime(
                        questionId,
                        remainingSeconds));

                return;
            }

            if (_currentQuestion == null ||
                !_isRoundActive ||
                _currentQuestion.Id != questionId)
            {
                return;
            }

            // Ограничиваем значение для отображения
            int seconds = Math.Max(
                0,
                Math.Min(
                    remainingSeconds,
                    _currentQuestion.TimeLimitSeconds));

            TimeSpan time =
                TimeSpan.FromSeconds(seconds);

            TimerText.Text =
                time.ToString(@"mm\:ss");

            // Обновляем прогресс таймера
            TimerProgressBar.Value =
                (double)seconds /
                _currentQuestion.TimeLimitSeconds * 100;

            // Меняем цвет таймера при окончании времени
            if (seconds <= 5)
            {
                TimerText.Foreground = Brushes.IndianRed;
                TimerProgressBar.Foreground = Brushes.IndianRed;
            }
            else
            {
                SolidColorBrush goldBrush =
                    new SolidColorBrush(
                        Color.FromRgb(255, 219, 88));

                TimerText.Foreground = goldBrush;
                TimerProgressBar.Foreground = goldBrush;
            }

            if (seconds == 0)
            {
                RoundStatusText.Text =
                    "Время истекло. Ожидание результатов...";
            }
        }

        // Обновление статистики ответов от сервера
        public void SetAnswerStatistics(
            int questionId,
            int answeredCount,
            int totalPlayers)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.Invoke(() =>
                    SetAnswerStatistics(
                        questionId,
                        answeredCount,
                        totalPlayers));

                return;
            }

            if (_currentQuestion == null ||
                !_isRoundActive ||
                _currentQuestion.Id != questionId)
            {
                return;
            }

            if (totalPlayers < 0 ||
                answeredCount < 0 ||
                answeredCount > totalPlayers)
            {
                return;
            }

            AnswerCountText.Text =
                $"{answeredCount} / {totalPlayers}";

            if (totalPlayers > 0)
            {
                AnswerProgressBar.Value =
                    (double)answeredCount /
                    totalPlayers * 100;
            }
            else
            {
                AnswerProgressBar.Value = 0;
            }

            if (totalPlayers == 0)
            {
                AnswerStatusText.Text =
                    "Нет участников";
            }
            else if (answeredCount == totalPlayers)
            {
                AnswerStatusText.Text =
                    "Все участники ответили";
            }
            else
            {
                AnswerStatusText.Text =
                    "Ожидание ответов участников...";
            }
        }

        // Завершение раунда по сообщению сервера
        public void SetRoundFinished()
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.Invoke(SetRoundFinished);
                return;
            }

            if (_currentQuestion == null)
            {
                return;
            }

            _isRoundActive = false;

            TimerText.Text = "00:00";
            TimerProgressBar.Value = 0;

            RoundStatusText.Text =
                "Раунд завершён. Получены результаты.";

            // TODO: Переход на RoundResultPage
            // после получения и обработки round_result.
        }

        // Обновление состояния подключения
        public void SetConnectionStatus(bool isConnected)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.Invoke(() =>
                    SetConnectionStatus(isConnected));

                return;
            }

            if (isConnected)
            {
                ConnectionIndicator.Fill =
                    Brushes.LightGreen;

                StatusText.Text =
                    "Подключение к серверу установлено";
            }
            else
            {
                ConnectionIndicator.Fill =
                    Brushes.IndianRed;

                StatusText.Text =
                    "Нет подключения к серверу";

                // Не показываем устаревшее время
                TimerText.Text = "--:--";
                TimerProgressBar.Value = 0;
            }
        }
    }
}
