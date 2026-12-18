using System.IO;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using DeskStickyNotes.Models;
using DeskStickyNotes.Services;
using DeskStickyNotes.ViewModels;
using DeskStickyNotes.Views;
using Button = System.Windows.Controls.Button;
using Point = System.Windows.Point;
using TextBox = System.Windows.Controls.TextBox;

internal static partial class Program
{
    private static void PaperMenuSurfaces(string? captureDirectory, bool checkKeyboard = false)
    {
        var work = SystemParameters.WorkArea;
        using var session = new TabSession(
            new NoteModel { Title = "工作计划", TextContent = "周五发布前\n\n核对会议记录\n整理本周阅读清单", X = work.Left + 35, Y = work.Top + 40, Width = 440, Height = 270 },
            new NoteModel { Title = "会议记录", Color = NotePalette.Green },
            new NoteModel { Title = "阅读清单", Color = NotePalette.Blue });
        LocalizationService.ApplyLanguage("zh-Hans");
        var first = session.Notes[0];
        session.App.MoveTab(session.Notes[1], first);
        session.App.MoveTab(session.Notes[2], session.Notes[1]);
        session.App.SelectTab(first);
        var host = session.Windows[first.Id];
        host.UpdateLayout();
        var anchor = (Button)host.FindName("TabMenuButton");
        if (checkKeyboard) NativeMenuNavigation(host);
        anchor.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var menu = anchor.ContextMenu;
        try
        {
            menu.UpdateLayout();
            var select = menu.Items.OfType<MenuItem>().Single(item => item.InputGestureText == "Ctrl+Tab");
            select.Focus();
            select.IsSubmenuOpen = true;
            PumpDispatcher(TimeSpan.FromMilliseconds(160));
            var submenu = (Popup)select.Template.FindName("PART_Popup", select);
            var current = select.Items.OfType<MenuItem>().Single(item => item.IsChecked);
            var disabled = menu.Items.OfType<MenuItem>().Single(item => !item.IsEnabled);
            Assert(submenu.IsOpen && submenu.Child.IsVisible && PaperFrame(menu) && PaperFrame(submenu.Child), "A tab menu opened with a different surface.");
            Assert(((FrameworkElement)current.Template.FindName("Check", current)).IsVisible, "The current tab is missing its visible checkmark.");
            Assert(((TextBlock)select.Template.FindName("Gesture", select)).Text == "Ctrl+Tab", "The switch shortcut is missing.");
            Assert(!disabled.Focus(), "An unavailable move command took keyboard focus.");
            if (captureDirectory != null)
                CaptureMenuScene(captureDirectory, "note-menus.png", (FrameworkElement)host.Content, menu, (FrameworkElement)submenu.Child);
            var extraItems = (int)Math.Ceiling(work.Height / current.ActualHeight) + 10;
            for (var i = 0; i < extraItems; i++)
                select.Items.Add(new MenuItem { Header = $"阅读记录 {i + 1}" });
            PumpDispatcher(TimeSpan.FromMilliseconds(120));
            var scroll = Descendants<ScrollViewer>(submenu.Child).First();
            Assert(scroll.ScrollableHeight > 0, "A tall submenu clipped its items without a scrollbar.");
            ((MenuItem)select.Items[^1]).BringIntoView();
            scroll.UpdateLayout();
            Assert(scroll.VerticalOffset > 0, "The last item in a tall submenu cannot be reached.");
        }
        finally { menu.IsOpen = false; }

        var editor = host.DocumentView.Editor;
        menu = editor.ContextMenu;
        menu.PlacementTarget = editor;
        menu.IsOpen = true;
        try
        {
            menu.UpdateLayout();
            Assert(PaperFrame(menu) && menu.Items.OfType<MenuItem>().Any(item => item.Command == ApplicationCommands.Copy && item.CommandTarget == editor),
                "The editor lost its themed menu or command target.");
        }
        finally { menu.IsOpen = false; }

        var color = Descendants<Button>(host).Single(button => Equals(button.ToolTip, LocalizationService.Get("TipChangeColor")));
        color.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        try
        {
            PumpDispatcher(TimeSpan.FromMilliseconds(160));
            var popupRoot = PresentationSource.CurrentSources.OfType<System.Windows.Interop.HwndSource>()
                .Select(source => source.RootVisual).OfType<FrameworkElement>()
                .Single(root => PaperFrame(root) && Descendants<Slider>(root).Any());
            var opacity = Descendants<Slider>(popupRoot).Single();
            Assert(opacity.Style == opacity.FindResource("SettingsSliderStyle"), "The appearance slider used a different skin.");
            if (captureDirectory != null) CaptureMenuScene(captureDirectory, "appearance.png", host, popupRoot);
        }
        finally { host.DocumentView.CloseOpenFlyout(); }

        var settings = new SettingsWindow(new SettingsViewModel(new AppSettings(), _ => { }));
        settings.Show();
        try
        {
            var languages = (System.Windows.Controls.ComboBox)settings.FindName("LanguagePicker");
            languages.BringIntoView();
            settings.UpdateLayout();
            languages.IsDropDownOpen = true;
            PumpDispatcher(TimeSpan.FromMilliseconds(140));
            var picker = (Popup)languages.Template.FindName("PART_Popup", languages);
            Assert(picker.IsOpen && PaperFrame(picker.Child), "Settings opened a different language menu surface.");
            if (captureDirectory != null) CaptureMenuScene(captureDirectory, "settings-menu.png", settings, (FrameworkElement)picker.Child);
            languages.IsDropDownOpen = false;
        }
        finally { settings.Close(); }

        var dialog = new RenameNoteWindow(first.TabLabel) { Owner = host };
        dialog.Show();
        try
        {
            var field = (TextBox)dialog.FindName("TitleTextBox");
            field.Focus();
            field.SelectAll();
            menu = field.ContextMenu;
            menu.PlacementTarget = field;
            menu.Placement = PlacementMode.Bottom;
            menu.IsOpen = true;
            try
            {
                PumpDispatcher(TimeSpan.FromMilliseconds(120));
                var copy = menu.Items.OfType<MenuItem>().Single(item => item.Command == ApplicationCommands.Copy);
                Assert(PaperFrame(menu) && copy.IsEnabled && copy.CommandTarget == field, "The text field menu cannot copy its selection.");
                if (captureDirectory != null) CaptureMenuScene(captureDirectory, "rename-menu.png", (FrameworkElement)dialog.Content, menu);
            }
            finally { menu.IsOpen = false; }
        }
        finally { dialog.Close(); }

        DeleteFromTabMenu(host, first, confirm: false, captureDirectory);
        Equal(3, session.Notes.Count);
    }

    private static void DeleteFromTabMenu(NoteWindow host, NoteViewModel target, bool confirm, string? captureDirectory = null)
    {
        host.UpdateLayout();
        var tabs = (System.Windows.Controls.TabControl)host.FindName("NoteTabs");
        var tab = (TabItem)tabs.ItemContainerGenerator.ContainerFromItem(target);
        var label = (TextBlock)tab.Template.FindName("TabText", tab);
        label.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Right)
        {
            RoutedEvent = Mouse.PreviewMouseDownEvent
        });
        Equal(target, host.ViewModel);
        var menu = tabs.ContextMenu;
        menu.PlacementTarget = tab;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
        try
        {
            menu.UpdateLayout();
            var delete = menu.Items.OfType<MenuItem>().Single(item => Equals(item.Header, LocalizationService.Get("TipDeleteNote")));
            var peer = UIElementAutomationPeer.CreatePeerForElement(delete);
            var response = host.Dispatcher.InvokeAsync(() =>
            {
                var prompt = System.Windows.Application.Current.Windows.OfType<PromptWindow>().Single();
                try
                {
                    Equal(host, prompt.Owner);
                    Equal(target.TabLabel, ((TextBlock)prompt.FindName("Message")).Text);
                    var cancel = (Button)prompt.FindName("Cancel");
                    var accept = (Button)prompt.FindName("Accept");
                    Assert(cancel.IsDefault && cancel.IsCancel && !accept.IsDefault, "Deleting a note became the default action.");
                    if (captureDirectory != null) CaptureMenuScene(captureDirectory, "delete-prompt.png", (FrameworkElement)prompt.Content);
                    if (confirm) accept.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    else AccessKeyManager.ProcessKey(PresentationSource.FromVisual(prompt), "\u001b", false);
                    Assert(!prompt.IsVisible, "Confirm or Escape failed to dismiss the delete prompt.");
                }
                finally { if (prompt.IsVisible) prompt.Close(); }
            }, DispatcherPriority.ApplicationIdle);
            ((IInvokeProvider)peer.GetPattern(PatternInterface.Invoke)).Invoke();
            response.Wait(TimeSpan.FromSeconds(3));
            Assert(response.Task.IsCompleted, "The tab menu did not open a confirmation prompt.");
            response.Task.GetAwaiter().GetResult();
        }
        finally { menu.IsOpen = false; }
    }

    private static bool PaperFrame(DependencyObject root) =>
        Descendants<ContentControl>(root).Prepend(root as ContentControl)
            .Any(control => control?.Style != null && control.Style == control.TryFindResource("PaperPopupStyle"));

    private static void NativeMenuNavigation(NoteWindow host)
    {
        var trace = new List<string>();
        void Press(byte key)
        {
            GetWindowThreadProcessId(GetForegroundWindow(), out var process);
            Assert(process == Environment.ProcessId, "Another application has keyboard focus.");
            keybd_event(key, 0, 0, UIntPtr.Zero);
            keybd_event(key, 0, 2, UIntPtr.Zero);
            PumpDispatcher(TimeSpan.FromMilliseconds(90));
            var focus = Keyboard.FocusedElement;
            trace.Add($"{key:X2} → {(focus as MenuItem)?.Header ?? focus}");
        }
        var button = (Button)host.FindName("TabMenuButton");
        var menu = button.ContextMenu;
        var previous = host.ViewModel;
        var pointer = System.Windows.Forms.Cursor.Position;
        try
        {
            host.Topmost = true;
            host.Activate();
            PumpDispatcher(TimeSpan.FromMilliseconds(120));
            var point = host.DocumentView.Editor.PointToScreen(new Point(30, 24));
            var pixel = new System.Drawing.Point((int)point.X, (int)point.Y);
            Assert(GetAncestor(WindowFromPoint(pixel), 2) == new System.Windows.Interop.WindowInteropHelper(host).Handle,
                "Another window covers the sample note.");
            System.Windows.Forms.Cursor.Position = pixel;
            mouse_event(0x0002, 0, 0, 0, UIntPtr.Zero);
            mouse_event(0x0004, 0, 0, 0, UIntPtr.Zero);
            PumpDispatcher(TimeSpan.FromMilliseconds(100));
            button.Focus();
            Press(0x20);
            Assert(menu.IsOpen, "Space did not open the tab menu.");
            var select = menu.Items.OfType<MenuItem>().Single(item => item.InputGestureText == "Ctrl+Tab");
            for (var i = 0; i < menu.Items.Count && !select.IsKeyboardFocused; i++) Press(0x28);
            Press(0x27);
            Assert(select.IsSubmenuOpen, $"Right arrow did not enter the switch submenu. {string.Join(", ", trace)}");
            var next = select.Items.OfType<MenuItem>().First(item => !item.IsChecked);
            for (var i = 0; i < select.Items.Count && !next.IsKeyboardFocused; i++) Press(0x28);
            Assert(next.IsKeyboardFocused, "Arrow keys did not reach another tab.");
            Press(0x0D);
            Assert(!menu.IsOpen && host.ViewModel != previous, "Enter did not activate the highlighted tab.");
            button.Focus();
            Press(0x20);
            Assert(menu.IsOpen, "The tab menu did not reopen from the keyboard.");
            Press(0x1B);
            Assert(!menu.IsOpen, "Escape did not dismiss the tab menu.");
            Console.WriteLine("PASS Keyboard opens the tab menu, enters its submenu, selects a tab and dismisses with Escape.");
        }
        finally
        {
            menu.IsOpen = false;
            System.Windows.Forms.Cursor.Position = pointer;
        }
    }

    // Popups have their own HWNDs. Composite only these live controls in their actual
    // screen positions so other applications and private desktop content never enter the image.
    private static void CaptureMenuScene(string directory, string filename, params FrameworkElement[] layers)
    {
        layers = layers.Select(layer => (FrameworkElement)PresentationSource.FromVisual(layer).RootVisual).ToArray();
        const double scale = 1.5;
        var fromPixels = PresentationSource.FromVisual(layers[0]).CompositionTarget.TransformFromDevice;
        var bounds = layers.Select(layer => new Rect(fromPixels.Transform(layer.PointToScreen(new Point())), layer.RenderSize)).ToArray();
        var extent = bounds.Aggregate(Rect.Union);
        extent.Inflate(12, 12);
        var scene = new DrawingVisual();
        using (var dc = scene.RenderOpen())
        {
            dc.DrawRectangle((System.Windows.Media.Brush)layers[0].FindResource("PanelBrush"), null, new Rect(extent.Size));
            for (var i = 0; i < layers.Length; i++)
            {
                var target = bounds[i];
                target.Offset(-extent.X, -extent.Y);
                var layer = new RenderTargetBitmap((int)Math.Ceiling(target.Width * scale), (int)Math.Ceiling(target.Height * scale),
                    96 * scale, 96 * scale, PixelFormats.Pbgra32);
                layer.Render(layers[i]);
                dc.DrawImage(layer, target);
            }
        }
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(extent.Width * scale), (int)Math.Ceiling(extent.Height * scale),
            96 * scale, 96 * scale, PixelFormats.Pbgra32);
        bitmap.Render(scene);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bitmap));
        Directory.CreateDirectory(directory);
        using var file = File.Create(Path.Combine(directory, filename));
        png.Save(file);
    }
}
