using System.Windows;
using DeskStickyNotes.ViewModels;
using DeskStickyNotes.Views;

namespace DeskStickyNotes;

public partial class App
{
    private readonly Dictionary<Guid, NoteEditorView> _editors = new();
    private int _nextNoteNumber;

    private NoteEditorView EditorFor(NoteViewModel note)
    {
        if (!_editors.TryGetValue(note.Id, out var editor))
        {
            editor = new NoteEditorView(note);
            _editors.Add(note.Id, editor);
        }
        return editor;
    }

    private List<NoteViewModel> TabsOf(NoteViewModel note) =>
        note.ToModel().TabGroupId is Guid group
            ? _notes.Where(item => item.ToModel().TabGroupId == group).OrderBy(item => item.ToModel().TabIndex).ToList()
            : [note];

    private static NoteViewModel? SelectedVisible(IEnumerable<NoteViewModel> tabs) =>
        tabs.FirstOrDefault(tab => tab.Visible && tab.ToModel().IsSelectedTab) ?? tabs.FirstOrDefault(tab => tab.Visible);

    private static void SetTabOrder(IReadOnlyList<NoteViewModel> tabs, Guid? group)
    {
        var id = tabs.Count > 1 ? group ?? Guid.NewGuid() : (Guid?)null;
        for (var i = 0; i < tabs.Count; i++)
        {
            var model = tabs[i].ToModel();
            model.TabGroupId = id;
            model.TabIndex = i;
            if (id is null) model.IsSelectedTab = false;
        }
    }

    private void RestoreVisibleWindows()
    {
        foreach (var group in _notes.GroupBy(note => note.ToModel().TabGroupId ?? note.Id))
        {
            var tabs = group.OrderBy(note => note.ToModel().TabIndex).ToList();
            SetTabOrder(tabs, tabs[0].ToModel().TabGroupId);
            if (SelectedVisible(tabs) is { } selected) ShowNoteWindow(selected, activate: false);
        }
    }

    private void PresentTab(NoteWindow window, IReadOnlyList<NoteViewModel> tabs, NoteViewModel selected)
    {
        foreach (var tab in tabs)
        {
            _noteWindows[tab.Id] = window;
            tab.ToModel().IsSelectedTab = tabs.Count > 1 && tab == selected;
        }
        window.SelectEditor(selected, EditorFor(selected));
        window.SetTabStrip(tabs);
        if (window.IsActive) _lastActivatedNoteId = selected.Id;
    }

    internal void SelectTab(NoteViewModel note)
    {
        ShowNoteWindow(note, activate: true);
        _noteWindows[note.Id].ExpandForTab();
        SaveAll();
    }

    internal void CreateTab(NoteViewModel anchor)
    {
        var tabs = TabsOf(anchor);
        var note = CreateViewModel(CreateDefaultNote());
        _notes.Add(note);
        tabs.Insert(tabs.IndexOf(anchor) + 1, note);
        SetTabOrder(tabs, anchor.ToModel().TabGroupId);
        SelectTab(note);
    }

    internal IEnumerable<NoteViewModel> OtherTabWindows(NoteViewModel source) =>
        _notes.Except(TabsOf(source)).GroupBy(note => note.ToModel().TabGroupId ?? note.Id)
            .Select(group => SelectedVisible(group) ?? group.First());

    internal NoteViewModel? FindTab(Guid id) => _notes.FirstOrDefault(note => note.Id == id);

    internal void MoveTab(NoteViewModel note, NoteViewModel target, bool before = false)
    {
        if (note == target) return;
        var destination = TabsOf(target);
        if (!destination.Remove(note))
        {
            // Establish the destination's bounds before adopting the moving editor.
            if (!_noteWindows.ContainsKey(target.Id)) ShowNoteWindow(target, activate: false);
            target.Visible = true;
            RemoveFromWindow(note);
        }
        destination.Insert(destination.IndexOf(target) + (before ? 0 : 1), note);
        SetTabOrder(destination, target.ToModel().TabGroupId);
        SelectTab(note);
    }

    internal void DetachTab(NoteViewModel note, System.Windows.Point? position = null)
    {
        if (note.ToModel().TabGroupId is null) return;
        var anchor = _noteWindows.TryGetValue(note.Id, out var host) ? host.ViewModel : note;
        var bounds = new Rect(anchor.X, anchor.Y, anchor.Width, anchor.Height);
        RemoveFromWindow(note);
        note.X = position?.X ?? bounds.X + 32;
        note.Y = position?.Y ?? bounds.Y + 32;
        note.Width = bounds.Width;
        note.Height = bounds.Height;
        SelectTab(note);
    }

    private void RemoveFromWindow(NoteViewModel note)
    {
        var tabs = TabsOf(note);
        var group = note.ToModel().TabGroupId;
        var index = tabs.IndexOf(note);
        tabs.RemoveAt(index);
        SetTabOrder(tabs, group);
        SetTabOrder([note], null);
        if (!_noteWindows.Remove(note.Id, out var window)) return;
        var next = window.ViewModel != note && window.ViewModel.Visible ? window.ViewModel :
            tabs.Skip(index).FirstOrDefault(tab => tab.Visible) ?? tabs.LastOrDefault(tab => tab.Visible);
        if (next is null) window.CloseForTabMove();
        else PresentTab(window, tabs, next);
    }
}
