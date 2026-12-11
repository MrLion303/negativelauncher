using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Negative_Client.Models;
using Negative_Client.Services;

namespace Negative_Client
{
    public partial class MainWindow : Window
    {
        private readonly GoogleDriveService _driveService;
        private readonly ModpackCatalogService _modpackCatalogService;
        private readonly InstanceService _instanceService;
        private readonly ModpackInstallerService _modpackInstallerService;
        private readonly LauncherStateService _launcherStateService;
        private readonly ImageCacheService _imageCacheService;
        private readonly MicrosoftAccountService _microsoftAccountService;
        private readonly LauncherPreferencesService _launcherPreferencesService;
        private readonly MinecraftGameService _minecraftGameService;
        private readonly MinecraftSkinService _minecraftSkinService;
        private readonly DiscordRichPresenceService _discordRichPresenceService;

        private LauncherUpdateService? _launcherUpdateService;
        private LauncherUpdateInfo? _availableLauncherUpdate;
        private bool _updateOperationRunning;
        private bool _launcherUpdateCheckCompleted;

        private readonly Dictionary<string, InstalledInstance> _instances =
            new(StringComparer.OrdinalIgnoreCase);

        private readonly Dictionary<string, Button> _instanceButtons =
            new(StringComparer.OrdinalIgnoreCase);

        private readonly Dictionary<string, ModpackManifest?> _remoteManifests =
            new(StringComparer.OrdinalIgnoreCase);

        private readonly Dictionary<string, InstanceOperationState> _operations =
            new(StringComparer.OrdinalIgnoreCase);

        private InstalledInstance? _selectedInstance;
        private string? _lastPlayedInstanceId;
        private Process? _runningMinecraftProcess;
        private string? _runningMinecraftInstanceId;

        private GameConsoleWindow? _gameConsoleWindow;

        private string? _operationUiInstanceId;

        private double _lastDownloadProgressVisualValue;

        private static readonly Brush AccentBrush =
            new SolidColorBrush(
                Color.FromRgb(
                    79,
                    195,
                    215));

        private static readonly Brush NormalBorderBrush =
            Brushes.Transparent;


        private sealed class InstanceOperationState
        {
            public bool IsRunning { get; set; }

            public bool IsUpdate { get; set; }

            public double Progress { get; set; }

            public string Message { get; set; } =
                string.Empty;


            public string StageMessage { get; set; } =
                string.Empty;


            public string ButtonText { get; set; } =
                string.Empty;


            public DownloadOperationController Controller { get; } =
                new DownloadOperationController();


            public ModpackManifest? Manifest { get; set; }
        }


        public MainWindow()
        {
            InitializeComponent();

            Version currentLauncherVersion =
                typeof(MainWindow).Assembly.GetName().Version ??
                new Version(1, 0, 0, 0);

            string displayedVersion =
                currentLauncherVersion.ToString(3);

            Title = $"Negative Client {displayedVersion}";
            LauncherVersionText.Text = $"Negative Client {displayedVersion}";

            _driveService =
                new GoogleDriveService();

            _modpackCatalogService =
                new ModpackCatalogService();

            _instanceService =
                new InstanceService();

            _modpackInstallerService =
                new ModpackInstallerService(
                    _driveService,
                    _instanceService);

            _launcherStateService =
                new LauncherStateService();

            _imageCacheService =
                new ImageCacheService(
                    _driveService);

            _microsoftAccountService =
                MicrosoftAccountService.Instance;

            _launcherPreferencesService =
                new LauncherPreferencesService();

            _minecraftGameService =
                new MinecraftGameService(
                    _instanceService);

            _minecraftSkinService =
                new MinecraftSkinService();

            _discordRichPresenceService =
                new DiscordRichPresenceService("1071536677820055733");

            Loaded +=
                MainWindow_Loaded;

            Closed +=
                (_, _) => _discordRichPresenceService.Dispose();
        }


        // =====================================================
        // INICIO DEL LAUNCHER
        // =====================================================

        private async void MainWindow_Loaded(
            object sender,
            RoutedEventArgs e)
        {
            LauncherPreferences startupPreferences =
                await _launcherPreferencesService
                    .LoadAsync();


            _instanceService
                .ConfigureStorageRoot(
                    startupPreferences.StorageRootPath);


            List<InstalledInstance> instances =
                await _instanceService
                    .LoadAllAsync();

            foreach (InstalledInstance instance in instances)
            {
                _instances[instance.Id] =
                    instance;
            }

            _lastPlayedInstanceId =
                await _launcherStateService
                    .GetLastPlayedInstanceIdAsync();

            await _microsoftAccountService
                .InitializeAsync();

            LoadLauncherBrandingAssets();

            RefreshMicrosoftWarning();

            await RefreshQuickAccountUiAsync();

            await RefreshDeveloperModeStateAsync();

            RefreshInstanceButtons();

            if (_microsoftAccountService.IsSignedIn)
            {
                LoginGate.Visibility = Visibility.Collapsed;
                ResizeMode = ResizeMode.CanResize;
                ShowHome();
            }
            else
            {
                LoginGate.Visibility = Visibility.Visible;
                ResizeMode = ResizeMode.NoResize;
                LoginOptionsPanel.Visibility = Visibility.Visible;
                OfflineLoginPanel.Visibility = Visibility.Collapsed;
                LoginStatusText.Text = string.Empty;
            }

            RefreshDiscordPresence();

            _ = CheckForLauncherUpdateAsync();
        }



        private async void LoginMicrosoftButton_Click(object sender, RoutedEventArgs e)
        {
            SetLoginBusy(true, "Conectando con Microsoft...");
            try
            {
                await _microsoftAccountService.AddAccountInteractivelyAsync();
                LoginGate.Visibility = Visibility.Collapsed;
                ResizeMode = ResizeMode.CanResize;
                RefreshMicrosoftWarning();
                await RefreshQuickAccountUiAsync();
                ShowHome();
                RefreshDiscordPresence();
            }
            catch (Exception ex)
            {
                LoginStatusText.Text = "No se pudo iniciar sesión: " + ex.Message;
            }
            finally
            {
                SetLoginBusy(false, LoginStatusText.Text);
            }
        }

        private void ChooseOfflineLoginButton_Click(object sender, RoutedEventArgs e)
        {
            LoginOptionsPanel.Visibility = Visibility.Collapsed;
            OfflineLoginPanel.Visibility = Visibility.Visible;
            LoginStatusText.Text = string.Empty;
            OfflineUsernameBox.Focus();
        }

        private void BackToLoginOptionsButton_Click(object sender, RoutedEventArgs e)
        {
            OfflineLoginPanel.Visibility = Visibility.Collapsed;
            LoginOptionsPanel.Visibility = Visibility.Visible;
            LoginStatusText.Text = string.Empty;
        }

        private void MicrosoftWarning_Click(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            if (AccountSettingsButton.IsEnabled)
            {
                AccountSettingsButton_Click(
                    AccountSettingsButton,
                    new RoutedEventArgs(Button.ClickEvent, AccountSettingsButton));
            }
        }

        private async void LoginOfflineButton_Click(object sender, RoutedEventArgs e)
        {
            string username = OfflineUsernameBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(username) || username.Length < 3 ||
                username.Length > 16 || username.Any(ch => !char.IsLetterOrDigit(ch) && ch != '_'))
            {
                LoginStatusText.Text = "Escribe un nombre de 3 a 16 caracteres: letras, números o _.";
                return;
            }

            SetLoginBusy(true, "Preparando perfil sin conexión...");
            try
            {
                OfflineAccountService offlineService = new OfflineAccountService();
                await offlineService.SaveAsync(username, null, "wide");
                await _microsoftAccountService.SetAccountModeAsync(
                    MicrosoftAccountService.OfflineAccountMode);
                await _microsoftAccountService.InitializeAsync();

                LoginGate.Visibility = Visibility.Collapsed;
                ResizeMode = ResizeMode.CanResize;
                RefreshMicrosoftWarning();
                await RefreshQuickAccountUiAsync();
                ShowHome();
                RefreshDiscordPresence();
            }
            catch (Exception ex)
            {
                LoginStatusText.Text = "No se pudo crear el perfil: " + ex.Message;
            }
            finally
            {
                SetLoginBusy(false, LoginStatusText.Text);
            }
        }

        private void SetLoginBusy(bool busy, string message)
        {
            LoginMicrosoftButton.IsEnabled = !busy;
            LoginOfflineButton.IsEnabled = !busy;
            OfflineUsernameBox.IsEnabled = !busy;
            LoginStatusText.Text = message;
        }

        private async Task CheckForLauncherUpdateAsync()
        {
            try
            {
                _launcherUpdateService = new LauncherUpdateService();

                _availableLauncherUpdate =
                    await _launcherUpdateService.CheckForUpdatesAsync();

                _launcherUpdateCheckCompleted = true;
                RefreshLauncherUpdateUi();
            }
            catch
            {
                // Si GitHub no está disponible, el launcher continúa funcionando normalmente.
                _availableLauncherUpdate = null;
                _launcherUpdateCheckCompleted = true;
                RefreshLauncherUpdateUi();
            }
        }


        private void RefreshLauncherUpdateUi()
        {
            bool updateAvailable = _availableLauncherUpdate != null;
            Visibility visibility = updateAvailable
                ? Visibility.Visible
                : Visibility.Collapsed;

            UpdateAvailableButton.Visibility = visibility;
            LoginUpdateAvailableButton.Visibility = visibility;

            MandatoryUpdateOverlay.Visibility =
                _availableLauncherUpdate?.IsMandatory == true
                    ? Visibility.Visible
                    : Visibility.Collapsed;

            if (_availableLauncherUpdate is not LauncherUpdateInfo update)
            {
                return;
            }

            string updateType =
                update.IsMandatory ? "obligatoria" : "opcional";
            string tooltip =
                $"Actualizar a Negative Client {update.Version} ({updateType})";

            UpdateAvailableButton.ToolTip = tooltip;
            LoginUpdateAvailableButton.ToolTip = tooltip;

            Brush iconBrush = update.IsMandatory
                ? new SolidColorBrush(Color.FromRgb(230, 184, 76))
                : new SolidColorBrush(Color.FromRgb(123, 231, 246));

            UpdateAvailableIcon.Stroke = iconBrush;
            LoginUpdateAvailableIcon.Stroke = iconBrush;

            MandatoryUpdateVersionText.Text =
                $"La versión {update.Version} es necesaria para continuar.";
        }


        private async void UpdateAvailable_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (_availableLauncherUpdate != null)
            {
                await PromptForLauncherUpdateAsync(_availableLauncherUpdate);
            }
        }


        private async void MandatoryUpdateButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (_availableLauncherUpdate != null)
            {
                await PromptForLauncherUpdateAsync(_availableLauncherUpdate);
            }
        }


        private async Task PromptForLauncherUpdateAsync(LauncherUpdateInfo update)
        {
            LauncherUpdateService? updateService = _launcherUpdateService;

            if (_updateOperationRunning || updateService == null)
            {
                return;
            }

            string version = update.Version;

            MessageBoxResult answer = MessageBox.Show(
                this,
                $"Hay una actualización de Negative Client disponible ({version}).\n\n" +
                "¿Quieres descargarla e instalarla ahora?",
                "Actualizar Negative Client",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (answer != MessageBoxResult.Yes)
            {
                // No se guarda el rechazo: el icono seguirá visible y volverá a aparecer al abrir el launcher.
                return;
            }

            _updateOperationRunning = true;
            UpdateAvailableButton.IsEnabled = false;
            LoginUpdateAvailableButton.IsEnabled = false;

            LauncherUpdateProgressWindow progressWindow = new()
            {
                Owner = this
            };

            try
            {
                progressWindow.Show();

                string installerPath = await updateService.DownloadInstallerAsync(
                    update,
                    progressWindow.ReportProgress);

                progressWindow.SetMessage(
                    "Descarga completada. Abriendo el instalador...");

                progressWindow.Close();

                Process.Start(new ProcessStartInfo
                {
                    FileName = installerPath,
                    UseShellExecute = true,
                    Verb = "runas"
                });

                Application.Current.Shutdown();
            }
            catch (Exception ex)
            {
                if (progressWindow.IsVisible)
                {
                    progressWindow.Close();
                }

                _updateOperationRunning = false;
                UpdateAvailableButton.IsEnabled = true;
                LoginUpdateAvailableButton.IsEnabled = true;

                MessageBox.Show(
                    this,
                    "No se pudo instalar la actualización. Negative Client seguirá con la versión actual.\n\n" +
                    ex.Message,
                    "Error al actualizar",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }


        // =====================================================
        // VENTANA
        // =====================================================

        private void TitleBar_MouseLeftButtonDown(
            object sender,
            MouseButtonEventArgs e)
        {
            // La pantalla de acceso permanece fija: sin doble clic para maximizar.
            if (LoginGate.Visibility == Visibility.Visible)
            {
                if (e.ClickCount == 2)
                {
                    e.Handled = true;
                    return;
                }

                if (e.LeftButton == MouseButtonState.Pressed)
                {
                    DragMove();
                }

                return;
            }

            if (e.ClickCount == 2)
            {
                ToggleMaximize();
                return;
            }

            if (e.LeftButton == MouseButtonState.Pressed)
            {
                DragMove();
            }
        }


        private void Minimize_Click(
            object sender,
            RoutedEventArgs e)
        {
            WindowState =
                WindowState.Minimized;
        }


        private void Maximize_Click(
            object sender,
            RoutedEventArgs e)
        {
            ToggleMaximize();
        }


        private void ToggleMaximize()
        {
            WindowState =
                WindowState ==
                WindowState.Maximized
                    ? WindowState.Normal
                    : WindowState.Maximized;
        }


        private void Close_Click(
            object sender,
            RoutedEventArgs e)
        {
            Close();
        }


        // =====================================================
        // HOME
        // =====================================================

        private void HomeButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            ShowHome();
        }


        private void RefreshDiscordPresence()
        {
            bool gameRunning = IsMinecraftRunning();
            string? instanceId = gameRunning
                ? _runningMinecraftInstanceId
                : _selectedInstance?.Id;

            string? instanceName = null;
            string? assetKey = null;

            if (!string.IsNullOrWhiteSpace(instanceId) &&
                string.Equals(instanceId, DeveloperInstanceId, StringComparison.OrdinalIgnoreCase))
            {
                instanceName = "Minecraft Vanilla (Desarrollador)";
            }
            else if (!string.IsNullOrWhiteSpace(instanceId) &&
                     _instances.TryGetValue(instanceId, out InstalledInstance? instance))
            {
                instanceName = instance.Name;
                assetKey = instance.Id;
            }

            _discordRichPresenceService.UpdatePresence(instanceName, assetKey, gameRunning);
        }


        private void ShowHome()
        {
            ExitGalleryMode();

            DeactivateDeveloperPageVisuals();

            _selectedInstance =
                null;

            RefreshDiscordPresence();
            UpdateDeveloperHolidayButtonVisibility();

            AccountQuickPopup.IsOpen =
                false;

            AccountQuickRoot.Visibility =
                Visibility.Collapsed;

            InstanceOptionsButton.Visibility =
                Visibility.Collapsed;

            InstancePlaytimeText.Visibility =
                Visibility.Collapsed;

            InstanceLastSessionText.Visibility =
                Visibility.Collapsed;

            MainCenterPanel.Visibility =
                Visibility.Collapsed;

            ClearInstanceBackground();

            ShowHomeBackground();

            MainTitleText.Text =
                "NEGATIVE STUDIOS";

            SelectedModpackText.Text =
                "Selecciona o instala una instancia";

            HideProgress();


            if (IsMinecraftRunning())
            {
                PlayButton.Content =
                    "CERRAR";

                PlayButton.IsEnabled =
                    true;

                string runningName =
                    GetRunningInstanceName();

                StatusText.Text =
                    string.IsNullOrWhiteSpace(runningName)
                        ? "Minecraft está abierto."
                        : $"Minecraft abierto: {runningName}";
            }
            else
            {
                InstalledInstance? lastPlayed =
                    GetLastPlayedInstance();


                if (lastPlayed != null)
                {
                    PlayButton.Content =
                        "JUGAR";

                    PlayButton.IsEnabled =
                        true;

                    StatusText.Text =
                        $"Última instancia jugada: {lastPlayed.Name}";
                }
                else
                {
                    PlayButton.Content =
                        "JUGAR";

                    PlayButton.IsEnabled =
                        false;

                    StatusText.Text =
                        "Negative Client listo";
                }
            }


            UpdateSidebarSelection();
        }


        private InstalledInstance? GetLastPlayedInstance()
        {
            if (string.IsNullOrWhiteSpace(
                    _lastPlayedInstanceId))
            {
                return null;
            }

            if (!_instances.TryGetValue(
                    _lastPlayedInstanceId,
                    out InstalledInstance? instance))
            {
                return null;
            }

            if (!instance.IsInstalled ||
                !instance.RuntimePrepared)
            {
                return null;
            }

            return instance;
        }


        private async Task OpenLastPlayedInstanceAsync()
        {
            InstalledInstance? instance =
                GetLastPlayedInstance();

            if (instance == null)
            {
                return;
            }

            await SelectInstanceAsync(
                instance);
        }


        // =====================================================
        // INSTANCIAS - BARRA IZQUIERDA
        // =====================================================

        private void RefreshInstanceButtons()
        {
            ModpackList.Children.Clear();

            _instanceButtons.Clear();

            foreach (InstalledInstance instance in
                _instances.Values
                    .OrderByDescending(
                        instance =>
                            instance.LastPlayedUtc ?? DateTime.MinValue)
                    .ThenByDescending(
                        instance =>
                            string.Equals(
                                instance.Id,
                                _lastPlayedInstanceId,
                                StringComparison.OrdinalIgnoreCase))
                    .ThenBy(
                        instance =>
                            instance.Name,
                        StringComparer.CurrentCultureIgnoreCase))
            {
                string letter =
                    string.IsNullOrWhiteSpace(
                        instance.Name)
                        ? "?"
                        : instance.Name[..1]
                            .ToUpperInvariant();

                Button button =
                    new()
                    {
                        Content =
                            letter,

                        Tag =
                            instance.Id,

                        ToolTip =
                            instance.Name,

                        Style =
                            (Style)FindResource(
                                "CircleButton"),

                        Margin =
                            new Thickness(
                                0,
                                0,
                                0,
                                10),

                        BorderBrush =
                            NormalBorderBrush
                    };

                button.Click +=
                    InstanceButton_Click;

                ModpackList.Children.Add(
                    button);

                _instanceButtons[
                    instance.Id] =
                    button;

                _ =
                    LoadInstanceIconAsync(
                        instance,
                        button);
            }


            AppendDeveloperInstanceButtonIfEnabled();


            UpdateSidebarSelection();
        }


        private async Task LoadInstanceIconAsync(
            InstalledInstance instance,
            Button button)
        {
            if (string.IsNullOrWhiteSpace(
                    instance.IconFileId))
            {
                return;
            }

            string? imagePath =
                await _imageCacheService
                    .GetIconPathAsync(
                        instance.Id,
                        instance.IconFileId);

            if (string.IsNullOrWhiteSpace(
                    imagePath) ||
                !File.Exists(imagePath))
            {
                return;
            }

            if (button.Tag is not string buttonId ||
                !string.Equals(
                    buttonId,
                    instance.Id,
                    StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            try
            {
                BitmapImage bitmap =
                    LoadBitmap(
                        imagePath);

                Image image =
                    new()
                    {
                        Source =
                            bitmap,

                        Width =
                            50,

                        Height =
                            50,

                        Stretch =
                            Stretch.UniformToFill,

                        IsHitTestVisible =
                            false,

                        Clip =
                            new EllipseGeometry(
                                new Point(
                                    25,
                                    25),
                                25,
                                25)
                    };

                button.Content =
                    image;
            }
            catch
            {
                // La letra queda como fallback.
            }
        }


        private async void InstanceButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (sender is not Button button ||
                button.Tag is not string instanceId)
            {
                return;
            }

            if (!_instances.TryGetValue(
                    instanceId,
                    out InstalledInstance? instance))
            {
                return;
            }

            await SelectInstanceAsync(
                instance);
        }


        // =====================================================
        // SELECCIONAR INSTANCIA
        // =====================================================

        private async Task SelectInstanceAsync(
            InstalledInstance instance)
        {
            ExitGalleryMode();

            DeactivateDeveloperPageVisuals();

            _selectedInstance =
                instance;

            RefreshDiscordPresence();
            UpdateDeveloperHolidayButtonVisibility();

            string selectionId =
                instance.Id;

            ClearHomeBackground();

            AccountQuickRoot.Visibility =
                Visibility.Visible;

            InstanceOptionsButton.Visibility =
                Visibility.Visible;

            InstancePlaytimeText.Visibility =
                Visibility.Visible;

            InstanceLastSessionText.Visibility =
                Visibility.Visible;

            RefreshInstanceLastSessionText(instance);
            RefreshInstancePlaytimeText(instance.Id);

            AccountQuickPopup.IsOpen =
                false;

            _ =
                RefreshQuickAccountUiAsync();

            ClearInstanceBackground();

            MainCenterPanel.Visibility =
                string.IsNullOrWhiteSpace(
                    instance.BackgroundFileId)
                    ? Visibility.Visible
                    : Visibility.Collapsed;

            _ =
                LoadInstanceBackgroundAsync(
                    instance);

            MainTitleText.Text =
                instance.Name.ToUpperInvariant();

            string loaderText =
                instance.Loader;

            if (!string.IsNullOrWhiteSpace(
                    instance.LoaderVersion))
            {
                loaderText +=
                    " " +
                    instance.LoaderVersion;
            }

            SelectedModpackText.Text =
                $"Minecraft {instance.MinecraftVersion}" +
                $"  •  {loaderText}";

            UpdateSidebarSelection();

            if (TryShowRunningOperation(
                    instance.Id))
            {
                return;
            }


            if (IsMinecraftRunning(
                    instance.Id))
            {
                HideProgress();

                PlayButton.Content =
                    "CERRAR";

                PlayButton.IsEnabled =
                    true;

                StatusText.Text =
                    "Minecraft está abierto.";

                return;
            }


            if (IsMinecraftRunning())
            {
                HideProgress();

                PlayButton.Content =
                    "JUEGO ABIERTO";

                PlayButton.IsEnabled =
                    false;

                StatusText.Text =
                    "Cierra la instancia que está abierta antes de iniciar otra.";

                return;
            }


            HideProgress();

            if (string.IsNullOrWhiteSpace(
                    instance.InstallCode))
            {
                ApplyLocalInstanceState(
                    instance);

                return;
            }

            try
            {
                StatusText.Text =
                    "Buscando actualizaciones...";

                PlayButton.IsEnabled =
                    false;

                ModpackManifest? remote =
                    await _modpackCatalogService
                        .FindByCodeAsync(
                            instance.InstallCode);

                _remoteManifests[
                    instance.Id] =
                    remote;

                if (!IsSelected(
                        selectionId))
                {
                    return;
                }

                if (remote != null)
                {
                    bool appearanceChanged =
                        !string.Equals(
                            instance.IconFileId,
                            remote.IconFileId,
                            StringComparison.Ordinal) ||
                        !string.Equals(
                            instance.BackgroundFileId,
                            remote.BackgroundFileId,
                            StringComparison.Ordinal);

                    if (appearanceChanged)
                    {
                        instance.IconFileId =
                            remote.IconFileId;

                        instance.BackgroundFileId =
                            remote.BackgroundFileId;

                        _instances[
                            instance.Id] =
                            instance;

                        await _instanceService
                            .SaveAsync(
                                instance);

                        RefreshInstanceButtons();

                        ClearInstanceBackground();

                        _ =
                            LoadInstanceBackgroundAsync(
                                instance);
                    }
                }

                if (TryShowRunningOperation(
                        selectionId))
                {
                    return;
                }

                // Si todavía faltan los archivos del modpack o
                // Minecraft/Forge/Java, el botón sigue siendo DESCARGAR.
                if (!instance.IsInstalled ||
                    !instance.RuntimePrepared)
                {
                    PlayButton.Content =
                        "DESCARGAR";

                    PlayButton.IsEnabled =
                        remote != null ||
                        instance.IsInstalled;

                    StatusText.Text =
                        !instance.IsInstalled
                            ? $"Disponible • v{remote?.Version ?? "?"} • sin descargar"
                            : "Faltan archivos de Minecraft/Forge. Pulsa DESCARGAR para completar.";

                    return;
                }

                if (remote == null)
                {
                    PlayButton.Content =
                        "JUGAR";

                    PlayButton.IsEnabled =
                        true;

                    StatusText.Text =
                        $"Instalado • v{instance.InstalledVersion}";

                    return;
                }

                if (!string.Equals(
                        remote.Version,
                        instance.InstalledVersion,
                        StringComparison.OrdinalIgnoreCase))
                {
                    PlayButton.Content =
                        "ACTUALIZAR";

                    PlayButton.IsEnabled =
                        true;

                    StatusText.Text =
                        $"Actualización disponible: " +
                        $"v{instance.InstalledVersion} → " +
                        $"v{remote.Version}";
                }
                else
                {
                    PlayButton.Content =
                        "JUGAR";

                    PlayButton.IsEnabled =
                        true;

                    StatusText.Text =
                        $"Actualizado • v{instance.InstalledVersion}";
                }
            }
            catch
            {
                if (!IsSelected(
                        selectionId))
                {
                    return;
                }

                if (TryShowRunningOperation(
                        selectionId))
                {
                    return;
                }

                ApplyLocalInstanceState(
                    instance);
            }
        }


        private void ApplyLocalInstanceState(
            InstalledInstance instance)
        {
            if (!instance.IsInstalled ||
                !instance.RuntimePrepared)
            {
                PlayButton.Content =
                    "DESCARGAR";

                PlayButton.IsEnabled =
                    instance.IsInstalled;

                StatusText.Text =
                    instance.IsInstalled
                        ? "Faltan archivos de Minecraft/Forge y no hay conexión para completarlos."
                        : "Sin conexión. No se puede descargar esta instancia.";

                return;
            }

            PlayButton.Content =
                "JUGAR";

            PlayButton.IsEnabled =
                true;

            StatusText.Text =
                $"Modo sin conexión • v{instance.InstalledVersion}";
        }


        private async Task LoadInstanceBackgroundAsync(
            InstalledInstance instance)
        {
            if (string.IsNullOrWhiteSpace(
                    instance.BackgroundFileId))
            {
                if (IsSelected(
                        instance.Id))
                {
                    MainCenterPanel.Visibility =
                        Visibility.Visible;
                }

                return;
            }


            string instanceId =
                instance.Id;


            string? imagePath =
                await _imageCacheService
                    .GetBackgroundPathAsync(
                        instance.Id,
                        instance.BackgroundFileId);


            if (!IsSelected(
                    instanceId))
            {
                return;
            }


            if (string.IsNullOrWhiteSpace(
                    imagePath) ||
                !File.Exists(
                    imagePath))
            {
                MainCenterPanel.Visibility =
                    Visibility.Visible;

                return;
            }


            try
            {
                InstanceBackgroundImage.Source =
                    LoadBitmap(
                        imagePath);


                InstanceBackgroundImage.Visibility =
                    Visibility.Visible;


                InstanceBackgroundOverlay.Visibility =
                    Visibility.Visible;


                // Si hay imagen de fondo, ocultamos nombre y versión.
                MainCenterPanel.Visibility =
                    Visibility.Collapsed;
            }
            catch
            {
                ClearInstanceBackground();


                MainCenterPanel.Visibility =
                    Visibility.Visible;
            }
        }


        private void LoadLauncherBrandingAssets()
        {
            string? logoPath =
                ResolveAssetPath(
                    "negativeclient_logo.png");


            if (!string.IsNullOrWhiteSpace(
                    logoPath) &&
                File.Exists(
                    logoPath))
            {
                try
                {
                    TopLeftLogoImage.Source =
                        LoadBitmap(
                            logoPath);

                    TopLeftLogoImage.Visibility =
                        Visibility.Visible;

                    TopLeftLogoFallbackText.Visibility =
                        Visibility.Collapsed;
                }
                catch
                {
                    TopLeftLogoImage.Visibility =
                        Visibility.Collapsed;

                    TopLeftLogoFallbackText.Visibility =
                        Visibility.Visible;
                }
            }


            string? iconPath =
                ResolveAssetPath(
                    "negativeclient.ico");


            if (!string.IsNullOrWhiteSpace(
                    iconPath) &&
                File.Exists(
                    iconPath))
            {
                try
                {
                    Icon =
                        BitmapFrame.Create(
                            new Uri(
                                Path.GetFullPath(
                                    iconPath),
                                UriKind.Absolute));
                }
                catch
                {
                }
            }
        }


        private static string? ResolveAssetPath(
            string fileName)
        {
            string outputPath =
                Path.Combine(
                    AppContext.BaseDirectory,
                    "Assets",
                    fileName);


            if (File.Exists(
                    outputPath))
            {
                return outputPath;
            }


            string projectPath =
                Path.GetFullPath(
                    Path.Combine(
                        AppContext.BaseDirectory,
                        "..",
                        "..",
                        "..",
                        "Assets",
                        fileName));


            return
                File.Exists(
                    projectPath)
                    ? projectPath
                    : null;
        }


        private void ShowHomeBackground()
        {
            string? imagePath =
                ResolveHomeBackgroundPath();


            if (string.IsNullOrWhiteSpace(
                    imagePath) ||
                !File.Exists(
                    imagePath))
            {
                ClearHomeBackground();

                return;
            }


            try
            {
                HomeBackgroundImage.Source =
                    LoadBitmap(
                        imagePath);

                HomeBackgroundImage.Visibility =
                    Visibility.Visible;

                HomeBackgroundOverlay.Visibility =
                    Visibility.Visible;
            }
            catch
            {
                ClearHomeBackground();
            }
        }


        private void ClearHomeBackground()
        {
            HomeBackgroundImage.Source =
                null;

            HomeBackgroundImage.Visibility =
                Visibility.Collapsed;

            HomeBackgroundOverlay.Visibility =
                Visibility.Collapsed;
        }


        private static string? ResolveHomeBackgroundPath()
        {
            return
                ResolveAssetPath(
                    "negativeclient_bg.png");
        }


        private void ClearInstanceBackground()
        {
            InstanceBackgroundImage.Source =
                null;

            InstanceBackgroundImage.Visibility =
                Visibility.Collapsed;

            InstanceBackgroundOverlay.Visibility =
                Visibility.Collapsed;
        }


        private static BitmapImage LoadBitmap(
            string filePath)
        {
            BitmapImage bitmap =
                new();

            bitmap.BeginInit();

            bitmap.CacheOption =
                BitmapCacheOption.OnLoad;

            bitmap.CreateOptions =
                BitmapCreateOptions.IgnoreImageCache;

            bitmap.UriSource =
                new Uri(
                    Path.GetFullPath(
                        filePath),
                    UriKind.Absolute);

            bitmap.EndInit();

            bitmap.Freeze();

            return bitmap;
        }


        // =====================================================
        // AÑADIR INSTANCIA DESDE CÓDIGO
        // =====================================================

        private async void AddModpackButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            AddModpackWindow window =
                new()
                {
                    Owner =
                        this
                };

            bool? result =
                window.ShowDialog();

            if (result != true)
            {
                return;
            }

            string code =
                window.InstallCode;

            try
            {
                AddModpackButton.IsEnabled =
                    false;

                if (_selectedInstance != null &&
                    !_operations.ContainsKey(
                        _selectedInstance.Id))
                {
                    PlayButton.IsEnabled =
                        false;
                }

                StatusText.Text =
                    $"Buscando instalación {code}...";

                ModpackManifest? manifest =
                    await _modpackCatalogService
                        .FindByCodeAsync(
                            code);

                if (manifest == null)
                {
                    StatusText.Text =
                        "Código no encontrado.";

                    MessageBox.Show(
                        $"No existe ninguna instalación " +
                        $"asociada al código {code}.",
                        "Código no encontrado",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);

                    return;
                }

                if (_instances.TryGetValue(
                        manifest.Id,
                        out InstalledInstance?
                            existingInstance))
                {
                    _remoteManifests[
                        manifest.Id] =
                        manifest;

                    existingInstance.IconFileId =
                        manifest.IconFileId;

                    existingInstance.BackgroundFileId =
                        manifest.BackgroundFileId;

                    await _instanceService
                        .SaveAsync(
                            existingInstance);

                    RefreshInstanceButtons();

                    await SelectInstanceAsync(
                        existingInstance);

                    return;
                }

                InstalledInstance instance =
                    new()
                    {
                        Id =
                            manifest.Id,

                        Name =
                            manifest.Name,

                        InstallCode =
                            code,

                        IsInstalled =
                            false,

                        RuntimePrepared =
                            false,

                        LaunchVersionName =
                            string.Empty,

                        InstalledVersion =
                            string.Empty,

                        MinecraftVersion =
                            manifest.MinecraftVersion,

                        Loader =
                            manifest.Loader,

                        LoaderVersion =
                            manifest.LoaderVersion,

                        IconFileId =
                            manifest.IconFileId,

                        BackgroundFileId =
                            manifest.BackgroundFileId
                    };

                await _instanceService
                    .SaveAsync(
                        instance);

                _instances[
                    instance.Id] =
                    instance;

                _remoteManifests[
                    instance.Id] =
                    manifest;

                RefreshInstanceButtons();

                await SelectInstanceAsync(
                    instance);

                if (IsSelected(
                        instance.Id))
                {
                    StatusText.Text =
                        $"{instance.Name} añadido. " +
                        "Pulsa DESCARGAR para instalarlo.";
                }
            }
            catch (HttpRequestException ex)
            {
                MessageBox.Show(
                    "No se pudo consultar el catálogo.\n\n" +
                    ex.Message,
                    "Error de conexión",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);

                StatusText.Text =
                    "Error de conexión.";
            }
            catch (JsonException ex)
            {
                MessageBox.Show(
                    "El manifest o catálogo contiene " +
                    "JSON inválido.\n\n" +
                    ex.Message,
                    "JSON inválido",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);

                StatusText.Text =
                    "JSON inválido.";
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    ex.Message,
                    "Error al añadir instalación",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);

                StatusText.Text =
                    "No se pudo añadir la instalación.";
            }
            finally
            {
                AddModpackButton.IsEnabled =
                    true;

                if (_selectedInstance != null)
                {
                    if (!TryShowRunningOperation(
                            _selectedInstance.Id))
                    {
                        await RefreshSelectedInstanceButtonAsync();
                    }
                }
                else
                {
                    ShowHome();
                }
            }
        }


        // =====================================================
        // BOTÓN PRINCIPAL
        // =====================================================

        private async void PlayButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (!_launcherUpdateCheckCompleted)
            {
                MessageBox.Show(
                    this,
                    "Espera a que termine la comprobación de actualizaciones antes de iniciar Minecraft.",
                    "Comprobando actualizaciones",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            if (_availableLauncherUpdate?.IsMandatory == true)
            {
                await PromptForLauncherUpdateAsync(_availableLauncherUpdate);
                return;
            }

            if (_developerPageActive)
            {
                await HandleDeveloperPlayButtonAsync();

                return;
            }


            // HOME:
            // si Minecraft está abierto, el botón lo cierra.
            // si no, abre la última instancia jugada.
            if (_selectedInstance == null)
            {
                if (IsMinecraftRunning())
                {
                    await CloseRunningMinecraftAsync();

                    ShowHome();

                    return;
                }


                await OpenLastPlayedInstanceAsync();

                return;
            }


            string instanceId =
                _selectedInstance.Id;


            // La instancia actualmente abierta puede cerrarse
            // desde el mismo botón que antes decía JUGAR.
            if (IsMinecraftRunning(
                    instanceId))
            {
                await CloseRunningMinecraftAsync();

                if (_instances.TryGetValue(
                        instanceId,
                        out InstalledInstance? refreshed))
                {
                    await SelectInstanceAsync(
                        refreshed);
                }

                return;
            }


            // Solo permitimos una instancia de Minecraft abierta
            // desde este launcher al mismo tiempo.
            if (IsMinecraftRunning())
            {
                MessageBox.Show(
                    "Ya hay una instancia de Minecraft abierta.\n\n" +
                    "Ciérrala antes de iniciar otra.",
                    "Minecraft ya está abierto",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);

                return;
            }


            if (TryShowRunningOperation(
                    instanceId))
            {
                return;
            }


            // El botón DESCARGAR también prepara Minecraft,
            // Forge y Java. Al terminar cambiará a JUGAR.
            if (!_selectedInstance.IsInstalled ||
                !_selectedInstance.RuntimePrepared)
            {
                await DownloadOrUpdateInstanceAsync(
                    _selectedInstance,
                    isUpdate: false);

                return;
            }


            ModpackManifest? remote =
                GetRemoteManifest(
                    instanceId);


            if (remote != null &&
                !string.Equals(
                    remote.Version,
                    _selectedInstance.InstalledVersion,
                    StringComparison.OrdinalIgnoreCase))
            {
                await DownloadOrUpdateInstanceAsync(
                    _selectedInstance,
                    isUpdate: true);

                return;
            }


            // =============================================
            // CUENTA MICROSOFT
            // =============================================

            var validSession =
                await _microsoftAccountService
                    .GetValidSessionAsync();


            if (validSession == null)
            {
                RefreshMicrosoftWarning();


                StatusText.Text =
                    "Debes elegir una cuenta Microsoft válida desde Configuración.";


                MessageBox.Show(
                    "No puedes iniciar Minecraft sin una cuenta Microsoft " +
                    "conectada.\n\nAbre Configuración con el botón ⚙, añade o " +
                    "selecciona una cuenta y vuelve a intentarlo.",
                    "Cuenta Microsoft requerida",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);


                return;
            }


            RefreshMicrosoftWarning();


            // =============================================
            // INICIAR MINECRAFT
            // =============================================

            try
            {
                PlayButton.IsEnabled =
                    false;

                PlayButton.Content =
                    "INICIANDO...";

                StatusText.Text =
                    $"Iniciando como {validSession.Username}...";


                LauncherPreferences preferences =
                    await _launcherPreferencesService
                        .LoadAsync();


                Progress<string> launchStatus =
                    new Progress<string>(
                        message => StatusText.Text = message);


                Process process =
                    await _minecraftGameService
                        .LaunchAsync(
                            _selectedInstance,
                            validSession,
                            preferences,
                            launchStatus);


                _runningMinecraftProcess =
                    process;

                _runningMinecraftInstanceId =
                    instanceId;

                // Registrar el inicio correcto para ordenar la barra lateral
                // por la instancia jugada más recientemente.
                _selectedInstance.LastPlayedUtc =
                    DateTime.UtcNow;

                RefreshInstanceLastSessionText(_selectedInstance);

                await _instanceService.SaveAsync(
                    _selectedInstance);

                _lastPlayedInstanceId =
                    _selectedInstance.Id;

                await _launcherStateService
                    .SetLastPlayedInstanceIdAsync(
                        _selectedInstance.Id);

                RefreshInstanceButtons();

                PlaytimeService playtimeService =
                    new PlaytimeService();

                playtimeService.StartMonitoring(
                    instanceId,
                    process);

                long minecraftStartUtcTicks =
                    process.StartTime.ToUniversalTime().Ticks;

                RefreshDiscordPresence();

                if (preferences.ShowGameConsole)
                {
                    if (_gameConsoleWindow != null)
                    {
                        _gameConsoleWindow.CloseForProcessExit();

                        _gameConsoleWindow =
                            null;
                    }


                    _gameConsoleWindow =
                        new GameConsoleWindow(
                            process,
                            _selectedInstance.Name);


                    _gameConsoleWindow.Show();
                }


                StatusText.Text =
                    $"Minecraft abierto como {validSession.Username}.";


                PlayButton.Content =
                    "CERRAR";

                PlayButton.IsEnabled =
                    true;


                process.EnableRaisingEvents =
                    true;


                process.Exited +=
                    (_, _) =>
                    {
                        try
                        {
                            playtimeService.CompleteSession(
                                instanceId,
                                process.Id,
                                minecraftStartUtcTicks,
                                process.ExitTime.ToUniversalTime());
                        }
                        catch
                        {
                            // El proceso auxiliar también registra el cierre.
                        }

                        Dispatcher.Invoke(
                            () =>
                            {
                                HandleMinecraftExited(
                                    process,
                                    instanceId);
                            });
                    };


                // Si el usuario activó esta preferencia, cerramos el launcher
                // únicamente después de que Minecraft haya iniciado correctamente.
                if (preferences.CloseLauncherOnGameStart)
                {
                    Close();

                    return;
                }
            }
            catch (Exception ex)
            {
                PlayButton.Content =
                    "JUGAR";

                PlayButton.IsEnabled =
                    true;


                StatusText.Text =
                    "No se pudo iniciar Minecraft.";


                MessageBox.Show(
                    ex.Message,
                    "Error al iniciar Minecraft",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }


        private bool IsMinecraftRunning(
            string? instanceId = null)
        {
            Process? process =
                _runningMinecraftProcess;


            if (process == null)
            {
                return false;
            }


            try
            {
                if (process.HasExited)
                {
                    _runningMinecraftProcess =
                        null;

                    _runningMinecraftInstanceId =
                        null;

                    return false;
                }
            }
            catch
            {
                _runningMinecraftProcess =
                    null;

                _runningMinecraftInstanceId =
                    null;

                return false;
            }


            if (string.IsNullOrWhiteSpace(
                    instanceId))
            {
                return true;
            }


            return
                string.Equals(
                    instanceId,
                    _runningMinecraftInstanceId,
                    StringComparison.OrdinalIgnoreCase);
        }


        private string GetRunningInstanceName()
        {
            if (string.IsNullOrWhiteSpace(
                    _runningMinecraftInstanceId))
            {
                return string.Empty;
            }


            if (string.Equals(
                    _runningMinecraftInstanceId,
                    DeveloperInstanceId,
                    StringComparison.OrdinalIgnoreCase))
            {
                return
                    "Minecraft Vanilla (Desarrollador)";
            }


            return
                _instances.TryGetValue(
                    _runningMinecraftInstanceId,
                    out InstalledInstance? instance)
                    ? instance.Name
                    : _runningMinecraftInstanceId;
        }


        private async Task CloseRunningMinecraftAsync()
        {
            Process? process =
                _runningMinecraftProcess;


            if (process == null)
            {
                return;
            }


            try
            {
                PlayButton.Content =
                    "CERRANDO...";

                PlayButton.IsEnabled =
                    false;

                StatusText.Text =
                    "Cerrando Minecraft...";


                if (!process.HasExited)
                {
                    bool closeRequested =
                        process.CloseMainWindow();


                    if (closeRequested)
                    {
                        await Task.Run(
                            () =>
                                process.WaitForExit(
                                    7000));
                    }


                    if (!process.HasExited)
                    {
                        MessageBoxResult forceClose =
                            MessageBox.Show(
                                "Minecraft no respondió al cierre normal.\n\n" +
                                "¿Quieres forzar el cierre? Esto podría hacer " +
                                "que se pierda progreso que todavía no se haya guardado.",
                                "Forzar cierre de Minecraft",
                                MessageBoxButton.YesNo,
                                MessageBoxImage.Warning);


                        if (forceClose ==
                            MessageBoxResult.Yes)
                        {
                            process.Kill(
                                entireProcessTree: true);


                            await Task.Run(
                                () =>
                                    process.WaitForExit(
                                        5000));
                        }
                        else
                        {
                            StatusText.Text =
                                "Minecraft sigue abierto.";

                            PlayButton.Content =
                                "CERRAR";

                            PlayButton.IsEnabled =
                                true;

                            return;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    ex.Message,
                    "No se pudo cerrar Minecraft",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            finally
            {
                if (process.HasExited)
                {
                    HandleMinecraftExited(
                        process,
                        _runningMinecraftInstanceId ??
                        string.Empty);
                }
            }
        }


        private void HandleMinecraftExited(
            Process process,
            string instanceId)
        {
            if (_gameConsoleWindow != null)
            {
                _gameConsoleWindow.CloseForProcessExit();

                _gameConsoleWindow =
                    null;
            }


            try
            {
                if (_runningMinecraftProcess != null &&
                    _runningMinecraftProcess.Id ==
                    process.Id)
                {
                    _runningMinecraftProcess =
                        null;

                    _runningMinecraftInstanceId =
                        null;
                }
            }
            catch
            {
                _runningMinecraftProcess =
                    null;

                _runningMinecraftInstanceId =
                    null;
            }


            RefreshDiscordPresence();

            if (_developerPageActive)
            {
                _ =
                    ShowDeveloperVanillaPageAsync(
                        reloadVersions: false);

                return;
            }


            if (_selectedInstance == null)
            {
                ShowHome();

                return;
            }


            string selectedId =
                _selectedInstance.Id;


            if (_instances.TryGetValue(
                    selectedId,
                    out InstalledInstance? current))
            {
                _ =
                    SelectInstanceAsync(
                        current);
            }
            else
            {
                ShowHome();
            }
        }


        // =====================================================
        // DESCARGA / ACTUALIZACIÓN / PREPARACIÓN DE MINECRAFT
        // =====================================================

        private async Task DownloadOrUpdateInstanceAsync(
            InstalledInstance instance,
            bool isUpdate)
        {
            string instanceId =
                instance.Id;


            if (_operations.TryGetValue(
                    instanceId,
                    out InstanceOperationState?
                        existingOperation) &&
                existingOperation.IsRunning)
            {
                ShowOperationState(
                    instanceId,
                    existingOperation);

                return;
            }


            InstanceOperationState operation =
                new()
                {
                    IsRunning =
                        true,

                    IsUpdate =
                        isUpdate,

                    Progress =
                        0,

                    Message =
                        isUpdate
                            ? "Preparando actualización..."
                            : "Preparando descarga...",

                    ButtonText =
                        isUpdate
                            ? "ACTUALIZANDO..."
                            : "DESCARGANDO..."
                };


            _operations[
                instanceId] =
                operation;


            ShowOperationState(
                instanceId,
                operation);


            bool success =
                false;


            InstalledInstance workingInstance =
                instance;


            try
            {
                ModpackManifest? manifest =
                    GetRemoteManifest(
                        instanceId);


                if (manifest == null)
                {
                    manifest =
                        await _modpackCatalogService
                            .FindByCodeAsync(
                                instance.InstallCode);


                    _remoteManifests[
                        instanceId] =
                        manifest;
                }


                operation.Manifest =
                    manifest;


                // =========================================
                // 1. DESCARGAR / ACTUALIZAR MODPACK
                // =========================================

                bool needsModpackFiles =
                    !instance.IsInstalled ||
                    isUpdate;


                if (needsModpackFiles)
                {
                    if (manifest == null)
                    {
                        throw new InvalidOperationException(
                            "No se encontró el manifest remoto de esta instalación.");
                    }


                    if (string.IsNullOrWhiteSpace(
                            manifest.ArchiveFileId))
                    {
                        throw new InvalidOperationException(
                            "El manifest no tiene archiveFileId.");
                    }


                    operation.Message =
                        isUpdate
                            ? "Actualizando modpack... 0%"
                            : "Descargando modpack... 0%";


                    if (IsSelected(
                            instanceId))
                    {
                        ShowOperationState(
                            instanceId,
                            operation);
                    }


                    Progress<double> modpackProgress =
                        new(
                            percentage =>
                            {
                                if (!IsValidProgressValue(
                                        percentage))
                                {
                                    return;
                                }


                                double safePercentage =
                                    Math.Clamp(
                                        percentage,
                                        0,
                                        100);


                                double mapped =
                                    safePercentage *
                                    0.60;


                                operation.Progress =
                                    mapped;


                                operation.Message =
                                    isUpdate
                                        ? $"Actualizando modpack... {safePercentage:0}%"
                                        : $"Descargando modpack... {safePercentage:0}%";


                                if (IsSelected(
                                        instanceId))
                                {
                                    ShowOperationState(
                                        instanceId,
                                        operation);
                                }
                            });


                    workingInstance =
                        await _modpackInstallerService
                            .InstallOrUpdateAsync(
                                manifest,
                                instance.InstallCode,
                                instance,
                                modpackProgress,
                                operation.Controller);


                    _instances[
                        instanceId] =
                        workingInstance;
                }


                // =========================================
                // 2. MINECRAFT + JAVA + LOADER
                // =========================================

                LauncherPreferences preferences =
                    await _launcherPreferencesService
                        .LoadAsync();


                double runtimeStart =
                    needsModpackFiles
                        ? 60
                        : 0;


                string runtimeStage =
                    "Preparando Minecraft...";


                double runtimePercentage =
                    0;


                Progress<double> runtimeProgress =
                    new(
                        percentage =>
                        {
                            if (!IsValidProgressValue(
                                    percentage))
                            {
                                return;
                            }


                            double safePercentage =
                                Math.Clamp(
                                    percentage,
                                    0,
                                    100);


                            runtimePercentage =
                                safePercentage;


                            double mapped =
                                runtimeStart +
                                ((100 - runtimeStart) *
                                 safePercentage /
                                 100.0);


                            if (!IsValidProgressValue(
                                    mapped))
                            {
                                return;
                            }


                            operation.Progress =
                                Math.Clamp(
                                    mapped,
                                    0,
                                    100);


                            operation.Message =
                                $"{runtimeStage} {safePercentage:0}%";


                            if (IsSelected(
                                    instanceId))
                            {
                                ShowOperationState(
                                    instanceId,
                                    operation);
                            }
                        });


                Progress<string> runtimeStatus =
                    new(
                        message =>
                        {
                            if (!string.IsNullOrWhiteSpace(
                                    message))
                            {
                                runtimeStage =
                                    message;
                            }


                            operation.Message =
                                $"{runtimeStage} {runtimePercentage:0}%";


                            if (IsSelected(
                                    instanceId))
                            {
                                ShowOperationState(
                                    instanceId,
                                    operation);
                            }
                        });


                string launchVersionName =
                    await RunPausableRuntimePhaseAsync(
                        operation.Controller,
                        cancellationToken =>
                            _minecraftGameService
                                .PrepareAsync(
                                    workingInstance,
                                    preferences,
                                    runtimeProgress,
                                    runtimeStatus,
                                    cancellationToken));


                workingInstance.RuntimePrepared =
                    true;


                workingInstance.LaunchVersionName =
                    launchVersionName;


                await _instanceService
                    .SaveAsync(
                        workingInstance);


                _instances[
                    instanceId] =
                    workingInstance;


                operation.Progress =
                    100;


                success =
                    true;
            }
            catch (OperationCanceledException)
            {
                if (operation.Controller.IsStopped)
                {
                    if (operation.Manifest !=
                        null)
                    {
                        _modpackInstallerService
                            .ClearPendingDownload(
                                operation.Manifest);
                    }


                    StatusText.Text =
                        "Descarga detenida.";
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    ex.Message,
                    isUpdate
                        ? "Error de actualización"
                        : "Error de descarga",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            finally
            {
                operation.IsRunning =
                    false;


                _operations.Remove(
                    instanceId);


                operation.Controller.Dispose();
            }


            RefreshInstanceButtons();


            if (IsSelected(
                    instanceId))
            {
                InstalledInstance current =
                    _instances.TryGetValue(
                        instanceId,
                        out InstalledInstance?
                            updated)
                        ? updated
                        : workingInstance;


                await SelectInstanceAsync(
                    current);


                if (success &&
                    IsSelected(
                        instanceId))
                {
                    StatusText.Text =
                        isUpdate
                            ? $"{current.Name} actualizado y listo para jugar."
                            : $"{current.Name} descargado y listo para jugar.";
                }
            }
        }


        // =====================================================
        // ESTADO VISUAL DE DESCARGA
        // =====================================================

        private bool TryShowRunningOperation(
            string instanceId)
        {
            if (!_operations.TryGetValue(
                    instanceId,
                    out InstanceOperationState?
                        operation) ||
                !operation.IsRunning)
            {
                return false;
            }

            ShowOperationState(
                instanceId,
                operation);

            return true;
        }


        private void ShowOperationState(
            string instanceId,
            InstanceOperationState operation)
        {
            bool canShow =
                IsSelected(
                    instanceId) ||
                (_developerPageActive &&
                 string.Equals(
                     instanceId,
                     DeveloperInstanceId,
                     StringComparison.OrdinalIgnoreCase));


            if (!canShow)
            {
                return;
            }


            _operationUiInstanceId =
                instanceId;


            DownloadProgressPanel.Visibility =
                Visibility.Visible;


            PlayButton.Visibility =
                Visibility.Collapsed;


            OperationActionPanel.Visibility =
                Visibility.Visible;


            /*
             * Protección final de UI:
             * aunque cualquier librería externa mande NaN o Infinity,
             * jamás se lo pasamos al ProgressBar de WPF.
             */
            double safeProgress =
                operation.Progress;


            if (!IsValidProgressValue(
                    safeProgress))
            {
                safeProgress =
                    _lastDownloadProgressVisualValue;


                if (!IsValidProgressValue(
                        safeProgress))
                {
                    safeProgress =
                        0;
                }
            }


            safeProgress =
                Math.Clamp(
                    safeProgress,
                    0,
                    100);


            operation.Progress =
                safeProgress;


            SetDownloadProgressVisual(
                safeProgress);


            DownloadProgressText.Text =
                operation.Message;

            StatusText.Text =
                operation.Message;

            OperationPauseResumeButton.Content =
                operation.Controller.IsPaused
                    ? "REANUDAR"
                    : "PAUSAR";


            OperationPauseResumeButton.IsEnabled =
                !operation.Controller.IsStopped;


            OperationStopButton.IsEnabled =
                !operation.Controller.IsStopped;
        }


        private void OperationPauseResumeButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(
                    _operationUiInstanceId) ||
                !_operations.TryGetValue(
                    _operationUiInstanceId,
                    out InstanceOperationState? operation) ||
                !operation.IsRunning)
            {
                return;
            }


            if (operation.Controller.IsPaused)
            {
                operation.Controller.Resume();


                operation.Message =
                    "Reanudando...";
            }
            else
            {
                operation.Controller.Pause();


                operation.Message =
                    "Pausado. Pulsa REANUDAR para continuar.";
            }


            ShowOperationState(
                _operationUiInstanceId,
                operation);
        }


        private void OperationStopButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(
                    _operationUiInstanceId) ||
                !_operations.TryGetValue(
                    _operationUiInstanceId,
                    out InstanceOperationState? operation) ||
                !operation.IsRunning)
            {
                return;
            }


            operation.Message =
                "Deteniendo descarga...";


            operation.Controller.Stop();


            OperationStopButton.IsEnabled =
                false;


            OperationPauseResumeButton.IsEnabled =
                false;


            ShowOperationState(
                _operationUiInstanceId,
                operation);
        }


        private static async Task<T> RunPausableRuntimePhaseAsync<T>(
            DownloadOperationController controller,
            Func<CancellationToken, Task<T>> phase)
        {
            while (true)
            {
                await controller
                    .WaitWhilePausedAsync();


                controller.ThrowIfStopped();


                CancellationToken cancellationToken =
                    controller.BeginPhase();


                try
                {
                    return
                        await phase(
                            cancellationToken);
                }
                catch (OperationCanceledException)
                    when (controller.IsPaused &&
                          !controller.IsStopped)
                {
                    // CmlLib ya conserva los archivos completos existentes.
                    // Al reanudar repetimos la fase y solo se descargan los
                    // faltantes / incompletos.
                }
                finally
                {
                    controller.EndPhase();
                }
            }
        }


        private void SetDownloadProgressVisual(
            double value)
        {
            double safe =
                IsValidProgressValue(
                    value)
                    ? Math.Clamp(
                        value,
                        0,
                        100)
                    : 0;


            _lastDownloadProgressVisualValue =
                safe;


            if (DownloadProgressScaleTransform !=
                null)
            {
                DownloadProgressScaleTransform.ScaleX =
                    safe /
                    100.0;
            }
        }


        private static bool IsValidProgressValue(
            double value)
        {
            return
                !double.IsNaN(value) &&
                !double.IsInfinity(value);
        }


        private void HideProgress()
        {
            DownloadProgressPanel.Visibility =
                Visibility.Collapsed;

            SetDownloadProgressVisual(
                0);

            DownloadProgressText.Text =
                string.Empty;


            OperationActionPanel.Visibility =
                Visibility.Collapsed;


            _operationUiInstanceId =
                null;


            if (GalleryViewRoot.Visibility !=
                Visibility.Visible)
            {
                PlayButton.Visibility =
                    Visibility.Visible;
            }
        }


        // =====================================================
        // ACTUALIZAR ESTADO SELECCIONADO
        // =====================================================

        private async Task RefreshSelectedInstanceButtonAsync()
        {
            if (_selectedInstance == null)
            {
                ShowHome();
                return;
            }

            if (!_instances.TryGetValue(
                    _selectedInstance.Id,
                    out InstalledInstance?
                        current))
            {
                ShowHome();
                return;
            }

            await SelectInstanceAsync(
                current);
        }


        private ModpackManifest? GetRemoteManifest(
            string instanceId)
        {
            return _remoteManifests.TryGetValue(
                    instanceId,
                    out ModpackManifest?
                        manifest)
                ? manifest
                : null;
        }


        private bool IsSelected(
            string instanceId)
        {
            return
                _selectedInstance != null &&
                string.Equals(
                    _selectedInstance.Id,
                    instanceId,
                    StringComparison.OrdinalIgnoreCase);
        }


        private void RefreshInstanceLastSessionText(InstalledInstance? instance)
        {
            if (instance?.LastPlayedUtc is not DateTime lastPlayedUtc)
            {
                InstanceLastSessionText.Text = "Última sesión: Nunca";
                return;
            }

            string lastSessionDate =
                lastPlayedUtc
                    .ToLocalTime()
                    .ToString(
                        "d MMM",
                        System.Globalization.CultureInfo.GetCultureInfo("es-MX"))
                    .TrimEnd('.')
                    .ToLowerInvariant();

            InstanceLastSessionText.Text =
                "Última sesión: " + lastSessionDate;
        }


        private void RefreshInstancePlaytimeText(string instanceId)
        {
            if (string.IsNullOrWhiteSpace(instanceId))
            {
                InstancePlaytimeText.Text = "Tiempo jugado: 0 d  00 h  00 min";
                return;
            }

            long totalSeconds =
                new PlaytimeService().GetTotalSeconds(instanceId);

            InstancePlaytimeText.Text =
                "Tiempo jugado: " +
                PlaytimeService.Format(totalSeconds);
        }


        // =====================================================
        // OPCIONES DE LA INSTALACIÓN
        // =====================================================

        private async void InstanceOptionsButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (_selectedInstance == null)
            {
                return;
            }


            InstanceOptionsWindow window =
                new InstanceOptionsWindow(
                    _selectedInstance.Name,
                    _selectedInstance.Id,
                    _developerModeEnabled)
                {
                    Owner =
                        this
                };


            bool? result =
                window.ShowDialog();

            RefreshInstancePlaytimeText(_selectedInstance.Id);


            if (result != true)
            {
                return;
            }


            switch (window.RequestedAction)
            {
                case InstanceOptionsAction.CheckUpdates:
                    await CheckSelectedInstanceUpdatesAsync(
                        showResultMessage: true);
                    break;


                case InstanceOptionsAction.VerifyIntegrity:
                    await VerifySelectedInstanceIntegrityAsync();
                    break;


                case InstanceOptionsAction.Reinstall:
                    await ReinstallSelectedInstanceAsync();
                    break;


                case InstanceOptionsAction.Delete:
                    await DeleteSelectedInstanceAsync();
                    break;


                case InstanceOptionsAction.Uninstall:
                    await UninstallSelectedInstanceAsync();
                    break;
            }
        }


        private async Task CheckSelectedInstanceUpdatesAsync(
            bool showResultMessage)
        {
            if (_selectedInstance == null)
            {
                return;
            }


            InstalledInstance instance =
                _selectedInstance;


            if (string.IsNullOrWhiteSpace(
                    instance.InstallCode))
            {
                if (showResultMessage)
                {
                    MessageBox.Show(
                        "Esta instalación no tiene un código remoto asociado.",
                        "Actualizaciones",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }

                return;
            }


            try
            {
                StatusText.Text =
                    "Buscando actualizaciones...";


                ModpackManifest? remote =
                    await _modpackCatalogService
                        .FindByCodeAsync(
                            instance.InstallCode);


                _remoteManifests[
                    instance.Id] =
                    remote;


                if (remote == null)
                {
                    throw new InvalidOperationException(
                        "No se encontró el manifest remoto de esta instalación.");
                }


                bool updateAvailable =
                    !string.Equals(
                        remote.Version,
                        instance.InstalledVersion,
                        StringComparison.OrdinalIgnoreCase);


                if (IsSelected(
                        instance.Id))
                {
                    if (updateAvailable)
                    {
                        PlayButton.Content =
                            "ACTUALIZAR";


                        PlayButton.IsEnabled =
                            true;


                        StatusText.Text =
                            $"Actualización disponible: " +
                            $"v{instance.InstalledVersion} → " +
                            $"v{remote.Version}";
                    }
                    else
                    {
                        StatusText.Text =
                            $"La instalación está actualizada • " +
                            $"v{instance.InstalledVersion}";
                    }
                }


                if (showResultMessage)
                {
                    MessageBox.Show(
                        updateAvailable
                            ? $"Hay una actualización disponible:\n\n" +
                              $"v{instance.InstalledVersion} → v{remote.Version}"
                            : $"No hay actualizaciones disponibles.\n\n" +
                              $"Versión actual: {instance.InstalledVersion}",
                        "Actualizaciones",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                StatusText.Text =
                    "No se pudo comprobar actualizaciones.";


                MessageBox.Show(
                    ex.Message,
                    "Actualizaciones",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }


        private async Task VerifySelectedInstanceIntegrityAsync()
        {
            if (_selectedInstance == null)
            {
                return;
            }


            InstalledInstance instance =
                _selectedInstance;


            if (IsMinecraftRunning(
                    instance.Id))
            {
                MessageBox.Show(
                    "Cierra Minecraft antes de verificar esta instalación.",
                    "Verificar integridad",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);

                return;
            }


            if (_operations.TryGetValue(
                    instance.Id,
                    out InstanceOperationState?
                        existingOperation) &&
                existingOperation.IsRunning)
            {
                ShowOperationState(
                    instance.Id,
                    existingOperation);

                return;
            }


            MessageBoxResult answer =
                MessageBox.Show(
                    "Negative Client volverá a instalar los archivos " +
                    "administrados por el modpack y comprobará Minecraft, " +
                    "Forge y Java.\n\nLos archivos extra que hayas añadido " +
                    "no se eliminarán.\n\n¿Continuar?",
                    "Verificar integridad",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Information);


            if (answer !=
                MessageBoxResult.Yes)
            {
                return;
            }


            InstanceOperationState operation =
                new()
                {
                    IsRunning =
                        true,

                    IsUpdate =
                        true,

                    Progress =
                        0,

                    Message =
                        "Preparando verificación...",

                    StageMessage =
                        "Preparando verificación...",

                    ButtonText =
                        "VERIFICANDO..."
                };


            _operations[
                instance.Id] =
                operation;


            ShowOperationState(
                instance.Id,
                operation);


            try
            {
                ModpackManifest? manifest =
                    await _modpackCatalogService
                        .FindByCodeAsync(
                            instance.InstallCode);


                if (manifest == null)
                {
                    throw new InvalidOperationException(
                        "No se encontró el manifest remoto.");
                }


                _remoteManifests[
                    instance.Id] =
                    manifest;


                operation.Manifest =
                    manifest;


                Progress<double> archiveProgress =
                    new(
                        percentage =>
                        {
                            if (!IsValidProgressValue(
                                    percentage))
                            {
                                return;
                            }


                            double safe =
                                Math.Clamp(
                                    percentage,
                                    0,
                                    100);


                            operation.Progress =
                                safe *
                                0.55;


                            operation.Message =
                                $"Reinstalando archivos del modpack... {safe:0}%";


                            if (IsSelected(
                                    instance.Id))
                            {
                                ShowOperationState(
                                    instance.Id,
                                    operation);
                            }
                        });


                InstalledInstance verified =
                    await _modpackInstallerService
                        .VerifyIntegrityAsync(
                            manifest,
                            instance.InstallCode,
                            instance,
                            archiveProgress,
                            operation.Controller);


                LauncherPreferences preferences =
                    await _launcherPreferencesService
                        .LoadAsync();


                string runtimeStage =
                    "Verificando Minecraft...";


                double runtimePercentage =
                    0;


                Progress<double> runtimeProgress =
                    new(
                        percentage =>
                        {
                            if (!IsValidProgressValue(
                                    percentage))
                            {
                                return;
                            }


                            runtimePercentage =
                                Math.Clamp(
                                    percentage,
                                    0,
                                    100);


                            operation.Progress =
                                55 +
                                (runtimePercentage *
                                 0.45);


                            operation.Message =
                                $"{runtimeStage} {runtimePercentage:0}%";


                            if (IsSelected(
                                    instance.Id))
                            {
                                ShowOperationState(
                                    instance.Id,
                                    operation);
                            }
                        });


                Progress<string> runtimeStatus =
                    new(
                        message =>
                        {
                            if (!string.IsNullOrWhiteSpace(
                                    message))
                            {
                                runtimeStage =
                                    message;
                            }


                            operation.Message =
                                $"{runtimeStage} {runtimePercentage:0}%";


                            if (IsSelected(
                                    instance.Id))
                            {
                                ShowOperationState(
                                    instance.Id,
                                    operation);
                            }
                        });


                string launchVersionName =
                    await RunPausableRuntimePhaseAsync(
                        operation.Controller,
                        cancellationToken =>
                            _minecraftGameService
                                .PrepareAsync(
                                    verified,
                                    preferences,
                                    runtimeProgress,
                                    runtimeStatus,
                                    cancellationToken));


                verified.RuntimePrepared =
                    true;


                verified.LaunchVersionName =
                    launchVersionName;


                await _instanceService
                    .SaveAsync(
                        verified);


                _instances[
                    verified.Id] =
                    verified;


                operation.Progress =
                    100;


                StatusText.Text =
                    "Integridad verificada correctamente.";


                MessageBox.Show(
                    "La instalación fue verificada y reparada.\n\n" +
                    "Los archivos extra se conservaron.",
                    "Verificación completada",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (OperationCanceledException)
            {
                if (operation.Controller.IsStopped)
                {
                    if (operation.Manifest !=
                        null)
                    {
                        _modpackInstallerService
                            .ClearPendingDownload(
                                operation.Manifest);
                    }


                    StatusText.Text =
                        "Verificación detenida.";
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    ex.Message,
                    "Error de verificación",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            finally
            {
                operation.IsRunning =
                    false;


                _operations.Remove(
                    instance.Id);


                operation.Controller.Dispose();


                RefreshInstanceButtons();


                if (_instances.TryGetValue(
                        instance.Id,
                        out InstalledInstance?
                            current) &&
                    IsSelected(
                        instance.Id))
                {
                    await SelectInstanceAsync(
                        current);
                }
            }
        }


        private async Task DeleteSelectedInstanceAsync()
        {
            if (_selectedInstance == null)
            {
                return;
            }


            InstalledInstance instance =
                _selectedInstance;


            if (IsMinecraftRunning(
                    instance.Id))
            {
                MessageBox.Show(
                    "Cierra Minecraft antes de eliminar esta instalación.",
                    "Eliminar instalación",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);

                return;
            }


            if (_operations.TryGetValue(
                    instance.Id,
                    out InstanceOperationState?
                        operation) &&
                operation.IsRunning)
            {
                MessageBox.Show(
                    "Espera a que termine la operación actual antes de eliminar la instalación.",
                    "Eliminar instalación",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);

                return;
            }


            MessageBoxResult answer =
                MessageBox.Show(
                    $"¿Eliminar completamente {instance.Name} de este equipo?\n\n" +
                    "Esta acción elimina la carpeta de la instancia, incluidas sus capturas, " +
                    "mundos y demás archivos locales. Las capturas no se conservarán en otra carpeta.",
                    "Eliminar instalación",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);


            if (answer !=
                MessageBoxResult.Yes)
            {
                return;
            }


            try
            {
                string instanceDirectory =
                    _instanceService
                        .GetInstanceDirectory(
                            instance.Id);


                ScreenshotArchiveService archiveService =
                    new ScreenshotArchiveService();

                archiveService.DeleteArchivesForInstance(
                    instance.Id);

                if (Directory.Exists(
                        instanceDirectory))
                {
                    await Task.Run(
                        () =>
                            Directory.Delete(
                                instanceDirectory,
                                recursive: true));
                }


                string cacheDirectory =
                    Path.Combine(
                        ImageCacheService.CacheRoot,
                        instance.Id);


                if (Directory.Exists(
                        cacheDirectory))
                {
                    try
                    {
                        Directory.Delete(
                            cacheDirectory,
                            recursive: true);
                    }
                    catch
                    {
                    }
                }


                _instances.Remove(
                    instance.Id);


                _remoteManifests.Remove(
                    instance.Id);


                _operations.Remove(
                    instance.Id);


                if (string.Equals(
                        _lastPlayedInstanceId,
                        instance.Id,
                        StringComparison.OrdinalIgnoreCase))
                {
                    _lastPlayedInstanceId =
                        null;


                    await _launcherStateService
                        .ClearLastPlayedInstanceAsync();
                }


                _selectedInstance =
                    null;


                RefreshInstanceButtons();


                ShowHome();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    ex.Message,
                    "No se pudo eliminar la instalación",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }


        private async Task RemoveInstanceLocalFilesAsync(
            string instanceId)
        {
            // Elimina solo los archivos que el instalador tiene registrados
            // como parte del modpack. No toca Minecraft compartido, Java,
            // versiones, bibliotecas, assets ni archivos personales.
            await _modpackInstallerService
                .UninstallModpackFilesAsync(
                    instanceId);

            // Limpia únicamente carpetas temporales de extracción de este pack.
            string temporaryRoot =
                InstanceService.TempRoot;

            if (Directory.Exists(temporaryRoot))
            {
                foreach (string temporaryDirectory in
                    Directory.GetDirectories(
                        temporaryRoot,
                        instanceId + "-*"))
                {
                    if (Directory.Exists(temporaryDirectory))
                    {
                        await Task.Run(
                            () => Directory.Delete(
                                temporaryDirectory,
                                recursive: true));
                    }
                }
            }
        }


        private async Task MarkInstanceUninstalledAsync(
            InstalledInstance instance)
        {
            instance.IsInstalled = false;

            _instances[instance.Id] = instance;

            // Conserva la ficha y el estado de Minecraft ya preparado.
            await _instanceService.SaveAsync(instance);
        }


        private async Task UninstallSelectedInstanceAsync()
        {
            if (_selectedInstance == null)
            {
                return;
            }

            InstalledInstance instance =
                _selectedInstance;

            if (IsMinecraftRunning(instance.Id))
            {
                MessageBox.Show(
                    "Cierra Minecraft antes de desinstalar esta instalación.",
                    "Desinstalar instalación",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);

                return;
            }

            if (_operations.TryGetValue(
                    instance.Id,
                    out InstanceOperationState? operation) &&
                operation.IsRunning)
            {
                MessageBox.Show(
                    "Espera a que termine la operación actual antes de desinstalar la instalación.",
                    "Desinstalar instalación",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);

                return;
            }

            try
            {
                await RemoveInstanceLocalFilesAsync(instance.Id);
                await MarkInstanceUninstalledAsync(instance);

                _remoteManifests.Remove(instance.Id);

                StatusText.Text =
                    "Instalación desinstalada. La instancia permanece en la lista.";

                RefreshInstanceButtons();

                await SelectInstanceAsync(instance);

                MessageBox.Show(
                    "La instalación se desinstaló correctamente. La instancia seguirá apareciendo en la lista y podrás descargarla de nuevo.",
                    "Desinstalación completada",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                string instanceDirectory =
                    _instanceService.GetInstanceDirectory(instance.Id);

                // Si la carpeta aún existe, no afirmamos que se desinstaló.
                // Si ya fue eliminada, reconstruimos la ficha para conservarla.
                if (!Directory.Exists(instanceDirectory))
                {
                    try
                    {
                        await MarkInstanceUninstalledAsync(instance);
                    }
                    catch
                    {
                    }
                }

                RefreshInstanceButtons();

                try
                {
                    await SelectInstanceAsync(instance);
                }
                catch
                {
                }

                MessageBox.Show(
                    "No se pudo completar la desinstalación.\n\n" + ex.Message,
                    "Error al desinstalar",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }


        private async Task ReinstallSelectedInstanceAsync()
        {
            if (_selectedInstance == null)
            {
                return;
            }

            InstalledInstance instance =
                _selectedInstance;

            if (IsMinecraftRunning(instance.Id))
            {
                MessageBox.Show(
                    "Cierra Minecraft antes de reinstalar los archivos del modpack.",
                    "Reinstalar instalación",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);

                return;
            }

            if (_operations.TryGetValue(
                    instance.Id,
                    out InstanceOperationState? existingOperation) &&
                existingOperation.IsRunning)
            {
                ShowOperationState(
                    instance.Id,
                    existingOperation);

                return;
            }

            if (string.IsNullOrWhiteSpace(instance.InstallCode))
            {
                MessageBox.Show(
                    "Esta instancia no tiene un código de instalación asociado, por lo que no se puede recuperar el modpack para reinstalarlo.",
                    "Reinstalar instalación",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }

            InstanceOperationState operation =
                new()
                {
                    IsRunning = true,
                    IsUpdate = true,
                    Progress = 0,
                    Message = "Preparando reinstalación del modpack...",
                    StageMessage = "Preparando reinstalación del modpack...",
                    ButtonText = "REINSTALANDO..."
                };

            _operations[instance.Id] = operation;

            ShowOperationState(
                instance.Id,
                operation);

            bool modpackFilesRemoved = false;

            try
            {
                ModpackManifest? manifest =
                    await _modpackCatalogService.FindByCodeAsync(
                        instance.InstallCode);

                if (manifest == null)
                {
                    throw new InvalidOperationException(
                        "No se encontró el modpack asociado al código de instalación.");
                }

                if (!string.Equals(
                        manifest.Id,
                        instance.Id,
                        StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException(
                        "El código de instalación corresponde a otra instancia. No se eliminaron los archivos actuales.");
                }

                // No se modifica ni prepara Minecraft. Si el catálogo ahora
                // apunta a otra versión de juego/loader, detenemos la acción
                // antes de borrar el modpack actual.
                bool sameMinecraftVersion =
                    string.Equals(
                        manifest.MinecraftVersion,
                        instance.MinecraftVersion,
                        StringComparison.OrdinalIgnoreCase);

                bool sameLoader =
                    string.Equals(
                        manifest.Loader,
                        instance.Loader,
                        StringComparison.OrdinalIgnoreCase);

                bool sameLoaderVersion =
                    string.Equals(
                        manifest.LoaderVersion,
                        instance.LoaderVersion,
                        StringComparison.OrdinalIgnoreCase);

                if (!sameMinecraftVersion ||
                    !sameLoader ||
                    !sameLoaderVersion)
                {
                    throw new InvalidOperationException(
                        "El modpack del catálogo ahora requiere otra versión de Minecraft o del loader. Para evitar modificar tu instalación de Minecraft, no se realizó la reinstalación.");
                }

                operation.Manifest = manifest;
                operation.Controller.ThrowIfStopped();

                operation.Message =
                    "Eliminando archivos anteriores del modpack...";

                operation.StageMessage =
                    operation.Message;

                if (IsSelected(instance.Id))
                {
                    ShowOperationState(
                        instance.Id,
                        operation);
                }

                modpackFilesRemoved = true;

                await RemoveInstanceLocalFilesAsync(
                    instance.Id);

                InstalledInstance reinstallSeed =
                    new()
                    {
                        Id = instance.Id,
                        Name = instance.Name,
                        LastPlayedUtc = instance.LastPlayedUtc,
                        InstallCode = instance.InstallCode,

                        // El instalador usa el modo transaccional para poder
                        // revertir archivos parciales si la reinstalación falla.
                        IsInstalled = true,

                        // Se conservan los datos del Minecraft ya instalado.
                        RuntimePrepared = instance.RuntimePrepared,
                        LaunchVersionName = instance.LaunchVersionName,
                        InstalledVersion = instance.InstalledVersion,
                        MinecraftVersion = instance.MinecraftVersion,
                        Loader = instance.Loader,
                        LoaderVersion = instance.LoaderVersion,

                        IconFileId = instance.IconFileId,
                        BackgroundFileId = instance.BackgroundFileId
                    };

                Progress<double> archiveProgress =
                    new(
                        percentage =>
                        {
                            if (!IsValidProgressValue(percentage))
                            {
                                return;
                            }

                            double safe =
                                Math.Clamp(percentage, 0, 100);

                            operation.Progress =
                                safe;

                            operation.Message =
                                $"Instalando archivos del modpack... {safe:0}%";

                            if (IsSelected(instance.Id))
                            {
                                ShowOperationState(
                                    instance.Id,
                                    operation);
                            }
                        });

                InstalledInstance installed =
                    await _modpackInstallerService.InstallOrUpdateAsync(
                        manifest,
                        instance.InstallCode,
                        reinstallSeed,
                        archiveProgress,
                        operation.Controller);

                installed.Id = instance.Id;
                installed.LastPlayedUtc = instance.LastPlayedUtc;

                // InstallArchiveAsync actualiza los datos del modpack.
                // Restauramos los datos de Minecraft sin ejecutar PrepareAsync.
                installed.RuntimePrepared =
                    instance.RuntimePrepared;

                installed.LaunchVersionName =
                    instance.LaunchVersionName;

                installed.MinecraftVersion =
                    instance.MinecraftVersion;

                installed.Loader =
                    instance.Loader;

                installed.LoaderVersion =
                    instance.LoaderVersion;

                await _instanceService.SaveAsync(installed);

                _instances[installed.Id] = installed;
                _remoteManifests[installed.Id] = manifest;

                operation.Progress = 100;

                StatusText.Text =
                    "Los archivos del modpack se reinstalaron correctamente.";

                MessageBox.Show(
                    "El modpack se reinstaló desde cero. Las versiones de Minecraft, Forge, Java y los archivos compartidos no se modificaron.",
                    "Reinstalación completada",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (OperationCanceledException)
            {
                if (operation.Controller.IsStopped &&
                    operation.Manifest != null)
                {
                    _modpackInstallerService.ClearPendingDownload(
                        operation.Manifest);
                }

                if (modpackFilesRemoved)
                {
                    try
                    {
                        await RemoveInstanceLocalFilesAsync(instance.Id);
                        await MarkInstanceUninstalledAsync(instance);
                    }
                    catch (Exception cleanupException)
                    {
                        MessageBox.Show(
                            "La reinstalación se detuvo y no se pudo terminar de limpiar el modpack.\n\n" +
                            cleanupException.Message,
                            "Limpieza incompleta",
                            MessageBoxButton.OK,
                            MessageBoxImage.Error);
                    }
                }

                StatusText.Text =
                    "Reinstalación del modpack detenida.";
            }
            catch (Exception ex)
            {
                string errorMessage =
                    ex.Message;

                if (modpackFilesRemoved)
                {
                    try
                    {
                        await RemoveInstanceLocalFilesAsync(instance.Id);
                        await MarkInstanceUninstalledAsync(instance);
                    }
                    catch (Exception cleanupException)
                    {
                        errorMessage +=
                            "\n\nTampoco se pudo completar la limpieza de los archivos del modpack: " +
                            cleanupException.Message;
                    }
                }

                MessageBox.Show(
                    errorMessage,
                    "No se pudo reinstalar el modpack",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            finally
            {
                operation.IsRunning = false;

                _operations.Remove(instance.Id);

                operation.Controller.Dispose();

                RefreshInstanceButtons();

                if (_instances.TryGetValue(
                        instance.Id,
                        out InstalledInstance? current) &&
                    IsSelected(instance.Id))
                {
                    await SelectInstanceAsync(current);
                }
            }
        }


        // =====================================================
        // CUENTA RÁPIDA EN INSTALACIONES
        // =====================================================

        private void MainWindow_Deactivated(
            object? sender,
            EventArgs e)
        {
            AccountQuickPopup.IsOpen = false;
        }


        private void MainWindow_PreviewMouseDown(
            object sender,
            MouseButtonEventArgs e)
        {
            if (!AccountQuickPopup.IsOpen)
            {
                return;
            }

            DependencyObject? source =
                e.OriginalSource as DependencyObject;

            if (source != null &&
                (IsVisualDescendantOf(source, AccountQuickButton) ||
                 IsVisualDescendantOf(source, AccountQuickPopup.Child)))
            {
                return;
            }

            AccountQuickPopup.IsOpen = false;
        }


        private static bool IsVisualDescendantOf(
            DependencyObject child,
            DependencyObject? parent)
        {
            if (parent == null)
            {
                return false;
            }

            DependencyObject? current = child;

            while (current != null)
            {
                if (ReferenceEquals(current, parent))
                {
                    return true;
                }

                if (current is Visual || current is System.Windows.Media.Media3D.Visual3D)
                {
                    current = VisualTreeHelper.GetParent(current);
                }
                else
                {
                    current = LogicalTreeHelper.GetParent(current);
                }
            }

            return false;
        }


        private async void AccountQuickButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (_selectedInstance == null &&
                !_developerPageActive)
            {
                return;
            }

            if (AccountQuickPopup.IsOpen)
            {
                AccountQuickPopup.IsOpen = false;
                return;
            }

            await RefreshQuickAccountUiAsync();

            AccountQuickPopup.IsOpen = true;
        }


        private async Task RefreshQuickAccountUiAsync()
        {
            List<MicrosoftAccountInfo> accounts =
                _microsoftAccountService
                    .GetAccounts();


            MicrosoftAccountInfo? selected =
                accounts.FirstOrDefault(
                    account =>
                        account.IsSelected);


            QuickCurrentAccountNameText.Text =
                selected?.Username ??
                "Sin cuenta";


            QuickCurrentHeadImage.Source =
                null;


            QuickCurrentHeadImage.Visibility =
                Visibility.Collapsed;


            QuickCurrentHeadFallback.Visibility =
                Visibility.Visible;


            if (selected != null &&
                !string.IsNullOrWhiteSpace(
                    selected.Uuid))
            {
                string? selectedHeadPath =
                    await _minecraftSkinService
                        .GetHeadPathAsync(
                            selected.Uuid);


                if (!string.IsNullOrWhiteSpace(
                        selectedHeadPath) &&
                    File.Exists(
                        selectedHeadPath))
                {
                    try
                    {
                        QuickCurrentHeadImage.Source =
                            LoadBitmap(
                                selectedHeadPath);


                        QuickCurrentHeadImage.Visibility =
                            Visibility.Visible;


                        QuickCurrentHeadFallback.Visibility =
                            Visibility.Collapsed;
                    }
                    catch
                    {
                    }
                }
            }


            QuickAccountsListPanel.Children.Clear();


            foreach (MicrosoftAccountInfo account in
                accounts)
            {
                Button accountButton =
                    new()
                    {
                        Tag =
                            account.Identifier,

                        Style =
                            (Style)FindResource(
                                "QuickMenuButtonStyle"),

                        ToolTip =
                            account.IsSelected
                                ? "Cuenta actual"
                                : "Usar esta cuenta"
                    };


                Grid contentGrid =
                    new();


                contentGrid.ColumnDefinitions.Add(
                    new ColumnDefinition
                    {
                        Width =
                            new GridLength(
                                38)
                    });


                contentGrid.ColumnDefinitions.Add(
                    new ColumnDefinition
                    {
                        Width =
                            new GridLength(
                                1,
                                GridUnitType.Star)
                    });


                contentGrid.ColumnDefinitions.Add(
                    new ColumnDefinition
                    {
                        Width =
                            GridLength.Auto
                    });


                Grid headGrid =
                    new()
                    {
                        Width =
                            32,

                        Height =
                            32,

                        VerticalAlignment =
                            VerticalAlignment.Center
                    };


                Border fallback =
                    new()
                    {
                        Background =
                            new SolidColorBrush(
                                Color.FromRgb(
                                    40,
                                    49,
                                    58)),

                        CornerRadius =
                            new CornerRadius(
                                5)
                    };


                TextBlock fallbackText =
                    new()
                    {
                        Text =
                            "?",

                        Foreground =
                            new SolidColorBrush(
                                Color.FromRgb(
                                    170,
                                    179,
                                    188)),

                        FontWeight =
                            FontWeights.Bold,

                        HorizontalAlignment =
                            HorizontalAlignment.Center,

                        VerticalAlignment =
                            VerticalAlignment.Center
                    };


                fallback.Child =
                    fallbackText;


                headGrid.Children.Add(
                    fallback);


                Image headImage =
                    new()
                    {
                        Width =
                            32,

                        Height =
                            32,

                        Stretch =
                            Stretch.Fill,

                        SnapsToDevicePixels =
                            true,

                        Visibility =
                            Visibility.Collapsed
                    };


                RenderOptions.SetBitmapScalingMode(
                    headImage,
                    BitmapScalingMode.NearestNeighbor);


                headGrid.Children.Add(
                    headImage);


                Grid.SetColumn(
                    headGrid,
                    0);


                contentGrid.Children.Add(
                    headGrid);


                TextBlock nameText =
                    new()
                    {
                        Text =
                            account.Username,

                        Foreground =
                            Brushes.White,

                        FontSize =
                            12,

                        FontWeight =
                            account.IsSelected
                                ? FontWeights.SemiBold
                                : FontWeights.Normal,

                        VerticalAlignment =
                            VerticalAlignment.Center,

                        Margin =
                            new Thickness(
                                7,
                                0,
                                8,
                                0)
                    };


                Grid.SetColumn(
                    nameText,
                    1);


                contentGrid.Children.Add(
                    nameText);


                if (account.IsSelected)
                {
                    TextBlock selectedMark =
                        new()
                        {
                            Text =
                                "✓",

                            Foreground =
                                AccentBrush,

                            FontSize =
                                13,

                            FontWeight =
                                FontWeights.Bold,

                            VerticalAlignment =
                                VerticalAlignment.Center
                        };


                    Grid.SetColumn(
                        selectedMark,
                        2);


                    contentGrid.Children.Add(
                        selectedMark);
                }


                accountButton.Content =
                    contentGrid;


                accountButton.Click +=
                    QuickAccountEntry_Click;


                QuickAccountsListPanel.Children.Add(
                    accountButton);


                if (!string.IsNullOrWhiteSpace(
                        account.Uuid))
                {
                    _ =
                        LoadQuickAccountHeadAsync(
                            account,
                            headImage,
                            fallback);
                }
            }


            bool canAdd =
                accounts.Count <
                MicrosoftAccountService.MaxAccounts;


            QuickAddAccountButton.IsEnabled =
                canAdd;


            QuickAddAccountButton.Content =
                canAdd
                    ? "+  Añadir otra cuenta"
                    : "Máximo de 3 cuentas";
        }


        private async Task LoadQuickAccountHeadAsync(
            MicrosoftAccountInfo account,
            Image image,
            Border fallback)
        {
            string? headPath =
                await _minecraftSkinService
                    .GetHeadPathAsync(
                        account.Uuid);


            if (string.IsNullOrWhiteSpace(
                    headPath) ||
                !File.Exists(
                    headPath))
            {
                return;
            }


            try
            {
                image.Source =
                    LoadBitmap(
                        headPath);


                image.Visibility =
                    Visibility.Visible;


                fallback.Visibility =
                    Visibility.Collapsed;
            }
            catch
            {
            }
        }


        private async void QuickAccountEntry_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (sender is not Button button ||
                button.Tag is not string identifier)
            {
                return;
            }


            AccountQuickPopup.IsOpen =
                false;


            bool restored =
                await _microsoftAccountService
                    .SelectAccountAsync(
                        identifier);


            if (!restored)
            {
                MessageBoxResult answer =
                    MessageBox.Show(
                        "La sesión guardada de esta cuenta ya no es válida.\n\n" +
                        "¿Quieres volver a iniciar sesión ahora?",
                        "Sesión expirada",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Information);


                if (answer ==
                    MessageBoxResult.Yes)
                {
                    try
                    {
                        await _microsoftAccountService
                            .ReauthenticateAccountAsync(
                                identifier);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show(
                            ex.Message,
                            "Microsoft",
                            MessageBoxButton.OK,
                            MessageBoxImage.Error);
                    }
                }
            }


            RefreshMicrosoftWarning();


            await RefreshQuickAccountUiAsync();
        }


        private async void QuickAddAccountButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (_microsoftAccountService
                    .GetAccounts()
                    .Count >=
                MicrosoftAccountService.MaxAccounts)
            {
                return;
            }


            AccountQuickPopup.IsOpen =
                false;


            try
            {
                await _microsoftAccountService
                    .AddAccountInteractivelyAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    ex.Message,
                    "Microsoft",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }


            RefreshMicrosoftWarning();


            await RefreshQuickAccountUiAsync();
        }


        // =====================================================
        // CUENTA / CONFIGURACIÓN
        // =====================================================

        private async void AccountSettingsButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (!AccountSettingsButton.IsEnabled)
            {
                return;
            }

            AccountSettingsButton.IsEnabled = false;

            bool developerPageWasOpen =
                _developerPageActive;

            try
            {
                SettingsWindow window =
                    new SettingsWindow(
                        _microsoftAccountService,
                        _launcherPreferencesService,
                        _instanceService)
                    {
                        Owner = this
                    };

                window.ShowDialog();

                RefreshMicrosoftWarning();

                await RefreshQuickAccountUiAsync();

                await RefreshDeveloperModeStateAsync();

                RefreshInstanceButtons();

                if (developerPageWasOpen)
                {
                    if (_developerModeEnabled)
                    {
                        await ShowDeveloperVanillaPageAsync(
                            reloadVersions: false);
                    }
                    else
                    {
                        ShowHome();
                    }
                }
            }
            finally
            {
                AccountSettingsButton.IsEnabled = true;
            }
        }


        private void RefreshMicrosoftWarning()
        {
            MicrosoftWarningBorder.Visibility =
                _microsoftAccountService.IsSignedIn
                    ? Visibility.Collapsed
                    : Visibility.Visible;
        }


        // =====================================================
        // SELECCIÓN VISUAL
        // =====================================================

        private void UpdateSidebarSelection()
        {
            HomeButton.BorderBrush =
                _selectedInstance == null &&
                !_developerPageActive &&
                GalleryViewRoot.Visibility !=
                Visibility.Visible
                    ? AccentBrush
                    : NormalBorderBrush;

            foreach (
                KeyValuePair<string, Button> pair
                in _instanceButtons)
            {
                bool selected =
                    _selectedInstance != null &&
                    string.Equals(
                        pair.Key,
                        _selectedInstance.Id,
                        StringComparison.OrdinalIgnoreCase);

                pair.Value.BorderBrush =
                    selected
                        ? AccentBrush
                        : NormalBorderBrush;
            }


            if (_developerInstanceButton !=
                null)
            {
                _developerInstanceButton.BorderBrush =
                    _developerPageActive
                        ? AccentBrush
                        : NormalBorderBrush;
            }
        }
    }
}
