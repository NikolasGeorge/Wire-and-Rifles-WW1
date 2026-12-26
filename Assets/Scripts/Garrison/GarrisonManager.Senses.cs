using System.Collections;
using System.Collections.Generic;
using FishNet.Object;
using UnityEngine;

// What the soldiers at the windows see, hear and remember (GarrisonSenses has the numbers), whom they take, how they
// turn and when they load. The server's part first, then what the clients are told of it. All of it is asked for every
// 0.35 s, never every frame, and nothing here casts more rays than before: only the few nearest are looked for.
public partial class GarrisonManager
{
    // A player, and what a man at a window has to know of him.
    private sealed class Candidate
    {
        public PlayerNetworkHealth health;
        public PlayerNetworkSetup setup;
        public int client;
        public Vector3 at;
        public float speed;
        public float shotAt = -99f;
        public int around;    // of his own side close by
        public bool here;
    }

    // The men of one bunker know of each other.
    private sealed class Bunker
    {
        public Team team;
        public Vector3 middle;
        public readonly List<int> posts = new List<int>();
        public float nextGlanceBackAt;
    }

    private const float SameBunkerMetres = 7f;
    private const float ScanInterval = 0.35f;
    private const int MaxSightChecksPerScan = 4;
    private const int MaxFlankChecksPerScan = 2;
    private static readonly float[] AimHeights = { GarrisonRules.ChestHeight, 1.55f, 0.9f };

    private readonly List<Candidate> candidates = new List<Candidate>();
    private readonly Dictionary<PlayerNetworkHealth, Candidate> byBody = new Dictionary<PlayerNetworkHealth, Candidate>();
    private readonly List<Bunker> bunkers = new List<Bunker>();
    private Bunker[] bunkerOf;
    private float nextCandidateRefresh;
    private float nextWalkAt, lastWalkAt;
    private readonly List<(int index, float score)> ranked = new List<(int, float)>();
    private readonly List<(int index, float score)> outside = new List<(int, float)>();
    private static readonly System.Comparison<(int index, float score)> nearestFirst = (a, b) => a.score.CompareTo(b.score);

    private void ServerFindBunkers()
    {
        bunkers.Clear();
        bunkerOf = new Bunker[posts.Length];

        for (int i = 0; i < posts.Length; i++)
        {
            Vector3 at = posts[i].transform.position;
            Bunker mine = null;

            foreach (Bunker bunker in bunkers)
            {
                if (bunker.team == posts[i].team && Vector3.Distance(posts[bunker.posts[0]].transform.position, at) < SameBunkerMetres)
                {
                    mine = bunker;
                    break;
                }
            }

            if (mine == null)
            {
                mine = new Bunker { team = posts[i].team };
                bunkers.Add(mine);
            }

            mine.posts.Add(i);
            bunkerOf[i] = mine;
        }

        foreach (Bunker bunker in bunkers)
        {
            foreach (int i in bunker.posts) bunker.middle += posts[i].transform.position / bunker.posts.Count;
        }
    }

    // Once a second who is there, three times a second where they are and how fast.
    private void ServerWatchPlayers(float now, bool fighting)
    {
        if (now >= nextCandidateRefresh)
        {
            nextCandidateRefresh = now + 1f;
            foreach (Candidate c in candidates) c.here = false;

            foreach (PlayerNetworkHealth health in FindObjectsByType<PlayerNetworkHealth>())
            {
                if (!byBody.TryGetValue(health, out Candidate c))
                {
                    PlayerNetworkSetup setup = health.GetComponent<PlayerNetworkSetup>();
                    if (setup == null) continue;
                    c = new Candidate { health = health, setup = setup, at = health.transform.position };
                    byBody.Add(health, c);
                    candidates.Add(c);
                }

                c.here = true;
                c.client = c.setup.OwnerId;
            }

            for (int i = candidates.Count - 1; i >= 0; i--)
            {
                if (candidates[i].here) continue;
                byBody.Remove(candidates[i].health);
                candidates.RemoveAt(i);
            }

            foreach (Candidate c in candidates)
            {
                c.around = 0;

                foreach (Candidate other in candidates)
                {
                    if (!ReferenceEquals(c, other) && (c.at - other.at).sqrMagnitude < GarrisonSenses.TogetherMetres * GarrisonSenses.TogetherMetres
                        && c.setup.AssignedTeam == other.setup.AssignedTeam)
                    {
                        c.around++;
                    }
                }
            }
        }

        if (now < nextWalkAt)
        {
            return;
        }

        float passed = Mathf.Max(0.05f, now - lastWalkAt);
        lastWalkAt = now;
        nextWalkAt = now + ScanInterval;

        foreach (Candidate c in candidates)
        {
            if (c.health == null) continue;
            Vector3 at = c.health.transform.position;
            c.speed = (at - c.at).magnitude / passed;
            c.at = at;

            // Faster than anybody runs: he has just come in somewhere.
            if (fighting && c.speed >= GarrisonSenses.LoudSpeed && c.speed < 15f && c.health.State == PlayerLifeState.Alive)
            {
                ServerHear(at, c.setup.AssignedTeam, GarrisonSenses.StepsMetres, now);
            }
        }
    }

    // Metres a second, as last measured.
    private float SpeedOf(PlayerNetworkHealth man) => byBody.TryGetValue(man, out Candidate c) ? c.speed : 0f;

    // ---- Seeing ----

    // The best enemy in range, inside the arc round the way he faces now,
    // that the soldier can see (GarrisonSenses.TargetScore). With none, the
    // nearest he can see outside it (through another opening) is the
    // flanker. Yaws are from the window's facing.
    private Candidate ServerFindTarget(int post, ServerPost s, out Vector3 seenAt, out PlayerNetworkHealth flanker,
        out float flankerYaw, out float foundYaw)
    {
        GarrisonPost p = posts[post];
        PlayerNetworkHealth current = s.target != null ? s.target : s.glimpse;
        flanker = null;
        flankerYaw = 0f;
        foundYaw = 0f;
        seenAt = default;
        ranked.Clear();
        outside.Clear();
        Vector3 eye = p.Eye;
        Vector3 home = p.transform.forward;
        home.y = 0f;
        Vector3 forward = Quaternion.Euler(0f, s.turn, 0f) * home;
        float range = GarrisonRules.Range(p.role);

        for (int c = 0; c < candidates.Count; c++)
        {
            Candidate man = candidates[c];

            if (man.health == null)
            {
                continue;
            }

            Team side = man.setup.AssignedTeam;

            if (side == Team.Neutral || side == p.team || !man.health.IsSpawned || man.health.State != PlayerLifeState.Alive || !man.health.ServerCanTakeDamage)
            {
                continue;
            }

            Vector3 delta = man.health.transform.position + Vector3.up * GarrisonRules.ChestHeight - eye;
            float distance = delta.magnitude;

            if (distance > range || distance < 0.5f)
            {
                continue;
            }

            Vector3 flat = new Vector3(delta.x, 0f, delta.z);
            float yaw = Vector3.SignedAngle(forward, flat, Vector3.up);
            float pitchUp = Mathf.Atan2(delta.y, flat.magnitude) * Mathf.Rad2Deg;

            if (!GarrisonRules.InPitch(pitchUp))
            {
                continue;
            }

            if (!GarrisonRules.InArc(yaw, p.arcLeft, p.arcRight))
            {
                // The one he is already turning for is looked for first.
                outside.Add((c, ReferenceEquals(man.health, s.flanker) ? 0f : distance));
                continue;
            }

            ranked.Add((c, GarrisonSenses.TargetScore(p.role, distance, ReferenceEquals(man.health, current), MateHas(post, man.health), man.around)));
        }

        // Line of sight is the costly part: only the few nearest are looked
        // for (a crowd behind cover would otherwise cost every post dozens
        // of raycasts a scan).
        if (ranked.Count > 1) ranked.Sort(nearestFirst);

        for (int n = 0; n < ranked.Count && n < MaxSightChecksPerScan; n++)
        {
            Candidate man = candidates[ranked[n].index];

            if (Visible(p, man.health, out seenAt))
            {
                foundYaw = HomeYaw(p, home, man.health.transform.position);
                return man;
            }
        }

        if (outside.Count > 1) outside.Sort(nearestFirst);

        for (int n = 0; n < outside.Count && n < MaxFlankChecksPerScan; n++)
        {
            Candidate man = candidates[outside[n].index];

            if (Visible(p, man.health, out _))
            {
                flanker = man.health;
                flankerYaw = HomeYaw(p, home, man.health.transform.position);
                break;
            }
        }

        return null;
    }

    // Somebody beside him has that one, or is getting to him.
    private bool MateHas(int post, PlayerNetworkHealth man)
    {
        foreach (int mate in bunkerOf[post].posts)
        {
            if (mate != post && (ReferenceEquals(server[mate].target, man) || ReferenceEquals(server[mate].glimpse, man))
                && (PostState)syncStates[mate] == PostState.Manned)
            {
                return true;
            }
        }

        return false;
    }

    private bool MateTurnsTo(int post, PlayerNetworkHealth man)
    {
        foreach (int mate in bunkerOf[post].posts)
        {
            if (mate != post && server[mate].turnGoal != 0f && ReferenceEquals(server[mate].flanker, man)
                && (PostState)syncStates[mate] == PostState.Manned)
            {
                return true;
            }
        }

        return false;
    }

    // Seen is not noticed yet: it adds up, at a pace that goes by what the man does. found: what this look showed him.
    private void ServerNotice(int i, ServerPost s, float now, float passed, Candidate found, Vector3 seenAt, float yaw)
    {
        if (found == null)
        {
            if (s.target != null)
            {
                ServerLose(i, s, now);
            }

            // Out of sight again before he was sure: he soon thinks no more of it.
            if (s.glimpse != null)
            {
                s.noticed -= passed;
                s.noticeAt = float.MaxValue;
                if (s.noticed <= 0f) s.glimpse = null;
            }

            return;
        }

        if (ReferenceEquals(found.health, s.target))
        {
            s.seenAt = seenAt;
            s.glimpse = null;
            return;
        }

        bool first = !ReferenceEquals(found.health, s.glimpse);

        if (first)
        {
            s.glimpse = found.health;
            s.noticed = 0f;
        }
        else if (s.noticeAt < float.MaxValue)
        {
            s.noticed = Mathf.Min(1f, s.noticed + passed / s.noticeTakes);
        }

        // Where his gun lies already; or the flanker he has turned to.
        s.expects = s.turnGoal != 0f && ReferenceEquals(found.health, s.flanker)
            || now < s.holdUntil && GarrisonSenses.Expected(Vector3.Distance(seenAt, s.holdAt), Vector3.Angle(seenAt - posts[i].Eye, s.holdAt - posts[i].Eye));

        s.noticeTakes = s.expects ? GarrisonSenses.ExpectedSeconds
            : GarrisonSenses.NoticeSeconds(Vector3.Distance(seenAt, posts[i].Eye), found.speed, SoldierPoseRules.IsCrouching(found.setup.PoseBits),
                now - found.shotAt < GarrisonSenses.ShotShowsSeconds, SmokeField.Crosses(posts[i].Eye, seenAt) || GasField.Crosses(posts[i].Eye, seenAt)) * GarrisonSenses.Pace(i);
        s.noticeAt = now + (1f - s.noticed) * s.noticeTakes;

        // His head comes round before his gun does.
        if (first && !s.expects && s.target == null)
        {
            ServerGlance(i, s, now, yaw, 1f);
        }
    }

    // A man he was on is out of sight (or no longer there to be shot at): his gun stays on the spot.
    private void ServerLose(int i, ServerPost s, float now)
    {
        PlayerNetworkHealth lost = s.target;
        bool there = lost != null && ServerTargetUsable(posts[i], lost);
        bool burst = s.burstLeft > 0;
        int left = s.burstLeft;
        ServerSetTarget(i, null, tell: !there);

        if (!there)
        {
            return;
        }

        // Where he went, not half a run behind.
        s.holdAt = Vector3.MoveTowards(s.seenAt, lost.transform.position + Vector3.up * GarrisonRules.ChestHeight, 0.8f);
        s.holdUntil = now + GarrisonSenses.HoldSeconds;
        ObserversWatch((byte)i, s.holdAt);

        // The gunner: a burst where he was last, or the rest of the one he is in.
        if (posts[i].role == GarrisonRole.Lmg && !s.pinned)
        {
            s.blind = true;
            s.burstLeft = burst ? left : 0;
            s.nextShotAt = Mathf.Max(s.nextShotAt, burst ? now : now + 0.3f);
        }
    }

    // ---- Turning ----

    // A flanker he can see outside his arc has to stay in sight
    // for a while before he turns to him (not at once: flanking is a
    // reward), longer while a man beside him is doing it already; once
    // turned he follows his man, and with nothing in sight for a while he
    // goes back to his window. Clients turn him in the same way.
    private void ServerTurnFor(int i, ServerPost s, float now, PlayerNetworkHealth found, float foundYaw,
        PlayerNetworkHealth flanker, float flankerYaw)
    {
        if (found != null)
        {
            s.lastThreatAt = now;
            s.glanceUntil = 0f;

            if (s.turnGoal != 0f)
            {
                ServerSetTurnGoal(i, s, foundYaw);
            }
        }
        else if (flanker != null)
        {
            s.lastThreatAt = now;
            s.glanceUntil = 0f;

            if (!ReferenceEquals(s.flanker, flanker))
            {
                s.flanker = flanker;
                s.flankerSince = now;
            }
            else if (s.turnGoal != 0f || GarrisonRules.FlankerNoticed(s.flankerSince, now, GarrisonSenses.Pace(i), MateTurnsTo(i, flanker)))
            {
                ServerSetTurnGoal(i, s, flankerYaw);
            }
        }
        else if (s.glanceUntil > 0f ? now >= s.glanceUntil : now - s.lastThreatAt >= GarrisonRules.TurnBackSeconds * GarrisonSenses.Pace(i + 5))
        {
            s.glanceUntil = 0f;
            s.flanker = null;
            ServerSetTurnGoal(i, s, 0f);
        }
    }

    private void ServerSetTurnGoal(int i, ServerPost s, float goal)
    {
        float wide = Mathf.Abs(Mathf.DeltaAngle(s.turn, goal));
        s.turnGoal = GarrisonRules.NormalizeAngle(goal);

        // Small changes while he follows a man are not worth sending.
        if (Mathf.Abs(Mathf.DeltaAngle(s.sentTurnGoal, s.turnGoal)) >= 3f || (s.turnGoal == 0f && s.sentTurnGoal != 0f))
        {
            // From a standstill his head goes first.
            if (s.turnSpeed == 0f && wide > GarrisonRules.GunDownDegrees) s.turnFrom = Time.time + GarrisonRules.HeadFirstSeconds;
            s.sentTurnGoal = s.turnGoal;
            ObserversTurn((byte)i, (short)Mathf.RoundToInt(s.turnGoal));
        }
    }

    private static float HomeYaw(GarrisonPost post, Vector3 home, Vector3 at)
    {
        Vector3 flat = at - post.transform.position;
        flat.y = 0f;
        return flat.sqrMagnitude < 0.01f ? 0f : Vector3.SignedAngle(home, flat, Vector3.up);
    }

    // A clear line from the soldier's eye (through his window) to the
    // chest, head or a crouched man's shoulders.
    private static bool Visible(GarrisonPost post, PlayerNetworkHealth health, out Vector3 point)
    {
        Vector3 eye = post.Eye;
        Vector3 feet = health.transform.position;

        foreach (float height in AimHeights)
        {
            point = feet + Vector3.up * height;

            if (ServerValidation.HasLineOfSight(eye, point))
            {
                return true;
            }
        }

        point = feet + Vector3.up * GarrisonRules.ChestHeight;
        return false;
    }

    // ---- Hearing ----

    // Steps, or a shot, close to a bunker where nobody in it is looking: one of them glances round. He shoots at nothing he
    // does not see then. Whoever has somebody before him hears nothing.
    private void ServerHear(Vector3 from, Team side, float reach, float now)
    {
        foreach (Bunker bunker in bunkers)
        {
            Vector3 way = from - bunker.middle;

            if (bunker.team == side || side == Team.Neutral || now < bunker.nextGlanceBackAt || Mathf.Abs(way.y) > 3f || way.x * way.x + way.z * way.z > reach * reach)
            {
                continue;
            }

            int who = -1;
            float where = 0f;

            foreach (int i in bunker.posts)
            {
                ServerPost s = server[i];

                if ((PostState)syncStates[i] != PostState.Manned || s.target != null || s.glimpse != null || now < s.holdUntil || s.reloadUntil > 0f
                    || s.pinned || s.turnGoal != 0f || s.glanceFrom > 0f)
                {
                    continue;
                }

                Vector3 home = posts[i].transform.forward;
                home.y = 0f;
                float yaw = HomeYaw(posts[i], home, from);

                // Before his window he will see him anyway. The gunner stays at his gun if there is another.
                if (GarrisonRules.InArc(yaw, posts[i].arcLeft, posts[i].arcRight) || who >= 0 && posts[who].role != GarrisonRole.Lmg)
                {
                    continue;
                }

                who = i;
                where = yaw;
            }

            if (who < 0)
            {
                continue;
            }

            bunker.nextGlanceBackAt = now + GarrisonSenses.GlanceAgain;
            server[who].glanceFrom = now + GarrisonSenses.GlanceDelay * GarrisonSenses.Pace(who);
            server[who].glanceYaw = where;
        }
    }

    // His head only (clients). yaw: from the way his window faces.
    private void ServerGlance(int i, ServerPost s, float now, float yaw, float again)
    {
        if (now < s.nextGlanceAt)
        {
            return;
        }

        s.nextGlanceAt = now + again;
        ObserversGlance((byte)i, (short)Mathf.RoundToInt(GarrisonRules.NormalizeAngle(yaw)));
    }

    // ---- Danger ----

    // A grenade of the other side that lies near (PlayerNetworkSetup.ServerGrenadeFuse, once for each).
    public void ServerGrenadeNear(Vector3 at, float seconds, Team thrower)
    {
        if (!IsServerInitialized || server == null || bunkerOf == null)
        {
            return;
        }

        for (int i = 0; i < posts.Length; i++)
        {
            if ((PostState)syncStates[i] != PostState.Manned || posts[i].team == thrower
                || Vector3.Distance(posts[i].transform.position, at) > GarrisonSenses.GrenadeMetres
                || !ServerValidation.HasLineOfSight(posts[i].Eye, at + Vector3.up * 0.15f))
            {
                continue;
            }

            ServerPost s = server[i];
            s.duckUntil = Time.time + Mathf.Clamp(seconds, 0f, 4f) + GarrisonSenses.AfterGrenade;
            s.burstLeft = 0;
            s.blind = false;
            s.nextShotAt = Mathf.Max(s.nextShotAt, s.duckUntil + GarrisonRules.ComesUpSeconds);
            ObserversFlinch((byte)i);
        }
    }

    // One of them is dead: the others stop for a moment and look at him.
    private void ServerMateFell(int fallen)
    {
        if (bunkerOf == null)
        {
            return;
        }

        foreach (int i in bunkerOf[fallen].posts)
        {
            if (i == fallen || (PostState)syncStates[i] != PostState.Manned)
            {
                continue;
            }

            ServerPost s = server[i];
            Vector3 home = posts[i].transform.forward;
            home.y = 0f;
            s.burstLeft = 0;
            s.blind = false;
            s.nextShotAt = Mathf.Max(s.nextShotAt, Time.time + GarrisonSenses.ShockSeconds(Random.value));
            s.nextGlanceAt = 0f;
            ServerGlance(i, s, Time.time, HomeYaw(posts[i], home, posts[fallen].transform.position), 1.5f);
            ObserversFlinch((byte)i);
        }
    }

    // ---- Loading ----

    // A full gun, by what he has now: a new man, or one made an elite.
    private void ServerFill(int i)
    {
        ServerPost s = server[i];
        s.magazine = GarrisonRules.Magazine(posts[i].role, EliteAt(i), posts[i].team);
        s.reloadTakes = GarrisonRules.ReloadSeconds(posts[i].role, EliteAt(i), posts[i].team);
        s.rounds = s.magazine;
        s.reloadAt = 0f;
        s.reloadUntil = 0f;
    }

    // True while he is at it.
    private bool ServerLoads(int i, ServerPost s, float now)
    {
        if (s.reloadUntil > 0f)
        {
            if (now < s.reloadUntil) return true;
            s.reloadUntil = 0f;
            s.rounds = s.magazine;
            return false;
        }

        bool quiet = s.target == null && s.glimpse == null && now >= s.holdUntil && GarrisonRules.TopsUp(s.rounds, s.magazine, now - s.lastThreatAt);

        if (s.rounds > 0 && !quiet)
        {
            return false;
        }

        if (now < s.reloadAt || now < s.duckUntil)
        {
            return s.rounds <= 0;
        }

        s.reloadUntil = now + s.reloadTakes;
        s.nextShotAt = Mathf.Max(s.nextShotAt, s.reloadUntil + GarrisonRules.UpAfterReload);
        s.blind = false;
        s.up = false;
        ObserversReload((byte)i);
        return true;
    }

    // ===================================================================
    // Clients
    // ===================================================================

    [ObserversRpc]
    private void ObserversWatch(byte post, Vector3 at)
    {
        if (views != null && post < views.Length && views[post] != null)
        {
            views[post].Watch(at);
        }
    }

    [ObserversRpc]
    private void ObserversGlance(byte post, short yaw)
    {
        if (views != null && post < views.Length && views[post] != null)
        {
            views[post].Glance(yaw);
        }
    }

    [ObserversRpc]
    private void ObserversReload(byte post)
    {
        if (views != null && post < views.Length && views[post] != null)
        {
            views[post].Reload();
        }
    }

    // Beyond this nobody hears a magazine.
    private const float ReloadHeardMetres = 40f;
    private float reloadSoundVolume = 1f;

    // Part by part as his hands do it, like a player's.
    public IEnumerator ReloadSounds(Vector3 at, float seconds, bool boltAction, bool magazine, System.Func<bool> goesOn)
    {
        if (!Ear.TryGet(out Vector3 ear) || Vector3.Distance(ear, at) > ReloadHeardMetres)
        {
            yield break;
        }

        float begun = Time.time;

        foreach (GunSoundMoment moment in GunSoundRules.Reload(seconds, 0, boltAction, magazine))
        {
            WeaponSounds.Part part = WeaponSounds.Pick(moment.Sound);

            if (part == null)
            {
                continue;
            }

            float wait = begun + moment.At - part.beat - Time.time;

            if (wait > 0f)
            {
                yield return new WaitForSeconds(wait);
            }

            if (!goesOn())
            {
                yield break;
            }

            AudioSource.PlayClipAtPoint(part.clip, at, reloadSoundVolume * part.volume * GameSettings.Volume(SoundCategory.Weapons));
        }
    }
}
