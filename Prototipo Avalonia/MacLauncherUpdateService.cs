using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace NegativeLauncher.AvaloniaPrototype;

public sealed class PreparedMacLauncherUpdate
{
    internal PreparedMacLauncherUpdate(
        string currentBundlePath,
        string stagingBundlePath,
        string workingDirectory)
    {
        CurrentBundlePath = currentBundlePath;
        StagingBundlePath = stagingBundlePath;
        WorkingDirectory = workingDirectory;
    }

    internal string CurrentBundlePath { get; }
    internal string StagingBundlePath { get; }
    internal string WorkingDirectory { get; }
}

public sealed class MacLauncherUpdateService
{
    private const long MaximumDownloadBytes = 1_500L * 1024 * 1024;
    private const long MaximumExpandedBytes = 2_500L * 1024 * 1024;
    private const int MaximumArchiveEntries = 50_000;

    private static readonly HttpClient HttpClient = CreateHttpClient();

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient
        {
            Timeout = TimeSpan.FromMinutes(5)
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("NegativeClient-Mac-Updater/1.0");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/octet-stream");
        return client;
    }

    public async Task<PreparedMacLauncherUpdate> DownloadAndPrepareAsync(
        string downloadUrl,
        string version,
        IProgress<int>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsMacOS())
            throw new PlatformNotSupportedException("La instalación automática de actualizaciones .app solo está disponible en macOS.");

        if (!Uri.TryCreate(downloadUrl, UriKind.Absolute, out Uri? uri) ||
            uri.Scheme != Uri.UriSchemeHttps ||
            !string.Equals(uri.Host, "github.com", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("El enlace de actualización no es una descarga HTTPS válida de GitHub.");
        }

        if (!Version.TryParse(version, out Version? parsedVersion) || parsedVersion.Build < 0)
            throw new InvalidOperationException("La versión de actualización no tiene un formato válido.");

        string currentBundlePath = GetCurrentAppBundlePath();
        string parentDirectory = Path.GetDirectoryName(currentBundlePath)
            ?? throw new InvalidOperationException("No se pudo determinar la carpeta de la aplicación.");
        EnsureDirectoryWritable(parentDirectory);

        string updateId = Guid.NewGuid().ToString("N");
        string workingDirectory = Path.Combine(
            Path.GetTempPath(),
            "NegativeLauncher",
            "Updates",
            $"{parsedVersion.ToString(3)}-{updateId}");
        string archivePath = Path.Combine(workingDirectory, "NegativeLauncher-macos-universal.zip");
        string extractionDirectory = Path.Combine(workingDirectory, "extraido");
        string stagingBundlePath = Path.Combine(
            parentDirectory,
            $".{Path.GetFileName(currentBundlePath)}.update-{updateId}");

        Directory.CreateDirectory(workingDirectory);

        try
        {
            await DownloadArchiveAsync(uri, archivePath, progress, cancellationToken);
            ValidateArchive(archivePath, extractionDirectory);

            Directory.CreateDirectory(extractionDirectory);
            await RunToolAsync(
                "/usr/bin/ditto",
                new[] { "-x", "-k", archivePath, extractionDirectory },
                cancellationToken);

            string sourceBundlePath = Path.Combine(
                extractionDirectory,
                "NegativeLauncher-macos-universal.app");
            ValidateBundle(sourceBundlePath, parsedVersion.ToString(3));

            progress?.Report(100);
            await RunToolAsync(
                "/usr/bin/ditto",
                new[] { sourceBundlePath, stagingBundlePath },
                cancellationToken);

            string stagedInfoPlist = Path.Combine(stagingBundlePath, "Contents", "Info.plist");
            string stagedExecutableName = ReadPlistString(stagedInfoPlist, "CFBundleExecutable")
                ?? throw new InvalidDataException("El paquete nuevo no declara el ejecutable de la aplicación.");
            string stagedExecutablePath = Path.Combine(
                stagingBundlePath,
                "Contents",
                "MacOS",
                stagedExecutableName);

            if (!File.Exists(stagedExecutablePath))
                throw new InvalidDataException("El ejecutable del paquete nuevo no está presente.");

            await RunToolAsync(
                "/bin/chmod",
                new[] { "u+x", stagedExecutablePath },
                cancellationToken);

            return new PreparedMacLauncherUpdate(
                currentBundlePath,
                stagingBundlePath,
                workingDirectory);
        }
        catch
        {
            TryDeleteDirectory(stagingBundlePath);
            TryDeleteDirectory(workingDirectory);
            throw;
        }
    }

    public void DiscardPreparedUpdate(PreparedMacLauncherUpdate? update)
    {
        if (update is null)
            return;

        TryDeleteDirectory(update.StagingBundlePath);
        TryDeleteDirectory(update.WorkingDirectory);
    }

    public async Task StartInstallAfterShutdownAsync(
        PreparedMacLauncherUpdate update,
        int currentProcessId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(update);
        if (!OperatingSystem.IsMacOS())
            throw new PlatformNotSupportedException("La instalación automática de paquetes .app solo está disponible en macOS.");
        if (currentProcessId <= 0)
            throw new ArgumentOutOfRangeException(nameof(currentProcessId));
        if (!Directory.Exists(update.StagingBundlePath) ||
            !Directory.Exists(update.CurrentBundlePath))
            throw new DirectoryNotFoundException("La aplicación nueva o la aplicación actual ya no están disponibles.");

        string updateId = Guid.NewGuid().ToString("N");
        string parentDirectory = Path.GetDirectoryName(update.CurrentBundlePath)
            ?? throw new InvalidOperationException("No se pudo determinar la carpeta de la aplicación.");
        string backupBundlePath = Path.Combine(
            parentDirectory,
            $".{Path.GetFileName(update.CurrentBundlePath)}.backup-{updateId}");
        string readyPath = Path.Combine(update.WorkingDirectory, "instalador-listo");
        string resultPath = Path.Combine(update.WorkingDirectory, "resultado.txt");
        string scriptPath = Path.Combine(update.WorkingDirectory, "instalar-despues-de-cerrar.sh");

        string script = BuildInstallScript(
            currentProcessId,
            update.CurrentBundlePath,
            update.StagingBundlePath,
            backupBundlePath,
            readyPath,
            resultPath);

        await File.WriteAllTextAsync(
            scriptPath,
            script,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            cancellationToken);
        File.SetUnixFileMode(
            scriptPath,
            UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

        var startInfo = new ProcessStartInfo
        {
            FileName = "/bin/bash",
            UseShellExecute = false,
            CreateNoWindow = true
        };
        startInfo.ArgumentList.Add(scriptPath);

        using Process helper = Process.Start(startInfo)
            ?? throw new InvalidOperationException("No se pudo iniciar el proceso auxiliar de actualización.");

        for (int attempt = 0; attempt < 100; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (File.Exists(readyPath))
                return;

            if (helper.HasExited)
            {
                string detail = File.Exists(resultPath)
                    ? await File.ReadAllTextAsync(resultPath, cancellationToken)
                    : "El proceso auxiliar terminó antes de confirmar que estaba preparado.";
                throw new InvalidOperationException("No se pudo preparar la sustitución de la aplicación: " + detail);
            }

            await Task.Delay(100, cancellationToken);
        }

        try { helper.Kill(entireProcessTree: true); } catch { }
        throw new TimeoutException("El proceso auxiliar no confirmó la preparación de la actualización.");
    }

    public static string GetCurrentAppBundlePath()
    {
        string executablePath = Environment.ProcessPath
            ?? throw new InvalidOperationException("No se pudo obtener la ruta del ejecutable actual.");

        DirectoryInfo? macOsDirectory = Directory.GetParent(Path.GetFullPath(executablePath));
        if (macOsDirectory is null ||
            !string.Equals(macOsDirectory.Name, "MacOS", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Negative Client no se está ejecutando desde un paquete .app. Abre la aplicación desde Finder para actualizarla automáticamente.");
        }

        DirectoryInfo? contentsDirectory = macOsDirectory.Parent;
        if (contentsDirectory is null ||
            !string.Equals(contentsDirectory.Name, "Contents", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("La estructura del paquete .app no es válida.");
        }

        DirectoryInfo? appDirectory = contentsDirectory.Parent;
        if (appDirectory is null ||
            !appDirectory.Name.EndsWith(".app", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("No se encontró el paquete .app de Negative Client.");
        }

        FileSystemInfo? resolved = appDirectory.ResolveLinkTarget(returnFinalTarget: true);
        return Path.GetFullPath(resolved?.FullName ?? appDirectory.FullName);
    }

    private static async Task DownloadArchiveAsync(
        Uri uri,
        string archivePath,
        IProgress<int>? progress,
        CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await HttpClient.GetAsync(
            uri,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);
        response.EnsureSuccessStatusCode();

        long? totalBytes = response.Content.Headers.ContentLength;
        if (totalBytes is > MaximumDownloadBytes)
            throw new InvalidDataException("El paquete de actualización supera el tamaño permitido.");

        await using Stream input = await response.Content.ReadAsStreamAsync(cancellationToken);
        await using var output = new FileStream(
            archivePath,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            128 * 1024,
            useAsync: true);

        byte[] buffer = new byte[128 * 1024];
        long bytesReadTotal = 0;
        int bytesRead;
        while ((bytesRead = await input.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken)) > 0)
        {
            bytesReadTotal += bytesRead;
            if (bytesReadTotal > MaximumDownloadBytes)
                throw new InvalidDataException("La descarga superó el tamaño permitido.");

            await output.WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken);

            if (totalBytes is > 0)
            {
                progress?.Report((int)Math.Clamp(bytesReadTotal * 100d / totalBytes.Value, 0d, 100d));
            }
        }

        await output.FlushAsync(cancellationToken);
        if (bytesReadTotal == 0)
            throw new InvalidDataException("El paquete de actualización está vacío.");

        progress?.Report(100);
    }

    private static void ValidateArchive(string archivePath, string extractionDirectory)
    {
        string root = Path.GetFullPath(extractionDirectory) + Path.DirectorySeparatorChar;
        using ZipArchive archive = ZipFile.OpenRead(archivePath);
        if (archive.Entries.Count == 0 || archive.Entries.Count > MaximumArchiveEntries)
            throw new InvalidDataException("El paquete de actualización tiene un número de archivos no válido.");

        long expandedBytes = 0;
        bool containsApp = false;

        foreach (ZipArchiveEntry entry in archive.Entries)
        {
            string normalized = entry.FullName.Replace('\\', '/');
            if (string.IsNullOrWhiteSpace(normalized) ||
                normalized.StartsWith("/", StringComparison.Ordinal) ||
                normalized.Split('/').Any(part => part == ".." || part == "."))
            {
                throw new InvalidDataException("El paquete contiene una ruta de archivo no permitida.");
            }

            int unixFileType = (entry.ExternalAttributes >> 16) & 0xF000;
            if (unixFileType == 0xA000)
                throw new InvalidDataException("El paquete contiene un enlace simbólico no permitido.");

            string destination = Path.GetFullPath(Path.Combine(
                extractionDirectory,
                normalized.Replace('/', Path.DirectorySeparatorChar)));
            if (!destination.StartsWith(root, StringComparison.Ordinal))
                throw new InvalidDataException("El paquete intenta extraer archivos fuera de su carpeta.");

            expandedBytes += entry.Length;
            if (expandedBytes > MaximumExpandedBytes)
                throw new InvalidDataException("El contenido extraído supera el tamaño permitido.");

            if (normalized.StartsWith(
                    "NegativeLauncher-macos-universal.app/Contents/Info.plist",
                    StringComparison.Ordinal))
            {
                containsApp = true;
            }
        }

        if (!containsApp)
            throw new InvalidDataException("El ZIP no contiene NegativeLauncher-macos-universal.app.");
    }

    private static void ValidateBundle(string bundlePath, string expectedVersion)
    {
        if (!Directory.Exists(bundlePath))
            throw new InvalidDataException("El paquete ZIP no contiene la aplicación macOS esperada.");

        string infoPlist = Path.Combine(bundlePath, "Contents", "Info.plist");
        if (!File.Exists(infoPlist))
            throw new InvalidDataException("El paquete de aplicación no contiene Info.plist.");

        string? shortVersion = ReadPlistString(infoPlist, "CFBundleShortVersionString");
        string? bundleVersion = ReadPlistString(infoPlist, "CFBundleVersion");
        string? executableName = ReadPlistString(infoPlist, "CFBundleExecutable");

        if (!string.Equals(shortVersion, expectedVersion, StringComparison.Ordinal) ||
            !string.Equals(bundleVersion, expectedVersion, StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                $"La aplicación descargada no corresponde a la versión {expectedVersion}.");
        }

        if (!string.Equals(
                ReadPlistString(infoPlist, "CFBundleIdentifier"),
                "com.negativestudios.negativelauncher",
                StringComparison.Ordinal))
        {
            throw new InvalidDataException("El identificador del paquete de actualización no corresponde a Negative Client.");
        }

        if (string.IsNullOrWhiteSpace(executableName) ||
            executableName.IndexOfAny(new[] { '/', '\\' }) >= 0 ||
            !File.Exists(Path.Combine(bundlePath, "Contents", "MacOS", executableName)))
        {
            throw new InvalidDataException("El ejecutable del paquete de actualización no es válido.");
        }
    }

    private static string? ReadPlistString(string plistPath, string key)
    {
        string xml = File.ReadAllText(plistPath);
        string keyToken = $"<key>{key}</key>";
        int keyIndex = xml.IndexOf(keyToken, StringComparison.Ordinal);
        if (keyIndex < 0)
            return null;

        int valueStart = xml.IndexOf("<string>", keyIndex + keyToken.Length, StringComparison.Ordinal);
        if (valueStart < 0)
            return null;

        valueStart += "<string>".Length;
        int valueEnd = xml.IndexOf("</string>", valueStart, StringComparison.Ordinal);
        if (valueEnd < 0)
            return null;

        return xml[valueStart..valueEnd];
    }

    private static void EnsureDirectoryWritable(string directory)
    {
        string probePath = Path.Combine(directory, $".negative-update-check-{Guid.NewGuid():N}");
        try
        {
            using (new FileStream(
                probePath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None))
            {
            }
        }
        catch (Exception ex)
        {
            throw new UnauthorizedAccessException(
                "Negative Client no tiene permiso para reemplazar la aplicación en esta carpeta. " +
                "Mueve el archivo .app a una carpeta donde tengas permisos de escritura o actualízalo manualmente.",
                ex);
        }
        finally
        {
            try { if (File.Exists(probePath)) File.Delete(probePath); } catch { }
        }
    }

    private static async Task RunToolAsync(
        string fileName,
        string[] arguments,
        CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = fileName,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        foreach (string argument in arguments)
            startInfo.ArgumentList.Add(argument);

        using Process process = Process.Start(startInfo)
            ?? throw new InvalidOperationException($"No se pudo ejecutar {Path.GetFileName(fileName)}.");

        Task<string> standardOutput = process.StandardOutput.ReadToEndAsync();
        Task<string> standardError = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync(cancellationToken);
        string output = await standardOutput;
        string error = await standardError;

        if (process.ExitCode != 0)
        {
            string detail = string.IsNullOrWhiteSpace(error) ? output : error;
            throw new InvalidOperationException(
                $"{Path.GetFileName(fileName)} terminó con código {process.ExitCode}. {detail}".Trim());
        }
    }

    private static string BuildInstallScript(
        int processId,
        string targetBundlePath,
        string stagingBundlePath,
        string backupBundlePath,
        string readyPath,
        string resultPath)
    {
        return $"""
#!/bin/bash
set -u
APP_PID={processId}
TARGET={QuoteForShell(targetBundlePath)}
STAGING={QuoteForShell(stagingBundlePath)}
BACKUP={QuoteForShell(backupBundlePath)}
READY={QuoteForShell(readyPath)}
RESULT={QuoteForShell(resultPath)}

echo ready > "$READY"
for ((attempt=0; attempt<600; attempt++)); do
  if ! /bin/kill -0 "$APP_PID" 2>/dev/null; then
    break
  fi
  /bin/sleep 1
done

if /bin/kill -0 "$APP_PID" 2>/dev/null; then
  echo timeout > "$RESULT"
  exit 1
fi

if [ ! -d "$STAGING" ]; then
  echo missing-staged-app > "$RESULT"
  exit 1
fi

if [ -e "$TARGET" ]; then
  if ! /bin/mv "$TARGET" "$BACKUP"; then
    echo backup-failed > "$RESULT"
    exit 1
  fi
fi

if /bin/mv "$STAGING" "$TARGET"; then
  /bin/rm -rf "$BACKUP"
  echo success > "$RESULT"
  /usr/bin/open "$TARGET" || true
  exit 0
fi

if [ -e "$BACKUP" ] && [ ! -e "$TARGET" ]; then
  /bin/mv "$BACKUP" "$TARGET" || true
fi
echo replace-failed > "$RESULT"
exit 1
""";
    }

    private static string QuoteForShell(string value) =>
        "'" + value.Replace("'", "'\\''", StringComparison.Ordinal) + "'";

    private static void TryDeleteDirectory(string directory)
    {
        try
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
        catch
        {
        }
    }
}
