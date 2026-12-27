using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using DuckAndCover.Core;
using UnityEngine;

namespace DuckAndCover.Game
{
    /// <summary>
    /// Modelled environment pieces (Breakwater's jungle walls, rocks, low walls, crates, temple pieces,
    /// Bastions and pads), made in Blender from the scripts in the project's art/env-assets-v2 folder.
    ///
    /// Each piece is a small binary mesh in Data/Resources/EnvArt (&lt;name&gt;.bytes, format DCM2) with its
    /// painted look baked into &lt;name&gt;_c.jpg and, for pieces that were lightened, a normal map
    /// &lt;name&gt;_n.jpg. Binary meshes and JPEGs need no Git LFS. Glowing parts (trim lights, crystals) are
    /// flat colours that light themselves. Every piece is drawn only: nothing here has a collider.
    ///
    /// Pieces are modelled in metres on their gameplay box, origin at the floor centre, length along x,
    /// depth along z. <see cref="Fit"/> stretches modules over a block's box so the solid drawing never leaves
    /// the collider; only loose leaves hang past it (see <see cref="Boxes"/>). When a piece is missing, <see cref="Has"/> is false and callers keep the code-made look.
    ///
    /// So that pieces side by side don't look copied, a piece may have more models (&lt;name&gt;B, C and on to H, each with its own stones) and
    /// more paint coats of one model (&lt;name&gt;_c2.jpg, _c3.jpg: other cracks, shades, moss, wear), and every model is also
    /// bent into a few shapes here. Pieces a map uses by the hundred also have two light models for further off
    /// (&lt;name&gt;_far.bytes, _far2.bytes, same paint), swapped by a LODGroup. <see cref="PieceVariety"/> decides which one stands where.
    /// </summary>
    public static class EnvArt
    {
        public const string Folder = "EnvArt/";

        class PartData
        {
            public string key;
            public Mesh mesh;
            public Material material;
            /// <summary>The mesh in each bend, made when first used. Bend 0 is the mesh itself.</summary>
            public Mesh[] bent;
        }

        class Piece
        {
            public PartData[] parts;
            public Bounds bounds;
            /// <summary>The body's paint coats. The first is the piece's own; all share its normal map.</summary>
            public Material[] coats;
        }

        /// <summary>Paint coats a model can have.</summary>
        const int MaxCoats = 3;

        /// <summary>Bends per model, counting the model as made.</summary>
        const int Bends = 4;

        static readonly Dictionary<string, Piece> cache = new Dictionary<string, Piece>();

        /// <summary>Is the piece in the build?</summary>
        public static bool Has(string name) => Get(name) != null;

        /// <summary>
        /// The gameplay box each kind of piece is modelled on (length, height, depth). Pieces are stretched by this
        /// and not by their mesh, because leaves hang up to 12 cm past the ends, 25 cm past the faces: measured
        /// by the mesh, the stone would shrink away from its collider.
        /// </summary>
        static readonly Dictionary<string, Vector3> Boxes = new Dictionary<string, Vector3>
        {
            { "EnvHedge", new Vector3(4f, 6.5f, 2f) }, { "EnvRockWall", new Vector3(4f, 6.5f, 2f) },
            { "EnvLowWall", new Vector3(3f, 1.25f, 0.5f) }, { "EnvRockCover", new Vector3(2f, 1.25f, 2f) },
            { "EnvCrate", new Vector3(1.5f, 1.5f, 1.5f) }, { "EnvCrateStack", new Vector3(1.6f, 2.6f, 1.6f) },
            { "EnvCrateStackWide", new Vector3(2f, 2.6f, 2f) },
            { "EnvTempleGate", new Vector3(10f, 6.5f, 1f) }, { "EnvTempleRuin", new Vector3(7f, 3f, 1.5f) },
        };

        /// <summary>The piece's gameplay box in metres (Unity axes), or its mesh's size for a piece that isn't fitted to blocks.</summary>
        public static Vector3 Size(string name)
        {
            if (Boxes.TryGetValue(name, out var box) || Boxes.TryGetValue(name.Substring(0, name.Length - 1), out box)) return box;
            var p = Get(name);
            return p == null ? Vector3.one : p.bounds.size;
        }

        /// <summary>From how many metres away the two light models take over.</summary>
        const float FarFrom = 22f, Far2From = 45f;

        /// <summary>How many paint coats the piece has (1 when there is only its own, or no piece).</summary>
        public static int CoatCount(string name)
        {
            var p = Get(name);
            return p == null ? 1 : p.coats.Length;
        }

        static Piece Get(string name)
        {
            if (cache.TryGetValue(name, out var found)) return found;
            Piece piece = null;
            try
            {
                var data = Resources.Load<TextAsset>(Folder + name);
                if (data != null) piece = Read(name, data.bytes);
            }
            catch (Exception e)
            {
                Debug.LogWarning("EnvArt: could not read " + name + ": " + e.Message);
                piece = null;
            }
            cache[name] = piece;
            return piece;
        }

        static Piece Read(string name, byte[] bytes)
        {
            using (var r = new BinaryReader(new MemoryStream(bytes)))
            {
                var magic = Encoding.ASCII.GetString(r.ReadBytes(4));
                if (magic != "DCM2") throw new InvalidDataException("not a DCM2 mesh");
                int subs = r.ReadInt32(), count = r.ReadInt32();
                var pos = new Vector3[count];
                var nrm = new Vector3[count];
                var uv = new Vector2[count];
                for (int i = 0; i < count; i++)
                {
                    pos[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    nrm[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    uv[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
                }
                int cut = name.IndexOf("_far", StringComparison.Ordinal);
                string paintName = cut < 0 ? name : name.Substring(0, cut); // the light models wear the piece's own paint
                var albedo = Resources.Load<Texture2D>(Folder + paintName + "_c");
                var normal = Resources.Load<Texture2D>(Folder + paintName + "_n");
                if (albedo == null)
                    Debug.LogError("Duck and Cover: environment piece " + name + " has no colour texture: Resources/" + Folder + paintName + "_c did not load as a Texture2D.");
                var parts = new List<PartData>();
                var bounds = new Bounds();
                bool first = true;
                for (int s = 0; s < subs; s++)
                {
                    int keyLength = r.ReadUInt16();
                    string key = Encoding.UTF8.GetString(r.ReadBytes(keyLength));
                    var glow = new Color(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), 1f);
                    float strength = r.ReadSingle();
                    int n = r.ReadInt32();
                    var idx = new int[n];
                    for (int i = 0; i < n; i++) idx[i] = r.ReadInt32();
                    var mesh = SubMesh(name + " " + key, pos, nrm, uv, idx);
                    if (mesh == null) continue;
                    if (first) { bounds = mesh.bounds; first = false; } else bounds.Encapsulate(mesh.bounds);
                    var material = key == "body" ? Body(albedo, normal) : Glow(glow, strength);
                    parts.Add(new PartData { key = key, mesh = mesh, material = material });
                }
                var coats = new List<Material> { Body(albedo, normal) };
                for (int i = 2; albedo != null && i <= MaxCoats; i++)
                {
                    var paint = Resources.Load<Texture2D>(Folder + paintName + "_c" + i);
                    if (paint == null) break;
                    coats.Add(Body(paint, normal));
                }
                return new Piece { parts = parts.ToArray(), bounds = bounds, coats = coats.ToArray() };
            }
        }

        /// <summary>One submesh as its own mesh (only the vertices it uses), so each part can be recoloured on its own.</summary>
        static Mesh SubMesh(string name, Vector3[] pos, Vector3[] nrm, Vector2[] uv, int[] idx)
        {
            if (idx.Length == 0) return null;
            var map = new Dictionary<int, int>();
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<Vector2>();
            var tris = new int[idx.Length];
            for (int i = 0; i < idx.Length; i++)
            {
                int k = idx[i];
                if (!map.TryGetValue(k, out int j))
                {
                    j = v.Count; map[k] = j;
                    v.Add(pos[k]); n.Add(nrm[k]); t.Add(uv[k]);
                }
                tris[i] = j;
            }
            var mesh = new Mesh { name = name };
            if (v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, t);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        /// <summary>How far a piece may bend: crates are built straight, and cover keeps its height.</summary>
        static float BendStrength(string name)
        {
            if (name.StartsWith("EnvCrate")) return 0f;
            if (name.StartsWith("EnvLowWall") || name.StartsWith("EnvRockCover") || name.StartsWith("EnvTemple")) return 0.5f;
            return 1f;
        }

        /// <summary>A part's mesh in one of the piece's bends (see <see cref="PieceVariety.Bend"/>), shared by every copy that uses it.</summary>
        static Mesh Bent(PartData part, Vector3 box, int bend, float strength)
        {
            if (bend <= 0 || strength <= 0f) return part.mesh;
            if (part.bent == null) part.bent = new Mesh[Bends];
            if (part.bent[bend] != null) return part.bent[bend];
            var half = new Vec3(box.x * 0.5f, box.y, box.z * 0.5f);
            var v = part.mesh.vertices;
            var n = part.mesh.normals;
            const float e = 0.01f;
            Vector3 At(Vector3 p) => PieceVariety.Bend(p.ToVec3(), half, bend, strength).ToVector3();
            for (int i = 0; i < v.Length; i++)
            {
                // Normals turn with the surface: cross products of how the bend moves the three axes.
                var at = At(v[i]);
                var dx = At(v[i] + new Vector3(e, 0f, 0f)) - at;
                var dy = At(v[i] + new Vector3(0f, e, 0f)) - at;
                var dz = At(v[i] + new Vector3(0f, 0f, e)) - at;
                n[i] = (Vector3.Cross(dy, dz) * n[i].x + Vector3.Cross(dz, dx) * n[i].y + Vector3.Cross(dx, dy) * n[i].z).normalized;
                v[i] = at;
            }
            var mesh = new Mesh { name = part.mesh.name + " bend " + bend };
            mesh.indexFormat = part.mesh.indexFormat;
            mesh.SetVertices(new List<Vector3>(v));
            mesh.SetNormals(new List<Vector3>(n));
            mesh.SetUVs(0, new List<Vector2>(part.mesh.uv));
            mesh.SetTriangles(part.mesh.triangles, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            part.bent[bend] = mesh;
            return mesh;
        }

        static readonly Dictionary<string, List<string>> models = new Dictionary<string, List<string>>();

        /// <summary>Every model a piece has: the name itself, then its B, C, D ... versions, as far as the build has them.</summary>
        static List<string> Models(string name)
        {
            if (models.TryGetValue(name, out var have)) return have;
            have = new List<string>();
            if (Get(name) != null) have.Add(name);
            for (char letter = 'B'; have.Count > 0 && letter <= 'H' && Get(name + letter) != null; letter++) have.Add(name + letter);
            models[name] = have;
            return have;
        }

        /// <summary>The fewest paint coats any of these models has.</summary>
        static int Coats(List<string> models)
        {
            int coats = MaxCoats;
            foreach (var m in models) coats = Math.Min(coats, Get(m).coats.Length);
            return coats;
        }

        static readonly Dictionary<Texture2D, Material> bodies = new Dictionary<Texture2D, Material>();

        static Material Body(Texture2D albedo, Texture2D normal)
        {
            if (albedo == null) return Paint.For(Color.white);
            if (bodies.TryGetValue(albedo, out var m) && m != null) return m;
            // A copy of the shared painted material, so adding the normal map stays on this piece.
            m = new Material(Paint.Textured(albedo));
            m.name = "EnvArt " + albedo.name;
            if (normal != null && m.HasProperty("_BumpMap"))
            {
                m.SetTexture("_BumpMap", normal);
                m.SetFloat("_BumpScale", 1f);
                m.EnableKeyword("_NORMALMAP");
            }
            bodies[albedo] = m;
            return m;
        }

        /// <summary>A glowing flat colour (trim light, crystal). The colour lives in a one-pixel texture, as with <see cref="Paint"/>.</summary>
        public static Material Glow(Color color, float strength = 1f)
        {
            Color32 key = color;
            var tex = GlowTexture(key, strength > 0.05f);
            return Paint.Textured(tex, strength > 0.05f);
        }

        static readonly Dictionary<string, Texture2D> glowTextures = new Dictionary<string, Texture2D>();

        static Texture2D GlowTexture(Color32 c, bool lit)
        {
            string key = c + "|" + lit;
            if (glowTextures.TryGetValue(key, out var t) && t != null) return t;
            t = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            t.name = "EnvArt glow " + key;
            t.SetPixel(0, 0, c);
            t.Apply();
            glowTextures[key] = t;
            return t;
        }

        /// <summary>
        /// Puts a piece in the scene under <paramref name="parent"/>: one child per part, named by its material
        /// key ("body", "crystal_n", "team_a", ...). Returns null if the piece is missing.
        /// </summary>
        public static GameObject Place(Transform parent, string name, Vector3 position, Quaternion rotation, Vector3 scale, PieceLook look = default)
        {
            var p = Get(name);
            if (p == null) return null;
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = position;
            root.transform.localRotation = rotation;
            root.transform.localScale = scale;
            var near = Parts(root.transform, name, name, p, look, "");
            var far = Get(name + "_far");
            var far2 = Get(name + "_far2");
            if (far == null || far2 == null) return root;
            var group = root.AddComponent<LODGroup>();
            var levels = new[]
            {
                new LOD(1f, near), new LOD(0.5f, Parts(root.transform, name, name + "_far", far, look, " far")),
                new LOD(0f, Parts(root.transform, name, name + "_far2", far2, look, " far2")),
            };
            group.SetLODs(levels);
            group.RecalculateBounds();
            // A level holds while the piece's longest side fills more than this share of a 60 degree view.
            float side = group.size * Math.Max(Math.Abs(scale.x), Math.Max(Math.Abs(scale.y), Math.Abs(scale.z)));
            float fill = side * Math.Max(0.1f, QualitySettings.lodBias) / (2f * Mathf.Tan(30f * Mathf.Deg2Rad));
            levels[0].screenRelativeTransitionHeight = Math.Min(0.99f, fill / FarFrom);
            levels[1].screenRelativeTransitionHeight = Math.Min(0.98f, fill / Far2From);
            group.SetLODs(levels);
            return root;
        }

        /// <summary>The objects that draw one model of a placed piece, under its root, named by part and <paramref name="suffix"/>.</summary>
        static Renderer[] Parts(Transform root, string name, string model, Piece p, PieceLook look, string suffix)
        {
            var drawn = new List<Renderer>();
            foreach (var part in p.parts)
            {
                var go = new GameObject(part.key + suffix);
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = Bent(part, Size(name), look.bend, BendStrength(name));
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = part.key == "body" && look.coat < p.coats.Length ? p.coats[look.coat] : part.material;
                drawn.Add(renderer);
            }
            return drawn.ToArray();
        }

        /// <summary>
        /// Recolours a placed piece's crystal. A cut crystal is up to four parts, from its brightest facet to its
        /// darkest, so each gets its own shade of <paramref name="color"/>.
        /// </summary>
        public static void PaintCrystal(GameObject placed, Color color)
        {
            if (placed == null) return;
            foreach (Transform part in placed.transform)
            {
                if (!part.name.StartsWith("crystal_")) continue;
                var r = part.GetComponent<Renderer>();
                if (r == null) continue;
                var shade = part.name.EndsWith("_hi") ? Color.Lerp(color, Color.white, 0.6f)
                    : part.name.EndsWith("_lo") ? Color.Lerp(color, Color.black, 0.25f)
                    : part.name.EndsWith("_mid") ? color
                    : Color.Lerp(color, Color.white, 0.25f);
                r.sharedMaterial = Glow(shade);
            }
        }

        /// <summary>A part of a placed piece by its key, or null.</summary>
        public static GameObject Part(GameObject placed, string key)
        {
            if (placed == null) return null;
            var t = placed.transform.Find(key);
            return t == null ? null : t.gameObject;
        }

        /// <summary>
        /// Covers a box with a run of modules picked from all of a piece's models, so a long wall doesn't
        /// read as one object copied over and over: module lengths vary, neighbours overlap by
        /// <paramref name="overlap"/> metres so their rounded ends melt together, and each module is set back a
        /// little from the faces (<paramref name="depthJitter"/>) and a little lower (<paramref name="heightJitter"/>).
        /// Model, paint coat, bend, turn and mirroring come from <paramref name="variety"/>, which keeps every piece
        /// unlike the ones standing near it, in this run and in any other. <paramref name="wobble"/> turns each module
        /// up to that many degrees off straight, shrunk so its corners stay inside. Nothing ever leaves the box.
        /// <paramref name="each"/> gets every module with its index and its centre on the floor. Returns how many
        /// modules were placed.
        /// </summary>
        public static int FitRun(Transform parent, string name, Vector3 centre, Vector3 size, float module, System.Random rng, PieceVariety variety,
            float overlap = 0f, float heightJitter = 0f, float depthJitter = 0f, float wobble = 0f, Action<GameObject, int, Vector3> each = null)
        {
            var have = Models(name);
            if (have.Count == 0) return 0;
            int coats = Coats(have);
            bool alongX = size.x >= size.z;
            float length = alongX ? size.x : size.z, depth = alongX ? size.z : size.x;
            int count = Math.Max(1, (int)Math.Round(length / module));
            // Uneven module lengths that still add up to the box.
            var share = new float[count];
            float total = 0f;
            for (int i = 0; i < count; i++) { share[i] = count == 1 ? 1f : 0.75f + 0.5f * (float)rng.NextDouble(); total += share[i]; }
            var axis = alongX ? Vector3.right : Vector3.forward;
            var side = alongX ? Vector3.forward : Vector3.right;
            var bottom = centre - new Vector3(0f, size.y * 0.5f, 0f);
            float start = -length * 0.5f;
            for (int i = 0; i < count; i++)
            {
                float step = length * share[i] / total;
                float lo = start - (i > 0 ? overlap : 0f), hi = start + step + (i < count - 1 ? overlap : 0f);
                start += step;
                float d = depth * (1f - depthJitter * (float)rng.NextDouble());
                float shift = (depth - d) * 0.5f * (float)(rng.NextDouble() * 2.0 - 1.0);
                float h = size.y * (1f - heightJitter * (float)rng.NextDouble());
                float off = wobble * (float)(rng.NextDouble() * 2.0 - 1.0);
                var at = bottom + axis * ((lo + hi) * 0.5f) + side * shift;
                // A module about as long as it is deep can face any of four ways.
                var first = Size(name);
                bool square = Alike(hi - lo, d) && Alike(first.x, first.z);
                var look = variety.Next(name, at.x, at.z, have.Count, coats, Bends, square);
                var model = Size(have[look.shape]);
                float shrink = 1f / (Mathf.Cos(off * Mathf.Deg2Rad) + Mathf.Abs(Mathf.Sin(off * Mathf.Deg2Rad)));
                float wide = (hi - lo) * shrink, deep = d * shrink;
                if (look.turn % 2 == 1) { float t = wide; wide = deep; deep = t; }
                var scale = new Vector3(wide / Math.Max(0.01f, model.x), h / Math.Max(0.01f, model.y), deep / Math.Max(0.01f, model.z));
                if (look.mirror) scale.x = -scale.x; // mirrored end to end
                float yaw = (alongX ? 0f : 90f) + 90f * look.turn + off;
                var go = Place(parent, have[look.shape], at, Quaternion.Euler(0f, yaw, 0f), scale, look);
                if (each != null) each(go, i, at);
            }
            return count;
        }

        static bool Alike(float a, float b) => a < b * 1.2f && b < a * 1.2f;

        /// <summary>
        /// Covers a block's box with a piece: the piece's length runs along the box's longer side, repeated as
        /// modules of about <paramref name="module"/> metres, each stretched to fill its share of the box exactly.
        /// Returns how many modules were placed (0 if the piece is missing).
        /// </summary>
        public static int Fit(Transform parent, string name, Vector3 centre, Vector3 size, float module, PieceVariety variety, Action<GameObject, int> each = null)
        {
            var have = Models(name);
            if (have.Count == 0) return 0;
            int coats = Coats(have);
            bool alongX = size.x >= size.z;
            float length = alongX ? size.x : size.z, depth = alongX ? size.z : size.x;
            int n = Math.Max(1, (int)Math.Round(length / module));
            float step = length / n;
            var rotation = alongX ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f);
            var axis = alongX ? Vector3.right : Vector3.forward;
            var bottom = centre - new Vector3(0f, size.y * 0.5f, 0f);
            for (int i = 0; i < n; i++)
            {
                var at = bottom + axis * (-length * 0.5f + step * (i + 0.5f));
                var look = variety.Next(name, at.x, at.z, have.Count, coats, Bends, false);
                var model = Size(have[look.shape]);
                var scale = new Vector3(step / Math.Max(0.01f, model.x), size.y / Math.Max(0.01f, model.y), depth / Math.Max(0.01f, model.z));
                if (look.mirror) scale.x = -scale.x;
                var go = Place(parent, have[look.shape], at, rotation * Quaternion.Euler(0f, 90f * look.turn, 0f), scale, look);
                if (each != null) each(go, i);
            }
            return n;
        }
    }
}
