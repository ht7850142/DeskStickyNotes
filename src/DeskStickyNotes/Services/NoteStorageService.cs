using System.Diagnostics;
using System.IO;
using System.Text.Json;
using DeskStickyNotes.Models;

namespace DeskStickyNotes.Services;

public sealed class NoteStorageService
{
    private readonly string _appDirectory;
    private readonly string _notesPath;
    private readonly string _settingsPath;
    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public NoteStorageService()
        : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData,
            Environment.SpecialFolderOption.DoNotVerify), "DeskStickyNotes"))
    {
    }

    internal NoteStorageService(string appDirectory)
    {
        _appDirectory = appDirectory;
        _notesPath = Path.Combine(_appDirectory, "notes.json");
        _settingsPath = Path.Combine(_appDirectory, "settings.json");
    }

    public bool HasSettingsFile => File.Exists(_settingsPath);

    public IReadOnlyList<NoteModel> LoadNotes() => LoadNotes(out _);

    internal IReadOnlyList<NoteModel> LoadNotes(out string? backupPath)
    {
        var notes = ReadJson<List<NoteModel?>>(_notesPath, out backupPath) ?? [];
        var ids = new HashSet<Guid>();
        var normalized = new List<NoteModel>(notes.Count);
        foreach (var note in notes.OfType<NoteModel>())
        {
            Normalize(note);
            while (!ids.Add(note.Id))
                note.Id = Guid.NewGuid();
            normalized.Add(note);
        }
        return normalized;
    }

    public AppSettings LoadSettings() => LoadSettings(out _);

    internal AppSettings LoadSettings(out string? backupPath)
    {
        var settings = ReadJson<AppSettings>(_settingsPath, out backupPath) ?? new AppSettings();
        if (settings.SchemaVersion < 2)
        {
            settings.StartWithWindows = true;
            settings.SchemaVersion = 2;
        }

        if (settings.SchemaVersion < 3)
        {
            settings.StartWithWindows = true;
            settings.SchemaVersion = 3;
        }

        settings.Language = LocalizationService.NormalizeLanguage(settings.Language);
        settings.DefaultColor = NotePalette.Normalize(settings.DefaultColor);
        settings.DefaultFontSize = Math.Clamp(settings.DefaultFontSize, 10, 28);
        settings.AutoSaveIntervalSeconds = Math.Clamp(settings.AutoSaveIntervalSeconds, 1, 60);
        settings.NewNoteHotkey ??= HotkeyGesture.DefaultNewNote;
        settings.NextNoteHotkey ??= HotkeyGesture.DefaultNextNote;
        settings.PinNoteHotkey ??= HotkeyGesture.DefaultPinNote;
        settings.PinAllHotkey ??= HotkeyGesture.DefaultPinAll;
        settings.SchemaVersion = Math.Max(5, settings.SchemaVersion);
        return settings;
    }

    public void SaveNotes(IEnumerable<NoteModel> notes)
    {
        WriteJson(_notesPath, notes.Select(Normalize).ToList());
    }

    public void SaveSettings(AppSettings settings)
    {
        WriteJson(_settingsPath, settings);
    }

    private void EnsureDataDirectory()
    {
        if (!Path.IsPathFullyQualified(_appDirectory))
            throw new DirectoryNotFoundException("Could not resolve the DeskStickyNotes data folder.");
        Directory.CreateDirectory(_appDirectory);
    }

    private T? ReadJson<T>(string path, out string? backupPath) where T : class
    {
        backupPath = null;
        EnsureDataDirectory();
        try
        {
            var json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<T>(json, _jsonOptions)
                ?? throw new JsonException("Expected a local data record.");
        }
        catch (FileNotFoundException)
        {
            return null;
        }
        catch (JsonException)
        {
            // Keep the original bytes before the app can save any replacement.
            var preservedPath = $"{path}.corrupt-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.bak";
            File.Move(path, preservedPath);
            backupPath = preservedPath;
            return null;
        }
    }

    private void WriteJson<T>(string path, T value)
    {
        EnsureDataDirectory();

        var tempPath = $"{path}.{Guid.NewGuid():N}.tmp";
        var tempFile = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            using (tempFile)
                JsonSerializer.Serialize(tempFile, value, _jsonOptions);
            File.Move(tempPath, path, overwrite: true);
        }
        catch
        {
            try { File.Delete(tempPath); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Trace.TraceWarning("DeskStickyNotes could not remove {0}: {1}", tempPath, error.Message);
            }
            throw;
        }
    }

    private static NoteModel Normalize(NoteModel note)
    {
        note.Id = note.Id == Guid.Empty ? Guid.NewGuid() : note.Id;
        note.Title = NoteModel.NormalizeTitle(note.Title);
        note.TextContent ??= "";
        note.RichContent ??= "";
        note.TextClips = NormalizeTextClips(note.TextClips);
        note.Width = double.IsFinite(note.Width) ? Math.Max(note.Width, NoteModel.MinWidth) : NoteModel.DefaultWidth;
        note.Height = double.IsFinite(note.Height) ? Math.Max(note.Height, NoteModel.MinHeight) : NoteModel.DefaultHeight;

        note.X = double.IsFinite(note.X) ? note.X : 100;
        note.Y = double.IsFinite(note.Y) ? note.Y : 100;
        note.Color = NotePalette.Normalize(note.Color);
        note.BackgroundOpacity = NoteAppearance.NormalizeOpacity(note.BackgroundOpacity);
        note.TextColorMode = NoteTextColorMode.Normalize(note.TextColorMode);
        note.UpdatedAt = note.UpdatedAt == default ? DateTimeOffset.UtcNow : note.UpdatedAt;
        return note;
    }

    private static List<TextClipModel> NormalizeTextClips(List<TextClipModel>? clips)
    {
        if (clips is null || clips.Count == 0)
        {
            return [];
        }

        var normalized = new List<TextClipModel>(clips.Count);
        var ids = new HashSet<Guid>();
        foreach (var clip in clips)
        {
            if (clip is null)
            {
                continue;
            }

            if (clip.Id == Guid.Empty || !ids.Add(clip.Id))
            {
                continue;
            }
            clip.Content ??= "";
            clip.SourceFileName ??= "";
            clip.FileExtension ??= "";
            clip.OriginalByteLength = Math.Max(0, clip.OriginalByteLength);
            clip.ImportedAt = clip.ImportedAt == default ? DateTimeOffset.UtcNow : clip.ImportedAt;

            if (string.IsNullOrWhiteSpace(clip.Title))
            {
                clip.Title = CreateFallbackClipTitle(clip);
            }

            normalized.Add(clip);
        }

        return normalized;
    }

    private static string CreateFallbackClipTitle(TextClipModel clip)
    {
        if (!string.IsNullOrWhiteSpace(clip.SourceFileName))
        {
            return clip.SourceFileName.Trim();
        }

        var firstLine = clip.Content
            .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Trim())
            .FirstOrDefault(line => line.Length > 0);

        if (string.IsNullOrEmpty(firstLine))
        {
            return "Text clip";
        }

        return firstLine.Length <= 60 ? firstLine : firstLine[..57] + "…";
    }
}
