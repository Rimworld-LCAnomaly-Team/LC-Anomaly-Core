using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace LCAnomalyCore.Buildings
{
    /// <summary>房间每格一个四边形，按到核心的距离采样同一条光带。墙外没有网格。</summary>
    internal sealed class DepartmentHealWave
    {
        public const float ContactWidth = 0.45f;
        private static Material material;
        private static MaterialPropertyBlock properties;
        private Room room;
        private Vector3 center;
        private Mesh mesh;
        private float[] distances;
        private Vector2[] uvs;
        private float lastRadius;
        internal readonly List<IntVec3> Cells = new();
        internal float MaxRadius { get; private set; }

        public void Prepare(Room current, Vector3 origin)
        {
            if (room == current && Cells.Count == current.CellCount && center == origin)
                return;

            room = current;
            center = origin;
            Cells.Clear();
            Cells.AddRange(current.Cells);
            float farthest = 0f;
            foreach (IntVec3 cell in Cells)
            {
                Vector3 delta = cell.ToVector3Shifted() - center;
                float x = Mathf.Abs(delta.x) + 0.5f;
                float z = Mathf.Abs(delta.z) + 0.5f;
                farthest = Mathf.Max(farthest, x * x + z * z);
            }
            MaxRadius = Mathf.Sqrt(farthest) + 0.9f;
            distances = null;
        }

        private void BuildMesh()
        {
            int count = Cells.Count * 4;
            var vertices = new Vector3[count];
            distances = new float[count];
            uvs = new Vector2[count];
            var triangles = new int[Cells.Count * 6];
            for (int i = 0; i < Cells.Count; i++)
            {
                Vector3 corner = (Cells[i].ToVector3() - center).Yto0();
                int v = i * 4, t = i * 6;
                vertices[v] = corner;
                vertices[v + 1] = corner + Vector3.forward;
                vertices[v + 2] = corner + Vector3.forward + Vector3.right;
                vertices[v + 3] = corner + Vector3.right;
                for (int j = v; j < v + 4; j++)
                    distances[j] = vertices[j].magnitude;
                triangles[t] = triangles[t + 3] = v;
                triangles[t + 1] = v + 1;
                triangles[t + 2] = triangles[t + 4] = v + 2;
                triangles[t + 5] = v + 3;
            }
            mesh ??= new Mesh { name = "LC_DepartmentHealWave" };
            mesh.Clear();
            if (count > 65535)
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = vertices;
            mesh.SetTriangles(triangles, 0);
            lastRadius = -1f;
        }

        public void Draw(Vector3 origin, float radius, Color tint)
        {
            if (Cells.Count == 0) return;
            if (distances == null) BuildMesh();
            if (radius != lastRadius)
            {
                for (int i = 0; i < uvs.Length; i++)
                    uvs[i] = new Vector2(Mathf.Clamp01(0.5f + (distances[i] - radius) / 2.4f), 0.5f);
                mesh.uv = uvs;
                lastRadius = radius;
            }

            material ??= MaterialPool.MatFrom("Things/DepartmentCore/HealWaveBand", ShaderDatabase.Transparent);
            properties ??= new MaterialPropertyBlock();
            properties.SetColor(ShaderPropertyIDs.Color, tint);
            origin.y = AltitudeLayer.MoteLow.AltitudeFor();
            GenDraw.DrawMeshNowOrLater(mesh, Matrix4x4.Translate(origin), material, false, properties);
        }

        public void Dispose()
        {
            if (mesh != null) Object.Destroy(mesh);
            mesh = null;
            room = null;
            distances = null;
            uvs = null;
            Cells.Clear();
        }
    }
}
