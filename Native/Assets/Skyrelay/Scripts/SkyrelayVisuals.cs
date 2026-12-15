using UnityEngine;

namespace Skyrelay
{
    public enum InteractiveKind
    {
        None,
        Tower,
        Button,
        Mission
    }

    public sealed class InteractiveTarget : MonoBehaviour
    {
        public InteractiveKind Kind;
        public int Index = -1;
        public string Action = "";
    }

    public sealed class BillboardText : MonoBehaviour
    {
        void LateUpdate()
        {
            Camera camera = Camera.main;
            if (camera == null) return;
            transform.rotation = camera.transform.rotation;
        }
    }

    public static class Visuals
    {
        static Mesh coneMesh;
        static Mesh octahedronMesh;
        static Shader litShader;
        static Shader lineShader;

        public static Shader LitShader
        {
            get
            {
                if (litShader == null)
                {
                    litShader = Shader.Find("Universal Render Pipeline/Lit");
                    if (litShader == null) litShader = Shader.Find("Universal Render Pipeline/Simple Lit");
                    if (litShader == null) litShader = Shader.Find("Standard");
                }
                return litShader;
            }
        }

        public static Shader LineShader
        {
            get
            {
                if (lineShader == null)
                {
                    lineShader = Shader.Find("Universal Render Pipeline/Unlit");
                    if (lineShader == null) lineShader = Shader.Find("Sprites/Default");
                }
                return lineShader;
            }
        }

        public static Material Lit(Color color, float smoothness, float metallic)
        {
            Material material = new Material(LitShader);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", smoothness);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
            return material;
        }

        public static Material Unlit(Color color)
        {
            Material material = new Material(LineShader);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            return material;
        }

        public static GameObject Primitive(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            GameObject item = GameObject.CreatePrimitive(type);
            item.name = name;
            item.transform.SetParent(parent, false);
            item.transform.localPosition = position;
            item.transform.localScale = scale;
            Renderer renderer = item.GetComponent<Renderer>();
            if (renderer != null && material != null) renderer.sharedMaterial = material;
            return item;
        }

        public static Mesh ConeMesh
        {
            get
            {
                if (coneMesh != null) return coneMesh;
                const int segments = 20;
                Vector3[] vertices = new Vector3[segments * 2 + 2];
                int[] triangles = new int[segments * 6];
                vertices[0] = new Vector3(0f, 0.5f, 0f);
                vertices[1] = new Vector3(0f, -0.5f, 0f);
                for (int i = 0; i < segments; i++)
                {
                    float angle = i * Mathf.PI * 2f / segments;
                    float x = Mathf.Cos(angle) * 0.5f;
                    float z = Mathf.Sin(angle) * 0.5f;
                    vertices[2 + i] = new Vector3(x, -0.5f, z);
                    vertices[2 + segments + i] = vertices[2 + i];
                }
                int n = 0;
                for (int i = 0; i < segments; i++)
                {
                    int next = (i + 1) % segments;
                    triangles[n++] = 0;
                    triangles[n++] = 2 + next;
                    triangles[n++] = 2 + i;
                    triangles[n++] = 1;
                    triangles[n++] = 2 + segments + i;
                    triangles[n++] = 2 + segments + next;
                }
                coneMesh = new Mesh { vertices = vertices, triangles = triangles };
                coneMesh.RecalculateNormals();
                coneMesh.RecalculateBounds();
                return coneMesh;
            }
        }

        public static Mesh OctahedronMesh
        {
            get
            {
                if (octahedronMesh != null) return octahedronMesh;
                Vector3 top = new Vector3(0f, 0.5f, 0f);
                Vector3 bottom = new Vector3(0f, -0.5f, 0f);
                Vector3[] ring =
                {
                    new Vector3(0.5f, 0f, 0f),
                    new Vector3(0f, 0f, 0.5f),
                    new Vector3(-0.5f, 0f, 0f),
                    new Vector3(0f, 0f, -0.5f)
                };
                Vector3[] vertices = new Vector3[6];
                vertices[0] = top;
                vertices[1] = bottom;
                for (int i = 0; i < 4; i++) vertices[2 + i] = ring[i];
                int[] triangles =
                {
                    0, 3, 2,
                    0, 4, 3,
                    0, 5, 4,
                    0, 2, 5,
                    1, 2, 3,
                    1, 3, 4,
                    1, 4, 5,
                    1, 5, 2
                };
                octahedronMesh = new Mesh { vertices = vertices, triangles = triangles };
                octahedronMesh.RecalculateNormals();
                octahedronMesh.RecalculateBounds();
                return octahedronMesh;
            }
        }

        public static GameObject MeshObject(string name, Mesh mesh, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            GameObject item = new GameObject(name);
            item.transform.SetParent(parent, false);
            item.transform.localPosition = position;
            item.transform.localScale = scale;
            MeshFilter filter = item.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            MeshRenderer renderer = item.AddComponent<MeshRenderer>();
            if (material != null) renderer.sharedMaterial = material;
            return item;
        }

        public static TextMesh Text(string name, Transform parent, Vector3 position, string value, Color color, float characterSize)
        {
            GameObject item = new GameObject(name);
            item.transform.SetParent(parent, false);
            item.transform.localPosition = position;
            TextMesh text = item.AddComponent<TextMesh>();
            Font font = null;
            try
            {
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }
            catch
            {
                font = null;
            }
            if (font != null)
            {
                text.font = font;
                MeshRenderer meshRenderer = item.GetComponent<MeshRenderer>();
                if (meshRenderer != null) meshRenderer.sharedMaterial = font.material;
            }
            text.text = value;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.fontSize = 72;
            text.characterSize = characterSize;
            text.color = color;
            item.AddComponent<BillboardText>();
            return text;
        }

        public static LineRenderer Line(string name, Transform parent, Color color, float width, bool worldSpace)
        {
            GameObject item = new GameObject(name);
            item.transform.SetParent(parent, false);
            LineRenderer line = item.AddComponent<LineRenderer>();
            line.useWorldSpace = worldSpace;
            line.material = Unlit(color);
            line.startColor = color;
            line.endColor = color;
            line.startWidth = width;
            line.endWidth = width;
            line.positionCount = 0;
            line.numCapVertices = 3;
            line.numCornerVertices = 3;
            return line;
        }

        public static void SetLineArc(LineRenderer line, Vector3 a, Vector3 b, float lift, int segments)
        {
            line.positionCount = segments + 1;
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                Vector3 position = Vector3.LerpUnclamped(a, b, t);
                position.y += Mathf.Sin(t * Mathf.PI) * lift;
                line.SetPosition(i, position);
            }
        }
    }
}
