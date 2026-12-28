// Just enough of the Unity API, working, to run the ability effects outside Unity: vectors, turns, objects in
// a hierarchy, meshes and materials that can be written to a file. Only for Tools/abilitypreview.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace UnityEngine
{
    public struct Vector2
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
    }

    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static Vector3 zero => new Vector3(0, 0, 0);
        public static Vector3 one => new Vector3(1, 1, 1);
        public static Vector3 up => new Vector3(0, 1, 0);
        public static Vector3 down => new Vector3(0, -1, 0);
        public static Vector3 forward => new Vector3(0, 0, 1);
        public static Vector3 right => new Vector3(1, 0, 0);
        public float sqrMagnitude => x * x + y * y + z * z;
        public float magnitude => MathF.Sqrt(sqrMagnitude);
        public Vector3 normalized { get { float m = magnitude; return m > 1e-5f ? this * (1f / m) : zero; } }
        public static Vector3 Lerp(Vector3 a, Vector3 b, float t) => a + (b - a) * Mathf.Clamp01(t);
        public static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
        public static float Distance(Vector3 a, Vector3 b) => (a - b).magnitude;
        public static Vector3 Cross(Vector3 a, Vector3 b) => new Vector3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
        public static Vector3 Min(Vector3 a, Vector3 b) => new Vector3(MathF.Min(a.x, b.x), MathF.Min(a.y, b.y), MathF.Min(a.z, b.z));
        public static Vector3 Max(Vector3 a, Vector3 b) => new Vector3(MathF.Max(a.x, b.x), MathF.Max(a.y, b.y), MathF.Max(a.z, b.z));
        public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new Vector3(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vector3 operator -(Vector3 a) => new Vector3(-a.x, -a.y, -a.z);
        public static Vector3 operator *(Vector3 a, float d) => new Vector3(a.x * d, a.y * d, a.z * d);
        public static Vector3 operator *(float d, Vector3 a) => a * d;
        public static Vector3 operator /(Vector3 a, float d) => a * (1f / d);
    }

    public struct Quaternion
    {
        public float x, y, z, w;
        public Quaternion(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
        public static Quaternion identity => new Quaternion(0, 0, 0, 1);

        public static Quaternion operator *(Quaternion a, Quaternion b) => new Quaternion(
            a.w * b.x + a.x * b.w + a.y * b.z - a.z * b.y,
            a.w * b.y + a.y * b.w + a.z * b.x - a.x * b.z,
            a.w * b.z + a.z * b.w + a.x * b.y - a.y * b.x,
            a.w * b.w - a.x * b.x - a.y * b.y - a.z * b.z);

        public static Vector3 operator *(Quaternion q, Vector3 v)
        {
            var u = new Vector3(q.x, q.y, q.z);
            var t = 2f * Vector3.Cross(u, v);
            return v + q.w * t + Vector3.Cross(u, t);
        }

        static Quaternion Axis(Vector3 axis, float degrees)
        {
            float half = degrees * Mathf.Deg2Rad * .5f, s = MathF.Sin(half);
            return new Quaternion(axis.x * s, axis.y * s, axis.z * s, MathF.Cos(half));
        }

        /// <summary>Unity's order: around z, then x, then y.</summary>
        public static Quaternion Euler(float x, float y, float z) => Axis(Vector3.up, y) * Axis(Vector3.right, x) * Axis(Vector3.forward, z);
        public static Quaternion Inverse(Quaternion q) => new Quaternion(-q.x, -q.y, -q.z, q.w);
        public static Quaternion LookRotation(Vector3 forward) => LookRotation(forward, Vector3.up);

        public static Quaternion LookRotation(Vector3 forward, Vector3 up)
        {
            var f = forward.normalized;
            if (f.sqrMagnitude < .5f) return identity;
            var r = Vector3.Cross(up, f).normalized;
            if (r.sqrMagnitude < .5f) r = Vector3.right;
            var u = Vector3.Cross(f, r);
            float trace = r.x + u.y + f.z;
            if (trace > 0f)
            {
                float s = MathF.Sqrt(trace + 1f) * 2f;
                return new Quaternion((u.z - f.y) / s, (f.x - r.z) / s, (r.y - u.x) / s, s * .25f);
            }
            if (r.x > u.y && r.x > f.z)
            {
                float s = MathF.Sqrt(1f + r.x - u.y - f.z) * 2f;
                return new Quaternion(s * .25f, (u.x + r.y) / s, (f.x + r.z) / s, (u.z - f.y) / s);
            }
            if (u.y > f.z)
            {
                float s = MathF.Sqrt(1f + u.y - r.x - f.z) * 2f;
                return new Quaternion((u.x + r.y) / s, s * .25f, (f.y + u.z) / s, (f.x - r.z) / s);
            }
            else
            {
                float s = MathF.Sqrt(1f + f.z - r.x - u.y) * 2f;
                return new Quaternion((f.x + r.z) / s, (f.y + u.z) / s, s * .25f, (r.y - u.x) / s);
            }
        }
    }

    public struct Color
    {
        public float r, g, b, a;
        public Color(float r, float g, float b, float a = 1f) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static Color white => new Color(1, 1, 1);
        public static Color black => new Color(0, 0, 0);
        public static Color Lerp(Color a, Color b, float t)
        {
            t = Mathf.Clamp01(t);
            return new Color(a.r + (b.r - a.r) * t, a.g + (b.g - a.g) * t, a.b + (b.b - a.b) * t, a.a + (b.a - a.a) * t);
        }
    }

    public struct Color32
    {
        public byte r, g, b, a;
        public Color32(byte r, byte g, byte b, byte a) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public override string ToString() => $"RGBA({r}, {g}, {b}, {a})";
        static byte Byte(float v) => (byte)MathF.Round(Mathf.Clamp01(v) * 255f);
        public static implicit operator Color32(Color c) => new Color32(Byte(c.r), Byte(c.g), Byte(c.b), Byte(c.a));
        public static implicit operator Color(Color32 c) => new Color(c.r / 255f, c.g / 255f, c.b / 255f, c.a / 255f);
    }

    public struct Mathf
    {
        public const float PI = MathF.PI, Deg2Rad = PI / 180f, Rad2Deg = 180f / PI;
        public static int CeilToInt(float f) => (int)MathF.Ceiling(f);
        public static int FloorToInt(float f) => (int)MathF.Floor(f);
        public static int RoundToInt(float f) => (int)MathF.Round(f);
        public static float Floor(float f) => MathF.Floor(f);
        public static float Abs(float f) => MathF.Abs(f);
        public static float Exp(float f) => MathF.Exp(f);
        public static float Pow(float f, float p) => MathF.Pow(f, p);
        public static float Sin(float f) => MathF.Sin(f);
        public static float Tan(float f) => MathF.Tan(f);
        public static float Cos(float f) => MathF.Cos(f);
        public static float Atan2(float y, float x) => MathF.Atan2(y, x);
        public static float Sqrt(float f) => MathF.Sqrt(f);
        public static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
        public static float Clamp(float v, float a, float b) => v < a ? a : v > b ? b : v;
        public static int Clamp(int v, int a, int b) => v < a ? a : v > b ? b : v;
        public static float Max(float a, float b) => a > b ? a : b;
        public static int Max(int a, int b) => a > b ? a : b;
        public static float Min(float a, float b) => a < b ? a : b;
        public static int Min(int a, int b) => a < b ? a : b;
        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
        public static float Repeat(float t, float length) => Clamp(t - MathF.Floor(t / length) * length, 0f, length);
        public static float SmoothStep(float a, float b, float t) { t = Clamp01(t); t = t * t * (3f - 2f * t); return a + (b - a) * t; }
    }

    public class Object
    {
        public string name = "";
        public bool destroyed;
        public static readonly List<(Object what, float at)> Later = new List<(Object, float)>();
        public static void Destroy(Object o, float seconds) => Later.Add((o, Time.time + seconds));
        public static void DestroyDue()
        {
            foreach (var l in Later) if (Time.time >= l.at) Destroy(l.what);
            Later.RemoveAll(l => Time.time >= l.at);
        }

        public static void Destroy(Object o)
        {
            if (o is GameObject go) { go.SetActive(false); go.transform.SetParent(null, false); GameObject.All.Remove(go); foreach (var c in go.transform.children.ToArray()) Destroy(c.gameObject); }
            if (!ReferenceEquals(o, null)) o.destroyed = true;
        }
        public static bool operator ==(Object a, Object b) => ReferenceEquals(a, b) || (Gone(a) && Gone(b));
        public static bool operator !=(Object a, Object b) => !(a == b);
        static bool Gone(Object o) => ReferenceEquals(o, null) || o.destroyed;
        public override bool Equals(object other) => ReferenceEquals(this, other);
        public override int GetHashCode() => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this);
    }

    public class Component : Object
    {
        public GameObject gameObject;
        public Transform transform => gameObject.transform;
        public T GetComponent<T>() where T : Component => gameObject.GetComponent<T>();
    }

    public class Behaviour : Component { public bool enabled = true; }
    public class MonoBehaviour : Behaviour { }
    public class Collider : Component { }

    public class Transform : Component, IEnumerable
    {
        public readonly List<Transform> children = new List<Transform>();
        public Transform parent;
        public Vector3 localPosition = Vector3.zero, localScale = Vector3.one;
        public Quaternion localRotation = Quaternion.identity;

        public Quaternion rotation
        {
            get => parent == null ? localRotation : parent.rotation * localRotation;
            set => localRotation = parent == null ? value : Inverse(parent.rotation) * value;
        }

        public Vector3 position
        {
            get => parent == null ? localPosition : parent.TransformPoint(localPosition);
            set
            {
                if (parent == null) { localPosition = value; return; }
                var v = Inverse(parent.rotation) * (value - parent.position);
                var s = parent.lossyScale;
                localPosition = new Vector3(v.x / s.x, v.y / s.y, v.z / s.z);
            }
        }

        public Vector3 forward => rotation * Vector3.forward;
        public Vector3 right => rotation * Vector3.right;
        public Vector3 up => rotation * Vector3.up;

        public Vector3 lossyScale
        {
            get { if (parent == null) return localScale; var p = parent.lossyScale; return new Vector3(p.x * localScale.x, p.y * localScale.y, p.z * localScale.z); }
        }

        static Quaternion Inverse(Quaternion q) => new Quaternion(-q.x, -q.y, -q.z, q.w);

        public Vector3 TransformPoint(Vector3 p)
        {
            p = localRotation * new Vector3(p.x * localScale.x, p.y * localScale.y, p.z * localScale.z) + localPosition;
            return parent == null ? p : parent.TransformPoint(p);
        }

        public void SetParent(Transform to) => SetParent(to, true);
        public void SetParent(Transform to, bool worldPositionStays)
        {
            if (!ReferenceEquals(parent, null)) parent.children.Remove(this);
            parent = to;
            if (!ReferenceEquals(to, null)) to.children.Add(this);
        }

        public void SetPositionAndRotation(Vector3 p, Quaternion r) { rotation = r; position = p; }
        public Transform Find(string n) => children.FirstOrDefault(c => c.gameObject.name == n);
        public IEnumerator GetEnumerator() => children.GetEnumerator();
    }

    public enum PrimitiveType { Sphere, Capsule, Cylinder, Cube, Plane, Quad }

    public class GameObject : Object
    {
        public static readonly List<GameObject> All = new List<GameObject>();
        public readonly Transform transform = new Transform();
        public readonly List<Component> components = new List<Component>();
        public int layer;
        public bool activeSelf = true;
        public GameObject(string name = "") { this.name = name; transform.gameObject = this; All.Add(this); }
        public void SetActive(bool on) => activeSelf = on;
        public bool Shown { get { for (var t = transform; !ReferenceEquals(t, null); t = t.parent) if (!t.gameObject.activeSelf) return false; return true; } }
        public T AddComponent<T>() where T : Component, new() { var c = new T { gameObject = this }; components.Add(c); return c; }
        public T GetComponent<T>() where T : Component => components.OfType<T>().FirstOrDefault();
    }

    public struct Bounds
    {
        public Vector3 center, size;
        public Bounds(Vector3 c, Vector3 s) { center = c; size = s; }
        public Vector3 min => center - size * .5f;
        public Vector3 max => center + size * .5f;
        public void Encapsulate(Bounds b)
        {
            Vector3 lo = Vector3.Min(min, b.min), hi = Vector3.Max(max, b.max);
            center = (lo + hi) * .5f; size = hi - lo;
        }
    }

    public class Mesh : Object
    {
        public List<Vector3> vertices = new List<Vector3>(), normals = new List<Vector3>();
        public List<Vector2> uvs = new List<Vector2>();
        public List<Color32> colors = new List<Color32>();
        public List<int> triangles = new List<int>();
        public Bounds bounds { get; set; }
        public Rendering.IndexFormat indexFormat;
        public void Clear() { vertices.Clear(); normals.Clear(); uvs.Clear(); colors.Clear(); triangles.Clear(); }
        public void MarkDynamic() { }
        public void SetVertices(List<Vector3> v) => vertices = new List<Vector3>(v);
        public void SetNormals(List<Vector3> v) => normals = new List<Vector3>(v);
        public void SetUVs(int channel, List<Vector2> v) => uvs = new List<Vector2>(v);
        public void SetColors(List<Color32> v) => colors = new List<Color32>(v);
        public void SetTriangles(List<int> t, int sub) => triangles = new List<int>(t);
        public void SetTriangles(int[] t, int sub) => triangles = new List<int>(t);
        public void RecalculateTangents() { }
        public void RecalculateBounds()
        {
            Vector3 lo = vertices[0], hi = vertices[0];
            foreach (var v in vertices) { lo = Vector3.Min(lo, v); hi = Vector3.Max(hi, v); }
            bounds = new Bounds((lo + hi) * .5f, hi - lo);
        }
    }

    public class MeshFilter : Component { public Mesh sharedMesh; }
    public class Renderer : Component
    {
        public bool enabled = true, receiveShadows;
        public Material sharedMaterial;
        public Rendering.ShadowCastingMode shadowCastingMode;
    }
    public class MeshRenderer : Renderer { }

    public class Shader : Object { }

    public class Material : Object
    {
        public Shader shader;
        public Color color = Color.white;
        public Texture2D texture;
        public bool glow;
        public Material(Shader s) { shader = s; }
        public Material(Material m) { shader = m.shader; color = m.color; texture = m.texture; glow = m.glow; }
        public bool HasProperty(string n) => false;
        public void SetTexture(string n, Texture2D t) { if (n == "_MainTex") texture = t; }
        public void SetFloat(string n, float v) { }
        public void EnableKeyword(string n) { }
    }

    public enum TextureFormat { RGBA32 = 4, R8 = 63 }
    public enum TextureWrapMode { Repeat, Clamp }
    public enum FilterMode { Point, Bilinear, Trilinear }

    public class Texture2D : Object
    {
        public int width, height;
        public string file;
        public Color[] pixels;
        public TextureWrapMode wrapMode;
        public FilterMode filterMode;
        public int anisoLevel;
        public Texture2D(int w, int h, TextureFormat f, bool mips, bool linear = false) { width = w; height = h; pixels = new Color[w * h]; }
        public void SetPixel(int x, int y, Color c) => pixels[y * width + x] = c;
        public void SetPixels(Color[] c) => pixels = (Color[])c.Clone();
        public void Apply() { }
        public void Apply(bool mips) { }
    }

    public class TextAsset : Object { public byte[] bytes; public string text => System.Text.Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF'); }

    /// <summary>Reads the game's Resources folder.</summary>
    public static class Resources
    {
        public static string Root;

        public static T Load<T>(string path) where T : Object
        {
            string full = Path.Combine(Root, path);
            if (typeof(T) == typeof(Shader)) return File.Exists(full + ".shader") ? new Shader { name = path } as T : null;
            if (typeof(T) == typeof(Texture2D)) return File.Exists(full + ".jpg") ? new Texture2D(1, 1, TextureFormat.RGBA32, false) { name = path, file = full + ".jpg" } as T : null;
            foreach (string end in new[] { ".json", ".bytes" })
                if (File.Exists(full + end)) return new TextAsset { name = Path.GetFileName(path), bytes = File.ReadAllBytes(full + end) } as T;
            return null;
        }

        public static T[] LoadAll<T>(string folder) where T : Object =>
            Directory.GetFiles(Path.Combine(Root, folder), "*.json").Select(f => Load<T>(folder + "/" + Path.GetFileNameWithoutExtension(f))).ToArray();
    }

    public static class JsonUtility
    {
        public static T FromJson<T>(string json) => JsonSerializer.Deserialize<T>(json, new JsonSerializerOptions { IncludeFields = true });
    }

    public static class Debug
    {
        public static void Log(object o) { }
        public static void LogWarning(object o) => Console.WriteLine("WARNING " + o);
        public static void LogError(object o) => Console.WriteLine("ERROR " + o);
    }

    public static class Time { public static float deltaTime, time; }

    public class Camera : Behaviour { public static Camera main; public float fieldOfView = 60f, aspect = 16f / 9f; }

    public enum QueryTriggerInteraction { UseGlobal, Ignore, Collide }
    public struct RaycastHit { public Vector3 point, normal; public float distance; }

    /// <summary>Rays hit the clip's boxes: the same ones the rules use.</summary>
    public static class Physics
    {
        public static DuckAndCover.Core.IWorldQuery World;

        public static bool Raycast(Vector3 origin, Vector3 direction, out RaycastHit hit, float max, int mask, QueryTriggerInteraction triggers)
        {
            hit = default;
            var o = new DuckAndCover.Core.Vec3(origin.x, origin.y, origin.z);
            var d = direction.normalized;
            if (World == null || !World.Raycast(o, new DuckAndCover.Core.Vec3(d.x, d.y, d.z), max, 0, out var found)) return false;
            if (found.distance < 1e-4f) return false; // Unity's rays skip a box they start inside
            hit.point = new Vector3(found.point.x, found.point.y, found.point.z);
            hit.distance = found.distance;
            return true;
        }
    }
}

namespace UnityEngine.Rendering
{
    public enum ShadowCastingMode { Off, On, TwoSided, ShadowsOnly }
    public enum IndexFormat { UInt16, UInt32 }
}
