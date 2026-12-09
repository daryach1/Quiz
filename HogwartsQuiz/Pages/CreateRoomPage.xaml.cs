
using System;
using System.Net.Http;
using System.Runtime.Serialization;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using HogwartsQuiz.Configuration;
using HogwartsQuiz.Services;

namespace HogwartsQuiz.Pages
{
    public partial class CreateRoomPage : Page
    {
        // Общая игровая сессия приложения
        private readonly GameSessionService _session;

        // Выполняется ли запрос к серверу
        private bool _isLoading;

        // Неизвестен ли результат отправленного POST
        private bool _creationOutcomeUnknown;

        public CreateRoomPage()
        {
            InitializeComponent();

            _session = App.GameSession;
        }

        // Нажатие кнопки создания комнаты
        private async void CreateRoom_Click(
            object sender,
            RoutedEventArgs e)
        {
            // Защита от повторного нажатия
            if (_isLoading || _creationOutcomeUnknown)
            {
                return;
            }

            HideError();

            // Проверяем, настроен ли адрес сервера
            if (string.IsNullOrWhiteSpace(
                    ServerConfig.ApiBaseUrl))
            {
                ShowError(
                    "Адрес API-сервера не настроен. " +
                    "Проверьте конфигурацию приложения.");

                return;
            }

            // Получаем количество вопросов
            if (!TryGetSelectedValue(
                    QuestionCountComboBox,
                    out int questionCount))
            {
                ShowError(
                    "Выберите количество вопросов.");

                return;
            }

            // Получаем время на ответ
            if (!TryGetSelectedValue(
                    TimeLimitComboBox,
                    out int timeLimitSeconds))
            {
                ShowError(
                    "Выберите время на ответ.");

                return;
            }

            // Включаем состояние загрузки
            SetLoading(true);

            try
            {
                // Если комната уже создана,
                // повторный POST не отправляем
                string pin;

                if (_session.HasRoom)
                {
                    pin = _session.RoomPin;
                }
                else
                {
                    pin = await _session.CreateRoomAsync(
                        questionCount,
                        timeLimitSeconds);
                }

                // Переходим в лобби
                // с полученным от сервера PIN-кодом
                var lobbyPage = new LobbyPage(pin);

                if (NavigationService == null)
                {
                    ShowError(
                        "Не удалось открыть игровое лобби.");

                    return;
                }

                NavigationService.Navigate(lobbyPage);
            }
            catch (ApiException ex)
            {
                // Сервер вернул HTTP-ошибку
                if ((int)ex.StatusCode >= 500)
                {
                    MarkUnknownOutcome(ex.Message);
                }
                else
                {
                    ShowError(ex.Message);
                }
            }
            catch (HttpRequestException)
            {
                // Соединение с сервером недоступно
                MarkUnknownOutcome(
                    "Не удалось получить ответ от сервера.");
            }
            catch (TaskCanceledException)
            {
                // Превышено время ожидания запроса
                MarkUnknownOutcome(
                    "Превышено время ожидания ответа.");
            }
            catch (SerializationException)
            {
                // Сервер вернул некорректный JSON
                MarkUnknownOutcome(
                    "Получен некорректный ответ сервера.");
            }
            catch (InvalidOperationException ex)
            {
                // Ошибка конфигурации или состояния
                ShowError(ex.Message);
            }
            catch (Exception)
            {
                // Непредвиденная ошибка
                MarkUnknownOutcome(
                    "Не удалось завершить создание комнаты.");
            }
            finally
            {
                // Возвращаем интерфейс
                // в обычное состояние
                SetLoading(false);
            }
        }

        // Получение числового значения из ComboBox
        private bool TryGetSelectedValue(
            ComboBox comboBox,
            out int value)
        {
            value = 0;

            if (comboBox.SelectedItem
                is ComboBoxItem selectedItem)
            {
                return int.TryParse(
                           selectedItem.Tag?.ToString(),
                           out value)
                       && value > 0;
            }

            return false;
        }

        // Управление состоянием загрузки
        private void SetLoading(bool isLoading)
        {
            _isLoading = isLoading;

            LoadingPanel.Visibility = isLoading
                ? Visibility.Visible
                : Visibility.Collapsed;

            bool canEdit =
                !isLoading &&
                !_session.HasRoom &&
                !_creationOutcomeUnknown;

            QuestionCountComboBox.IsEnabled = canEdit;

            TimeLimitComboBox.IsEnabled = canEdit;

            CreateRoomButton.IsEnabled =
                !isLoading &&
                !_creationOutcomeUnknown;

            BackButton.IsEnabled =
                !isLoading &&
                !_session.HasRoom;

            if (isLoading)
            {
                CreateRoomButton.Content =
                    "СОЗДАНИЕ КОМНАТЫ...";
            }
            else if (_session.HasRoom)
            {
                CreateRoomButton.Content =
                    "ПЕРЕЙТИ В ЛОББИ";
            }
            else
            {
                CreateRoomButton.Content =
                    "СОЗДАТЬ КОМНАТУ";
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

        // Обработка ситуации, когда неизвестно,
        // успел ли сервер создать комнату
        private void MarkUnknownOutcome(string message)
        {
            if (!_session.HasRoom)
            {
                _creationOutcomeUnknown = true;

                ShowError(
                    message +
                    "\nКомната могла быть создана на сервере. " +
                    "Перед повторным запросом необходимо " +
                    "уточнить её состояние.");
            }
            else
            {
                ShowError(message);
            }
        }

        // Возвращение в главное меню
        private void Back_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (_isLoading || _session.HasRoom)
            {
                return;
            }

            NavigationService?.Navigate(
                new MainPage());
        }
    }
}
