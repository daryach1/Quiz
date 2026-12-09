using System.Configuration;
using System.Data;
using System.Windows;
using HogwartsQuiz.Services;

namespace HogwartsQuiz
{
    public partial class App : Application
    {
        // Единая игровая сессия приложения
        public static GameSessionService GameSession
        {
            get;
            private set;
        } = null!;

        protected override void OnStartup(
            StartupEventArgs e)
        {
            // Создаём сервис при запуске приложения
            GameSession = new GameSessionService();

            base.OnStartup(e);
        }
    }

}
