using System.Collections.Generic;
using UnityEngine;

namespace TrainSimulator.Core
{
    /// <summary>
    /// Shared procedural 3D mesh and URP Lit material factory used by the Train,
    /// Zombie, and Rock/Resource model builders (runtime and Editor).
    /// </summary>
    public static class ProceduralMeshFactory
    {
        public static Material CreateURPLitMaterial(
            string matName,
            Color baseColor,
            float metallic = 0.2f,
            float smoothness = 0.4f,
            Texture baseMap = null,
            Texture normalMap = null,
            Color? emissionColor = null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Simple Lit");
            Material mat = new Material(shader) { name = matName };

            mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);

            if (baseMap != null)
            {
                mat.SetTexture("_BaseMap", baseMap);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", baseMap);
            }

            if (normalMap != null)
            {
                mat.SetTexture("_BumpMap", normalMap);
                mat.EnableKeyword("_NORMALMAP");
                mat.SetFloat("_BumpScale", 1.0f);
            }

            if (emissionColor.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emissionColor.Value);
            }

            return mat;
        }

        public static Mesh CreateRockBoulderMesh(int seed, float radius, Vector3 stretch)
        {
            // Subdivided icosahedron displaced by deterministic multi-frequency ridges
            float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
            var baseVerts = new List<Vector3>
            {
                new Vector3(-1,  t,  0).normalized, new Vector3( 1,  t,  0).normalized,
                new Vector3(-1, -t,  0).normalized, new Vector3( 1, -t,  0).normalized,
                new Vector3( 0, -1,  t).normalized, new Vector3( 0,  1,  t).normalized,
                new Vector3( 0, -1, -t).normalized, new Vector3( 0,  1, -t).normalized,
                new Vector3( t,  0, -1).normalized, new Vector3( t,  0,  1).normalized,
                new Vector3(-t,  0, -1).normalized, new Vector3(-t,  0,  1).normalized
            };

            var tris = new List<int>
            {
                0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11,
                1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9,
                4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1
            };

            // 1 subdivision for crisp angular rock facets (80 triangles)
            var midCache = new Dictionary<long, int>();
            int GetMid(int a, int b)
            {
                long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                if (midCache.TryGetValue(key, out int idx)) return idx;
                Vector3 mid = ((baseVerts[a] + baseVerts[b]) * 0.5f).normalized;
                idx = baseVerts.Count;
                baseVerts.Add(mid);
                midCache[key] = idx;
                return idx;
            }

            var subTris = new List<int>(tris.Count * 4);
            for (int i = 0; i < tris.Count; i += 3)
            {
                int v1 = tris[i], v2 = tris[i + 1], v3 = tris[i + 2];
                int a = GetMid(v1, v2), b = GetMid(v2, v3), c = GetMid(v3, v1);
                subTris.AddRange(new[] { v1, a, c, v2, b, a, v3, c, b, a, b, c });
            }

            // Displace vertices deterministically
            float s1 = (seed % 97) * 0.37f;
            float s2 = ((seed * 13) % 89) * 0.53f;
            for (int i = 0; i < baseVerts.Count; i++)
            {
                Vector3 dir = baseVerts[i];
                float n1 = Mathf.PerlinNoise(dir.x * 1.9f + s1, dir.z * 1.9f + dir.y * 1.3f + s2);
                float n2 = Mathf.PerlinNoise(dir.y * 3.4f + s2, dir.x * 3.1f - dir.z * 2.2f + s1);
                float disp = 0.74f + n1 * 0.38f + (n2 - 0.5f) * 0.18f;
                Vector3 p = Vector3.Scale(dir * (radius * disp), stretch);
                // Flatten bottom slightly so boulders sit naturally in ground
                if (p.y < -radius * 0.35f) p.y = -radius * 0.35f;
                baseVerts[i] = p;
            }

            // Flat-shaded vertices so rock facets catch directional/lantern light cleanly
            int triVertCount = subTris.Count;
            Vector3[] outVerts = new Vector3[triVertCount];
            Vector2[] outUvs = new Vector2[triVertCount];
            int[] outTris = new int[triVertCount];

            for (int i = 0; i < triVertCount; i++)
            {
                Vector3 v = baseVerts[subTris[i]];
                outVerts[i] = v;
                outUvs[i] = new Vector2(v.x * 0.5f + v.z * 0.3f, v.y * 0.5f + v.z * 0.2f);
                outTris[i] = i;
            }

            Mesh mesh = new Mesh { name = $"RockBoulder_{seed}" };
            mesh.vertices = outVerts;
            mesh.uv = outUvs;
            mesh.triangles = outTris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreateCrystalShardMesh(float baseRadius, float height, int sides = 6)
        {
            sides = Mathf.Max(4, sides);
            float midHeight = height * 0.72f;
            float midRadius = baseRadius * 0.76f;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            Vector3 tip = new Vector3(0f, height, 0f);
            Vector3 bottomCenter = Vector3.zero;

            for (int i = 0; i < sides; i++)
            {
                float a0 = (i / (float)sides) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)sides) * Mathf.PI * 2f;

                Vector3 b0 = new Vector3(Mathf.Cos(a0) * baseRadius, 0f, Mathf.Sin(a0) * baseRadius);
                Vector3 b1 = new Vector3(Mathf.Cos(a1) * baseRadius, 0f, Mathf.Sin(a1) * baseRadius);
                Vector3 m0 = new Vector3(Mathf.Cos(a0) * midRadius, midHeight, Mathf.Sin(a0) * midRadius);
                Vector3 m1 = new Vector3(Mathf.Cos(a1) * midRadius, midHeight, Mathf.Sin(a1) * midRadius);

                // Side quad (two triangles, flat shaded)
                int idx = verts.Count;
                verts.Add(b0); verts.Add(m0); verts.Add(m1); verts.Add(b1);
                uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(0f, 0.72f));
                uvs.Add(new Vector2(1f, 0.72f)); uvs.Add(new Vector2(1f, 0f));
                tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
                tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 3);

                // Tip pyramid face
                int tidx = verts.Count;
                verts.Add(m0); verts.Add(tip); verts.Add(m1);
                uvs.Add(new Vector2(0f, 0.72f)); uvs.Add(new Vector2(0.5f, 1f)); uvs.Add(new Vector2(1f, 0.72f));
                tris.Add(tidx); tris.Add(tidx + 1); tris.Add(tidx + 2);

                // Bottom cap
                int cidx = verts.Count;
                verts.Add(bottomCenter); verts.Add(b1); verts.Add(b0);
                uvs.Add(new Vector2(0.5f, 0.5f)); uvs.Add(new Vector2(1f, 0f)); uvs.Add(new Vector2(0f, 0f));
                tris.Add(cidx); tris.Add(cidx + 1); tris.Add(cidx + 2);
            }

            Mesh mesh = new Mesh { name = "CrystalShardMesh" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreateIngotMesh(Vector3 size)
        {
            float hx = size.x * 0.5f;
            float hy = size.y * 0.5f;
            float hz = size.z * 0.5f;
            float topShrink = 0.74f;

            Vector3[] p =
            {
                new Vector3(-hx, -hy, -hz), new Vector3(hx, -hy, -hz),
                new Vector3(hx, -hy, hz), new Vector3(-hx, -hy, hz),
                new Vector3(-hx * topShrink, hy, -hz * topShrink), new Vector3(hx * topShrink, hy, -hz * topShrink),
                new Vector3(hx * topShrink, hy, hz * topShrink), new Vector3(-hx * topShrink, hy, hz * topShrink)
            };

            int[] faces =
            {
                0,3,2, 0,2,1, // bottom
                4,5,6, 4,6,7, // top
                0,1,5, 0,5,4, // front
                2,3,7, 2,7,6, // back
                3,0,4, 3,4,7, // left
                1,2,6, 1,6,5  // right
            };

            Vector3[] verts = new Vector3[faces.Length];
            Vector2[] uvs = new Vector2[faces.Length];
            int[] tris = new int[faces.Length];
            for (int i = 0; i < faces.Length; i++)
            {
                verts[i] = p[faces[i]];
                uvs[i] = new Vector2(verts[i].x + verts[i].z, verts[i].y);
                tris[i] = i;
            }

            Mesh mesh = new Mesh { name = "IngotMesh" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static GameObject CreatePart(
            string name,
            Transform parent,
            PrimitiveType primitive,
            Vector3 localPos,
            Vector3 localScale,
            Quaternion localRot,
            Material mat,
            bool keepCollider = true,
            int layer = -1)
        {
            GameObject go = GameObject.CreatePrimitive(primitive);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;
            if (layer >= 0) go.layer = layer;

            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;

            if (!keepCollider)
            {
                Collider col = go.GetComponent<Collider>();
                if (col != null)
                {
                    if (Application.isPlaying) Object.Destroy(col);
                    else Object.DestroyImmediate(col);
                }
            }
            return go;
        }
    }
}
