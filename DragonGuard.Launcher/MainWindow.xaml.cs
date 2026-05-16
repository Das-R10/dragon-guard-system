using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Media;
using DragonGuard.Launcher.Pages;
using DragonGuard.Launcher.Services;
using Application = System.Windows.Application;
using Color = System.Windows.Media.Color;
using Brushes = System.Windows.Media.Brushes;

namespace DragonGuard.Launcher
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        private NotifyIcon? _notifyIcon;
        private int _currentStep = 1;
        private bool _setupComplete = false;
        private RegistryConfig _config;

        // Pages
        private WelcomePage? _welcomePage;
        private AccountSetupPage? _accountSetupPage;
        private PairingPage? _pairingPage;
        private StatusPage? _statusPage;

        public MainWindow()
        {
            InitializeComponent();
            _config = RegistryConfig.Load();

            SetupNotifyIcon();
            CheckExistingConfiguration();
        }

        private void CheckExistingConfiguration()
        {
            // If already configured, go straight to status page
            if (!string.IsNullOrEmpty(_config.CompanyToken) &&
                !string.IsNullOrEmpty(_config.OwnerBleMacAddress))
            {
                _currentStep = 4;
                _setupComplete = true;
            }

            UpdateSidebarState();
            NavigateToStep(_currentStep);
        }

        private void SetupNotifyIcon()
        {
            _notifyIcon = new NotifyIcon
            {
                Icon = SystemIcons.Shield,
                Text = "DragonGuard",
                Visible = false
            };

            var contextMenu = new ContextMenuStrip();
            contextMenu.Items.Add("Open DragonGuard", null, (s, e) => ShowFromTray());
            contextMenu.Items.Add(new ToolStripSeparator());
            contextMenu.Items.Add("Exit", null, (s, e) => Application.Current.Shutdown());

            _notifyIcon.ContextMenuStrip = contextMenu;
            _notifyIcon.Click += (s, e) =>
            {
                if (e is MouseEventArgs me && me.Button == MouseButtons.Left)
                {
                    ShowFromTray();
                }
            };
        }

        private void UpdateSidebarState()
        {
            // Reset all steps
            ResetStepStyle(1);
            ResetStepStyle(2);
            ResetStepStyle(3);
            ResetStepStyle(4);

            // Apply completed styles
            for (int i = 1; i < _currentStep; i++)
            {
                SetStepCompleted(i);
            }

            // Apply current step style
            SetStepCurrent(_currentStep);

            // Enable/disable click handlers based on setup completion
            Step1Border.MouseLeftButtonDown -= StepBorder_Click;
            Step2Border.MouseLeftButtonDown -= StepBorder_Click;
            Step3Border.MouseLeftButtonDown -= StepBorder_Click;
            Step4Border.MouseLeftButtonDown -= StepBorder_Click;

            if (_setupComplete)
            {
                Step1Border.MouseLeftButtonDown += StepBorder_Click;
                Step2Border.MouseLeftButtonDown += StepBorder_Click;
                Step3Border.MouseLeftButtonDown += StepBorder_Click;
                Step4Border.MouseLeftButtonDown += StepBorder_Click;
                Step1Border.Cursor = System.Windows.Input.Cursors.Hand;
                Step2Border.Cursor = System.Windows.Input.Cursors.Hand;
                Step3Border.Cursor = System.Windows.Input.Cursors.Hand;
                Step4Border.Cursor = System.Windows.Input.Cursors.Hand;
            }
        }

        private void ResetStepStyle(int step)
        {
            switch (step)
            {
                case 1:
                    Step1NumberBg.Color = (Color)FindResource("BorderColor");
                    Step1Title.Foreground = (SolidColorBrush)FindResource("TextSecondaryBrush");
                    Step1Subtitle.Foreground = (SolidColorBrush)FindResource("TextSecondaryBrush");
                    Step1Number.Foreground = (SolidColorBrush)FindResource("TextSecondaryBrush");
                    Step1Number.Text = "1";
                    break;
                case 2:
                    Step2NumberBg.Color = (Color)FindResource("BorderColor");
                    Step2Title.Foreground = (SolidColorBrush)FindResource("TextSecondaryBrush");
                    Step2Number.Foreground = (SolidColorBrush)FindResource("TextSecondaryBrush");
                    Step2Number.Text = "2";
                    break;
                case 3:
                    Step3NumberBg.Color = (Color)FindResource("BorderColor");
                    Step3Title.Foreground = (SolidColorBrush)FindResource("TextSecondaryBrush");
                    Step3Number.Foreground = (SolidColorBrush)FindResource("TextSecondaryBrush");
                    Step3Number.Text = "3";
                    break;
                case 4:
                    Step4NumberBg.Color = (Color)FindResource("BorderColor");
                    Step4Title.Foreground = (SolidColorBrush)FindResource("TextSecondaryBrush");
                    Step4Number.Foreground = (SolidColorBrush)FindResource("TextSecondaryBrush");
                    Step4Number.Text = "4";
                    break;
            }
        }

        private void SetStepCompleted(int step)
        {
            var greenBrush = (SolidColorBrush)FindResource("AccentGreenBrush");
            switch (step)
            {
                case 1:
                    Step1NumberBg.Color = (Color)FindResource("AccentGreen");
                    Step1Number.Foreground = Brushes.White;
                    Step1Number.Text = "✓";
                    break;
                case 2:
                    Step2NumberBg.Color = (Color)FindResource("AccentGreen");
                    Step2Number.Foreground = Brushes.White;
                    Step2Number.Text = "✓";
                    break;
                case 3:
                    Step3NumberBg.Color = (Color)FindResource("AccentGreen");
                    Step3Number.Foreground = Brushes.White;
                    Step3Number.Text = "✓";
                    break;
            }
        }

        private void SetStepCurrent(int step)
        {
            var blueColor = (Color)FindResource("AccentBlue");
            var blueBrush = (SolidColorBrush)FindResource("AccentBlueBrush");

            switch (step)
            {
                case 1:
                    Step1NumberBg.Color = blueColor;
                    Step1Title.Foreground = blueBrush;
                    Step1Number.Foreground = Brushes.White;
                    Step1Bg.Color = (Color)FindResource("BackgroundHover");
                    break;
                case 2:
                    Step2NumberBg.Color = blueColor;
                    Step2Title.Foreground = blueBrush;
                    Step2Number.Foreground = Brushes.White;
                    Step2Bg.Color = (Color)FindResource("BackgroundHover");
                    break;
                case 3:
                    Step3NumberBg.Color = blueColor;
                    Step3Title.Foreground = blueBrush;
                    Step3Number.Foreground = Brushes.White;
                    Step3Bg.Color = (Color)FindResource("BackgroundHover");
                    break;
                case 4:
                    Step4NumberBg.Color = blueColor;
                    Step4Title.Foreground = blueBrush;
                    Step4Number.Foreground = Brushes.White;
                    Step4Bg.Color = (Color)FindResource("BackgroundHover");
                    break;
            }
        }

        private void StepBorder_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (!_setupComplete) return;

            int step = 1;
            if (sender == Step2Border) step = 2;
            else if (sender == Step3Border) step = 3;
            else if (sender == Step4Border) step = 4;

            NavigateToStep(step);
        }

        public void NavigateToStep(int step)
        {
            _currentStep = step;
            UpdateSidebarState();

            switch (step)
            {
                case 1:
                    if (_welcomePage == null)
                        _welcomePage = new WelcomePage(this);
                    ContentArea.Content = _welcomePage;
                    break;
                case 2:
                    if (_accountSetupPage == null)
                        _accountSetupPage = new AccountSetupPage(this);
                    ContentArea.Content = _accountSetupPage;
                    break;
                case 3:
                    if (_pairingPage == null)
                        _pairingPage = new PairingPage(this);
                    ContentArea.Content = _pairingPage;
                    break;
                case 4:
                    if (_statusPage == null)
                        _statusPage = new StatusPage(this);
                    ContentArea.Content = _statusPage;
                    break;
            }
        }

        public void MarkStepComplete(int step)
        {
            if (step >= _currentStep)
            {
                NavigateToStep(step + 1);
            }

            if (step == 3)
            {
                _setupComplete = true;
                UpdateSidebarState();
            }
        }

        public void MinimizeToTray()
        {
            if (_notifyIcon != null)
            {
                _notifyIcon.Visible = true;
                Hide();
            }
        }

        public void ShowFromTray()
        {
            Show();
            WindowState = WindowState.Normal;
            Activate();
            Focus();
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            if (_setupComplete && _notifyIcon != null)
            {
                e.Cancel = true;
                MinimizeToTray();
            }
            else
            {
                _notifyIcon?.Dispose();
                base.OnClosing(e);
            }
        }

        public RegistryConfig Config => _config;
    }
}
