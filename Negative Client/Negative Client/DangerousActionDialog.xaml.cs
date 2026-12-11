using System.Windows;
using System.Windows.Input;

namespace Negative_Client
{
    public partial class DangerousActionDialog : Window
    {
        public DangerousActionDialog(
            string title,
            string description,
            string confirmText)
        {
            InitializeComponent();

            WindowTitleText.Text = title;
            DescriptionText.Text = description;
            ConfirmButton.Content = confirmText;
        }


        private void TitleBar_MouseLeftButtonDown(
            object sender,
            MouseButtonEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed)
            {
                DragMove();
            }
        }


        private void Close_Click(
            object sender,
            RoutedEventArgs e)
        {
            DialogResult = false;
        }


        private void Cancel_Click(
            object sender,
            RoutedEventArgs e)
        {
            DialogResult = false;
        }


        private void Confirm_Click(
            object sender,
            RoutedEventArgs e)
        {
            DialogResult = true;
        }
    }
}
