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
        private bool CreationOutcomeUnknown =>
            _session.CreationOutcomeUnknown;

        public CreateRoomPage()
        {
            InitializeComponent();

            _session = App.GameSession;

            SetLoading(false);

            if (CreationOutcomeUnknown)
            {
                ShowError(
                    "Результат предыдущего запроса " +
                    "создания комнаты неизвестен.\n" +
                    "Необходимо уточнить её состояние на сервере.");
            }
        }

        // Нажатие кнопки создания комнаты
        private async void CreateRoom_Click(
            object sender,
            RoutedEventArgs e)
        {
            // Защита от повторного нажатия
            // и одновременной навигации
            if (_isLoading ||
                CreationOutcomeUnknown ||
                NavigationManager.IsNavigating)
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

                if (!MainWindow.Navigate(
                        lobbyPage,
                        clearHistory: true))
                {
                    ShowError(
                        "Не удалось открыть игровое лобби. " +
                        "Попробуйте повторить переход.");
                }

                NavigationService.Navigate(lobbyPage);
            }

            catch (ApiException ex)
            {
                string message =
                    ErrorMessageService.GetMessage(ex);

                // Сервер мог обработать запрос,
                // но не вернуть успешный ответ
                if ((int)ex.StatusCode >= 500 ||
                    (int)ex.StatusCode == 408)
                {
                    MarkUnknownOutcome(message);
                }
                else
                {
                    ShowError(message);
                }
            }
            catch (HttpRequestException ex)
            {
                // Не удалось получить ответ от сервера
                MarkUnknownOutcome(
                    ErrorMessageService.GetMessage(ex));
            }
            catch (OperationCanceledException)
            {
                // Превышено время ожидания запроса
                MarkUnknownOutcome(
                    "Превышено время ожидания ответа сервера.");
            }
            catch (SerializationException ex)
            {
                // Сервер вернул некорректные данные
                MarkUnknownOutcome(
                    ErrorMessageService.GetMessage(ex));
            }
            catch (InvalidOperationException ex)
            {
                // Ошибка конфигурации или состояния
                ShowError(
                    ErrorMessageService.GetMessage(ex));
            }
            catch (Exception ex)
            {
                // Непредвиденная ошибка
                MarkUnknownOutcome(
                    ErrorMessageService.GetMessage(ex));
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
                !CreationOutcomeUnknown;

            QuestionCountComboBox.IsEnabled = canEdit;

            TimeLimitComboBox.IsEnabled = canEdit;

            CreateRoomButton.IsEnabled =
                !isLoading &&
                !CreationOutcomeUnknown;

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

        // Отображение неизвестного результата создания комнаты
        private void MarkUnknownOutcome(string message)
        {
            if (CreationOutcomeUnknown)
            {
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
            if (_isLoading ||
                _session.HasRoom ||
                NavigationManager.IsNavigating)
            {
                return;
            }

            try
            {
                if (!MainWindow.Navigate(
                        new MainPage(),
                        clearHistory: true))
                {
                    ShowError(
                        "Не удалось вернуться в главное меню.");
                }
            }
            catch (Exception ex)
            {
                ShowError(
                    "Ошибка перехода в главное меню: " +
                    ErrorMessageService.GetMessage(ex));
            }
        }
    }
}
