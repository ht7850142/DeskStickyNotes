using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using DeskStickyNotes.Models;
using DeskStickyNotes.Services;
using DeskStickyNotes.ViewModels;
using DragEventArgs = System.Windows.DragEventArgs;
using DragDropEffects = System.Windows.DragDropEffects;
using MenuItem = System.Windows.Controls.MenuItem;
using Point = System.Windows.Point;

namespace DeskStickyNotes.Views;

public partial class NoteWindow
{
    private const string TabDragFormat = "DeskStickyNotes.NoteTabId";
    private bool _updatingTabs;
    private NoteViewModel? _dragCandidate;
    private Point _dragOrigin;
    private TabItem? _insertionTab;
    private UIElement? _capturedDragHandle;
    private bool _trackingTitleDrag;
    private NoteWindow? _titleDropTarget;
    private NoteWindow? _coveredAtDragStart;
    private Rect _originalPaperBounds;
    private double ExpandedMinimumHeight => NoteModel.MinHeight + (TabStrip.Visibility == Visibility.Visible ? TabStrip.Height : 0);

    internal void SelectEditor(NoteViewModel note, NoteEditorView editor)
    {
        if (ViewModel == note) return;
        var previous = ViewModel;
        previous.PropertyChanged -= NoteViewModel_PropertyChanged;
        DocumentView.LeaveWindow();
        note.CopyWindowBoundsFrom(previous);
        EditorHost.Content = editor;
        DataContext = note;
        note.PropertyChanged += NoteViewModel_PropertyChanged;
        Editor.ContextMenu = CreateNoteContextMenu(forEditor: true);
        DocumentView.RefreshLanguage();
        _temporaryShortcutTopmost = false;
        UpdateWindowPin();
        UpdateNoteTitle();
    }

    internal void CloseForTabMove()
    {
        _allowClose = true;
        Close();
    }

    internal void ExpandForTab()
    {
        if (IsCollapsedToIcon) RestoreFromIcon();
        FocusNoteContent();
    }

    internal void SetTabStrip(IReadOnlyList<NoteViewModel> members)
    {
        var visible = members.Where(tab => tab.Visible).ToList();
        _updatingTabs = true;
        try
        {
            if (!NoteTabs.Items.Cast<NoteViewModel>().SequenceEqual(visible)) NoteTabs.ItemsSource = visible;
            NoteTabs.SelectedItem = ViewModel;
            TabStrip.Visibility = members.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        }
        finally { _updatingTabs = false; }
        if (IsCollapsedToIcon) _expandedMinHeight = ExpandedMinimumHeight;
        else MinHeight = Math.Min(ExpandedMinimumHeight, GetCurrentWorkArea().Height);
        if (NoteTabs.ItemContainerGenerator.ContainerFromItem(ViewModel) is TabItem item) item.BringIntoView();
    }

    private void NoteTabs_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_updatingTabs && NoteTabs.SelectedItem is NoteViewModel tab && tab != ViewModel) App.Current.SelectTab(tab);
    }

    private void TabItem_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is TabItem { IsSelected: true } tab) tab.BringIntoView();
    }

    private void NewTab_Click(object sender, RoutedEventArgs e) => App.Current.CreateTab(ViewModel);

    private bool HandleTabKey(System.Windows.Input.KeyEventArgs e)
    {
        if (IsCollapsedToIcon) return false;
        var modifiers = Keyboard.Modifiers;
        if (e.Key == Key.T && modifiers == ModifierKeys.Control) App.Current.CreateTab(ViewModel);
        else if (e.Key == Key.Tab && NoteTabs.Items.Count > 1 &&
                 (modifiers == ModifierKeys.Control || modifiers == (ModifierKeys.Control | ModifierKeys.Shift)))
        {
            var count = NoteTabs.Items.Count;
            var delta = modifiers == ModifierKeys.Control ? 1 : -1;
            NoteTabs.SelectedIndex = (NoteTabs.SelectedIndex + delta + count) % count;
        }
        else return false;
        e.Handled = true;
        return true;
    }

    private void TabMenuButton_Click(object sender, RoutedEventArgs e)
    {
        var menu = TabMenuButton.ContextMenu;
        menu.PlacementTarget = TabMenuButton;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    private ContextMenu CreateTabMenu()
    {
        var menu = new ContextMenu();
        menu.Opened += (_, _) => PopulateTabMenu(menu.Items);
        return menu;
    }

    private void PopulateTabMenu(ItemCollection items)
    {
        items.Clear();
        var note = ViewModel;
        var create = new MenuItem { Header = LocalizationService.Get("NewTab"), InputGestureText = "Ctrl+T" };
        create.Click += (_, _) => App.Current.CreateTab(note);
        items.Add(create);
        if (NoteTabs.Items.Count > 1)
        {
            var select = new MenuItem { Header = LocalizationService.Get("SwitchTab"), InputGestureText = "Ctrl+Tab" };
            foreach (NoteViewModel tab in NoteTabs.Items)
            {
                var item = NamedTabItem(tab);
                item.IsChecked = tab == note;
                item.Click += (_, _) => App.Current.SelectTab(tab);
                select.Items.Add(item);
            }
            items.Add(select);
        }
        items.Add(new Separator());
        var move = new MenuItem { Header = LocalizationService.Get("MoveTabTo") };
        foreach (var target in App.Current.OtherTabWindows(note))
        {
            var item = NamedTabItem(target);
            item.Click += (_, _) => App.Current.MoveTab(note, target);
            move.Items.Add(item);
        }
        move.IsEnabled = move.HasItems;
        items.Add(move);
        var detach = new MenuItem { Header = LocalizationService.Get("DetachTab"), IsEnabled = note.ToModel().TabGroupId.HasValue };
        detach.Click += (_, _) => App.Current.DetachTab(note);
        items.Add(detach);

        items.Add(new Separator());
        var delete = new MenuItem { Header = LocalizationService.Get("TipDeleteNote"), Command = note.DeleteCommand };
        if (!SystemParameters.HighContrast) delete.SetResourceReference(ForegroundProperty, "DangerBrush");
        items.Add(delete);
    }

    private static MenuItem NamedTabItem(NoteViewModel note) => new()
    {
        Header = new TextBlock { Text = note.TabLabel, MaxWidth = 240, TextTrimming = TextTrimming.CharacterEllipsis },
        ToolTip = note.TabLabel
    };

    private TabItem? TabAt(object? source) => source is DependencyObject child
        ? ItemsControl.ContainerFromElement(NoteTabs, child) as TabItem : null;

    private void NoteTabs_RightClick(object sender, MouseButtonEventArgs e)
    {
        if (TabAt(e.OriginalSource)?.DataContext is NoteViewModel note) NoteTabs.SelectedItem = note;
    }

    private void TabScroller_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        var scroll = (ScrollViewer)sender;
        scroll.ScrollToHorizontalOffset(scroll.HorizontalOffset - e.Delta);
        e.Handled = true;
    }

    private void NoteTabs_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        var tab = TabAt(e.OriginalSource);
        BeginTabDrag(sender == TabMenuButton ? ViewModel : tab?.DataContext as NoteViewModel, e.GetPosition(this), tab);
    }

    private void BeginTabDrag(NoteViewModel? note, Point origin, UIElement? handle)
    {
        _dragCandidate = note;
        _dragOrigin = origin;
        if (handle is not null && Mouse.Capture(handle, CaptureMode.SubTree)) _capturedDragHandle = handle;
    }

    private void Window_TabMouseUp(object sender, MouseButtonEventArgs e)
    {
        _dragCandidate = null;
        if (_capturedDragHandle?.IsMouseCaptured == true) _capturedDragHandle.ReleaseMouseCapture();
        _capturedDragHandle = null;
    }

    private void NoteTabs_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed) { _dragCandidate = null; return; }
        if (_dragCandidate is not { } note) return;
        var offset = e.GetPosition(this) - _dragOrigin;
        if (Math.Abs(offset.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(offset.Y) < SystemParameters.MinimumVerticalDragDistance) return;
        _dragCandidate = null;
        var cancelled = false;
        void TrackEscape(object s, System.Windows.QueryContinueDragEventArgs args) => cancelled |= args.EscapePressed;
        QueryContinueDrag += TrackEscape;
        try
        {
            Mouse.Capture(null);
            _capturedDragHandle = null;
            var data = new System.Windows.DataObject(TabDragFormat, note.Id.ToString("D"));
            var effect = System.Windows.DragDrop.DoDragDrop(this, data, DragDropEffects.Move);
            if (effect == DragDropEffects.None && !cancelled && note.ToModel().TabGroupId.HasValue && IsVisible)
            {
                var cursor = System.Windows.Forms.Cursor.Position;
                var local = PointFromScreen(new Point(cursor.X, cursor.Y));
                if (!new Rect(RenderSize).Contains(local))
                    App.Current.DetachTab(note, new Point(Left + local.X - 30, Top + local.Y - 20));
            }
        }
        finally { QueryContinueDrag -= TrackEscape; ClearTabDropCue(); }
        e.Handled = true;
    }

    private static NoteViewModel? DraggedTab(DragEventArgs e) =>
        e.Data.GetDataPresent(TabDragFormat) && e.Data.GetData(TabDragFormat) is string value && Guid.TryParse(value, out var id)
            ? App.Current.FindTab(id) : null;

    private void DragWindowByTitle()
    {
        bool MoveWindow()
        {
            try { DragMove(); return true; }
            catch (InvalidOperationException) { return false; } // The button was released before the native move started.
        }

        var handle = _hwndSource?.Handle ?? IntPtr.Zero;
        if (ViewModel.ToModel().TabGroupId.HasValue || handle == IntPtr.Zero)
        {
            MoveWindow();
            return;
        }

        // Windows moves the actual note. Let hit-testing see the window underneath it.
        var style = NativeMethods.GetWindowLongPtr(handle, GwlExStyle).ToInt64();
        NativeMethods.SetWindowLongPtr(handle, GwlExStyle, new IntPtr(style | WsExTransparent));
        NoteWindow? destination = null;
        NativePoint dropPoint = default;
        try
        {
            _originalPaperBounds = new Rect(WindowChrome.PointToScreen(new Point()),
                WindowChrome.PointToScreen(new Point(WindowChrome.ActualWidth, WindowChrome.ActualHeight)));
            var origin = PointToScreen(_titleMouseDownPoint);
            _coveredAtDragStart = NoteUnderPoint(new NativePoint((int)Math.Round(origin.X), (int)Math.Round(origin.Y)));
            _trackingTitleDrag = true;
            const int leftMouseButton = 0x01;
            if (MoveWindow() && NativeMethods.GetAsyncKeyState(leftMouseButton) >= 0)
                destination = FindTitleDropTarget(out dropPoint);
        }
        finally
        {
            _trackingTitleDrag = false;
            _coveredAtDragStart = null;
            SetTitleDropTarget(null);
            var currentStyle = NativeMethods.GetWindowLongPtr(handle, GwlExStyle).ToInt64();
            NativeMethods.SetWindowLongPtr(handle, GwlExStyle, new IntPtr((currentStyle & ~WsExTransparent) | (style & WsExTransparent)));
        }
        if (destination is not null)
        {
            var point = destination.PointFromScreen(new Point(dropPoint.X, dropPoint.Y));
            var (item, before) = destination.TabDropPosition(point);
            destination.DropTab(ViewModel, item, before);
        }
    }

    private NoteWindow? FindTitleDropTarget(out NativePoint point)
    {
        if (!NativeMethods.GetCursorPos(out point)) return null;
        var target = NoteUnderPoint(point);
        // A slight move over a note that was already covered should just reposition the window.
        if (target is not null && target == _coveredAtDragStart && _originalPaperBounds.Contains(point.X, point.Y)) return null;
        _coveredAtDragStart = null;
        return target;
    }

    private NoteWindow? NoteUnderPoint(NativePoint point)
    {
        const uint rootAncestor = 2;
        var root = NativeMethods.GetAncestor(NativeMethods.WindowFromPoint(point), rootAncestor);
        if (root == IntPtr.Zero || HwndSource.FromHwnd(root)?.RootVisual is not NoteWindow window ||
            window == this || !window.IsVisible || !window.IsEnabled) return null;
        var onPaper = window.WindowChrome.PointFromScreen(new Point(point.X, point.Y));
        return new Rect(window.WindowChrome.RenderSize).Contains(onPaper) ? window : null;
    }

    private void UpdateTitleDropTarget()
    {
        var target = FindTitleDropTarget(out var point);
        SetTitleDropTarget(target);
        if (target is not null)
        {
            var (item, before) = target.TabDropPosition(target.PointFromScreen(new Point(point.X, point.Y)));
            target.ShowTabDropCue(ViewModel, item, before);
        }
    }

    private (TabItem? Item, bool Before) TabDropPosition(Point point)
    {
        var onStrip = TranslatePoint(point, NoteTabs);
        if (!NoteTabs.IsVisible || !new Rect(NoteTabs.RenderSize).Contains(onStrip)) return (null, false);
        var hit = System.Windows.Media.VisualTreeHelper.HitTest(NoteTabs, onStrip)?.VisualHit;
        var item = TabAt(hit);
        return (item, item is not null && NoteTabs.TranslatePoint(onStrip, item).X < item.ActualWidth / 2);
    }

    private void SetTitleDropTarget(NoteWindow? target)
    {
        if (_titleDropTarget == target) return;
        _titleDropTarget?.ClearTabDropCue();
        _titleDropTarget = target;
        TabDropCue.Visibility = target is null ? Visibility.Collapsed : Visibility.Visible;
        WindowChrome.Opacity = target is null ? 1 : 0.75;
    }

    private void Window_TabDragOver(object sender, DragEventArgs e)
    {
        if (DraggedTab(e) is not { } source) return;
        var item = TabAt(e.OriginalSource);
        ShowTabDropCue(source, item, item is not null && e.GetPosition(item).X < item.ActualWidth / 2);
        e.Effects = DragDropEffects.Move;
        e.Handled = true;
    }

    private void ShowTabDropCue(NoteViewModel source, TabItem? item, bool before)
    {
        if (_insertionTab != item) ClearTabDropCue();
        _insertionTab = item;
        if (item is not null && item.DataContext != source)
            item.Tag = before ? "Before" : "After";
        TabDropCue.Visibility = NoteTabs.Items.Contains(source) ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Window_TabDragLeave(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(TabDragFormat)) ClearTabDropCue();
    }

    private void ClearTabDropCue()
    {
        if (_insertionTab is not null) _insertionTab.Tag = null;
        _insertionTab = null;
        TabDropCue.Visibility = Visibility.Collapsed;
    }

    private void Window_TabDrop(object sender, DragEventArgs e)
    {
        if (DraggedTab(e) is not { } source) return;
        e.Effects = DragDropEffects.Move;
        e.Handled = true;
        var item = TabAt(e.OriginalSource);
        DropTab(source, item, item is not null && e.GetPosition(item).X < item.ActualWidth / 2);
    }

    private void DropTab(NoteViewModel source, TabItem? item, bool before)
    {
        var target = item?.DataContext as NoteViewModel ?? ViewModel;
        ClearTabDropCue();
        App.Current.MoveTab(source, target, before);
    }
}
