using HogwartsQuiz.Pages;
using HogwartsQuiz.Services;
using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;

namespace HogwartsQuiz
{
    public partial class MainWindow : Window
    {
        // Выполняется завершение приложения
        private bool _isClosing;

        // Разрешено окончательное закрытие
        private bool _allowClose;
        public MainWindow()
        {
            InitializeComponent();

            MainFrame.Navigate(new MainPage());
        }

        public static bool Navigate(
             Page page,
             bool clearHistory = true,
             Action<string>? onError = null)
        {
            if (Application.Current.MainWindow
                is not MainWindow window)
            {
                return false;
            }

            return NavigationManager.Navigate(
                window.MainFrame.NavigationService,
                page,
                clearHistory,
                onError);
        }
        private async void Window_Closing(
            object? sender,
            CancelEventArgs e)
        {
            // Ресурсы уже освобождены
            if (_allowClose)
            {
                return;
            }

            // Временно отменяем закрытие окна
            e.Cancel = true;

            // Защита от повторного закрытия
            if (_isClosing)
            {
                return;
            }

            // Если есть активная игровая комната,
            // запрашиваем подтверждение
            if (App.GameSession.HasRoom)
            {
                var result = MessageBox.Show(
                    "Текущая игровая сессия будет закрыта. " +
                    "Вы действительно хотите выйти?",
                    "Выход из приложения",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);

                if (result != MessageBoxResult.Yes)
                {
                    return;
                }
            }

            _isClosing = true;

            IsEnabled = false;

            try
            {
                // Освобождаем ресурсы игровой сессии
                await App.GameSession.DisposeAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Ошибка при освобождении ресурсов: " +
                    ErrorMessageService.GetMessage(ex),
                    "Завершение приложения",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
            finally
            {
                _allowClose = true;

                // Повторно закрываем окно
                // после завершения асинхронной операции
                await Dispatcher.InvokeAsync(() => Close());
            }
        }

    }
}