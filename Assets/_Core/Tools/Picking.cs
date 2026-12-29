using Unity.Entities;

/// <summary>The object clicked this frame, if any. Singleton, filled by the systems in PickingSystemGroup.</summary>
public struct PickResult : IComponentData
{
    public Entity Target;
    public Entity ToolPrefab;   // the tool that edits Target
    public float Distance;      // from the camera, along the cursor ray

    public readonly bool HasTarget => Target != Entity.Null;

    /// <summary>Reports an object under the cursor. The one closest to the camera wins.</summary>
    public void Offer(Entity target, Entity toolPrefab, float distance)
    {
        if (HasTarget && distance >= Distance)
            return;

        Target = target;
        ToolPrefab = toolPrefab;
        Distance = distance;
    }
}

/// <summary>
/// To make a new kind of object selectable, add a system here that finds the object under the cursor
/// and calls PickResult.Offer. Runs only on frames when the world was clicked.
/// </summary>
[UpdateInGroup(typeof(ToolSystemGroup), OrderFirst = true)]
public partial class PickingSystemGroup : ComponentSystemGroup
{
    protected override void OnCreate()
    {
        base.OnCreate();
        EntityManager.CreateSingleton<PickResult>();
        RequireForUpdate<PointerInput>();
    }

    protected override void OnUpdate()
    {
        SystemAPI.SetSingleton(default(PickResult));
        if (SystemAPI.GetSingleton<PointerInput>().ClickedWorld)
            base.OnUpdate();
    }
}
