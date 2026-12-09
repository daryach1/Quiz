using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using HogwartsQuiz.Models;

namespace HogwartsQuiz.Pages
{
    public partial class RoundResultPage : Page
    {
        // Результаты, полученные от сервера
        private readonly ObservableCollection<LeaderboardEntry>
            _leaderboard = new ObservableCollection<LeaderboardEntry>();

        // Завершённый вопрос
        private Question? _currentQuestion;

        // Получены ли результаты раунда
        private bool _hasResults = false;

        // Состояние подключения к серверу
        private bool _isConnected = false;

        public RoundResultPage()
        {
            InitializeComponent();

            // Привязываем коллекцию к таблице
            LeaderboardListBox.ItemsSource = _leaderboard;

            UpdateInterface();
        }

        // Отображение результатов раунда
        public void SetRoundResult(
            Question question,
            RoundResult result)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.Invoke(() =>
                    SetRoundResult(question, result));

                return;
            }

            // Проверяем полученные данные
            if (question == null ||
                result == null ||
                question.Options == null ||
                result.Leaderboard == null ||
                question.QuestionNumber <= 0 ||
                question.TotalQuestions <= 0 ||
                question.QuestionNumber > question.TotalQuestions)
            {
                _hasResults = false;

                StatusText.Text =
                    "Получены некорректные результаты раунда";

                UpdateInterface();

                return;
            }

            _currentQuestion = question;

            // Находим правильный вариант по ID
            AnswerOption? correctOption =
                question.Options.FirstOrDefault(
                    option => option != null &&
                    option.Id == result.CorrectOptionId);

            if (correctOption == null)
            {
                _hasResults = false;

                StatusText.Text =
                    "Не удалось определить правильный вариант";

                UpdateInterface();

                return;
            }

            // Отображаем номер завершённого вопроса
            QuestionNumberText.Text =
                $"Вопрос {question.QuestionNumber} " +
                $"из {question.TotalQuestions}";

            // Отображаем правильный ответ
            CorrectAnswerText.Text = correctOption.Text;

            // Обновляем таблицу рейтинга
            _leaderboard.Clear();

            foreach (LeaderboardEntry player
                     in result.Leaderboard)
            {
                if (player != null)
                {
                    _leaderboard.Add(player);
                }
            }

            _hasResults = true;

            // Проверяем, был ли вопрос последним
            if (question.QuestionNumber ==
                question.TotalQuestions)
            {
                NextQuestionButton.Content =
                    "ИТОГОВЫЕ РЕЗУЛЬТАТЫ";
            }
            else
            {
                NextQuestionButton.Content =
                    "СЛЕДУЮЩИЙ ВОПРОС";
            }

            StatusText.Text = _isConnected
                ? "Результаты раунда получены"
                : "Результаты получены. Нет подключения к серверу";

            UpdateInterface();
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

            _isConnected = isConnected;

            if (_isConnected)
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
            }

            UpdateInterface();
        }

        // Обновление элементов интерфейса
        private void UpdateInterface()
        {
            PlayerCountText.Text = _hasResults
                ? _leaderboard.Count.ToString()
                : "—";

            EmptyLeaderboardText.Visibility =
                _leaderboard.Count == 0
                ? Visibility.Visible
                : Visibility.Collapsed;

            EmptyLeaderboardText.Text = _hasResults
                ? "В рейтинге нет участников"
                : "Ожидание результатов от сервера...";

            NextQuestionButton.IsEnabled =
                _hasResults &&
                _isConnected &&
                _currentQuestion != null;
        }

        // Переход к следующему вопросу
        private void NextQuestion_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (!_isConnected ||
                !_hasResults ||
                _currentQuestion == null)
            {
                return;
            }

            // Если завершён последний вопрос
            if (_currentQuestion.QuestionNumber ==
                _currentQuestion.TotalQuestions)
            {
                // TODO: Получить итоговый рейтинг
                // через GET /api/rooms/{pin}/leaderboard.
                // После успешного ответа открыть
                // FinalResultPage.

                StatusText.Text =
                    "Получение итоговых результатов " +
                    "через API ещё не подключено";

                return;
            }

            // TODO: Отправить серверу команду
            // перехода к следующему вопросу.
            // Дождаться события new_question.

            StatusText.Text =
                "Команда следующего вопроса " +
                "ещё не подключена к серверу";
        }
    }
}
