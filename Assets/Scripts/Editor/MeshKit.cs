using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace LastGamble.EditorTools
{
    /// <summary>
    /// 모델링 프로그램 없이 코드로 로우폴리 메시를 만든다 (몸통·머리·소매·후드·테이블 레일 등).
    /// 만든 메시는 Assets/Art/Models/Generated에 에셋으로 저장해 씬이 참조한다 (같은 경로면 GUID 유지).
    /// </summary>
    internal static class MeshKit
    {
        public const string MeshDir = "Assets/Art/Models/Generated";

        /// <summary>세로축(Y) 둘레의 타원 단면 하나. (Cx, Cz)는 단면 중심을 옮긴다 (앞으로 숙인 자세 등).</summary>
        public readonly struct Ring
        {
            public Ring(float y, float rx, float rz, float cx = 0f, float cz = 0f)
            {
                Y = y;
                Rx = rx;
                Rz = rz;
                Cx = cx;
                Cz = cz;
            }

            public float Y { get; }

            public float Rx { get; }

            public float Rz { get; }

            public float Cx { get; }

            public float Cz { get; }
        }

        /// <summary>
        /// 단면(Ring)을 아래에서 위로 이어 만든 회전체. u는 둘레(0 = 뒤, 0.5 = 앞(+z), 앞에서 볼 때 왼쪽 → 오른쪽으로 증가), v는 높이(아래 0 → 위 1).
        /// arcStart~arcEnd(0~1)로 둘레 일부만 만들 수 있다 (앞이 뚫린 후드 등. 이때는 양면 머티리얼을 쓴다).
        /// deform(위치, u, v)로 정점을 마음대로 비틀 수 있다 (움푹한 눈, 너덜너덜한 옷단 등).
        /// </summary>
        public static Mesh Lathe(string name, IReadOnlyList<Ring> rings, int segments, bool capBottom, bool capTop,
            Func<Vector3, float, float, Vector3> deform = null, float arcStart = 0f, float arcEnd = 1f)
        {
            if (rings.Count < 2)
            {
                throw new ArgumentException("단면이 2개 이상 필요하다.");
            }

            float yMin = rings[0].Y;
            float yMax = rings[rings.Count - 1].Y;
            float yRange = Mathf.Max(0.0001f, yMax - yMin);
            int columns = segments + 1;
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();

            for (int i = 0; i < rings.Count; i++)
            {
                Ring ring = rings[i];
                float v = (ring.Y - yMin) / yRange;
                for (int j = 0; j < columns; j++)
                {
                    float u = Mathf.Lerp(arcStart, arcEnd, j / (float)segments);
                    Vector3 p = RingPoint(ring, u);
                    if (deform != null)
                    {
                        p = deform(p, u, v);
                    }

                    vertices.Add(p);
                    uvs.Add(new Vector2(u, v));
                }
            }

            for (int i = 0; i < rings.Count - 1; i++)
            {
                for (int j = 0; j < segments; j++)
                {
                    int a = i * columns + j;
                    int b = a + 1;
                    int c = a + columns;
                    int d = c + 1;
                    triangles.Add(a);
                    triangles.Add(c);
                    triangles.Add(d);
                    triangles.Add(a);
                    triangles.Add(d);
                    triangles.Add(b);
                }
            }

            if (capBottom)
            {
                AddCap(vertices, uvs, triangles, 0, columns, segments, Vector3.down, rings[0], 0f);
            }

            if (capTop)
            {
                AddCap(vertices, uvs, triangles, (rings.Count - 1) * columns, columns, segments, Vector3.up, rings[rings.Count - 1], 1f);
            }

            Mesh mesh = Build(name, vertices, uvs, triangles);
            if (arcStart <= 0f && arcEnd >= 1f)
            {
                WeldSeamNormals(mesh, rings.Count, columns);
            }

            return mesh;
        }

        /// <summary>단면 위의 한 점 (u: 0 = 뒤, 0.25 = +x, 0.5 = 앞, 0.75 = -x).</summary>
        public static Vector3 RingPoint(Ring ring, float u)
        {
            float theta = u * Mathf.PI * 2f;
            return new Vector3(ring.Cx + ring.Rx * Mathf.Sin(theta), ring.Y, ring.Cz - ring.Rz * Mathf.Cos(theta));
        }

        /// <summary>
        /// 경로를 따라가는 관 (팔·소매·다리·손가락·레일). u는 둘레, v는 경로 길이 비율.
        /// closed면 끝과 처음이 이어진 고리 (테이블 레일).
        /// </summary>
        public static Mesh Tube(string name, IList<Vector3> path, IList<float> radii, int segments, bool capStart, bool capEnd, bool closed = false, float vScale = 1f)
        {
            int count = path.Count;
            if (count < 2)
            {
                throw new ArgumentException("경로 점이 2개 이상 필요하다.");
            }

            var tangents = new Vector3[count];
            for (int k = 0; k < count; k++)
            {
                Vector3 prev = closed ? path[(k - 1 + count) % count] : path[Mathf.Max(0, k - 1)];
                Vector3 next = closed ? path[(k + 1) % count] : path[Mathf.Min(count - 1, k + 1)];
                tangents[k] = (next - prev).normalized;
            }

            // 평행 이동 프레임 (꼬이지 않게)
            var normals = new Vector3[count];
            Vector3 reference = Mathf.Abs(Vector3.Dot(tangents[0], Vector3.up)) > 0.9f ? Vector3.forward : Vector3.up;
            normals[0] = Vector3.Cross(tangents[0], Vector3.Cross(reference, tangents[0])).normalized;
            for (int k = 1; k < count; k++)
            {
                Vector3 n = normals[k - 1] - Vector3.Dot(normals[k - 1], tangents[k]) * tangents[k];
                normals[k] = n.sqrMagnitude > 1e-8f ? n.normalized : normals[k - 1];
            }

            var lengths = new float[count + 1];
            for (int k = 1; k <= count; k++)
            {
                lengths[k] = lengths[k - 1] + (k < count ? Vector3.Distance(path[k - 1], path[k]) : closed ? Vector3.Distance(path[count - 1], path[0]) : 0f);
            }

            float total = Mathf.Max(0.0001f, closed ? lengths[count] : lengths[count - 1]);
            int rows = closed ? count + 1 : count;
            int columns = segments + 1;
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            for (int r = 0; r < rows; r++)
            {
                int k = r % count;
                Vector3 binormal = Vector3.Cross(tangents[k], normals[k]);
                for (int j = 0; j < columns; j++)
                {
                    float angle = j / (float)segments * Mathf.PI * 2f;
                    Vector3 offset = (normals[k] * Mathf.Cos(angle) + binormal * Mathf.Sin(angle)) * radii[k];
                    vertices.Add(path[k] + offset);
                    uvs.Add(new Vector2(j / (float)segments, lengths[r] / total * vScale));
                }
            }

            for (int r = 0; r < rows - 1; r++)
            {
                for (int j = 0; j < segments; j++)
                {
                    int a = r * columns + j;
                    int b = a + 1;
                    int c = a + columns;
                    int d = c + 1;
                    AddOutwardQuad(vertices, triangles, a, b, c, d, path[r % count]);
                }
            }

            if (!closed)
            {
                if (capStart)
                {
                    AddTubeCap(vertices, uvs, triangles, 0, columns, segments, path[0], -tangents[0]);
                }

                if (capEnd)
                {
                    AddTubeCap(vertices, uvs, triangles, (count - 1) * columns, columns, segments, path[count - 1], tangents[count - 1]);
                }
            }

            return Build(name, vertices, uvs, triangles);
        }

        /// <summary>둥근 끝의 관 (손가락 등): 끝으로 갈수록 가늘어진다.</summary>
        public static Mesh Capsule(string name, Vector3 from, Vector3 to, float radiusFrom, float radiusTo, int segments)
        {
            Vector3 direction = (to - from).normalized;
            var path = new List<Vector3> { from - direction * radiusFrom * 0.6f, from, to, to + direction * radiusTo * 0.6f };
            var radii = new List<float> { radiusFrom * 0.45f, radiusFrom, radiusTo, radiusTo * 0.45f };
            return Tube(name, path, radii, segments, true, true);
        }

        /// <summary>둥근 덩어리 (머리카락 뭉치, 귀, 진주 등). 반지름을 축마다 다르게 줄 수 있다.</summary>
        public static Mesh Blob(string name, Vector3 radius, int segments, int stacks, Func<Vector3, float, float, Vector3> deform = null)
        {
            var rings = new List<Ring>();
            for (int i = 0; i <= stacks; i++)
            {
                float phi = Mathf.Lerp(-Mathf.PI * 0.5f, Mathf.PI * 0.5f, i / (float)stacks);
                float scale = Mathf.Max(0.0005f, Mathf.Cos(phi));
                rings.Add(new Ring(Mathf.Sin(phi) * radius.y, radius.x * scale, radius.z * scale));
            }

            return Lathe(name, rings, segments, false, false, deform);
        }

        /// <summary>경기장(스타디움) 모양 외곽선: 가운데 직선 2a, 양 끝 반원 반지름 r. 반시계 방향 (위에서 볼 때).</summary>
        public static List<Vector3> StadiumOutline(float halfStraight, float radius, float y, int pointsPerEnd)
        {
            var points = new List<Vector3>();
            for (int i = 0; i <= pointsPerEnd; i++)
            {
                float angle = Mathf.Lerp(-Mathf.PI * 0.5f, Mathf.PI * 0.5f, i / (float)pointsPerEnd);
                points.Add(new Vector3(halfStraight + Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius));
            }

            for (int i = 0; i <= pointsPerEnd; i++)
            {
                float angle = Mathf.Lerp(Mathf.PI * 0.5f, Mathf.PI * 1.5f, i / (float)pointsPerEnd);
                points.Add(new Vector3(-halfStraight + Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius));
            }

            return points;
        }

        /// <summary>볼록한 외곽선을 채운 평면 (위를 본다). UV는 bounds 기준 평면 투영.</summary>
        public static Mesh FlatPolygon(string name, IList<Vector3> outline, Rect bounds, bool faceDown = false)
        {
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            Vector3 center = Vector3.zero;
            foreach (Vector3 p in outline)
            {
                center += p;
            }

            center /= outline.Count;
            vertices.Add(center);
            uvs.Add(PlanarUv(center, bounds));
            foreach (Vector3 p in outline)
            {
                vertices.Add(p);
                uvs.Add(PlanarUv(p, bounds));
            }

            Vector3 wanted = faceDown ? Vector3.down : Vector3.up;
            for (int i = 0; i < outline.Count; i++)
            {
                int a = 1 + i;
                int b = 1 + (i + 1) % outline.Count;
                AddOriented(vertices, triangles, 0, a, b, wanted);
            }

            return Build(name, vertices, uvs, triangles);
        }

        /// <summary>외곽선을 위아래로 늘린 벽 (테이블 옆면). 바깥을 본다.</summary>
        public static Mesh Wall(string name, IList<Vector3> outline, float yTop, float yBottom, float vScale = 1f)
        {
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            float length = 0f;
            int count = outline.Count;
            for (int i = 0; i <= count; i++)
            {
                Vector3 p = outline[i % count];
                if (i > 0)
                {
                    length += Vector3.Distance(outline[i - 1], p);
                }

                vertices.Add(new Vector3(p.x, yTop, p.z));
                vertices.Add(new Vector3(p.x, yBottom, p.z));
                uvs.Add(new Vector2(length * vScale, 1f));
                uvs.Add(new Vector2(length * vScale, 0f));
            }

            for (int i = 0; i < count; i++)
            {
                int a = i * 2;
                int b = a + 1;
                int c = a + 2;
                int d = a + 3;
                Vector3 mid = (outline[i] + outline[(i + 1) % count]) * 0.5f;
                Vector3 outward = new Vector3(mid.x, 0f, mid.z);
                AddOriented(vertices, triangles, a, c, b, outward);
                AddOriented(vertices, triangles, c, d, b, outward);
            }

            return Build(name, vertices, uvs, triangles);
        }

        /// <summary>앞뒤를 뒤집는다 (안쪽에서 보이는 면: 조명 갓 안쪽, 후드 안쪽 등).</summary>
        public static void FlipFaces(Mesh mesh)
        {
            int[] triangles = mesh.triangles;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                (triangles[i + 1], triangles[i + 2]) = (triangles[i + 2], triangles[i + 1]);
            }

            mesh.triangles = triangles;
            Vector3[] normals = mesh.normals;
            for (int i = 0; i < normals.Length; i++)
            {
                normals[i] = -normals[i];
            }

            mesh.normals = normals;
        }

        /// <summary>여러 메시를 하나로 합친다 (같은 머티리얼을 쓰는 조각들: 손가락, 머리카락 뭉치 등).</summary>
        public static Mesh Combine(string name, IList<(Mesh mesh, Matrix4x4 transform)> parts)
        {
            var combine = new CombineInstance[parts.Count];
            for (int i = 0; i < parts.Count; i++)
            {
                combine[i] = new CombineInstance { mesh = parts[i].mesh, transform = parts[i].transform };
            }

            var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.CombineMeshes(combine, true, true);
            mesh.RecalculateBounds();
            var destroyed = new HashSet<Mesh>();
            foreach ((Mesh part, Matrix4x4 _) in parts)
            {
                if (destroyed.Add(part))
                {
                    UnityEngine.Object.DestroyImmediate(part);
                }
            }

            return mesh;
        }

        /// <summary>메시를 에셋으로 저장한다. 이미 있으면 내용을 덮어써 GUID(씬 참조)를 유지한다.</summary>
        public static Mesh Save(Mesh mesh, string fileName)
        {
            BuildUtil.EnsureFolder(MeshDir);
            string path = MeshDir + "/" + fileName + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }

            EditorUtility.CopySerialized(mesh, existing);
            existing.name = fileName;
            UnityEngine.Object.DestroyImmediate(mesh);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        /// <summary>메시 하나를 가진 오브젝트를 만든다 (메시는 에셋으로 저장).</summary>
        public static GameObject Place(string name, Transform parent, Mesh mesh, Material material, Vector3 localPosition, Vector3? localEuler = null, Vector3? localScale = null, bool castShadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localEulerAngles = localEuler ?? Vector3.zero;
            go.transform.localScale = localScale ?? Vector3.one;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = castShadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        // ------------------------------------------------------------------ 내부

        private static Vector2 PlanarUv(Vector3 p, Rect bounds)
        {
            return new Vector2((p.x - bounds.xMin) / bounds.width, (p.z - bounds.yMin) / bounds.height);
        }

        private static void AddCap(List<Vector3> vertices, List<Vector2> uvs, List<int> triangles, int start, int columns, int segments, Vector3 wanted, Ring ring, float v)
        {
            int center = vertices.Count;
            Vector3 sum = Vector3.zero;
            for (int j = 0; j < segments; j++)
            {
                sum += vertices[start + j];
            }

            vertices.Add(sum / segments);
            uvs.Add(new Vector2(0.5f, v));
            for (int j = 0; j < segments; j++)
            {
                AddOriented(vertices, triangles, center, start + j, start + j + 1, wanted);
            }
        }

        private static void AddTubeCap(List<Vector3> vertices, List<Vector2> uvs, List<int> triangles, int start, int columns, int segments, Vector3 centerPoint, Vector3 wanted)
        {
            int center = vertices.Count;
            vertices.Add(centerPoint);
            uvs.Add(new Vector2(0.5f, uvs[start].y));
            for (int j = 0; j < segments; j++)
            {
                AddOriented(vertices, triangles, center, start + j, start + j + 1, wanted);
            }
        }

        private static void AddOutwardQuad(List<Vector3> vertices, List<int> triangles, int a, int b, int c, int d, Vector3 axisPoint)
        {
            Vector3 mid = (vertices[a] + vertices[b] + vertices[c] + vertices[d]) * 0.25f;
            Vector3 outward = mid - axisPoint;
            AddOriented(vertices, triangles, a, c, d, outward);
            AddOriented(vertices, triangles, a, d, b, outward);
        }

        /// <summary>삼각형의 앞면이 wanted 방향을 보도록 감는 순서를 맞춘다.</summary>
        private static void AddOriented(List<Vector3> vertices, List<int> triangles, int a, int b, int c, Vector3 wanted)
        {
            Vector3 normal = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
            if (Vector3.Dot(normal, wanted) < 0f)
            {
                (b, c) = (c, b);
            }

            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
        }

        private static Mesh Build(string name, List<Vector3> vertices, List<Vector2> uvs, List<int> triangles)
        {
            var mesh = new Mesh { name = name };
            if (vertices.Count > 65000)
            {
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            }

            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        /// <summary>둘레 이음매(u = 0과 1)의 법선을 평균해 이음매가 보이지 않게 한다.</summary>
        private static void WeldSeamNormals(Mesh mesh, int rows, int columns)
        {
            Vector3[] normals = mesh.normals;
            for (int i = 0; i < rows; i++)
            {
                int first = i * columns;
                int last = first + columns - 1;
                Vector3 average = (normals[first] + normals[last]).normalized;
                normals[first] = average;
                normals[last] = average;
            }

            mesh.normals = normals;
        }
    }
}
