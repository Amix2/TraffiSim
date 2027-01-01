using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Mathematics;
using UnityEngine.UIElements;

/// <summary>
/// A group of controls in the ToolPanel. The controls hold no data: "get" is called every frame to show the current value,
/// "set" when the user changes it. Setters and button actions run just before OnToolUpdate, so they can freely change entities.
/// </summary>
public class ToolPanelSection : VisualElement
{
    private readonly List<Action> Refreshers = new();

    // What the user changed or clicked, waiting for ToolPanel.ApplyEdits. One queue for the whole panel.
    private readonly Queue<Action> Edits;

    internal ToolPanelSection(Queue<Action> edits)
    {
        Edits = edits;
    }

    /// <summary>Read-only text.</summary>
    public void AddValue(string name, Func<string> get)
    {
        VisualElement row = new();
        row.AddToClassList("toolPanelRow");
        row.Add(new Label(name));
        Label value = new();
        value.AddToClassList("toolPanelValue");
        row.Add(value);
        Add(row);
        Refreshers.Add(() => value.text = get());
    }

    /// <param name="enabledWhen">Optional. The button is grayed out while this returns false.</param>
    public void AddButton(string text, Action onClick, Func<bool> enabledWhen = null)
    {
        Button button = new(() => Edits.Enqueue(onClick)) { text = text };
        Add(button);
        if (enabledWhen != null)
            Refreshers.Add(() => button.SetEnabled(enabledWhen()));
    }

    public void AddSlider(string name, float min, float max, Func<float> get, Action<float> set)
    {
        AddField(new Slider(name, min, max) { showInputField = true }, get, set);
    }

    /// <summary>The value is set when the user presses Enter or leaves the field, not on every key.</summary>
    public void AddNumber(string name, Func<float> get, Action<float> set)
    {
        AddField(NewNumberField(name), get, set);
    }

    /// <summary>Two numbers, X and Y, like a position on the ground. Set when the user presses Enter or leaves either number.</summary>
    public void AddVector2(string name, Func<float2> get, Action<float2> set)
    {
        VisualElement row = new();
        row.AddToClassList("toolPanelVector");
        Label label = new(name);
        label.AddToClassList("unity-base-field__label"); // lines up with the other fields
        row.Add(label);
        Add(row);

        // Each number changes only its own part of the current value. Vector2Field sometimes brings back the old X when Y is set.
        AddField(NewNumberField("X"), () => get().x, x => set(new float2(x, get().y)), row);
        AddField(NewNumberField("Y"), () => get().y, y => set(new float2(get().x, y)), row);
    }

    /// <summary>The value is set when the user presses Enter or leaves the field, not on every key.</summary>
    public void AddText(string name, Func<string> get, Action<string> set)
    {
        AddField(new TextField(name) { isDelayed = true }, get, set);
    }

    public void AddToggle(string name, Func<bool> get, Action<bool> set)
    {
        AddField(new Toggle(name), get, set);
    }

    /// <summary>Choice from a drop-down list. get and set use the index in choices.</summary>
    public void AddDropdown(string name, IEnumerable<string> choices, Func<int> get, Action<int> set)
    {
        List<string> list = choices.ToList();
        AddField(new DropdownField(name) { choices = list }, () => list[get()], choice => set(list.IndexOf(choice)));
    }

    /// <summary>Choice from buttons next to each other, one is always active. get and set use the index in choices.</summary>
    public void AddButtonGroup(string name, IEnumerable<string> choices, Func<int> get, Action<int> set)
    {
        ToggleButtonGroup group = new(name);
        foreach (string choice in choices)
            group.Add(new Button { text = choice });

        int count = group.childCount;
        AddField(group,
            () => new ToggleButtonGroupState(1ul << get(), count),
            state => set(state.GetActiveOptions(stackalloc int[count])[0]));
    }

    /// <param name="get">From 0 to 1</param>
    public void AddProgress(string name, Func<float> get)
    {
        ProgressBar bar = new() { lowValue = 0, highValue = 1 };
        Add(bar);
        Refreshers.Add(() =>
        {
            bar.value = get();
            bar.title = $"{name} {bar.value:P0}";
        });
    }

    /// <param name="get">The message, or null to hide it</param>
    public void AddMessage(HelpBoxMessageType type, Func<string> get)
    {
        HelpBox box = new("", type);
        Add(box);
        Refreshers.Add(() =>
        {
            box.text = get();
            box.style.display = string.IsNullOrEmpty(box.text) ? DisplayStyle.None : DisplayStyle.Flex;
        });
    }

    /// <summary>Adds a part that the user can collapse. Fill the returned section.</summary>
    public ToolPanelSection AddFoldout(string name, bool isOpen = true)
    {
        Foldout foldout = new() { text = name, value = isOpen };
        ToolPanelSection section = new(Edits);
        foldout.Add(section);
        Add(foldout);
        Refreshers.Add(() =>
        {
            if (foldout.value)
                section.Refresh();
        });
        return section;
    }

    /// <summary>
    /// One row of controls per item. The rows are built again whenever the count changes.
    /// Controls should read the item by its index, not keep the item itself.
    /// </summary>
    public void AddList(Func<int> getCount, Action<ToolPanelSection, int> buildRow)
    {
        VisualElement list = new();
        List<ToolPanelSection> rows = new();
        Add(list);
        Refreshers.Add(() =>
        {
            int count = getCount();
            if (count != rows.Count)
            {
                list.Clear();
                rows.Clear();
                for (int i = 0; i < count; i++)
                {
                    ToolPanelSection row = new(Edits);
                    row.AddToClassList("toolPanelListRow");
                    buildRow(row, i);
                    list.Add(row);
                    rows.Add(row);
                }
            }

            foreach (ToolPanelSection row in rows)
                row.Refresh();
        });
    }

    internal void Refresh()
    {
        foreach (Action refresher in Refreshers)
            refresher();
    }

    private protected void RemoveControls()
    {
        Clear();
        Refreshers.Clear();
    }

    private static FloatField NewNumberField(string name)
    {
        return new FloatField(name) { isDelayed = true, formatString = "0.###" };
    }

    private void AddField<T>(BaseField<T> field, Func<T> get, Action<T> set, VisualElement parent = null)
    {
        field.RegisterValueChangedCallback(e =>
        {
            // Fields made of other fields also get the change events of their parts
            if (e.target != field)
                return;
            T value = e.newValue;
            Edits.Enqueue(() => set(value));
        });
        (parent ?? this).Add(field);

        Refreshers.Add(() =>
        {
            // Don't overwrite what the user is typing
            VisualElement editedText = TextEditing.GetEditedText(field.panel);
            if (editedText == null || !field.Contains(editedText))
                field.SetValueWithoutNotify(get());
        });
    }
}
