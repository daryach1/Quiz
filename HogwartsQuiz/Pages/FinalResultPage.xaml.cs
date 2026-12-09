
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using HogwartsQuiz.Models;
using HogwartsQuiz.Services;

namespace HogwartsQuiz.Pages
{
    public partial class FinalResultPage : Page
    {
        private readonly GameSessionService _session;

        private CancellationTokenSource? _loadingCts;

        private bool _isLoading;

        private bool _isPageActive;

        // Конструктор для дизайнера Visual Studio
        public FinalResultPage()
        {
            InitializeComponent();

            _session = App.GameSession;
        }
        // Загрузка страницы
        private async void Page_Loaded(
            object sender,
            RoutedEventArgs e)
        {
            if (_isPageActive)
                return;

            _isPageActive = true;

            await LoadLeaderboardAsync();
        }

        // Выгрузка страницы
        private void Page_Unloaded(
            object sender,
            RoutedEventArgs e)
        {
            _isPageActive = false;

            _loadingCts?.Cancel();

            _loadingCts = null;

            _isLoading = false;
        }

        // Получение итогового рейтинга

        private async Task LoadLeaderboardAsync()
        {
            if (_isLoading || !_isPageActive)
            {
                return;
            }

            HideError();

            // Проверяем наличие игровой комнаты
            if (!_session.HasRoom)
            {
                ShowError(
                    "Отсутствуют данные игровой комнаты.");

                return;
            }

            // Если итоговый рейтинг уже получен,
            // повторный запрос не отправляем
            if (_session.State == GameSessionState.GameFinished)
            {
                DisplayLeaderboard(
                    _session.FinalLeaderboard.ToList());

                StatusText.Text =
                    "Итоговые результаты получены.";

                return;
            }

            var cts = new CancellationTokenSource();

            _loadingCts = cts;

            SetLoading(true);

            try
            {
                StatusText.Text =
                    "Получение итоговых результатов...";

                // Получаем рейтинг через игровую сессию
                var leaderboard =
                    await _session.LoadFinalLeaderboardAsync(
                        cts.Token);

                if (!_isPageActive ||
                    cts.IsCancellationRequested)
                {
                    return;
                }

                DisplayLeaderboard(
                    leaderboard.ToList());

                StatusText.Text =
                    "Итоговые результаты получены.";
            }
            catch (OperationCanceledException)
                when (cts.IsCancellationRequested)
            {
                // Запрос отменён при закрытии страницы
            }
            catch (OperationCanceledException)
            {
                if (_isPageActive &&
                    !cts.IsCancellationRequested)
                {
                    ShowError(
                        "Превышено время ожидания сервера.");
                }
            }
            catch (ApiException ex)
            {
                if (_isPageActive &&
                    !cts.IsCancellationRequested)
                {
                    ShowError(ex.Message);
                }
            }
            catch (HttpRequestException)
            {
                if (_isPageActive &&
                    !cts.IsCancellationRequested)
                {
                    ShowError(
                        "Не удалось подключиться к серверу.");
                }
            }
            catch (JsonException)
            {
                if (_isPageActive &&
                    !cts.IsCancellationRequested)
                {
                    ShowError(
                        "Сервер вернул некорректные данные.");
                }
            }
            catch (Exception ex)
            {
                if (_isPageActive &&
                    !cts.IsCancellationRequested)
                {
                    ShowError(
                        "Не удалось загрузить результаты: " +
                        ex.Message);
                }
            }
            finally
            {
                if (_loadingCts == cts)
                {
                    _loadingCts = null;

                    SetLoading(false);
                }

                cts.Dispose();
            }
        }


        // Отображение итогового рейтинга
        private void DisplayLeaderboard(
            List<LeaderboardEntry> leaderboard)
        {
            var sortedLeaderboard =
                leaderboard
                    .OrderBy(player => player.Rank)
                    .ToList();

            LeaderboardItemsControl.ItemsSource =
                sortedLeaderboard;

            PlayersCountText.Text =
                $"Всего участников: " +
                $"{sortedLeaderboard.Count}";

            EmptyResultsText.Visibility =
                sortedLeaderboard.Count == 0
                    ? Visibility.Visible
                    : Visibility.Collapsed;

            EmptyResultsText.Text =
                "В итоговом рейтинге нет участников.";

            DisplayPodium(sortedLeaderboard);
        }

        // Отображение победителей
        private void DisplayPodium(
            List<LeaderboardEntry> leaderboard)
        {
            // Если несколько игроков заняли одно место,
            // не выбираем победителя произвольно.
            // Все участники остаются в общей таблице.

            bool hasTiedPlaces = leaderboard
                .Where(player =>
                    player.Rank >= 1 &&
                    player.Rank <= 3)
                .GroupBy(player => player.Rank)
                .Any(group => group.Count() > 1);

            if (hasTiedPlaces)
            {
                PodiumPanel.Visibility =
                    Visibility.Collapsed;

                return;
            }

            var first = leaderboard
                .FirstOrDefault(p => p.Rank == 1);

            var second = leaderboard
                .FirstOrDefault(p => p.Rank == 2);

            var third = leaderboard
                .FirstOrDefault(p => p.Rank == 3);

            SetWinner(
                FirstPlace,
                first,
                150,
                "🥇");

            SetWinner(
                SecondPlace,
                second,
                110,
                "🥈");

            SetWinner(
                ThirdPlace,
                third,
                80,
                "🥉");

            PodiumPanel.Visibility =
                first != null ||
                second != null ||
                third != null
                    ? Visibility.Visible
                    : Visibility.Collapsed;
        }

        // Настройка отдельного призового места
        private void SetWinner(
            ContentControl control,
            LeaderboardEntry? player,
            double height,
            string medal)
        {
            if (player == null)
            {
                control.Content = null;

                control.Visibility =
                    Visibility.Collapsed;

                return;
            }

            control.Content = new WinnerDisplayItem
            {
                Rank = player.Rank,

                Nickname = player.Nickname,

                House = player.HouseDisplayName,

                ScoreText = $"{player.Score} баллов",

                Color = player.RankColor,

                Height = height,

                Medal = medal
            };

            control.Visibility =
                Visibility.Visible;
        }

        // Состояние загрузки
        private void SetLoading(bool isLoading)
        {
            _isLoading = isLoading;

            LoadingProgressBar.Visibility =
                isLoading
                    ? Visibility.Visible
                    : Visibility.Collapsed;

            RetryButton.IsEnabled =
                !isLoading;
        }

        // Повторная загрузка результатов
        private async void Retry_Click(
            object sender,
            RoutedEventArgs e)
        {
            await LoadLeaderboardAsync();
        }

        // Возвращение в главное меню
        private void MainMenu_Click(
            object sender,
            RoutedEventArgs e)
        {
            // Завершение сетевой сессии
            // подключим на следующем этапе.

            MessageBox.Show(
                "Возвращение в главное меню будет " +
                "доступно после подключения завершения " +
                "игровой сессии.",
                "Завершение игры",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }

        // Отображение ошибки
        private void ShowError(string message)
        {
            ErrorText.Text = message;

            ErrorPanel.Visibility =
                Visibility.Visible;

            RetryButton.Visibility =
                Visibility.Visible;

            StatusText.Text =
                "Ошибка загрузки результатов.";
        }

        // Скрытие ошибки
        private void HideError()
        {
            ErrorText.Text = string.Empty;

            ErrorPanel.Visibility =
                Visibility.Collapsed;

            RetryButton.Visibility =
                Visibility.Collapsed;
        }

        // Модель отображения победителя
        public class WinnerDisplayItem
        {
            public int Rank { get; set; }

            public string Nickname { get; set; }
                = string.Empty;

            public string House { get; set; }
                = string.Empty;

            public string ScoreText { get; set; }
                = string.Empty;

            public string Color { get; set; }
                = "#FFFFFF";

            public double Height { get; set; }

            public string Medal { get; set; }
                = string.Empty;
        }
    }
}
