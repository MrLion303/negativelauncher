using System;
using System.Windows;
using System.Windows.Input;
using Negative_Client.Services;

namespace Negative_Client
{
    public enum InstanceOptionsAction
    {
        None,
        CheckUpdates,
        VerifyIntegrity,
        Reinstall,
        Delete,
        Uninstall
    }


    public partial class InstanceOptionsWindow : Window
    {
        private readonly string _instanceId;
        private readonly PlaytimeService _playtimeService = new();

        public InstanceOptionsAction RequestedAction { get; private set; } =
            InstanceOptionsAction.None;


        public InstanceOptionsWindow(
            string instanceName,
            string instanceId,
            bool developerModeEnabled)
        {
            InitializeComponent();

            _instanceId = instanceId;

            WindowTitleText.Text =
                string.IsNullOrWhiteSpace(
                    instanceName)
                    ? "Opciones de instalación"
                    : $"Opciones de {instanceName}";

            if (developerModeEnabled)
            {
                DeveloperPlaytimePanel.Visibility = Visibility.Visible;
                Height = 640;
                RefreshPlaytimeText();
            }
        }


        private void RefreshPlaytimeText()
        {
            DeveloperPlaytimeText.Text =
                "Tiempo jugado: " +
                PlaytimeService.Format(
                    _playtimeService.GetTotalSeconds(_instanceId));
        }


        private void AdjustPlaytime(long adjustmentSeconds)
        {
            try
            {
                _playtimeService.AdjustTotalSeconds(
                    _instanceId,
                    adjustmentSeconds);

                RefreshPlaytimeText();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    this,
                    "No se pudo actualizar el tiempo jugado.\n\n" + ex.Message,
                    "Tiempo jugado",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }


        private void AddFiveMinutes_Click(object sender, RoutedEventArgs e)
        {
            AdjustPlaytime(5 * 60);
        }


        private void SubtractFiveMinutes_Click(object sender, RoutedEventArgs e)
        {
            AdjustPlaytime(-5 * 60);
        }


        private void AddOneHour_Click(object sender, RoutedEventArgs e)
        {
            AdjustPlaytime(60 * 60);
        }


        private void SubtractOneHour_Click(object sender, RoutedEventArgs e)
        {
            AdjustPlaytime(-60 * 60);
        }


        private void TitleBar_MouseLeftButtonDown(
            object sender,
            MouseButtonEventArgs e)
        {
            if (e.LeftButton ==
                MouseButtonState.Pressed)
            {
                DragMove();
            }
        }


        private void Close_Click(
            object sender,
            RoutedEventArgs e)
        {
            DialogResult =
                false;
        }


        private void CheckUpdates_Click(
            object sender,
            RoutedEventArgs e)
        {
            RequestedAction =
                InstanceOptionsAction.CheckUpdates;


            DialogResult =
                true;
        }


        private void VerifyIntegrity_Click(
            object sender,
            RoutedEventArgs e)
        {
            RequestedAction =
                InstanceOptionsAction.VerifyIntegrity;


            DialogResult =
                true;
        }


        private bool ConfirmDangerousAction(
            string title,
            string description,
            string confirmText)
        {
            DangerousActionDialog dialog =
                new DangerousActionDialog(
                    title,
                    description,
                    confirmText)
                {
                    Owner = this
                };

            return dialog.ShowDialog() == true;
        }


        private void Reinstall_Click(
            object sender,
            RoutedEventArgs e)
        {
            bool confirmed =
                ConfirmDangerousAction(
                    "Reinstalar instalación",
                    "Se eliminará todo el contenido de la carpeta de esta instancia, incluidos mundos, mods, capturas y archivos añadidos manualmente. Después, Negative Client instalará nuevamente los archivos del modpack y comprobará y preparará Minecraft. Los archivos compartidos de Minecraft que utilizan otras instancias se conservarán. Esta acción no se puede deshacer.",
                    "REINSTALAR");

            if (!confirmed)
            {
                return;
            }

            RequestedAction =
                InstanceOptionsAction.Reinstall;

            DialogResult =
                true;
        }


        private void Uninstall_Click(
            object sender,
            RoutedEventArgs e)
        {
            bool confirmed =
                ConfirmDangerousAction(
                    "Desinstalar instalación",
                    "Se eliminarán los archivos locales de esta instalación, incluidos mundos, mods, capturas y archivos añadidos manualmente. La instancia seguirá apareciendo en la lista para que puedas volver a descargarla después. Los archivos compartidos de Minecraft que utilizan otras instancias se conservarán.",
                    "DESINSTALAR");

            if (!confirmed)
            {
                return;
            }

            RequestedAction =
                InstanceOptionsAction.Uninstall;

            DialogResult =
                true;
        }


        private void Delete_Click(
            object sender,
            RoutedEventArgs e)
        {
            RequestedAction =
                InstanceOptionsAction.Delete;


            DialogResult =
                true;
        }
    }
}
