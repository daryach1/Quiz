
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Navigation;
using System.Windows.Threading;

namespace HogwartsQuiz.Services
{
    public static class NavigationManager
    {
        // Выполняется ли переход между страницами
        private static bool _isNavigating;

        public static bool IsNavigating =>
            _isNavigating;

        // Действия, ожидающие завершения навигации
        private static event Action? NavigationCompleted;

        // Переход на указанную страницу
        public static bool Navigate(
            NavigationService navigation,
            Page page,
            bool clearHistory = false,
            Action<string>? onError = null)
        {
            if (navigation == null)
            {
                throw new ArgumentNullException(
                    nameof(navigation));
            }

            if (page == null)
            {
                throw new ArgumentNullException(
                    nameof(page));
            }

            Application.Current.Dispatcher.VerifyAccess();

            if (_isNavigating)
            {
                return false;
            }

            _isNavigating = true;

            bool completed = false;

            // Завершение навигации
            void CompleteNavigation()
            {
                if (completed)
                {
                    return;
                }

                completed = true;

                navigation.LoadCompleted -= OnLoadCompleted;
                navigation.NavigationFailed -= OnNavigationFailed;
                navigation.NavigationStopped -= OnNavigationStopped;

                _isNavigating = false;

                var callbacks = NavigationCompleted;

                NavigationCompleted = null;

                if (callbacks != null)
                {
                    _ = Application.Current.Dispatcher.InvokeAsync(
                        () => callbacks(),
                        DispatcherPriority.Background);
                }
            }

            // Уведомление об ошибке
            void ReportError(string message)
            {
                if (onError != null)
                {
                    onError(message);
                }
                else
                {
                    MessageBox.Show(
                        message,
                        "Ошибка навигации",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                }
            }

            // Страница успешно загружена
            void OnLoadCompleted(
                object sender,
                NavigationEventArgs e)
            {
                try
                {
                    if (clearHistory)
                    {
                        ClearHistory(navigation);
                    }
                }
                finally
                {
                    CompleteNavigation();
                }
            }

            // Ошибка навигации
            void OnNavigationFailed(
                object sender,
                NavigationFailedEventArgs e)
            {
                e.Handled = true;

                CompleteNavigation();

                ReportError(
                    "Не удалось открыть страницу: " +
                    ErrorMessageService.GetMessage(
                        e.Exception));
            }

            // Навигация остановлена
            void OnNavigationStopped(
                object sender,
                NavigationEventArgs e)
            {
                CompleteNavigation();

                onError?.Invoke(
                    "Переход между страницами отменён.");
            }

            navigation.LoadCompleted += OnLoadCompleted;
            navigation.NavigationFailed += OnNavigationFailed;
            navigation.NavigationStopped += OnNavigationStopped;

            try
            {
                bool started = navigation.Navigate(page);

                if (!started)
                {
                    CompleteNavigation();
                }

                return started;
            }
            catch
            {
                CompleteNavigation();

                throw;
            }
        }

        // Выполнение действия после навигации
        public static void RunWhenIdle(
            Action action)
        {
            if (action == null)
            {
                throw new ArgumentNullException(
                    nameof(action));
            }

            Application.Current.Dispatcher.VerifyAccess();

            if (_isNavigating)
            {
                NavigationCompleted += action;
            }
            else
            {
                _ = Application.Current.Dispatcher.InvokeAsync(
                    action,
                    DispatcherPriority.Background);
            }
        }

        // Очистка истории переходов
        public static void ClearHistory(
            NavigationService navigation)
        {
            if (navigation == null)
            {
                throw new ArgumentNullException(
                    nameof(navigation));
            }

            Application.Current.Dispatcher.VerifyAccess();

            while (navigation.CanGoBack)
            {
                navigation.RemoveBackEntry();
            }
        }
    }
}
