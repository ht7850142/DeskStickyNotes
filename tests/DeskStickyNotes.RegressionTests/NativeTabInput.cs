using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using DeskStickyNotes.Models;
using DeskStickyNotes.Views;
using Point = System.Windows.Point;
using TabControl = System.Windows.Controls.TabControl;
using Forms = System.Windows.Forms;

internal static partial class Program
{
    // Opt-in on an interactive Windows desktop. Input stays on disposable sample windows.
    private static int NativeTabInput()
    {
        var work = SystemParameters.WorkArea;
        var previousPointer = Forms.Cursor.Position;
        using var session = new TabSession(
            new NoteModel { Title = "Alpha", X = work.Left + 20, Y = work.Top + 40, Width = 335, Topmost = true },
            new NoteModel { Title = "Beta", X = work.Right - 430, Y = work.Top + 40, Width = 400, Topmost = true });
        var (alpha, beta) = (session.Notes[0], session.Notes[1]);
        var left = session.Windows[alpha.Id];
        var right = session.Windows[beta.Id];
        var background = new Window { Title = "Tab drop test", Left = left.Left, Top = left.Top, Width = 300, Height = 190, ShowInTaskbar = false, Topmost = true };
        try
        {
            var origin = new Point(left.Left, left.Top);
            var destination = new Point(right.Left, right.Top);
            var title = (FrameworkElement)left.FindName("NoteTitleText");
            var cue = (FrameworkElement)right.FindName("TabDropCue");
            var offeredMerge = false;
            cue.IsVisibleChanged += (_, _) => offeredMerge |= cue.IsVisible;
            background.Left = right.Left;
            background.Top = right.Top;
            background.Show();
            left.Activate();
            DragBetween(title, background);
            Assert(session.Windows.Values.Distinct().Count() == 2 && !offeredMerge && Math.Abs(left.Left - origin.X) > 20,
                "A regular window move grouped a note through a covering window or failed to move it.");
            left.Left = origin.X;
            left.Top = origin.Y;
            background.Hide();
            right.Left = origin.X;
            right.Top = origin.Y;
            left.Activate();
            DragBetween(title, (FrameworkElement)left.FindName("NoteHeader"), targetFraction: 0.55);
            Assert(session.Windows.Values.Distinct().Count() == 2 && !offeredMerge, "Moving two already overlapping notes slightly merged them.");
            right.Left = destination.X;
            right.Top = destination.Y;
            left.Left = origin.X;
            left.Top = origin.Y;
            DragBetween(title, right.DocumentView.Editor, cancel: true);
            Assert(offeredMerge && !cue.IsVisible && session.Windows.Values.Distinct().Count() == 2,
                "The title drag did not preview a merge or grouped the notes after Escape.");
            DragBetween(title, right.DocumentView.Editor);
            Assert(session.Windows.Values.Distinct().Count() == 1 && right.ViewModel == alpha, "Dragging the note title onto another note did not merge them.");
            Equal(destination, new Point(right.Left, right.Top));
            Assert(right.IsActive && right.DocumentView.Editor.IsKeyboardFocusWithin, "Dropped note did not receive keyboard focus.");
            void Press(params byte[] keys)
            {
                Assert(right.IsActive, "The test note lost foreground keyboard focus.");
                var input = Task.Run(() =>
                {
                    foreach (var key in keys) { keybd_event(key, 0, 0, UIntPtr.Zero); Thread.Sleep(45); }
                    foreach (var key in keys.Reverse()) { keybd_event(key, 0, 2, UIntPtr.Zero); Thread.Sleep(30); }
                });
                while (!input.IsCompleted) PumpDispatcher(TimeSpan.FromMilliseconds(25));
                input.GetAwaiter().GetResult();
                PumpDispatcher(TimeSpan.FromMilliseconds(80));
            }
            Press(0x11, 0x54);
            var third = session.Notes.Last();
            Assert(session.Notes.Count == 3 && right.ViewModel == third, "Ctrl+T did not create a tab.");
            Press(0x11, 0x09);
            Assert(beta == right.ViewModel, $"Ctrl+Tab selected {right.ViewModel.TabLabel} from {third.TabLabel}. Order: {string.Join(", ", ((TabControl)right.FindName("NoteTabs")).Items.Cast<DeskStickyNotes.ViewModels.NoteViewModel>().Select(n => n.TabLabel))}. Focus: {System.Windows.Input.Keyboard.FocusedElement}.");
            Press(0x11, 0x10, 0x09);
            Equal(third, right.ViewModel);
            var tabs = (TabControl)right.FindName("NoteTabs");
            TabItem Tab(object note) => (TabItem)tabs.ItemContainerGenerator.ContainerFromItem(note);
            DragBetween(Tab(third), Tab(beta), targetFraction: 0.15);
            Assert(tabs.Items[0] == third && right.ViewModel == third, "Dragging a tab did not reorder it.");
            background.Left = origin.X;
            background.Top = origin.Y;
            background.Show();
            right.Activate();
            DragBetween(Tab(third), (FrameworkElement)background, cancel: true);
            Assert(session.Windows[third.Id] == right, "Escape detached a cancelled drag.");
            DragBetween(Tab(third), (FrameworkElement)background);
            Assert(session.Windows[third.Id] != right && session.Windows[third.Id].IsVisible && right.IsVisible, "Dropping outside did not detach the tab.");
            var detached = session.Windows[third.Id];
            background.Hide();
            DragBetween((FrameworkElement)detached.FindName("NoteTitleText"), Tab(beta), targetFraction: 0.2);
            Assert(session.Windows[third.Id] == right && tabs.Items[0] == third,
                $"Title drop before Beta: merged={session.Windows[third.Id] == right}, tabs={string.Join(", ", tabs.Items.Cast<DeskStickyNotes.ViewModels.NoteViewModel>().Select(n => n.TabLabel))}.");
            background.Show();
            DragBetween((FrameworkElement)right.FindName("NoteTitleText"), background);
            Assert(session.Windows[third.Id] != right && tabs.Items.Count == 2, "Dragging the selected note title moved the entire group.");

            VerifyTextDrop(background, right);
            Equal(2, tabs.Items.Count);
            Console.WriteLine("PASS Title drag to move, preview, cancel, merge and insert; tab reorder and tear-off; selected text drop; tab shortcuts.");
            return 0;
        }
        finally { background.Close(); Forms.Cursor.Position = previousPointer; }
    }

    private static int NativeTextDropInput()
    {
        var work = SystemParameters.WorkArea;
        var previousPointer = Forms.Cursor.Position;
        using var session = new TabSession(
            new NoteModel { TextContent = "Existing note content", X = work.Right - 400, Y = work.Top + 40, Topmost = true });
        var source = new Window { Left = work.Left + 20, Top = work.Top + 40, Width = 300, Height = 190, ShowInTaskbar = false, Topmost = true };
        try
        {
            source.Show();
            VerifyTextDrop(source, session.Windows.Values.Single());
            Console.WriteLine("PASS A native text drop preserves the old text, clears the selection, and positions the caret.");
            return 0;
        }
        finally { source.Close(); Forms.Cursor.Position = previousPointer; }
    }

    private static void VerifyTextDrop(Window sourceWindow, NoteWindow target)
    {
        const string excerpt = "拖入正文的选中文字";
        var source = new System.Windows.Controls.TextBox
        {
            Text = excerpt, IsReadOnly = true, TextAlignment = TextAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        sourceWindow.Content = source;
        sourceWindow.Activate();
        source.Focus();
        source.SelectAll();
        // A browser offers its selection to OLE as a copy.
        source.PreviewMouseLeftButtonDown += (_, e) => e.Handled = true;
        var copied = false;
        source.PreviewMouseMove += (_, e) =>
        {
            if (e.LeftButton != System.Windows.Input.MouseButtonState.Pressed || source.SelectionLength == 0) return;
            var data = new System.Windows.DataObject(System.Windows.DataFormats.UnicodeText, source.SelectedText);
            copied = System.Windows.DragDrop.DoDragDrop(source, data, System.Windows.DragDropEffects.Copy) == System.Windows.DragDropEffects.Copy;
            e.Handled = true;
        };

        var editor = target.DocumentView.Editor;
        if (target.ViewModel.TextContent.Length == 0) editor.AppendText("Existing note content");
        var originalText = target.ViewModel.TextContent;
        editor.Selection.Select(editor.Document.ContentStart, editor.Document.ContentEnd);
        Assert(!editor.Selection.IsEmpty, "The text-drop test needs an existing target selection.");
        DragBetween(source, editor);
        Assert(copied && target.ViewModel.TextContent.Contains(excerpt) && source.Text == excerpt,
            "Selected text was not copied into the note.");
        Assert(editor.Selection.IsEmpty &&
               new System.Windows.Documents.TextRange(editor.Document.ContentStart, editor.CaretPosition).Text.EndsWith(excerpt),
            "Dropping text left a selection or placed the caret away from the inserted text.");
        Equal(originalText, target.ViewModel.TextContent.Replace(excerpt, ""));
        editor.Undo();
        Equal(originalText, target.ViewModel.TextContent);
    }

    private static void DragBetween(FrameworkElement from, FrameworkElement to, double targetFraction = 0.5, bool cancel = false)
    {
        from.UpdateLayout();
        to.UpdateLayout();
        var start = from.PointToScreen(new Point(from.ActualWidth / 2, from.ActualHeight / 2));
        var end = to.PointToScreen(new Point(to.ActualWidth * targetFraction, to.ActualHeight / 2));
        static System.Drawing.Point Pixel(Point p) => new((int)Math.Round(p.X), (int)Math.Round(p.Y));
        foreach (var (element, point) in new[] { (from, start), (to, end) })
        {
            var hit = WindowFromPoint(Pixel(point));
            GetWindowThreadProcessId(hit, out var process);
            var window = element as Window ?? Window.GetWindow(element);
            Assert(process == Environment.ProcessId && GetAncestor(hit, 2) == new System.Windows.Interop.WindowInteropHelper(window).Handle,
                $"Another window covers the test surface {element.Name} in {window.Title}.");
        }
        var gesture = Task.Run(() =>
        {
            Forms.Cursor.Position = Pixel(start);
            Thread.Sleep(80);
            mouse_event(0x0002, 0, 0, 0, UIntPtr.Zero);
            try
            {
                // Cross the native drag threshold while still on the source control.
                Forms.Cursor.Position = Pixel(start + new Vector(-7, 0));
                Thread.Sleep(100);
                for (var step = 1; step <= 14; step++)
                {
                    Forms.Cursor.Position = Pixel(start + (end - start) * (step / 14.0));
                    Thread.Sleep(16);
                }
                if (cancel)
                {
                    keybd_event(0x1B, 0, 0, UIntPtr.Zero);
                    keybd_event(0x1B, 0, 2, UIntPtr.Zero);
                    Thread.Sleep(80);
                }
            }
            finally { mouse_event(0x0004, 0, 0, 0, UIntPtr.Zero); }
        });
        while (!gesture.IsCompleted) PumpDispatcher(TimeSpan.FromMilliseconds(30));
        gesture.GetAwaiter().GetResult();
        PumpDispatcher(TimeSpan.FromMilliseconds(120));
    }

    [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(System.Drawing.Point point);
    [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out int process);
    [DllImport("user32.dll")] private static extern void mouse_event(uint flags, uint x, uint y, uint data, UIntPtr extra);
    [DllImport("user32.dll")] private static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);
}
