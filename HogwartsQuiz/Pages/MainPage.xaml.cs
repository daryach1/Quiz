using System.Windows;
using System.Windows.Controls;

namespace HogwartsQuiz.Pages
{
    public partial class MainPage : Page
    {
        public MainPage()
        {
            InitializeComponent();
        }

        private void CreateRoom_Click(object sender, RoutedEventArgs e)
        {
            MainWindow.Navigate(
                new CreateRoomPage(),
                clearHistory: false);
        }

        private void Exit_Click(object sender, RoutedEventArgs e)
        {
            Application.Current.MainWindow?.Close();
        }
    }
}
