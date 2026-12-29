using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DuckAndCover.Game
{
    /// <summary>
    /// The arms and weapon the player sees in first person. Plays the fire, reload and guard clips and adds
    /// sway, step bob, the sprint hold and the raise when a weapon comes to hand. It only draws: LocalPlayer
    /// says what happens, and the view never moves the camera, so shots land on the crosshair.
    /// </summary>
    public class WeaponView : MonoBehaviour
    {
        // The holds were made for a 55 degree view. The arms are widened to look the same at the game's wider
        // one, and drawn at half depth so a long barrel does not poke through walls.
        const float DesignFieldOfView = 55f;
        const float DepthScale = 0.5f;
        const float BlendSeconds = 0.04f;
        const float RaiseSeconds = 0.3f;
        // Matches Ruleset.sprintRaiseSeconds, so the weapon is up when it may fire.
        const float SprintSeconds = 0.2f;
        const float SweepSeconds = 0.10f;
        const int SweepSteps = 4;
        // The empty arm is off the screen by then, and a new bomb may start to grow.
        const float ThrownSeconds = 0.16f;
        // The axe clips are made for one swing every 0.96 s: "fire" from rest to the left, "fire2" back to the right, "fire3" from there to the left again.
        // Each ends with the axe hanging loaded out of view, where the blade turns over for the next.
        const float SwingInterval = 0.96f;
        // Past this the axe is loaded for the next swing. With the trigger let go it is dragged back the way it came instead ("recover").
        const float TurnBackSeconds = 0.5f;
        // A swing that was meant to follow but did not: the axe swings down low and home ("carry"). Early in that, the next swing can still be the one back.
        const float CarryAfterSeconds = SwingInterval + 0.05f;
        const float CarryLeftSeconds = 0.35f;
        // How long after a swing to the right the axe still hangs there, before it lifts to rest.
        const float HangRightSeconds = 1.1f;
        const float SettleBlendSeconds = 0.12f;
        // The leap clip slams down at this time, when the body lands.
        const float SlamSeconds = 0.8f;
        /// <summary>When the axe head passes the crosshair, in a swing of that length: the greataxe's contactSeconds.</summary>
        public const float ContactSeconds = 0.36f;
        // A hit catches the axe for a moment before its weight pulls it through.
        const float CatchSeconds = 0.07f;
        const float CatchSpeed = 0.12f;
        const float LateCatchSeconds = 0.08f;
        // Whatever stands in the way of the sight's view is hidden once the weapon is this far up.
        const float ClearViewAt = 0.75f;
        // A part this small is meant to be gone, so it changes size in one step instead of shrinking away.
        const float HiddenScale = 0.02f;

        struct SweepPoint
        {
            public Vector3 root;
            public Vector3 tip;
            public float time;
        }

        public WeaponLook Look { get; private set; }

        /// <summary>The player is holding fire, so another swing follows this one.</summary>
        public bool SwingOn { get; set; }

        private Transform arms;
        private SkinnedMeshRenderer skin;
        private Transform[] bones = new Transform[0];
        private HeroWeaponArt art;
        private string artId = "";

        private HeroWeaponArt.Clip clip;
        private float clipTime;
        private float clipSpeed = 1f;
        private float idleTime;
        private float runTime;
        private HeroWeaponArt.Pose[] current = new HeroWeaponArt.Pose[0];
        private HeroWeaponArt.Pose[] blendFrom = new HeroWeaponArt.Pose[0];
        private float blendLeft;
        private float blendTotal = BlendSeconds;
        private bool alternate;
        // Bare hands take turns, so a shot leaves from the hand that made it.
        private string muzzle = "Muzzle";
        // The clip whose last frame is held: the raised shield, or a throw being aimed.
        private string holding = "";
        private float catchLeft;
        private bool reloadWaiting;
        private float reloadEndsAt;

        private float raise;
        private float sprint;
        private float stride;
        private float sight;
        private float aimHold = 1f;
        // The same as sight, but only on a weapon the eye goes right up to.
        private float atEye;
        private float bobWeight;
        private Vector2 sway;
        private float lastYaw;
        private float lastPitch;
        private readonly List<SweepPoint> sweep = new List<SweepPoint>();

        public static WeaponView Create(Transform camera)
        {
            GameObject go = new GameObject("WeaponView");
            go.transform.SetParent(camera, false);
            WeaponView view = go.AddComponent<WeaponView>();
            view.Build();
            return view;
        }

        void Build()
        {
            arms = new GameObject("Arms").transform;
            arms.SetParent(transform, false);
            skin = arms.gameObject.AddComponent<SkinnedMeshRenderer>();
            skin.shadowCastingMode = ShadowCastingMode.Off;
            arms.gameObject.layer = PhysicsWorld.PlayerLayer;
        }

        /// <summary>Put a weapon in the player's hands. Does nothing when it is already there.</summary>
        public void Show(WeaponLook look)
        {
            Look = look;
            if (look.art == artId)
            {
                return;
            }

            artId = look.art;
            art = HeroWeaponArt.Get(look.art);
            foreach (Transform bone in bones)
            {
                Destroy(bone.gameObject);
            }
            bones = new Transform[0];
            clip = null;
            idleTime = 0f;
            blendLeft = 0f;
            holding = "";
            reloadWaiting = false;
            sweep.Clear();
            raise = 0f;
            skin.enabled = art != null;
            if (art == null)
            {
                return;
            }

            bones = new Transform[art.bones.Length];
            current = new HeroWeaponArt.Pose[bones.Length];
            blendFrom = new HeroWeaponArt.Pose[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                bones[i] = new GameObject(art.bones[i].name).transform;
                bones[i].SetParent(arms, false);
                current[i] = PoseAt(i, 0f);
                Place(i);
            }
            skin.sharedMesh = art.mesh;
            skin.sharedMaterial = art.material;
            skin.bones = bones;
            skin.localBounds = new Bounds(new Vector3(0f, 0f, 0.5f), new Vector3(6f, 6f, 6f));
        }

        // ============================================================================
        // What the player does
        // ============================================================================

        /// <summary>One shot, swing or throw. The clip speeds up when the weapon fires faster than it lasts.</summary>
        public void Fire(float interval)
        {
            if (art == null)
            {
                return;
            }
            if (Look.sweepAlpha > 0f)
            {
                Swing(interval);
                return;
            }
            string name = alternate && art.clips.ContainsKey("fire2") ? "fire2" : "fire";
            muzzle = name == "fire2" ? "Muzzle2" : "Muzzle";
            alternate = !alternate;
            HeroWeaponArt.Clip shot = art.clips[name];
            holding = "";
            reloadWaiting = false;
            Play(shot, Mathf.Max(1f, shot.seconds / Mathf.Max(0.02f, interval)));
        }

        /// <summary>The swing back starts where the first one ended, so it only follows one that is still going.</summary>
        void Swing(float interval)
        {
            bool onLeft = clip != null && (SwingsLeft(clip) || clip.name == "carry" && clipTime < CarryLeftSeconds);
            bool onRight = clip != null && clip.name == "fire2" && clipTime < HangRightSeconds;
            bool settling = clip != null && !clip.name.StartsWith("fire");
            string name = onLeft ? "fire2" : onRight ? "fire3" : "fire";
            catchLeft = 0f;
            Play(art.clips[art.clips.ContainsKey(name) ? name : "fire"], SwingInterval / Mathf.Max(0.02f, interval));
            if (settling)
            {
                StartBlend(SettleBlendSeconds);
            }
        }

        /// <summary>A leap that lands after this many seconds: the axe goes up behind the head and comes down with the body.</summary>
        public void Leap(float seconds)
        {
            if (art == null || !art.clips.TryGetValue("leap", out HeroWeaponArt.Clip leap))
            {
                return;
            }
            catchLeft = 0f;
            Play(leap, SlamSeconds / Mathf.Max(0.1f, seconds));
            StartBlend(SettleBlendSeconds);
        }

        static bool SwingsLeft(HeroWeaponArt.Clip swing)
        {
            return swing.name == "fire" || swing.name == "fire3";
        }

        /// <summary>Where a swing to the left goes once it is past: on into the next, or home.</summary>
        void SettleSwing(float before)
        {
            if (clip == null || !SwingsLeft(clip) || Look.sweepAlpha <= 0f)
            {
                return;
            }
            string next = "";
            if (before < TurnBackSeconds && clipTime >= TurnBackSeconds && !SwingOn)
            {
                next = "recover";
            }
            else if (clipTime >= CarryAfterSeconds)
            {
                next = "carry";
            }
            if (next != "" && art.clips.TryGetValue(next, out HeroWeaponArt.Clip settle))
            {
                Play(settle, 1f);
            }
        }

        /// <summary>The swing just hit someone: the axe catches, if the word came before its head is well past.</summary>
        public void Strike()
        {
            bool swinging = clip != null && Look.sweepAlpha > 0f && clip.name.StartsWith("fire");
            if (swinging && clipTime < ContactSeconds + LateCatchSeconds)
            {
                catchLeft = CatchSeconds;
            }
        }

        public void Reload(float seconds)
        {
            if (art == null || !art.clips.TryGetValue("reload", out HeroWeaponArt.Clip reload))
            {
                return;
            }
            alternate = false;
            // A throw goes on until the hand is out of sight; the new bomb grows in the time that is left.
            if (Look.model == "gun" && clip != null && clip.name == "fire" && clipTime < ThrownSeconds)
            {
                reloadWaiting = true;
                reloadEndsAt = Time.time + seconds;
                return;
            }
            Play(reload, reload.seconds / Mathf.Max(0.1f, seconds));
        }

        public void StopReload()
        {
            reloadWaiting = false;
            if (clip != null && clip.name == "reload")
            {
                StartBlend(BlendSeconds);
                clip = null;
            }
        }

        /// <summary>Hold the shield up while Rampart is raised.</summary>
        public void Guard(bool up)
        {
            Hold("guard", up);
        }

        /// <summary>Point the free hand along a throw while fire is held.</summary>
        public void Aim(bool up)
        {
            Hold("aim", up);
        }

        void Hold(string name, bool up)
        {
            if (up == (holding == name) || art == null || !art.clips.TryGetValue(name, out HeroWeaponArt.Clip held))
            {
                return;
            }
            holding = up ? name : "";
            StartBlend(up ? BlendSeconds : held.seconds);
            clip = up ? held : null;
            clipTime = 0f;
            clipSpeed = 1f;
        }

        void Play(HeroWeaponArt.Clip next, float speed)
        {
            StartBlend(BlendSeconds);
            clip = next;
            clipTime = 0f;
            clipSpeed = speed;
        }

        void StartBlend(float seconds)
        {
            for (int i = 0; i < current.Length; i++)
            {
                blendFrom[i] = current[i];
            }
            blendLeft = seconds;
            blendTotal = seconds;
        }

        // ============================================================================
        // Every frame
        // CombatView calls Tick after the camera has moved.
        // ============================================================================

        /// <param name="sighted">How far the sight is up, 0 to 1.</param>
        public void Tick(Camera cam, float yaw, float pitch, float speed, bool sprinting, float sighted)
        {
            if (art == null)
            {
                return;
            }
            float dt = Time.deltaTime;
            sight = HasSight ? sighted : 0f;
            atEye = HasSight && Look.aim.eyepiece ? sighted : 0f;
            // Follows the camera's zoom too, so the weapon keeps its size on screen while the world comes closer.
            float wide = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Tan(DesignFieldOfView * 0.5f * Mathf.Deg2Rad);
            // Up at the eye the weapon is drawn at full depth, or the camera's near plane would cut its back off. So are the arms that go past it in a leap.
            bool leaping = clip != null && clip.name == "leap";
            float depth = leaping ? 1f : Mathf.Lerp(DepthScale, 1f, atEye);
            transform.localScale = new Vector3(depth * wide, depth * wide, depth);

            MoveArms(dt, yaw, pitch, speed, sprinting && clip == null);
            float before = clipTime;
            Animate(dt);
            Sweep(before, dt);
        }

        void MoveArms(float dt, float yaw, float pitch, float speed, bool sprinting)
        {
            float turn = Mathf.DeltaAngle(lastYaw, yaw);
            float tilt = Mathf.DeltaAngle(lastPitch, pitch);
            lastYaw = yaw;
            lastPitch = pitch;
            float settle = 1f - Mathf.Exp(-12f * dt);
            Vector2 target = new Vector2(Mathf.Clamp(-turn * 0.6f, -4f, 4f), Mathf.Clamp(-tilt * 0.6f, -4f, 4f));
            sway = new Vector2(Mathf.Lerp(sway.x, target.x, settle), Mathf.Lerp(sway.y, target.y, settle));

            raise = Mathf.MoveTowards(raise, 1f, dt / RaiseSeconds);
            sprint = Mathf.MoveTowards(sprint, sprinting ? 1f : 0f, dt / SprintSeconds);
            bobWeight = Mathf.MoveTowards(bobWeight, Mathf.Clamp01(speed / 5f), dt / 0.15f);
            stride += speed * dt * 1.9f;

            float down = 1f - Mathf.SmoothStep(0f, 1f, raise);
            float run = Mathf.SmoothStep(0f, 1f, sprint);
            // The sprint clip carries its own swing, so the walking bob fades out.
            float bob = bobWeight * 0.006f * (1f - run) * (1f - atEye);
            Vector3 offset = new Vector3(Mathf.Sin(stride) * bob, -Mathf.Abs(Mathf.Cos(stride)) * bob, 0f);
            offset += new Vector3(0f, -0.35f * down, 0f);
            arms.localPosition = offset;
            // No sway through the sight: its middle is where shots go.
            arms.localRotation = Quaternion.Euler(sway.y * (1f - atEye) + 25f * down, sway.x * (1f - atEye), 0f);
        }

        void Animate(float dt)
        {
            if (reloadWaiting && (clip == null || clipTime >= ThrownSeconds))
            {
                reloadWaiting = false;
                HeroWeaponArt.Clip grow = art.clips["reload"];
                Play(grow, grow.seconds / Mathf.Max(0.1f, reloadEndsAt - Time.time));
            }
            if (clip != null)
            {
                float step = dt * clipSpeed;
                if (catchLeft > 0f)
                {
                    catchLeft -= dt;
                    step *= CatchSpeed;
                }
                clipTime += step;
                SettleSwing(clipTime - step);
                if (clipTime >= clip.seconds && holding == "")
                {
                    // Every clip ends in the hold the idle starts from.
                    clip = null;
                    idleTime = 0f;
                }
            }
            idleTime = Mathf.Repeat(idleTime + dt, art.idle.seconds);
            runTime = Mathf.Repeat(runTime + dt, art.run.seconds);
            float run = Mathf.SmoothStep(0f, 1f, sprint);
            blendLeft = Mathf.Max(0f, blendLeft - dt);
            float old = Mathf.SmoothStep(0f, 1f, blendLeft / blendTotal);
            float pull = art.clips.ContainsKey("sight") ? sight * HoldAim(dt) : 0f;
            for (int i = 0; i < bones.Length; i++)
            {
                HeroWeaponArt.Pose pose = PoseAt(i, clipTime);
                if (run > 0f)
                {
                    pose = HeroWeaponArt.Blend(pose, art.run.At(runTime, i, bones.Length), run);
                }
                if (pull > 0f)
                {
                    pose = Sighted(pose, i, pull);
                }
                // A part that is hidden (a thrown bomb) must not melt from one size to the other.
                float size = pose.scale;
                current[i] = old > 0f ? HeroWeaponArt.Blend(pose, blendFrom[i], old) : pose;
                current[i].scale = size;
                Place(i);
            }
        }

        /// <summary>The right mouse button does something with this weapon.</summary>
        public bool HasSight => art != null && Look.aim.zoom >= 1f;

        /// <summary>A swing or a leap leaves the aim pose at once, and the pose comes back when it is over.</summary>
        float HoldAim(float dt)
        {
            bool swinging = clip != null && Look.sweepAlpha > 0f;
            aimHold = swinging ? 0f : Mathf.MoveTowards(aimHold, 1f, dt / Mathf.Max(0.01f, Look.aim.enter));
            return Mathf.SmoothStep(0f, 1f, aimHold);
        }

        HeroWeaponArt.Pose Sighted(HeroWeaponArt.Pose hip, int bone, float pull)
        {
            bool shooting = clip != null && clip.name == "fire" && art.clips.ContainsKey("sight_fire");
            HeroWeaponArt.Pose up = shooting ? art.clips["sight_fire"].At(clipTime, bone, bones.Length) : art.clips["sight"].At(idleTime, bone, bones.Length);
            HeroWeaponArt.Pose pose = HeroWeaponArt.Blend(hip, up, pull);
            if (up.scale < HiddenScale || hip.scale < HiddenScale)
            {
                pose.scale = pull > ClearViewAt ? up.scale : hip.scale;
            }
            return pose;
        }

        HeroWeaponArt.Pose PoseAt(int bone, float time)
        {
            return clip == null ? art.idle.At(idleTime, bone, bones.Length) : clip.At(time, bone, bones.Length);
        }

        void Place(int i)
        {
            bones[i].localPosition = current[i].position;
            bones[i].localRotation = current[i].rotation;
            bones[i].localScale = new Vector3(current[i].scale, current[i].scale, current[i].scale);
        }

        // ============================================================================
        // Points on the weapon
        // ============================================================================

        public Vector3 Muzzle
        {
            get
            {
                if (art == null)
                {
                    return transform.position;
                }
                HeroWeaponArt.Socket socket = art.Find(muzzle);
                return arms.TransformPoint(OnBone(current[socket.bone], socket));
            }
        }

        /// <summary>How much larger the drawn weapon is than its design size, for effects that sit on it.</summary>
        public float EffectScale => transform.localScale.x;

        Vector3 OnBone(HeroWeaponArt.Pose pose, HeroWeaponArt.Socket socket)
        {
            return pose.position + pose.rotation * ((socket.position - art.bones[socket.bone].pivot) * pose.scale);
        }

        // ============================================================================
        // Blade sweep
        // Remembers where the blade was over the last tenth of a second, in camera space.
        // ============================================================================

        void Sweep(float before, float dt)
        {
            sweep.RemoveAll(point => Time.time - point.time > SweepSeconds);
            if (Look.sweepAlpha <= 0f || clip == null || dt <= 0f)
            {
                return;
            }
            HeroWeaponArt.Socket root = art.Find("Base");
            HeroWeaponArt.Socket tip = art.Find("Tip");
            for (int i = 1; i <= SweepSteps; i++)
            {
                float share = i / (float)SweepSteps;
                float time = Mathf.Lerp(before, clipTime, share);
                sweep.Add(new SweepPoint
                {
                    root = InCamera(OnBone(PoseAt(root.bone, time), root)),
                    tip = InCamera(OnBone(PoseAt(tip.bone, time), tip)),
                    time = Time.time - dt * (1f - share),
                });
            }
        }

        Vector3 InCamera(Vector3 onArms)
        {
            return transform.parent.InverseTransformPoint(arms.TransformPoint(onArms));
        }

        public void DrawSweep(WeaponFx fx)
        {
            Transform cam = transform.parent;
            for (int i = 1; i < sweep.Count; i++)
            {
                SweepPoint a = sweep[i - 1];
                SweepPoint b = sweep[i];
                // Only a fast blade leaves a streak: none while the weapon drifts back to rest.
                float speed = (b.tip - a.tip).magnitude / Mathf.Max(0.0001f, b.time - a.time);
                float strength = Mathf.Clamp01((speed - 3f) / 5f) * Look.sweepAlpha;
                if (strength <= 0f || b.time - a.time > 0.05f)
                {
                    continue;
                }
                fx.Ribbon(cam.TransformPoint(a.root), cam.TransformPoint(a.tip), cam.TransformPoint(b.root), cam.TransformPoint(b.tip), Look.sweepTint,
                    strength * Fade(a.time), strength * Fade(b.time));
            }
        }

        static float Fade(float time)
        {
            return Mathf.Clamp01(1f - (Time.time - time) / SweepSeconds);
        }
    }
}
