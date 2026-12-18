using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DeskStickyNotes;
using DeskStickyNotes.Models;
using DeskStickyNotes.Services;
using DeskStickyNotes.ViewModels;
using DeskStickyNotes.Views;
using Button = System.Windows.Controls.Button;
using TabControl = System.Windows.Controls.TabControl;

internal static partial class Program
{
    private sealed class TabSession : IDisposable
    {
        public readonly RegressionApp App = System.Windows.Application.Current as RegressionApp ?? new RegressionApp();
        public readonly ObservableCollection<NoteViewModel> Notes;
        public readonly Dictionary<Guid, NoteWindow> Windows;
        public readonly NoteStorageService Storage;

        public TabSession(params NoteModel[] seed)
        {
            Notes = Field<ObservableCollection<NoteViewModel>>("_notes");
            Windows = Field<Dictionary<Guid, NoteWindow>>("_noteWindows");
            Storage = new NoteStorageService(App.DataDirectory);
            ClearSession();
            Storage.SaveNotes(seed);
            Reload();
        }

        private T Field<T>(string name) => (T)typeof(App).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(App)!;
        public void Call(string method, params object[] args) =>
            typeof(App).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(App, args);
        public IReadOnlyList<TrayNote> TrayNotes() =>
            (IReadOnlyList<TrayNote>)typeof(App).GetMethod("GetTrayNotes", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(App, null)!;

        private void ClearSession()
        {
            foreach (var window in Windows.Values.Distinct().ToArray()) window.CloseForApplication();
            Assert(Windows.Count == 0, "Closed tab hosts remained registered.");
            Notes.Clear();
            Field<Dictionary<Guid, NoteEditorView>>("_editors").Clear();
        }

        public void Reload()
        {
            ClearSession();
            Call("LoadNotes");
            Call("RestoreVisibleWindows");
        }

        public void Dispose()
        {
            ClearSession();
            if (Directory.Exists(App.DataDirectory)) Directory.Delete(App.DataDirectory, recursive: true);
        }
    }

    private static MenuItem OpenTabAction(NoteWindow window, string key)
    {
        var button = (Button)window.FindName("TabMenuButton");
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert(button.ContextMenu.IsOpen, "The tab menu button did not open its menu.");
        var item = button.ContextMenu.Items.OfType<MenuItem>().Single(i => Equals(i.Header, LocalizationService.Get(key)));
        button.ContextMenu.IsOpen = false;
        return item;
    }

    private static void TabWindowActions()
    {
        using var session = new TabSession(
            new NoteModel { Title = "Work", TextContent = "First note", X = 60, Y = 70, Width = 390 },
            new NoteModel { Title = "Reading", TextContent = "Second note", X = 510, Y = 180, Width = 440, Topmost = true });
        var (first, second) = (session.Notes[0], session.Notes[1]);
        var firstWindow = session.Windows[first.Id];
        var secondWindow = session.Windows[second.Id];
        var handle = new WindowInteropHelper(secondWindow).Handle;
        var firstEditor = firstWindow.DocumentView.Editor;
        var secondEditor = secondWindow.DocumentView.Editor;
        firstEditor.AppendText(" saved edit");
        var end = firstEditor.Document.ContentEnd.GetInsertionPosition(LogicalDirection.Backward);
        firstEditor.Selection.Select(end.GetPositionAtOffset(-4)!, end);
        var selection = firstEditor.Selection.Text;
        var windowPosition = new System.Windows.Point(secondWindow.Left, secondWindow.Top);
        var move = OpenTabAction(firstWindow, "MoveTabTo");
        move.Items.OfType<MenuItem>().Single().RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Assert(session.Windows.Values.Distinct().Single() == secondWindow && !firstWindow.IsVisible, "Merging left a second note window visible.");
        Equal(handle, new WindowInteropHelper(secondWindow).Handle);
        Equal(first, secondWindow.ViewModel);
        Equal(firstEditor, secondWindow.DocumentView.Editor);
        Equal(selection, firstEditor.Selection.Text);
        Equal(windowPosition, new System.Windows.Point(secondWindow.Left, secondWindow.Top));

        var tray = session.TrayNotes();
        Assert(tray.Single(note => note.Id == first.Id) is { Visible: true, IsInactiveTab: false }, "The active tab is missing its visibility mark.");
        Assert(tray.Single(note => note.Id == second.Id) is { Visible: false, IsInactiveTab: true }, "The tray treated an inactive tab as hidden.");

        var tabs = (TabControl)secondWindow.FindName("NoteTabs");
        secondWindow.UpdateLayout();
        var peer = UIElementAutomationPeer.CreatePeerForElement(tabs);
        var other = peer.GetChildren().First(child => child.GetName() == second.TabLabel);
        ((ISelectionItemProvider)other.GetPattern(PatternInterface.SelectionItem)).Select();
        Equal(secondEditor, secondWindow.DocumentView.Editor);
        Equal(second, secondWindow.ViewModel);
        Assert(secondWindow.Topmost, "Selecting a pinned tab lost its pin.");
        tabs.SelectedItem = first;
        Assert(!secondWindow.Topmost && second.Topmost, "Tab selection overwrote per-note pinning.");
        Assert(firstEditor.CanUndo, "Switching windows and tabs lost undo history.");
        firstEditor.Undo();
        Equal("First note", first.TextContent);
        Equal("Second note", second.TextContent);
        firstEditor.Redo();
        Assert(first.TextContent.Contains("saved edit"), "Redo crossed tabs.");

        OpenTabAction(secondWindow, "NewTab").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        var third = session.Notes.Last();
        Equal(third, secondWindow.ViewModel);
        secondWindow.DocumentView.Editor.AppendText("A third note");
        Equal("A third note", third.TabLabel);
        Equal(3, tabs.Items.Count);
        session.App.MoveTab(third, second, before: true);
        Assert(tabs.Items.Cast<NoteViewModel>().SequenceEqual(new[] { third, second, first }), "Reordering changed the wrong tab.");
        OpenTabAction(secondWindow, "DetachTab").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        var detached = session.Windows[third.Id];
        Assert(detached != secondWindow && detached.IsVisible && secondWindow.IsVisible, "Detach did not open an independent window.");
        Equal(Visibility.Collapsed, ((FrameworkElement)detached.FindName("TabStrip")).Visibility);
        Equal(2, tabs.Items.Count);
        Assert(third.ToModel().TabGroupId is null && Math.Abs(detached.Left - secondWindow.Left) > 5,
            "The detached tab is still grouped or directly covers the source.");
        session.App.CreateTab(third);
        var empty = session.Notes.Last();
        DeleteFromTabMenu(detached, empty, confirm: true);
        Assert(!session.Notes.Contains(empty) && detached.ViewModel == third && third.ToModel().TabGroupId is null,
            "Deleting an empty tab closed the wrong note.");
    }

    private static void TabDeleteConfirmation()
    {
        var group = Guid.NewGuid();
        using var session = new TabSession(
            new NoteModel { Title = "Keep", TextContent = "Still here", TabGroupId = group, IsSelectedTab = true },
            new NoteModel { Title = "Draft", TextContent = "Discard me", TabGroupId = group, TabIndex = 1 },
            new NoteModel { TabGroupId = group, TabIndex = 2 });
        var (first, draft, empty) = (session.Notes[0], session.Notes[1], session.Notes[2]);
        var host = session.Windows[first.Id];
        DeleteFromTabMenu(host, empty, confirm: false);
        DeleteFromTabMenu(host, draft, confirm: false);
        Equal(3, session.Notes.Count);
        Equal("Discard me", session.Storage.LoadNotes().Single(note => note.Id == draft.Id).TextContent);

        session.App.SelectTab(first);
        DeleteFromTabMenu(host, draft, confirm: true);
        Equal(empty, host.ViewModel);
        Assert(!session.Windows.ContainsKey(draft.Id) && session.Notes.SequenceEqual(new[] { first, empty }),
            "The right-clicked tab was not the only note removed.");
        session.Reload();
        Equal(2, session.Notes.Count);
        Equal("Still here", session.Notes.Single(note => note.Id == first.Id).TextContent);
        Equal(empty.Id, session.Windows[first.Id].ViewModel.Id);
    }

    private static void DetachFromHiddenGroup()
    {
        var group = Guid.NewGuid();
        using var session = new TabSession(
            new NoteModel { Title = "Hidden first", TabGroupId = group, Visible = false, TextContent = "Original text" },
            new NoteModel { Title = "Hidden second", TabGroupId = group, TabIndex = 1, Visible = false });
        var (first, second) = (session.Notes[0], session.Notes[1]);
        Equal(0, session.Windows.Count);
        Assert(session.TrayNotes().All(note => !note.Visible && !note.IsInactiveTab), "Hidden notes were flagged as open tabs.");

        session.App.DetachTab(first);
        Assert(session.Windows[first.Id].IsVisible && first.ToModel().TabGroupId is null, "Detaching did not open a new window.");
        Assert(!second.Visible && !session.Windows.ContainsKey(second.Id), "Detaching reopened another hidden note.");
        Equal("Original text", session.Storage.LoadNotes().Single(note => note.Id == first.Id).TextContent);
    }

    private static void SavedTabWorkspace()
    {
        using var session = new TabSession(new NoteModel { Title = "One" }, new NoteModel { Title = "Two" }, new NoteModel { Title = "Independent" });
        var (one, two, independent) = (session.Notes[0], session.Notes[1], session.Notes[2]);
        session.App.MoveTab(two, one, before: true);
        session.App.CreateTab(two);
        var three = session.Notes.Last();
        var window = session.Windows[three.Id];
        window.DocumentView.Editor.Document.Blocks.Clear();
        window.DocumentView.Editor.Document.Blocks.Add(new Paragraph(new Bold(new Run("formatted"))));
        window.Left += 40;
        window.Top += 25;
        window.Width = 510;
        window.UpdateLayout();
        session.Call("SetNoteVisibility", two.Id, false);
        session.App.SelectTab(three);
        var restart = new ProcessStartInfo(Path.ChangeExtension(typeof(Program).Assembly.Location, ".exe"))
        {
            UseShellExecute = false, CreateNoWindow = true
        };
        restart.ArgumentList.Add("--check-saved-tabs");
        restart.ArgumentList.Add(session.App.DataDirectory);
        using (var process = Process.Start(restart)!)
            Assert(process.WaitForExit(15000) && process.ExitCode == 0, "A fresh process failed to restore the tab workspace.");
        session.Reload();
        var restored = session.Windows[three.Id];
        Assert(session.Windows.Values.Distinct().Count() == 2 && restored != session.Windows[independent.Id], "Restoring grouped or legacy independent notes failed.");
        Equal(three.Id, restored.ViewModel.Id);
        Equal(510.0, restored.Width);
        var labels = ((TabControl)restored.FindName("NoteTabs")).Items.Cast<NoteViewModel>().Select(n => n.Id);
        Assert(labels.SequenceEqual(new[] {three.Id, one.Id}), "Hidden notes or tab order were lost on reload.");
        var text = new TextRange(restored.DocumentView.Editor.Document.ContentStart, restored.DocumentView.Editor.Document.ContentEnd);
        Assert(text.Text.Contains("formatted") && text.Start.GetNextInsertionPosition(LogicalDirection.Forward) != null, "Reload lost the rich text.");
        var paragraph = (Paragraph)restored.DocumentView.Editor.Document.Blocks.FirstBlock;
        Assert(RunsIn(paragraph).Any(run => run.FontWeight == FontWeights.Bold), "Bold formatting was lost on reload.");
        session.Call("SetNotePinned", two.Id, true);
        Equal(two.Id, restored.ViewModel.Id);
        Assert(restored.Topmost && restored.DocumentView.Editor.IsKeyboardFocusWithin,
            $"Hidden tab recall: pinned={restored.Topmost}, active={restored.IsActive}, editor visible={restored.DocumentView.Editor.IsVisible}, focus={System.Windows.Input.Keyboard.FocusedElement}.");
        session.Call("HideAllNotes");
        Assert(session.Windows.Values.All(w => !w.IsVisible), "Hide all left a grouped window on screen.");
        session.Call("ShowAllNotes");
        Assert(restored.IsVisible && session.Windows.Values.Distinct().Count() == 2 && restored.ViewModel.Id == two.Id, "Show all duplicated windows or switched the selected tab.");
        static IEnumerable<Run> DescendantRuns(Span span) => span.Inlines.OfType<Run>().Concat(span.Inlines.OfType<Span>().SelectMany(DescendantRuns));
        static IEnumerable<Run> RunsIn(Paragraph p) => p.Inlines.OfType<Run>().Concat(p.Inlines.OfType<Span>().SelectMany(DescendantRuns));
    }

    private static int CheckSavedTabWindows(string directory)
    {
        var app = new RegressionApp(directory);
        typeof(App).GetMethod("LoadNotes", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(app, null);
        typeof(App).GetMethod("RestoreVisibleWindows", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(app, null);
        var windows = app.Windows.OfType<NoteWindow>().ToArray();
        var group = windows.SingleOrDefault(window => window.ViewModel.ToModel().TabGroupId.HasValue);
        var restored = windows.Length == 2 && windows.Any(window => window.ViewModel.Title == "Independent") &&
            group is not null && group.ViewModel.TabLabel == "formatted" && group.Width == 510 &&
            ((TabControl)group.FindName("NoteTabs")).Items.Cast<NoteViewModel>().Select(note => note.TabLabel)
                .SequenceEqual(new[] { "formatted", "One" });
        foreach (var window in windows) window.CloseForApplication();
        return restored ? 0 : 1;
    }

    private static void TabOverflowAndImport()
    {
        using var session = new TabSession(new NoteModel { Title = "Original note", Width = NoteModel.MinWidth });
        var first = session.Notes[0];
        var host = session.Windows[first.Id];
        var origin = host.DocumentView;
        var last = first;
        for (var i = 1; i <= 7; i++)
        {
            session.App.CreateTab(last);
            last = host.ViewModel;
            last.Title = $"Reading list {i}";
        }
        var tabs = (TabControl)host.FindName("NoteTabs");
        void CheckVisible(NoteViewModel note)
        {
            host.UpdateLayout();
            PumpDispatcher(TimeSpan.FromMilliseconds(30));
            var scroller = (ScrollViewer)tabs.Template.FindName("TabScroller", tabs);
            var tab = (TabItem)tabs.ItemContainerGenerator.ContainerFromItem(note);
            var x = tab.TranslatePoint(new System.Windows.Point(), scroller).X;
            Assert(scroller.ScrollableWidth > 0 && x >= -1 && x + tab.ActualWidth <= scroller.ActualWidth + 1,
                $"Selected tab {note.Title} is outside the visible strip at {x} (width {scroller.ActualWidth}).");
        }
        CheckVisible(last);
        session.App.SelectTab(first);
        CheckVisible(first);

        var path = Path.Combine(session.App.DataDirectory, "meeting.txt");
        File.WriteAllText(path, "Notes from Tuesday");
        var import = typeof(NoteEditorView).GetMethod("ImportTextFilesAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var operation = host.Dispatcher.InvokeAsync(() =>
        {
            var pending = (Task)import.Invoke(origin, new object?[] { new[] { path }, null })!;
            session.App.SelectTab(last);
            return pending;
        });
        var completed = operation.Task.Unwrap();
        var timer = System.Diagnostics.Stopwatch.StartNew();
        while (!completed.IsCompleted && timer.Elapsed < TimeSpan.FromSeconds(5))
            PumpDispatcher(TimeSpan.FromMilliseconds(20));
        Assert(completed.IsCompleted, "The note import did not finish.");
        completed.GetAwaiter().GetResult();
        Equal("Notes from Tuesday", first.TextClips.Single().Content);
        Assert(last.TextClips.Count == 0 && host.ViewModel == last && host.DocumentView.Editor.IsKeyboardFocusWithin,
            "The background import changed the selected note or took keyboard focus.");
        CheckVisible(last);
    }

    private static int RenderTabs(string directory)
    {
        Directory.CreateDirectory(directory);
        using var session = new TabSession(
            new NoteModel { Title = "本周计划", TextContent = "周四，和小林核对设计稿。\n\n周五下午留给发布前测试。", Width = 440, Height = 260 },
            new NoteModel { Title = "会议记录", Color = NotePalette.Green },
            new NoteModel { Title = "阅读清单", Color = NotePalette.Blue });
        LocalizationService.ApplyLanguage("zh-Hans");
        var first = session.Notes[0];
        session.App.MoveTab(session.Notes[1], first);
        session.App.MoveTab(session.Notes[2], session.Notes[1]);
        session.App.SelectTab(first);
        var host = session.Windows[first.Id];
        var root = (FrameworkElement)host.Content;
        foreach (var width in new[] {440, 300})
        {
            host.Width = width;
            host.Height = 260;
            host.UpdateLayout();
            root.Measure(new System.Windows.Size(width, 260));
            root.Arrange(new Rect(0, 0, width, 260));
            root.UpdateLayout();
            var bitmap = new RenderTargetBitmap(width * 2, 520, 192, 192, PixelFormats.Pbgra32);
            bitmap.Render(root);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(bitmap));
            using var file = File.Create(Path.Combine(directory, $"note-tabs-{width}.png"));
            png.Save(file);
        }
        return 0;
    }
}
