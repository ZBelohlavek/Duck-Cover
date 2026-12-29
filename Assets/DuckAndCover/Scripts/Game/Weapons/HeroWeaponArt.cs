using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace DuckAndCover.Game
{
    /// <summary>
    /// One hero's weapon and first-person arms, read from Data/Resources/HeroWeapons (format DCW1, written by
    /// export2.py in the project's art/hero-weapons-v2/scripts). Binary meshes and JPEGs need no Git LFS.
    /// The mesh is modelled with the grip at the origin and the bore along z. Clips put each bone in camera
    /// space (x right, y up, z ahead); the "idle" clip is the resting hold and "run" the sprint; both loop.
    /// </summary>
    public class HeroWeaponArt
    {
        public const string Folder = "HeroWeapons/";

        public struct Bone
        {
            public string name;
            public Vector3 pivot;
        }

        public struct Pose
        {
            public Vector3 position;
            public Quaternion rotation;
            public float scale;
        }

        public class Socket
        {
            public string name;
            public int bone;
            public Vector3 position;
            /// <summary>The same point on the weapon a body holds (grip at the origin, bore along z).</summary>
            public Vector3 held;
        }

        public class Clip
        {
            public string name;
            public float seconds;
            public int frames;
            public Pose[] poses;

            public Pose At(float time, int bone, int bones)
            {
                float frame = Mathf.Clamp01(time / seconds) * (frames - 1);
                int first = Mathf.Min(Mathf.FloorToInt(frame), frames - 2);
                return Blend(poses[first * bones + bone], poses[(first + 1) * bones + bone], frame - first);
            }
        }

        public Mesh mesh;
        public Material material;
        public Bone[] bones;
        public Socket[] sockets;
        public readonly Dictionary<string, Clip> clips = new Dictionary<string, Clip>();
        /// <summary>The resting hold, with a slow breath.</summary>
        public Clip idle;
        /// <summary>The sprint: the weapon across the chest or put away, looping.</summary>
        public Clip run;
        /// <summary>The weapon alone, in the frame of the hand that holds it: "gun", and "shield" or "bolt" for some.</summary>
        public readonly Dictionary<string, Mesh> parts = new Dictionary<string, Mesh>();

        static readonly Dictionary<string, HeroWeaponArt> cache = new Dictionary<string, HeroWeaponArt>();

        public static HeroWeaponArt Get(string id)
        {
            if (cache.TryGetValue(id, out HeroWeaponArt found))
            {
                return found;
            }

            HeroWeaponArt art = null;
            TextAsset file = Resources.Load<TextAsset>(Folder + id);
            if (file == null)
            {
                Debug.LogError("Duck and Cover: no weapon art for '" + id + "' in Resources/" + Folder);
            }
            else
            {
                try
                {
                    art = Read(id, file.bytes);
                }
                catch (Exception e)
                {
                    Debug.LogError("Duck and Cover: could not read the weapon art '" + id + "': " + e.Message);
                }
            }
            cache[id] = art;
            return art;
        }

        public static Pose Blend(Pose a, Pose b, float t)
        {
            return new Pose
            {
                position = Vector3.Lerp(a.position, b.position, t),
                rotation = Quaternion.Slerp(a.rotation, b.rotation, t),
                scale = Mathf.Lerp(a.scale, b.scale, t),
            };
        }

        public Socket Find(string name)
        {
            foreach (Socket socket in sockets)
            {
                if (socket.name == name)
                {
                    return socket;
                }
            }
            return sockets[0];
        }

        // ============================================================================
        // Reading the file
        // Same order as export2.py writes it.
        // ============================================================================

        static HeroWeaponArt Read(string id, byte[] bytes)
        {
            using (BinaryReader reader = new BinaryReader(new MemoryStream(bytes)))
            {
                if (Encoding.ASCII.GetString(reader.ReadBytes(4)) != "DCW1")
                {
                    throw new InvalidDataException("not a DCW1 file");
                }

                HeroWeaponArt art = new HeroWeaponArt();
                int vertexCount = reader.ReadInt32();
                int triangleCount = reader.ReadInt32();
                List<Vector3> vertices = new List<Vector3>(vertexCount);
                List<Vector3> normals = new List<Vector3>(vertexCount);
                List<Vector2> uvs = new List<Vector2>(vertexCount);
                BoneWeight[] weights = new BoneWeight[vertexCount];
                for (int i = 0; i < vertexCount; i++)
                {
                    vertices.Add(ReadVector(reader));
                    normals.Add(ReadVector(reader));
                    uvs.Add(new Vector2(reader.ReadSingle(), reader.ReadSingle()));
                    weights[i] = ReadWeight(reader);
                }

                int[] triangles = new int[triangleCount * 3];
                for (int i = 0; i < triangles.Length; i++)
                {
                    triangles[i] = reader.ReadInt32();
                }

                art.bones = new Bone[reader.ReadInt32()];
                Matrix4x4[] bindPoses = new Matrix4x4[art.bones.Length];
                for (int i = 0; i < art.bones.Length; i++)
                {
                    art.bones[i] = new Bone { name = ReadString(reader), pivot = ReadVector(reader) };
                    bindPoses[i] = Matrix4x4.Translate(-art.bones[i].pivot);
                }

                art.sockets = new Socket[reader.ReadInt32()];
                for (int i = 0; i < art.sockets.Length; i++)
                {
                    art.sockets[i] = new Socket { name = ReadString(reader), bone = reader.ReadInt32(), position = ReadVector(reader), held = ReadVector(reader) };
                }

                Mesh mesh = NewMesh(id + " arms", vertices, normals, uvs, triangles);
                mesh.boneWeights = weights;
                mesh.bindposes = bindPoses;
                art.mesh = mesh;

                float[] grip = new float[12];
                for (int i = 0; i < grip.Length; i++)
                {
                    grip[i] = reader.ReadSingle();
                }
                int partCount = reader.ReadInt32();
                for (int i = 0; i < partCount; i++)
                {
                    string name = ReadString(reader);
                    int[] picked = new int[reader.ReadInt32()];
                    for (int k = 0; k < picked.Length; k++)
                    {
                        picked[k] = reader.ReadInt32();
                    }
                    art.parts[name] = PartMesh(id + " " + name, vertices, normals, uvs, triangles, picked, grip);
                }

                int clipCount = reader.ReadInt32();
                for (int i = 0; i < clipCount; i++)
                {
                    Clip clip = ReadClip(reader, art.bones.Length);
                    art.clips[clip.name] = clip;
                }
                art.idle = art.clips["idle"];
                art.run = art.clips["run"];
                art.material = BuildMaterial(id);
                return art;
            }
        }

        static Clip ReadClip(BinaryReader reader, int boneCount)
        {
            Clip clip = new Clip { name = ReadString(reader), seconds = reader.ReadSingle(), frames = reader.ReadInt32() };
            clip.poses = new Pose[clip.frames * boneCount];
            for (int i = 0; i < clip.poses.Length; i++)
            {
                clip.poses[i] = new Pose
                {
                    position = ReadVector(reader),
                    rotation = new Quaternion(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()),
                    scale = reader.ReadSingle(),
                };
            }
            return clip;
        }

        static BoneWeight ReadWeight(BinaryReader reader)
        {
            byte[] packed = reader.ReadBytes(8);
            return new BoneWeight
            {
                boneIndex0 = packed[0], boneIndex1 = packed[1], boneIndex2 = packed[2], boneIndex3 = packed[3],
                weight0 = packed[4] / 255f, weight1 = packed[5] / 255f, weight2 = packed[6] / 255f, weight3 = packed[7] / 255f,
            };
        }

        static Vector3 ReadVector(BinaryReader reader)
        {
            return new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
        }

        static string ReadString(BinaryReader reader)
        {
            int length = reader.ReadUInt16();
            return Encoding.UTF8.GetString(reader.ReadBytes(length));
        }

        // ============================================================================
        // Meshes and material
        // ============================================================================

        static Mesh NewMesh(string name, List<Vector3> vertices, List<Vector3> normals, List<Vector2> uvs, int[] triangles)
        {
            Mesh mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        static Mesh PartMesh(string name, List<Vector3> vertices, List<Vector3> normals, List<Vector2> uvs, int[] triangles, int[] picked, float[] grip)
        {
            Dictionary<int, int> map = new Dictionary<int, int>();
            List<Vector3> partVertices = new List<Vector3>();
            List<Vector3> partNormals = new List<Vector3>();
            List<Vector2> partUvs = new List<Vector2>();
            int[] partTriangles = new int[picked.Length * 3];
            for (int i = 0; i < partTriangles.Length; i++)
            {
                int source = triangles[picked[i / 3] * 3 + i % 3];
                if (!map.TryGetValue(source, out int index))
                {
                    index = partVertices.Count;
                    map[source] = index;
                    partVertices.Add(Turn(grip, vertices[source]) + new Vector3(grip[3], grip[7], grip[11]));
                    partNormals.Add(Turn(grip, normals[source]).normalized);
                    partUvs.Add(uvs[source]);
                }
                partTriangles[i] = index;
            }
            return NewMesh(name, partVertices, partNormals, partUvs, partTriangles);
        }

        static Vector3 Turn(float[] m, Vector3 v)
        {
            return new Vector3(
                m[0] * v.x + m[1] * v.y + m[2] * v.z,
                m[4] * v.x + m[5] * v.y + m[6] * v.z,
                m[8] * v.x + m[9] * v.y + m[10] * v.z);
        }

        static Material BuildMaterial(string id)
        {
            Texture2D colour = Resources.Load<Texture2D>(Folder + id + "_c");
            Texture2D normal = Resources.Load<Texture2D>(Folder + id + "_n");
            Texture2D glow = Resources.Load<Texture2D>(Folder + id + "_g");
            if (colour == null)
            {
                Debug.LogError("Duck and Cover: weapon art '" + id + "' has no colour texture.");
                return Paint.For(Color.white);
            }

            // A copy of the shared painted material, so the extra maps stay on this weapon.
            Material material = new Material(Paint.Textured(colour));
            material.name = "Weapon " + id;
            if (normal != null && material.HasProperty("_BumpMap"))
            {
                material.SetTexture("_BumpMap", normal);
                material.SetFloat("_BumpScale", 1f);
                material.EnableKeyword("_NORMALMAP");
            }
            if (glow != null && material.HasProperty("_EmissionMap"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetTexture("_EmissionMap", glow);
                material.SetColor("_EmissionColor", new Color(1.6f, 1.6f, 1.6f));
            }
            return material;
        }
    }
}
