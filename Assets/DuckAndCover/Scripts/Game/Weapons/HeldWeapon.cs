using UnityEngine;

namespace DuckAndCover.Game
{
    /// <summary>
    /// The weapon in another player's hands, on the stand-in body: the same model as in first person, with a
    /// kick, swing or throw when it fires and a dip while it reloads.
    /// </summary>
    public class HeldWeapon : MonoBehaviour
    {
        const float SwingSeconds = 0.9f;
        // The head hangs back, then crosses the front at WeaponView.ContactSeconds.
        const float SweepSeconds = 0.3f;
        // A thrown bomb sprouts again after this long, and takes this long to grow.
        const float SproutAfterSeconds = 0.3f;
        const float GrowSeconds = 0.35f;
        const float KickSeconds = 0.14f;

        public WeaponLook Look { get; private set; }

        private HeroWeaponArt art;
        private Transform model;
        private Transform gun;
        private float sinceFire = 10f;
        private float reload;
        private float sprint;
        private bool alternate;

        public static HeldWeapon Create(Transform parent)
        {
            GameObject go = new GameObject("HeldWeapon");
            go.transform.SetParent(parent, false);
            go.layer = PhysicsWorld.PlayerLayer;
            return go.AddComponent<HeldWeapon>();
        }

        public void Show(WeaponLook look)
        {
            if (Look == look)
            {
                return;
            }
            bool sameModel = Look != null && Look.art == look.art;
            Look = look;
            if (sameModel)
            {
                return;
            }

            if (model != null)
            {
                Destroy(model.gameObject);
            }
            model = new GameObject("Model").transform;
            model.SetParent(transform, false);
            model.gameObject.layer = gameObject.layer;
            gun = new GameObject("Moving").transform;
            gun.SetParent(model, false);
            transform.localPosition = look.Hold;
            transform.localRotation = look.Tilt;
            art = HeroWeaponArt.Get(look.art);
            if (art == null)
            {
                return;
            }
            foreach (var part in art.parts)
            {
                GameObject go = new GameObject(part.Key);
                go.layer = gameObject.layer;
                // The tank's shield stays still while the cannon on the other arm kicks.
                go.transform.SetParent(part.Key == "shield" ? model : gun, false);
                go.AddComponent<MeshFilter>().sharedMesh = part.Value;
                go.AddComponent<MeshRenderer>().sharedMaterial = art.material;
            }
        }

        public void Fire()
        {
            sinceFire = 0f;
            alternate = !alternate;
        }

        public Vector3 Muzzle
        {
            get
            {
                return art == null ? transform.position : transform.TransformPoint(art.Find(alternate ? "Muzzle" : "Muzzle2").held);
            }
        }

        public void Tick(bool reloading, bool sprinting)
        {
            if (gun == null)
            {
                return;
            }
            float dt = Time.deltaTime;
            sinceFire += dt;
            if (reloading)
            {
                alternate = false;
            }
            reload = Mathf.MoveTowards(reload, reloading ? 1f : 0f, dt / 0.2f);

            sprint = Mathf.MoveTowards(sprint, sprinting ? 1f : 0f, dt / 0.2f);
            float run = Mathf.SmoothStep(0f, 1f, sprint);

            Vector3 offset = Vector3.zero;
            // Tipped over to reload, or turned across the chest to sprint.
            Vector3 turn = new Vector3(28f, 0f, -20f) * Mathf.SmoothStep(0f, 1f, reload) + new Vector3(-10f, -60f, 0f) * run;
            float roll = 0f;
            float size = 1f;
            if (Look.model == "gun")
            {
                // A thrown bomb: gone from the hand, then a new one grows.
                size = Mathf.Clamp((sinceFire - SproutAfterSeconds) / GrowSeconds, 0.01f, 1f);
                // Put away to sprint.
                size = Mathf.Min(size, Mathf.Max(0.01f, 1f - run));
            }
            else if (Look.sweepAlpha > 0f)
            {
                // Laid level, then swept right to left and back again on the next swing.
                float level = Mathf.Sqrt(Mathf.Sin(Mathf.Clamp01(sinceFire / SwingSeconds) * Mathf.PI));
                float across = Mathf.Cos(Mathf.Clamp01((sinceFire - WeaponView.ContactSeconds) / SweepSeconds + 0.5f) * Mathf.PI);
                float side = alternate ? 1f : -1f;
                turn += new Vector3(62f * level, side * 80f * across * level, 0f);
                offset = new Vector3(0f, 0f, 0.15f * level);
                // Rolled about the haft, so the edge leads both ways.
                roll = -90f * side * level;
            }
            else
            {
                float kick = Mathf.Clamp01(1f - sinceFire / KickSeconds);
                turn += new Vector3(-6f * kick * kick, 0f, 0f);
                offset = new Vector3(0f, 0f, -0.06f * kick * kick);
            }
            gun.localPosition = offset;
            gun.localRotation = Quaternion.Euler(turn.x, turn.y, turn.z) * Quaternion.Euler(0f, roll, 0f);
            gun.localScale = new Vector3(size, size, size);
        }
    }
}
