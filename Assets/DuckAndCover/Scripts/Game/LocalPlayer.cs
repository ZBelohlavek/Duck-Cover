using DuckAndCover.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DuckAndCover.Game
{
    /// <summary>
    /// The player at this machine: first-person camera, walking, sprinting, crouching, jumping and
    /// vaulting, and the weapon in hand. Movement runs here (the feel comes from Core's
    /// <see cref="MoveMath"/>, collisions from a CharacterController) and is reported to the server
    /// about 20 times a second; the server checks it and may put the player back. Shots are only
    /// requests: this draws the tracer at once, and the server decides what was hit.
    ///
    /// Keys: WASD move, mouse look, Shift sprint, Ctrl or C crouch, Space jump (vaults a low wall
    /// when facing one), left mouse fire (hold to aim a thrown weapon, let go to throw), R reload, 1/2 or the wheel or Q switch weapon,
    /// E, F and X the hero's three abilities, hold Z or V to take the left or right upgrade
    /// on offer (a stand-in until the level-up prompt, WP12), Esc frees the mouse.
    ///
    /// Abilities are requests too: the server decides, and a dash or knockback comes back as a
    /// PushedEvent that this applies to the player's own movement.
    /// </summary>
    public class LocalPlayer : MonoBehaviour
    {
        public static LocalPlayer Instance { get; private set; }

        public float mouseSensitivity = 0.12f;
        /// <summary>Set by the screenshot run, which has no mouse: stops the cursor being locked.</summary>
        public bool scripted;
        /// <summary>The screenshot run moves the camera itself (to look at the scene from outside).</summary>
        public bool freeCamera;
        /// <summary>The screenshot run holds the weapon as in a sprint.</summary>
        public bool poseSprint;
        /// <summary>The screenshot run holds a throw.</summary>
        public bool poseAim;
        /// <summary>The screenshot run looks through the weapon's sight.</summary>
        public bool poseSight;

        // ---- What the HUD reads ----
        public bool Active { get; private set; }
        /// <summary>Flag Rush: this player has the flag, so they can't sprint (the server holds them to walk speed).</summary>
        public bool CarryingFlag => client != null && client.Snapshot != null && client.Snapshot.flag != null && client.Snapshot.flag.IsCarrier(client.PlayerId);
        public bool Crouched { get; private set; }
        public bool Sprinting { get; private set; }
        public bool Vaulting => vaultTime >= 0f;
        public int Ammo { get; private set; }
        public int Magazine { get; private set; }
        /// <summary>The weapon in hand is a melee weapon: no ammo to show, nothing to reload.</summary>
        public bool Melee { get; private set; }
        /// <summary>The weapon in hand spends no ammo (a melee weapon, or an endless one): no ammo to show, nothing to reload.</summary>
        public bool NoAmmo { get; private set; }
        public string WeaponName { get; private set; } = "";
        public bool Reloading { get; private set; }
        /// <summary>The magazine in hand holds healing rounds (Mender's Mending Rounds).</summary>
        public bool HealRounds { get; private set; }
        /// <summary>Time.time of the last hit the server confirmed on an enemy, and whether it took them down.</summary>
        public float LastHitAt { get; private set; } = -10f;
        public bool LastHitWasHead { get; private set; }
        public bool LastHitEliminated { get; private set; }
        /// <summary>Fire is held on a weapon that is thrown by hand: the free hand points and the arc shows.</summary>
        public bool Aiming { get; private set; }
        const float PathWithoutFocus = 0.72f;
        /// <summary>How clearly the path of a throw shows: 0 = not at all. Holding fire shows it, and the right mouse button alone does too, or brightens it.</summary>
        public float ThrowPath { get; private set; }
        /// <summary>The weapon being aimed (while <see cref="ThrowPath"/> is above 0).</summary>
        public WeaponDef Aimed { get; private set; }
        /// <summary>Where the player looks and throws from.</summary>
        public Vec3 Eye => (transform.position + Vector3.up * eyeHeight).ToVec3();
        public float Yaw => yaw;
        public float Pitch => pitch;
        /// <summary>The upgrade key being held (0 left, 1 right, -1 none) and how far along the hold is, 0..1.</summary>
        public int ChoiceHeld { get; private set; } = -1;
        public float ChoiceProgress { get; private set; }

        /// <summary>Seconds a choice key must be held, so a stray tap mid-fight doesn't pick.</summary>
        public const float ChoiceHoldSeconds = 0.35f;

        CharacterController controller;
        WeaponView weaponView;
        bool wasReloading;
        CombatView view;
        SessionClient client;
        Ruleset rules;
        WeaponLibrary weapons;

        float yaw, pitch;
        Vector3 velocity;
        int placement = -1;
        bool placed;
        float sendTimer;
        float eyeHeight;

        float vaultTime = -1f;
        Vector3 vaultFrom, vaultTo;

        /// <summary>The launch pad whose arc the body is flying, or null (WP18).</summary>
        LaunchPad flightPad;
        float flightTime;

        Vector3 pushVelocity;
        float pushLeft;
        float choiceHeldFor;
        int choiceSentLevel = -1;
        float abilityBlockUntil;

        float nextFireAt;
        int shotsSent;
        int shotBaseline = -1;
        float switchBlockUntil;
        /// <summary>After a shot the legs stay at a walk this long, so clicking with Shift held doesn't bob the weapon up and down.</summary>
        const float AfterShotSeconds = 0.35f;
        /// <summary>When the weapon is up again after a sprint, and whether a click is waiting for it.</summary>
        float weaponUpAt;
        bool shotWaiting;
        /// <summary>Fire went down on this weapon and has not been let go, so letting go throws.</summary>
        bool throwHeld;
        float noSprintUntil;
        /// <summary>How far the sight is up, at an even pace (0..1). <see cref="AimView.Fraction"/> is the eased one that is drawn.</summary>
        float sight;
        /// <summary>The camera's field of view from the hip, kept while it is zoomed. 0 = not zoomed.</summary>
        float hipFieldOfView;
        int wantedSlot = -1;

        public static LocalPlayer Create(CombatView view)
        {
            var go = new GameObject("LocalPlayer");
            go.layer = PhysicsWorld.PlayerLayer;
            var player = go.AddComponent<LocalPlayer>();
            player.view = view;
            return player;
        }

        void Awake()
        {
            Instance = this;
            controller = gameObject.AddComponent<CharacterController>();
            controller.enabled = false;
        }

        void OnDestroy()
        {
            Bind(null);
            ReleaseCursor();
            if (weaponView != null) Destroy(weaponView.gameObject);
            if (Instance == this) Instance = null;
        }

        /// <summary>Follow a session (or none). Called by <see cref="CombatView"/> when the session changes.</summary>
        public void Bind(SessionClient next)
        {
            if (client == next) return;
            if (client != null) client.Events.Unsubscribe(OnEvent);
            client = next;
            placed = false;
            placement = -1;
            shotBaseline = -1;
            shotsSent = 0;
            SetActive(false);
            if (client != null) client.Events.Subscribe(OnEvent);
        }

        void OnEvent(GameEvent e)
        {
            if (client == null) return;
            switch (e)
            {
                case PlayerPlacedEvent put when put.playerId == client.PlayerId:
                    Teleport(put.position.ToVector3(), put.yaw, put.correction);
                    placement = put.placement;
                    placed = true;
                    break;
                case DamagedEvent hurt when hurt.attackerId == client.PlayerId && hurt.targetId != client.PlayerId:
                    LastHitAt = Time.time;
                    LastHitEliminated = hurt.eliminated;
                    break;
                case ShotFiredEvent shot when shot.playerId == client.PlayerId:
                    LastHitWasHead = System.Array.IndexOf(shot.hitParts, BodyParts.Head) >= 0;
                    break;
                case CommandRejectedEvent refused when refused.command == nameof(FireCommand):
                    shotsSent = Mathf.Max(0, shotsSent - 1);
                    break;
                case PushedEvent pushed when pushed.targetId == client.PlayerId:
                    StartPush(pushed);
                    break;
            }
        }

        void Teleport(Vector3 feet, float newYaw, bool correction)
        {
            bool was = controller.enabled;
            controller.enabled = false;
            transform.position = feet;
            controller.enabled = was;
            velocity = Vector3.zero;
            vaultTime = -1f;
            pushLeft = 0f;
            flightPad = null;
            if (!correction) { yaw = newYaw; pitch = 0f; }
        }

        /// <summary>
        /// A dash (along the aim), a knockback or a leap: moved over its seconds along the ground. A push with
        /// a lift also throws the body up that many metres (a leap's arc, or a knock-up with no distance),
        /// and gravity brings it down.
        /// </summary>
        void StartPush(PushedEvent pushed)
        {
            Vector3 dir = pushed.direction.ToVector3();
            if (pushed.mode != PushDirections.Aim && pushed.mode != PushDirections.Leap && dir.sqrMagnitude < 1e-6f) dir = transform.position - pushed.origin.ToVector3();
            dir.y = 0f;
            bool moves = dir.sqrMagnitude >= 1e-6f && pushed.distance > 0f;
            if (!moves && pushed.lift <= 0f) return;
            float seconds = Mathf.Max(0.05f, pushed.seconds);
            pushVelocity = moves ? dir.normalized * (pushed.distance / seconds) : Vector3.zero;
            pushLeft = seconds;
            pushLifting = pushed.lift > 0f;
            if (pushed.mode == PushDirections.Leap && weaponView != null) weaponView.Leap(seconds);
            if (pushLifting) velocity.y = Mathf.Sqrt(2f * rules.gravity * pushed.lift);
            vaultTime = -1f;
        }

        bool pushLifting;

        void SetActive(bool on)
        {
            if (Active == on) return;
            Active = on;
            controller.enabled = on;
            if (weaponView != null) weaponView.gameObject.SetActive(on && !freeCamera);
            if (!on)
            {
                ReleaseCursor();
                Crouched = false;
                Sprinting = false;
                shotWaiting = false;
                throwHeld = false;
                Aiming = false;
                ThrowPath = 0f;
                vaultTime = -1f;
                LowerSight();
            }
        }

        void ReleaseCursor()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void Update()
        {
            var runner = SessionRunner.Instance;
            rules = runner != null ? runner.ClientRules : null;
            weapons = runner != null ? runner.Weapons : null;
            var me = client == null ? null : client.Me;
            var snapshot = client == null ? null : client.Snapshot;
            bool alive = me != null && me.alive && placed && rules != null && snapshot != null;
            SetActive(alive);
            if (!alive) return;

            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            bool focused = scripted || UpdateCursor(keyboard, mouse);

            var unit = snapshot.abilities == null ? null : snapshot.abilities.Unit(me.id);
            bool held = unit != null && (unit.HasStatus(AbilityLibrary.StunStatus) || unit.HasStatus(AbilityLibrary.RootStatus));
            float speedScale = held ? 0f : unit == null ? 1f : Mathf.Max(rules.minMoveSpeed, unit.stats.Get(StatIds.MoveSpeed));

            Sight(mouse, focused, held);
            Look(mouse, focused);
            Move(keyboard, focused, speedScale);
            PlaceCamera();
            Report();
            bool stunned = unit != null && unit.HasStatus(AbilityLibrary.StunStatus);
            fireRate = unit == null ? 1f : Mathf.Max(0.1f, unit.stats.Get(StatIds.FireRate));
            bool shieldUp = WeaponHeldBack(unit);
            if (weaponView != null) weaponView.Guard(shieldUp);
            Aiming = false;
            ThrowPath = 0f;
            Weapons(keyboard, mouse, focused, snapshot.Weapons(me.id), stunned || shieldUp);
            if (!Aiming && !shotWaiting) throwHeld = throwHeld && TriggerHeld() && !stunned;
            if (weaponView != null) weaponView.Aim(Aiming);
            Abilities(keyboard, focused, unit);
            Choices(keyboard, focused, snapshot, me);
        }

        float fireRate = 1f;

        // ---- Abilities ----

        void Abilities(Keyboard keyboard, bool focused, HeroUnit unit)
        {
            if (scripted || keyboard == null || unit == null) return;
            // Held abilities (a shield): up while the key is down, down when it is let go.
            for (int i = 0; i < unit.slots.Count; i++)
            {
                var key = AbilityKey(keyboard, i, unit);
                var def = key == null ? null : HeroData.Abilities.Ability(unit.slots[i].abilityId);
                if (def == null || !def.held) continue;
                if (focused && key.wasPressedThisFrame) UseAbility(i, def.id);
                else if (key.wasReleasedThisFrame || !focused && heldDown[i]) LowerAbility(i, def.id);
                heldDown[i] = focused && key.isPressed;
            }
            if (!focused || Time.time < abilityBlockUntil) return;
            int slot = -1;
            bool basePassive = !string.IsNullOrEmpty(unit.passiveId);
            if (keyboard.eKey.wasPressedThisFrame) slot = AbilityKeys.SlotFor(AbilityKeys.E, unit.slots.Count, basePassive);
            else if (keyboard.fKey.wasPressedThisFrame) slot = AbilityKeys.SlotFor(AbilityKeys.F, unit.slots.Count, basePassive);
            else if (keyboard.xKey.wasPressedThisFrame) slot = AbilityKeys.SlotFor(AbilityKeys.X, unit.slots.Count, basePassive);
            if (slot < 0 || slot >= unit.slots.Count) return;
            var chosen = HeroData.Abilities.Ability(unit.slots[slot].abilityId);
            if (chosen != null && chosen.held) return; // handled above
            UseAbility(slot, unit.slots[slot].abilityId);
        }

        readonly bool[] heldDown = new bool[8];

        /// <summary>E is the first ability, F the second, X the last; a hero with a base passive has no F.</summary>
        static UnityEngine.InputSystem.Controls.KeyControl AbilityKey(Keyboard keyboard, int slot, HeroUnit unit)
        {
            switch (AbilityKeys.ForSlot(slot, unit.slots.Count, !string.IsNullOrEmpty(unit.passiveId)))
            {
                case AbilityKeys.E: return keyboard.eKey;
                case AbilityKeys.F: return keyboard.fKey;
                case AbilityKeys.X: return keyboard.xKey;
                default: return null;
            }
        }

        /// <summary>Whether one of the hero's held abilities that stops the weapon (Rampart) is up.</summary>
        static bool WeaponHeldBack(HeroUnit unit)
        {
            if (unit == null) return false;
            foreach (var s in unit.slots)
            {
                if (!s.raised) continue;
                var def = HeroData.Abilities.Ability(s.abilityId);
                if (def != null && def.blocksWeapon) return true;
            }
            return false;
        }

        /// <summary>Let go of a held ability (the server ignores it if it isn't up).</summary>
        public void LowerAbility(int slot, string abilityId)
        {
            if (client == null) return;
            client.Send(new UseAbilityCommand
            {
                slot = slot, abilityId = abilityId ?? "", lower = true, tick = view != null ? view.RenderTick : 0,
                aimOrigin = (transform.position + Vector3.up * eyeHeight).ToVec3(), aimDirection = MoveMath.AimDirection(yaw, pitch),
            });
        }

        /// <summary>Ask the server to use the ability in a slot, aimed where the camera looks.</summary>
        public void UseAbility(int slot, string abilityId)
        {
            if (client == null) return;
            abilityBlockUntil = Time.time + 0.15f; // one request per press, even if the state copy is late
            client.Send(new UseAbilityCommand
            {
                slot = slot, abilityId = abilityId ?? "", tick = view != null ? view.RenderTick : 0,
                aimOrigin = (transform.position + Vector3.up * eyeHeight).ToVec3(), aimDirection = MoveMath.AimDirection(yaw, pitch),
            });
        }

        // ---- Upgrade choices (a stand-in until WP12's prompt) ----

        void Choices(Keyboard keyboard, bool focused, MatchSnapshot snapshot, PlayerState me)
        {
            int level = PendingLevel(snapshot, me.id, rules == null ? null : rules.progression);
            int key = -1;
            if (focused && !scripted && keyboard != null && level > 0)
            {
                if (keyboard.zKey.isPressed) key = 0;
                else if (keyboard.vKey.isPressed) key = 1;
            }
            if (key != ChoiceHeld) choiceHeldFor = 0f;
            ChoiceHeld = key;
            if (key < 0) { ChoiceProgress = 0f; return; }
            choiceHeldFor += Time.deltaTime;
            ChoiceProgress = Mathf.Clamp01(choiceHeldFor / ChoiceHoldSeconds);
            if (ChoiceProgress < 1f || choiceSentLevel == level) return;
            choiceSentLevel = level;
            client.Send(new ChooseUpgradeCommand { level = level, option = key });
        }

        /// <summary>The lowest level with a choice whose upgrade the player hasn't chosen yet, or 0.</summary>
        public static int PendingLevel(MatchSnapshot snapshot, int playerId, ProgressionRuleset leveling)
        {
            var mine = snapshot == null || snapshot.progression == null ? null : snapshot.progression.Player(playerId);
            if (mine == null) return 0;
            // Levels without a choice (the automatic boosts) are skipped, by the match's own level layout.
            for (int level = 2; level <= mine.level; level++)
                if (leveling != null && leveling.ChoiceAt(level) != UpgradeKind.None && !mine.HasPicked(level)) return level;
            return 0;
        }

        /// <summary>Click to take the mouse, Esc to give it back. Returns whether the game has it.</summary>
        bool UpdateCursor(Keyboard keyboard, Mouse mouse)
        {
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) ReleaseCursor();
            else if (Cursor.lockState != CursorLockMode.Locked && mouse != null && mouse.leftButton.wasPressedThisFrame && !OverPanel(mouse))
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                return false; // the click that takes the mouse doesn't also fire
            }
            return Cursor.lockState == CursorLockMode.Locked;
        }

        /// <summary>The developer panel takes clicks on the left edge of the screen while it shows.</summary>
        static bool OverPanel(Mouse mouse) => SessionDebugPanel.Showing && mouse.position.ReadValue().x < SessionDebugPanel.Width + 24f;

        void Look(Mouse mouse, bool focused)
        {
            if (!focused || mouse == null || scripted) return;
            Vector2 delta = mouse.delta.ReadValue();
            // Slower by as much as the view is closer, so a hand's move crosses the same stretch of screen.
            float turn = mouseSensitivity / Magnification;
            yaw = Mathf.Repeat(yaw + delta.x * turn, 360f);
            pitch = Mathf.Clamp(pitch - delta.y * turn, -89f, 89f);
        }

        void Move(Keyboard keyboard, bool focused, float speedScale)
        {
            float dt = Time.deltaTime;
            var input = new MoveInput { yaw = yaw };
            if (focused && keyboard != null && !scripted)
            {
                input.forward = (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f);
                input.right = (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f);
                input.sprint = keyboard.leftShiftKey.isPressed && !CarryingFlag && !TriggerHeld() && !shotWaiting && !SightWanted(Mouse.current) && Time.time >= noSprintUntil;
                input.crouch = keyboard.leftCtrlKey.isPressed || keyboard.cKey.isPressed;
                input.jump = keyboard.spaceKey.wasPressedThisFrame;
            }

            // Stand up only where there is headroom.
            if (!input.crouch && Crouched && !HasHeadroom()) input.crouch = true;
            Crouched = input.crouch;
            float height = Crouched ? rules.crouchHeight : rules.standHeight;
            controller.radius = rules.bodyRadius;
            controller.height = height;
            controller.center = new Vector3(0f, height * 0.5f, 0f);
            controller.stepOffset = Mathf.Min(0.35f, rules.vaultMinHeight);
            eyeHeight = Mathf.MoveTowards(eyeHeight <= 0f ? rules.eyeHeight : eyeHeight, Hitboxes.EyeHeight(rules, Crouched), 6f * dt);

            if (flightPad != null)
            {
                FlyLaunch(dt);
                return;
            }

            if (pushLeft > 0f)
            {
                float step = Mathf.Min(dt, pushLeft);
                pushLeft -= step;
                velocity.y = (pushLifting ? velocity.y : Mathf.Min(velocity.y, 0f)) - rules.gravity * step;
                var pushFlags = controller.Move(pushVelocity * step + Vector3.up * (velocity.y * step));
                if ((pushFlags & CollisionFlags.Above) != 0 && velocity.y > 0f) velocity.y = 0f;
                Sprinting = false;
                return;
            }

            if (vaultTime >= 0f)
            {
                vaultTime += dt / rules.vaultSeconds;
                Vector3 at = MoveMath.VaultPosition(vaultFrom.ToVec3(), vaultTo.ToVec3(), vaultTime).ToVector3();
                controller.enabled = false;
                transform.position = at;
                controller.enabled = true;
                velocity = Vector3.zero;
                if (vaultTime >= 1f) { vaultTime = -1f; Crouched = true; } // lands low, and stands next frame if there is room
                Sprinting = false;
                return;
            }

            if (input.jump && speedScale > 0f && !Crouched && TryStartVault())
            {
                Sprinting = false;
                return;
            }

            bool grounded = controller.isGrounded;
            velocity = MoveMath.Step(rules, velocity.ToVec3(), input, grounded, speedScale, dt).ToVector3();
            bool wasSprinting = Sprinting;
            Sprinting = grounded && MoveMath.IsSprinting(rules, input) && speedScale > 0f;
            if (Sprinting) weaponUpAt = Time.time + rules.sprintRaiseSeconds;
            else if (wasSprinting) sendTimer = 0f; // tell the server at once, so the first shot isn't refused
            var flags = controller.Move(velocity * dt);
            if ((flags & CollisionFlags.Above) != 0 && velocity.y > 0f) velocity.y = 0f;
            TryLaunch();
        }

        /// <summary>
        /// Standing on one of the map's launch pads starts its flight. This frame's position (on the pad)
        /// goes to the server at once, so the server launches the player too and checks the arc.
        /// </summary>
        void TryLaunch()
        {
            var map = MapScene.Current;
            if (map == null || map.launchPads.Count == 0 || !controller.isGrounded) return;
            var feet = transform.position.ToVec3();
            foreach (var pad in map.launchPads)
                if (pad.Contains(feet))
                {
                    flightPad = pad;
                    flightTime = 0f;
                    sendTimer = 0f;
                    return;
                }
        }

        /// <summary>Follow the pad's arc (the same one the server checks), then land running.</summary>
        void FlyLaunch(float dt)
        {
            flightTime += dt;
            Vector3 at = flightPad.PointAt(flightTime).ToVector3();
            controller.enabled = false;
            transform.position = at;
            controller.enabled = true;
            velocity = flightPad.VelocityAt(flightTime).ToVector3();
            Sprinting = false;
            if (flightTime >= flightPad.seconds)
            {
                velocity = Vector3.zero;
                flightPad = null;
            }
        }

        bool HasHeadroom()
        {
            float r = rules.bodyRadius * 0.95f;
            Vector3 feet = transform.position;
            return !Physics.CheckCapsule(feet + Vector3.up * (r + 0.05f), feet + Vector3.up * (rules.standHeight - r), r, PhysicsWorld.GeometryMask, QueryTriggerInteraction.Ignore);
        }

        /// <summary>
        /// A vault starts when there is something solid just ahead, its top is between the vault
        /// heights above the feet, and there is room to stand on it.
        /// </summary>
        bool TryStartVault()
        {
            Vector3 feet = transform.position;
            Vector3 forward = MoveMath.Forward(yaw).ToVector3();
            float reach = rules.bodyRadius + rules.vaultReach;
            // Something in the way at shin height?
            if (!Physics.Raycast(feet + Vector3.up * (rules.vaultMinHeight * 0.9f), forward, out RaycastHit wall, reach, PhysicsWorld.GeometryMask, QueryTriggerInteraction.Ignore)) return false;
            // Find its top, a little way in from the face: the player lands on it (a thin wall is then walked off).
            Vector3 over = feet + forward * (wall.distance + Mathf.Max(0.05f, rules.bodyRadius * 0.6f));
            float probe = rules.vaultMaxHeight + 0.2f;
            if (!Physics.Raycast(new Vector3(over.x, feet.y + probe, over.z), Vector3.down, out RaycastHit top, probe, PhysicsWorld.GeometryMask, QueryTriggerInteraction.Ignore)) return false;
            float ledge = top.point.y - feet.y;
            if (!MoveMath.CanVault(rules, ledge)) return false;
            // Room to crouch on top? Checked from just above the ledge, so the ledge itself doesn't count.
            float r = rules.bodyRadius * 0.95f;
            Vector3 land = new Vector3(over.x, top.point.y + 0.02f, over.z);
            if (Physics.CheckCapsule(land + Vector3.up * (r + 0.1f), land + Vector3.up * (rules.crouchHeight - r), r, PhysicsWorld.GeometryMask, QueryTriggerInteraction.Ignore)) return false;
            vaultFrom = feet;
            vaultTo = land;
            vaultTime = 0f;
            return true;
        }

        void PlaceCamera()
        {
            var cam = Camera.main;
            if (cam == null) return;
            if (weaponView == null) weaponView = WeaponView.Create(cam.transform);
            if (weaponView.gameObject.activeSelf == freeCamera) weaponView.gameObject.SetActive(!freeCamera);
            if (freeCamera)
            {
                LowerSight();
                return;
            }
            Zoom(cam);
            cam.transform.SetPositionAndRotation(transform.position + Vector3.up * eyeHeight, Quaternion.Euler(pitch, yaw, 0f));
        }

        // ---- Looking through the sight ----

        /// <summary>The right mouse button is down on a weapon with a sight. Like firing, that ends a sprint.</summary>
        bool SightWanted(Mouse mouse)
        {
            return weaponView != null && weaponView.HasSight && (poseSight || !scripted && mouse != null && mouse.rightButton.isPressed);
        }

        /// <summary>
        /// Raise or lower the sight. It only changes what the player sees and how fast the mouse turns: shots,
        /// spread and walking stay as they are. Reloading and sprinting lower it, and it comes back by itself after.
        /// </summary>
        void Sight(Mouse mouse, bool focused, bool stunned)
        {
            if (weaponView == null || !weaponView.HasSight)
            {
                LowerSight();
                return;
            }
            bool up = (focused || poseSight) && SightWanted(mouse) && !Sprinting && !Reloading && !stunned;
            WeaponAim aim = weaponView.Look.aim;
            sight = Mathf.MoveTowards(sight, up ? 1f : 0f, Time.deltaTime / Mathf.Max(0.01f, up ? aim.enter : aim.exit));
            AimView.Fraction = Mathf.SmoothStep(0f, 1f, sight);
        }

        void LowerSight()
        {
            sight = 0f;
            AimView.Fraction = 0f;
            var cam = Camera.main;
            if (cam != null) Zoom(cam);
        }

        /// <summary>How much closer the world looks right now: 1 from the hip.</summary>
        float Magnification => AimView.Fraction <= 0f || weaponView == null || weaponView.Look == null ? 1f : Mathf.Lerp(1f, weaponView.Look.aim.zoom, AimView.Fraction);

        void Zoom(Camera cam)
        {
            float closer = Magnification;
            if (closer <= 1f)
            {
                if (hipFieldOfView > 0f) cam.fieldOfView = hipFieldOfView;
                hipFieldOfView = 0f;
                return;
            }
            if (hipFieldOfView <= 0f) hipFieldOfView = cam.fieldOfView;
            cam.fieldOfView = 2f * Mathf.Atan(Mathf.Tan(hipFieldOfView * 0.5f * Mathf.Deg2Rad) / closer) * Mathf.Rad2Deg;
        }

        /// <summary>Where shots leave from on screen: the end of the weapon in the player's hands.</summary>
        public Vector3 Muzzle
        {
            get
            {
                if (weaponView != null && weaponView.gameObject.activeSelf) return weaponView.Muzzle;
                return transform.position + Vector3.up * eyeHeight;
            }
        }

        /// <summary>Move the arms and draw the blade's streak. CombatView calls it once the camera is in place.</summary>
        public void DrawWeapon(Camera cam, WeaponFx fx)
        {
            if (!Active || freeCamera || weaponView == null || weaponView.Look == null) return;
            float speed = controller.isGrounded ? new Vector3(velocity.x, 0f, velocity.z).magnitude : 0f;
            weaponView.SwingOn = scripted || TriggerHeld();
            weaponView.Tick(cam, yaw, pitch, speed, Sprinting || poseSprint, AimView.Fraction);
            weaponView.DrawSweep(fx);
        }

        /// <summary>The player's swing just hit someone.</summary>
        public void SwingStrikes()
        {
            if (weaponView != null && weaponView.gameObject.activeSelf) weaponView.Strike();
        }

        /// <summary>The flash at the end of the player's own weapon. It rides on the camera, so turning doesn't leave it behind.</summary>
        public void DrawFlash(WeaponFx fx, WeaponLook look)
        {
            var cam = Camera.main;
            if (cam == null || !Active || freeCamera || weaponView == null) return;
            fx.EmitOnCamera(look.flash, cam.transform.InverseTransformPoint(Muzzle), weaponView.EffectScale * Mathf.Lerp(1f, look.aim.flash, AimView.Fraction));
        }

        void HoldWeapon(WeaponDef def, WeaponState state)
        {
            if (weaponView == null) return;
            weaponView.Show(WeaponLooks.Current.ForWeapon(def.id));
            if (state.Reloading && !wasReloading) weaponView.Reload(state.reloadLeft);
            else if (!state.Reloading && wasReloading) weaponView.StopReload();
            wasReloading = state.Reloading;
        }

        void Report()
        {
            sendTimer -= Time.unscaledDeltaTime;
            if (sendTimer > 0f) return;
            var runner = SessionRunner.Instance;
            sendTimer = runner != null ? runner.Settings.TickSeconds : 0.05f;
            client.Send(new MoveCommand
            {
                position = transform.position.ToVec3(), velocity = velocity.ToVec3(), yaw = yaw, pitch = pitch,
                crouched = Crouched, grounded = controller.isGrounded, sprinting = Sprinting, vaulting = Vaulting, placement = placement,
            });
        }

        // ---- Weapons ----

        void Weapons(Keyboard keyboard, Mouse mouse, bool focused, WeaponState state, bool stunned)
        {
            if (state == null || weapons == null) return;
            var def = weapons.Weapon(state.CurrentId);
            if (def == null) return;

            // Shots the server hasn't counted yet come off the ammo it last reported.
            if (shotBaseline < 0) { shotBaseline = state.shotsFired; shotsSent = 0; }
            int unacknowledged = Mathf.Max(0, shotsSent - (state.shotsFired - shotBaseline));
            if (unacknowledged == 0) { shotBaseline = state.shotsFired; shotsSent = 0; }
            if (wantedSlot == state.current) wantedSlot = -1;

            HoldWeapon(def, state);
            WeaponName = def.displayName;
            Magazine = state.CurrentMagazine > 0 ? state.CurrentMagazine : def.magazine;
            Reloading = state.Reloading;
            Ammo = Reloading ? 0 : Mathf.Max(0, state.CurrentAmmo - unacknowledged);
            HealRounds = !Reloading && state.healRounds > 0;
            Melee = def.kind == WeaponKind.Melee;
            NoAmmo = def.NoAmmo();
            if (NoAmmo) { Ammo = Magazine; shotsSent = 0; } // a swing or an endless weapon spends nothing
            if (poseAim || poseSight) HoldThrow(def, state, poseAim);
            if (!focused || scripted || stunned) return;

            int slot = SlotAsked(keyboard, mouse, state);
            if (slot >= 0 && slot != state.current && wantedSlot < 0)
            {
                wantedSlot = slot;
                switchBlockUntil = Time.time + rules.weaponSwitchSeconds;
                client.Send(new SwitchWeaponCommand { slot = slot });
                return;
            }
            if (keyboard != null && keyboard.rKey.wasPressedThisFrame && !Reloading && Ammo < Magazine && !NoAmmo)
            {
                client.Send(new ReloadCommand());
                return;
            }

            if (def.Thrown)
            {
                Throw(mouse, def, state);
                return;
            }

            bool trigger = mouse != null && (def.automatic ? mouse.leftButton.isPressed : mouse.leftButton.wasPressedThisFrame);
            // A click made while the weapon is still coming up from a sprint fires as soon as it is up.
            bool raising = Time.time < weaponUpAt;
            if (trigger && raising) shotWaiting = true;
            if ((trigger || shotWaiting) && !raising)
            {
                shotWaiting = false;
                TryFire(def, state);
            }
        }

        /// <summary>
        /// A weapon thrown by hand: holding fire aims it, letting go throws it, and a quick tap throws straight away.
        /// Holding through the regrow aims again as soon as the next one is in hand.
        /// </summary>
        void Throw(Mouse mouse, WeaponDef def, WeaponState state)
        {
            if (mouse == null) return;
            if (mouse.leftButton.wasPressedThisFrame) throwHeld = true;
            bool raising = Time.time < weaponUpAt;
            if (throwHeld && !mouse.leftButton.isPressed)
            {
                throwHeld = false;
                shotWaiting = true;
            }
            if (shotWaiting && !raising)
            {
                shotWaiting = false;
                TryFire(def, state);
                return;
            }
            HoldThrow(def, state, throwHeld);
        }

        void HoldThrow(WeaponDef def, WeaponState state, bool held)
        {
            bool ready = def.Thrown && CanFire(state);
            Aiming = held && ready;
            Aimed = def;
            ThrowPath = !ready ? 0f : Mathf.Max(AimView.Fraction, Aiming ? PathWithoutFocus : 0f);
        }

        /// <summary>Holding fire ends a sprint, and keeps it ended.</summary>
        bool TriggerHeld()
        {
            var mouse = Mouse.current;
            return mouse != null && mouse.leftButton.isPressed;
        }

        static int SlotAsked(Keyboard keyboard, Mouse mouse, WeaponState state)
        {
            int count = state.weapons.Length;
            if (count < 2) return -1;
            if (keyboard != null)
            {
                if (keyboard.digit1Key.wasPressedThisFrame) return 0;
                if (keyboard.digit2Key.wasPressedThisFrame) return 1;
                if (keyboard.digit3Key.wasPressedThisFrame && count > 2) return 2;
                if (keyboard.qKey.wasPressedThisFrame) return (state.current + 1) % count;
            }
            if (mouse != null)
            {
                float wheel = mouse.scroll.ReadValue().y;
                if (wheel > 0.01f) return (state.current + count - 1) % count;
                if (wheel < -0.01f) return (state.current + 1) % count;
            }
            return -1;
        }

        bool CanFire(WeaponState state)
        {
            if (Reloading || Ammo <= 0 || wantedSlot >= 0 || state.switchLeft > 0f) return false;
            return Time.time >= nextFireAt && Time.time >= switchBlockUntil && !Sprinting && Time.time >= weaponUpAt;
        }

        bool TryFire(WeaponDef def, WeaponState state)
        {
            if (!CanFire(state)) return false;
            var cam = Camera.main;
            if (cam == null) return false;
            nextFireAt = Time.time + def.fireInterval / fireRate;
            noSprintUntil = Time.time + AfterShotSeconds;
            if (!def.NoAmmo()) shotsSent++;

            Vec3 origin = Eye;
            Vec3 direction = MoveMath.AimDirection(yaw, pitch);
            // The tick this player is looking at: other players are drawn a little in the past.
            client.Send(new FireCommand { weaponId = def.id, origin = origin, direction = direction, tick = view != null ? view.RenderTick : 0 });
            if (weaponView != null) weaponView.Fire(def.fireInterval / fireRate);
            if (view != null && def.kind == WeaponKind.Hitscan) view.DrawOwnShot(def, origin, direction, HealRounds);
            return true;
        }

        // ---- For the screenshot run, which has no keyboard or mouse ----

        /// <summary>Only the arms' part of a leap.</summary>
        public void PoseLeap(float seconds)
        {
            if (weaponView != null) weaponView.Leap(seconds);
        }

        public void LookAt(float newYaw, float newPitch)
        {
            yaw = newYaw;
            pitch = newPitch;
        }

        /// <summary>Pull the trigger once. Returns false if the weapon can't fire right now.</summary>
        public bool FireOnce()
        {
            if (!Active || client == null || client.Snapshot == null || weapons == null) return false;
            var state = client.Snapshot.Weapons(client.PlayerId);
            var def = state == null ? null : weapons.Weapon(state.CurrentId);
            if (def == null) return false;
            PlaceCamera();
            return TryFire(def, state);
        }
    }
}
