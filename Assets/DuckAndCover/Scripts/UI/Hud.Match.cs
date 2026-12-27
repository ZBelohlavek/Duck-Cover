using System.Collections.Generic;
using DuckAndCover.Core;
using DuckAndCover.Game;
using UnityEngine;

namespace DuckAndCover.UI
{
    /// <summary>The match side of the HUD: clock, scores, what each mode asks for right now, the feed and the countdowns.</summary>
    public sealed partial class Hud
    {
        const float FeedSeconds = 6f;
        readonly List<KeyValuePair<float, FeedModel>> feed = new List<KeyValuePair<float, FeedModel>>();

        // ---- The feed ----

        void AddToFeed(GameEvent e)
        {
            FeedModel line;
            switch (e)
            {
                case PlayerEliminatedEvent down when !down.disconnected:
                    string victim = Name(down.playerId).ToUpperInvariant();
                    line = down.killerId >= 0 && down.killerId != down.playerId
                        ? new FeedModel { attacker = Name(down.killerId).ToUpperInvariant(), attackerColor = ColorOf(down.killerId), victim = victim, victimColor = UITheme.ForTeam(down.team) }
                        : new FeedModel { victim = victim + " WENT DOWN", victimColor = UITheme.ForTeam(down.team) };
                    break;
                case FlagTakenEvent taken:
                    line = Line(Name(taken.playerId) + " took the flag", ColorOf(taken.playerId));
                    break;
                case FlagDroppedEvent dropped:
                    line = Line(Name(dropped.playerId) + " dropped the flag", ColorOf(dropped.playerId));
                    break;
                case FlagCapturedEvent captured:
                    line = Line(Name(captured.playerId) + " captured the flag", UITheme.ForTeam(captured.team));
                    break;
                case FlagResetEvent _:
                    line = Line("The flag reset", UITheme.Text);
                    break;
                case BastionShieldBrokenEvent broken:
                    line = Line(TeamName(broken.team) + "'s " + TierName(broken.tier) + ": shield down", UITheme.ForTeam(broken.team));
                    break;
                case BastionDestroyedEvent fallen:
                    line = Line(TeamName(fallen.byTeam) + " destroyed " + TeamName(fallen.team) + "'s " + TierName(fallen.tier), UITheme.ForTeam(fallen.byTeam));
                    break;
                case SideGateOpenedEvent gate:
                    line = Line(TeamName(gate.team) + "'s side gate is open", UITheme.ForTeam(gate.team));
                    break;
                case LatePushStartedEvent _:
                    line = Line("Late push: faster waves, weaker Bastions", UITheme.Warning);
                    break;
                case CampTakenEvent camp:
                    line = Line(TeamName(camp.team) + " took the " + CampName(camp.kind) + " camp", UITheme.ForTeam(camp.team));
                    break;
                case WaveSpawnedEvent wave when wave.juggernaut:
                    line = Line(TeamName(wave.team) + "'s Juggernaut joins the wave", UITheme.ForTeam(wave.team));
                    break;
                default:
                    return;
            }
            feed.Insert(0, new KeyValuePair<float, FeedModel>(Time.unscaledTime, line));
            if (feed.Count > HudView.FeedLines) feed.RemoveAt(feed.Count - 1);
        }

        static FeedModel Line(string text, Color color) => new FeedModel { victim = text.ToUpperInvariant(), victimColor = color };

        void ReadFeed()
        {
            feed.RemoveAll(line => Time.unscaledTime - line.Key > FeedSeconds);
            model.feed.Clear();
            foreach (var line in feed) model.feed.Add(line.Value);
        }

        /// <summary>The colour of the team a player or unit is on.</summary>
        Color ColorOf(int id)
        {
            var snapshot = client.Snapshot;
            if (snapshot == null) return UITheme.Text;
            var player = snapshot.match.Player(id);
            if (player != null) return UITheme.ForTeam(player.team);
            var unit = snapshot.Unit(id);
            return unit == null ? UITheme.Text : UITheme.ForTeam(unit.team);
        }

        static string TierName(BastionTier tier) => tier == BastionTier.Core ? "Core" : "Forward";

        static string CampName(CampKind kind)
        {
            switch (kind)
            {
                case CampKind.Juggernaut: return "Juggernaut";
                case CampKind.Damage: return "damage";
                case CampKind.Experience: return "experience";
                case CampKind.Speed: return "speed";
                default: return kind.ToString();
            }
        }

        static string TeamName(TeamId team) => team == TeamId.A ? "Team A" : team == TeamId.B ? "Team B" : "nobody";

        string Name(int playerId) =>
            client.Snapshot != null && client.Snapshot.IsDummy(playerId) ? "Practice dummy" : client.NameOf(playerId);

        // ---- The score header ----

        void SetGoal(string line, Color color)
        {
            model.goal = line.ToUpperInvariant();
            model.goalColor = color;
        }

        void ReadHeader(MatchSnapshot snapshot, PlayerState me)
        {
            var state = snapshot == null ? null : snapshot.match;
            model.header = state != null && state.phase >= MatchPhase.Deploy;
            model.zones.Clear();
            model.bastions.Clear();
            if (!model.header) return;

            var mode = SessionRunner.ModeById(state.modeId);
            bool overrun = snapshot.overrun != null, flag = snapshot.flag != null;
            model.scoreA = state.scoreA;
            model.scoreB = state.scoreB;
            model.scoreToWin = Mathf.Max(1, mode.scoreToWin);

            // The clock: time left to the cap, or the overtime call.
            if (state.phase == MatchPhase.Overtime)
            {
                model.clock = "OT";
                model.clockColor = overrun ? UITheme.Danger : UITheme.Warning;
            }
            else
            {
                float left = state.phase == MatchPhase.Deploy ? mode.timeCapSeconds : Mathf.Max(0f, mode.timeCapSeconds - state.elapsed);
                int secs = Mathf.CeilToInt(left);
                model.clock = (secs / 60).ToString("00") + ":" + (secs % 60).ToString("00");
                model.clockColor = overrun && snapshot.overrun.latePush ? UITheme.Warning : UITheme.Text;
            }

            if (flag) ReadFlag(snapshot, me);
            else if (overrun) ReadOverrun(snapshot, me);
            else
            {
                SetGoal(mode.displayName + " // " + model.scoreToWin, UITheme.Text);
                ReadZones(state);
            }
        }

        void ReadZones(MatchState state)
        {
            for (int i = 0; i < state.zones.Count; i++)
            {
                var z = state.zones[i];
                if (!z.active) continue;
                model.zones.Add(new ZoneModel
                {
                    letter = ((char)('A' + i)).ToString(), owner = UITheme.ForTeam(z.owner), owned = z.owner != TeamId.None, contested = z.contested,
                    progress = z.progress, progressColor = UITheme.ForTeam(z.progressTeam),
                });
            }
        }

        /// <summary>Flag Rush: one line on the flag.</summary>
        void ReadFlag(MatchSnapshot snapshot, PlayerState me)
        {
            var f = snapshot.flag;
            var state = snapshot.match;
            TeamId mine = me == null ? TeamId.None : me.team;
            string line;
            Color color = UITheme.Text;
            if (state.phase == MatchPhase.MatchEnd) line = state.winner == TeamId.None ? "Draw" : TeamName(state.winner) + " wins";
            else if (state.phase == MatchPhase.Deploy) line = "Carry the flag into the enemy base";
            else
            {
                switch (f.status)
                {
                    case FlagStatus.Waiting:
                        line = "Flag appears in " + Mathf.Max(0, Mathf.CeilToInt(f.appearAt - state.elapsed)) + " (ringed on the map)";
                        color = UITheme.TextDim;
                        break;
                    case FlagStatus.AtSpot:
                        line = "The flag is up: grab it";
                        color = UITheme.Warning;
                        break;
                    case FlagStatus.Dropped:
                        line = "Flag dropped: resets in " + Mathf.Max(0, Mathf.CeilToInt(f.resetAt - state.elapsed));
                        color = UITheme.Warning;
                        break;
                    default:
                        if (me != null && f.carrierId == me.id) { line = "YOU HAVE THE FLAG: no sprinting, take it to their base"; color = UITheme.ForTeam(mine); }
                        else if (f.carrierTeam == mine) { line = "Your team has the flag: escort " + Name(f.carrierId); color = UITheme.ForTeam(mine); }
                        else { line = "Enemy has the flag: stop " + Name(f.carrierId); color = UITheme.Danger; }
                        break;
                }
                if (state.phase == MatchPhase.Overtime) line = "Overtime, next capture wins.   " + line;
            }
            SetGoal(line, color);
        }

        static readonly (TeamId team, BastionTier tier)[] BastionOrder =
        {
            (TeamId.A, BastionTier.Core), (TeamId.A, BastionTier.Forward), (TeamId.B, BastionTier.Forward), (TeamId.B, BastionTier.Core),
        };

        /// <summary>Overrun: each Bastion's health and shield, and one line on what to do.</summary>
        void ReadOverrun(MatchSnapshot snapshot, PlayerState me)
        {
            var o = snapshot.overrun;
            var state = snapshot.match;
            foreach (var (team, tier) in BastionOrder)
            {
                var b = o.Bastion(team, tier);
                if (b == null) continue;
                model.bastions.Add(new BastionModel
                {
                    name = TierName(tier).ToUpperInvariant(), team = UITheme.ForTeam(team), alive = b.alive,
                    health = b.alive && b.maxHealth > 0f ? b.health / b.maxHealth : 0f,
                    shield = b.alive && b.maxShield > 0f ? b.shield / b.maxShield : 0f,
                    note = !b.alive ? "DOWN" : b.sealedOff ? "SEALED" : b.openToHeroes ? "OPEN" : "",
                    noteColor = !b.alive || b.sealedOff ? UITheme.TextDim : UITheme.Warning,
                });
            }

            TeamId mine = me == null ? TeamId.None : me.team;
            string line;
            Color color = UITheme.Text;
            if (state.phase == MatchPhase.MatchEnd) line = state.winner == TeamId.None ? "Draw" : TeamName(state.winner) + " wins";
            else if (state.phase == MatchPhase.Deploy) line = "Destroy the enemy Forward, then their Core";
            else
            {
                var target = o.Bastion(mine.Other(), BastionTier.Forward);
                if (target != null && !target.alive) target = o.Bastion(mine.Other(), BastionTier.Core);
                var ours = o.Bastion(mine, BastionTier.Forward);
                if (ours != null && !ours.alive) ours = o.Bastion(mine, BastionTier.Core);
                if (mine != TeamId.None && target != null && target.openToHeroes)
                {
                    line = "Your minions are at the enemy " + TierName(target.tier) + ": hit it now";
                    color = UITheme.ForTeam(mine);
                }
                else if (mine != TeamId.None && ours != null && ours.alive && ours.openToHeroes)
                {
                    line = "Enemy minions at your " + TierName(ours.tier) + ": clear them";
                    color = UITheme.Danger;
                }
                else if (target != null) line = "Bring your minions to the enemy " + TierName(target.tier);
                else line = "Destroy the enemy Core";
                if (state.phase == MatchPhase.Overtime) line = "Sudden death // " + line;
                else if (o.latePush) line = "Late push // " + line;
            }
            SetGoal(line, color);
        }

        // ---- Countdowns ----

        string CenterMessage(MatchSnapshot snapshot, PlayerState me)
        {
            if (snapshot == null || me == null) return "";
            var state = snapshot.match;
            if (state.phase == MatchPhase.Deploy) return "FIGHT IN  " + Mathf.CeilToInt(state.phaseTimeLeft);
            if (state.IsPlaying && !me.alive && me.connected)
            {
                // The wait rounds up to the next wave, which the state copy carries.
                float at = me.respawnAt;
                float wave = state.nextWaveAt;
                float every = SessionRunner.Instance.ClientRules.respawnWaveSeconds;
                if (every > 0f) while (wave < at - 1e-4f) wave += every;
                else wave = at;
                return "BACK IN  " + Mathf.Max(1, Mathf.CeilToInt(wave - state.elapsed));
            }
            return "";
        }
    }
}
