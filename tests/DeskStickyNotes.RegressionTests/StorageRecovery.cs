using System.IO;
using System.Reflection;
using System.Windows.Threading;
using DeskStickyNotes;
using DeskStickyNotes.Models;
using DeskStickyNotes.Services;

internal static partial class Program
{
    private static void PreserveDamagedNotes() => WithTemporaryDirectory(directory =>
    {
        var storage = new NoteStorageService(directory);
        var path = Path.Combine(directory, "notes.json");
        var damaged = """[{"textContent":"原有便签"},""";
        File.WriteAllText(path, damaged);
        var damagedBytes = File.ReadAllBytes(path);

        using (var locked = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            try
            {
                storage.LoadNotes();
                throw new InvalidOperationException("A file access failure was treated as a new note store.");
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        }
        Assert(File.Exists(path) && Directory.GetFiles(directory, "*.bak").Length == 0, "A read error moved the original notes.");

        Equal(0, storage.LoadNotes(out var backupPath).Count);
        storage.SaveNotes([new NoteModel { TextContent = "修复后记录" }]);

        var backup = Directory.GetFiles(directory, "notes.json.corrupt-*.bak").Single();
        Equal(backup, backupPath);
        Assert(damagedBytes.SequenceEqual(File.ReadAllBytes(backup)), "The backup changed the original bytes.");
        Equal("修复后记录", new NoteStorageService(directory).LoadNotes().Single().TextContent);

        File.WriteAllText(path, "null");
        Equal(0, storage.LoadNotes(out var secondBackup).Count);
        Assert(secondBackup != null && secondBackup != backup && File.ReadAllText(secondBackup) == "null",
            "A second damaged file replaced the first backup.");
        Assert(damagedBytes.SequenceEqual(File.ReadAllBytes(backup)), "The first backup was overwritten.");

        var settingsPath = Path.Combine(directory, "settings.json");
        File.WriteAllText(settingsPath, "{");
        Equal(new AppSettings().Language, storage.LoadSettings(out var settingsBackup).Language);
        Assert(settingsBackup != null && File.ReadAllText(settingsBackup) == "{", "Damaged settings were overwritten.");
    });

    private static void RepairDuplicateNoteIds() => WithTemporaryStorage(storage =>
    {
        var id = Guid.NewGuid();
        var groupId = Guid.NewGuid();
        storage.SaveNotes([
            new NoteModel { Id = id, TabGroupId = groupId, TextContent = "First" },
            new NoteModel { Id = id, TabGroupId = groupId, TabIndex = 1, TextContent = "Second", Visible = false }
        ]);

        var loaded = storage.LoadNotes();
        Equal(2, loaded.Count);
        Equal(id, loaded[0].Id);
        Assert(loaded[1].Id != id && loaded[1].Id != Guid.Empty, "Duplicate notes still share an ID.");
        Equal("First", loaded[0].TextContent);
        Equal("Second", loaded[1].TextContent);
        Equal<Guid?>(groupId, loaded[1].TabGroupId);
        Equal(1, loaded[1].TabIndex);
        Assert(!loaded[1].Visible, "The repaired note lost its hidden state.");
        storage.SaveNotes(loaded);
        Assert(loaded.Select(note => note.Id).SequenceEqual(storage.LoadNotes().Select(note => note.Id)), "Repaired IDs changed on reload.");
    });

    private static void RetryBlockedSaves()
    {
        using var session = new TabSession(new NoteModel { TextContent = "Previously saved" });
        var path = Path.Combine(session.App.DataDirectory, "notes.json");
        var before = File.ReadAllBytes(path);
        var note = session.Notes.Single();
        session.Windows[note.Id].DocumentView.Editor.AppendText(" with an unsaved edit");

        session.Call("StartAutoSaveTimer");
        var timer = (DispatcherTimer)typeof(App).GetField("_autoSaveTimer", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(session.App)!;
        timer.Interval = TimeSpan.FromMilliseconds(50);
        var ticks = 0;
        timer.Tick += (_, _) => ticks++;
        try
        {
            using (var locked = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                PumpDispatcher(TimeSpan.FromMilliseconds(350));
                Assert(ticks > 0, "The save timer did not run while the file was locked.");
                Assert(before.SequenceEqual(File.ReadAllBytes(path)), "A failed write changed the original notes.");
                Equal(0, Directory.GetFiles(session.App.DataDirectory, "*.tmp").Length);
                Assert(note.TextContent.Contains("unsaved edit"), "A failed write lost an edit from memory.");
            }

            PumpDispatcher(TimeSpan.FromMilliseconds(350));
            Equal(note.TextContent, session.Storage.LoadNotes().Single().TextContent);
        }
        finally { timer.Stop(); }

        var settingsPath = Path.Combine(session.App.DataDirectory, "settings.json");
        session.Windows[note.Id].DocumentView.Editor.AppendText(" while settings are locked");
        using (var locked = new FileStream(settingsPath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            session.Call("SaveAll");
            Equal(note.TextContent, session.Storage.LoadNotes().Single().TextContent);
            Equal(0, Directory.GetFiles(session.App.DataDirectory, "*.tmp").Length);
        }
    }
}
