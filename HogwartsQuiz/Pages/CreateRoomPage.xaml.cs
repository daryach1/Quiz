using System.Windows;
using System.Windows.Controls;

namespace HogwartsQuiz.Pages
{
    public partial class CreateRoomPage : Page
    {
        public CreateRoomPage()
        {
            InitializeComponent();
        }

        private void Back_Click(object sender, RoutedEventArgs e)
        {
            MainWindow.Navigate(new MainPage());
        }
    }
}
