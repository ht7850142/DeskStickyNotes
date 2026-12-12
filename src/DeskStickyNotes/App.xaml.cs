using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using DeskStickyNotes.Models;
using DeskStickyNotes.Services;
using DeskStickyNotes.ViewModels;
using DeskStickyNotes.Views;

namespace DeskStickyNotes;

public partial class App : System.Windows.Application
{
    private readonly NoteStorageService _storageService;
    private readonly StartupService _startupService = new();
    private readonly ObservableCollection<NoteViewModel> _notes = new();
    private readonly Dictionary<Guid, NoteWindow> _noteWindows = new();
    private Mutex? _singleInstanceMutex;
    private bool _ownsSingleInstanceMutex;
    private bool _isDuplicateInstance;
    private TrayService? _trayService;
    private SettingsWindow? _settingsWindow;
    private DispatcherTimer? _autoSaveTimer;
    private AppSettings _settings = new();
    private bool _storageLoaded;
    private bool _saveFailed;
    private GlobalHotkeyService? _hotkeys;
    private Guid? _lastActivatedNoteId;
    private readonly DesktopNoteRecoveryService _desktopRecovery = new(NoteWindow.IsShellDesktopForeground);

    public App() : this(new NoteStorageService()) { }
    internal App(NoteStorageService storageService) => _storageService = storageService;

    internal static new App Current => (App)System.Windows.Application.Current;

    internal bool IsExitRequested { get; private set; }

    internal bool KeepNotesVisibleAfterShowDesktop => _settings.KeepNotesVisibleAfterShowDesktop;

    internal void RequestDesktopRecovery() => _desktopRecovery.RequestRecovery();

    protected override void OnStartup(StartupEventArgs e)
    {
        _singleInstanceMutex = new Mutex(initiallyOwned: true, "Local\\DeskStickyNotes.SingleInstance", out var isFirstInstance);
        if (!isFirstInstance)
        {
            _isDuplicateInstance = true;
            Shutdown();
            return;
        }

        _ownsSingleInstanceMutex = true;
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        if (!LoadState())
        {
            Shutdown(1);
            return;
        }

        _trayService = new TrayService(
            () => Dispatcher.Invoke(CreateNote),
            () => Dispatcher.Invoke(ShowAllNotes),
            () => Dispatcher.Invoke(HideAllNotes),
            () => Dispatcher.Invoke(ShowSettingsWindow),
            () => Dispatcher.Invoke(ExitApplication),
            () => Dispatcher.Invoke(GetTrayNotes),
            (id, visible) => Dispatcher.Invoke(() => SetNoteVisibility(id, visible)),
            (id, pinned) => Dispatcher.Invoke(() => SetNotePinned(id, pinned)),
            pinned => Dispatcher.Invoke(() => SetAllNotesPinned(pinned)),
            () => _settings);
        _trayService.Show();

        _hotkeys = new GlobalHotkeyService(HandleGlobalHotkey);
        if (!_hotkeys.TryInitialize(_settings, out var failure))
            _trayService.ShowWarning(failure!.ToUserMessage());

        StartAutoSaveTimer();

        RestoreVisibleWindows();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_isDuplicateInstance)
        {
            _singleInstanceMutex?.Dispose();
            base.OnExit(e);
            return;
        }

        IsExitRequested = true;
        _autoSaveTimer?.Stop();
        _desktopRecovery.Dispose();
        _hotkeys?.Dispose();
        if (_storageLoaded)
        {
            foreach (var editor in _editors.Values) editor.PruneDetachedTextClips();
            SaveAll();
        }
        _trayService?.Dispose();
        if (_ownsSingleInstanceMutex)
        {
            _singleInstanceMutex?.ReleaseMutex();
        }

        _singleInstanceMutex?.Dispose();
        base.OnExit(e);
    }

    private bool LoadState()
    {
        string? settingsBackup;
        string? notesBackup;
        try
        {
            _settings = _storageService.LoadSettings(out settingsBackup);
            notesBackup = LoadNotes();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Trace.TraceWarning("DeskStickyNotes could not read local storage: {0}", error.Message);
            LocalizationService.ApplyLanguage(_settings.Language);
            PromptWindow.ShowMessage(null, LocalizationService.Get("StorageReadFailedTitle"),
                $"{LocalizationService.Get("StorageReadFailed")}\n\n{error.Message}");
            return false;
        }
        _storageLoaded = true;
        LocalizationService.ApplyLanguage(_settings.Language);

        if (_settings.StartWithWindows && !_startupService.IsEnabled())
        {
            _startupService.SetEnabled(true);
        }

        _settings.StartWithWindows = _startupService.IsEnabled();
        var backups = new[] { notesBackup, settingsBackup }.OfType<string>().ToArray();
        if (backups.Length > 0)
        {
            PromptWindow.ShowMessage(null, LocalizationService.Get("StorageRecoveryTitle"),
                $"{LocalizationService.Get("StorageRecoveryBody")}\n\n{string.Join(Environment.NewLine, backups)}");
        }
        return true;
    }

    private string? LoadNotes()
    {
        var storedNotes = _storageService.LoadNotes(out var backupPath);
        foreach (var noteModel in storedNotes)
        {
            _notes.Add(CreateViewModel(noteModel));
        }

        if (_notes.Count == 0)
        {
            _notes.Add(CreateViewModel(CreateDefaultNote()));
        }
        return backupPath;
    }

    private NoteViewModel CreateViewModel(NoteModel model)
    {
        var viewModel = new NoteViewModel(model, _settings.DefaultFontSize) { NoteNumber = ++_nextNoteNumber };
        viewModel.NewNoteRequested += (_, _) => CreateNote();
        viewModel.HideRequested += (_, _) => HideNote(viewModel);
        viewModel.DeleteRequested += (_, _) => DeleteNote(viewModel);
        return viewModel;
    }

    private NoteModel CreateDefaultNote()
    {
        var workArea = SystemParameters.WorkArea;
        var offset = (_notes.Count % 8) * 24;

        return new NoteModel
        {
            Id = Guid.NewGuid(),
            TextContent = "",
            X = workArea.Left + 96 + offset,
            Y = workArea.Top + 96 + offset,
            Width = NoteModel.DefaultWidth,
            Height = NoteModel.DefaultHeight,
            Color = NotePalette.Normalize(_settings.DefaultColor),
            Topmost = _settings.DefaultTopmost,
            Visible = true,
            UpdatedAt = DateTimeOffset.UtcNow
        };
    }

    private void CreateNote()
    {
        var viewModel = CreateViewModel(CreateDefaultNote());
        _notes.Add(viewModel);
        ShowNoteWindow(viewModel, activate: true);
        SaveAll();
    }

    private bool CanUseGlobalHotkey() => !IsExitRequested && _noteWindows.Values.All(window => window.IsEnabled);

    private void HandleGlobalHotkey(HotkeyAction action)
    {
        if (!CanUseGlobalHotkey()) return;
        switch (action)
        {
            case HotkeyAction.NewNote: CreateNoteFromHotkey(); break;
            case HotkeyAction.NextNote: CycleNotes(); break;
            case HotkeyAction.PinNote: PinCurrentNote(); break;
            case HotkeyAction.PinAll: SetAllNotesPinned(!AllNotesPinned); break;
        }
    }

    internal string PinNoteShortcut => _settings.PinNoteHotkey;
    internal string PinAllShortcut => _settings.PinAllHotkey;
    internal bool AllNotesPinned => _notes.Count > 0 && _notes.All(note => note.Topmost);

    private void PinCurrentNote()
    {
        var note = _notes.FirstOrDefault(item => item.Id == _lastActivatedNoteId)
            ?? _notes.FirstOrDefault(item => item.Visible && _noteWindows.TryGetValue(item.Id, out var host) && host.ViewModel == item)
            ?? _notes.FirstOrDefault(item => item.Visible) ?? _notes.FirstOrDefault();
        if (note is null)
        {
            CreateNote();
            note = _notes[^1];
            SetNotePinned(note.Id, true);
            return;
        }

        // From another app, recall the last note ready to type, even if it was already pinned.
        var editing = _noteWindows.TryGetValue(note.Id, out var window) && window.IsActive
            && window.ViewModel == note && window.IsVisible && window.WindowState != WindowState.Minimized && !window.IsCollapsedToIcon;
        SetNotePinned(note.Id, !editing || !note.Topmost);
    }

    private void SetNotePinned(Guid id, bool pinned)
    {
        var note = _notes.FirstOrDefault(item => item.Id == id);
        if (note is null) return;
        note.Topmost = pinned;
        if (pinned)
        {
            ShowNoteWindow(note, activate: true);
            _noteWindows[id].RevealForShortcut(abovePinnedPeer: false);
        }
        SaveAll();
    }

    internal void SetAllNotesPinned(bool pinned)
    {
        var last = _lastActivatedNoteId;
        foreach (var note in _notes) note.Topmost = pinned;
        if (pinned && last is Guid id && _noteWindows.TryGetValue(id, out var window)
            && window.IsVisible && window.WindowState != WindowState.Minimized)
            window.RaiseWithoutActivation();
        SaveAll();
    }

    private void CreateNoteFromHotkey()
    {
        if (!CanUseGlobalHotkey()) return;
        CreateNote();
        if (_notes.LastOrDefault() is { } created && _noteWindows.TryGetValue(created.Id, out var window))
            window.RevealForShortcut(_noteWindows.Values.Any(other => other != window && other.IsVisible && other.Topmost));
    }

    private void CycleNotes()
    {
        if (!CanUseGlobalHotkey()) return;
        if (_notes.Count == 0) { CreateNoteFromHotkey(); return; }
        var current = _notes.ToList().FindIndex(note => note.Id == _lastActivatedNoteId);
        var next = _notes[(current + 1) % _notes.Count];
        ShowNoteWindow(next, activate: true);
        var window = _noteWindows[next.Id];
        window.RevealForShortcut(_noteWindows.Values.Any(other => other != window && other.IsVisible && other.Topmost));
        SaveAll();
    }

    private void ShowAllNotes()
    {
        foreach (var note in _notes) note.Visible = true;
        RestoreVisibleWindows();
        _noteWindows.Values.LastOrDefault()?.Activate();
        SaveAll();
    }

    private void HideAllNotes()
    {
        foreach (var note in _notes) note.Visible = false;
        foreach (var window in _noteWindows.Values.Distinct()) window.HideFromDesktop();
        SaveAll();
    }

    private IReadOnlyList<TrayNote> GetTrayNotes()
    {
        return _notes.Select(note =>
        {
            if (!note.Visible || !_noteWindows.TryGetValue(note.Id, out var window)
                || !window.IsVisible || window.WindowState == WindowState.Minimized)
                return new TrayNote(note.Id, note.Title, false, note.Topmost);

            var selected = window.ViewModel == note;
            return new TrayNote(note.Id, note.Title, selected, note.Topmost)
            {
                IsInactiveTab = !selected && !window.IsCollapsedToIcon
            };
        }).ToList();
    }

    private void SetNoteVisibility(Guid id, bool visible)
    {
        var note = _notes.FirstOrDefault(item => item.Id == id);
        if (note is null) return;
        if (visible)
        {
            ShowNoteWindow(note, activate: true);
        }
        else
        {
            note.Visible = false;
            if (_noteWindows.TryGetValue(id, out var window))
            {
                var tabs = TabsOf(note);
                var next = SelectedVisible(tabs);
                if (next is null) window.HideFromDesktop();
                else PresentTab(window, tabs, next);
            }
        }
        SaveAll();
    }

    private void ShowNoteWindow(NoteViewModel note, bool activate)
    {
        var tabs = TabsOf(note);
        note.Visible = true;
        var window = tabs.Select(tab => _noteWindows.GetValueOrDefault(tab.Id)).FirstOrDefault(host => host is not null);
        if (window is null)
        {
            window = new NoteWindow(note, EditorFor(note));
            window.SourceInitialized += (_, _) => _desktopRecovery.Register(window);
            window.Activated += (_, _) =>
            {
                _lastActivatedNoteId = window.ViewModel.Id;
                _desktopRecovery.NoteActivated(window);
            };
            window.Closed += (_, _) =>
            {
                _desktopRecovery.Unregister(window);
                foreach (var id in _noteWindows.Where(entry => entry.Value == window).Select(entry => entry.Key).ToArray())
                    _noteWindows.Remove(id);
            };
        }
        PresentTab(window, tabs, note);

        if (!window.IsVisible)
        {
            window.Show();
        }

        if (window.WindowState == WindowState.Minimized)
        {
            window.WindowState = WindowState.Normal;
        }

        if (activate)
        {
            _lastActivatedNoteId = note.Id;
            window.Activate();
            window.FocusNoteContent();
        }
    }

    private void HideNote(NoteViewModel note)
    {
        if (_noteWindows.TryGetValue(note.Id, out var window))
        {
            note.Visible = true;
            window.MinimizeToTaskbar();
        }

        SaveAll();
    }

    private void DeleteNote(NoteViewModel note)
    {
        if (!IsEmptyNote(note))
        {
            _noteWindows.TryGetValue(note.Id, out var owner);
            var prompt = new PromptWindow(owner, LocalizationService.Get("DeleteConfirmText"), note.TabLabel, confirmDelete: true);
            if (prompt.ShowDialog() != true)
            {
                return;
            }
        }

        RemoveFromWindow(note);
        if (_editors.Remove(note.Id, out var discarded)) discarded.Discard();
        _notes.Remove(note);
        SaveAll();
    }

    private static bool IsEmptyNote(NoteViewModel note)
    {
        return !note.HasContent;
    }

    private void ShowSettingsWindow()
    {
        if (_settingsWindow is { IsVisible: true })
        {
            _settingsWindow.Activate();
            return;
        }

        var viewModel = new SettingsViewModel(_settings.Clone(), ApplySettings, settings =>
            _hotkeys is null || _hotkeys.TryApply(settings, out var failure)
                ? null : failure!.ToUserMessage());
        _settingsWindow = new SettingsWindow(viewModel, SetHotkeyCapture);
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
        _settingsWindow.Activate();
    }

    private void SetHotkeyCapture(bool capturing)
    {
        if (IsExitRequested || _hotkeys is null) return;
        if (capturing) _hotkeys.Suspend();
        else if (!_hotkeys.Resume(out var failure)) _trayService?.ShowWarning(failure!.ToUserMessage());
    }

    private void ApplySettings(AppSettings settings)
    {
        settings.Language = LocalizationService.NormalizeLanguage(settings.Language);
        settings.DefaultColor = NotePalette.Normalize(settings.DefaultColor);
        settings.DefaultFontSize = Math.Clamp(settings.DefaultFontSize, 10, 28);
        settings.AutoSaveIntervalSeconds = Math.Clamp(settings.AutoSaveIntervalSeconds, 1, 60);

        _settings = settings;
        LocalizationService.ApplyLanguage(_settings.Language);
        _startupService.SetEnabled(_settings.StartWithWindows);

        foreach (var note in _notes)
        {
            note.FontSize = _settings.DefaultFontSize;
        }

        StartAutoSaveTimer();
        foreach (var note in _notes) note.RefreshTabLabel();
        _trayService?.RefreshText();
        SaveAll();
    }

    private void StartAutoSaveTimer()
    {
        _autoSaveTimer?.Stop();
        _autoSaveTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(_settings.AutoSaveIntervalSeconds)
        };
        _autoSaveTimer.Tick += (_, _) => SaveAll();
        _autoSaveTimer.Start();
    }

    private bool SaveAll()
    {
        foreach (var note in _notes)
            if (note.ToModel().TabGroupId.HasValue && _noteWindows.TryGetValue(note.Id, out var window) && window.ViewModel != note)
                note.CopyWindowBoundsFrom(window.ViewModel);
        var notesSaved = TrySave(() => _storageService.SaveNotes(_notes.Select(note => note.ToModel())));
        var settingsSaved = TrySave(() => _storageService.SaveSettings(_settings));
        var saved = notesSaved && settingsSaved;
        if (!saved && !_saveFailed)
            _trayService?.ShowWarning(LocalizationService.Get("StorageSaveFailed"));
        _saveFailed = !saved;
        return saved;
    }

    private static bool TrySave(Action write)
    {
        try
        {
            write();
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Trace.TraceWarning("DeskStickyNotes could not save local data: {0}", error.Message);
            return false;
        }
    }

    private void ExitApplication()
    {
        if (IsExitRequested)
        {
            return;
        }

        if (!SaveAll())
        {
            PromptWindow.ShowMessage(_settingsWindow, LocalizationService.Get("StorageSaveFailedTitle"),
                LocalizationService.Get("StorageSaveFailed"));
            return;
        }
        IsExitRequested = true;

        foreach (var window in _noteWindows.Values.Distinct().ToList())
        {
            window.CloseForApplication();
        }

        _trayService?.Dispose();
        Shutdown();
    }
}
