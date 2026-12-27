using System.Collections.Generic;
using DuckAndCover.Core;
using UnityEngine;

namespace DuckAndCover.Game
{
    /// <summary>
    /// The stand-in hero body until real models arrive: legs, torso and head built from the same
    /// numbers as the hitboxes (so what you see is what you can hit), in the team's colour, with a
    /// dark visor and a gun to show which way it faces, and an <see cref="OverheadBar"/> (health and level).
    /// It has no colliders: hits are decided by the rules, not by physics.
    /// </summary>
    public class PlaceholderBody : MonoBehaviour
    {
        public static readonly Color TeamA = new Color(0.24f, 0.60f, 0.95f);
        public static readonly Color TeamB = new Color(0.95f, 0.55f, 0.20f);
        static readonly Color Dark = new Color(0.08f, 0.09f, 0.11f);
        const float BarWidth = 1.05f;

        Transform figure;
        OverheadBar bar;
        Material glassMaterial;
        readonly List<GameObject> glass = new List<GameObject>();
        float crouchScale = 1f;

        public static Color ColorFor(TeamId team) => team == TeamId.B ? TeamB : TeamA;

        public static PlaceholderBody Create(string name, TeamId team, Ruleset r, bool dummy)
        {
            var go = new GameObject(name);
            var body = go.AddComponent<PlaceholderBody>();
            body.Build(team, r, dummy);
            return body;
        }

        void Build(TeamId team, Ruleset r, bool dummy)
        {
            Color main = ColorFor(team);
            Color trim = dummy ? new Color(0.85f, 0.85f, 0.88f) : Color.Lerp(main, Color.white, 0.45f);
            crouchScale = r.crouchHeight / r.standHeight;

            var figureObject = new GameObject("Figure");
            figure = figureObject.transform;
            figure.SetParent(transform, false);

            Capsule("Legs", r.legsBottom, r.legsTop, r.legsRadius, trim);
            Capsule("Torso", r.torsoBottom, r.torsoTop, r.torsoRadius, main);
            Paint.Shape(PrimitiveType.Sphere, figure, "Head", new Vector3(0f, r.headHeight, 0f), Vector3.one * (r.headRadius * 2f), main, false);
            // A full-face visor and a gun, both pointing the way the body faces (+z).
            Paint.Block(figure, "Visor", new Vector3(0f, r.headHeight + 0.02f, r.headRadius * 0.75f), new Vector3(r.headRadius * 1.5f, r.headRadius * 0.7f, r.headRadius * 0.7f), Dark, false);
            Paint.Block(figure, "Gun", new Vector3(r.torsoRadius * 0.8f, r.torsoTop - 0.12f, r.torsoRadius + 0.25f), new Vector3(0.09f, 0.12f, 0.7f), Dark, false);

            bar = OverheadBar.Create(transform, new Vector3(0f, r.standHeight + 0.4f, 0f), BarWidth, PhysicsWorld.PlayerLayer);

            SetLayer(transform, PhysicsWorld.PlayerLayer);
        }

        void Capsule(string name, float bottom, float top, float radius, Color color)
        {
            // Unity's capsule is 2 high and 1 wide at scale one; the hitbox capsule runs between the two centres.
            float height = (top - bottom) + radius * 2f;
            Paint.Shape(PrimitiveType.Capsule, figure, name, new Vector3(0f, (top + bottom) * 0.5f, 0f), new Vector3(radius * 2f, height * 0.5f, radius * 2f), color, false);
        }

        static void SetLayer(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            foreach (Transform child in t) SetLayer(child, layer);
        }

        /// <summary>Put the body somewhere, facing <paramref name="yaw"/>, standing or crouched.</summary>
        public void Pose(Vector3 feet, float yaw, bool crouched)
        {
            transform.position = feet;
            figure.localRotation = Quaternion.Euler(0f, yaw, 0f);
            figure.localScale = new Vector3(1f, crouched ? crouchScale : 1f, 1f);
        }

        /// <summary>Hide the body and its bar while something else is drawn in its place (a cloak's shimmer, a swarm of bats).</summary>
        public void Hide(bool hidden)
        {
            if (figure.gameObject.activeSelf == !hidden) return;
            figure.gameObject.SetActive(!hidden);
            bar.gameObject.SetActive(!hidden);
        }

        /// <summary>
        /// A second copy of the body, made the first time it is needed, that shows only where something hides
        /// the real one: how a marked enemy is seen through walls.
        /// </summary>
        public void Reveal(bool on, float nearer)
        {
            if (glass.Count == 0)
            {
                if (!on) return;
                var shader = Resources.Load<Shader>(AbilityLooks.Folder + "AbilityReveal");
                if (shader == null) { Debug.LogError("Duck and Cover: the shader AbilityReveal is missing from Resources/" + AbilityLooks.Folder); return; }
                glassMaterial = new Material(shader) { name = "AbilityReveal" };
                foreach (var solid in figure.GetComponentsInChildren<MeshFilter>())
                {
                    var copy = new GameObject("Reveal");
                    copy.layer = solid.gameObject.layer;
                    copy.transform.SetParent(solid.transform, false);
                    copy.AddComponent<MeshFilter>().sharedMesh = solid.sharedMesh;
                    var rend = copy.AddComponent<MeshRenderer>();
                    rend.sharedMaterial = glassMaterial;
                    rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    rend.receiveShadows = false;
                    glass.Add(copy);
                }
            }
            if (glass.Count == 0) return;
            if (on) glassMaterial.SetFloat("_Nearer", nearer);
            if (glass[0].activeSelf == on) return;
            foreach (var copy in glass) copy.SetActive(on);
        }

        /// <summary>
        /// Health as a share of the maximum (0..1), green when <paramref name="friendly"/> (on this player's
        /// team) and red when not, the hero's level, and turn the bar to face a camera.
        /// </summary>
        public void ShowBar(float health, bool friendly, int level, Camera viewer) => bar.Show(health, friendly, level, viewer);
    }
}
