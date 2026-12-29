using System;
using System.Diagnostics;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Optional vertex channels. Position is always present.</summary>
[Flags]
public enum VertexChannels : byte
{
    None = 0,
    Normals = 1 << 0,
    UV0 = 1 << 1,
    All = Normals | UV0
}

/// <summary>Settings for EditableMesh.Optimize.</summary>
public struct OptimizeSettings
{
    /// <summary>Vertices closer than this (world units) can merge. 0 = only bit-identical positions.</summary>
    public float positionTolerance;

    /// <summary>Vertices whose normals differ by more than this angle are kept separate (preserves hard edges).</summary>
    public float normalAngleDegrees;

    /// <summary>Vertices whose UVs differ by more than this are kept separate (preserves UV seams). 0 = exact.</summary>
    public float uvTolerance;

    /// <summary>Drop triangles that collapse (two corners become the same vertex) after merging.</summary>
    public bool removeDegenerateTriangles;

    /// <summary>Drop vertices that no triangle references.</summary>
    public bool removeUnusedVertices;

    public static OptimizeSettings Default => new OptimizeSettings
    {
        positionTolerance = 1e-5f,
        normalAngleDegrees = 1f,
        uvTolerance = 1e-5f,
        removeDegenerateTriangles = true,
        removeUnusedVertices = true
    };
}

/// <summary>
/// Burst-friendly editable CPU mesh. Build it in jobs or on the main thread, then convert it to a UnityEngine.Mesh.
///
/// Layout: each channel is its own vertex stream (positions = stream 0, then normals, then uv),
/// so disabled channels cost nothing on the GPU side.
///
/// Note: this is a struct wrapping native containers. Copies share the same underlying data,
/// which is what lets you pass it into jobs. Dispose it exactly once.
/// Winding: Unity treats clockwise triangles (seen from the front) as front faces.
/// </summary>
public struct EditableMesh : IDisposable
{
    public NativeList<float3> positions;
    public NativeList<float3> normals;   // only filled when HasNormals
    public NativeList<float2> uvs;       // only filled when HasUVs
    public NativeList<int> indices;   // triangle list, all submeshes back-to-back
    public NativeList<int> subMeshStarts; // first index of each submesh; [0] is always 0

    private readonly VertexChannels channels;

    // ---------------------------------------------------------------- lifetime

    public EditableMesh(VertexChannels channels, Allocator allocator, int vertexCapacity = 64, int indexCapacity = 192)
    {
        this.channels = channels;
        positions = new NativeList<float3>(vertexCapacity, allocator);
        normals = new NativeList<float3>((channels & VertexChannels.Normals) != 0 ? vertexCapacity : 0, allocator);
        uvs = new NativeList<float2>((channels & VertexChannels.UV0) != 0 ? vertexCapacity : 0, allocator);
        indices = new NativeList<int>(indexCapacity, allocator);
        subMeshStarts = new NativeList<int>(1, allocator);
        subMeshStarts.Add(0);
    }

    public bool IsCreated => positions.IsCreated;

    public void Dispose()
    {
        if (positions.IsCreated) positions.Dispose();
        if (normals.IsCreated) normals.Dispose();
        if (uvs.IsCreated) uvs.Dispose();
        if (indices.IsCreated) indices.Dispose();
        if (subMeshStarts.IsCreated) subMeshStarts.Dispose();
    }

    public JobHandle Dispose(JobHandle dependency)
    {
        var h = positions.Dispose(dependency);
        h = JobHandle.CombineDependencies(h, normals.Dispose(dependency), uvs.Dispose(dependency));
        h = JobHandle.CombineDependencies(h, indices.Dispose(dependency), subMeshStarts.Dispose(dependency));
        return h;
    }

    /// <summary>Removes all geometry but keeps the allocated memory and the channel setup.</summary>
    public void Clear()
    {
        positions.Clear();
        normals.Clear();
        uvs.Clear();
        indices.Clear();
        subMeshStarts.Clear();
        subMeshStarts.Add(0);
    }

    // ---------------------------------------------------------------- info

    public VertexChannels Channels => channels;
    public bool HasNormals => (channels & VertexChannels.Normals) != 0;
    public bool HasUVs => (channels & VertexChannels.UV0) != 0;
    public int VertexCount => positions.Length;
    public int IndexCount => indices.Length;
    public int TriangleCount => indices.Length / 3;
    public int SubMeshCount => subMeshStarts.Length;

    public void Reserve(int vertexCount, int indexCount)
    {
        int v = positions.Length + vertexCount;
        if (positions.Capacity < v) positions.Capacity = v;
        if (HasNormals && normals.Capacity < v) normals.Capacity = v;
        if (HasUVs && uvs.Capacity < v) uvs.Capacity = v;
        int i = indices.Length + indexCount;
        if (indices.Capacity < i) indices.Capacity = i;
    }

    // ---------------------------------------------------------------- vertices

    /// <summary>
    /// Adds a vertex and returns its index. Normal and uv are ignored for channels that are disabled.
    /// Enabled channels you don't pass get the default value (zero).
    /// </summary>
    public int AddVertex(float3 position, float3 normal = default, float2 uv = default)
    {
        positions.Add(position);
        if (HasNormals) normals.Add(normal);
        if (HasUVs) uvs.Add(uv);
        return positions.Length - 1;
    }

    public int AddVertex(float3 position, float2 uv) => AddVertex(position, default, uv);

    public float3 GetPosition(int i) => positions[i];

    public void SetPosition(int i, float3 p) => positions[i] = p;

    public float3 GetNormal(int i)
    { CheckChannel(HasNormals); return normals[i]; }

    public void SetNormal(int i, float3 n)
    { CheckChannel(HasNormals); normals[i] = n; }

    public float2 GetUV(int i)
    { CheckChannel(HasUVs); return uvs[i]; }

    public void SetUV(int i, float2 uv)
    { CheckChannel(HasUVs); uvs[i] = uv; }

    // ---------------------------------------------------------------- triangles / submeshes

    public void AddTriangle(int a, int b, int c)
    {
        indices.Add(a);
        indices.Add(b);
        indices.Add(c);
    }

    /// <summary>Quad a-b-c-d in clockwise order (as seen from the front) becomes triangles (a,b,c) and (a,c,d).</summary>
    public void AddQuad(int a, int b, int c, int d)
    {
        AddTriangle(a, b, c);
        AddTriangle(a, c, d);
    }

    /// <summary>
    /// Starts a new submesh (one material slot). Triangles added after this go into it.
    /// Does nothing if the current submesh is still empty.
    /// </summary>
    public void BeginSubMesh()
    {
        if (subMeshStarts[subMeshStarts.Length - 1] != indices.Length)
            subMeshStarts.Add(indices.Length);
    }

    public int2 GetSubMeshRange(int subMesh)
    {
        int start = subMeshStarts[subMesh];
        int end = subMesh + 1 < subMeshStarts.Length ? subMeshStarts[subMesh + 1] : indices.Length;
        return new int2(start, end - start); // (firstIndex, indexCount)
    }

    // ---------------------------------------------------------------- utilities

    /// <summary>Area-weighted smooth normals. Requires the Normals channel.</summary>
    public void RecalculateNormals()
    {
        CheckChannel(HasNormals);
        int vCount = positions.Length;
        normals.ResizeUninitialized(vCount);
        for (int i = 0; i < vCount; i++) normals[i] = float3.zero;

        for (int t = 0; t + 2 < indices.Length; t += 3)
        {
            int a = indices[t], b = indices[t + 1], c = indices[t + 2];
            float3 pa = positions[a];
            // Unity is clockwise-front, so (b-a)x(c-a) points away from the front face; flip it.
            float3 n = math.cross(positions[c] - pa, positions[b] - pa); // length = 2 * area -> area weighting
            normals[a] += n;
            normals[b] += n;
            normals[c] += n;
        }

        for (int i = 0; i < vCount; i++)
            normals[i] = math.normalizesafe(normals[i], new float3(0, 1, 0));
    }

    public Bounds CalculateBounds()
    {
        if (positions.Length == 0) return default;
        float3 min = positions[0], max = positions[0];
        for (int i = 1; i < positions.Length; i++)
        {
            min = math.min(min, positions[i]);
            max = math.max(max, positions[i]);
        }
        return new Bounds((min + max) * 0.5f, max - min);
    }

    /// <summary>Appends another mesh (with the same channels), offsetting its indices. It goes into the current submesh.</summary>
    public void Append(in EditableMesh other)
    {
        CheckSameChannels(other.channels);
        int offset = positions.Length;
        positions.AddRange(other.positions.AsArray());
        if (HasNormals) normals.AddRange(other.normals.AsArray());
        if (HasUVs) uvs.AddRange(other.uvs.AsArray());
        for (int i = 0; i < other.indices.Length; i++)
            indices.Add(other.indices[i] + offset);
    }

    // ---------------------------------------------------------------- optimize

    /// <summary>
    /// Merges duplicate vertices, then (optionally) removes collapsed triangles and unused vertices.
    /// Vertices only merge when position, normal and uv all match within the tolerances, so hard edges
    /// and UV seams survive. The first vertex of each group is kept (no averaging).
    /// Burst-safe: call it inside a job, or use OptimizeBurst() on the main thread.
    /// Returns the number of vertices removed.
    /// </summary>
    public int Optimize(OptimizeSettings settings)
    {
        int before = positions.Length;

        WeldVertices(settings.positionTolerance, settings.normalAngleDegrees, settings.uvTolerance);

        if (settings.removeDegenerateTriangles)
            RemoveDegenerateTriangles();

        if (settings.removeUnusedVertices)
            RemoveUnusedVertices();

        return before - positions.Length;
    }

    public int Optimize() => Optimize(OptimizeSettings.Default);

    /// <summary>Runs Optimize as a Burst job, synchronously. Main thread convenience.</summary>
    public int OptimizeBurst(OptimizeSettings settings)
    {
        var removed = new NativeReference<int>(Allocator.TempJob);
        new EditableMeshOptimizeJob { mesh = this, settings = settings, removedVertices = removed }.Run();
        int r = removed.Value;
        removed.Dispose();
        return r;
    }

    public int OptimizeBurst() => OptimizeBurst(OptimizeSettings.Default);

    /// <summary>
    /// Merges vertices that match within the tolerances and remaps indices. Returns vertices removed.
    /// Uses a spatial hash with cell size = positionTolerance (checks the 27 neighbouring cells),
    /// so it is O(n) on average. Keep positionTolerance sensible for your coordinate range:
    /// position / tolerance must fit in an int.
    /// </summary>
    public int WeldVertices(float positionTolerance, float normalAngleDegrees, float uvTolerance)
    {
        Validate();
        int vCount = positions.Length;
        if (vCount == 0) return 0;

        bool exact = positionTolerance <= 0f;
        float invCell = exact ? 0f : 1f / positionTolerance;
        float posTolSq = exact ? 0f : positionTolerance * positionTolerance;
        float uvTolSq = math.max(uvTolerance, 0f) * math.max(uvTolerance, 0f);
        float cosLimit = math.cos(math.radians(math.clamp(normalAngleDegrees, 0f, 180f)));

        var remap = new NativeArray<int>(vCount, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
        var grid = new NativeParallelMultiHashMap<int3, int>(vCount, Allocator.Temp);

        int newCount = 0;
        for (int i = 0; i < vCount; i++)
        {
            float3 p = positions[i];
            float3 n = HasNormals ? normals[i] : default;
            float2 uv = HasUVs ? uvs[i] : default;

            int3 cell;
            int match = -1;
            if (exact)
            {
                cell = ExactKey(p);
                match = FindMatch(grid, cell, p, n, uv, 0f, uvTolSq, cosLimit);
            }
            else
            {
                cell = (int3)math.floor(p * invCell);
                for (int dz = -1; dz <= 1 && match < 0; dz++)
                    for (int dy = -1; dy <= 1 && match < 0; dy++)
                        for (int dx = -1; dx <= 1 && match < 0; dx++)
                            match = FindMatch(grid, cell + new int3(dx, dy, dz), p, n, uv, posTolSq, uvTolSq, cosLimit);
            }

            if (match >= 0)
            {
                remap[i] = match;
                continue;
            }

            // Compact in place. Safe because newCount <= i, so unread vertices are never overwritten.
            remap[i] = newCount;
            positions[newCount] = p;
            if (HasNormals) normals[newCount] = n;
            if (HasUVs) uvs[newCount] = uv;
            grid.Add(cell, newCount);
            newCount++;
        }

        for (int k = 0; k < indices.Length; k++)
            indices[k] = remap[indices[k]];

        positions.ResizeUninitialized(newCount);
        if (HasNormals) normals.ResizeUninitialized(newCount);
        if (HasUVs) uvs.ResizeUninitialized(newCount);

        remap.Dispose();
        grid.Dispose();
        return vCount - newCount;
    }

    /// <summary>
    /// Removes triangles that use the same vertex twice (left over after welding). Keeps submesh ranges correct;
    /// a submesh that ends up empty stays as an empty material slot. Returns triangles removed.
    /// </summary>
    public int RemoveDegenerateTriangles()
    {
        int before = indices.Length;
        int write = 0;
        int subCount = subMeshStarts.Length;

        for (int s = 0; s < subCount; s++)
        {
            int start = subMeshStarts[s];
            int end = s + 1 < subCount ? subMeshStarts[s + 1] : before;
            subMeshStarts[s] = write;

            for (int t = start; t + 2 < end; t += 3)
            {
                int a = indices[t], b = indices[t + 1], c = indices[t + 2];
                if (a == b || b == c || a == c) continue;
                indices[write++] = a;
                indices[write++] = b;
                indices[write++] = c;
            }
        }

        indices.ResizeUninitialized(write);
        return (before - write) / 3;
    }

    /// <summary>Removes vertices that no triangle references, keeping their order. Returns vertices removed.</summary>
    public int RemoveUnusedVertices()
    {
        int vCount = positions.Length;
        if (vCount == 0) return 0;

        var remap = new NativeArray<int>(vCount, Allocator.Temp); // zeroed: 0 = unused
        for (int k = 0; k < indices.Length; k++)
            remap[indices[k]] = 1;

        int newCount = 0;
        for (int i = 0; i < vCount; i++)
        {
            if (remap[i] == 0) { remap[i] = -1; continue; }
            remap[i] = newCount;
            if (newCount != i)
            {
                positions[newCount] = positions[i];
                if (HasNormals) normals[newCount] = normals[i];
                if (HasUVs) uvs[newCount] = uvs[i];
            }
            newCount++;
        }

        if (newCount != vCount)
        {
            for (int k = 0; k < indices.Length; k++)
                indices[k] = remap[indices[k]];

            positions.ResizeUninitialized(newCount);
            if (HasNormals) normals.ResizeUninitialized(newCount);
            if (HasUVs) uvs.ResizeUninitialized(newCount);
        }

        remap.Dispose();
        return vCount - newCount;
    }

    private int FindMatch(in NativeParallelMultiHashMap<int3, int> grid, int3 cell,
                  float3 p, float3 n, float2 uv, float posTolSq, float uvTolSq, float cosLimit)
    {
        if (!grid.TryGetFirstValue(cell, out int j, out var it))
            return -1;
        do
        {
            if (math.distancesq(positions[j], p) > posTolSq) continue;
            if (HasUVs && math.distancesq(uvs[j], uv) > uvTolSq) continue;
            if (HasNormals && !NormalsMatch(normals[j], n, cosLimit)) continue;
            return j;
        }
        while (grid.TryGetNextValue(out j, ref it));
        return -1;
    }

    private static bool NormalsMatch(float3 a, float3 b, float cosLimit)
    {
        float la = math.lengthsq(a), lb = math.lengthsq(b);
        bool za = la < 1e-12f, zb = lb < 1e-12f;
        if (za || zb) return za && zb; // both unset -> equal; one unset -> different
        return math.dot(a, b) >= cosLimit * math.sqrt(la * lb) - 1e-6f;
    }

    // Bit-exact key for tolerance 0. Folds -0 into +0 so they hash the same.
    private static int3 ExactKey(float3 p) => math.asint(math.select(p, float3.zero, p == 0f));

    // ---------------------------------------------------------------- conversion (Burst-safe core)

    /// <summary>
    /// Writes this mesh into a writable MeshData. Burst/job safe.
    /// Returns the bounds; set them on the Mesh after applying.
    /// </summary>
    public Bounds WriteTo(Mesh.MeshData data)
    {
        Validate();

        int vCount = positions.Length;

        // --- vertex layout: one stream per channel
        int attrCount = 1 + (HasNormals ? 1 : 0) + (HasUVs ? 1 : 0);
        var layout = new NativeArray<VertexAttributeDescriptor>(attrCount, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
        int a = 0, stream = 0;
        layout[a++] = new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3, stream++);
        if (HasNormals) layout[a++] = new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.Float32, 3, stream++);
        if (HasUVs) layout[a++] = new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2, stream++);
        data.SetVertexBufferParams(vCount, layout);
        layout.Dispose();

        stream = 0;
        data.GetVertexData<float3>(stream++).CopyFrom(positions.AsArray());
        if (HasNormals) data.GetVertexData<float3>(stream++).CopyFrom(normals.AsArray());
        if (HasUVs) data.GetVertexData<float2>(stream++).CopyFrom(uvs.AsArray());

        // --- indices: 16-bit when possible (half the memory)
        bool use16 = vCount <= ushort.MaxValue + 1;
        data.SetIndexBufferParams(indices.Length, use16 ? IndexFormat.UInt16 : IndexFormat.UInt32);
        if (use16)
        {
            var dst = data.GetIndexData<ushort>();
            for (int i = 0; i < indices.Length; i++) dst[i] = (ushort)indices[i];
        }
        else
        {
            data.GetIndexData<int>().CopyFrom(indices.AsArray());
        }

        // --- submeshes
        Bounds bounds = CalculateBounds();
        const MeshUpdateFlags flags = MeshUpdateFlags.DontRecalculateBounds
                                    | MeshUpdateFlags.DontValidateIndices
                                    | MeshUpdateFlags.DontNotifyMeshUsers;
        data.subMeshCount = subMeshStarts.Length;
        for (int s = 0; s < subMeshStarts.Length; s++)
        {
            int2 r = GetSubMeshRange(s);
            data.SetSubMesh(s, new SubMeshDescriptor(r.x, r.y, MeshTopology.Triangles)
            {
                bounds = bounds, // whole-mesh bounds per submesh: cheap and fine for rendering
                firstVertex = 0,
                vertexCount = vCount
            }, flags);
        }
        return bounds;
    }

    // ---------------------------------------------------------------- conversion (main thread helpers)

    /// <summary>Creates a new Mesh from this data (main thread, Burst-compiled write).</summary>
    public Mesh ToMesh(string name = null)
    {
        var mesh = new Mesh { name = name ?? "EditableMesh" };
        ApplyTo(mesh);
        return mesh;
    }

    /// <summary>Overwrites the given Mesh with this data (main thread, Burst-compiled write).</summary>
    public void ApplyTo(Mesh mesh)
    {
        var array = Mesh.AllocateWritableMeshData(1);
        var bounds = new NativeReference<Bounds>(Allocator.TempJob);
        new EditableMeshWriteJob { source = this, target = array, targetIndex = 0, bounds = bounds }.Run();
        ApplyWritten(array, mesh, bounds.Value);
        bounds.Dispose();
    }

    /// <summary>
    /// Async path: schedule the write, complete the handle later, then call ApplyWritten on the main thread.
    /// Use one MeshDataArray with several indices to build many meshes in one go.
    /// </summary>
    public JobHandle ScheduleWrite(Mesh.MeshDataArray target, int targetIndex, NativeReference<Bounds> bounds, JobHandle dependency = default)
    {
        return new EditableMeshWriteJob { source = this, target = target, targetIndex = targetIndex, bounds = bounds }
            .Schedule(dependency);
    }

    /// <summary>Applies a single-mesh MeshDataArray (disposes it) and sets the bounds.</summary>
    public static void ApplyWritten(Mesh.MeshDataArray array, Mesh mesh, Bounds bounds)
    {
        Mesh.ApplyAndDisposeWritableMeshData(array, mesh,
            MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
        mesh.bounds = bounds;
    }

    // ---------------------------------------------------------------- safety checks (stripped in builds)

    [Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS")]
    public void Validate()
    {
        int v = positions.Length;
        if (HasNormals && normals.Length != v) throw new InvalidOperationException("EditableMesh: normals count != vertex count");
        if (HasUVs && uvs.Length != v) throw new InvalidOperationException("EditableMesh: uv count != vertex count");
        if (indices.Length % 3 != 0) throw new InvalidOperationException("EditableMesh: index count is not a multiple of 3");
        for (int i = 0; i < indices.Length; i++)
            if ((uint)indices[i] >= (uint)v) throw new IndexOutOfRangeException("EditableMesh: index out of vertex range");
    }

    [Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS")]
    private static void CheckChannel(bool enabled)
    {
        if (!enabled) throw new InvalidOperationException("EditableMesh: channel is not enabled for this mesh");
    }

    [Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS")]
    private void CheckSameChannels(VertexChannels other)
    {
        if (other != channels) throw new InvalidOperationException("EditableMesh: Append requires matching channels");
    }
}

[BurstCompile]
public struct EditableMeshWriteJob : IJob
{
    public EditableMesh source;
    public Mesh.MeshDataArray target;
    public int targetIndex;
    public NativeReference<Bounds> bounds;

    public void Execute() => bounds.Value = source.WriteTo(target[targetIndex]);
}

[BurstCompile]
public struct EditableMeshOptimizeJob : IJob
{
    public EditableMesh mesh;
    public OptimizeSettings settings;
    public NativeReference<int> removedVertices;

    public void Execute() => removedVertices.Value = mesh.Optimize(settings);
}