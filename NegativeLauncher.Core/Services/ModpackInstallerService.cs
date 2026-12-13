using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Negative_Client.Models;

namespace Negative_Client.Services
{
    public sealed class ModpackInstallerService
    {
        private const string ManagedFilesName =
            ".negativeclient-managed-files.json";


        public static string PackageCacheRoot =>
            InstanceService.PackageCacheRoot;


        // Evita limpiar un ZIP mientras una instalación lo descarga o extrae.
        internal static readonly SemaphoreSlim PackageCacheAccessLock =
            new(1, 1);


        private static readonly string[] PreservedUserFiles =
        {
            "options.txt",
            "optionsof.txt",
            "optionsshaders.txt",
            "servers.dat",
            "servers.dat_old",
            "usercache.json",
            "usernamecache.json"
        };


        private readonly GoogleDriveService _driveService;

        private readonly InstanceService _instanceService;


        private sealed class ManagedFilesData
        {
            public List<string> Files { get; set; } =
                new();
        }


        public ModpackInstallerService(
            GoogleDriveService driveService,
            InstanceService instanceService)
        {
            _driveService =
                driveService;

            _instanceService =
                instanceService;
        }


        // =====================================================
        // INSTALAR / ACTUALIZAR
        // =====================================================

        public async Task<InstalledInstance>
            InstallOrUpdateAsync(
                ModpackManifest manifest,
                string installCode,
                InstalledInstance? currentInstance,
                IProgress<double>? progress = null,
                DownloadOperationController? controller = null)
        {
            return
                await InstallArchiveAsync(
                    manifest,
                    installCode,
                    currentInstance,
                    progress,
                    controller);
        }


        // =====================================================
        // VERIFICAR INTEGRIDAD
        //
        // Reinstala todos los archivos administrados por el ZIP,
        // pero NO elimina archivos extra que el usuario haya añadido.
        // =====================================================

        public async Task<InstalledInstance>
            VerifyIntegrityAsync(
                ModpackManifest manifest,
                string installCode,
                InstalledInstance? currentInstance,
                IProgress<double>? progress = null,
                DownloadOperationController? controller = null)
        {
            return
                await InstallArchiveAsync(
                    manifest,
                    installCode,
                    currentInstance,
                    progress,
                    controller);
        }


        private async Task<InstalledInstance>
            InstallArchiveAsync(
                ModpackManifest manifest,
                string installCode,
                InstalledInstance? currentInstance,
                IProgress<double>? progress,
                DownloadOperationController? controller)
        {
            ArgumentNullException.ThrowIfNull(manifest);

            if (string.IsNullOrWhiteSpace(
                    manifest.ArchiveFileId))
            {
                throw new InvalidOperationException(
                    "Este modpack no tiene archiveFileId.");
            }

#if NEGATIVE_LAUNCHER_MULTIPLATFORM
            // El núcleo Avalonia valida el loader antes de descargar el ZIP.
            // Esta fuente también se compila en WPF, donde el runtime es distinto.
            _ = MinecraftRuntimeService.ValidateSupportedLoader(
                manifest.Loader,
                manifest.LoaderVersion);
#endif

            bool ownsController =
                controller == null;


            controller ??=
                new DownloadOperationController();


            bool preserveUserSettings =
                currentInstance?.IsInstalled ==
                true;


            bool transactionalUpdate =
                currentInstance?.IsInstalled ==
                true;


            string instanceDirectory =
                _instanceService
                    .GetInstanceDirectory(
                        manifest.Id);


            string tempRoot =
                Path.Combine(
                    InstanceService.TempRoot,
                    manifest.Id +
                    "-" +
                    Guid.NewGuid()
                        .ToString("N"));


            string cacheZipPath =
                GetPackageCachePath(
                    manifest);


            string archivePath;


            string extractedDirectory =
                Path.Combine(
                    tempRoot,
                    "extracted");


            string backupDirectory =
                Path.Combine(
                    tempRoot,
                    "backup-managed");


            Directory.CreateDirectory(
                tempRoot);

            Directory.CreateDirectory(
                extractedDirectory);

            Directory.CreateDirectory(
                backupDirectory);


            try
            {
                await PackageCacheAccessLock.WaitAsync();
                try
                {
                    if (TryUseCachedArchive(
                            cacheZipPath))
                    {
                        archivePath =
                            cacheZipPath;


                        progress?.Report(
                            100);
                    }
                    else
                    {
                        await RunPauseAwarePhaseAsync(
                            controller,
                            cancellationToken =>
                                _driveService
                                    .DownloadFileResumableAsync(
                                        manifest.ArchiveFileId,
                                        cacheZipPath,
                                        progress,
                                        cancellationToken));


                        ValidateZip(
                            cacheZipPath);


                        archivePath =
                            cacheZipPath;
                    }


                    controller.ThrowIfStopped();


                    // Si el launcher se cerró durante una extracción anterior,
                    // esta carpeta temporal es nueva. Extraemos de nuevo desde
                    // el ZIP completo/resumido y después comparamos archivos.
                    await RunPauseAwarePhaseAsync(
                        controller,
                        cancellationToken =>
                            Task.Run(
                                () =>
                                {
                                    cancellationToken
                                        .ThrowIfCancellationRequested();


                                    ExtractZipSafely(
                                        archivePath,
                                        extractedDirectory,
                                        cancellationToken);
                                },
                                cancellationToken));
                }
                finally
                {
                    PackageCacheAccessLock.Release();
                }


                HashSet<string> newManagedFiles =
                    EnumerateManagedFiles(
                        extractedDirectory);

                // Último punto seguro para cancelar antes de modificar la instancia.
                // Una vez aplicados los archivos, debemos guardar su manifiesto y estado
                // juntos: cancelar entre ambos dejaría una actualización incoherente.
                controller.ThrowIfStopped();

                if (!Directory.Exists(
                        instanceDirectory))
                {
                    Directory.Move(
                        extractedDirectory,
                        instanceDirectory);
                }
                else
                {
                    await RunPauseAwarePhaseAsync(
                        controller,
                        cancellationToken =>
                            ApplyArchiveInPlaceAsync(
                                instanceDirectory,
                                extractedDirectory,
                                backupDirectory,
                                newManagedFiles,
                                preserveUserSettings,
                                transactionalUpdate,
                                cancellationToken));
                }


                // A partir de aquí la aplicación del archivo ya terminó. No comprobar
                // cancelación antes de persistir el manifiesto: hay que completar el commit
                // de la instalación para que el siguiente inicio encuentre un estado coherente.
                await SaveManagedFilesAsync(
                    instanceDirectory,
                    newManagedFiles);


                InstalledInstance instance =
                    new()
                    {
                        Id =
                            manifest.Id,

                        Name =
                            manifest.Name,

                        InstallCode =
                            installCode,

                        IsInstalled =
                            true,

                        // Se vuelve a validar Minecraft/Java/Forge
                        // después de cualquier reinstalación del pack.
                        RuntimePrepared =
                            false,

                        LaunchVersionName =
                            string.Empty,

                        InstalledVersion =
                            manifest.Version,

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


                // Si la instancia ya existía, conservamos datos de
                // ejecución que no dependan del ZIP hasta que el
                // Runtime vuelva a prepararse.
                if (currentInstance != null)
                {
                    instance.Name =
                        string.IsNullOrWhiteSpace(
                            manifest.Name)
                            ? currentInstance.Name
                            : manifest.Name;

                    // La fecha de última sesión es historial de la instancia,
                    // no depende de los archivos del modpack que se actualizan.
                    instance.LastPlayedUtc = currentInstance.LastPlayedUtc;
                }


                await _instanceService
                    .SaveAsync(
                        instance);


                return instance;
            }
            finally
            {
                if (ownsController)
                {
                    controller.Dispose();
                }


                if (Directory.Exists(
                        tempRoot))
                {
                    try
                    {
                        Directory.Delete(
                            tempRoot,
                            recursive: true);
                    }
                    catch
                    {
                    }
                }
            }
        }


        // =====================================================
        // SINCRONIZACIÓN DEL ZIP
        // =====================================================

        private async Task ApplyArchiveInPlaceAsync(
            string instanceDirectory,
            string extractedDirectory,
            string backupDirectory,
            HashSet<string> newManagedFiles,
            bool preserveUserSettings,
            bool transactionalUpdate,
            CancellationToken cancellationToken)
        {
            ValidateInstanceDestination(
                instanceDirectory,
                Path.Combine(instanceDirectory, ManagedFilesName));

            HashSet<string> oldManagedFiles =
                await LoadManagedFilesAsync(
                    instanceDirectory);


            // Instalaciones creadas antes de este sistema no tienen
            // lista de archivos administrados. En ese caso no borramos
            // absolutamente nada: solo sobrescribimos lo que viene
            // en el ZIP. Así ningún archivo extra se pierde.
            HashSet<string> filesToPotentiallyChange =
                new(
                    oldManagedFiles,
                    LauncherPathRules.GetPathComparerForPath(instanceDirectory));


            filesToPotentiallyChange.UnionWith(
                newManagedFiles);


            HashSet<string> existedBefore =
                new(
                    LauncherPathRules.GetPathComparerForPath(instanceDirectory));


            // Una instalación nueva/incompleta conserva lo ya copiado
            // para reanudar rápido. Solo actualizaciones/verificaciones
            // completas necesitan un rollback transaccional.
            if (transactionalUpdate)
            {
                foreach (string relativePath in
                    filesToPotentiallyChange)
                {
                    cancellationToken
                        .ThrowIfCancellationRequested();
                    string destinationPath =
                        CombineRelativePath(
                            instanceDirectory,
                            relativePath);

                    ValidateInstanceDestination(instanceDirectory, destinationPath);

                    if (!File.Exists(
                            destinationPath))
                    {
                        continue;
                    }


                    existedBefore.Add(
                        relativePath);


                    string backupPath =
                        CombineRelativePath(
                            backupDirectory,
                            relativePath);


                    string? backupParent =
                        Path.GetDirectoryName(
                            backupPath);


                    if (!string.IsNullOrWhiteSpace(
                            backupParent))
                    {
                        Directory.CreateDirectory(
                            backupParent);
                    }


                    File.Copy(
                        destinationPath,
                        backupPath,
                        overwrite: true);
                }
            }


            try
            {
                if (transactionalUpdate)
                {
                    // Quitamos archivos que pertenecían al pack anterior
                    // y ya no existen en el nuevo.
                    foreach (string oldManagedFile in
                        oldManagedFiles)
                    {
                        cancellationToken
                            .ThrowIfCancellationRequested();
                        if (newManagedFiles.Contains(
                                oldManagedFile) ||
                            IsPreservedUserFile(
                                oldManagedFile,
                                instanceDirectory))
                        {
                            continue;
                        }


                        string oldPath =
                            CombineRelativePath(
                                instanceDirectory,
                                oldManagedFile);

                        ValidateInstanceDestination(instanceDirectory, oldPath);

                        if (File.Exists(
                                oldPath))
                        {
                            File.Delete(
                                oldPath);
                        }
                    }
                }


                // Aplicamos TODOS los archivos del ZIP.
                foreach (string relativePath in
                    newManagedFiles)
                {
                    cancellationToken
                        .ThrowIfCancellationRequested();
                    string sourcePath =
                        CombineRelativePath(
                            extractedDirectory,
                            relativePath);


                    string destinationPath =
                        CombineRelativePath(
                            instanceDirectory,
                            relativePath);

                    ValidateInstanceDestination(instanceDirectory, destinationPath);

                    // options.txt y equivalentes representan preferencias
                    // del usuario. Si ya existen, no las pisamos durante
                    // una actualización o verificación.
                    if (preserveUserSettings &&
                        IsPreservedUserFile(
                            relativePath,
                            instanceDirectory) &&
                        File.Exists(
                            destinationPath))
                    {
                        continue;
                    }


                    // Reinicio/reanudación: si este archivo ya quedó bien
                    // copiado antes de que se cerrara el launcher, no lo
                    // volvemos a escribir.
                    if (File.Exists(
                            destinationPath) &&
                        FilesAreEquivalent(
                            sourcePath,
                            destinationPath))
                    {
                        continue;
                    }


                    string? destinationParent =
                        Path.GetDirectoryName(
                            destinationPath);


                    if (!string.IsNullOrWhiteSpace(
                            destinationParent))
                    {
                        Directory.CreateDirectory(
                            destinationParent);
                    }


                    File.Copy(
                        sourcePath,
                        destinationPath,
                        overwrite: true);
                }
            }
            catch (Exception updateException)
            {
                if (!transactionalUpdate)
                {
                    // Instalación nueva/incompleta: mantenemos lo ya escrito
                    // para que el siguiente intento pueda continuar.
                    throw;
                }


                // Actualización/verificación: restauramos únicamente lo que tocamos.
                var rollbackErrors = new List<Exception>();

                foreach (string relativePath in
                    filesToPotentiallyChange)
                {
                    try
                    {
                    string destinationPath =
                        CombineRelativePath(
                            instanceDirectory,
                            relativePath);

                    ValidateInstanceDestination(instanceDirectory, destinationPath);

                    string backupPath =
                        CombineRelativePath(
                            backupDirectory,
                            relativePath);


                    if (File.Exists(
                            backupPath))
                    {
                        string? destinationParent =
                            Path.GetDirectoryName(
                                destinationPath);


                        if (!string.IsNullOrWhiteSpace(
                                destinationParent))
                        {
                            Directory.CreateDirectory(
                                destinationParent);
                        }


                        File.Copy(
                            backupPath,
                            destinationPath,
                            overwrite: true);
                    }
                    else if (!existedBefore.Contains(
                                 relativePath) &&
                             File.Exists(
                                 destinationPath))
                    {
                        File.Delete(
                            destinationPath);
                    }
                
                    }
                    catch (Exception rollbackException)
                    {
                        rollbackErrors.Add(rollbackException);
                    }
                }

                if (rollbackErrors.Count > 0)
                {
                    rollbackErrors.Insert(0, updateException);
                    throw new AggregateException(
                        "Falló la actualización del modpack y algunos archivos no pudieron restaurarse.",
                        rollbackErrors);
                }


                throw;
            }
        }


        // =====================================================
        // ARCHIVOS ADMINISTRADOS POR NEGATIVE CLIENT
        // =====================================================

        private static HashSet<string>
            EnumerateManagedFiles(
                string rootDirectory)
        {
            return
                Directory
                    .EnumerateFiles(
                        rootDirectory,
                        "*",
                        SearchOption.AllDirectories)
                    .Select(
                        file =>
                            NormalizeRelativePath(
                                Path.GetRelativePath(
                                    rootDirectory,
                                    file)))
                    .Where(
                        relativePath =>
                            !string.Equals(
                                relativePath,
                                "instance.json",
                                LauncherPathRules.GetPathComparison(rootDirectory)) &&
                            !string.Equals(
                                relativePath,
                                ManagedFilesName,
                                LauncherPathRules.GetPathComparison(rootDirectory)))
                    .ToHashSet(
                        LauncherPathRules.GetPathComparerForPath(rootDirectory));
        }


        private static async Task<HashSet<string>>
            LoadManagedFilesAsync(
                string instanceDirectory)
        {
            string path =
                Path.Combine(
                    instanceDirectory,
                    ManagedFilesName);


            if (!File.Exists(
                    path))
            {
                return
                    new HashSet<string>(
                        LauncherPathRules.GetPathComparerForPath(instanceDirectory));
            }


            try
            {
                string json =
                    await File.ReadAllTextAsync(
                        path);


                ManagedFilesData? data =
                    JsonSerializer.Deserialize<ManagedFilesData>(
                        json);


                return
                    data?.Files?
                        .Select(
                            NormalizeRelativePath)
                        .ToHashSet(
                            LauncherPathRules.GetPathComparerForPath(instanceDirectory))
                    ??
                    new HashSet<string>(
                        LauncherPathRules.GetPathComparerForPath(instanceDirectory));
            }
            catch
            {
                return
                    new HashSet<string>(
                        LauncherPathRules.GetPathComparerForPath(instanceDirectory));
            }
        }


        private static async Task
            SaveManagedFilesAsync(
                string instanceDirectory,
                IEnumerable<string> managedFiles)
        {
            string path =
                Path.Combine(
                    instanceDirectory,
                    ManagedFilesName);


            ManagedFilesData data =
                new()
                {
                    Files =
                        managedFiles
                            .OrderBy(
                                file =>
                                    file,
                                StringComparer.OrdinalIgnoreCase)
                            .ToList()
                };


            string json =
                JsonSerializer.Serialize(
                    data,
                    new JsonSerializerOptions
                    {
                        WriteIndented =
                            true
                    });


            // El manifiesto es el índice de los archivos administrados. Escríbelo
            // de forma atómica para que un cierre inesperado no deje JSON truncado.
            string temporaryPath =
                path + "." + Guid.NewGuid().ToString("N") + ".tmp";

            try
            {
                await File.WriteAllTextAsync(
                    temporaryPath,
                    json);

                File.Move(
                    temporaryPath,
                    path,
                    overwrite: true);
            }
            finally
            {
                try
                {
                    if (File.Exists(temporaryPath))
                    {
                        File.Delete(temporaryPath);
                    }
                }
                catch
                {
                    // Un temporal sobrante no invalida el manifiesto ya guardado.
                }
            }
        }


        private static bool IsPreservedUserFile(
            string relativePath,
            string instanceDirectory)
        {
            string normalized = NormalizeRelativePath(relativePath);
            StringComparer comparer = LauncherPathRules.GetPathComparerForPath(instanceDirectory);
            return PreservedUserFiles.Contains(normalized, comparer);
        }


        public void ClearPendingDownload(
            ModpackManifest manifest)
        {
            PackageCacheAccessLock.Wait();
            try
            {
                DeletePendingDownloadFile(manifest);
            }
            finally
            {
                PackageCacheAccessLock.Release();
            }
        }


        public async Task ClearPendingDownloadAsync(
            ModpackManifest manifest)
        {
            await PackageCacheAccessLock.WaitAsync();
            try
            {
                DeletePendingDownloadFile(manifest);
            }
            finally
            {
                PackageCacheAccessLock.Release();
            }
        }


        private static void DeletePendingDownloadFile(
            ModpackManifest manifest)
        {
            string partialPath =
                GetPackageCachePath(
                    manifest) +
                ".part";


            try
            {
                if (File.Exists(
                        partialPath))
                {
                    File.Delete(
                        partialPath);
                }
            }
            catch
            {
            }
        }


        private static async Task RunPauseAwarePhaseAsync(
            DownloadOperationController controller,
            Func<CancellationToken, Task> phase)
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
                    await phase(
                        cancellationToken);


                    return;
                }
                catch (OperationCanceledException)
                    when (controller.IsPaused &&
                          !controller.IsStopped)
                {
                    // Pausa real: se conserva el .part / archivos ya
                    // escritos y esta fase se vuelve a intentar al reanudar.
                }
                finally
                {
                    controller.EndPhase();
                }
            }
        }


        private static bool FilesAreEquivalent(
            string sourcePath,
            string destinationPath)
        {
            FileInfo source =
                new FileInfo(
                    sourcePath);


            FileInfo destination =
                new FileInfo(
                    destinationPath);


            if (!source.Exists ||
                !destination.Exists ||
                source.Length !=
                destination.Length)
            {
                return false;
            }


            // File.Copy conserva normalmente LastWriteTimeUtc.
            if (source.LastWriteTimeUtc ==
                destination.LastWriteTimeUtc)
            {
                return true;
            }


            // El tamaño y la fecha no garantizan que el contenido sea igual:
            // dos versiones distintas pueden tener exactamente ambos valores.
            // Comparamos el hash para no omitir actualizaciones válidas.
            using FileStream sourceStream =
                File.OpenRead(
                    sourcePath);


            using FileStream destinationStream =
                File.OpenRead(
                    destinationPath);


            byte[] sourceHash =
                SHA256.HashData(
                    sourceStream);


            byte[] destinationHash =
                SHA256.HashData(
                    destinationStream);


            return
                sourceHash.AsSpan()
                    .SequenceEqual(
                        destinationHash);
        }


        // =====================================================
        // CACHÉ DEL PAQUETE
        // =====================================================

        private static string GetPackageCachePath(
            ModpackManifest manifest)
        {
            Directory.CreateDirectory(
                PackageCacheRoot);


            string safeId =
                SanitizeFileName(
                    manifest.Id);


            string safeVersion =
                SanitizeFileName(
                    manifest.Version);


            string safeFileId =
                SanitizeFileName(
                    manifest.ArchiveFileId);


            return
                Path.Combine(
                    PackageCacheRoot,
                    $"{safeId}-{safeVersion}-{safeFileId}.zip");
        }


        private static bool TryUseCachedArchive(
            string cacheZipPath)
        {
            if (!File.Exists(
                    cacheZipPath))
            {
                return false;
            }


            try
            {
                ValidateZip(
                    cacheZipPath);


                return true;
            }
            catch
            {
                try
                {
                    File.Delete(
                        cacheZipPath);
                }
                catch
                {
                }


                return false;
            }
        }


        private static void SaveArchiveToCache(
            string sourceZipPath,
            string cacheZipPath)
        {
            string? parent =
                Path.GetDirectoryName(
                    cacheZipPath);


            if (!string.IsNullOrWhiteSpace(
                    parent))
            {
                Directory.CreateDirectory(
                    parent);
            }


            string temporaryCachePath =
                cacheZipPath +
                ".tmp-" +
                Guid.NewGuid()
                    .ToString("N");


            try
            {
                File.Copy(
                    sourceZipPath,
                    temporaryCachePath,
                    overwrite: true);


                ValidateZip(
                    temporaryCachePath);


                File.Move(
                    temporaryCachePath,
                    cacheZipPath,
                    overwrite: true);
            }
            finally
            {
                if (File.Exists(
                        temporaryCachePath))
                {
                    try
                    {
                        File.Delete(
                            temporaryCachePath);
                    }
                    catch
                    {
                    }
                }
            }
        }


        private static void ValidateZip(
            string zipPath)
        {
#if NEGATIVE_LAUNCHER_MULTIPLATFORM
            // El port Linux usa los mismos límites que las pruebas del núcleo.
            ModpackArchiveSafety.ValidateZip(zipPath);
#else
            using ZipArchive archive =
                ZipFile.OpenRead(
                    zipPath);


            _ =
                archive.Entries.Count;
#endif
        }


        private static string SanitizeFileName(
            string value)
        {
            if (string.IsNullOrWhiteSpace(
                    value))
            {
                return "unknown";
            }


            char[] invalidCharacters =
                Path.GetInvalidFileNameChars();


            string safe =
                new string(
                    value
                        .Where(
                            character =>
                                !invalidCharacters.Contains(
                                    character))
                        .ToArray());


            return
                string.IsNullOrWhiteSpace(
                    safe)
                    ? "unknown"
                    : safe;
        }


        // =====================================================
        // EXTRAER ZIP DE FORMA SEGURA
        // =====================================================

        private static void ExtractZipSafely(
            string zipPath,
            string destinationDirectory,
            CancellationToken cancellationToken)
        {
#if NEGATIVE_LAUNCHER_MULTIPLATFORM
            // La implementación multiplataforma también bloquea enlaces y ZIP-bombs.
            ModpackArchiveSafety.ExtractZipSafely(
                zipPath,
                destinationDirectory,
                cancellationToken);
#else
            string destinationRoot =
                Path.GetFullPath(destinationDirectory);


            using ZipArchive archive =
                ZipFile.OpenRead(
                    zipPath);


            foreach (ZipArchiveEntry entry in
                archive.Entries)
            {
                cancellationToken
                    .ThrowIfCancellationRequested();
                string entryPath =
                    entry.FullName
                        .Replace('\\', '/')
                        .Replace(
                            '/',
                            Path.DirectorySeparatorChar);


                string destinationPath =
                    Path.GetFullPath(
                        Path.Combine(
                            destinationDirectory,
                            entryPath));


                if (!LauncherPathRules.IsSameOrSubPath(
                        destinationPath,
                        destinationRoot))
                {
                    throw new InvalidOperationException(
                        "El ZIP contiene una ruta no segura.");
                }


                if (string.IsNullOrEmpty(
                        entry.Name))
                {
                    Directory.CreateDirectory(
                        destinationPath);

                    continue;
                }


                string? parent =
                    Path.GetDirectoryName(
                        destinationPath);


                if (!string.IsNullOrWhiteSpace(
                        parent))
                {
                    Directory.CreateDirectory(
                        parent);
                }


                entry.ExtractToFile(
                    destinationPath,
                    overwrite: true);
            }
#endif
        }


        private static void ValidateInstanceDestination(
            string instanceDirectory,
            string destinationPath)
        {
#if NEGATIVE_LAUNCHER_MULTIPLATFORM
            ModpackArchiveSafety.ValidateDestinationPath(
                instanceDirectory,
                destinationPath);
#endif
        }


        private static string CombineRelativePath(
            string rootDirectory,
            string relativePath)
        {
            string normalized =
                relativePath
                    .Replace('\\', '/')
                    .Replace(
                        '/',
                        Path.DirectorySeparatorChar);


            string combined =
                Path.GetFullPath(
                    Path.Combine(
                        rootDirectory,
                        normalized));


            string root =
                Path.GetFullPath(rootDirectory);


            if (!LauncherPathRules.IsSameOrSubPath(
                    combined,
                    root))
            {
                throw new InvalidOperationException(
                    "Se detectó una ruta de archivo no segura.");
            }


            return combined;
        }


        private static string NormalizeRelativePath(
            string path)
        {
            return
                path
                    .Replace('\\', '/')
                    .Replace(
                        Path.DirectorySeparatorChar,
                        '/')
                    .Replace(
                        Path.AltDirectorySeparatorChar,
                        '/')
                    .TrimStart('/');
        }
    }
}
