// A small working stand-in for the parts of Unity's UI the HUD's drawing code uses: objects, layout by anchors, meshes
// and text. Unlike Tests/UnityCompileCheck/UnityStubs.cs, which only has to compile, this one draws (see Painter.cs).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using SkiaSharp;

namespace UnityEngine
{
    public class Object
    {
        public string name = "";
        public static bool operator ==(Object a, Object b) => ReferenceEquals(a, b);
        public static bool operator !=(Object a, Object b) => !ReferenceEquals(a, b);
        public override bool Equals(object o) => ReferenceEquals(this, o);
        public override int GetHashCode() => base.GetHashCode();
    }

    public class Component : Object
    {
        public GameObject gameObject;
        public Transform transform => gameObject.transform;
        public T GetComponent<T>() where T : class => gameObject.GetComponent<T>();
    }

    public class MonoBehaviour : Component { }

    public class Transform : Component
    {
        public Transform parent;
        public readonly List<Transform> children = new List<Transform>();
        public Vector3 localPosition, localScale = Vector3.one, position;
        public Quaternion rotation;
        public void SetParent(Transform to, bool keepWorld = true)
        {
            parent = to;
            to?.children.Add(this);
        }
    }

    public sealed class RectTransform : Transform
    {
        public Vector2 anchorMin = new Vector2(0.5f, 0.5f), anchorMax = new Vector2(0.5f, 0.5f), pivot = new Vector2(0.5f, 0.5f), anchoredPosition, sizeDelta;
    }

    public sealed class GameObject : Object
    {
        public int layer;
        public bool activeSelf = true;
        public Transform transform;
        public readonly List<Component> parts = new List<Component>();
        public GameObject(string name, params Type[] types)
        {
            this.name = name;
            foreach (var t in types) Add(t);
            if (transform == null) Add(typeof(RectTransform));
        }
        Component Add(Type t)
        {
            var c = (Component)Activator.CreateInstance(t, true);
            c.gameObject = this;
            c.name = name;
            if (c is Transform place) transform = place;
            parts.Add(c);
            return c;
        }
        public T AddComponent<T>() where T : Component => (T)Add(typeof(T));
        public T GetComponent<T>() where T : class => parts.OfType<T>().FirstOrDefault();
        public void SetActive(bool on) => activeSelf = on;
    }

    public struct Vector2
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static Vector2 zero => default;
        public static Vector2 one => new Vector2(1f, 1f);
        public static Vector2 operator +(Vector2 a, Vector2 b) => new Vector2(a.x + b.x, a.y + b.y);
        public static Vector2 operator -(Vector2 a, Vector2 b) => new Vector2(a.x - b.x, a.y - b.y);
        public static Vector2 operator *(Vector2 a, float d) => new Vector2(a.x * d, a.y * d);
    }

    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static Vector3 one => new Vector3(1f, 1f, 1f);
        public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new Vector3(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vector3 operator *(Vector3 a, float d) => new Vector3(a.x * d, a.y * d, a.z * d);
    }

    public struct Vector4 { public static Vector4 zero => default; }
    public struct Quaternion { public static Quaternion LookRotation(Vector3 forward) => default; }

    public struct Color
    {
        public float r, g, b, a;
        public Color(float r, float g, float b, float a = 1f) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static Color white => new Color(1f, 1f, 1f);
        public static bool operator ==(Color x, Color y) => x.Equals(y);
        public static bool operator !=(Color x, Color y) => !x.Equals(y);
        public override bool Equals(object o) => base.Equals(o);
        public override int GetHashCode() => (r, g, b, a).GetHashCode();
    }

    public struct Color32
    {
        public byte r, g, b, a;
        static byte Byte(float v) => (byte)Math.Round(Math.Max(0f, Math.Min(1f, v)) * 255f);
        public static implicit operator Color32(Color c) => new Color32 { r = Byte(c.r), g = Byte(c.g), b = Byte(c.b), a = Byte(c.a) };
        public static implicit operator Color(Color32 c) => new Color(c.r / 255f, c.g / 255f, c.b / 255f, c.a / 255f);
    }

    public struct UIVertex { public Vector3 position; public Color32 color; }

    public static class Mathf
    {
        public const float PI = (float)Math.PI, Deg2Rad = PI / 180f, Rad2Deg = 180f / PI;
        public static float Abs(float v) => Math.Abs(v);
        public static float Min(float a, float b) => Math.Min(a, b);
        public static int Min(int a, int b) => Math.Min(a, b);
        public static float Max(float a, float b) => Math.Max(a, b);
        public static int Max(int a, int b) => Math.Max(a, b);
        public static float Clamp(float v, float a, float b) => v < a ? a : v > b ? b : v;
        public static float Clamp01(float v) => Clamp(v, 0f, 1f);
        public static float Sqrt(float v) => (float)Math.Sqrt(v);
        public static float Sin(float v) => (float)Math.Sin(v);
        public static float Tan(float v) => (float)Math.Tan(v);
        public static float SmoothStep(float from, float to, float t) { t = Clamp01(t); return from + (to - from) * t * t * (3f - 2f * t); }
        public static float Cos(float v) => (float)Math.Cos(v);
        public static float Atan2(float y, float x) => (float)Math.Atan2(y, x);
        public static int CeilToInt(float v) => (int)Math.Ceiling(v);
        public static int FloorToInt(float v) => (int)Math.Floor(v);
        public static int RoundToInt(float v) => (int)Math.Round(v);
        public static float Repeat(float t, float length) => Clamp(t - (float)Math.Floor(t / length) * length, 0f, length);
    }

    public static class Debug
    {
        public static int Problems;
        public static void Log(object m) => Console.WriteLine(m);
        public static void LogWarning(object m) { Problems++; Console.WriteLine("WARNING: " + m); }
        public static void LogError(object m) { Problems++; Console.WriteLine("ERROR: " + m); }
    }

    public sealed class TextAsset : Object { public string text; }

    public sealed class Font : Object
    {
        public SKTypeface face;
        public static string[] GetOSInstalledFontNames() => new string[0];
        public static Font CreateDynamicFontFromOSFont(string name, int size) => null;
    }

    /// <summary>Reads the game's own Data/Resources folder.</summary>
    public static class Resources
    {
        public static string Root = "Assets/DuckAndCover/Data/Resources";
        public static T Load<T>(string path) where T : Object
        {
            string at = Path.Combine(Root, path);
            if (typeof(T) == typeof(Font)) return File.Exists(at + ".ttf") ? new Font { name = path, face = SKTypeface.FromFile(at + ".ttf") } as T : null;
            return File.Exists(at + ".json") ? Read(at + ".json") as T : null;
        }
        public static T[] LoadAll<T>(string path) where T : Object =>
            Directory.GetFiles(Path.Combine(Root, path), "*.json").OrderBy(f => f, StringComparer.Ordinal).Select(f => Read(f) as T).ToArray();
        static TextAsset Read(string file) => new TextAsset { name = Path.GetFileNameWithoutExtension(file), text = File.ReadAllText(file) };
        public static T GetBuiltinResource<T>(string path) where T : Object => null;
    }

    public static class JsonUtility
    {
        static readonly JsonSerializerOptions Options = new JsonSerializerOptions { IncludeFields = true };
        public static T FromJson<T>(string json) => JsonSerializer.Deserialize<T>(json, Options);
    }

    [AttributeUsage(AttributeTargets.Class)]
    public sealed class RequireComponent : Attribute { public RequireComponent(Type t) { } }

    public sealed class Camera : Component
    {
        public static Camera main => null;
        public float nearClipPlane, fieldOfView = 78f;
    }

    public enum RenderMode { ScreenSpaceOverlay, ScreenSpaceCamera, WorldSpace }
    public enum TextAnchor { UpperLeft, UpperCenter, UpperRight, MiddleLeft, MiddleCenter, MiddleRight, LowerLeft, LowerCenter, LowerRight }
    public enum HorizontalWrapMode { Wrap, Overflow }
    public enum VerticalWrapMode { Truncate, Overflow }

    public sealed class Canvas : Component
    {
        public RenderMode renderMode;
        public Camera worldCamera;
        public float planeDistance;
        public int sortingOrder;
        public bool pixelPerfect;
    }

    public sealed class CanvasRenderer : Component { public bool cullTransparentMesh; }
}

namespace UnityEngine.UI
{
    public abstract class Graphic : MonoBehaviour
    {
        public Color color = Color.white;
        public bool raycastTarget, useLegacyMeshGeneration;
        public RectTransform rectTransform => (RectTransform)transform;
        public void SetVerticesDirty() { }
        protected virtual void OnPopulateMesh(VertexHelper vh) { }
        public VertexHelper Mesh()
        {
            var vh = new VertexHelper();
            OnPopulateMesh(vh);
            return vh;
        }
    }

    public abstract class MaskableGraphic : Graphic { }
    public class Image : Graphic { }

    public sealed class VertexHelper
    {
        public readonly List<UIVertex> vertices = new List<UIVertex>();
        public readonly List<int> triangles = new List<int>();
        public int currentVertCount => vertices.Count;
        public void Clear() { vertices.Clear(); triangles.Clear(); }
        public void AddVert(Vector3 p, Color32 c, Vector4 uv) => vertices.Add(new UIVertex { position = p, color = c });
        public void AddTriangle(int a, int b, int c) { triangles.Add(a); triangles.Add(b); triangles.Add(c); }
        public void PopulateUIVertex(ref UIVertex v, int i) => v = vertices[i];
        public void SetUIVertex(UIVertex v, int i) => vertices[i] = v;
    }

    public abstract class BaseMeshEffect : MonoBehaviour
    {
        public bool IsActive() => true;
        public abstract void ModifyMesh(VertexHelper vh);
    }

    public class Shadow : BaseMeshEffect
    {
        public Color effectColor;
        public Vector2 effectDistance;
        public override void ModifyMesh(VertexHelper vh) { }
    }

    public sealed class Outline : Shadow { }

    public sealed class CanvasScaler : MonoBehaviour
    {
        public enum ScaleMode { ConstantPixelSize, ScaleWithScreenSize }
        public ScaleMode uiScaleMode;
        public Vector2 referenceResolution;
        public float matchWidthOrHeight;
    }

    /// <summary>Text, measured letter by letter with the font's own widths and no kerning, as Unity sets it.</summary>
    public sealed class Text : Graphic
    {
        public string text = "";
        public Font font;
        public int fontSize;
        public TextAnchor alignment;
        public HorizontalWrapMode horizontalOverflow;
        public VerticalWrapMode verticalOverflow;

        SKFont Sized() => new SKFont(font.face, fontSize);
        public float Advance(string s)
        {
            using var f = Sized();
            float w = 0f;
            foreach (char c in s) w += (float)Math.Round(f.MeasureText(new[] { f.GetGlyph(c) }));
            return w;
        }
        public float LineHeight { get { using var f = Sized(); return f.Metrics.Descent - f.Metrics.Ascent; } }
        public float Ascent { get { using var f = Sized(); return -f.Metrics.Ascent; } }
        public float preferredWidth => Advance(text);
        public float preferredHeight => Lines().Count * LineHeight;

        public List<string> Lines()
        {
            if (horizontalOverflow == HorizontalWrapMode.Overflow) return text.Split('\n').ToList();
            var lines = new List<string>();
            string line = "";
            foreach (var word in text.Split(' '))
            {
                string longer = line == "" ? word : line + " " + word;
                if (line != "" && Advance(longer) > rectTransform.sizeDelta.x) { lines.Add(line); line = word; }
                else line = longer;
            }
            lines.Add(line);
            return lines;
        }
    }
}
