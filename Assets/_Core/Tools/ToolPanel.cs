using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

/// <summary>
/// The part of the UI that belongs to the active tool. Tools fill it in ToolSystemBase.BuildPanel.
/// There is one, owned by ToolSystemGroup; the main UI only places it on screen. Styled in Main.uss.
/// </summary>
public class ToolPanel : ToolPanelSection
{
    private readonly ScrollView Content = new();
    private readonly Queue<Action> Edits;
    private object Owner;
    private Func<bool> CanEdit;

    /// <summary>Stays in place when another tool fills the panel, so the panel can be dragged by it.</summary>
    public Label Title { get; } = new();

    public override VisualElement contentContainer => Content;

    public ToolPanel() : this(new Queue<Action>())
    { }

    private ToolPanel(Queue<Action> edits) : base(edits)
    {
        Edits = edits;
        AddToClassList("panel");
        AddToClassList("toolPanel");
        Title.AddToClassList("panelTitle");
        hierarchy.Add(Title);
        hierarchy.Add(Content);
        style.display = DisplayStyle.None;
    }

    /// <summary>Empties the panel for a new owner.</summary>
    /// <param name="canEdit">When false, the user's changes are dropped, because what they would change is gone</param>
    internal void Open(object owner, Func<bool> canEdit)
    {
        Reset();
        Owner = owner;
        CanEdit = canEdit;
    }

    /// <summary>Does nothing if another tool has already taken over the panel.</summary>
    internal void Close(object owner)
    {
        if (Owner != owner)
            return;
        Reset();
        Owner = null;
        CanEdit = null;
    }

    /// <summary>Runs what the user changed or clicked since the last call.</summary>
    internal void ApplyEdits()
    {
        // Checked every time, because an edit can close the tool or delete the target
        while (Edits.TryDequeue(out Action edit))
        {
            if (CanEdit != null && CanEdit())
                edit();
        }
    }

    /// <summary>Called before the tool is closed, so a value that is still being typed isn't lost.</summary>
    internal void FinishEdits()
    {
        TextEditing.Finish(Content.panel);
        ApplyEdits();
    }

    internal void RefreshAll()
    {
        Refresh();
        style.display = Title.text != "" || childCount > 0 ? DisplayStyle.Flex : DisplayStyle.None;
    }

    private void Reset()
    {
        Title.text = "";
        RemoveControls();
        Edits.Clear();
        style.display = DisplayStyle.None;
    }
}
