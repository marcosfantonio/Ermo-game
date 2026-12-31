using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ermo
{
    // The Balneário does not fade into a loading screen: the player wakes in
    // a large dark room, far from the freezer door. He walks across the water
    // to the door, opens it, falls out with the flood, and then the room
    // disappears into the real Atacarejo with the normal freezer behind him.
    public sealed class FreezerArrival : MonoBehaviour
    {
        // The normal freezer bay in the stand-alone frigorífico hall.
        public static readonly Vector3 ReplacedFreezer = new Vector3(101.45f,0f,36.2f);
        public static bool ReplacesFreezer(Vector3 layout) =>
            Mathf.Abs(layout.x-ReplacedFreezer.x)<.05f && Mathf.Abs(layout.z-ReplacedFreezer.z)<.05f;

        public static readonly Vector3 ArrivalPoint = new Vector3(101.4f,0f,36.2f);
        public const float ArrivalYaw = 270f;
        // Door plane, centred on the bay.
        static readonly Vector3 PortalPoint = new Vector3(100.98f,0f,36.2f);
        static readonly Vector3 RoomSpawn = new Vector3(9.5f,.04f,0f);
        static bool requested, dreamRoomActive;

        // While true the ordinary store grid leaves the temporary dark-room
        // footprint empty and omits the hall's display freezers inside it.
        public static bool DreamRoomActive => dreamRoomActive;

        // The Balneário vortex asks for the freezer arrival. Starting
        // Atacarejo directly (menu, validation) keeps the old vestibule.
        public static void RequestArrival() { requested = true; dreamRoomActive = true; }
        public static bool IsRequested => requested;
        public static bool ConsumeRequest()
        {
            bool value = requested; requested = false; return value;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetRequest() { requested = false; dreamRoomActive = false; }

        AtacarejoWorld world;
        FreezerPortal portal;
        FirstPersonWalker walker;
        WaterImmersionEffects effects;
        Vector3 lastWalkPosition;
        float stepDistance;
        bool inRoom;
        public bool Ready { get; private set; }
        public bool InRoomPhase => inRoom;

        public void Build(AtacarejoWorld market, FirstPersonWalker player, Vector3 arrival, float yaw)
        {
            world = market; walker = player;
            effects = walker != null ? walker.GetComponentInParent<WaterImmersionEffects>() : null;
            inRoom = true;
            transform.position = world.LayoutToWorld(PortalPoint);
            portal = gameObject.AddComponent<FreezerPortal>();
            portal.Build(world,walker,this);
            StartCoroutine(WakeInRoom(yaw));
        }

        IEnumerator WakeInRoom(float yaw)
        {
            if (walker == null) yield break;
            Vector3 point = transform.TransformPoint(RoomSpawn);
            walker.SetSlidePose(point,yaw,30f,1.12f);
            // Start the submerged sound and muffle once the market audio
            // sources exist (they are created later in the same frame).
            yield return null;
            if (effects != null) effects.Enter();
            // Let the scripted wake-up play while the black fade reveals the
            // dark room and the freezer door far away.
            while (walker.WakingUp) yield return null;
            walker.SetSlidePose(transform.TransformPoint(RoomSpawn),yaw,-3f,1.65f);
            Physics.SyncTransforms();
            lastWalkPosition = walker.transform.position;
            Ready = true;
            portal.Arm();
        }

        // Called by the portal when the player has fallen out: the room is
        // gone, the store grid returns around the bay and the normal freezer
        // takes its place.
        public void FinishRoomIllusion()
        {
            if (!inRoom) return;
            inRoom = false;
            dreamRoomActive = false;
            transform.position = world.LayoutToWorld(PortalPoint);
            transform.rotation = Quaternion.identity;
            if (world != null) world.RefreshAfterIllusion();
        }

        void Update()
        {
            if (world == null || walker == null) return;
            // The arrival room is fully submerged: drive the dive audio/visual
            // overlay while inside it, then let the wet lens fade afterward.
            float immersion = portal != null ? portal.Immersion : (inRoom ? 1f : 0f);
            if (effects != null) effects.Tick(immersion,walker.MenuOpen,Time.deltaTime);
            if (effects == null || portal == null || !inRoom) return;
            bool walking = !walker.MenuOpen && !walker.WakingUp && !walker.TraversalActive && !walker.Driving && walker.Grounded;
            Vector3 delta = walker.transform.position-lastWalkPosition;
            delta.y = 0f;
            float moved = delta.magnitude;
            if (walking && StepCadence.IsMoving(moved,Time.deltaTime))
            {
                stepDistance += moved;
                float stride = walker.IsRunning ? .95f : .72f;
                if (stepDistance >= stride)
                {
                    stepDistance = 0f;
                    effects.PlayWaterStep(walker.IsRunning);
                }
            }
            else
            {
                stepDistance = 0f;
                effects.StopWaterWalking();
            }
            lastWalkPosition = walker.transform.position;
        }

        // Survive the floating origin: the portal follows its layout address.
        void LateUpdate()
        {
            if (world == null) return;
            transform.position = world.LayoutToWorld(PortalPoint);
            transform.rotation = Quaternion.identity;
        }
    }

    // A walk-in glass-door freezer that happens to be the threshold. The leaf
    // is a real hinged mesh; the prompt uses AtacarejoUse.
    public sealed class FreezerPortal : MonoBehaviour
    {
        const float OpenAngle = 106f;
        const float OpenSpeed = 150f;
        const float PourSeconds = 3.6f;
        const float DrainSeconds = 1.5f;
        const float FallSeconds = 1.42f;
        const float HalfWidth = .51f;
        const float FloodLevel = 1.88f;

        AtacarejoWorld world;
        FirstPersonWalker walker;
        FreezerArrival arrival;
        WaterImmersionEffects effects;
        PixelDisplay display;
        Transform pivot, normalRoot, roomRoot;
        GameObject puddle, insideWater;
        ParticleSystem pourParticles, splashParticles;
        float angle, pourTime, bump;
        bool open, armed, waterReleased, exiting, escaped, pendingNetworkUse;

        public bool IsOpen => open;
        public float Immersion { get; private set; } = 1f;
        public string Prompt => open
            ? $"Aperte {GameInput.InteractPrompt} para fechar a porta do freezer"
            : $"Aperte {GameInput.InteractPrompt} para abrir a porta do freezer";
        public bool Armed => armed;
        public void Arm()
        {
            armed = true;
            if (pendingNetworkUse && !exiting)
            {
                pendingNetworkUse = false;
                UseInternal();
            }
        }
        // The arrival knocks the face against the glass.
        public void Bump() => bump = 1f;

        public void Build(AtacarejoWorld market, FirstPersonWalker player, FreezerArrival owner)
        {
            world = market; walker = player; arrival = owner;
            effects = walker != null ? walker.GetComponentInParent<WaterImmersionEffects>() : null;
            display = walker != null ? walker.GetComponentInParent<PixelDisplay>() : null;
            // The whole arrival room is underwater: full dive overlay from
            // the first revealed frame.
            Immersion = 1f;
            if (display != null) display.SetExternalImmersion(Immersion);
            Material shell, glass;
            MaterialsFromFreezer(world,out shell,out glass);
            Material liner = Tint(shell,new Color(.045f,.06f,.075f));
            Material steel = Tint(shell,new Color(.07f,.09f,.11f));
            Material floorMaterial = Tint(shell,new Color(.03f,.045f,.06f));

            // Shared front frame and hinged glass leaf.
            Part("Freezer frame top",new Vector3(-.01f,2.08f,0f),new Vector3(.13f,.15f,1.25f),steel,true);
            Part("Freezer frame left",new Vector3(-.01f,1.04f,-.565f),new Vector3(.13f,2.08f,.10f),steel,true);
            Part("Freezer frame right",new Vector3(-.01f,1.04f,.565f),new Vector3(.13f,2.08f,.10f),steel,true);
            Part("Freezer threshold",new Vector3(-.01f,.025f,0f),new Vector3(.15f,.05f,1.04f),steel,true);

            // Normal dry walk-in model, hidden while the dark room is active.
            var normalObject = new GameObject("Normal freezer model");
            normalRoot = normalObject.transform;
            normalRoot.SetParent(transform,false);
            Transform normal = normalRoot;
            PartAt(normal,"Freezer side left",new Vector3(.61f,1.09f,-.575f),new Vector3(1.34f,2.18f,.10f),steel,true);
            PartAt(normal,"Freezer side right",new Vector3(.61f,1.09f,.575f),new Vector3(1.34f,2.18f,.10f),steel,true);
            PartAt(normal,"Freezer back",new Vector3(1.235f,1.09f,0f),new Vector3(.10f,2.18f,1.25f),steel,true);
            PartAt(normal,"Freezer roof",new Vector3(.61f,2.19f,0f),new Vector3(1.35f,.08f,1.25f),steel,true);
            PartAt(normal,"Freezer lining left",new Vector3(.61f,1.07f,-.52f),new Vector3(1.10f,2.10f,.015f),liner);
            PartAt(normal,"Freezer lining right",new Vector3(.61f,1.07f,.52f),new Vector3(1.10f,2.10f,.015f),liner);
            PartAt(normal,"Freezer lining back",new Vector3(1.17f,1.07f,0f),new Vector3(.015f,2.10f,1.03f),liner);
            PartAt(normal,"Freezer lining ceiling",new Vector3(.61f,2.125f,0f),new Vector3(1.10f,.015f,1.03f),liner);
            PartAt(normal,"Freezer frozen floor",new Vector3(.61f,.014f,0f),new Vector3(1.10f,.028f,1.03f),floorMaterial);
            insideWater = FlatQuad("Water inside the freezer",new Vector3(.61f,.02f,0f),1.08f,1.02f,
                WaterMaterial(.55f,.4f,new Color(.02f,.17f,.25f)));
            insideWater.transform.SetParent(normal,true);
            insideWater.SetActive(false);
            normalRoot.gameObject.SetActive(false);

            // Hinged glass leaf: swings outward into the dark exit, away from the player.
            pivot = new GameObject("Freezer glass hinge").transform;
            pivot.SetParent(transform,false);
            pivot.localPosition = new Vector3(0f,0f,-HalfWidth);
            var leaf = Part("Freezer glass leaf",new Vector3(0f,1.03f,0f),
                new Vector3(.04f,1.94f,1.0f),glass,true);
            leaf.transform.SetParent(pivot,true);
            var leafTrim = new GameObject("Freezer leaf trim").transform;
            leafTrim.SetParent(pivot,false);
            leafTrim.localPosition = new Vector3(0f,1.03f,HalfWidth);
            Frame(leafTrim,"Freezer leaf frame left",new Vector3(0f,-.91f,-.45f),new Vector3(.08f,.10f,.10f),steel);
            Frame(leafTrim,"Freezer leaf frame right",new Vector3(0f,-.91f,.45f),new Vector3(.08f,.10f,.10f),steel);
            Frame(leafTrim,"Freezer leaf frame top",new Vector3(0f,.91f,0f),new Vector3(.08f,.10f,1.0f),steel);
            Frame(leafTrim,"Freezer leaf frame bottom",new Vector3(0f,-.91f,0f),new Vector3(.08f,.10f,1.0f),steel);
            Frame(leafTrim,"Freezer door handle",new Vector3(-.085f,.08f,.41f),new Vector3(.05f,.30f,.045f),steel);

            // Water poured through the doorway (particles) and the large
            // static splat left outside: the splat uses a still material so
            // it never flows.
            Material standing = WaterMaterial(.58f,0f,new Color(.05f,.45f,.60f));
            puddle = Splat("Water splat on the cold aisle floor",new Vector3(-1.02f,.016f,0f),standing);
            puddle.SetActive(false);
            pourParticles = BuildPourParticles();
            splashParticles = BuildSplashParticles();

            BuildDarkRoom(shell);
        }

        void BuildDarkRoom(Material shell)
        {
            var roomObject = new GameObject("Dark freezer room");
            roomRoot = roomObject.transform;
            roomRoot.SetParent(transform,false);
            // Unlit black materials: neither the market's shadowless lights
            // nor the flat ambient can reveal the enclosure.
            Material wall = DarkSurface(new Color(.001f,.001f,.0015f),1f);
            Material floorMat = DarkSurface(new Color(.001f,.001f,.0015f),1f);
            Material ceiling = DarkSurface(new Color(.0006f,.0006f,.001f),1f);
            const float minX = 0f, maxX = 25.5f, halfZ = 8.8f, height = 8.5f;
            float length = maxX-minX, center = (minX+maxX)*.5f;

            PartAt(roomRoot,"Dark room floor",new Vector3(center,-.03f,0f),
                new Vector3(length,.08f,halfZ*2f),floorMat,true);
            PartAt(roomRoot,"Dark room ceiling",new Vector3(center,height+.1f,0f),
                new Vector3(length,.2f,halfZ*2f),ceiling);
            PartAt(roomRoot,"Dark room back wall",new Vector3(maxX+.1f,height*.5f,0f),
                new Vector3(.2f,height,halfZ*2f),wall,true);
            PartAt(roomRoot,"Dark room side left",new Vector3(center,height*.5f,-halfZ-.1f),
                new Vector3(length,height,.2f),wall,true);
            PartAt(roomRoot,"Dark room side right",new Vector3(center,height*.5f,halfZ+.1f),
                new Vector3(length,height,.2f),wall,true);

            // Wall around the door opening at local x = 0.
            float sideLen = halfZ-.62f, sideCenter = .62f+sideLen*.5f;
            PartAt(roomRoot,"Dark room front left",new Vector3(0f,height*.5f,-sideCenter),
                new Vector3(.28f,height,sideLen),wall,true);
            PartAt(roomRoot,"Dark room front right",new Vector3(0f,height*.5f,sideCenter),
                new Vector3(.28f,height,sideLen),wall,true);
            float header = height-2.16f;
            PartAt(roomRoot,"Dark room door header",new Vector3(0f,2.16f+header*.5f,0f),
                new Vector3(.28f,header,1.3f),wall,true);

            // The whole room is flooded above head height, up to just below
            // the top of the freezer door, so it can still be seen outside.
            // Covers the whole room from wall to wall. Unlit and nearly black
            // so it never picks up the bright market sky reflection.
            var roomWater = FlatQuad("Water filling the dark room",new Vector3(center,FloodLevel,0f),
                length,halfZ*2f,DarkSurface(new Color(.002f,.006f,.009f),1f));
            roomWater.transform.SetParent(roomRoot,true);

            // No general light in the enclosure: only a tight cold halo on
            // the door, so everything else remains pitch black.
            AddRoomLight(new Vector3(0.75f,2.9f,0f),new Color(.55f,.72f,.95f),1.6f,3.6f);
        }

        void AddRoomLight(Vector3 position,Color color,float intensity,float range)
        {
            var go = new GameObject("Luz fria da sala escura");
            go.transform.SetParent(roomRoot,false);
            go.transform.localPosition = position;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
        }

        public void Use()
        {
            if (!armed || exiting) return;
            if (MultiplayerSession.IsBlockedByActiveNetwork)
            {
                if (MultiplayerSession.IsClient)
                {
                    MultiplayerSession.RequestAction("freezerUse");
                    UseInternal();
                    return;
                }
                MultiplayerSession.BroadcastAction("freezerUse");
            }
            UseInternal();
        }

        public void ApplyNetworkUse(bool relay)
        {
            if (exiting) return;
            if (!armed)
            {
                if (!relay) pendingNetworkUse = true;
                return;
            }
            if (relay) MultiplayerSession.BroadcastAction("freezerUse");
            UseInternal();
        }

        void UseInternal()
        {
            if (exiting) return;
            if (!open)
            {
                open = true;
                if (!waterReleased)
                {
                    waterReleased = true; pourTime = 0f;
                    if (puddle != null) { puddle.SetActive(true); puddle.transform.localScale = Vector3.one; }
                    StartWaterParticles();
                    var splash = Resources.Load<AudioClip>("Ermo/Audio/water_jump");
                    if (splash != null) AudioSource.PlayClipAtPoint(splash,transform.position,.62f);
                    var doorClip = Resources.Load<AudioClip>("Ermo/Audio/door_open");
                    if (doorClip != null) AudioSource.PlayClipAtPoint(doorClip,transform.position,.48f);
                }
                if (!escaped) StartCoroutine(FallOut());
            }
            else
            {
                open = false;
            }
        }

        IEnumerator FallOut()
        {
            exiting = true;
            // Wait until the leaf has cleared enough of the opening, then the
            // flood sweeps the player out into the puddle.
            while (angle < 70f) yield return null;
            if (walker == null) { exiting = false; yield break; }
            if (!walker.BeginTraversal(true)) { exiting = false; yield break; }
            Vector3 start = transform.InverseTransformPoint(walker.transform.position);
            float startX = Mathf.Clamp(start.x,.1f,3.2f);
            const float endX = -1.45f;
            const float yaw = FreezerArrival.ArrivalYaw;
            bool splashed = false;
            for (float t = 0f; t < FallSeconds; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t/FallSeconds);
                float fall = Mathf.SmoothStep(0f,1f,Mathf.Clamp01(u/.66f));
                float stand = Mathf.SmoothStep(0f,1f,Mathf.Clamp01((u-.72f)/.28f));
                float x = Mathf.Lerp(startX,endX,fall);
                float eye = Mathf.Lerp(Mathf.Lerp(1.65f,.42f,fall),1.65f,stand);
                float pitch = Mathf.Lerp(Mathf.Lerp(-3f,24f,fall),-3f,stand);
                float roll = -16f*Mathf.Sin(Mathf.Clamp01(u/.72f)*Mathf.PI);
                float surface = Mathf.SmoothStep(0f,1f,Mathf.Clamp01((u-.18f)/.34f));
                Immersion = 1f-surface;
                if (display != null) display.SetExternalImmersion(Immersion);
                Vector3 point = transform.TransformPoint(new Vector3(x,0f,0f));
                walker.SetVortexPose(point,yaw,pitch,roll,eye);
                if (!splashed && u >= .64f)
                {
                    splashed = true;
                    Immersion = 0f;
                    if (display != null) display.SetExternalImmersion(0f);
                    if (splashParticles != null) splashParticles.Emit(70);
                    if (effects != null) effects.Emerge();
                    else
                    {
                        var splash = Resources.Load<AudioClip>("Ermo/Audio/water_jump");
                        if (splash != null) AudioSource.PlayClipAtPoint(splash,point,.55f);
                    }
                }
                yield return null;
            }
            Immersion = 0f;
            if (display != null) display.SetExternalImmersion(0f);
            // The fall has ended outside the door: the dark room collapses and
            // the same freezer becomes the normal dry model in the market.
            if (arrival != null) arrival.FinishRoomIllusion();
            ResolveNormalMarket();
            Vector3 real = transform.TransformPoint(new Vector3(endX,0f,0f));
            walker.SetVortexPose(real,yaw,-3f,0f,1.65f);
            Physics.SyncTransforms();
            walker.EndTraversal();
            exiting = false;
            escaped = true;
        }

        void ResolveNormalMarket()
        {
            Immersion = 0f;
            if (roomRoot != null) roomRoot.gameObject.SetActive(false);
            if (normalRoot != null) normalRoot.gameObject.SetActive(true);
            if (insideWater != null) insideWater.SetActive(false);
            StopWaterParticles();
            open = false; angle = 0f; bump = 0f;
            if (pivot != null) pivot.localRotation = Quaternion.identity;
            if (puddle != null)
            {
                puddle.SetActive(true);
                puddle.transform.localScale = Vector3.one;
            }
            waterReleased = false; pourTime = 0f;
            var slam = Resources.Load<AudioClip>("Ermo/Audio/door_close");
            if (slam != null) AudioSource.PlayClipAtPoint(slam,transform.position,.42f);
        }

        void Update()
        {
            angle = Mathf.MoveTowards(angle,open ? OpenAngle : 0f,Time.deltaTime*OpenSpeed);
            bump = Mathf.MoveTowards(bump,0f,Time.deltaTime*4.5f);
            float rattle = Mathf.Sin(Time.time*52f)*1.3f*bump;
            if (pivot != null) pivot.localRotation = Quaternion.Euler(0,-angle+rattle,0);
            if (!waterReleased) return;
            pourTime += Time.deltaTime;
            float drain = Mathf.Clamp01((pourTime-.05f)/DrainSeconds);
            float ease = drain*drain*(3f-2f*drain);
            float flow = 0f;
            if (open && !escaped && pourTime < PourSeconds)
            {
                flow = Mathf.Lerp(1f,.2f,ease);
                flow *= Mathf.Clamp01((PourSeconds-pourTime)/.6f);
            }
            SetWaterEmission(pourParticles,520f*flow);
            SetWaterEmission(splashParticles,260f*flow);
            if (insideWater != null && insideWater.activeSelf)
            {
                float fill = Mathf.Lerp(1f,.12f,ease);
                Vector3 p = insideWater.transform.localPosition;
                p.y = Mathf.Lerp(FloodLevel,.006f,ease);
                // Recede toward the back wall as the water drains out front.
                p.x = .61f+.54f*(1f-fill);
                insideWater.transform.localPosition = p;
                insideWater.transform.localScale = new Vector3(fill,1f,Mathf.Lerp(1f,.72f,ease));
                if (drain >= 1f) insideWater.SetActive(false);
            }
        }

        void Frame(Transform leaf,string name,Vector3 position,Vector3 scale,Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(leaf,false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            Destroy(go.GetComponent<Collider>());
        }

        // Reusable closed freezer model used by every display freezer in the
        // market. Front is local -X, body extends toward +X.
        public static GameObject BuildStaticModel(Transform parent, AtacarejoKit kit, Vector3 localPosition, Quaternion localRotation)
        {
            Material shell = null;
            var prefab = kit != null ? kit.freezer : null;
            if (prefab != null)
            {
                var source = prefab.GetComponentInChildren<Renderer>();
                if (source != null && source.sharedMaterials.Length > 0)
                    shell = source.sharedMaterials[0];
            }
            if (shell == null) shell = Fallback(new Color(.16f,.20f,.22f),false);
            Material liner = Tint(shell,new Color(.045f,.06f,.075f));
            Material steel = Tint(shell,new Color(.07f,.09f,.11f));
            Material floorMaterial = Tint(shell,new Color(.03f,.045f,.06f));
            Material glass = ClearGlass();

            var root = new GameObject("Freezer — modelo novo");
            root.transform.SetParent(parent,false);
            root.transform.localPosition = localPosition;
            root.transform.localRotation = localRotation;
            Transform t = root.transform;

            ModelPart(t,"Freezer side left",new Vector3(.61f,1.09f,-.575f),new Vector3(1.34f,2.18f,.10f),steel,true);
            ModelPart(t,"Freezer side right",new Vector3(.61f,1.09f,.575f),new Vector3(1.34f,2.18f,.10f),steel,true);
            ModelPart(t,"Freezer back",new Vector3(1.235f,1.09f,0f),new Vector3(.10f,2.18f,1.25f),steel,true);
            ModelPart(t,"Freezer roof",new Vector3(.61f,2.19f,0f),new Vector3(1.35f,.08f,1.25f),steel,true);
            ModelPart(t,"Freezer frame top",new Vector3(-.01f,2.08f,0f),new Vector3(.13f,.15f,1.25f),steel,true);
            ModelPart(t,"Freezer frame left",new Vector3(-.01f,1.04f,-.565f),new Vector3(.13f,2.08f,.10f),steel,true);
            ModelPart(t,"Freezer frame right",new Vector3(-.01f,1.04f,.565f),new Vector3(.13f,2.08f,.10f),steel,true);
            ModelPart(t,"Freezer threshold",new Vector3(-.01f,.025f,0f),new Vector3(.15f,.05f,1.04f),steel,true);
            ModelPart(t,"Freezer lining left",new Vector3(.61f,1.07f,-.52f),new Vector3(1.10f,2.10f,.015f),liner);
            ModelPart(t,"Freezer lining right",new Vector3(.61f,1.07f,.52f),new Vector3(1.10f,2.10f,.015f),liner);
            ModelPart(t,"Freezer lining back",new Vector3(1.17f,1.07f,0f),new Vector3(.015f,2.10f,1.03f),liner);
            ModelPart(t,"Freezer lining ceiling",new Vector3(.61f,2.125f,0f),new Vector3(1.10f,.015f,1.03f),liner);
            ModelPart(t,"Freezer frozen floor",new Vector3(.61f,.014f,0f),new Vector3(1.10f,.028f,1.03f),floorMaterial);
            ModelPart(t,"Freezer glass leaf",new Vector3(0f,1.03f,0f),new Vector3(.04f,1.94f,1.0f),glass,true);
            ModelTrim(t,"Freezer leaf frame left",new Vector3(0f,.12f,-.45f),new Vector3(.08f,.10f,.10f),steel);
            ModelTrim(t,"Freezer leaf frame right",new Vector3(0f,.12f,.45f),new Vector3(.08f,.10f,.10f),steel);
            ModelTrim(t,"Freezer leaf frame top",new Vector3(0f,1.94f,0f),new Vector3(.08f,.10f,1.0f),steel);
            ModelTrim(t,"Freezer leaf frame bottom",new Vector3(0f,.12f,0f),new Vector3(.08f,.10f,1.0f),steel);
            ModelTrim(t,"Freezer door handle",new Vector3(-.085f,1.11f,.41f),new Vector3(.05f,.30f,.045f),steel);
            return root;
        }

        static GameObject ModelPart(Transform parent,string name,Vector3 position,Vector3 scale,Material material,bool solid = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name; go.transform.SetParent(parent,false);
            go.transform.localPosition = position; go.transform.localScale = scale;
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            if (!solid) Object.Destroy(go.GetComponent<Collider>());
            return go;
        }

        static void ModelTrim(Transform parent,string name,Vector3 position,Vector3 scale,Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name; go.transform.SetParent(parent,false);
            go.transform.localPosition = position; go.transform.localScale = scale;
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            Object.Destroy(go.GetComponent<Collider>());
        }

        static void MaterialsFromFreezer(AtacarejoWorld world,out Material shell,out Material glass)
        {
            shell = null;
            var prefab = world != null && world.Kit != null ? world.Kit.freezer : null;
            if (prefab != null)
            {
                var renderer = prefab.GetComponentInChildren<Renderer>();
                if (renderer != null && renderer.sharedMaterials.Length > 0)
                    shell = renderer.sharedMaterials[0];
            }
            if (shell == null) shell = Fallback(new Color(.16f,.20f,.22f),false);
            glass = ClearGlass();
        }

        // Proper alpha-blended pane so the aisle is clearly visible from
        // inside the flooded freezer.
        static Material ClearGlass()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            var material = new Material(shader) { name = "Freezer clear glass" };
            Color tint = new Color(.72f,.88f,.94f,.10f);
            material.color = tint;
            material.SetColor("_BaseColor",tint);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness",.92f);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic",0f);
            if (material.HasProperty("_Surface")) material.SetFloat("_Surface",1f);
            if (material.HasProperty("_Blend")) material.SetFloat("_Blend",0f);
            if (material.HasProperty("_SrcBlend")) material.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);
            if (material.HasProperty("_DstBlend")) material.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
            if (material.HasProperty("_SrcBlendAlpha")) material.SetFloat("_SrcBlendAlpha",(float)BlendMode.One);
            if (material.HasProperty("_DstBlendAlpha")) material.SetFloat("_DstBlendAlpha",(float)BlendMode.OneMinusSrcAlpha);
            if (material.HasProperty("_ZWrite")) material.SetFloat("_ZWrite",0f);
            if (material.HasProperty("_Cull")) material.SetFloat("_Cull",0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.DisableKeyword("_ALPHATEST_ON");
            material.SetOverrideTag("RenderType","Transparent");
            material.SetShaderPassEnabled("ShadowCaster",false);
            material.renderQueue = (int)RenderQueue.Transparent;
            return material;
        }

        static Material Fallback(Color color, bool transparent)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            var material = new Material(shader) { color = color };
            material.SetColor("_BaseColor",color);
            if (transparent) material.renderQueue = 3000;
            return material;
        }

        // Camera-independent black surface: ignores lights, reflection and
        // emissive leftovers from the kit materials.
        static Material DarkSurface(Color color,float alpha)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            var material = new Material(shader) { name = "Dark room surface" };
            var tint = new Color(color.r,color.g,color.b,alpha);
            material.color = tint;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor",tint);
            if (material.HasProperty("_Surface")) material.SetFloat("_Surface",0f);
            if (material.HasProperty("_ReceiveFog")) material.SetFloat("_ReceiveFog",0f);
            if (material.HasProperty("_Cull")) material.SetFloat("_Cull",0f);
            if (alpha < 1f)
            {
                if (material.HasProperty("_SrcBlend")) material.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);
                if (material.HasProperty("_DstBlend")) material.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
                if (material.HasProperty("_ZWrite")) material.SetFloat("_ZWrite",0f);
                material.renderQueue = (int)RenderQueue.Transparent;
            }
            return material;
        }

        static Material Tint(Material source,Color color)
        {
            var material = source != null ? new Material(source) : Fallback(color,false);
            material.color = color;
            material.SetColor("_BaseColor",color);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness",.55f);
            return material;
        }

        static Material WaterMaterial(float opacity,float speed,Color baseColor)
        {
            var shader = Resources.Load<Shader>("Ermo/Water/SlideWater");
            var material = shader != null ? new Material(shader) : Fallback(new Color(.45f,.8f,.9f,.55f),true);
            if (material.HasProperty("_Opacity")) material.SetFloat("_Opacity",opacity);
            if (material.HasProperty("_FlowSpeed")) material.SetFloat("_FlowSpeed",speed);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor",baseColor);
            if (material.HasProperty("_DepthColor")) material.SetColor("_DepthColor",baseColor*.55f);
            if (material.HasProperty("_FlowDirection")) material.SetFloat("_FlowDirection",1f);
            return material;
        }

        GameObject Part(string name,Vector3 position,Vector3 scale,Material material,bool solid = false) =>
            PartAt(transform,name,position,scale,material,solid);

        GameObject PartAt(Transform parent,string name,Vector3 position,Vector3 scale,Material material,bool solid = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name; go.transform.SetParent(parent,false);
            go.transform.localPosition = position; go.transform.localScale = scale;
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            if (!solid) Destroy(go.GetComponent<Collider>());
            return go;
        }

        // Water gushing out of the freezer doorway, emitted across the whole
        // opening and falling under gravity onto the puddle below.
        ParticleSystem BuildPourParticles()
        {
            var go = new GameObject("Freezer water pouring particles");
            go.transform.SetParent(transform,false);
            go.transform.localPosition = new Vector3(-.04f,1.78f,0f);
            go.transform.localRotation = Quaternion.LookRotation(Vector3.left,Vector3.up);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.65f,1.05f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f,4.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(.05f,.15f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f,Mathf.PI*2f);
            main.gravityModifier = 1.15f;
            main.maxParticles = 900;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(.45f,.78f,.94f,.78f),new Color(.84f,.95f,1f,.92f));
            var emission = ps.emission;
            emission.enabled = true; emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(.92f,.38f,.04f);
            shape.randomDirectionAmount = .18f;
            shape.randomPositionAmount = .15f;
            FadeWaterParticle(ps);
            StyleWaterParticle(go);
            go.SetActive(false);
            return ps;
        }

        // Splash thrown up where the stream hits the floor and the puddle.
        ParticleSystem BuildSplashParticles()
        {
            var go = new GameObject("Freezer water splash particles");
            go.transform.SetParent(transform,false);
            go.transform.localPosition = new Vector3(-.62f,.03f,0f);
            go.transform.localRotation = Quaternion.LookRotation(Vector3.up,Vector3.forward);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.22f,.55f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.1f,2.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(.035f,.11f);
            main.gravityModifier = 1.35f;
            main.maxParticles = 500;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(.55f,.84f,.97f,.72f),new Color(.92f,.98f,1f,.88f));
            var emission = ps.emission;
            emission.enabled = true; emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 58f; shape.radius = .4f;
            FadeWaterParticle(ps);
            StyleWaterParticle(go);
            go.SetActive(false);
            return ps;
        }

        static void FadeWaterParticle(ParticleSystem ps)
        {
            var color = ps.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white,0f), new GradientColorKey(Color.white,1f) },
                new[] {
                    new GradientAlphaKey(0f,0f), new GradientAlphaKey(1f,.08f),
                    new GradientAlphaKey(.85f,.75f), new GradientAlphaKey(0f,1f)
                });
            color.color = new ParticleSystem.MinMaxGradient(gradient);
        }

        static void StyleWaterParticle(GameObject go)
        {
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            if (renderer == null) return;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null) return;
            var material = new Material(shader) { name = "Freezer water particles" };
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap",DropletTexture());
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor",Color.white);
            if (material.HasProperty("_Surface")) material.SetFloat("_Surface",1f);
            if (material.HasProperty("_Blend")) material.SetFloat("_Blend",0f);
            if (material.HasProperty("_SrcBlend")) material.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);
            if (material.HasProperty("_DstBlend")) material.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
            if (material.HasProperty("_SrcBlendAlpha")) material.SetFloat("_SrcBlendAlpha",(float)BlendMode.One);
            if (material.HasProperty("_DstBlendAlpha")) material.SetFloat("_DstBlendAlpha",(float)BlendMode.OneMinusSrcAlpha);
            if (material.HasProperty("_ZWrite")) material.SetFloat("_ZWrite",0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType","Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        static Texture2D dropletTexture;
        static Texture2D DropletTexture()
        {
            if (dropletTexture != null) return dropletTexture;
            const int size = 32;
            dropletTexture = new Texture2D(size,size,TextureFormat.RGBA32,false) { name = "Freezer water droplet" };
            dropletTexture.wrapMode = TextureWrapMode.Clamp;
            dropletTexture.filterMode = FilterMode.Bilinear;
            var pixels = new Color[size*size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x+.5f)/size*2f-1f, dy = (y+.5f)/size*2f-1f;
                float d = Mathf.Sqrt(dx*dx+dy*dy);
                float alpha = Mathf.Clamp01((1f-d)*2.4f);
                pixels[y*size+x] = new Color(1f,1f,1f,alpha*alpha);
            }
            dropletTexture.SetPixels(pixels);
            dropletTexture.Apply();
            return dropletTexture;
        }

        void StartWaterParticles()
        {
            if (pourParticles != null)
            {
                pourParticles.gameObject.SetActive(true);
                pourParticles.Play(true);
            }
            if (splashParticles != null)
            {
                splashParticles.gameObject.SetActive(true);
                splashParticles.Play(true);
            }
        }

        void StopWaterParticles()
        {
            SetWaterEmission(pourParticles,0f);
            SetWaterEmission(splashParticles,0f);
            if (pourParticles != null)
            {
                pourParticles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                pourParticles.gameObject.SetActive(false);
            }
            if (splashParticles != null)
            {
                splashParticles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                splashParticles.gameObject.SetActive(false);
            }
        }

        static void SetWaterEmission(ParticleSystem ps,float rate)
        {
            if (ps == null) return;
            var emission = ps.emission;
            emission.enabled = rate > .01f;
            emission.rateOverTime = rate;
        }

        // Large irregular water splat: an asymmetric organic body with arms
        // reaching away from the door and scattered droplets around it. Built
        // as a single flat mesh so the puddle stays still on the floor.
        GameObject Splat(string name,Vector3 center,Material material)
        {
            const int segments = 96;
            const float radius = .65f;
            const float stretchX = 1.25f, stretchZ = .95f;
            // angle, width, height of the splat arms.
            float[,] lobes =
            {
                { Mathf.PI, .22f, .68f },
                { 2.45f, .16f, .42f },
                { 3.85f, .15f, .48f },
                { 1.35f, .20f, .30f },
                { 4.75f, .23f, .38f },
                { .35f, .18f, .26f },
                { 5.75f, .14f, .30f }
            };
            float MainRadius(float angle)
            {
                float r = 1f + .18f*Mathf.Sin(3f*angle+.7f) + .11f*Mathf.Sin(5f*angle+2.1f) + .06f*Mathf.Sin(7f*angle+4.3f);
                for (int i = 0; i < lobes.GetLength(0); i++)
                {
                    float d = Mathf.DeltaAngle(angle*Mathf.Rad2Deg,lobes[i,0]*Mathf.Rad2Deg)*Mathf.Deg2Rad;
                    r += lobes[i,2]*Mathf.Exp(-(d*d)/(lobes[i,1]*lobes[i,1]));
                }
                float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
                return r*Mathf.Sqrt(c*c*stretchX*stretchX+s*s*stretchZ*stretchZ);
            }
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var colors = new List<Color>();
            var triangles = new List<int>();
            void Disc(Vector3 offset,float rx,float rz,int count,float angleOffset)
            {
                int start = vertices.Count;
                vertices.Add(offset);
                uvs.Add(new Vector2(.5f+offset.x/5f,.5f+offset.z/5f));
                colors.Add(Color.clear);
                for (int i = 0; i < count; i++)
                {
                    float a = angleOffset+i/(float)count*Mathf.PI*2f;
                    Vector3 p = offset+new Vector3(Mathf.Cos(a)*rx,0f,Mathf.Sin(a)*rz);
                    vertices.Add(p);
                    uvs.Add(new Vector2(.5f+p.x/5f,.5f+p.z/5f));
                    colors.Add(Color.clear);
                    int next = i+1==count?start+1:start+2+i;
                    triangles.Add(start); triangles.Add(next); triangles.Add(start+1+i);
                }
            }
            // Main organic body.
            int bodyCenter = vertices.Count;
            vertices.Add(Vector3.zero);
            uvs.Add(new Vector2(.5f,.5f));
            colors.Add(Color.clear);
            for (int i = 0; i < segments; i++)
            {
                float angle = i/(float)segments*Mathf.PI*2f;
                float r = MainRadius(angle)*radius;
                float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
                Vector3 p = new Vector3(c*r,0f,s*r);
                vertices.Add(p);
                uvs.Add(new Vector2(.5f+p.x/5f,.5f+p.z/5f));
                colors.Add(Color.clear);
            }
            for (int i = 0; i < segments; i++)
            {
                triangles.Add(bodyCenter);
                triangles.Add(bodyCenter+1+(i+1)%segments);
                triangles.Add(bodyCenter+1+i);
            }
            // Detached droplets thrown around the edges, mostly out in the aisle.
            var random = new System.Random(1313);
            int drops = 18;
            for (int i = 0; i < drops; i++)
            {
                float angle = Mathf.PI+(float)(random.NextDouble()-.5f)*Mathf.PI*1.65f;
                float size = .018f+(float)random.NextDouble()*.055f;
                float gap = .04f+size+(float)random.NextDouble()*.34f;
                float main = MainRadius(angle)*radius;
                float along = main+gap;
                float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
                Vector3 offset = new Vector3(c*along,0f,s*along);
                float stretch = 1f+(float)random.NextDouble()*.8f;
                Disc(offset,size*stretch,size*.85f,12,angle);
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0,uvs);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();
            var go = new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
            go.transform.SetParent(transform,false);
            go.transform.localPosition = center;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        GameObject FlatQuad(string name,Vector3 center,float width,float depth,Material material)
        {
            var mesh = new Mesh { name = name };
            float hw = width*.5f, hd = depth*.5f;
            mesh.vertices = new[]
            {
                new Vector3(-hw,0f,-hd),new Vector3(hw,0f,-hd),
                new Vector3(hw,0f,hd),new Vector3(-hw,0f,hd)
            };
            mesh.uv = new[] { new Vector2(0,0),new Vector2(1,0),new Vector2(1,1),new Vector2(0,1) };
            mesh.triangles = new[] { 0,2,1,0,3,2 };
            mesh.RecalculateNormals();
            var go = new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
            go.transform.SetParent(transform,false);
            go.transform.localPosition = center;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }
    }
}
