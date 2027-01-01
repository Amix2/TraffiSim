using Unity.Entities;

/// <summary>
/// Base for the system of a tool that is opened from a prefab. Creates the prefab and runs only while the tool is active.
/// Derived systems inherit the update attributes.
/// </summary>
[UpdateInGroup(typeof(ToolSystemGroup))]
[UpdateAfter(typeof(SelectToolSystem))]
public abstract partial class ToolSystemBase<TTool> : SystemBase where TTool : unmanaged, IComponentData
{
    private EntityQuery ActiveToolQuery;
    private Entity OpenedTool;
    private ToolPanel Panel;

    protected override void OnCreate()
    {
        ActiveToolQuery = GetEntityQuery(ComponentType.ReadOnly<ActiveTool>(), ComponentType.ReadOnly<TTool>());
        RequireForUpdate(ActiveToolQuery);
        Panel = World.GetOrCreateSystemManaged<ToolSystemGroup>().Panel;
        SetupPrefab(ToolUtility.CreatePrefab<TTool>(EntityManager));
    }

    protected sealed override void OnUpdate()
    {
        Entity tool = ActiveToolQuery.GetSingletonEntity();
        Entity target = EntityManager.HasComponent<ToolTarget>(tool)
            ? EntityManager.GetComponentData<ToolTarget>(tool).Value
            : Entity.Null;

        // Every switch creates a new entity, so a different entity means the tool was just opened
        if (tool != OpenedTool)
        {
            OpenedTool = tool;
            OnToolOpened(tool, target);
            Panel.Open(this, () => IsAlive(tool, target));
            BuildPanel(Panel, tool, target);
        }

        Panel.ApplyEdits();
        if (!IsAlive(tool, target))
            return; // closed or deleted by a button in the panel

        OnToolUpdate(tool, target);
        Panel.RefreshAll();
    }

    private bool IsAlive(Entity tool, Entity target)
    {
        return EntityManager.Exists(tool) && (target == Entity.Null || EntityManager.Exists(target));
    }

    /// <summary>Runs when the tool is closed.</summary>
    protected override void OnStopRunning()
    {
        Panel.Close(this);
    }

    /// <summary>Optional. Called once: add the components and buffers that every instance of the tool starts with.</summary>
    protected virtual void SetupPrefab(Entity prefab) { }

    /// <summary>
    /// Optional. Called each time the tool is opened, before its first update. For things that depend on the target,
    /// like handles. Create them with ToolUtility.SpawnOwned, so they are destroyed with the tool.
    /// </summary>
    protected virtual void OnToolOpened(Entity tool, Entity target) { }

    /// <summary>Optional. Called each time the tool is opened: add what the tool shows in the UI. Left empty, no panel is shown.</summary>
    protected virtual void BuildPanel(ToolPanel panel, Entity tool, Entity target) { }

    /// <summary>Called every frame while the tool is active.</summary>
    /// <param name="target">The edited object, or Null if the tool has none</param>
    protected abstract void OnToolUpdate(Entity tool, Entity target);
}
