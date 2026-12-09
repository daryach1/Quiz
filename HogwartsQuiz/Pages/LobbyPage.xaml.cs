using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using HogwartsQuiz.Models;

namespace HogwartsQuiz.Pages
{
    public partial class LobbyPage : Page
    {
        // Коллекция игроков, полученных от сервера
        private readonly ObservableCollection<Player> _players =
            new ObservableCollection<Player>();

        // PIN-код текущей комнаты
        private string _roomPin = string.Empty;

        // Состояние соединения с сервером
        private bool _isConnected = false;

        public LobbyPage(string pin)
        {
            InitializeComponent();

            // Привязка коллекции к списку игроков
            PlayersListBox.ItemsSource = _players;

            // Реакция на изменение коллекции
            _players.CollectionChanged += (sender, e) =>
            {
                UpdateLobby();
            };

            UpdateLobby();
        }

        // Установка PIN-кода, полученного от сервера
        public void SetRoomPin(string pin)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.Invoke(() => SetRoomPin(pin));
                return;
            }

            _roomPin = pin ?? string.Empty;

            RoomPinText.Text =
                string.IsNullOrWhiteSpace(_roomPin)
                ? "— — — — — —"
                : _roomPin;

            UpdateLobby();
        }

        // Обновление полного списка игроков
        public void SetPlayers(IEnumerable<Player> players)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.Invoke(() => SetPlayers(players));
                return;
            }

            _players.Clear();

            if (players != null)
            {
                foreach (Player player in players)
                {
                    _players.Add(player);
                }
            }

            UpdateLobby();
        }

        // Добавление игрока после события от сервера
        public void AddPlayer(Player player)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.Invoke(() => AddPlayer(player));
                return;
            }

            if (player == null ||
                string.IsNullOrWhiteSpace(player.Id))
            {
                return;
            }

            // Не допускаем дублирования игрока в интерфейсе
            foreach (Player existingPlayer in _players)
            {
                if (existingPlayer.Id == player.Id)
                {
                    return;
                }
            }

            _players.Add(player);
        }

        // Удаление отключившегося игрока
        public void RemovePlayer(string playerId)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.Invoke(() => RemovePlayer(playerId));
                return;
            }

            for (int i = 0; i < _players.Count; i++)
            {
                if (_players[i].Id == playerId)
                {
                    _players.RemoveAt(i);
                    break;
                }
            }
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
                ConnectionIndicator.Fill = Brushes.LightGreen;

                StatusText.Text =
                    "Подключение к серверу установлено";
            }
            else
            {
                ConnectionIndicator.Fill = Brushes.IndianRed;

                StatusText.Text =
                    "Нет подключения к серверу";
            }

            UpdateLobby();
        }

        // Обновление элементов интерфейса
        private void UpdateLobby()
        {
            PlayerCountText.Text =
                _players.Count.ToString();

            EmptyPlayersText.Visibility =
                _players.Count == 0
                ? Visibility.Visible
                : Visibility.Collapsed;

            CopyPinButton.IsEnabled =
                !string.IsNullOrWhiteSpace(_roomPin);

            StartGameButton.IsEnabled =
                _isConnected &&
                _players.Count > 0 &&
                !string.IsNullOrWhiteSpace(_roomPin);
        }

        // Копирование PIN-кода
        private void CopyPin_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(_roomPin))
            {
                return;
            }

            try
            {
                Clipboard.SetText(_roomPin);

                StatusText.Text =
                    "PIN-код скопирован";
            }
            catch (Exception)
            {
                StatusText.Text =
                    "Не удалось скопировать PIN-код";
            }
        }

        // Запуск викторины
        private void StartGame_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (!_isConnected)
            {
                StatusText.Text =
                    "Нет подключения к серверу";

                return;
            }

            // TODO: Отправить WebSocket-событие start_game.
            // Переход на GamePage после ответа сервера.

            StatusText.Text =
                "Отправка команды запуска ещё не подключена";
        }

        // Закрытие комнаты
        private void CloseRoom_Click(
            object sender,
            RoutedEventArgs e)
        {
            // Если реальная комната ещё не создана,
            // просто возвращаемся в главное меню.
            if (string.IsNullOrWhiteSpace(_roomPin))
            {
                MainWindow.Navigate(new MainPage());
                return;
            }

            MessageBoxResult result = MessageBox.Show(
                "Вы действительно хотите закрыть игровую комнату?",
                "Закрытие комнаты",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (result != MessageBoxResult.Yes)
            {
                return;
            }

            // TODO: Отправить запрос закрытия комнаты.
            // Вернуться в меню после подтверждения сервера.

            StatusText.Text =
                "Закрытие комнаты через API ещё не подключено";
        }
    }
}


