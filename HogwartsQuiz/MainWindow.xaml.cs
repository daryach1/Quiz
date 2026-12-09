using HogwartsQuiz.Pages;
using System.Windows;
using System.Windows.Controls;

namespace HogwartsQuiz
{
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();

            MainFrame.Navigate(new RoundResultPage());
        }

        public static void Navigate(Page page)
        {
            if(Application.Current.MainWindow is MainWindow window)
            {
                window.MainFrame.Navigate(page);
                while (window.MainFrame.CanGoBack)
                {
                    window.MainFrame.RemoveBackEntry();
                }
            }
        }
    }
}