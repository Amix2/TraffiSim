using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

/// <summary>Tells whether the UI is using the mouse or the keyboard. Elements with picking-mode="Ignore" don't count.</summary>
public class UIHoverManager : MonoBehaviour
{
    private UIDocument m_Document;

    public static UIHoverManager Instance { get; private set; }

    public bool IsPointerOverUI
    {
        get
        {
            IPanel panel = Panel;
            if (panel == null || Mouse.current == null)
                return false;

            Vector2 mouse = Mouse.current.position.ReadValue();
            mouse.y = Screen.height - mouse.y; // UI Toolkit counts from the top
            return panel.Pick(RuntimePanelUtils.ScreenToPanel(panel, mouse)) != null;
        }
    }

    /// <summary>True while the user is typing in a text field, so keys shouldn't do anything else.</summary>
    public bool IsTyping => TextEditing.GetEditedText(Panel) != null;

    private IPanel Panel => m_Document != null ? m_Document.rootVisualElement?.panel : null;

    public void FinishTyping()
    {
        TextEditing.Finish(Panel);
    }

    private void OnEnable()
    {
        Instance = this;
        m_Document = FindAnyObjectByType<UIDocument>();
    }

    private void OnDisable()
    {
        if (Instance == this) Instance = null;
    }
}
