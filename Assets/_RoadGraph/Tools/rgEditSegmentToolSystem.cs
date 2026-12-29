using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

/// <summary>Edits the road segment in ToolTarget.</summary>
public struct EditSegmentTool : IComponentData
{ }

/// <summary>For now it only highlights the segment; handles come next. SelectToolSystem opens and closes the tool.</summary>
public partial class EditSegmentToolSystem : ToolSystemBase<EditSegmentTool>
{
    protected override void OnToolUpdate(Entity tool, Entity target)
    {
        DrawHighlight(target);
    }

    private void DrawHighlight(RoadSegmentEnt segment)
    {
        const float Spacing = 0.5f;
        DrawShapesSystem drawer = World.GetExistingSystemManaged<DrawShapesSystem>();

        foreach (RoadSegmentLane lane in EntityManager.GetBuffer<RoadSegmentLane>(segment, isReadOnly: true))
        {
            Biarc centerline = RoadLaneGeometry.GetCenterline(EntityManager, lane.LaneEnt);
            int count = math.max(1, (int)math.ceil(centerline.Length / Spacing));
            for (int i = 0; i <= count; i++)
            {
                float2 pos = centerline.EvaluateFract((float)i / count).Pos;
                drawer.DrawSphere(Color.yellow, new float3(pos.x, RoadLaneGeometry.SurfaceHeight + 0.1f, pos.y), new float3(0.2f));
            }
        }
    }
}
