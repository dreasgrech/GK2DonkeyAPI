using System;
using System.Collections.Generic;
using GK2DonkeyAPI.Api;
using UnityEngine;

namespace GK2DonkeyAPI
{
    // The instance half of Mount.Instance: what one donkey (or free cart) in the world is besides the view code in
    // Mount.cs. docs/instances.md has the design.
    //
    // An instance is one donkey prefab view with everything the mod does to it: the cart parts, the cargo on it
    // (Cargo.Rig), the lantern (Lantern.Rig with its hanging lamp) and the colours (Colors.Rig), plus its own setting
    // overrides. It is either ridden (Mount.Ridden: it follows the keeper, the old code path) or standing where it was
    // left (StandTick). The old summon (Mounts.TryMount, a mod's keys) is an ephemeral instance: made at mount,
    // gone at dismount with its cargo handed back, as before. Every other one stays in the world until removed.
    internal static partial class Mount
    {
        internal sealed partial class Instance
        {
            // ------------------------------------------------------------------ identity

            internal readonly int Id;
            internal readonly string OwnerId;   // the mod that spawned it; the core's own GUID for carts left by unhitching
            internal readonly bool Ephemeral;   // the old summon: made at mount, gone at dismount
            internal bool HasDonkey;            // false: a free cart (the donkey's own renderers are kept off)
            internal bool HasCart => activeStyle == MountStyle.Cart;
            internal bool IsRidden => mounted;
            // Its view exists and is prepared (switched off while idle or not): enough to follow it as a parent.
            internal bool HasView => donkey != null && donkey && partsReady;
            internal bool HasViewObject => donkey != null && donkey; // spawned, ready or not (Unhitch's data-only path is for the rest)

            // Its view is there, prepared and switched on: ridden, hitched, prompted, IsReady. A view switched off while
            // idle (Tiers.cs) wakes the frame after it is brought near; riding it before that would measure the seat
            // from an inactive view, whose renderers have no size.
            internal bool Ready => HasView && !switchedOff;
            internal bool InRegistry; // in the registry's list now (Register/Unregister): IsRegistered without a search of the list (2026-11-09)

            // Where it stands: the donkey root's place (WgoData.Position; the donkey's body is drawn half a unit to its
            // facing side of it, a free cart's shafts point that way). Kept up to date while ridden (Follow).
            internal Vector3 Position;
            internal string SceneId;

            // A rider was on this view (set at mount and when the rider is attached): DestroyDonkey then also takes the
            // rider's side down (sounds, near leg, late-update hook), as the single-donkey code always did.
            private bool riderAttached;

            internal readonly Cargo.Rig CargoRig;
            internal readonly CartChest.Rig ChestRig;
            internal readonly Lantern.Rig LanternRig;
            internal readonly Colors.Rig ColorsRig;
            internal readonly Looks.Rig LooksRig;
            internal readonly Effects.Rig EffectsRig;
            internal readonly Sounds.Rig SoundsRig;
            internal MountHandle Handle;

            // Setting overrides of this instance by key name (any tuning, colour or behaviour key), read by Tuned<T>
            // while this instance is bound (Mount.Current), and the mod that set each.
            internal readonly Dictionary<string, object> Overrides = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            internal readonly Dictionary<string, string> OverrideOwners = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            // The worn skin's own tones' colours by tone id (SkinTones.Apply, from the companion's look; null: every tone
            // as drawn) and the companion that set them. Not tuning keys and not in the side file: the companion sets
            // them at every apply (and on every load, OnGameReady); they go with its overrides (InstanceTuning).
            internal Dictionary<string, Colors.RegionTweak> Tones;
            internal string TonesOwner, TonesSkin; // TonesSkin: the skin they were made for, the only one they colour
            // Overrides read from the side file whose owner isn't loaded (a removed mod's, an ability's of a gone mount):
            // not applied, written back as they were, so they return with the mod (key, owner, value as text).
            internal readonly List<string[]> AsideSets = new List<string[]>();
            // Its side-file record's lines of a kind this version doesn't read (a newer version's), written back as read.
            internal readonly List<string> ExtraLines = new List<string>();

            internal Instance(int id, string ownerId, bool ephemeral, bool hasDonkey, bool hasCart)
            {
                Id = id;
                OwnerId = ownerId ?? Plugin.Guid;
                Ephemeral = ephemeral;
                HasDonkey = hasDonkey;
                activeStyle = hasCart ? MountStyle.Cart : MountStyle.Ride;
                CargoRig = new Cargo.Rig(this);
                ChestRig = new CartChest.Rig(this);
                LanternRig = new Lantern.Rig(this);
                ColorsRig = new Colors.Rig(this);
                LooksRig = new Looks.Rig(this);
                EffectsRig = new Effects.Rig(this);
                SoundsRig = new Sounds.Rig(this);
            }

            // "crab with cart", "free cart", "foal", "donkey": the mount's name (Noun) where there is one.
            internal string MountName => !HasDonkey ? "free cart" : HasCart ? Noun + " with cart" : !Rideable && ViewScale < 1f ? "foal" : Noun;

            // What to call this one in a sentence a player reads: its mount's name in lower case ("donkey", "crab",
            // "giant crab"); a free cart has no mount, so "mount".
            internal string Noun => HasDonkey ? (LooksRig?.MountNow?.NounText ?? "donkey") : "mount";

            // The identity: the owner's GUID and its own number (Mount.NextId), e.g. com.acme.mymod#1.
            internal string FullId => fullId ?? (fullId = FullIdOf(OwnerId, Id)); // made once: the owner and the number never change
            private string fullId;

            internal string Describe() => $"{FullId} {MountName}";

            // ------------------------------------------------------------------ standing in the world

            private float nextSpawnTry;
            private int spawnFailures;
            private bool loggedViewOff;
            private float nextViewlessTick;

            // A frame of an instance that is not ridden (bound): its view is spawned while its scene is loaded, then
            // posed where it stands, idle, with its cart on the ground, lantern and colours as when ridden.
            internal void StandTick(PlayerController pc)
            {
                Tier t = UpdateTier(pc); // Tiers.cs: active, idle (frozen view) or asleep (no view)
                CheckWake();
                WatchFollowing(); // a baby that stopped getting nearer its lead, said once (FoalHops.cs)
                if (donkey == null || !donkey)
                {
                    if (donkey != null)
                    {
                        // Unity null: the game destroyed the view (its scene unloaded; OnViewDestroyedByGame restored it).
                        donkey = null;
                        partsReady = false;
                        cartParts.Clear();
                    }
                    if (t == Tier.Asleep)
                    {
                        LooksRig.TickWithoutView(); // the cart rule holds asleep too: its chosen mount may not pull the cart
                        AsleepTick();
                        return;
                    }
                    // Without a view (its scene isn't loaded): twice a second is enough, and a world full of donkeys in
                    // other scenes then costs next to nothing per frame.
                    if (Time.unscaledTime < nextViewlessTick)
                    {
                        return;
                    }
                    nextViewlessTick = Time.unscaledTime + 0.5f;
                    StopShuffle(); // a step in progress ends where it is; home is taken again with the new view
                    FollowWithoutView(); // a foal goes to its parent's place when that is somewhere else (Foals.cs)
                    LooksRig.TickWithoutView(); // the cart rule (Looks.cs)
                    GameScene scene = LoadedScene(SceneId);
                    if (scene == null || Time.unscaledTime < nextSpawnTry)
                    {
                        return;
                    }
                    // Made by the registry after this frame's loop, the nearest few a frame (Tiers.cs): fifty views in one
                    // frame hitched (2026-10-01).
                    float d = SceneId == pc.PlayerData.currentGameSceneId ? FlatDistance(Position, pc.PlayerData.position.Value) : 10000f;
                    QueueSpawn(this, d);
                    nextViewlessTick = 0f; // asked again next frame if the queue had no room this time
                    return;
                }
                if (!partsReady)
                {
                    if (donkey.MainWgoPart == null)
                    {
                        return;
                    }
                    using (Perf.Measure(Perf.S.Spawn))
                    using (Perf.Measure(Perf.S.Prepare))
                    {
                        PrepareParts(pc);
                    }
                    if (!partsReady)
                    {
                        return;
                    }
                    if (tier == Tier.Idle)
                    {
                        QuietAnimators(true); // made while idle (the ring around the keeper): ready, but frozen
                    }
                }
                if (t == Tier.Idle)
                {
                    return; // frozen where it stands until it is active again (Tiers.cs)
                }
                if (!Perf.ExpNoShuffle)
                {
                    using (Perf.Measure(Perf.S.Shuffle))
                    {
                        ShuffleTick(pc);
                    }
                }
                ApplyPerfExperiment();
                using (Perf.Measure(Perf.S.Pose))
                {
                    HopTick(); // a baby's hop, drawn by Stand (FoalHops.cs)
                    Stand();
                    RevealDonkeyIfDue();
                }
                if (HasCart)
                {
                    using (Perf.Measure(Perf.S.Lantern))
                    {
                        LanternRig.Tick();
                    }
                }
                using (Perf.Measure(Perf.S.Colors))
                {
                    ColorsRig.Tick();
                }
                using (Perf.Measure(Perf.S.LooksTick))
                {
                    LooksRig.Tick(); // which skin; the drawing is per frame before the cameras (Looks.cs)
                }
                using (Perf.Measure(Perf.S.Effects))
                {
                    EffectsRig.Tick();
                }
                using (Perf.Measure(Perf.S.Sounds))
                {
                    SoundsRig.Tick(StandState == AnimationState.Walk); // its steps, graze and lips (Sounds.cs; the standing switch)
                }
            }

            private void Stand()
            {
                // Written only when different: every write runs the game's own listeners, and its direction notificator
                // compares with a generic Equals that boxes, about 130 bytes of garbage per donkey per frame (the most of
                // the mod's per-frame garbage, measured 2026-10-01). The place is compared with the view's own transform
                // too, so anything else moving the view is put right on the next frame. (A first try, compared with the
                // data only, was blamed for darting and vanishing foals; those were the crowd teleports, fixed since.)
                Vector2 facing = new Vector2(riderFacingX, 0f);
                if (donkey.Data.MovableDirection != facing)
                {
                    donkey.Data.MovableDirection = facing;
                    Perf.FacingWrites++;
                }
                Vector3 at = VisualConsts.GetRoundedPosXYZ(Position, PixelSize());
                at.y += hopLiftY; // a baby's hop, whole art pixels: drawn only, its Position stays on the ground
                bool dataOff = donkey.Data.Position != at, viewOff = donkey.transform.position != at;
                if (dataOff || viewOff)
                {
                    donkey.Data.Position = at;
                    Perf.PositionWrites++;
                    if (!dataOff && !loggedViewOff)
                    {
                        // The data was right but the view's transform wasn't: say where once, to see how the game places it.
                        loggedViewOff = true;
                        if (DevDiag) DiagLog($"[pose] {Describe()}: the view stands at {donkey.transform.position:F3}, its data at {at:F3}.");
                    }
                }
                else
                {
                    Perf.PoseSkips++;
                }
                ApplyStandState(); // Idle, or Walk during an idle-shuffle step (IdleShuffle.cs)
                if (cartParts.Count > 0)
                {
                    FollowCartParts(at.y); // the height the root is drawn at
                    if (!HasDonkey)
                    {
                        LowerShafts();
                    }
                }
            }

            // A free cart rests its shafts on the ground: turned about their cart end until the harness end, which
            // otherwise hangs at the donkey's shoulder, is ShaftRestAboveGround above the ground under it. Measured once
            // per place (MoveTo measures again), in the shafts' parent space like PoseShafts.
            private const float ShaftRestAboveGround = 0.04f;
            private float shaftDropDeg = float.NaN;
            private Vector3 shaftDropFor;

            private void LowerShafts()
            {
                CartPart p = cartParts.Find(c => c.IsShafts);
                if (p == null || p.T == null || !p.T || p.T.parent == null)
                {
                    return;
                }
                // What FollowCartParts gave the shafts this frame (the cart's lift on a slope), kept on top of the turn.
                Vector3 lift = p.T.localPosition - p.Base;
                if (p.Written && p.Pitched)
                {
                    lift = Vector3.zero; // pitched about the axle: its own pose, not a lift; the turn replaces it
                }
                if (float.IsNaN(shaftDropDeg) || (Position - shaftDropFor).sqrMagnitude > 0.0001f)
                {
                    shaftDropFor = Position;
                    shaftDropDeg = 0f;
                    Transform parent = p.T.parent;
                    Vector3 harnessW = parent.TransformPoint(p.Harness + lift);
                    float g = StandHeight(harnessW); // a bridge's deck, not the navmesh under it (the shafts dipped into it)
                    if (float.IsNaN(g))
                    {
                        g = Position.y;
                    }
                    float dropW = harnessW.y - g - ShaftRestAboveGround;
                    if (dropW > 0.01f && Mathf.Abs(p.ReachX) > 0.05f)
                    {
                        float dropL = parent.InverseTransformVector(Vector3.up * dropW).y;
                        // The harness end sits -ReachX from the cart end along x; a turn by θ about z lowers it by
                        // ReachX·sin θ.
                        shaftDropDeg = Mathf.Asin(Mathf.Clamp(dropL / p.ReachX, -0.95f, 0.95f)) * Mathf.Rad2Deg;
                    }
                    Plugin.Log.LogInfo($"Mount: {Describe()}: shafts rest on the ground, harness end {dropW:F2} above it, turned {shaftDropDeg:F1}° about the cart end.");
                }
                Vector3 cartEnd = p.Harness + new Vector3(p.ReachX, 0f, 0f);
                Quaternion r = Quaternion.AngleAxis(shaftDropDeg, Vector3.forward);
                p.T.localRotation = r * p.AnimRot;
                p.T.localPosition = cartEnd + r * (p.Base - cartEnd) + lift;
                p.WrittenRot = p.T.localRotation;
                p.Written = true;
            }

            // ------------------------------------------------------------------ a free cart's look

            // The donkey's own renderers under the prefab (GK2-mount-probe.txt): the body and head sprites, the shadow
            // caster body (-bdy, not up/down art: the donkey has side views only), its shadow and the grass it bends.
            // Everything else is the cart.
            private static readonly string[] DonkeyOnlyNames = { "bdy", "hed", "-bdy", "Cylinder Shadowcaster", "DeformTextureSprite" };
            private readonly HashSet<Renderer> donkeyOnly = new HashSet<Renderer>();

            private void HideDonkeyOnly()
            {
                foreach (Renderer r in donkey.GetComponentsInChildren<Renderer>(includeInactive: true))
                {
                    if (Array.IndexOf(DonkeyOnlyNames, r.name) < 0 || HasCartPartAncestor(r.transform))
                    {
                        continue;
                    }
                    donkeyOnly.Add(r);
                    r.forceRenderingOff = true;
                }
            }

            // ------------------------------------------------------------------ the view back to the game's pool

            // The prefab's own state of the cart part nodes (active, local pose), taken before the mod moves them.
            private readonly List<(Transform T, bool Active, Vector3 Pos, Quaternion Rot)> partRest = new List<(Transform, bool, Vector3, Quaternion)>();

            private void RememberPartRest()
            {
                partRest.Clear();
                foreach (Transform t in donkey.GetComponentsInChildren<Transform>(includeInactive: true))
                {
                    if (Array.IndexOf(CartPartNames, t.name) >= 0 && t.name != Cargo.ContainerName && !HasCartPartAncestor(t))
                    {
                        partRest.Add((t, t.gameObject.activeSelf, t.localPosition, t.localRotation));
                    }
                }
            }

            // The colliders and navmesh cuts PrepareParts switches off (and the layer it moves the colliders to): the
            // game's own donkey needs them, and it may be built from these very parts.
            private readonly List<(Collider C, bool Active, bool Enabled, int Layer)> colliderRest = new List<(Collider, bool, bool, int)>();
            private readonly List<(GameObject Go, bool Active)> cutRest = new List<(GameObject, bool)>();

            // Once per view life: MuteColliders may have recorded them already when the view came alive, and recording
            // again would take the muted state for the game's.
            private void RememberColliders()
            {
                if (colliderRest.Count > 0 || cutRest.Count > 0)
                {
                    return;
                }
                foreach (Collider c in donkey.GetComponentsInChildren<Collider>(includeInactive: true))
                {
                    colliderRest.Add((c, c.gameObject.activeSelf, c.enabled, c.gameObject.layer));
                }
                foreach (CustomNavMeshCutBakeSourceBase cut in donkey.GetComponentsInChildren<CustomNavMeshCutBakeSourceBase>(includeInactive: true))
                {
                    cutRest.Add((cut.gameObject, cut.gameObject.activeSelf));
                }
            }

            // The moment a view comes alive (a new one from the part loader, or one taken from the pool): no solid
            // collider until PrepareParts sets it up. Before 2026-10-03 they were live until the next
            // LateUpdate; a physics step came first, and a donkey woken where the keeper stood (parked on a doorstep, the
            // keeper coming out of the door) shoved him a unit up onto its Obstacle capsule, wedged in the doorway.
            private void MuteColliders()
            {
                if (donkey == null || !donkey)
                {
                    return;
                }
                RememberColliders();
                foreach (Collider c in donkey.GetComponentsInChildren<Collider>(includeInactive: true))
                {
                    c.enabled = false;
                }
            }

            private void RestoreColliders()
            {
                foreach (var c in colliderRest)
                {
                    if (c.C == null || !c.C) continue;
                    c.C.gameObject.layer = c.Layer;
                    c.C.enabled = c.Enabled;
                    if (c.C.gameObject.activeSelf != c.Active) c.C.gameObject.SetActive(c.Active);
                }
                foreach (var g in cutRest)
                {
                    if (g.Go != null && g.Go && g.Go.activeSelf != g.Active) g.Go.SetActive(g.Active);
                }
                colliderRest.Clear();
                cutRest.Clear();
            }

            // Everything the mod changed on the view back to the prefab's state, while the parts still exist: before
            // the mod destroys the view, and from Wgo.OnDestroy when the game does (its scene unloads). The game pools
            // the parts, and the next donkey built from them (another instance, or the game's own delivery donkey) must
            // inherit nothing: no hidden renderer, no colour, no posed lantern or split lamp, no cargo holder, no moved
            // or switched-off cart part. The instance keeps its cargo list (the rig's mirror), settings and place.
            // sleep: the view goes because the instance sleeps far away (Tiers): its hold on the skin's sheet goes too,
            // so a sheet nobody awake wears is freed. Otherwise (a removal, a restyle for a hitch, the game unloading
            // the scene) the hold stays: the next view wears the sheet at once, no rebuild, no pop to the donkey.
            internal void ReleaseView(bool sleep = false)
            {
                // A view frozen far from the keeper (Tiers.cs: animators off, renderers forced off) goes back unfrozen:
                // the tier change to asleep did that, but a removal, a send-away or the game unloading the scene did not,
                // and the next donkey built from the parts (ours, or the game's delivery donkey) came frozen or unseen.
                UnquietForPool();
                ViewCost.Mark("release: unfrozen");
                foreach (Renderer r in hiddenRenderers)
                {
                    if (r != null && r) r.forceRenderingOff = false;
                }
                hiddenRenderers.Clear();
                foreach (Renderer r in donkeyOnly)
                {
                    if (r != null && r) r.forceRenderingOff = false;
                }
                donkeyOnly.Clear();
                ViewCost.Mark("release: renderers shown again");
                try { if (sleep) LooksRig.Sleep(); else LooksRig.Detach(); } catch (Exception e) { Plugin.Log.LogWarning($"Mount: {Describe()}: removing the skin failed: {e.Message}"); }
                ViewCost.Mark("release: skin let go");
                try { EffectsRig.Detach(); } catch (Exception e) { Plugin.Log.LogWarning($"Mount: {Describe()}: removing the effect failed: {e.Message}"); }
                ViewCost.Mark("release: effect");
                try { SoundsRig.Detach(); ForgetAnimation(this); } catch (Exception e) { Plugin.Log.LogWarning($"Mount: {Describe()}: stopping the sounds failed: {e.Message}"); }
                ViewCost.Mark("release: sounds");
                try { ColorsRig.Detach(); } catch (Exception e) { Plugin.Log.LogWarning($"Mount: {Describe()}: restoring the colours failed: {e.Message}"); }
                ViewCost.Mark("release: colours");
                try { LanternRig.Detach(); } catch (Exception e) { Plugin.Log.LogWarning($"Mount: {Describe()}: restoring the lantern failed: {e.Message}"); }
                try { CargoRig.Detach(); } catch (Exception e) { Plugin.Log.LogWarning($"Mount: {Describe()}: removing the cargo holder failed: {e.Message}"); }
                ViewCost.Mark("release: lantern and cargo holder");
                foreach (var pr in partRest)
                {
                    if (pr.T == null || !pr.T) continue;
                    pr.T.localPosition = pr.Pos;
                    pr.T.localRotation = pr.Rot;
                    if (pr.T.gameObject.activeSelf != pr.Active) pr.T.gameObject.SetActive(pr.Active);
                }
                partRest.Clear();
                ViewCost.Mark("release: part rests put back");
                try { RestoreColliders(); } catch (Exception e) { Plugin.Log.LogWarning($"Mount: {Describe()}: restoring the colliders failed: {e.Message}"); }
                ViewCost.Mark("release: colliders put back");
                // Back to the pool with the prefab's sprites, then checked against the prefab: anything the mod changed and
                // didn't put back is put right and logged ([pool], DonkeyPrefab.cs). (The next view of ours made from these
                // parts starts its animator again without a head anyway: RestartWithoutHead.)
                try
                {
                    if (donkey != null && donkey)
                    {
                        Transform part = donkey.MainWgoPart?.transform;
                        if (DonkeyPrefab.ResetSprites(part) == null)
                        {
                            foreach (SpriteRenderer sr in donkey.GetComponentsInChildren<SpriteRenderer>(includeInactive: true))
                            {
                                if (sr.name == "hed") sr.sprite = null;
                            }
                        }
                        ViewCost.Mark("release: sprites reset");
                        DonkeyPrefab.Audit(part, Describe());
                        ViewCost.Mark("release: checked against the prefab");
                    }
                }
                catch (Exception e)
                {
                    Plugin.Log.LogWarning($"Mount: {Describe()}: checking the view against the prefab failed: {e.Message}");
                }
                shaftDropDeg = float.NaN;
            }

            // Wgo.OnDestroy of this instance's view, called by the game (its scene is unloading).
            internal void OnViewDestroyedByGame()
            {
                Plugin.Log.LogInfo($"Mount: {Describe()}: the game removed its view (scene {SceneId} unloading); restored for the pool, it comes back with the scene.");
                ReleaseView();
                switchedOff = false; // destroyed while switched off (idle, Tiers.cs): nothing of it is left to switch on
                if (mounted)
                {
                    RiderLeg.Detach();
                }
                partsReady = false;
                cartParts.Clear();
                bodySprite = null;
                donkeyBodyRenderer = null;
            }

            // The instance goes for good (Mounts.Remove, the panel, leaving the game).
            internal void Discard()
            {
                DestroyDonkey();
                ColorsRig.Release();
                LooksRig.Release();
                EffectsRig.Release();
                SoundsRig.Release();
            }

            // ------------------------------------------------------------------ getting on and off

            // Where the keeper stands to sit on this donkey with its root at 'root': Follow's placement solved for the
            // keeper (root = keeper + away·Depth − right·(lateral + fore)).
            private Vector3 KeeperSpotFor(Vector3 root, float facingX, StyleSettings s = null)
            {
                StyleSettings S = s ?? this.S;
                Vector3 away = AwayFromCamera();
                Vector3 right = Vector3.Cross(Vector3.up, away).normalized;
                float lateral = 0f;
                if (Mathf.Abs(S.CenterOffset.Value) > 0.0001f && bodySprite != null && bodySprite && donkey != null && donkey)
                {
                    // Measured in this view, drawn in its facing; the other facing mirrors it.
                    lateral = Vector3.Dot(bodySprite.position - donkey.transform.position, right);
                    if (facingX * riderFacingX < 0f)
                    {
                        lateral = -lateral;
                    }
                }
                float sign = Mathf.Abs(lateral) > 0.001f ? Mathf.Sign(lateral) : facingX;
                float fore = S.RiderOffsetPx.Value * 0.02f * sign;
                Vector3 k = root - away * S.Depth.Value + right * (lateral + fore);
                k.y = root.y;
                return k;
            }

            // The keeper gets onto this standing donkey (the interact key next to it, or MountHandle.Ride): the view is
            // taken over as it is (cargo, lantern, colours stay), and the keeper is put on its seat so it does not jump.
            // What a ride would refuse whatever the place it stands: asked before it is brought to the keeper for a ride
            // (MountHandle.ComeToKeeper), so a refused ride doesn't leave it standing next to him indoors (found
            // 2026-10-01: a mod's ride key in a building said "Not indoors." and the donkey came in anyway). Logged and
            // said the way a refused ride is.
            // asStyle: the mods' rules are asked for that style instead of the current one (the companion's H judges
            // Ride while the donkey still stands hitched to the cart it is about to leave).
            internal string WhyCannotRideHere(PlayerController pc, bool showMessage, MountStyle? asStyle = null)
            {
                if (!HasDonkey)
                {
                    return UiWords.SayCartWithoutMount.English;
                }
                if (!Rideable)
                {
                    return UiWords.SayTooSmallToRide.English;
                }
                if (Ridden != null)
                {
                    return UiWords.SayAlreadyMounted.English;
                }
                MountStyle style = asStyle ?? activeStyle;
                string reason = WhyCannotMount(pc) ?? (style == MountStyle.Cart ? WhyNotCart(pc) : null) ?? MountRules.WhyCannotMount(style);
                if (reason != null)
                {
                    Plugin.Log.LogInfo($"Mount refused ({Describe()}, not brought to the keeper): " + reason);
                    if (showMessage)
                    {
                        Say(reason);
                    }
                }
                return reason;
            }

            // What RideFromWorld would refuse if he weren't riding (its own checks in its order, but the ride he is on): asked
            // before he gets off one mount to ride this one from the saddle (InstanceControls.RideFromSaddle; the user,
            // 2026-11-10), so a refusal leaves him on the mount he has, never on foot. Nothing said or logged here.
            internal string WhyNotRideFromSaddle(PlayerController pc)
            {
                if (!HasDonkey) return UiWords.SayCartWithoutMount.English;
                if (!Rideable) return UiWords.SayTooSmallToRide.English;
                if (Ridden == this) return UiWords.SayAlreadyMounted.English;
                if (!Ready || SceneId != pc.PlayerData.currentGameSceneId) return UiWords.SayNotHereNow.English;
                return WhyCannotMount(pc) ?? (activeStyle == MountStyle.Cart ? WhyNotCart(pc) : null) ?? MountRules.WhyCannotMount(activeStyle);
            }

            internal string RideFromWorld(PlayerController pc, bool showMessage)
            {
                if (!HasDonkey)
                {
                    return UiWords.SayCartWithoutMount.English;
                }
                if (!Rideable)
                {
                    return UiWords.SayTooSmallToRide.English;
                }
                if (Ridden != null)
                {
                    return UiWords.SayAlreadyMounted.English;
                }
                if (!Ready || SceneId != pc.PlayerData.currentGameSceneId)
                {
                    return UiWords.SayNotHereNow.English;
                }
                // The cart's refusal in armour here too: the self-test "mounting in armour, every cart path refused" rode
                // a donkey standing with its cart through this path (2026-10-14), the one path that did not ask.
                string reason = WhyCannotMount(pc) ?? (activeStyle == MountStyle.Cart ? WhyNotCart(pc) : null) ?? MountRules.WhyCannotMount(activeStyle);
                if (reason != null)
                {
                    Plugin.Log.LogInfo($"Mount refused ({Describe()}): " + reason);
                    if (showMessage)
                    {
                        Say(reason);
                    }
                    return reason;
                }
                StepTrace.Mark("mount: asked (WhyCannotMount, the cart, the rules)");
                MountRules.Poll(force: true);
                StepTrace.Mark("mount: the feature rules polled");
                // Called to the keeper and not moved since (ComeToKeeper, a mod's keys): he stays where he is,
                // which is where its place was worked out from. Otherwise the spot on its seat, from its place (not its
                // view's transform: the view follows a move only in the next StandTick, and riding in the same frame put
                // the keeper at the old spot, found 2026-09-30).
                // The seat only when the keeper can stand there; else the donkey comes to him (one left in the water put
                // him over it, and he fell through the map: SafeGround.cs).
                if (!(cameFor.HasValue && (Position - cameFor.Value.Place).sqrMagnitude < 0.0001f))
                {
                    Vector3 seat = KeeperSpotFor(Position, riderFacingX);
                    string offGround = WhyKeeperCannotStandAt(pc, ref seat);
                    if (offGround == null)
                    {
                        pc.SetPosition(seat);
                    }
                    else
                    {
                        GameScene here = LoadedScene(SceneId);
                        if (here == null)
                        {
                            return UiWords.SayNotHereNow.English;
                        }
                        Plugin.Log.LogInfo($"Mount: {Describe()}: its seat is no place for the keeper ({offGround}); it comes to him instead.");
                        ComeTo(pc, here, riderFacingX);
                    }
                }
                StepTrace.Mark("mount: the keeper on the seat");
                cameFor = null;
                mounted = true;
                lastGoodGroundDelta = 0f; // a new ride: no ride sample yet (Ride style ground, Mount.cs)
                Ridden = this;
                riderAttached = true;
                SoundsRig.OnMounted();
                SoundsRig.Emit("mount");
                StepTrace.Mark("mount: its sounds (OnMounted, the mount sound)");
                pc.PhysicalBody.SetFacingDirection(new Vector2(riderFacingX, 0f));
                pc.PhysicalBody.SpeedMultiplier = S.SpeedMultiplier.Value;
                donkey.MainWgoPart?.AnimationComponent?.SetWalkAnimationSpeedMultiplier(S.WalkCycleSpeed.Value * pc.PhysicalBody.SpeedMultiplier);
                if (!S.AutoSeat.Value)
                {
                    ApplySeat(pc, S.SeatOffset.Value);
                }
                try
                {
                    AttachRider(pc);
                }
                catch (Exception e)
                {
                    Plugin.Log.LogWarning($"Mount: attaching the rider to {Describe()} failed: {e.Message}");
                }
                StepTrace.Mark("mount: the rider attached");
                lastMirrored = (AnimationState)(-1);
                lastWalkMultiplier = 0f;
                if (HasCart)
                {
                    CargoRig.LoadFromHead("mount");
                }
                StepTrace.Mark("mount: the cargo loaded from his head");
                Plugin.Log.LogInfo($"Mounted {Describe()} ({activeStyle}, speed x{S.SpeedMultiplier.Value}).");
                Mounts.SetRideOwner(OwnerId);
                Mounts.RaiseMounted(activeStyle);
                StepTrace.Mark("mount: owner set, Mounted raised (the mods' handlers)");
                return null;
            }

            // Every dismount of an instance in the world: the rider comes off, the donkey stays where it is with its
            // cart and cargo (nothing is handed back), and stands from the next frame.
            // at: a door's end (docs/scene-doors.md §3): it stays where it stood when the door was called, in the scene it
            // was in then, never at its view's place now nor judged against the keeper (he is in another scene by now).
            private void Park(PlayerController pc, string reason, SceneDoor.Snapshot at = null)
            {
                mounted = false;
                if (Ridden == this)
                {
                    Ridden = null;
                }
                gearHideUntilFrame = Time.frameCount + 8;
                if (at != null)
                {
                    SceneId = at.SceneId;
                    Position = at.Position; // grounded when taken
                    riderFacingX = at.FacingX;
                    liftDrawn = 0f;
                    TierNow();
                    if (donkey != null && donkey)
                    {
                        if (donkey.Data != null && donkey.Data.WorldId != SceneId)
                        {
                            DestroyDonkey(); // a view in another scene than its own: made again there (StandTick)
                        }
                        else
                        {
                            donkey.MainWgoPart?.AnimationComponent?.SetWalkAnimationSpeedMultiplier(S.WalkCycleSpeed.Value);
                        }
                    }
                }
                else if (donkey != null && donkey)
                {
                    Position = donkey.Data.Position;
                    Grounded("dismount: " + reason); // a ride ended in the air: under where it flew (Mount.cs)
                    donkey.MainWgoPart?.AnimationComponent?.SetWalkAnimationSpeedMultiplier(S.WalkCycleSpeed.Value);
                    KeepOnGround(pc); // not left in the water where the ride drew it (SafeGround.cs)
                }
                RestoreSeat();
                RestoreSpeed(pc);
                RestorePose(pc);
                RiderLeg.Detach();
                UnhookKeeperLateUpdate();
                seatPending = false;
                riderAttached = false;
                lastMirrored = (AnimationState)(-1);
                lastWalkMultiplier = 0f;
                Plugin.Log.LogInfo($"Dismounted ({reason}); {Describe()} stays at {Position:F2} in {SceneId} with {CargoRig.Count} item(s).");
                Mounts.RaiseDismounted(reason);
            }

            // A new view in another style, in place (hitching, unhitching): the old view goes back to the pool, a new
            // one is spawned (at the keeper while ridden, else where it stands) and prepared next frame, the rider
            // (if any) staying on. Cargo waiting in the rig's mirror goes onto the new cart.
            private void Restyle(PlayerController pc, GameScene scene, MountStyle style)
            {
                if (mounted)
                {
                    RestoreSeat();
                }
                DestroyDonkey();
                activeStyle = style;
                lastMirrored = (AnimationState)(-1);
                lastWalkMultiplier = 0f;
                if (!TrySpawn(pc, scene))
                {
                    if (mounted)
                    {
                        Dismount(pc, "could not re-summon the donkey");
                    }
                    return;
                }
                if (mounted)
                {
                    pc.PhysicalBody.SpeedMultiplier = S.SpeedMultiplier.Value;
                    if (!S.AutoSeat.Value)
                    {
                        ApplySeat(pc, S.SeatOffset.Value);
                    }
                    ApplyPoseNow();
                    Mounts.RaiseMounted(activeStyle); // as after Mounts.SwitchStyle: the ride goes on in this style
                }
            }

            // The instance comes to the keeper (MountHandle.ComeToKeeper): into his scene, to the place a ride would put
            // it (Follow's placement for the keeper where he stands), facing his way, so that riding it moves no one.
            // Set by ComeTo: the place it came to and where the keeper stood then (RideFromWorld leaves him there).
            private (Vector3 Place, Vector3 Keeper)? cameFor;

            internal void ComeTo(PlayerController pc, GameScene scene, float facingX)
            {
                Vector3 target = ComePlace(pc, facingX, out Vector3 basePos);
                riderFacingX = facingX >= 0f ? 1f : -1f;
                if (SceneId != scene.Id)
                {
                    DestroyDonkey(); // spawned again in the keeper's scene by StandTick
                    SceneId = scene.Id;
                    nextSpawnTry = 0f;
                    nextViewlessTick = 0f;
                    TierNow();
                    spawnFailures = 0;
                }
                Position = target;
                cameFor = (target, basePos);
                shaftDropDeg = float.NaN;
                if (donkey != null && donkey && partsReady)
                {
                    Stand(); // the view there now, not next frame
                }
                // its babies out of reach come with it, as its cart does (docs/foals-called.md): a ridden one never stands
                // for them to catch up
                int came = BringFarBabies("came with its parent, called to the keeper");
                if (came > 0) Plugin.Log.LogInfo($"Mount: {FullId} came to the keeper with {came} baby(ies) from out of their reach, placed by it.");
            }

            // Where ComeTo would put it for this facing, nothing changed: asked before a called cart moves, so a hitch
            // that would be refused there leaves it where it stands (MountCompanion.BringCart, 2026-11-12). basePos: where
            // the keeper stands.
            internal Vector3 ComePlace(PlayerController pc, float facingX, out Vector3 basePos)
            {
                float shownFacing = riderFacingX; // the facing the view is drawn in now
                float facing = facingX >= 0f ? 1f : -1f;
                PlayerData pd = pc.PlayerData;
                Rigidbody rb = pc.PhysicalBody.Rb;
                basePos = rb != null ? rb.transform.position : pd.position.Value;
                Vector3 away = AwayFromCamera();
                Vector3 right = Vector3.Cross(Vector3.up, away).normalized;
                float lateral = 0f;
                if (Mathf.Abs(S.CenterOffset.Value) > 0.0001f)
                {
                    if (bodySprite != null && bodySprite && donkey != null && donkey)
                    {
                        // Measured in the facing the view shows; the other facing mirrors it.
                        lateral = Vector3.Dot(bodySprite.position - donkey.transform.position, right);
                        if (shownFacing * facing < 0f)
                        {
                            lateral = -lateral;
                        }
                    }
                    else
                    {
                        lateral = S.CenterOffset.Value * facing; // Follow's own fallback without a measured body
                    }
                }
                float sign = Mathf.Abs(lateral) > 0.001f ? Mathf.Sign(lateral) : facing;
                float fore = S.RiderOffsetPx.Value * 0.02f * sign;
                return SnapToGround(basePos + away * S.Depth.Value - right * (lateral + fore));
            }

            // Sets everything on this cart down on the ground at it, for good (a mod removing its cart keeps the cargo in
            // the world this way). Not while ridden: the ride has its own set-down. Returns how many were set down.
            internal int SetDownCargo()
            {
                if (mounted)
                {
                    return 0;
                }
                int n = 0;
                Vector3 at = CartPoint();
                foreach (Item it in CargoRig.ItemsNow())
                {
                    if (MainGame.Instance.dropSystem.DropItem(it, SceneId, at))
                    {
                        CargoRig.Forget(it);
                        n++;
                    }
                    else
                    {
                        Plugin.Log.LogWarning($"Cargo: the game refused to set {it.id} of {Describe()} down; it stays on the cart.");
                    }
                }
                if (n > 0)
                {
                    Plugin.Log.LogInfo($"Cargo: {Describe()}: {n} item(s) set down at the cart.");
                }
                return n;
            }

            // Moves a standing instance (MountHandle.MoveTo). Ground height from the ground under the point.
            internal void MoveTo(Vector3 position, float? facingX, bool snap = true)
            {
                TierNow(); // somewhere else now: its level is checked on the next frame
                Position = snap ? SnapToGround(position) : position;
                if (facingX.HasValue)
                {
                    riderFacingX = facingX.Value >= 0f ? 1f : -1f;
                }
            }

            // ------------------------------------------------------------------ hitching

            // This donkey (without a cart) takes the free cart 'cart': the cart's cargo and its cart settings come over,
            // the free cart goes, and this instance goes on in Cart style. Ridden: the keeper is moved so the donkey
            // stands where the cart's donkey would, facing its way. Standing: this donkey moves to the cart.
            // While this mount is ridden, a hitch of the cart standing at cartPos (facing facingX) seats the keeper where
            // the cart's donkey sits: null when he can stand there, else why not (SafeGround.cs). One computation for
            // Hitch and for a cart called to be hitched, asked before it moves (MountCompanion.BringCart: the cart came
            // next to the keeper and stayed unhitched when this refused, 2026-11-12).
            internal string WhyHitchSeatBlocked(PlayerController pc, Instance cart, Vector3 cartPos, float facingX, out Vector3 seat)
            {
                Vector3 at = cartPos - HitchDirFor(cart, facingX) * Looks.HitchGapWorldFor(this);
                seat = KeeperSpotFor(at, facingX, Plugin.For(MountStyle.Cart));
                if (TestHitchSeatBlocked)
                {
                    return "a self-test blocks every hitch seat"; // set only by CartSeatTests, for one call at a time
                }
                return WhyKeeperCannotStandAt(pc, ref seat);
            }

            // The self-test's blocked ground (CartSeatTests): every hitch seat refused, as beside a wall. Never set outside it.
            internal static bool TestHitchSeatBlocked;

            internal string Hitch(Instance cart, PlayerController pc)
            {
                if (!HasDonkey || HasCart)
                {
                    return UiWords.SayAlreadyPullsCart.Make(Noun);
                }
                if (!Rideable || ViewScale != 1f)
                {
                    return UiWords.SayCantPullACart.English;
                }
                string byMount = Looks.WhyNotCartByMount(this) ?? Looks.WhyNotCartByLoad(this, cart);
                if (byMount != null)
                {
                    return byMount;
                }
                if (cart == null || cart.HasDonkey || cart.IsRidden || !IsRegistered(cart))
                {
                    return UiWords.SayNotAFreeCart.English;
                }
                if (cart.SceneId != SceneId)
                {
                    return UiWords.SayCartElsewhere.English;
                }
                GameScene scene = LoadedScene(SceneId);
                if (scene == null)
                {
                    return UiWords.SaySceneNotLoaded.English;
                }
                // Not in armour, riding or on foot (a hitch on foot is the companion's G and the world's E): the cart is
                // refused in a fight everywhere, or it slips in by one path and not another (seen 2026-10-14). Other mods'
                // rules for the Cart style are asked when the hitch mounts the keeper in that style.
                StepTrace.Mark("hitch: the mount and the cart asked");
                string rule = WhyNotCart(pc) ?? (mounted ? MountRules.WhyCannotMount(MountStyle.Cart) : null);
                if (rule != null)
                {
                    return rule;
                }
                // Where this mount stands to pull the cart: a free cart's Position is where a donkey stands for it (the
                // prefab's geometry); a mount with a hitch gap (HitchGapPx, its own value for the cart style) stands
                // that much further ahead, so the cart stays drawn where it was.
                float facing = cart.riderFacingX;
                Vector3 at = cart.Position - HitchDirFor(cart, facing) * Looks.HitchGapWorldFor(this);
                float seatFloor = float.NegativeInfinity;
                if (mounted)
                {
                    // The keeper is moved to where the cart's donkey sits: only onto ground he can stand on, never below
                    // it (SafeGround.cs). Checked before anything changes; the seat itself is taken below, as always.
                    string offGround = WhyHitchSeatBlocked(pc, cart, cart.Position, facing, out Vector3 seat);
                    if (offGround != null)
                    {
                        Plugin.Log.LogInfo($"Mount: hitching {cart.FullId} refused: its seat is no place for the keeper ({offGround}).");
                        return UiWords.SayCantGetToCart.English;
                    }
                    seatFloor = seat.y;
                }
                StepTrace.Mark("hitch: the rules asked, the seat checked (WhyKeeperCannotStandAt when riding)");
                List<Item> items = cart.CargoRig.TakeAllForTransfer();
                MoveCartSettings(cart, this);
                MergeData(cart, this);
                // The cart's InstanceRemoved is raised below, AFTER Hitched: a listener that drops its handle on the
                // removal (the companion) must still recognise the cart in Hitched(donkey, oldCart). Found 2026-10-14:
                // raised here, the companion took its own cart for a foreign one at every hitch, left it without its
                // key at the next unhitch, and would have spawned a second cart at the next call.
                Unregister(cart, raiseRemoved: false);
                cart.ChestRig.TransferTo(ChestRig); // the chest goes with the cart, before anything below can fail
                cart.Discard();
                if (mounted)
                {
                    Vector3 hitchSeat = KeeperSpotFor(at, facing, Plugin.For(MountStyle.Cart)); // measured in the current view, before the facing changes; Cart's seat values
                    hitchSeat.y = Mathf.Max(hitchSeat.y, seatFloor);
                    pc.SetPosition(hitchSeat);
                    riderFacingX = facing;
                    pc.PhysicalBody.SetFacingDirection(new Vector2(facing, 0f));
                }
                else
                {
                    Position = at;
                }
                riderFacingX = facing;
                CargoRig.SetCarried(items);
                StepTrace.Mark("hitch: the cart taken over, the keeper placed");
                Restyle(pc, scene, MountStyle.Cart);
                Plugin.Log.LogInfo($"Mount: {Describe()} hitched cart {cart.FullId} ({items.Count} item(s) on it).");
                StepTrace.Mark("hitch: the view made again with the cart (Restyle)");
                SoundsRig.Emit("hitch");
                Mounts.RaiseHitched(Handle, cart.Handle);
                if (!cart.Ephemeral)
                {
                    Mounts.RaiseInstanceRemoved(cart.Handle); // the old cart is gone: after Hitched, see above
                }
                return null;
            }

            // This donkey leaves its cart standing where it is (a new free cart with the cargo and the cart settings) and
            // goes on without it. Returns the new cart. A standing donkey without a view (asleep far away, or in a
            // scene that isn't loaded) leaves its cart too: the split is data only, and each gets its view in its new
            // style when that is next due (StandTick, ComeTo). A mod's ride key leaves a parked cart where it is this way.
            // atTheDoor: the keeper went through a door and is elsewhere (another floor): the cart's ground is judged at
            // its own level, not his (LeaveCartAtTheDoor).
            // door: a door into another scene (HandleSceneDoor): the split is data only, the cart left where it stood when the
            // door was called (its ground judged then, with the keeper on it), in the scene left; the ridden view is made
            // again by the caller.
            internal Instance Unhitch(PlayerController pc, out string why, bool atTheDoor = false, SceneDoor.Snapshot door = null)
            {
                why = null;
                if (!HasDonkey || !HasCart)
                {
                    why = UiWords.SayNoCartToLeave.English;
                    return null;
                }
                GameScene scene = LoadedScene(SceneId);
                bool viewed = door == null && scene != null && HasViewObject;
                if (mounted && !viewed && door == null)
                {
                    why = UiWords.SayNotRightNow.English;
                    return null;
                }
                if (mounted && door == null)
                {
                    // Ridden, the cart stays where it is drawn: not over water or off a ledge (SafeGround.cs). A standing
                    // cart stands on judged ground already (the dismount's check), and the keeper may be far away at
                    // another level, where the judge (a raycast at his level) would refuse it falsely.
                    string offGround = WhyCartCannotStayHere(pc, atTheDoor ? Position.y : (float?)null);
                    if (offGround != null)
                    {
                        Plugin.Log.LogInfo($"Mount: {Describe()} can't leave its cart here: {offGround}.");
                        why = UiWords.SayCartCantStand.English;
                        return null;
                    }
                }
                // The free cart's Position is where a donkey stands to pull it: this mount's hitch gap ahead of the
                // cart (its parts were drawn that much further back), so the cart stays exactly where it was drawn.
                Vector3 stood = viewed ? donkey.Data.Position : Position;
                float gapWorld = viewed ? HitchGapWorld : Looks.HitchGapWorldFor(this);
                var cart = new Instance(NextId(OwnerId), OwnerId, ephemeral: false, hasDonkey: false, hasCart: true)
                {
                    Position = door != null ? door.CartStand : stood + HitchDirFor(this, riderFacingX) * gapWorld,
                    SceneId = door != null ? door.SceneId : SceneId,
                    riderFacingX = door != null ? door.FacingX : riderFacingX,
                    // Kept with the save as its donkey is; a cart left by the summon is the keeper's, kept too.
                    Persist = Persist || Ephemeral,
                };
                MoveCartSettings(this, cart);
                cart.CargoRig.SetCarried(CargoRig.TakeAllForTransfer());
                Register(cart);
                ChestRig.TransferTo(cart.ChestRig); // the chest goes with the cart
                if (viewed)
                {
                    SoundsRig.Emit("unhitch"); // still in Cart style: the cart's sound settings
                    Restyle(pc, scene, MountStyle.Ride);
                }
                else
                {
                    // No view to rebuild (Restyle's spawn needs the loaded scene): the style changes on the data, and the
                    // Ride-style view is built when its scene is loaded or it is called to the keeper. At a door the caller
                    // makes it (MoveThroughDoor takes the old one down, live or gone with its scene).
                    if (door == null)
                    {
                        DestroyDonkey(); // a stale reference at most
                    }
                    activeStyle = MountStyle.Ride;
                    lastMirrored = (AnimationState)(-1);
                    lastWalkMultiplier = 0f;
                }
                Plugin.Log.LogInfo($"Mount: {Describe()} left its cart as {cart.Describe()} at {cart.Position:F2} ({cart.CargoRig.Count} item(s) on it){(viewed ? "" : ", without a view")}.");
                Mounts.RaiseUnhitched(Handle, cart.Handle);
                return cart;
            }

            // The overrides that belong to the cart (IsCartKey) move from one instance to the other; the target's own
            // cart overrides are replaced. A creature's own values (Looks.TuningOwner, a mount's cart-style tuning) never
            // move: the creature sets them again on whichever instance wears it, and a free cart wears none.
            private static void MoveCartSettings(Instance from, Instance to)
            {
                foreach (string k in new List<string>(to.Overrides.Keys))
                {
                    if (IsCartKey(k))
                    {
                        to.Overrides.Remove(k);
                        to.OverrideOwners.Remove(k);
                    }
                }
                foreach (var kv in new List<KeyValuePair<string, object>>(from.Overrides))
                {
                    if (!IsCartKey(kv.Key)) continue;
                    from.OverrideOwners.TryGetValue(kv.Key, out string o);
                    if (o == Looks.TuningOwner || IsAbilityOwner(o)) continue; // the mount's merge and an ability's values are the donkey's mount's, not the cart's: set again when hitched
                    to.Overrides[kv.Key] = kv.Value;
                    if (o != null) to.OverrideOwners[kv.Key] = o;
                    from.Overrides.Remove(kv.Key);
                    from.OverrideOwners.Remove(kv.Key);
                }
                // a removed mod's cart values, kept as read, go with the cart too (they were lost at the hitch)
                to.AsideSets.RemoveAll(a => IsCartKey(a[0]));
                foreach (string[] a in from.AsideSets.ToArray())
                {
                    if (!IsCartKey(a[0])) continue;
                    to.AsideSets.Add(a);
                    from.AsideSets.Remove(a);
                }
                from.LooksRig.RetuneNow();
                to.LooksRig.RetuneNow();
                from.ColorsRig.MarkDirty();
                to.ColorsRig.MarkDirty();
            }

            // ------------------------------------------------------------------ places

            // The world point of the cart body (cargo is set down there around a save); the root without a view.
            // The way from a mount's spot to its cart, in the world: the one its view measured from the prefab's
            // geometry (HitchDirWorld, a mount with cart parts or a free cart alike), else the side the cart is drawn on
            // for this facing (the cart trails the mount: the self-test "hitch and unhitch" checks the sign).
            internal static Vector3 HitchDirFor(Instance i, float facingX)
            {
                Vector3 d = i != null ? i.HitchDirWorld : Vector3.zero;
                return d != Vector3.zero ? d : Vector3.right * (facingX >= 0f ? -1f : 1f);
            }

            internal Vector3 CartPoint()
            {
                if (cartBodyPart != null && cartBodyPart.T != null && cartBodyPart.T)
                {
                    Vector3 w = cartBodyPart.T.parent.TransformPoint(cartBodyPart.Sample);
                    return new Vector3(w.x, Position.y, w.z);
                }
                return Position;
            }

            // Where the interaction hint stands: the prefab's own BubblePoint (the point the game puts its donkey's
            // bubbles at); a free cart's is over its cart body, since its donkey is not there.
            internal Vector3 HintPoint()
            {
                if (HasDonkey && donkey != null && donkey)
                {
                    // Only while it is in this view: views are pooled (Tiers, ViewPool), and a parked view handed to another
                    // donkey kept this one's label over that donkey (found in game 2026-10-05: "[E] Ride RSK" over a panel
                    // donkey).
                    if (bubblePoint == null || !bubblePoint || !bubblePoint.IsChildOf(donkey.transform))
                    {
                        bubblePoint = null;
                        foreach (Transform t in donkey.GetComponentsInChildren<Transform>(includeInactive: true))
                        {
                            if (t.name == "BubblePoint")
                            {
                                bubblePoint = t;
                                break;
                            }
                        }
                    }
                    if (bubblePoint != null)
                    {
                        return bubblePoint.position;
                    }
                }
                return CartPoint() + Vector3.up * 1.3f;
            }

            private Transform bubblePoint;

            // BodyPoint reads the body drawn (else its root: no view, or a new view not prepared yet).
            internal bool BodyDrawn => bodySprite != null && bodySprite;

            // Where the keeper's reach is measured to: the donkey's body (a free cart: where its donkey's body would be).
            internal Vector3 BodyPoint()
            {
                if (bodySprite != null && bodySprite)
                {
                    Vector3 b = bodySprite.position;
                    return new Vector3(b.x, Position.y, b.z);
                }
                return Position;
            }
        }
    }
}
