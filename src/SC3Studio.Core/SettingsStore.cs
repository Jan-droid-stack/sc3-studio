using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace SC3Studio.Core;

public sealed class SettingsStore
{
    internal static string LocalDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SC3 Studio");

    private static readonly object Gate = new();
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    private readonly string path;
    private readonly ILogger logger;

    public SettingsStore(ILogger logger, string? path = null)
    {
        ArgumentNullException.ThrowIfNull(logger);
        this.path = Path.GetFullPath(path ?? Path.Combine(LocalDirectory, "settings.json"));
        this.logger = logger;
    }

    public StudioSettings Load()
    {
        lock (Gate)
        {
            try
            {
                using var document = ReadDocument();
                int version = ReadVersion(document);
                if (version > StudioSettings.CurrentVersion)
                {
                    logger.LogWarning("Settings version {Version} at {Path} is newer than supported. Using defaults in memory.", version, path);
                    return StudioSettings.CreateDefaults();
                }

                if (version < StudioSettings.OldestVersion)
                    throw new JsonException($"Unsupported settings version {version}.");
                return ReadSettings(document);
            }
            catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
            {
                return StudioSettings.CreateDefaults();
            }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or ArgumentException)
            {
                PreserveCorruptFile(ex);
                return StudioSettings.CreateDefaults();
            }
        }
    }

    public void Save(StudioSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (settings.Profiles is { Count: 0 } && settings.ActiveProfile is null && settings.Channels is not null)
            settings = settings.WithLegacyProfile();
        Save(settings, stream => JsonSerializer.Serialize(stream, settings, JsonOptions));
    }

    internal void Save(StudioSettings settings, Action<Stream> write)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (settings.Version != StudioSettings.CurrentVersion)
            throw new ArgumentException("Only the current settings version can be saved.", nameof(settings));
        settings.Validate();

        lock (Gate)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            bool exists = HasWritableVersion();
            string temporary = $"{path}.{Guid.NewGuid():N}.tmp";
            try
            {
                using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    write(stream);
                    stream.Flush(flushToDisk: true);
                }

                File.Move(temporary, path, overwrite: exists);
            }
            finally
            {
                try { File.Delete(temporary); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    logger.LogWarning(ex, "Could not remove temporary settings file {Path}.", temporary);
                }
            }
        }
    }

    private bool HasWritableVersion()
    {
        try
        {
            using var document = ReadDocument();
            int version = ReadVersion(document);
            if (version > StudioSettings.CurrentVersion || version < StudioSettings.OldestVersion)
                throw new InvalidOperationException($"Cannot overwrite settings version {version}.");
            // Validate even if Save is the first operation on an existing file.
            _ = ReadSettings(document);
            return true;
        }
        catch (FileNotFoundException)
        {
            return false;
        }
    }

    private JsonDocument ReadDocument()
    {
        using var stream = File.OpenRead(path);
        return JsonDocument.Parse(stream);
    }

    private static StudioSettings ReadSettings(JsonDocument document)
    {
        var settings = document.RootElement.Deserialize<StudioSettings>(JsonOptions)
            ?? throw new JsonException("Settings must contain an object.");
        settings.Validate();
        if (settings.Version < 4)
            settings = settings.WithoutLegacyZeroBase();
        if (settings.Version < 5)
            settings = settings.WithLegacyProfile();
        // Older files are upgraded in memory and rewritten as the current version on the next save.
        return settings with { Version = StudioSettings.CurrentVersion };
    }

    private static int ReadVersion(JsonDocument document)
    {
        if (document.RootElement.ValueKind == JsonValueKind.Object &&
            document.RootElement.TryGetProperty("version", out var value) &&
            value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int version))
            return version;
        throw new JsonException("Settings need an integer version.");
    }

    private void PreserveCorruptFile(Exception error)
    {
        string timestamp = DateTimeOffset.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff", CultureInfo.InvariantCulture);
        string backup = Path.Combine(Path.GetDirectoryName(path)!, $"settings.corrupt-{timestamp}.json");
        try
        {
            File.Move(path, backup);
            logger.LogWarning(error, "Preserved unreadable or invalid settings at {Backup}. Using defaults.", backup);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(error, "Could not load settings at {Path}. Using defaults.", path);
            logger.LogWarning(ex, "Could not move settings at {Path} to {Backup}.", path, backup);
        }
    }
}
