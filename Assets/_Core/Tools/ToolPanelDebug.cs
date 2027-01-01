using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine.UIElements;

/// <summary>Shows every control the tool panel has. The values are made up and change nothing in the world.</summary>
public static class ToolPanelDebug
{
    public static void AddAllControls(ToolPanel panel)
    {
        string lastChange = "nothing yet";
        int clicks = 0;
        float slider = 3.5f;
        float number = 12;
        float2 position = new(10, -30);
        string text = "Main Street";
        bool toggle = true;
        int dropdown = 0;
        int mode = 0;
        List<float> widths = new() { 3, 3.5f };

        string[] roadTypes = { "Street", "Avenue", "Highway" };
        string[] modes = { "Move", "Rotate", "Curve" };

        ToolPanelSection debug = panel.AddFoldout("Debug: all controls");
        debug.AddValue("Last change", () => lastChange);
        debug.AddButton("Button", () => lastChange = $"button, {++clicks}x");
        debug.AddButton("Button, needs the toggle", () => lastChange = "second button", () => toggle);
        debug.AddSlider("Slider", 0, 10, () => slider, value => { slider = value; lastChange = $"slider {value:F2}"; });
        debug.AddNumber("Number", () => number, value => { number = value; lastChange = $"number {value}"; });
        debug.AddVector2("Position", () => position, value => { position = value; lastChange = $"position {value.x}, {value.y}"; });
        debug.AddText("Text", () => text, value => { text = value; lastChange = $"text {value}"; });
        debug.AddToggle("Toggle", () => toggle, value => { toggle = value; lastChange = $"toggle {value}"; });
        debug.AddDropdown("Dropdown", roadTypes, () => dropdown, value => { dropdown = value; lastChange = $"dropdown {roadTypes[value]}"; });
        debug.AddButtonGroup("Button group", modes, () => mode, value => { mode = value; lastChange = $"group {modes[value]}"; });
        debug.AddProgress("Slider at", () => slider / 10);
        debug.AddMessage(HelpBoxMessageType.Info, () => "Move the slider above 8 to see a warning.");
        debug.AddMessage(HelpBoxMessageType.Warning, () => slider > 8 ? "The slider is above 8." : null);

        ToolPanelSection list = debug.AddFoldout("List");
        list.AddList(() => widths.Count, (row, i) =>
        {
            row.AddNumber($"Item {i + 1}", () => widths[i], value => { widths[i] = value; lastChange = $"item {i + 1} {value}"; });
            row.AddButton("Delete", () => { widths.RemoveAt(i); lastChange = $"item {i + 1} deleted"; });
        });
        list.AddButton("Add item", () => { widths.Add(3); lastChange = "item added"; }, () => widths.Count < 6);
    }
}
