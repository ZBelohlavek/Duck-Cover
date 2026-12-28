// The parts of the game that AbilityView talks to, reduced to what it asks of them. Only for Tools/abilitypreview.
using System.Collections.Generic;
using DuckAndCover.Core;
using UnityEngine;

namespace DuckAndCover.Game
{
    public class SessionRunner
    {
        public static SessionRunner Instance = new SessionRunner();
        public SessionClient Client;
        public Ruleset ClientRules;
    }

    public class LocalPlayer
    {
        public float Yaw;
        /// <summary>The slot of the throw being held, or -1, and where it is aimed.</summary>
        public int ThrowSlot = -1;
        public Vec3 Eye, Aim;
        public bool HeldThrow(out int slot, out Vec3 origin, out Vec3 direction)
        {
            slot = ThrowSlot;
            origin = Eye;
            direction = Aim;
            return slot >= 0;
        }
    }

    /// <summary>Where every body is drawn this frame.</summary>
    public class CombatView
    {
        public static CombatView Instance = new CombatView();
        public LocalPlayer Local = new LocalPlayer();
        public readonly Dictionary<int, Vector3> Feet = new Dictionary<int, Vector3>();
        /// <summary>Whose body shows through walls; the page draws it with a copy of AbilityReveal.shader.</summary>
        public readonly Dictionary<int, float> Revealed = new Dictionary<int, float>();
        public void Reveal(int playerId, bool on, float nearer) { if (on) Revealed[playerId] = nearer; else Revealed.Remove(playerId); }
        /// <summary>Whose body has a coloured rim (AbilitySheen.shader), and whether that is all there is of it.</summary>
        public readonly Dictionary<int, (Color color, bool alone)> Sheens = new Dictionary<int, (Color, bool)>();
        public void Sheen(int playerId, bool on, Color color, bool alone) { if (on) Sheens[playerId] = (color, alone); else Sheens.Remove(playerId); }
        public bool DrawnFeet(int playerId, out Vector3 feet) => Feet.TryGetValue(playerId, out feet);
    }

    public static class PlaceholderBody
    {
        public static Color ColorFor(TeamId team) => team == TeamId.B ? new Color(0.95f, 0.55f, 0.20f) : new Color(0.24f, 0.60f, 0.95f);
    }

    public static class PhysicsWorld
    {
        public const int PlayerLayer = 2, GeometryMask = ~4;
        public static bool Cast(Vec3 origin, Vec3 dir, float max, out HitInfo hit) => Physics.World.Raycast(origin, dir, max, 0, out hit);
    }

    public static class Paint
    {
        static readonly Dictionary<string, Mesh> shapes = new Dictionary<string, Mesh>();
        public static Material For(Color color) => new Material((Shader)null) { color = color };
        public static Material Textured(Texture2D texture, bool glow = false) => new Material((Shader)null) { texture = texture, glow = glow };

        public static GameObject Block(Transform parent, string name, Vector3 at, Vector3 size, Color color, bool solid = true) =>
            Shape(PrimitiveType.Cube, parent, name, at, size, color, solid);

        /// <summary>The page draws these by name with its own box, ball and tube.</summary>
        public static GameObject Shape(PrimitiveType type, Transform parent, string name, Vector3 at, Vector3 size, Color color, bool solid)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localScale = size;
            string key = "#" + type;
            if (!shapes.TryGetValue(key, out var mesh)) shapes[key] = mesh = new Mesh { name = key };
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = For(color);
            return go;
        }
    }
}
