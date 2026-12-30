using UnityEngine;

namespace Ermo
{
    public sealed class RuralAudio : MonoBehaviour
    {
        public AudioSource Breeze { get; private set; }
        public AudioSource Footsteps { get; private set; }
        public bool HasClips => settings != null && settings.breezeClip != null && settings.grassStepClip != null
            && settings.grassWalkClip != null && settings.grassRunClip != null
            && settings.dirtStepClip != null && settings.cementStepClip != null;
        private FirstPersonWalker walker;
        private ProceduralWorld world;
        private WorldSettings settings;
        private readonly StepCadence cadence = new StepCadence();
        private Vector3 previousPosition;
        private System.Random variation;
        private bool leftFoot;
        private bool indoors;
        private bool waterWorld;
        private AudioSource grassWalk, grassRun;
        private ConcreteStepLoop tileSteps;
        private AudioClip tileStep, stairStep;
        private enum Surface { Grass, Dirt, Cement, Tile, Stair, None }

        public void Initialize(FirstPersonWalker player, ProceduralWorld proceduralWorld, WorldSettings config)
        {
            walker = player; world = proceduralWorld; settings = config;
            previousPosition = transform.position;
            variation = WorldHash.Random(config.seed,0,0,"audio-variation");
            var breeze = new GameObject("Soft breeze"); breeze.transform.SetParent(transform,false);
            Breeze = breeze.AddComponent<AudioSource>(); Breeze.playOnAwake = false; Breeze.loop = true;
            Breeze.spatialBlend = 0; Breeze.clip = config.breezeClip; Breeze.volume = config.breezeVolume*config.audioVolume;
            var filter = breeze.AddComponent<AudioLowPassFilter>(); filter.cutoffFrequency = 4200;
            if (Breeze.clip != null) Breeze.Play();
            var steps = new GameObject("Footsteps"); steps.transform.SetParent(transform,false);
            Footsteps = steps.AddComponent<AudioSource>(); Footsteps.playOnAwake = false; Footsteps.spatialBlend = 0;
            grassWalk = Loop("Grass walking", config.grassWalkClip);
            grassRun = Loop("Grass running", config.grassRunClip);
            // The Balneário tiles reuse the same recorded concrete loops as the
            // Escola and Atacarejo, so the paving sounds identical.
            tileSteps = new ConcreteStepLoop(transform, "Passos no concreto",
                config.concreteWalkClip, config.concreteRunClip);
        }

        // The Sítios breeze belongs to the rural sky. The Balneário keeps its
        // own ambience, but the same footprint detection now handles its grass.
        public void EnterWaterWorld()
        {
            waterWorld = true;
            if (Breeze != null) Breeze.Stop();
            if (Footsteps != null) Footsteps.Stop();
            StopGrass();
            StopConcrete();
        }

        private AudioSource Loop(string name, AudioClip clip)
        {
            var go = new GameObject(name); go.transform.SetParent(transform,false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false; source.loop = true; source.spatialBlend = 0;
            source.clip = clip; source.volume = 0;
            return source;
        }

        private void LateUpdate()
        {
            if (settings == null) return;
            if (waterWorld)
            {
                if (Breeze != null && Breeze.isPlaying) Breeze.Stop();
            }
            else
            {
                bool underHouseRoof = IsUnderHouseRoof();
                if (underHouseRoof != indoors)
                {
                    indoors = underHouseRoof;
                    if (indoors) Breeze.Stop();
                    else if (Breeze.clip != null) Breeze.Play();
                }
                float gust = .78f+Mathf.PerlinNoise(Time.time*.07f,29.1f)*.34f;
                Breeze.volume = Mathf.Clamp01(settings.audioVolume*settings.breezeVolume*1.3f*2.5f*gust);
            }
            Vector3 delta = transform.position-previousPosition; previousPosition = transform.position;
            float distance = walker.Driving ? 0f : new Vector2(delta.x,delta.z).magnitude;
            if (walker.MenuOpen && Footsteps.isPlaying) Footsteps.Stop();
            Surface surface = CurrentSurface();
            bool canMove = walker.enabled && walker.Grounded && !walker.MenuOpen && !walker.WakingUp &&
                !walker.TraversalActive && !walker.Driving && StepCadence.IsMoving(distance,Time.deltaTime);
            if (waterWorld && WaterWorld.Instance != null && WaterWorld.Instance.IsWater(transform.position))
            {
                canMove = false;
                StopGrass();
                StopConcrete();
                cadence.Reset();
                return;
            }
            if (surface == Surface.Grass)
            {
                StopConcrete();
                if (UpdateGrass(canMove))
                {
                    cadence.Reset();
                    return;
                }
            }
            StopGrass();
            if (waterWorld && surface == Surface.Tile)
            {
                if (UpdateConcrete(canMove))
                {
                    cadence.Reset();
                    return;
                }
            }
            StopConcrete();
            if (surface == Surface.None)
            {
                cadence.Reset();
                return;
            }
            if (!cadence.Advance(distance,walker.Grounded,walker.MenuOpen,walker.IsRunning)) return;
            var clip = surface == Surface.Cement ? settings.cementStepClip
                : surface == Surface.Tile ? TileClip()
                : surface == Surface.Stair ? StairClip()
                : surface == Surface.Dirt ? settings.dirtStepClip : settings.grassStepClip;
            if (clip == null || settings.audioVolume <= 0) return;
            leftFoot = !leftFoot;
            Footsteps.panStereo = leftFoot ? -.045f : .045f;
            float pitch = surface == Surface.Tile ? 1.03f : surface == Surface.Stair ? .9f : .95f;
            Footsteps.pitch = pitch+(float)variation.NextDouble()*.1f+(walker.IsRunning ? .04f : 0);
            float gain = settings.audioVolume*settings.footstepVolume*(walker.IsRunning ? 1.18f : .85f);
            if (surface == Surface.Cement) gain *= 1.4f;
            Footsteps.PlayOneShot(clip,gain*(.92f+(float)variation.NextDouble()*.16f));
        }

        private bool UpdateGrass(bool moving)
        {
            bool available = settings.grassWalkClip != null || settings.grassRunClip != null;
            if (!available) return false;
            if (!moving)
            {
                StopGrass();
                return true;
            }
            AudioSource active = walker.IsRunning ? grassRun : grassWalk;
            AudioSource idle = walker.IsRunning ? grassWalk : grassRun;
            if (idle != null && idle.isPlaying) idle.Stop();
            if (active == null || active.clip == null)
            {
                if (idle != null) idle.Stop();
                return false;
            }
            if (!active.isPlaying) active.Play();
            float gain = settings.audioVolume*settings.footstepVolume*(walker.IsRunning ? 1.18f : .85f)*1.75f;
            active.volume = Mathf.Clamp01(gain);
            return true;
        }

        private bool UpdateConcrete(bool moving)
        {
            if (tileSteps == null || !tileSteps.Available) return false;
            tileSteps.Tick(moving, walker.IsRunning,
                ConcreteStepLoop.Gain(settings, walker.IsRunning), 1f);
            return true;
        }

        private void StopConcrete()
        {
            if (tileSteps != null) tileSteps.Stop();
        }

        private void StopGrass()
        {
            if (grassWalk != null && grassWalk.isPlaying) grassWalk.Stop();
            if (grassRun != null && grassRun.isPlaying) grassRun.Stop();
        }

        private bool IsUnderHouseRoof()
        {
            Vector3 origin = transform.position + Vector3.up*.35f;
            bool previousBackfaces = Physics.queriesHitBackfaces;
            try
            {
                Physics.queriesHitBackfaces = true;
                foreach (var hit in Physics.RaycastAll(origin,Vector3.up,12f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                {
                    string name = hit.collider.name.ToLowerInvariant();
                    if (name == "roof" || name.Contains("house_teto") || name.Contains("casa_teto"))
                        return true;
                }
                return false;
            }
            finally { Physics.queriesHitBackfaces = previousBackfaces; }
        }

        private Surface CurrentSurface()
        {
            if (waterWorld)
            {
                if (!Physics.Raycast(transform.position+Vector3.up*.45f,Vector3.down,out var ground,1.4f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) return Surface.None;
                string name = ground.collider.name;
                if (name.StartsWith("Continuous garden ground")) return Surface.Grass;
                if (IsStair(name)) return Surface.Stair;
                if (IsTile(name)) return Surface.Tile;
                return Surface.None;
            }
            if (Physics.Raycast(transform.position+Vector3.up*.45f,Vector3.down,out var hit,1.4f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) && !(hit.collider is MeshCollider))
                return Surface.Cement;
            if (world != null && world.Sampler.RoadDistance(transform.position.x,transform.position.z) <= settings.roadWidth*.6f)
                return Surface.Dirt;
            return Surface.Grass;
        }

        private static bool IsStair(string name) =>
            name.IndexOf("escadas",System.StringComparison.OrdinalIgnoreCase) >= 0 ||
            name.IndexOf("degraus",System.StringComparison.OrdinalIgnoreCase) >= 0 ||
            name.IndexOf("access steps",System.StringComparison.OrdinalIgnoreCase) >= 0;

        private static bool IsTile(string name) =>
            name.IndexOf("pool surround",System.StringComparison.OrdinalIgnoreCase) >= 0 ||
            name.IndexOf("promenade",System.StringComparison.OrdinalIgnoreCase) >= 0 ||
            name.IndexOf("paving",System.StringComparison.OrdinalIgnoreCase) >= 0 ||
            name.IndexOf("service patio",System.StringComparison.OrdinalIgnoreCase) >= 0 ||
            name.IndexOf("access ramp",System.StringComparison.OrdinalIgnoreCase) >= 0;

        private AudioClip TileClip()
        {
            if (tileStep != null) return tileStep;
            const int rate = 24000;
            const float seconds = .16f;
            var data = new float[Mathf.RoundToInt(seconds*rate)];
            var random = new System.Random(9041);
            float low = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i/(float)rate;
                float noise = (float)random.NextDouble()*2f-1f;
                low += (noise-low)*.35f;
                float click = Mathf.Sin(2f*Mathf.PI*2350f*t)*Mathf.Exp(-t*120f)
                    +.5f*Mathf.Sin(2f*Mathf.PI*3900f*t)*Mathf.Exp(-t*170f);
                float body = Mathf.Sin(2f*Mathf.PI*520f*t)*Mathf.Exp(-t*70f);
                float edge = Mathf.Min(1f,Mathf.Min(t,seconds-t)*160f);
                data[i] = Mathf.Clamp((click*.28f+body*.20f+low*.22f*Mathf.Exp(-t*48f)
                    +noise*.06f*Mathf.Exp(-t*65f))*edge,-.9f,.9f);
            }
            tileStep = AudioClip.Create("Ceramic tile footstep",data.Length,1,rate,false);
            tileStep.SetData(data,0);
            return tileStep;
        }

        private AudioClip StairClip()
        {
            if (stairStep != null) return stairStep;
            const int rate = 24000;
            const float seconds = .24f;
            var data = new float[Mathf.RoundToInt(seconds*rate)];
            var random = new System.Random(12711);
            for (int i = 0; i < data.Length; i++)
            {
                float t = i/(float)rate;
                float noise = (float)random.NextDouble()*2f-1f;
                float thud = Mathf.Sin(2f*Mathf.PI*115f*t)*Mathf.Exp(-t*38f);
                float ring = Mathf.Sin(2f*Mathf.PI*430f*t)+.55f*Mathf.Sin(2f*Mathf.PI*745f*t)
                    +.25f*Mathf.Sin(2f*Mathf.PI*1180f*t);
                float edge = Mathf.Min(1f,Mathf.Min(t,seconds-t)*160f);
                data[i] = Mathf.Clamp((thud*.42f+ring*.20f*Mathf.Exp(-t*26f)
                    +noise*.25f*Mathf.Exp(-t*90f))*edge,-.9f,.9f);
            }
            stairStep = AudioClip.Create("Tower stair footstep",data.Length,1,rate,false);
            stairStep.SetData(data,0);
            return stairStep;
        }

        private void OnDestroy()
        {
            if (tileStep != null) Destroy(tileStep);
            if (stairStep != null) Destroy(stairStep);
        }
    }
}
