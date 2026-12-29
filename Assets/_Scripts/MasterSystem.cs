using Unity.Entities;
using Unity.Physics;

[UpdateBefore(typeof(BeginSimulationEntityCommandBufferSystem))]
[UpdateBefore(typeof(ToolSystemGroup))]
[UpdateInGroup(typeof(SimulationSystemGroup), OrderFirst = true)]
public partial class MasterSystem : SystemBase, IMasterSystem
{
    public MessageQueue MessageQueue;
    MessageQueue IMasterSystem.MessageQueue => MessageQueue;

    protected override void OnUpdate()
    {
        MessageQueue.Execute(this);

        // There is always an active tool
        if (!SystemAPI.HasSingleton<ActiveTool>())
            ToolUtility.Switch(EntityManager, new SelectTool());
    }

    public CollisionWorld CollisionWorld => SystemAPI.GetSingleton<PhysicsWorldSingleton>().CollisionWorld;

    public EntityCommandBuffer CreateBeginSimulationEntityCommandBufferSystem()
    { return World.GetOrCreateSystemManaged<BeginSimulationEntityCommandBufferSystem>().CreateCommandBuffer(); }

    protected override void OnCreate()
    {
        MessageQueue = new MessageQueue();
    }

    public int GetVehicleCountLimit()
    {
        if (SystemAPI.HasSingleton<SimConfigComponent>())
            return SystemAPI.GetSingleton<SimConfigComponent>().VehicleCountLimit;
        return -1;
    }

    public void SetVehicleCountLimit(int count)
    {
        var simConfig = SystemAPI.GetSingleton<SimConfigComponent>();
        simConfig.VehicleCountLimit = count;
        SystemAPI.SetSingleton(simConfig);
    }

    public T GetSingletonComponent<T>() where T : unmanaged, IComponentData
    {
        return SystemAPI.GetSingleton<T>();
    }

    public void SetSingletonComponent<T>(T value) where T : unmanaged, IComponentData
    {
        SystemAPI.SetSingleton(value);
    }
}