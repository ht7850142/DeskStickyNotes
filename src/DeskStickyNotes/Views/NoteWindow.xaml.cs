using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using DeskStickyNotes.Models;
using DeskStickyNotes.Services;
using DeskStickyNotes.ViewModels;

namespace DeskStickyNotes.Views;

public partial class NoteWindow : Window, IDesktopRecoverableNote
{
    private const int GwlExStyle = -20;
    private const long WsExToolWindow = 0x00000080L;
    private const long WsExAppWindow = 0x00040000L;
    private const long WsExTransparent = 0x00000020L;
    private const int WmMoving = 0x0216;
    private const int WmSysCommand = 0x0112;
    private const int WmSize = 0x0005;
    private const int WmShowWindow = 0x0018;
    private const int WmWindowPosChanging = 0x0046;
    private const int WmDisplayChange = 0x007E;
    private const int WmDpiChanged = 0x02E0;
    private const int ScMinimize = 0xF020;
    private const int SizeMinimized = 1;
    private const int SwShownoactivate = 4;
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoMove = 0x0002;
    private const uint SwpNoZOrder = 0x0004;
    private const uint SwpNoActivate = 0x0010;
    private const uint SwpFrameChanged = 0x0020;
    private const uint SwpShowWindow = 0x0040;
    private const uint SwpHideWindow = 0x0080;
    private const uint SwpNoOwnerZOrder = 0x0200;
    private const double CollapsedIconSize = 64;
    private static readonly IntPtr HwndTop = IntPtr.Zero;
    private static readonly IntPtr HwndTopmost = new(-1);

    private HwndSource? _hwndSource;
    private bool _allowClose;
    private bool _temporaryShortcutTopmost;
    private bool _collapsedIconWasDragged;
    private bool _isIconCollapsed;
    private bool _isUpdatingWindowBounds;
    private bool _isCollapsedIconMouseDown;
    private bool _isTitleMouseDown;
    private bool _isTaskbarMinimized;
    private System.Windows.Point _collapsedIconMouseDownPoint;
    private double _expandedMinHeight;
    private double _expandedMinWidth;
    private System.Windows.Point _titleMouseDownPoint;
    private Rect _expandedBounds;
    private Rect? _lastRestoredBounds;
    private System.Windows.Point? _lastCollapsedIconPosition;
    private Thumb? _windowResizeThumb;
    private Rect _windowResizeStartBounds;
    private NativePoint _windowResizeStartPoint;
    private DpiScale _windowResizeDpi;
    private NoteResizeEdge _windowResizeEdge;
    private ResizeMode _expandedResizeMode;

    public NoteWindow(NoteViewModel viewModel) : this(viewModel, new NoteEditorView(viewModel)) { }

    internal NoteWindow(NoteViewModel viewModel, NoteEditorView editor)
    {
        InitializeComponent();
        EditorHost.Content = editor;
        DataContext = viewModel;
        Left = viewModel.X;
        Top = viewModel.Y;
        viewModel.PropertyChanged += NoteViewModel_PropertyChanged;
        UpdateNoteTitle();
        UpdateWindowPin();
        Width = viewModel.Width;
        Height = viewModel.Height;
        NoteHeader.ContextMenu = CreateNoteContextMenu(forEditor: false);
        CollapsedIconContent.ContextMenu = CreateNoteContextMenu(forEditor: false);
        Editor.ContextMenu = CreateNoteContextMenu(forEditor: true);
        TabMenuButton.ContextMenu = CreateTabMenu();
        NoteTabs.ContextMenu = CreateTabMenu();
        SourceInitialized += OnSourceInitialized;
        Loaded += (_, _) => FitWindowToCurrentWorkArea();
        LocationChanged += (_, _) => UpdateGeometry();
        SizeChanged += (_, _) => UpdateGeometry();
        StateChanged += OnStateChanged;
        LocalizationService.LanguageChanged += LocalizationService_LanguageChanged;
        Deactivated += (_, _) =>
        {
            if (!_temporaryShortcutTopmost) return;
            _temporaryShortcutTopmost = false;
            UpdateWindowPin();
        };
    }

    internal NoteEditorView DocumentView => (NoteEditorView)EditorHost.Content;
    private System.Windows.Controls.RichTextBox Editor => DocumentView.Editor;
    internal NoteViewModel ViewModel => (NoteViewModel)DataContext;

    internal bool IsCollapsedToIcon => _isIconCollapsed;

    private void UpdateWindowPin() => Topmost = _isIconCollapsed || _temporaryShortcutTopmost || ViewModel.Topmost;

    internal void FocusNoteContent()
    {
        if (_isIconCollapsed) CollapsedIconContent.Focus();
        else
        {
            if (!Editor.IsVisible && IsVisible) EditorHost.UpdateLayout();
            Editor.Focus();
        }
    }

    internal void RevealForShortcut(bool abovePinnedPeer)
    {
        if (_isIconCollapsed) RestoreFromIcon();
        if (abovePinnedPeer && !ViewModel.Topmost)
        {
            _temporaryShortcutTopmost = true;
            UpdateWindowPin();
        }
        Activate();
        FocusNoteContent();
    }

    public void CloseForApplication()
    {
        DocumentView.SaveEditorContent();
        DocumentView.PruneDetachedTextClips();
        _allowClose = true;
        Close();
    }

    public void MinimizeToTaskbar()
    {
        DocumentView.SaveEditorContent();
        _isTaskbarMinimized = true;
        ViewModel.Visible = true;
        ShowInTaskbar = true;
        ApplyTaskbarVisibility(showInTaskbar: true);
        WindowState = WindowState.Minimized;
    }

    public void HideFromDesktop()
    {
        DocumentView.ClosePreviews();
        _isTaskbarMinimized = false;
        WindowState = WindowState.Normal;
        ShowInTaskbar = false;
        ApplyTaskbarVisibility(showInTaskbar: false);
        Hide();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_allowClose && !App.Current.IsExitRequested)
        {
            e.Cancel = true;
            ViewModel.HideCommand.Execute(null);
            return;
        }

        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        DocumentView.LeaveWindow();
        EditorHost.Content = null;
        LocalizationService.LanguageChanged -= LocalizationService_LanguageChanged;
        ViewModel.PropertyChanged -= NoteViewModel_PropertyChanged;
        _hwndSource?.RemoveHook(WndProc);
        base.OnClosed(e);
    }

    private void LocalizationService_LanguageChanged(object? sender, EventArgs e)
    {
        DocumentView.CloseOpenFlyout();
        UpdateNoteTitle();
        DocumentView.RefreshLanguage();
    }

    private void NoteViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(NoteViewModel.Title)) UpdateNoteTitle();
        if (e.PropertyName == nameof(NoteViewModel.Topmost))
        {
            _temporaryShortcutTopmost = false;
            UpdateWindowPin();
        }
    }

    private void UpdateNoteTitle()
    {
        var title = string.IsNullOrEmpty(ViewModel.Title) ? LocalizationService.Get("NoteTitle") : ViewModel.Title;
        NoteTitleText.Text = title;
        NoteTitleText.ToolTip = $"{title}\n{LocalizationService.Get("RenameNoteHint")}";
        Title = $"{title} — {LocalizationService.Get("AppName")}";
        CollapsedIconContent.ToolTip = $"{title}\n{LocalizationService.Get("TipRestoreNote")}";
    }

    private void PinToggle_Click(object sender, RoutedEventArgs e) => FocusNoteContent();

    private ContextMenu CreateNoteContextMenu(bool forEditor)
    {
        var menu = new ContextMenu { Padding = new Thickness(4), MinWidth = 192 };
        menu.SetResourceReference(FontFamilyProperty, "UiFontFamily");
        if (forEditor)
        {
            foreach (var (command, label) in new[] { (ApplicationCommands.Cut, "EditCut"), (ApplicationCommands.Copy, "EditCopy"),
                (ApplicationCommands.Paste, "EditPaste"), (ApplicationCommands.SelectAll, "EditSelectAll") })
            {
                var edit = new MenuItem { Command = command, CommandTarget = Editor };
                edit.SetResourceReference(HeaderedItemsControl.HeaderProperty, label);
                menu.Items.Add(edit);
            }
            menu.Items.Add(new Separator());
        }

        var pin = new MenuItem();
        var all = new MenuItem();
        pin.Click += (_, _) => ViewModel.ToggleTopmostCommand.Execute(null);
        all.Click += (_, _) => App.Current.SetAllNotesPinned(!App.Current.AllNotesPinned);
        menu.Items.Add(pin);
        menu.Items.Add(all);
        if (!forEditor)
        {
            menu.Items.Add(new Separator());
            var rename = new MenuItem { InputGestureText = "F2" };
            rename.SetResourceReference(HeaderedItemsControl.HeaderProperty, "RenameNoteTitle");
            rename.Click += (_, _) => RenameNote();
            menu.Items.Add(rename);
            var tabs = new MenuItem();
            tabs.SetResourceReference(HeaderedItemsControl.HeaderProperty, "TabMenu");
            tabs.Items.Add(new MenuItem());
            tabs.SubmenuOpened += (sender, args) => { if (args.OriginalSource == sender) PopulateTabMenu(tabs.Items); };
            menu.Items.Add(tabs);
        }
        menu.Opened += (_, _) =>
        {
            pin.Header = LocalizationService.Get(ViewModel.Topmost ? "UnpinThisNote" : "PinThisNote");
            pin.InputGestureText = App.Current.PinNoteShortcut;
            all.Header = LocalizationService.Get(App.Current.AllNotesPinned ? "UnpinAllNotes" : "PinAllNotes");
            all.InputGestureText = App.Current.PinAllShortcut;
        };
        return menu;
    }

    private void RenameNote()
    {
        DocumentView.CloseOpenFlyout();
        var dialog = new RenameNoteWindow(ViewModel.Title) { Owner = this };
        if (dialog.ShowDialog() == true) ViewModel.Title = dialog.NoteTitle;
    }

    private void DragBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left && !IsInsideButton(e.OriginalSource as DependencyObject))
        {
            if (e.ClickCount == 2)
            {
                RenameNote();
                e.Handled = true;
                return;
            }
            if (e.OriginalSource == NoteTitleText && ViewModel.ToModel().TabGroupId.HasValue)
            {
                BeginTabDrag(ViewModel, e.GetPosition(this), NoteTitleText);
                e.Handled = true;
                return;
            }
            _isTitleMouseDown = true;
            _titleMouseDownPoint = e.GetPosition(this);
            if (sender is UIElement element)
            {
                element.CaptureMouse();
            }

            e.Handled = true;
        }
    }

    private void DragBar_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_isTitleMouseDown || e.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }

        var position = e.GetPosition(this);
        var movedFarEnough =
            Math.Abs(position.X - _titleMouseDownPoint.X) >= SystemParameters.MinimumHorizontalDragDistance
            || Math.Abs(position.Y - _titleMouseDownPoint.Y) >= SystemParameters.MinimumVerticalDragDistance;

        if (!movedFarEnough)
        {
            return;
        }

        _isTitleMouseDown = false;
        if (sender is UIElement element)
        {
            element.ReleaseMouseCapture();
        }

        if (WindowState == WindowState.Maximized)
        {
            RestoreMaximizedWindowForDrag(position);
        }

        DragWindowByTitle();
        e.Handled = true;
    }

    private void DragBar_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isTitleMouseDown)
        {
            return;
        }

        _isTitleMouseDown = false;
        if (sender is UIElement element)
        {
            element.ReleaseMouseCapture();
        }

        e.Handled = true;
    }

    private void CollapseButton_Click(object sender, RoutedEventArgs e)
    {
        CollapseToIcon();
        e.Handled = true;
    }

    private void NoteMenuButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button owner) return;
        var rename = DocumentView.CreateFlyoutButton(LocalizationService.Get("RenameNoteTitle"));
        rename.Click += (_, _) => RenameNote();
        var minimize = DocumentView.CreateFlyoutButton(LocalizationService.Get("TipHideNote"));
        minimize.Click += (_, _) => { DocumentView.CloseOpenFlyout(); ViewModel.HideCommand.Execute(null); };
        var delete = DocumentView.CreateFlyoutButton(LocalizationService.Get("TipDeleteNote"));
        delete.Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(150, 58, 54));
        delete.Click += (_, _) => { DocumentView.CloseOpenFlyout(); ViewModel.DeleteCommand.Execute(null); };
        DocumentView.ShowFlyout(owner, new UIElement[] { rename, minimize, NoteEditorView.CreateFlyoutSeparator(), delete }, 168);
    }

    private void CollapsedIcon_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isCollapsedIconMouseDown)
        {
            return;
        }

        _isCollapsedIconMouseDown = false;
        if (sender is UIElement element)
        {
            element.ReleaseMouseCapture();
        }

        if (_collapsedIconWasDragged)
        {
            SaveCollapsedIconPosition();
        }
        else
        {
            RestoreFromIcon();
        }

        e.Handled = true;
    }

    private void CollapsedIcon_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left)
        {
            return;
        }

        _isCollapsedIconMouseDown = true;
        _collapsedIconWasDragged = false;
        _collapsedIconMouseDownPoint = e.GetPosition(this);
        if (sender is UIElement element)
        {
            element.CaptureMouse();
        }

        e.Handled = true;
    }

    private void CollapsedIcon_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_isCollapsedIconMouseDown || e.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }

        var position = e.GetPosition(this);
        var movedFarEnough =
            Math.Abs(position.X - _collapsedIconMouseDownPoint.X) >= SystemParameters.MinimumHorizontalDragDistance
            || Math.Abs(position.Y - _collapsedIconMouseDownPoint.Y) >= SystemParameters.MinimumVerticalDragDistance;

        if (!movedFarEnough)
        {
            return;
        }

        _collapsedIconWasDragged = true;
        _isCollapsedIconMouseDown = false;
        if (sender is UIElement element)
        {
            element.ReleaseMouseCapture();
        }

        try
        {
            DragMove();
            SaveCollapsedIconPosition();
        }
        catch
        {
            // DragMove can throw if mouse capture has already changed.
        }

        e.Handled = true;
    }

    private void CollapseToIcon()
    {
        if (_isIconCollapsed)
        {
            return;
        }

        DocumentView.SaveEditorContent();

        _expandedBounds = GetNormalWindowBounds();
        var iconPosition = _lastRestoredBounds is Rect restoredBounds
            && _lastCollapsedIconPosition is System.Windows.Point savedIconPosition
            && Math.Abs(_expandedBounds.Left - restoredBounds.Left) < 0.5
            && Math.Abs(_expandedBounds.Top - restoredBounds.Top) < 0.5
                ? savedIconPosition
                : _expandedBounds.TopLeft;
        if (WindowState == WindowState.Maximized)
        {
            WindowState = WindowState.Normal;
        }

        _expandedMinWidth = MinWidth;
        _expandedMinHeight = MinHeight;
        _expandedResizeMode = ResizeMode;

        // The compact reminder floats, but must not overwrite the saved pin preference.
        _isIconCollapsed = true;
        UpdateWindowPin();
        WindowResizeHandles.IsHitTestVisible = false;
        SetCollapsedChrome(collapsed: true);
        ExpandedContent.Visibility = Visibility.Collapsed;
        CollapsedIconContent.Visibility = Visibility.Visible;
        ResizeMode = ResizeMode.NoResize;
        MinWidth = CollapsedIconSize;
        MinHeight = CollapsedIconSize;
        Width = CollapsedIconSize;
        Height = CollapsedIconSize;
        ApplyWindowBounds(NoteWindowGeometry.FitToWorkArea(
            new Rect(iconPosition, new System.Windows.Size(CollapsedIconSize, CollapsedIconSize)), GetCurrentWorkArea()));
        CollapsedIconContent.Focus();
        ShowInTaskbar = false;
        ApplyTaskbarVisibility(showInTaskbar: false);
    }

    private void RestoreMaximizedWindowForDrag(System.Windows.Point titlePosition)
    {
        var restoredBounds = GetNormalWindowBounds();
        var maximizedWidth = Math.Max(1, ActualWidth);
        var horizontalRatio = Math.Clamp(titlePosition.X / maximizedWidth, 0, 1);
        var screenPosition = PointToScreen(titlePosition);
        var compositionTarget = PresentationSource.FromVisual(this)?.CompositionTarget;
        if (compositionTarget is not null)
        {
            screenPosition = compositionTarget.TransformFromDevice.Transform(screenPosition);
        }

        WindowState = WindowState.Normal;
        Width = restoredBounds.Width;
        Height = restoredBounds.Height;
        Left = screenPosition.X - (restoredBounds.Width * horizontalRatio);
        Top = screenPosition.Y - Math.Min(titlePosition.Y, 38);
        UpdateLayout();
    }

    private Rect GetNormalWindowBounds()
    {
        if (WindowState == WindowState.Maximized)
        {
            var restoredBounds = RestoreBounds;
            if (IsUsableWindowBounds(restoredBounds))
            {
                return restoredBounds;
            }
        }

        var width = ActualWidth > 0 ? ActualWidth : Width;
        var height = ActualHeight > 0 ? ActualHeight : Height;
        var bounds = new Rect(Left, Top, width, height);
        if (IsUsableWindowBounds(bounds))
        {
            return bounds;
        }

        return new Rect(
            ViewModel.X,
            ViewModel.Y,
            Math.Max(MinWidth, ViewModel.Width),
            Math.Max(MinHeight, ViewModel.Height));
    }

    private static bool IsUsableWindowBounds(Rect bounds)
    {
        return !bounds.IsEmpty
            && double.IsFinite(bounds.Left)
            && double.IsFinite(bounds.Top)
            && double.IsFinite(bounds.Width)
            && double.IsFinite(bounds.Height)
            && bounds.Width > 0
            && bounds.Height > 0;
    }

    private void RestoreFromIcon()
    {
        if (!_isIconCollapsed)
        {
            return;
        }

        var workArea = GetCurrentWorkArea();
        _lastCollapsedIconPosition = new System.Windows.Point(Left, Top);
        var minimumWidth = _expandedMinWidth > 0 ? _expandedMinWidth : NoteModel.MinWidth;
        var minimumHeight = _expandedMinHeight > 0 ? _expandedMinHeight : NoteModel.MinHeight;
        var bounds = NoteWindowGeometry.FitToWorkArea(new Rect(
            Left,
            Top,
            Math.Max(minimumWidth, _expandedBounds.Width),
            Math.Max(minimumHeight, _expandedBounds.Height)), workArea);

        MinWidth = Math.Min(minimumWidth, workArea.Width);
        MinHeight = Math.Min(minimumHeight, workArea.Height);
        ResizeMode = _expandedResizeMode;
        SetCollapsedChrome(collapsed: false);
        CollapsedIconContent.Visibility = Visibility.Collapsed;
        ExpandedContent.Visibility = Visibility.Visible;
        ApplyWindowBounds(bounds);
        _lastRestoredBounds = bounds;
        _isIconCollapsed = false;
        UpdateWindowPin();
        WindowResizeHandles.IsHitTestVisible = true;
        UpdateGeometry();
        Activate();
        FocusNoteContent();
    }

    private Rect GetCurrentWorkArea()
    {
        var handle = new WindowInteropHelper(this).Handle;
        var compositionTarget = PresentationSource.FromVisual(this)?.CompositionTarget;
        if (handle == IntPtr.Zero || compositionTarget is null)
        {
            return SystemParameters.WorkArea;
        }

        var workArea = System.Windows.Forms.Screen.FromHandle(handle).WorkingArea;
        var bounds = new Rect(workArea.Left, workArea.Top, workArea.Width, workArea.Height);
        bounds.Transform(compositionTarget.TransformFromDevice);
        return bounds;
    }

    private void ApplyWindowBounds(Rect bounds)
    {
        _isUpdatingWindowBounds = true;
        try
        {
            Left = bounds.Left;
            Top = bounds.Top;
            Width = bounds.Width;
            Height = bounds.Height;
        }
        finally
        {
            _isUpdatingWindowBounds = false;
        }

        UpdateGeometry(bounds);
    }

    private void FitWindowToCurrentWorkArea()
    {
        if (WindowState != WindowState.Normal || !IsLoaded)
        {
            return;
        }

        var workArea = GetCurrentWorkArea();
        MinWidth = Math.Min(_isIconCollapsed ? CollapsedIconSize : NoteModel.MinWidth, workArea.Width);
        MinHeight = Math.Min(_isIconCollapsed ? CollapsedIconSize : ExpandedMinimumHeight, workArea.Height);
        var currentBounds = GetNormalWindowBounds();
        var fittedBounds = NoteWindowGeometry.FitToWorkArea(currentBounds, workArea);
        if (currentBounds != fittedBounds)
        {
            ApplyWindowBounds(fittedBounds);
        }
    }

    private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (HandleTabKey(e)) return;
        if (e.Key == Key.F2)
        {
            RenameNote();
            e.Handled = true;
        }
        else if (_isIconCollapsed && e.Key is Key.Enter or Key.Space)
        {
            RestoreFromIcon();
            Editor.Focus();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && DocumentView.HasOpenFlyout)
        {
            DocumentView.CloseOpenFlyout();
            e.Handled = true;
        }
    }

    private void WindowResizeThumb_DragStarted(object sender, DragStartedEventArgs e)
    {
        if (!CanResizeFromWindowEdges()
            || sender is not Thumb thumb
            || !Enum.TryParse(thumb.Tag as string, out _windowResizeEdge)
            || !NativeMethods.GetCursorPos(out _windowResizeStartPoint))
        {
            (sender as Thumb)?.CancelDrag();
            return;
        }

        DocumentView.CloseOpenFlyout();
        _windowResizeStartBounds = GetNormalWindowBounds();
        _windowResizeDpi = VisualTreeHelper.GetDpi(this);
        _windowResizeThumb = thumb;
        e.Handled = true;
    }

    private void WindowResizeThumb_DragDelta(object sender, DragDeltaEventArgs e)
    {
        if (!ReferenceEquals(sender, _windowResizeThumb)
            || !CanResizeFromWindowEdges()
            || !NativeMethods.GetCursorPos(out var point))
        {
            return;
        }

        // Screen coordinates remain stable when resizing from the top or left moves the window.
        var delta = new Vector(
            (point.X - _windowResizeStartPoint.X) / _windowResizeDpi.DpiScaleX,
            (point.Y - _windowResizeStartPoint.Y) / _windowResizeDpi.DpiScaleY);
        ApplyWindowBounds(NoteWindowGeometry.Resize(
            _windowResizeStartBounds, _windowResizeEdge, delta, new System.Windows.Size(MinWidth, MinHeight)));
        e.Handled = true;
    }

    private void WindowResizeThumb_DragCompleted(object sender, DragCompletedEventArgs e)
    {
        _windowResizeThumb = null;
        e.Handled = true;
    }

    private void SaveCollapsedIconPosition()
    {
        if (!double.IsFinite(Left) || !double.IsFinite(Top))
        {
            return;
        }

        _expandedBounds = new Rect(Left, Top, _expandedBounds.Width, _expandedBounds.Height);
        ViewModel.X = Left;
        ViewModel.Y = Top;
    }

    private void SetCollapsedChrome(bool collapsed)
    {
        if (collapsed)
        {
            WindowChrome.Background = System.Windows.Media.Brushes.Transparent;
            WindowChrome.Effect = null;
            return;
        }

        System.Windows.Data.BindingOperations.SetBinding(
            WindowChrome,
            Border.BackgroundProperty,
            new System.Windows.Data.Binding(nameof(NoteViewModel.BackgroundHex)));
        WindowChrome.Effect = WindowChromeShadow;
    }

    private void ColorButton_Click(object sender, RoutedEventArgs e) => DocumentView.ColorButton_Click(sender, e);

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        var handle = new WindowInteropHelper(this).Handle;
        ApplyTaskbarVisibility(showInTaskbar: false);
        _hwndSource = HwndSource.FromHwnd(handle);
        _hwndSource?.AddHook(WndProc);
    }

    private void ApplyTaskbarVisibility(bool showInTaskbar)
    {
        var handle = new WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero)
        {
            return;
        }

        var extendedStyle = NativeMethods.GetWindowLongPtr(handle, GwlExStyle).ToInt64();

        if (showInTaskbar)
        {
            extendedStyle &= ~WsExToolWindow;
            extendedStyle |= WsExAppWindow;
        }
        else
        {
            extendedStyle |= WsExToolWindow;
            extendedStyle &= ~WsExAppWindow;
        }

        NativeMethods.SetWindowLongPtr(handle, GwlExStyle, new IntPtr(extendedStyle));
        NativeMethods.SetWindowPos(
            handle,
            IntPtr.Zero,
            0,
            0,
            0,
            0,
            SwpNoMove | SwpNoSize | SwpNoZOrder | SwpNoActivate | SwpFrameChanged);
    }

    private void OnStateChanged(object? sender, EventArgs e)
    {
        if (WindowState == WindowState.Minimized && ShouldBlockMinimize())
        {
            QueueShowDesktopRecovery();
            return;
        }

        if (_isTaskbarMinimized && WindowState != WindowState.Minimized)
        {
            _isTaskbarMinimized = false;
            ShowInTaskbar = false;
            ApplyTaskbarVisibility(showInTaskbar: false);
        }
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmMoving && _trackingTitleDrag) UpdateTitleDropTarget();

        if (msg is WmDisplayChange or WmDpiChanged)
        {
            _windowResizeThumb?.CancelDrag();
            Dispatcher.BeginInvoke(FitWindowToCurrentWorkArea, DispatcherPriority.Loaded);
        }

        if (!ShouldBlockMinimize())
        {
            return IntPtr.Zero;
        }

        if (msg == WmSysCommand && (wParam.ToInt64() & 0xFFF0) == ScMinimize)
        {
            handled = true;
            QueueShowDesktopRecovery();
            return IntPtr.Zero;
        }

        if (msg == WmSize && wParam.ToInt32() == SizeMinimized)
        {
            handled = true;
            QueueShowDesktopRecovery();
            return IntPtr.Zero;
        }

        if (msg == WmShowWindow && wParam == IntPtr.Zero)
        {
            handled = true;
            QueueShowDesktopRecovery();
            return IntPtr.Zero;
        }

        if (msg == WmWindowPosChanging && lParam != IntPtr.Zero)
        {
            var windowPos = Marshal.PtrToStructure<WindowPos>(lParam);
            if ((windowPos.Flags & SwpHideWindow) != 0)
            {
                windowPos.Flags &= ~SwpHideWindow;
                windowPos.Flags |= SwpShowWindow | SwpNoActivate;
                Marshal.StructureToPtr(windowPos, lParam, fDeleteOld: false);

                handled = true;
                QueueShowDesktopRecovery();
                return IntPtr.Zero;
            }
        }

        return IntPtr.Zero;
    }

    private bool CanResizeFromWindowEdges()
    {
        return !_isIconCollapsed
            && WindowState == WindowState.Normal
            && ResizeMode is ResizeMode.CanResize or ResizeMode.CanResizeWithGrip;
    }

    private bool ShouldBlockMinimize()
    {
        return ViewModel.Visible
            && !_allowClose
            && !_isTaskbarMinimized
            && App.Current.KeepNotesVisibleAfterShowDesktop;
    }

    private void QueueShowDesktopRecovery()
    {
        if (ShouldBlockMinimize()) App.Current.RequestDesktopRecovery();
    }

    bool IDesktopRecoverableNote.CanRecoverAfterShowDesktop => ShouldBlockMinimize();

    bool IDesktopRecoverableNote.IsSuppressedByShell =>
        IsNativeWindowSuppressed(new WindowInteropHelper(this).Handle);

    void IDesktopRecoverableNote.RecoverAfterShowDesktop(bool restoreVisibility)
    {
        if (!ShouldBlockMinimize()) return;

        var handle = new WindowInteropHelper(this).Handle;
        if (restoreVisibility)
        {
            if (!IsVisible) Show();
            // SW_SHOWNOACTIVATE also restores a minimized native window. Let WPF
            // observe WM_SIZE instead of assigning WindowState and stealing focus.
            if (handle != IntPtr.Zero) NativeMethods.ShowWindowAsync(handle, SwShownoactivate);
        }

        RaiseWithoutActivation(showWindow: true);
    }

    internal void RaiseWithoutActivation(bool showWindow = false)
    {
        var handle = new WindowInteropHelper(this).Handle;
        if (handle != IntPtr.Zero)
            NativeMethods.SetWindowPos(handle, Topmost ? HwndTopmost : HwndTop, 0, 0, 0, 0,
                SwpNoMove | SwpNoSize | SwpNoActivate | SwpNoOwnerZOrder | (showWindow ? SwpShowWindow : 0));
    }

    private static bool IsNativeWindowSuppressed(IntPtr handle)
    {
        return handle != IntPtr.Zero
            && (NativeMethods.IsIconic(handle)
                || !NativeMethods.IsWindowVisible(handle)
                || NativeMethods.IsWindowCloaked(handle));
    }

    internal static bool IsShellDesktopForeground()
    {
        var foregroundWindow = NativeMethods.GetForegroundWindow();
        if (foregroundWindow == IntPtr.Zero)
        {
            return false;
        }

        var className = NativeMethods.GetWindowClassName(foregroundWindow);
        return string.Equals(className, "Progman", StringComparison.Ordinal)
            || string.Equals(className, "WorkerW", StringComparison.Ordinal)
            || string.Equals(className, "SHELLDLL_DefView", StringComparison.Ordinal);
    }

    private void UpdateGeometry(Rect? requestedBounds = null)
    {
        if (!IsLoaded || _isIconCollapsed || _isUpdatingWindowBounds || WindowState != WindowState.Normal)
        {
            return;
        }

        var bounds = requestedBounds ?? new Rect(Left, Top, ActualWidth, ActualHeight);
        if (double.IsFinite(bounds.Left))
        {
            ViewModel.X = bounds.Left;
        }

        if (double.IsFinite(bounds.Top))
        {
            ViewModel.Y = bounds.Top;
        }

        if (double.IsFinite(bounds.Width) && bounds.Width > 0)
        {
            ViewModel.Width = bounds.Width;
        }

        if (double.IsFinite(bounds.Height) && bounds.Height > 0)
        {
            ViewModel.Height = bounds.Height;
        }
    }

    private static bool IsInsideButton(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is System.Windows.Controls.Primitives.ButtonBase)
            {
                return true;
            }

            source = VisualTreeHelper.GetParent(source);
        }

        return false;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowPos
    {
        public IntPtr Hwnd;
        public IntPtr HwndInsertAfter;
        public int X;
        public int Y;
        public int Cx;
        public int Cy;
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct NativePoint
    {
        public NativePoint(int x, int y)
        {
            X = x;
            Y = y;
        }

        public int X { get; }

        public int Y { get; }
    }

    private static class NativeMethods
    {
        private const int DwmwaCloaked = 14;

        public static IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex)
        {
            return IntPtr.Size == 8
                ? GetWindowLongPtr64(hWnd, nIndex)
                : new IntPtr(GetWindowLong32(hWnd, nIndex));
        }

        public static IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong)
        {
            return IntPtr.Size == 8
                ? SetWindowLongPtr64(hWnd, nIndex, dwNewLong)
                : new IntPtr(SetWindowLong32(hWnd, nIndex, dwNewLong.ToInt32()));
        }

        public static bool IsWindowCloaked(IntPtr hWnd)
        {
            try
            {
                return DwmGetWindowAttribute(hWnd, DwmwaCloaked, out var cloaked, Marshal.SizeOf<int>()) == 0
                    && cloaked != 0;
            }
            catch
            {
                return false;
            }
        }

        public static string GetWindowClassName(IntPtr hWnd)
        {
            var className = new StringBuilder(256);
            return GetClassName(hWnd, className, className.Capacity) > 0
                ? className.ToString()
                : string.Empty;
        }

        [DllImport("user32.dll", EntryPoint = "GetWindowLong")]
        private static extern int GetWindowLong32(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr")]
        private static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "SetWindowLong")]
        private static extern int SetWindowLong32(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtr")]
        private static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

        [DllImport("user32.dll")]
        internal static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        internal static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        internal static extern bool ShowWindowAsync(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        internal static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        internal static extern bool GetCursorPos(out NativePoint lpPoint);

        [DllImport("user32.dll")]
        internal static extern IntPtr WindowFromPoint(NativePoint point);

        [DllImport("user32.dll")]
        internal static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);

        [DllImport("user32.dll")]
        internal static extern short GetAsyncKeyState(int virtualKey);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll")]
        internal static extern bool SetWindowPos(
            IntPtr hWnd,
            IntPtr hWndInsertAfter,
            int x,
            int y,
            int cx,
            int cy,
            uint uFlags);

        [DllImport("dwmapi.dll")]
        private static extern int DwmGetWindowAttribute(
            IntPtr hwnd,
            int dwAttribute,
            out int pvAttribute,
            int cbAttribute);
    }
}
