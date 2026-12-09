using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using HogwartsQuiz.Models;

namespace HogwartsQuiz.Pages
{
    public partial class FinalResultPage : Page
    {
        // Коллекция итогового рейтинга
        private readonly ObservableCollection<LeaderboardEntry>
            _leaderboard = new ObservableCollection<LeaderboardEntry>();

        // Получены ли итоговые результаты
        private bool _hasResults = false;

        // Событие выхода в главное меню
        public event EventHandler? MainMenuRequested;

        public FinalResultPage()
        {
            InitializeComponent();

            // Привязываем коллекцию к таблице
            FinalLeaderboard.ItemsSource = _leaderboard;

            // Начальное состояние страницы
            UpdateInterface();
        }

        // Отображение итоговых результатов от сервера
        public void SetFinalResults(
            IEnumerable<LeaderboardEntry> leaderboard)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.Invoke(() =>
                    SetFinalResults(leaderboard));

                return;
            }

            // Проверяем наличие данных
            if (leaderboard == null)
            {
                SetError(
                    "Сервер не передал итоговые результаты");

                return;
            }

            // Получаем список участников
            List<LeaderboardEntry> players = leaderboard
                .Where(player => player != null)
                .ToList();

            // Проверяем корректность мест
            if (players.Any(player => player.Rank <= 0))
            {
                SetError(
                    "Получены некорректные данные рейтинга");

                return;
            }

            // Очищаем предыдущие результаты
            _leaderboard.Clear();

            // Отображаем места, полученные от сервера
            foreach (LeaderboardEntry player in players
                         .OrderBy(player => player.Rank))
            {
                _leaderboard.Add(player);
            }

            _hasResults = true;

            // Обновляем пьедестал победителей
            UpdatePodium();

            // Обновляем интерфейс
            UpdateInterface();

            StatusIndicator.Fill = Brushes.LightGreen;

            StatusText.Text =
                "Итоговые результаты получены";

            MainMenuButton.IsEnabled = true;
        }

        // Отображение первых трёх мест
        private void UpdatePodium()
        {
            // Получаем участников по местам,
            // которые определил сервер
            List<LeaderboardEntry> firstPlace =
                _leaderboard
                    .Where(player => player.Rank == 1)
                    .ToList();

            List<LeaderboardEntry> secondPlace =
                _leaderboard
                    .Where(player => player.Rank == 2)
                    .ToList();

            List<LeaderboardEntry> thirdPlace =
                _leaderboard
                    .Where(player => player.Rank == 3)
                    .ToList();

            // Первое место
            SetWinner(
                firstPlace,
                FirstNameText,
                FirstHouseText,
                FirstScoreText);

            // Второе место
            SetWinner(
                secondPlace,
                SecondNameText,
                SecondHouseText,
                SecondScoreText);

            // Третье место
            SetWinner(
                thirdPlace,
                ThirdNameText,
                ThirdHouseText,
                ThirdScoreText);
        }

        // Заполнение карточки победителя
        private void SetWinner(
            List<LeaderboardEntry> players,
            TextBlock nameText,
            TextBlock houseText,
            TextBlock scoreText)
        {
            // Если участника на данном месте нет
            if (players.Count == 0)
            {
                nameText.Text = "—";
                houseText.Text = "—";
                scoreText.Text = "— баллов";

                houseText.Foreground =
                    new SolidColorBrush(
                        Color.FromRgb(181, 201, 237));

                return;
            }

            // Если сервер присвоил одинаковое место
            // нескольким участникам
            if (players.Count > 1)
            {
                nameText.Text = string.Join(
                    "\n",
                    players.Select(player => player.Nickname));

                houseText.Text = "Разделённое место";

                scoreText.Text = string.Join(
                    "\n",
                    players.Select(player =>
                        $"{player.Nickname}: {player.Score}"));

                houseText.Foreground =
                    new SolidColorBrush(
                        Color.FromRgb(181, 201, 237));

                return;
            }

            LeaderboardEntry player = players[0];

            nameText.Text = player.Nickname;

            houseText.Text = player.HouseName;

            scoreText.Text = $"{player.Score} баллов";

            // Устанавливаем цвет факультета
            houseText.Foreground =
                GetHouseBrush(player.House);
        }

        // Получение цвета факультета
        private Brush GetHouseBrush(string house)
        {
            switch (house)
            {
                case "Gryffindor":
                    return new SolidColorBrush(
                        Color.FromRgb(255, 118, 118));

                case "Slytherin":
                    return new SolidColorBrush(
                        Color.FromRgb(96, 211, 148));

                case "Ravenclaw":
                    return new SolidColorBrush(
                        Color.FromRgb(120, 181, 255));

                case "Hufflepuff":
                    return new SolidColorBrush(
                        Color.FromRgb(255, 219, 88));

                default:
                    return new SolidColorBrush(
                        Color.FromRgb(181, 201, 237));
            }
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
                ? "В итоговом рейтинге нет участников"
                : "Ожидание итоговых результатов...";
        }

        // Состояние загрузки результатов
        public void SetLoading()
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.Invoke(SetLoading);
                return;
            }

            _hasResults = false;

            _leaderboard.Clear();

            UpdatePodium();

            UpdateInterface();

            StatusIndicator.Fill = Brushes.Gold;

            StatusText.Text =
                "Загрузка итоговых результатов...";

            MainMenuButton.IsEnabled = false;
        }

        // Отображение ошибки получения результатов
        public void SetError(string message)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.Invoke(() => SetError(message));
                return;
            }

            _hasResults = false;

            _leaderboard.Clear();

            UpdatePodium();

            UpdateInterface();

            EmptyLeaderboardText.Text =
                "Не удалось получить итоговый рейтинг";

            StatusIndicator.Fill = Brushes.IndianRed;

            StatusText.Text = message;

            MainMenuButton.IsEnabled = true;
        }

        // Возвращение в главное меню
        private void MainMenu_Click(
            object sender,
            RoutedEventArgs e)
        {
            // При интеграции с сервером обработчик
            // события будет завершать клиентскую сессию
            if (MainMenuRequested != null)
            {
                MainMenuRequested.Invoke(
                    this,
                    EventArgs.Empty);

                return;
            }

            // Пока сервер не подключён,
            // выполняем обычную навигацию
            NavigationService?.Navigate(new MainPage());
        }
    }
}

