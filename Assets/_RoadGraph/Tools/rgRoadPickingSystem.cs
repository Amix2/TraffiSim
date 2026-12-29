using Unity.Entities;
using Unity.Mathematics;

/// <summary>Makes road segments selectable. Roads have no colliders, so this measures the distance to the lane curves.</summary>
[UpdateInGroup(typeof(PickingSystemGroup))]
public partial class RoadPickingSystem : SystemBase
{
    private EntityQuery ToolPrefab;

    protected override void OnCreate()
    {
        ToolPrefab = SystemAPI.QueryBuilder().WithAll<EditSegmentTool, Prefab>().Build();
    }

    protected override void OnUpdate()
    {
        PointerInput pointer = SystemAPI.GetSingleton<PointerInput>();
        if (!pointer.TryGetPointAtHeight(RoadLaneGeometry.SurfaceHeight, out float3 point))
            return;

        Entity closest = Entity.Null;
        float bestDistance = float.MaxValue;
        foreach (var (lanes, entity) in SystemAPI.Query<DynamicBuffer<RoadSegmentLane>>().WithEntityAccess())
        {
            foreach (RoadSegmentLane lane in lanes)
            {
                float halfWidth = EntityManager.GetComponentData<RoadLaneData>(lane.LaneEnt).LaneWidth / 2 + RoadLaneGeometry.EdgeMargin;
                float distance = BiarcQuery.Distance(RoadLaneGeometry.GetCenterline(EntityManager, lane.LaneEnt), point.xz);
                if (distance <= halfWidth && distance < bestDistance)
                {
                    bestDistance = distance;
                    closest = entity;
                }
            }
        }

        if (closest != Entity.Null)
        {
            SystemAPI.GetSingletonRW<PickResult>().ValueRW.Offer(
                closest, ToolPrefab.GetSingletonEntity(), math.distance(pointer.RayOrigin, point));
        }
    }
}
