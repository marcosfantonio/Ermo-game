using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ermo
{
    // Loads one additive destination on demand; the same player, camera,
    // capture/history and output/UI survive the crossing. No loading screen,
    // second player or fade.
    [DefaultExecutionOrder(40)]
    public sealed class WaterPassage : MonoBehaviour
    {
        public enum PassageState { Exploring, Climbing, Diving, Emerging, Soaking, WaterWorld }
        public PassageState State { get; private set; }
        public float Immersion { get; private set; }
        public WaterImmersionEffects Effects { get; private set; }
        public bool InWaterWorld => State == PassageState.WaterWorld || State == PassageState.Emerging;
        private static AsyncOperation preload;
        private FirstPersonWalker walker;
        private GameObject sourceEnvironment;
        private WorldSettings worldSettings;
        private Scene sourceScene;
        private bool sourceReleased;
        private bool waterLoadStarted;
        private WaterTowerAccess ladder, candidate;
        private PoolLadderAccess poolLadder, poolCandidate;
        private CisternAccess cisternCandidate;
        private BalnearioSeat seatCandidate;
        private BalnearioRadio radioCandidate;
        private bool cisternApproach;
        private Vector3 cisternApproachStart, cisternSinkTarget;
        private float cisternApproachPitch, cisternSinkDuration, cisternWaterY;
        private bool cisternDive, cisternEnteredWater;
        private Vector3 soakStart, soakDeep, soakExit, soakExitStart, soakOpening;
        private float soakStartPitch, soakExitPitch;
        private bool soakLeaving, soakHoldSet;
        private AudioLowPassFilter breezeFilter;
        private PassageState stateAfterClimb = PassageState.Exploring;
        private float climbHeight, elapsed, entryPitch, sourceYaw;
        private Vector3 entryPosition, deepPosition, destinationDeep;
        private Vector3 previousWaterPosition;
        private float climbStepDistance;
        private float poolStepFrom, poolStepTo, poolStepElapsed, poolStepDuration, poolStepPause;
        private bool poolStepActive;
        private readonly StepCadence waterCadence = new StepCadence();
        private readonly System.Collections.Generic.List<Vector2Int> nearbyCells = new System.Collections.Generic.List<Vector2Int>();
        private float cisternLensAmount, cisternSkyAmount;
        private Light cisternBaseSun;
        private float cisternBaseSunIntensity, cisternBaseFogDensity;
        private Color cisternBaseSunColor, cisternBaseFogColor, cisternBaseHazeColor;
        private Vector4 cisternBaseDistanceFog;
        private bool cisternAtmosphereCaptured;
        private GUIStyle prompt;
        private Vector3 previousHead;
        private float radioAudibilityTimer;
        private bool mantling;
        private bool jumpingToWaterWorld;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetPreload() => preload = null;

        public void Initialize(FirstPersonWalker player, GameObject source, WorldSettings settings)
        {
            walker = player; sourceEnvironment = source; worldSettings = settings;
            sourceScene = source != null ? source.scene : default;
            Effects = gameObject.AddComponent<WaterImmersionEffects>(); Effects.Initialize(settings);
            var rural = player.GetComponent<RuralAudio>();
            if (rural != null && rural.Breeze != null)
                breezeFilter = rural.Breeze.GetComponent<AudioLowPassFilter>();
            previousHead = player.View.transform.position;
            previousWaterPosition = player.transform.position;
            CaptureCisternAtmosphere();
            // The Balneário is no longer preloaded with the Sítios. It is only
            // requested when the player actually jumps into a water tower.
        }

        // Loads the water phase on first use. The dive routine keeps the
        // player under the surface until the destination is ready, so there
        // is never a loading screen or a teleport into missing colliders.
        private void EnsureWaterLoaded()
        {
            if (waterLoadStarted || worldSettings == null) return;
            waterLoadStarted = true;
            WaterWorld.RequestSeed(worldSettings.seed, worldSettings.waterfallClip);
            if (WaterWorld.Instance == null && (preload == null || preload.isDone))
                preload = SceneManager.LoadSceneAsync(WaterWorld.ScenePath, LoadSceneMode.Additive);
        }

        // The rural phase is not kept alive behind the water phase. The player
        // rig already lives in the destination scene at this point.
        private void ReleaseSourceScene()
        {
            if (sourceReleased) return;
            sourceReleased = true;
            if (!sourceScene.IsValid() || !sourceScene.isLoaded) return;
            if (sourceScene == gameObject.scene) return;
            SceneManager.UnloadSceneAsync(sourceScene);
        }

        private void Update()
        {
            if (walker == null) return;
            Effects.Tick(Immersion,walker.MenuOpen,Time.deltaTime);
            if (walker.MenuOpen || walker.WakingUp || !walker.enabled)
            {
                previousWaterPosition = walker.transform.position;
                waterCadence.Reset();
                Effects.StopWaterWalking();
                return;
            }
            foreach (var access in CisternAccess.Live) access.Tick(Time.deltaTime,walker);
            TickCisternAmbience();
            TickCisternLens();
            if (walker.Driving)
            {
                poolCandidate = null; candidate = null; cisternCandidate = null;
                seatCandidate = null; radioCandidate = null;
                previousWaterPosition = walker.transform.position;
                waterCadence.Reset();
                Effects.StopWaterWalking();
                return;
            }
            if (State == PassageState.Climbing) { Effects.StopWaterWalking(); TickLadder(); return; }
            if (State == PassageState.Diving || State == PassageState.Emerging || State == PassageState.Soaking)
            { Effects.StopWaterWalking(); TickCrossing(); return; }
            if (State == PassageState.WaterWorld)
            {
                radioAudibilityTimer -= Time.deltaTime;
                if (radioAudibilityTimer <= 0f)
                {
                    radioAudibilityTimer = .25f;
                    BalnearioRadio.TickNearby(walker.transform.position);
                }
                candidate = null; seatCandidate = null; radioCandidate = null;
                if (walker.Seated)
                {
                    if (GameInput.InteractPressed()) walker.EndSeated();
                    TickWaterSteps(); return;
                }
                if (!walker.TraversalActive)
                {
                    poolCandidate = NearPoolLadder(walker.transform.position);
                    if (poolCandidate != null && GameInput.InteractPressed())
                    {
                        Effects.StopWaterWalking();
                        AttachPoolLadder(poolCandidate); return;
                    }
                    FindFurnitureCandidate();
                    if ((seatCandidate != null || radioCandidate != null) && GameInput.InteractPressed())
                    {
                        Effects.StopWaterWalking();
                        if (radioCandidate != null) { radioCandidate.Toggle(); return; }
                        if (seatCandidate != null &&
                            walker.BeginSeated(seatCandidate.transform.position,seatCandidate.FacingYaw,seatCandidate.EyeHeight))
                            return;
                    }
                }
                if (!walker.TraversalActive && WaterWorld.Instance != null)
                    SetSlideImmersion(WaterWorld.Instance.IsWater(walker.View.transform.position));
                TickWaterSteps(); return;
            }
            poolCandidate = null;
            candidate = null;
            cisternCandidate = null;
            foreach (var access in CisternAccess.Live)
                if (access.NearHatch(walker.transform.position)) { cisternCandidate = access; break; }
            if (cisternCandidate != null && GameInput.InteractPressed())
            {
                if (!cisternCandidate.IsOpen && !cisternCandidate.IsOpening && !cisternCandidate.IsClosing)
                {
                    cisternCandidate.Open();
                    return;
                }
                if (cisternCandidate.IsOpen && !cisternCandidate.IsClosing)
                {
                    Vector3 head = walker.View.transform.position-cisternCandidate.OpeningCenter;
                    bool insideOpening = Mathf.Abs(head.x) < .9f && Mathf.Abs(head.z) < .9f &&
                        head.y < .9f && head.y > -1.6f;
                    if (!insideOpening) { cisternCandidate.Close(); return; }
                }
            }
            if (cisternCandidate != null && (cisternCandidate.IsOpen || cisternCandidate.IsOpening) &&
                !cisternCandidate.IsClosing && walker.VerticalSpeed < -.5f)
            {
                Vector3 head = walker.View.transform.position-cisternCandidate.OpeningCenter;
                if (head.y < .45f && head.y > -1.5f && new Vector2(head.x,head.z).magnitude < .8f)
                {
                    if (cisternCandidate.Special) BeginCisternDive(cisternCandidate);
                    else BeginCisternSoak(cisternCandidate);
                    return;
                }
            }
            foreach (var tower in WaterTowerAccess.Live)
            {
                if (tower.NearLadder(walker.transform.position)) candidate = tower;
                if (tower.ContainsHead(walker.View.transform.position) && previousHead.y > tower.SurfaceCenter.y && walker.VerticalSpeed < 0)
                {
                    BeginDive(tower); return;
                }
            }
            if (candidate != null && GameInput.InteractPressed())
                AttachLadder(candidate);
        }

        public void JumpToWaterWorld()
        {
            if (State == PassageState.WaterWorld || State == PassageState.Emerging || jumpingToWaterWorld || walker == null) return;
            if (MultiplayerSession.IsBlockedByActiveNetwork)
            {
                if (MultiplayerSession.IsClient)
                {
                    MultiplayerSession.RequestAction("water");
                    return;
                }
                MultiplayerSession.BroadcastAction("water");
            }
            JumpToWaterWorldLocal();
        }

        private void JumpToWaterWorldLocal()
        {
            if (State == PassageState.WaterWorld || State == PassageState.Emerging || jumpingToWaterWorld || walker == null) return;
            EnsureWaterLoaded();
            StartCoroutine(JumpToWaterWorldRoutine());
        }

        public void EnterWaterWorldFromNetwork()
        {
            if (State == PassageState.WaterWorld || State == PassageState.Emerging ||
                State == PassageState.Diving || jumpingToWaterWorld || walker == null) return;
            JumpToWaterWorldLocal();
        }

        private void NotifyWaterDive()
        {
            if (!MultiplayerSession.IsBlockedByActiveNetwork) return;
            if (MultiplayerSession.IsHost) MultiplayerSession.BroadcastAction("water");
            else MultiplayerSession.RequestAction("water");
        }

        // Used when Balneário itself is the phase loaded from "Carregar": there
        // is no additive crossing to move the rig into the water world state.
        public void BeginInWaterWorld()
        {
            if (walker == null) return;
            State = PassageState.WaterWorld;
            Immersion = 0f;
            previousWaterPosition = walker.transform.position;
            waterCadence.Reset();
            if (Effects != null) Effects.StopWaterWalking();
        }

        private System.Collections.IEnumerator JumpToWaterWorldRoutine()
        {
            jumpingToWaterWorld = true;
            float waited = 0f;
            while (WaterWorld.Instance == null && waited < 15f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            if (WaterWorld.Instance == null)
            {
                Debug.LogError("Não foi possível carregar o Balneário para a troca de fase.");
                jumpingToWaterWorld = false;
                yield break;
            }

            var destination = WaterWorld.Instance;
            transform.SetParent(null, true);
            SceneManager.MoveGameObjectToScene(gameObject, destination.gameObject.scene);
            if (sourceEnvironment != null) sourceEnvironment.SetActive(false);
            SceneManager.SetActiveScene(destination.gameObject.scene);
            ResetCisternLens();
            destination.ActivateEnvironment();
            destination.Follow(walker.transform);
            var rural = walker.GetComponent<RuralAudio>();
            if (rural != null) rural.EnterWaterWorld();
            walker.SetSlidePose(destination.Arrival, 0f, -3f, 1.65f);
            State = PassageState.WaterWorld;
            Immersion = 0f;
            previousWaterPosition = walker.transform.position;
            waterCadence.Reset();
            Effects.StopWaterWalking();
            Physics.SyncTransforms();
            ReleaseSourceScene();
            jumpingToWaterWorld = false;
        }

        private void TickWaterSteps()
        {
            if (walker.TraversalActive || walker.Driving)
            {
                previousWaterPosition = walker.transform.position;
                waterCadence.Reset(); Effects.StopWaterWalking(); return;
            }
            // Swimming under the surface should not play walking splashes.
            if (walker.HeadUnderwater)
            {
                previousWaterPosition = walker.transform.position;
                waterCadence.Reset(); Effects.StopWaterWalking(); return;
            }
            Vector3 position = walker.transform.position;
            float distance = Vector2.Distance(new Vector2(position.x,position.z),
                new Vector2(previousWaterPosition.x,previousWaterPosition.z));
            previousWaterPosition = position;
            if (WaterWorld.Instance == null || !WaterWorld.Instance.IsWater(position))
            { waterCadence.Reset(); Effects.StopWaterWalking(); return; }
            if (!walker.Grounded || !StepCadence.IsMoving(distance,Time.deltaTime))
            {
                waterCadence.Reset();
                Effects.StopWaterWalking();
                return;
            }
            if (!waterCadence.Advance(distance,walker.Grounded,walker.MenuOpen,walker.IsRunning)) return;
            Effects.PlayWaterStep(walker.IsRunning);
        }

        public void SetSlideImmersion(bool submerged)
        {
            if (submerged && Immersion < .5f) Effects.Enter();
            if (!submerged && Immersion >= .5f) Effects.Emerge();
            Immersion = submerged ? 1 : 0;
        }

        private void LateUpdate() { if (walker != null) previousHead = walker.View.transform.position; }

        private PoolLadderAccess NearPoolLadder(Vector3 position)
        {
            var world = WaterWorld.Instance;
            if (world != null)
            {
                world.NearbyCells(position,1.8f,nearbyCells);
                for (int i = 0; i < nearbyCells.Count; i++)
                {
                    var list = PoolLadderAccess.InCell(nearbyCells[i]);
                    if (list == null) continue;
                    for (int j = 0; j < list.Count; j++)
                        if (list[j] != null && list[j].NearLadder(position)) return list[j];
                }
                return null;
            }
            foreach (var access in PoolLadderAccess.Live)
                if (access.NearLadder(position)) return access;
            return null;
        }

        private void FindFurnitureCandidate()
        {
            Vector3 probe = walker.transform.position + Vector3.up * 1.0f;
            Vector3 eye = walker.View.transform.position;
            Vector3 forward = walker.View.transform.forward;
            float best = float.MaxValue;
            var world = WaterWorld.Instance;
            if (world != null)
            {
                world.NearbyCells(walker.transform.position,2f,nearbyCells);
                for (int i = 0; i < nearbyCells.Count; i++)
                {
                    var seats = BalnearioSeat.InCell(nearbyCells[i]);
                    if (seats != null) for (int j = 0; j < seats.Count; j++)
                        ConsiderSeat(seats[j],probe,eye,forward,ref best);
                    var radios = BalnearioRadio.InCell(nearbyCells[i]);
                    if (radios != null) for (int j = 0; j < radios.Count; j++)
                        ConsiderRadio(radios[j],probe,eye,forward,ref best);
                }
                return;
            }
            foreach (var seat in BalnearioSeat.Live) ConsiderSeat(seat,probe,eye,forward,ref best);
            foreach (var radio in BalnearioRadio.Live) ConsiderRadio(radio,probe,eye,forward,ref best);
        }

        private void ConsiderSeat(BalnearioSeat seat, Vector3 probe, Vector3 eye, Vector3 forward, ref float best)
        {
            if (seat == null) return;
            Vector3 point = seat.InteractionPoint;
            Vector3 delta = point-probe;
            float sqr = delta.sqrMagnitude;
            if (sqr > 1.45f*1.45f) return;
            float distance = Mathf.Sqrt(sqr);
            Vector3 toTarget = point-eye;
            float aim = toTarget.sqrMagnitude > .0001f ? Vector3.Dot(forward,toTarget.normalized) : 0f;
            float score = distance - Mathf.Max(0f,aim) * .25f;
            if (score >= best) return;
            best = score; seatCandidate = seat; radioCandidate = null;
        }

        private void ConsiderRadio(BalnearioRadio radio, Vector3 probe, Vector3 eye, Vector3 forward, ref float best)
        {
            if (radio == null) return;
            Vector3 point = radio.InteractionPoint;
            Vector3 delta = point-probe;
            float sqr = delta.sqrMagnitude;
            if (sqr > 1.7f*1.7f) return;
            float distance = Mathf.Sqrt(sqr);
            Vector3 toTarget = point-eye;
            float aim = toTarget.sqrMagnitude > .0001f ? Vector3.Dot(forward,toTarget.normalized) : 0f;
            float score = distance - Mathf.Max(0f,aim) * .25f;
            if (score >= best) return;
            best = score; radioCandidate = radio; seatCandidate = null;
        }

        public bool AttachLadder(WaterTowerAccess tower)
        {
            if (tower == null || !tower.NearLadder(walker.transform.position) || !walker.BeginTraversal(false)) return false;
            ladder = tower; poolLadder = null; State = PassageState.Climbing;
            stateAfterClimb = PassageState.Exploring;
            mantling = false; climbStepDistance = 0;
            climbHeight = Mathf.Clamp(tower.transform.InverseTransformPoint(walker.transform.position).y,.05f,WaterTowerAccess.RimHeight);
            return true;
        }

        public bool AttachPoolLadder(PoolLadderAccess access)
        {
            if (access == null || !access.NearLadder(walker.transform.position) || !walker.BeginTraversal(false)) return false;
            poolLadder = access; ladder = null; State = PassageState.Climbing;
            stateAfterClimb = PassageState.WaterWorld;
            SetSlideImmersion(false);
            mantling = false; climbStepDistance = 0;
            poolStepActive = false; poolStepPause = 0;
            climbHeight = Mathf.Clamp(access.transform.InverseTransformPoint(walker.transform.position).y,.05f,access.RimHeight);
            return true;
        }

        private void ReleaseLadder(bool jump = false)
        {
            walker.EndTraversal(jump); State = stateAfterClimb;
            ladder = null; poolLadder = null; poolCandidate = null;
            mantling = false; poolStepActive = false; poolStepPause = 0;
        }

        private bool OnLadder => ladder != null || poolLadder != null;
        private Transform LadderTransform => ladder != null ? ladder.transform : poolLadder.transform;
        private float LadderRim => ladder != null ? WaterTowerAccess.RimHeight : poolLadder.RimHeight;
        private Vector3 LadderPoint(float height) => ladder != null ? ladder.LadderPoint(height) : poolLadder.LadderPoint(height);
        private Vector3 LadderTop => ladder != null ? ladder.TopLanding : poolLadder.TopLanding;

        private void TickLadder()
        {
            if (!OnLadder) { walker.EndTraversal(); State = stateAfterClimb; return; }
            if (!GameInput.HasAnyDevice()) return;
            Vector2 move = GameInput.Move();
            if (poolLadder != null)
            {
                // E/X grips and climbs the treaded pool ladder; Space/A releases.
                if (GameInput.JumpPressed()) { ReleaseLadder(true); return; }
                float poolInput = Mathf.Abs(move.y) > .1f ? move.y : (GameInput.InteractHeld() ? 1f : 0f);
                AdvanceClimb(poolInput,Time.deltaTime);
                return;
            }
            bool interact = GameInput.InteractPressed();
            bool jump = GameInput.JumpPressed();
            if (interact || jump)
            {
                ReleaseLadder(jump);
                return;
            }
            AdvanceClimb(move.y,Time.deltaTime);
        }

        public void AdvanceClimb(float input, float dt)
        {
            if (State != PassageState.Climbing || !OnLadder) return;
            if (poolLadder != null) { AdvanceTreadedClimb(input,dt); return; }
            float previousHeight = climbHeight;
            climbHeight = Mathf.Clamp(climbHeight+input*2.4f*dt/LadderTransform.lossyScale.y,.05f,LadderRim+.18f);
            if (!mantling && input != 0)
            {
                climbStepDistance += Mathf.Abs(climbHeight-previousHeight)*LadderTransform.lossyScale.y;
                if (climbStepDistance >= .55f)
                {
                    climbStepDistance %= .55f;
                    Effects?.PlayLadderStep();
                }
            }
            Vector3 target = mantling ? LadderTop : LadderPoint(climbHeight);
            walker.MoveOnLadder(Vector3.ClampMagnitude(target-walker.transform.position,dt*6));
            if (mantling && Vector3.Distance(walker.transform.position,target) < .06f)
            {
                ReleaseLadder();
            }
            else if (!mantling && input > 0 && climbHeight >= LadderRim+.17f && Vector3.Distance(walker.transform.position,target) < .08f)
                mantling = true;
            else if (input < 0 && climbHeight <= .06f)
            {
                ReleaseLadder();
            }
        }

        private void AdvanceTreadedClimb(float input, float dt)
        {
            if (mantling)
            {
                walker.MoveOnLadder(Vector3.ClampMagnitude(LadderTop-walker.transform.position,dt*6));
                if (Vector3.Distance(walker.transform.position,LadderTop) < .06f) ReleaseLadder();
                return;
            }
            if (poolStepActive)
            {
                poolStepElapsed += dt;
                float t = Mathf.Clamp01(poolStepElapsed/poolStepDuration);
                climbHeight = Mathf.Lerp(poolStepFrom,poolStepTo,t*t*(3-2*t));
                walker.MoveOnLadder(Vector3.ClampMagnitude(LadderPoint(climbHeight)-walker.transform.position,dt*6));
                if (t < 1) return;
                poolStepActive = false;
                poolStepPause = .10f;
                Effects?.PlayLadderStep();
                return;
            }
            if (poolStepPause > 0) { poolStepPause -= dt; if (input != 0) return; }
            if (input > 0)
            {
                if (poolLadder.TryNextStep(climbHeight,true,out float next)) BeginPoolStep(next);
                else mantling = true; // no higher tread: pull up over the coping
            }
            else if (input < 0)
            {
                if (poolLadder.TryNextStep(climbHeight,false,out float next)) BeginPoolStep(next);
                else ReleaseLadder();
            }
        }

        private void BeginPoolStep(float next)
        {
            poolStepFrom = climbHeight; poolStepTo = next;
            poolStepElapsed = 0;
            // Slow, deliberate tread-to-tread motion; long first reaches still
            // resolve in under half a second.
            poolStepDuration = Mathf.Clamp(Mathf.Abs(next-climbHeight)/1.15f,.16f,.55f);
            poolStepActive = true;
        }

        public bool BeginDive(WaterTowerAccess tower)
        {
            if (State != PassageState.Exploring || tower == null || !walker.BeginTraversal(true)) return false;
            NotifyWaterDive();
            // Jumping into the tower water is the only trigger for the load.
            EnsureWaterLoaded();
            ladder = tower; candidate = null; elapsed = 0; State = PassageState.Diving;
            cisternDive = false;
            entryPosition = walker.transform.position; entryPitch = walker.LookPitch; sourceYaw = walker.transform.eulerAngles.y;
            // The lower water is a second, real mesh surface. End the source-side
            // dive just beneath it, then emerge upward through the destination sea.
            deepPosition = entryPosition;
            deepPosition.y = tower.BottomSurfaceCenter.y-1.72f*tower.transform.lossyScale.y;
            Immersion = .85f; Effects.Enter();
            return true;
        }

        public bool BeginCisternDive(CisternAccess access)
        {
            if (State != PassageState.Exploring || access == null || !access.Special || !(access.IsOpen || access.IsOpening) || !walker.BeginTraversal(true)) return false;
            NotifyWaterDive();
            EnsureWaterLoaded();
            ladder = null; candidate = null; cisternCandidate = null;
            State = PassageState.Diving; elapsed = 0; cisternApproach = true;
            cisternDive = true; cisternEnteredWater = false;
            cisternApproachStart = walker.transform.position;
            cisternApproachPitch = walker.LookPitch;
            cisternWaterY = access.WaterSurfaceY;
            // Align with the opening without ever lifting the player back up:
            // if they already dropped below the hatch, start from that height.
            Vector3 entry = access.EntryPoint;
            cisternSinkTarget = new Vector3(entry.x,Mathf.Min(cisternApproachStart.y,entry.y),entry.z);
            cisternSinkDuration = Mathf.Clamp(Vector3.Distance(cisternApproachStart,cisternSinkTarget)/3f,.16f,.70f);
            entryPosition = cisternSinkTarget;
            // Positive pitch looks down in this walker; the dive starts by
            // looking straight into the impossible shaft.
            entryPitch = 58f;
            deepPosition = access.DeepPoint;
            Vector3 facing = access.OpeningCenter-walker.transform.position; facing.y = 0;
            if (facing.sqrMagnitude > .01f)
                sourceYaw = Quaternion.LookRotation(facing).eulerAngles.y;
            else sourceYaw = walker.transform.eulerAngles.y;
            walker.transform.rotation = Quaternion.Euler(0,sourceYaw,0);
            return true;
        }

        // Ordinary cisterns are just water: the player goes in, stays treading
        // at the surface and climbs out with E whenever they choose.
        public bool BeginCisternSoak(CisternAccess access)
        {
            if (State != PassageState.Exploring || access == null || access.Special || !(access.IsOpen || access.IsOpening) || !walker.BeginTraversal(false)) return false;
            ladder = null; candidate = null; cisternCandidate = null;
            State = PassageState.Soaking; elapsed = 0; Immersion = 0;
            soakStart = walker.transform.position;
            soakStartPitch = walker.LookPitch;
            soakDeep = access.TreadPoint;
            soakOpening = access.OpeningCenter;
            // Return beside the cistern, not over the open hatch, so the player
            // does not fall straight back into the water.
            Vector3 outward = soakStart-access.OpeningCenter; outward.y = 0;
            if (outward.sqrMagnitude < .25f) outward = access.transform.forward;
            outward.Normalize();
            soakExit = access.transform.position+outward*3.2f+Vector3.up*.2f;
            soakLeaving = soakHoldSet = false;
            Vector3 facing = access.OpeningCenter-walker.transform.position; facing.y = 0;
            if (facing.sqrMagnitude > .01f)
                sourceYaw = Quaternion.LookRotation(facing).eulerAngles.y;
            else sourceYaw = walker.transform.eulerAngles.y;
            walker.transform.rotation = Quaternion.Euler(0,sourceYaw,0);
            Effects.SplashIn();
            return true;
        }

        private void TickCisternAmbience()
        {
            if (breezeFilter == null) return;
            float closeness = 0f;
            if (State == PassageState.Exploring)
                foreach (var access in CisternAccess.Live)
                    if (access.Special)
                        closeness = Mathf.Max(closeness,access.Closeness(walker.View.transform.position));
            // Only the impossible passage takes the breeze's highs away in the
            // last few metres. Ordinary cisterns leave the meadow untouched.
            float target = Mathf.Lerp(4200f,600f,closeness*closeness);
            breezeFilter.cutoffFrequency = Mathf.MoveTowards(breezeFilter.cutoffFrequency,target,Time.deltaTime*6000f);
        }

        private void CaptureCisternAtmosphere()
        {
            cisternBaseSun = RenderSettings.sun;
            if (cisternBaseSun != null)
            {
                cisternBaseSunIntensity = cisternBaseSun.intensity;
                cisternBaseSunColor = cisternBaseSun.color;
            }
            cisternBaseFogDensity = RenderSettings.fogDensity;
            cisternBaseFogColor = RenderSettings.fogColor;
            cisternBaseHazeColor = Shader.GetGlobalColor("_ErmoHazeColor");
            cisternBaseDistanceFog = Shader.GetGlobalVector("_ErmoDistanceFog");
            cisternAtmosphereCaptured = true;
        }

        // Proximity to the passage bends the camera lens and gradually clears
        // the sky. No extra glow meshes or lights: the world itself changes.
        private void TickCisternLens()
        {
            if (!cisternAtmosphereCaptured || walker == null) return;
            if (State == PassageState.WaterWorld || State == PassageState.Emerging || sourceReleased)
            {
                cisternLensAmount = Mathf.MoveTowards(cisternLensAmount,0,Time.deltaTime*3f);
                cisternSkyAmount = Mathf.MoveTowards(cisternSkyAmount,0,Time.deltaTime*2f);
                Shader.SetGlobalFloat("_ErmoLensAmount",cisternLensAmount);
                Shader.SetGlobalFloat("_ErmoCisternSun",cisternSkyAmount);
                return;
            }
            float nearest = float.MaxValue;
            Vector3 opening = Vector3.zero;
            bool found = false;
            foreach (var access in CisternAccess.Live)
            {
                if (!access.Special) continue;
                float distance = Vector3.Distance(walker.View.transform.position,access.OpeningCenter);
                if (distance >= nearest) continue;
                nearest = distance; opening = access.OpeningCenter; found = true;
            }
            float target = found ? Mathf.Clamp01(1-Mathf.InverseLerp(4f,18f,nearest)) : 0f;
            float sx = .5f, sy = .5f;
            if (found)
            {
                Vector3 viewport = walker.View.WorldToViewportPoint(opening);
                if (viewport.z > 0) { sx = Mathf.Clamp01(viewport.x); sy = Mathf.Clamp01(viewport.y); }
                else target *= .35f;
            }
            cisternLensAmount = Mathf.MoveTowards(cisternLensAmount,target,Time.deltaTime*2.2f);
            cisternSkyAmount = Mathf.MoveTowards(cisternSkyAmount,target,Time.deltaTime*1.4f);
            Shader.SetGlobalFloat("_ErmoLensAmount",cisternLensAmount);
            Shader.SetGlobalVector("_ErmoLensCenter",new Vector4(sx,sy,0,0));
            Shader.SetGlobalFloat("_ErmoCisternSun",cisternSkyAmount);
            ApplyCisternSunnyAtmosphere(cisternSkyAmount);
        }

        private void ApplyCisternSunnyAtmosphere(float amount)
        {
            if (cisternBaseSun != null)
            {
                cisternBaseSun.intensity = Mathf.Lerp(cisternBaseSunIntensity,cisternBaseSunIntensity*1.45f,amount);
                cisternBaseSun.color = Color.Lerp(cisternBaseSunColor,new Color(1f,.93f,.80f),amount);
            }
            RenderSettings.fogDensity = Mathf.Lerp(cisternBaseFogDensity,cisternBaseFogDensity*.55f,amount);
            RenderSettings.fogColor = Color.Lerp(cisternBaseFogColor,new Color(.92f,.80f,.64f),amount);
            Color haze = Color.Lerp(cisternBaseHazeColor,new Color(.95f,.83f,.68f).linear,amount);
            Shader.SetGlobalColor("_ErmoHazeColor",haze);
            Vector4 fog = cisternBaseDistanceFog;
            fog.x = Mathf.Lerp(cisternBaseDistanceFog.x,cisternBaseDistanceFog.x*.55f,amount);
            Shader.SetGlobalVector("_ErmoDistanceFog",fog);
        }

        private void ResetCisternLens()
        {
            cisternLensAmount = cisternSkyAmount = 0f;
            Shader.SetGlobalFloat("_ErmoLensAmount",0f);
            Shader.SetGlobalFloat("_ErmoCisternSun",0f);
            if (cisternAtmosphereCaptured) ApplyCisternSunnyAtmosphere(0f);
        }

        private void TickCrossing()
        {
            elapsed += Time.deltaTime;
            if (State == PassageState.Soaking) { TickSoak(); return; }
            if (State == PassageState.Diving)
            {
                if (cisternApproach)
                {
                    float approach = cisternSinkDuration > .001f
                        ? Mathf.Clamp01(elapsed/cisternSinkDuration) : 1f;
                    float blend = approach*approach*(3-2*approach);
                    Vector3 sink = Vector3.Lerp(cisternApproachStart,cisternSinkTarget,blend);
                    walker.SetTraversalPose(sink,Mathf.Lerp(cisternApproachPitch,entryPitch,blend),0);
                    UpdateCisternImmersion(sink.y);
                    if (approach >= 1f)
                    {
                        cisternApproach = false; elapsed = 0;
                        entryPosition = cisternSinkTarget;
                    }
                    return;
                }
                float t = Mathf.Clamp01(elapsed/1.2f), ease = t*t*(3-2*t);
                // First half is an ordinary fall through water; over the second
                // half the body/camera turn over as gravity changes sides.
                float inversion = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.48f,1,t));
                Vector3 dive = Vector3.Lerp(entryPosition,deepPosition,ease);
                walker.SetTraversalPose(dive,
                    Mathf.Lerp(entryPitch,-entryPitch,inversion),180*inversion);
                if (cisternDive) UpdateCisternImmersion(dive.y);
                else Immersion = Mathf.Lerp(.85f,1,Mathf.SmoothStep(0,1,t));
                // If loading is slower than the physical dive, hold under water,
                // never show a loading screen or teleport into missing colliders.
                if (t >= 1 && WaterWorld.Instance != null) TransferToWaterWorld();
            }
            else
            {
                float t = Mathf.Clamp01(elapsed/1.15f), ease = t*t*(3-2*t);
                Vector3 arrival = WaterWorld.Instance.Arrival;
                walker.SetTraversalPose(Vector3.Lerp(destinationDeep,arrival,ease),Mathf.Lerp(-entryPitch,-5,ease),180*(1-ease));
                float headDepth = WaterWorld.Instance.SurfaceY-walker.View.transform.position.y;
                Immersion = Mathf.SmoothStep(0,1,Mathf.Clamp01((headDepth+.08f)/1.4f));
                if (headDepth <= 0) Effects.Emerge();
                if (t >= 1)
                {
                    Immersion = 0; walker.EndTraversal(); State = PassageState.WaterWorld;
                    previousWaterPosition = walker.transform.position; waterCadence.Reset();
                }
            }
        }

        private void OnDisable()
        {
            if (Effects != null) { Effects.StopWaterWalking(); Effects.Tick(0,true,0); }
            Shader.SetGlobalFloat("_ErmoLensAmount",0f);
            Shader.SetGlobalFloat("_ErmoCisternSun",0f);
            if (!sourceReleased) ResetCisternLens();
        }

        private void TickSoak()
        {
            const float descend = .55f, rise = .42f, stepOut = .42f;
            if (!soakLeaving)
            {
                if (elapsed < descend)
                {
                    float t = Mathf.Clamp01(elapsed/descend), ease = t*t*(3-2*t);
                    walker.SetTraversalPose(Vector3.Lerp(soakStart,soakDeep,ease),
                        Mathf.Lerp(soakStartPitch,28f,ease),0);
                    return;
                }
                if (!soakHoldSet)
                {
                    // One pose only: afterwards the player may look around while
                    // the traversal keeps their body at the surface.
                    soakHoldSet = true;
                    walker.SetTraversalPose(soakDeep,28f,0);
                }
                Effects.KeepWet();
                if (GameInput.InteractPressed())
                {
                    soakLeaving = true; elapsed = 0;
                    soakExitStart = walker.transform.position;
                    soakExitPitch = walker.LookPitch;
                    Effects.SplashOut();
                }
                return;
            }

            // Rise vertically through the hatch, then step onto the apron: the
            // body never cuts through the concrete wall.
            Vector3 aboveHatch = soakOpening+Vector3.up*1.15f;
            if (elapsed < rise)
            {
                float t = Mathf.Clamp01(elapsed/rise), ease = t*t*(3-2*t);
                walker.SetTraversalPose(Vector3.Lerp(soakExitStart,aboveHatch,ease),
                    Mathf.Lerp(soakExitPitch,-4f,ease),0);
                return;
            }
            float outT = Mathf.Clamp01((elapsed-rise)/stepOut), outEase = outT*outT*(3-2*outT);
            walker.SetTraversalPose(Vector3.Lerp(aboveHatch,soakExit,outEase),
                Mathf.Lerp(-4f,soakStartPitch,outEase),0);
            if (outT < 1) return;
            walker.EndTraversal();
            State = PassageState.Exploring;
            previousWaterPosition = walker.transform.position;
            waterCadence.Reset();
            Physics.SyncTransforms();
            soakLeaving = soakHoldSet = false;
        }

        private void UpdateCisternImmersion(float feetY)
        {
            float headDepth = cisternWaterY-(feetY+1.65f);
            if (!cisternEnteredWater && headDepth > 0f)
            {
                cisternEnteredWater = true;
                Effects.Enter();
            }
            Immersion = cisternEnteredWater
                ? Mathf.SmoothStep(0,1,Mathf.Clamp01((headDepth+.08f)/1.4f)) : 0f;
        }

        private void TransferToWaterWorld()
        {
            var destination = WaterWorld.Instance;
            transform.SetParent(null,true);
            SceneManager.MoveGameObjectToScene(gameObject,destination.gameObject.scene);
            sourceEnvironment.SetActive(false);
            SceneManager.SetActiveScene(destination.gameObject.scene);
            ResetCisternLens();
            destination.ActivateEnvironment();
            destination.Follow(walker.transform);
            var rural = walker.GetComponent<RuralAudio>();
            if (rural != null) rural.EnterWaterWorld();
            destinationDeep = destination.Arrival+Vector3.down*3.45f;
            previousWaterPosition = destinationDeep;
            waterCadence.Reset();
            Effects.StopWaterWalking();
            walker.transform.rotation = Quaternion.Euler(0,sourceYaw,0);
            walker.SetTraversalPose(destinationDeep,-entryPitch,180);
            elapsed = 0; State = PassageState.Emerging;
            ReleaseSourceScene();
        }

        private void OnGUI()
        {
            if (walker == null || walker.MenuOpen) return;
            if (State == PassageState.Soaking)
            {
                if (soakLeaving) return;
                if (prompt == null) prompt = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, fontSize = 16 };
                GUI.Box(new Rect((Screen.width-430)*.5f,Screen.height*.78f,430,36),
                    $"{GameInput.InteractPrompt} — sair da cisterna",prompt);
                return;
            }
            if (cisternCandidate != null && !cisternCandidate.IsOpening && !cisternCandidate.IsClosing)
            {
                Vector3 head = walker.View.transform.position-cisternCandidate.OpeningCenter;
                bool insideOpening = Mathf.Abs(head.x) < .9f && Mathf.Abs(head.z) < .9f &&
                    head.y < .9f && head.y > -1.6f;
                if (cisternCandidate.IsOpen && insideOpening) return;
                if (prompt == null) prompt = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, fontSize = 16 };
                string action = cisternCandidate.IsOpen ? "fechar tampa da cisterna" : "abrir tampa da cisterna";
                GUI.Box(new Rect((Screen.width-430)*.5f,Screen.height*.78f,430,36),
                    $"[{GameInput.InteractPrompt}] {action}",prompt);
                return;
            }
            if (State == PassageState.WaterWorld)
            {
                if (walker.Seated)
                {
                    if (prompt == null) prompt = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, fontSize = 16 };
                    GUI.Box(new Rect((Screen.width-430)*.5f,Screen.height*.78f,430,36),
                        $"[{GameInput.InteractPrompt}] levantar",prompt);
                    return;
                }
                if (radioCandidate != null)
                {
                    if (prompt == null) prompt = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, fontSize = 16 };
                    string action = radioCandidate.IsOn ? "desligar o rádio" : "ligar o rádio";
                    GUI.Box(new Rect((Screen.width-430)*.5f,Screen.height*.78f,430,36),
                        $"[{GameInput.InteractPrompt}] {action}",prompt);
                    return;
                }
                if (seatCandidate != null)
                {
                    if (prompt == null) prompt = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, fontSize = 16 };
                    GUI.Box(new Rect((Screen.width-430)*.5f,Screen.height*.78f,430,36),
                        $"[{GameInput.InteractPrompt}] sentar",prompt);
                    return;
                }
            }
            if (candidate == null && poolCandidate == null && State != PassageState.Climbing) return;
            if (prompt == null) prompt = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, fontSize = 16 };
            string text = State == PassageState.Climbing
                ? (poolLadder != null
                    ? $"{GameInput.InteractPrompt} / {GameInput.ClimbUpPrompt} — subir degrau • {GameInput.ClimbDownPrompt} — descer • {GameInput.JumpPrompt} — soltar"
                    : $"{GameInput.ClimbUpPrompt} / {GameInput.ClimbDownPrompt} subir e descer • {GameInput.InteractPrompt} soltar • {GameInput.JumpPrompt} saltar")
                : poolCandidate != null
                    ? $"{GameInput.InteractPrompt} — subir pela escada da piscina"
                    : $"{GameInput.InteractPrompt} — usar escada";
            GUI.Box(new Rect((Screen.width-430)*.5f,Screen.height*.78f,430,36),text,prompt);
        }
    }
}
