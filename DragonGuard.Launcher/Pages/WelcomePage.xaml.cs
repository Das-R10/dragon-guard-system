using System;
using System.Windows;
using System.Windows.Controls;

namespace DragonGuard.Launcher.Pages
{
    /// <summary>
    /// Interaction logic for WelcomePage.xaml
    /// </summary>
    public partial class WelcomePage : UserControl
    {
        private MainWindow _mainWindow;

        public WelcomePage(MainWindow mainWindow)
        {
            InitializeComponent();
            _mainWindow = mainWindow;

            // Check if already configured
            if (!string.IsNullOrEmpty(_mainWindow.Config.CompanyToken))
            {
                FirstRunPanel.Visibility = Visibility.Collapsed;
                ConfiguredPanel.Visibility = Visibility.Visible;
            }
        }

        private void NextButton_Click(object sender, RoutedEventArgs e)
        {
            _mainWindow.NavigateToStep(2);
        }

        private void GoToStatusButton_Click(object sender, RoutedEventArgs e)
        {
            _mainWindow.NavigateToStep(4);
        }
    }
}
