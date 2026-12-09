using System;
using System.Windows.Navigation;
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

        // Защита от повторного завершения сессии
        private bool _isLeaving;

        // Конструктор для дизайнера Visual Studio
        public FinalResultPage()
        {
            InitializeComponent();

            _session = App.GameSession;
        }
        // Загрузка страницы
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
            _isLeaving = false;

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
            if (_isLoading ||
                !_isPageActive ||
                _isLeaving)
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
            if (_session.HasFinalLeaderboard &&
                _session.State == GameSessionState.GameFinished)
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

                // Проверяем актуальность запроса
                if (!_isPageActive ||
                    _isLeaving ||
                    cts.IsCancellationRequested)
                {
                    return;
                }

                DisplayLeaderboard(
                    leaderboard.ToList());

                StatusText.Text =
                    _session.State == GameSessionState.GameFinished
                        ? "Итоговые результаты получены."
                        : "Рейтинг получен. Завершение игры " +
                          "ещё не подтверждено сервером.";
            }
            catch (OperationCanceledException)
                when (cts.IsCancellationRequested)
            {
                // Запрос отменён при закрытии страницы
                // или завершении игровой сессии
            }
            catch (OperationCanceledException)
            {
                if (_isPageActive &&
                    !_isLeaving &&
                    !cts.IsCancellationRequested)
                {
                    ShowError(
                        "Превышено время ожидания сервера.");
                }
            }
            catch (Exception ex)
            {
                if (_isPageActive &&
                    !_isLeaving &&
                    !cts.IsCancellationRequested)
                {
                    ShowError(
                        ErrorMessageService.GetMessage(ex));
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

            if (!_isPageActive)
            {
                return;
            }

            LoadingProgressBar.Visibility =
                isLoading
                    ? Visibility.Visible
                    : Visibility.Collapsed;

            RetryButton.IsEnabled =
                !isLoading &&
                !_isLeaving &&
                _session.HasRoom;
        }

        // Повторная загрузка результатов
        private async void Retry_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (!_isPageActive ||
                _isLoading ||
                _isLeaving ||
                NavigationManager.IsNavigating ||
                !_session.HasRoom)
            {
                return;
            }

            await LoadLeaderboardAsync();
        }

        // Возвращение в главное меню
        private async void MainMenu_Click(
            object sender,
            RoutedEventArgs e)
        {
            // Защита от повторного выхода
            if (_isLeaving ||
                !_isPageActive ||
                NavigationManager.IsNavigating)
            {
                return;
            }

            _isLeaving = true;

            var button = sender as Button;

            if (button != null)
            {
                button.IsEnabled = false;
            }

            RetryButton.IsEnabled = false;

            try
            {
                // Подтверждение завершения сессии
                var result = MessageBox.Show(
                    "Вы действительно хотите завершить " +
                    "текущую игровую сессию и вернуться " +
                    "в главное меню?",
                    "Завершение игровой сессии",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);

                if (result != MessageBoxResult.Yes)
                {
                    return;
                }

                HideError();

                // Отменяем загрузку итогового рейтинга
                _loadingCts?.Cancel();

                StatusText.Text =
                    "Завершение игровой сессии...";

                // Отключаем соединение
                // и очищаем данные игровой сессии
                await _session.ResetSessionAsync();

                if (!_isPageActive)
                {
                    return;
                }

                // Возвращаемся в главное меню
                // с очисткой истории навигации
                if (!MainWindow.Navigate(
                        new MainPage(),
                        clearHistory: true))
                {
                    ShowExitError(
                        "Сессия завершена, но не удалось " +
                        "открыть главное меню. " +
                        "Попробуйте повторить выход.");
                }
            }
            catch (Exception ex)
            {
                if (_isPageActive)
                {
                    ShowExitError(
                        "Не удалось завершить сессию " +
                        "или открыть главное меню: " +
                        ErrorMessageService.GetMessage(ex));
                }
            }
            finally
            {
                _isLeaving = false;

                if (_isPageActive)
                {
                    if (button != null)
                    {
                        button.IsEnabled = true;
                    }

                    RetryButton.IsEnabled =
                        !_isLoading && _session.HasRoom;
                }
            }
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

        // Отображение ошибки завершения сессии
        private void ShowExitError(string message)
        {
            ErrorText.Text = message;

            ErrorPanel.Visibility =
                Visibility.Visible;

            RetryButton.Visibility =
                Visibility.Collapsed;

            StatusText.Text =
                "Ошибка завершения сессии или перехода.";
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
