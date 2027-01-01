using UnityEngine.UIElements;

public static class TextEditing
{
    /// <summary>The text the user is typing in, or null.</summary>
    public static VisualElement GetEditedText(IPanel panel)
    {
        // For a field made of other fields this is the outer one, like the slider and not the text field inside it
        if (panel?.focusController?.focusedElement is not VisualElement focused)
            return null;

        return focused.Query<TextElement>()
            .Where(text => text.hasFocusPseudoState && text.parent.ClassListContains(TextInputBaseField<string>.inputUssClassName))
            .First();
    }

    /// <summary>Ends typing, as if the user had left the field. The field sends its new value right away.</summary>
    public static void Finish(IPanel panel)
    {
        GetEditedText(panel)?.Blur();
    }
}
