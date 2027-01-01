using Unity.Entities;

public static class ToolUtility
{
    /// <summary>
    /// Replaces the active tool with a simple one that has no prefab and no target.
    /// Everything in the old tool's LinkedEntityGroup is destroyed with it.
    /// This is a structural change: call it last in a system's update.
    /// </summary>
    public static Entity Switch<T>(EntityManager entityManager, T tool) where T : unmanaged, IComponentData
    {
        DestroyActiveTool(entityManager);

        Entity entity = entityManager.CreateEntity(ComponentType.ReadWrite<ActiveTool>());
        entityManager.AddComponentData(entity, tool);
        entityManager.AddBuffer<LinkedEntityGroup>(entity).Add(entity); // must contain the entity itself first
        entityManager.SetName(entity, typeof(T).Name);
        return entity;
    }

    /// <summary>Same, for a tool made from a prefab that edits the given object.</summary>
    public static Entity Switch(EntityManager entityManager, Entity toolPrefab, Entity target)
    {
        DestroyActiveTool(entityManager);

        Entity entity = entityManager.Instantiate(toolPrefab);
        entityManager.AddComponentData(entity, new ToolTarget { Value = target });
        return entity;
    }

    /// <summary>Creates a tool prefab. Find it with a query for T and Prefab; other queries ignore it.</summary>
    public static Entity CreatePrefab<T>(EntityManager entityManager) where T : unmanaged, IComponentData
    {
        Entity prefab = entityManager.CreateEntity(
            ComponentType.ReadWrite<Prefab>(), ComponentType.ReadWrite<ActiveTool>(), ComponentType.ReadWrite<T>());
        entityManager.AddBuffer<LinkedEntityGroup>(prefab).Add(prefab); // must contain the entity itself first
        entityManager.SetName(prefab, typeof(T).Name);
        return prefab;
    }

    /// <summary>Instantiates a prefab that is destroyed together with the tool.</summary>
    public static Entity SpawnOwned(EntityManager entityManager, Entity tool, Entity prefab)
    {
        Entity entity = entityManager.Instantiate(prefab);
        entityManager.GetBuffer<LinkedEntityGroup>(tool).Add(entity);
        return entity;
    }

    private static void DestroyActiveTool(EntityManager entityManager)
    {
        entityManager.World.GetExistingSystemManaged<ToolSystemGroup>()?.Panel.FinishEdits();

        using EntityQuery query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<ActiveTool>());
        if (query.TryGetSingletonEntity<ActiveTool>(out Entity oldTool))
            entityManager.DestroyEntity(oldTool);
    }
}
