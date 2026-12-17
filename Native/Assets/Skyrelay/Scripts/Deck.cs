using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Skyrelay
{
    public sealed class BillboardText : MonoBehaviour
    {
        public static Camera OverrideCamera;
        internal Deck Face;
        internal Mesh Mesh;
        internal float Em, MaxWidth;
        internal Vector2 Offset;
        string value;
        Color ink;

        public string text
        {
            get => value;
            set
            {
                if (this.value == value) return;
                this.value = value;
                Face.Typeset(this);
            }
        }

        public Color color
        {
            get => ink;
            set
            {
                if (ink == value) return;
                ink = value;
                if (this.value != null) Face.Typeset(this);
            }
        }

        void LateUpdate()
        {
            if (!enabled) return;
            var camera = OverrideCamera != null ? OverrideCamera : Camera.main;
            if (camera) transform.rotation = camera.transform.rotation;
        }

        void OnDestroy() => Deck.Release(Mesh);
    }

    // Both eyes see the same world-space artwork. Only changed strings rebuild their mesh.
    sealed class Deck
    {
        readonly Dictionary<char, (Rect rect, float advance)> glyphs = new();
        readonly Dictionary<string, Mesh> artwork = new();
        readonly List<Vector3> vertices = new(128);
        readonly List<Vector2> uv = new(128);
        readonly List<Color32> colors = new(128);
        readonly List<int> indices = new(192);
        readonly Material letters, paint;
        readonly Texture2D distance;
        readonly float cellEm;

        public Deck()
        {
            using var reader = new BinaryReader(new MemoryStream(Resources.Load<TextAsset>("Deck").bytes));
            int count = reader.ReadUInt16(), columns = reader.ReadUInt16(), rows = reader.ReadUInt16();
            int cell = reader.ReadUInt16();
            cellEm = (float)cell / reader.ReadUInt16();
            for (int i = 0; i < count; i++)
            {
                var rect = new Rect((i%columns)/(float)columns, 1-(1+i/columns)/(float)rows, 1f/columns, 1f/rows);
                glyphs.Add((char)reader.ReadUInt16(), (rect, reader.ReadSingle()));
            }
            distance = new Texture2D(columns*cell, rows*cell, TextureFormat.R8, false, true) { name = "Skyrelay type" };
            distance.LoadRawTextureData(reader.ReadBytes(distance.width * distance.height));
            distance.Apply(false, true);
            var shader = Resources.Load<Shader>("Deck");
            letters = new Material(shader) { mainTexture = distance };
            letters.EnableKeyword("LETTERING");
            paint = new Material(shader) { mainTexture = Resources.Load<Texture2D>("DeckArt") };
            int artCount = reader.ReadUInt16();
            for (int i = 0; i < artCount; i++)
            {
                var name = reader.ReadString();
                var rect = new Rect(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                var mesh = new Mesh { name = name };
                Quad(Vector2.zero, 1, rect, Color.white);
                Upload(mesh);
                mesh.UploadMeshData(true);
                artwork.Add(name, mesh);
            }
        }

        public Mesh this[string name] => artwork[name];

        public MeshFilter Art(Transform anchor, string name, float x, float y, float width, float height, int layer = 2)
        {
            var item = Visuals.MeshObject(name, artwork[name], anchor, new Vector3(x,y,0),
                new Vector3(width,height,1), paint);
            item.GetComponent<MeshRenderer>().sortingOrder = layer;
            return item.GetComponent<MeshFilter>();
        }

        public BillboardText Text(string name, Transform parent, Vector3 position, string value, Color ink,
            float em, float maxWidth, float x = 0, float y = 0, int layer = 5)
        {
            var mesh = new Mesh { name = name };
            mesh.MarkDynamic();
            var item = Visuals.MeshObject(name, mesh, parent, position, Vector3.one, letters);
            item.GetComponent<MeshRenderer>().sortingOrder = layer;
            var label = item.AddComponent<BillboardText>();
            label.enabled = !parent.TryGetComponent<BillboardText>(out _);
            label.Face = this;
            label.Mesh = mesh;
            label.Em = em;
            label.Offset = new Vector2(x, y);
            label.MaxWidth = maxWidth;
            label.color = ink;
            label.text = value;
            return label;
        }

        internal void Typeset(BillboardText label)
        {
            float length = 0;
            foreach (char c in label.text)
                length += glyphs.TryGetValue(c, out var glyph) ? glyph.advance : glyphs['?'].advance;
            float em = Mathf.Min(label.Em, label.MaxWidth / Mathf.Max(length, 1));
            float x = label.Offset.x - em*length*.5f;
            Color32 ink = label.color.linear;
            foreach (char c in label.text)
            {
                if (!glyphs.TryGetValue(c, out var glyph))
                {
                    Debug.LogError($"Rebuild the Skyrelay deck: missing glyph {c}");
                    glyph = glyphs['?'];
                }
                float width = glyph.advance*em;
                if (c != ' ') Quad(new Vector2(x+width*.5f, label.Offset.y), cellEm*em, glyph.rect, ink);
                x += width;
            }
            Upload(label.Mesh);
        }

        void Quad(Vector2 center, float side, Rect rect, Color32 ink)
        {
            int i = vertices.Count;
            float h = side*.5f;
            vertices.Add(center + new Vector2(-h,-h));
            vertices.Add(center + new Vector2(-h,h));
            vertices.Add(center + new Vector2(h,h));
            vertices.Add(center + new Vector2(h,-h));
            uv.Add(rect.min);
            uv.Add(new Vector2(rect.xMin, rect.yMax));
            uv.Add(rect.max);
            uv.Add(new Vector2(rect.xMax, rect.yMin));
            for (int j = 0; j < 4; j++) colors.Add(ink);
            indices.Add(i); indices.Add(i+1); indices.Add(i+2);
            indices.Add(i); indices.Add(i+2); indices.Add(i+3);
        }

        void Upload(Mesh mesh)
        {
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(indices, 0);
            vertices.Clear();
            colors.Clear();
            uv.Clear();
            indices.Clear();
        }

        internal static void Release(Object item)
        {
            if (Application.isPlaying) Object.Destroy(item);
            else Object.DestroyImmediate(item);
        }

        public void Dispose()
        {
            foreach (var mesh in artwork.Values) Release(mesh);
            Release(letters);
            Release(paint);
            Release(distance);
        }
    }
}
