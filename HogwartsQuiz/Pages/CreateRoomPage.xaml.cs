using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace HogwartsQuiz.Pages
{
    public partial class CreateRoomPage : Page
    {
        public CreateRoomPage()
        {
            InitializeComponent();

            // Отображаем параметры по умолчанию
            UpdateSettings();
        }

        // Получение количества вопросов
        private int GetQuestionCount()
        {
            if (QuestionCountComboBox.SelectedItem
                is ComboBoxItem item &&
                int.TryParse(item.Tag?.ToString(), out int count))
            {
                return count;
            }

            return 0;
        }

        // Получение времени на ответ
        private int GetAnswerTime()
        {
            if (AnswerTimeComboBox.SelectedItem
                is ComboBoxItem item &&
                int.TryParse(item.Tag?.ToString(), out int time))
            {
                return time;
            }

            return 0;
        }

        // Событие изменения параметров
        private void Settings_SelectionChanged(
            object sender,
            SelectionChangedEventArgs e)
        {
            UpdateSettings();
        }

        // Обновление карточки параметров
        private void UpdateSettings()
        {
            // Проверяем, завершена ли инициализация
            // элементов страницы
            if (QuestionCountComboBox == null ||
                AnswerTimeComboBox == null ||
                QuestionCountText == null ||
                AnswerTimeText == null ||
                StatusText == null)
            {
                return;
            }

            QuestionCountText.Text =
                GetQuestionCount().ToString();

            AnswerTimeText.Text =
                $"{GetAnswerTime()} сек.";

            StatusText.Text =
                "PIN-код будет получен от сервера";

            StatusText.Foreground =
                new SolidColorBrush(
                    Color.FromRgb(181, 201, 237));
        }

        // Создание игровой комнаты
        private void CreateRoom_Click(
            object sender,
            RoutedEventArgs e)
        {
            int questionCount = GetQuestionCount();
            int answerTime = GetAnswerTime();

            // Проверка выбранных параметров
            if (questionCount <= 0 || answerTime <= 0)
            {
                StatusText.Text =
                    "Выберите корректные параметры викторины.";

                StatusText.Foreground = Brushes.IndianRed;

                return;
            }

            // TODO: Подключить POST /api/rooms
            // после согласования API с сервером.

            StatusText.Text =
                "Сервер пока не подключён. Комната не создана.";

            StatusText.Foreground =
                new SolidColorBrush(
                    Color.FromRgb(255, 219, 88));
        }

        // Возвращение в главное меню
        private void Back_Click(
            object sender,
            RoutedEventArgs e)
        {
            MainWindow.Navigate(new MainPage());
        }
    }
}
