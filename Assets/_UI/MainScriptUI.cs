using Crosstales.FB;
using Unity.Assertions;
using Unity.Entities;
using UnityEngine;
using UnityEngine.UIElements;

public class MainScriptUI : MonoBehaviour
{
    private IMasterSystem MasterSystem => World.DefaultGameObjectInjectionWorld.GetExistingSystemManaged<MasterSystem>();
    private Button LoadRoadJson;
    private Button SaveRoadJson;
    private Button LoadVehiclesJson;
    private Button SaveVehiclesJson;
    private RadioButtonGroup ToolsRadioButtons;
    private IntegerField NumOfCarsInput;

    private enum eSimTimeButton
    { Faster, Slower, Pause, Step, Play };

    private Button SimTimeFasterButton;
    private Button SimTimeSlowerButton;
    private Button SimTimePauseButton;
    private Button SimTimeStepButton;
    private Button SimTimePlayButton;

    private EntityQuery ActiveToolQuery;

    // Start is called before the first frame update
    private void Start()
    {
        var root = GetComponent<UIDocument>().rootVisualElement;

        // Tools put their own content in the panel
        VisualElement toolPanelSlot = root.Q<VisualElement>("ToolPanelSlot");
        Assert.IsNotNull(toolPanelSlot);
        World world = World.DefaultGameObjectInjectionWorld;
        ToolPanel toolPanel = world.GetExistingSystemManaged<ToolSystemGroup>().Panel;
        toolPanelSlot.Add(toolPanel);

        VisualElement middle = root.Q<VisualElement>("Middle");
        VisualElement toolbar = root.Q<VisualElement>("Toolbar");
        Assert.IsNotNull(middle);
        Assert.IsNotNull(toolbar);
        toolbar.AddManipulator(new DragAndSnap(toolbar.Q<Label>("ToolbarTitle"), middle));
        toolPanel.AddManipulator(new DragAndSnap(toolPanel.Title, middle));

        ActiveToolQuery = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ActiveTool>());

        LoadRoadJson = root.Q<Button>("LoadRoadJson");
        Assert.IsNotNull(LoadRoadJson);
        LoadRoadJson.clicked += OnLoadRoadJsonClicked;

        SaveRoadJson = root.Q<Button>("SaveRoadJson");
        Assert.IsNotNull(SaveRoadJson);
        SaveRoadJson.clicked += OnSaveRoadJsonClicked;

        LoadVehiclesJson = root.Q<Button>("LoadVehiclesJson");
        Assert.IsNotNull(LoadVehiclesJson);
        LoadVehiclesJson.clicked += OnLoadVehiclesJsonClicked;

        SaveVehiclesJson = root.Q<Button>("SaveVehiclesJson");
        Assert.IsNotNull(SaveVehiclesJson);
        SaveVehiclesJson.clicked += OnSaveVehiclesJsonClicked;

        ToolsRadioButtons = root.Q<RadioButtonGroup>("ToolRadioButtons");
        Assert.IsNotNull(ToolsRadioButtons);
        ToolsRadioButtons.RegisterValueChangedCallback(OnToolsRadioButtonsChanged);
        ToolsRadioButtons.SetValueWithoutNotify(0);

        NumOfCarsInput = root.Q<IntegerField>("NumOfCarsInput");
        Assert.IsNotNull(NumOfCarsInput);
        NumOfCarsInput.value = MasterSystem.GetVehicleCountLimit();
        NumOfCarsInput.RegisterValueChangedCallback(OnNumOfCarsInputChanged);

        SimTimePauseButton = root.Q<Button>("SimTimePause");
        Assert.IsNotNull(SimTimePauseButton);
        SimTimePauseButton.clicked += () => OnSimTimeClicked(eSimTimeButton.Pause);

        SimTimeFasterButton = root.Q<Button>("SimTimeFaster");
        Assert.IsNotNull(SimTimeFasterButton);
        SimTimeFasterButton.clicked += () => OnSimTimeClicked(eSimTimeButton.Faster);

        SimTimeSlowerButton = root.Q<Button>("SimTimeSlower");
        Assert.IsNotNull(SimTimeSlowerButton);
        SimTimeSlowerButton.clicked += () => OnSimTimeClicked(eSimTimeButton.Slower);

        SimTimeStepButton = root.Q<Button>("SimTimeStep");
        Assert.IsNotNull(SimTimeStepButton);
        SimTimeStepButton.clicked += () => OnSimTimeClicked(eSimTimeButton.Step);

        SimTimePlayButton = root.Q<Button>("SimTimePlay");
        Assert.IsNotNull(SimTimePlayButton);
        SimTimePlayButton.clicked += () => OnSimTimeClicked(eSimTimeButton.Play);
    }

    private void Update()
    {
        NumOfCarsInput.value = MasterSystem.GetVehicleCountLimit();
        ToolsRadioButtons.SetValueWithoutNotify(GetActiveToolButton());
    }

    /// <summary>Index of the active tool's button, or -1 if it has none, like the tools opened by clicking an object.</summary>
    private int GetActiveToolButton()
    {
        EntityManager entityManager = World.DefaultGameObjectInjectionWorld.EntityManager;
        if (!ActiveToolQuery.TryGetSingletonEntity<ActiveTool>(out Entity tool))
            return -1;
        if (entityManager.HasComponent<SelectTool>(tool))
            return (int)eToolType.Select;
        if (entityManager.HasComponent<DebugTool>(tool))
            return (int)eToolType.Debug;
        return -1;
    }

    private void OnLoadRoadJsonClicked()
    {
        try
        {
            var extensions = new[]
            {
                new ExtensionFilter("Road files", "json")
            };
            string[] paths = FileBrowser.Instance.OpenFiles("Open file", "", "", extensions);

            string path = paths[0];
            if (path.Length != 0)
            {
                ConsoleLogUI.Log("Laod road from file: " + path);
                MasterSystem.MessageQueue.Add(new LoadRoadFromJsonMsg(path));
            }
        }
        catch (System.Exception)
        {
        }
    }

    private void OnSaveRoadJsonClicked()
    {
        try
        {
            string path = FileBrowser.Instance.SaveFile("Choose file to save", "", "", "json");

            if (path.Length != 0)
            {
                ConsoleLogUI.Log("Save road from file: " + path);
                MasterSystem.MessageQueue.Add(new SaveRoadFromJsonMsg(path));
            }
        }
        catch (System.Exception)
        {
        }
    }

    private void OnLoadVehiclesJsonClicked()
    {
        try
        {
            var extensions = new[] {
            new ExtensionFilter("Vehicles files", "json")
            };
            string[] paths = FileBrowser.Instance.OpenFiles("Open file", "", "", extensions);

            string path = paths[0];
            if (path.Length != 0)
            {
                ConsoleLogUI.Log("Load Vehicles from file: " + path);
                MasterSystem.MessageQueue.Add(new LoadVehiclesFromJsonFileMsg(path));
            }
        }
        catch (System.Exception)
        {
        }
    }

    private void OnSaveVehiclesJsonClicked()
    {
        try
        {
            string path = FileBrowser.Instance.SaveFile("Choose file to save", "", "", "json");

            if (path.Length != 0)
            {
                ConsoleLogUI.Log("Save Vehicles from file: " + path);
                MasterSystem.MessageQueue.Add(new SaveVehiclesFromJsonMsg(path));
            }
        }
        catch (System.Exception)
        {
        }
    }

    private void OnToolsRadioButtonsChanged(ChangeEvent<int> button)
    {
        int selected = button.newValue;
        MasterSystem.MessageQueue.Add(new ChangeToolMsg((eToolType)selected));
    }

    private void OnNumOfCarsInputChanged(ChangeEvent<int> button)
    {
        int selected = button.newValue;
        ConsoleLogUI.Log($"Number of cars changed to {selected}");
        MasterSystem.SetVehicleCountLimit(selected);
    }

    private void OnSimTimeClicked(eSimTimeButton button)
    {
        SimTimeChangeMessage.Type type = (SimTimeChangeMessage.Type)button;
        switch (button)
        {
            case eSimTimeButton.Faster:
                type = SimTimeChangeMessage.Type.Faster;
                break;

            case eSimTimeButton.Slower:
                type = SimTimeChangeMessage.Type.Slower;
                break;

            case eSimTimeButton.Pause:
                type = SimTimeChangeMessage.Type.Pause;
                break;

            case eSimTimeButton.Play:
                type = SimTimeChangeMessage.Type.Play;
                break;

            case eSimTimeButton.Step:
                type = SimTimeChangeMessage.Type.Step;
                break;
        }

        MasterSystem.MessageQueue.Add(new SimTimeChangeMessage(type));
    }
}