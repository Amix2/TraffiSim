using Unity.Entities;

/// <summary>
/// Selecting things, whatever they are. Runs for SelectTool and for every tool that has a ToolTarget:
/// click an object to open its tool; click empty ground, press Esc or lose the target to go back to SelectTool.
/// What can be clicked is decided by the systems in PickingSystemGroup.
/// </summary>
[UpdateInGroup(typeof(ToolSystemGroup))]
public partial class SelectToolSystem : SystemBase
{
    protected override void OnCreate()
    {
        RequireForUpdate(SystemAPI.QueryBuilder().WithAll<ActiveTool>().WithAny<SelectTool, ToolTarget>().Build());
        RequireForUpdate<PointerInput>();
        RequireForUpdate<PickResult>();
    }

    protected override void OnUpdate()
    {
        PointerInput pointer = SystemAPI.GetSingleton<PointerInput>();
        PickResult pick = SystemAPI.GetSingleton<PickResult>();
        bool hasTarget = SystemAPI.TryGetSingleton(out ToolTarget target);

        if (hasTarget && (pointer.CancelPressed || !EntityManager.Exists(target.Value)))
        {
            ToolUtility.Switch(EntityManager, new SelectTool());
            return;
        }

        if (!pointer.ClickedWorld)
            return;

        if (pick.HasTarget)
        {
            if (!hasTarget || pick.Target != target.Value)
                ToolUtility.Switch(EntityManager, pick.ToolPrefab, pick.Target);
        }
        else if (hasTarget)
        {
            ToolUtility.Switch(EntityManager, new SelectTool());
        }
    }
}
