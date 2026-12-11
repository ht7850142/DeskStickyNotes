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
    // Opt-in on an interactive Windows desktop. Only the two disposable note windows
    // and the blank drop target receive input; the regular CI suite never moves the pointer.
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
            left.Activate();
            DragBetween((FrameworkElement)left.FindName("TabMenuButton"), (FrameworkElement)right.FindName("NoteHeader"));
            Assert(session.Windows.Values.Distinct().Count() == 1 && right.ViewModel == alpha, "Dragging a standalone note did not join the destination.");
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
            background.Show();
            right.Activate();
            DragBetween(Tab(third), (FrameworkElement)background, cancel: true);
            Assert(session.Windows[third.Id] == right, "Escape detached a cancelled drag.");
            DragBetween(Tab(third), (FrameworkElement)background);
            Assert(session.Windows[third.Id] != right && session.Windows[third.Id].IsVisible && right.IsVisible, "Dropping outside did not detach the tab.");
            Console.WriteLine("PASS Native mouse dock, reorder, cancel and tear-off; Ctrl+T, Ctrl+Tab and Ctrl+Shift+Tab.");
            return 0;
        }
        finally { background.Close(); Forms.Cursor.Position = previousPointer; }
    }

    private static void DragBetween(FrameworkElement from, FrameworkElement to, double targetFraction = 0.5, bool cancel = false)
    {
        from.UpdateLayout();
        to.UpdateLayout();
        var start = from.PointToScreen(new Point(from.ActualWidth / 2, from.ActualHeight / 2));
        var end = to.PointToScreen(new Point(to.ActualWidth * targetFraction, to.ActualHeight / 2));
        static System.Drawing.Point Pixel(Point p) => new((int)Math.Round(p.X), (int)Math.Round(p.Y));
        foreach (var point in new[] { start, end })
        {
            GetWindowThreadProcessId(WindowFromPoint(Pixel(point)), out var process);
            Assert(process == Environment.ProcessId, "Another app covers the test surface.");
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
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out int process);
    [DllImport("user32.dll")] private static extern void mouse_event(uint flags, uint x, uint y, uint data, UIntPtr extra);
    [DllImport("user32.dll")] private static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);
}
