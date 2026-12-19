using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ermo
{
    // "A Rodoviária Sem Destino" — a 150 x 140 m nave with a mezzanine ring,
    // a deep platform apron, an elevated abandoned food court and, behind it,
    // the service annex that holds the staff canteen. The three supplied
    // Blender models (snack bar, platform shelter, restroom) are the landmarks;
    // everything else is authored from the same primitive language as the
    // other Ermo phases. Only one closed snack bar holds the painting, and it
    // is not in the food court.
    public sealed partial class RodoviariaWorld : MonoBehaviour
    {
        public const float HallWest = -75f, HallEast = 75f;
        public const float HallSouth = -115f, HallNorth = 25f;
        public const float MezzanineY = 7.2f, MezzanineDepth = 16f;
        public const float WingWest = HallEast, WingEast = 155f;
        public const float WingSouth = -40f, WingNorth = 125f;
        public const float WingEave = 20f, WingRidge = 24f;
        // The service annex is the food court's back-of-house: a lower, flatter
        // concrete block attached to the east wall, added in the expansion so
        // the station gains a third of its walkable area without scaling props.
        public const float AnnexWest = WingEast, AnnexEast = 210f;
        public const float AnnexSouth = WingSouth, AnnexNorth = 160f;
        public const float AnnexEave = 19.2f;
        public const float PlatformEnd = 220f;
        public const int GateCount = 12;
        public const float GateFirstX = -66f, GateSpacing = 12f;
        public const float EyeHeight = 1.65f;

        public Vector3 Spawn { get; private set; }
        public float SpawnYaw => 0f;
        public Vector3 PaintingPosition { get; private set; }
        public Bounds Footprint { get; private set; }
        public bool Ready { get; private set; }
        public bool Completed { get; private set; }
        public float CompletedAt { get; private set; }
        public string LastError { get; private set; }
        public RodoviariaPainting Painting { get; private set; }
        public RodoviariaSnackBar GoalSnackBar { get; private set; }
        public RodoviariaSealedDoor CanteenDoor { get; private set; }
        public IReadOnlyList<RodoviariaSnackBar> SnackBars => snackBars;
        public IReadOnlyList<RodoviariaBus> Buses => buses;
        public IReadOnlyList<RodoviariaBus> ScheduledBuses => scheduledBuses;
        public RodoviariaAssets Art { get; private set; }
        public RodoviariaSignage Signs { get; private set; }
        public WorldSettings Settings { get; private set; }
        public RodoviariaSchedule Schedule { get; private set; }
        public GameObject DepartureBoard { get; private set; }
        public Transform[] ClockHourHands { get; private set; }
        public Transform[] ClockMinuteHands { get; private set; }
        public bool Boarding => Schedule != null && Schedule.Boarding;

        public int ModelsPlaced { get; private set; }
        public int RestroomCount { get; private set; }
        public int BusCount { get; private set; }
        public int BenchCount { get; private set; }
        public int TableCount { get; private set; }
        public int LightCount { get; private set; }
        public int ShopCount { get; private set; }
        public int CounterCount { get; private set; }
        public int CluesFound => notes.Count;
        public int ClueCount { get; private set; }
        public IReadOnlyList<RodoviariaClue> Clues => clues;
        public IReadOnlyList<RodoviariaNote> Notes => notes;
        public int SnackBarCount => snackBars.Count;

        private Transform structure, props, models, lights;
        private RodoviariaGeometry geo;
        private System.Random random;
        private readonly List<RodoviariaSnackBar> snackBars = new List<RodoviariaSnackBar>();
        private readonly List<RodoviariaBus> buses = new List<RodoviariaBus>();
        private readonly List<RodoviariaBus> scheduledBuses = new List<RodoviariaBus>();
        private readonly List<Light> roomLights = new List<Light>();
        private readonly List<RodoviariaNote> notes = new List<RodoviariaNote>();
        private readonly List<RodoviariaClue> clues = new List<RodoviariaClue>();
        private Material puddleMaterial;
        private bool disposed;
        public event Action<RodoviariaClue> ClueRead;

        public void Initialize(WorldSettings settings)
        {
            Settings = settings;
            string worldSeed = settings != null && !string.IsNullOrWhiteSpace(settings.seed)
                ? settings.seed : "rodoviaria-sem-destino";
            random = new System.Random(unchecked((int)WorldHash.Of(worldSeed)));
            try
            {
                transform.position = Vector3.zero;
                structure = Child("Architecture");
                props = Child("Props");
                models = Child("Imported models");
                lights = Child("Lighting");
                Art = new RodoviariaAssets();
                Art.Initialize();
                Signs = new RodoviariaSignage(Art.LitShader, Art.UnlitShader);
                geo = new RodoviariaGeometry(Art, structure, props, models, lights);
                Spawn = new Vector3(0f, MezzanineY + .08f, -108f);
                Footprint = new Bounds(new Vector3(67.5f, 11f, 50f), new Vector3(290f, 30f, 340f));

                BuildGround();
                BuildHallShell();
                BuildMezzanine();
                BuildStairs();
                BuildHallRoof();
                BuildPlatforms();
                BuildFoodCourt();
                BuildAnnex();
                BuildShops();
                BuildRestrooms();
                BuildFurniture();
                BuildCenter();
                BuildSigns();
                BuildLighting();
                BuildClues();
                BuildGoal();

                // The timetable is the living part of the terminal: it owns the
                // clock, the departure board and the five buses on the far row.
                Schedule = gameObject.AddComponent<RodoviariaSchedule>();
                Schedule.Initialize(this);

                Physics.SyncTransforms();
                StaticBatchingUtility.Combine(structure.gameObject);
                Ready = true;
                Debug.Log($"RODOVIARIA READY: {snackBars.Count} lanchonetes, {ModelsPlaced} imported models, " +
                          $"{LightCount} lights, {BenchCount} benches, {scheduledBuses.Count} scheduled buses, " +
                          $"spawn {Spawn}.");
            }
            catch (Exception error)
            {
                LastError = error.ToString();
                Debug.LogError("Rodoviaria construction failed: " + LastError);
            }
        }

        public void CollectPainting(RodoviariaPainting painting)
        {
            if (Completed || painting == null) return;
            Completed = true;
            CompletedAt = Time.time;
            PaintingPosition = painting.transform.position;
            Debug.Log("RODOVIARIA COMPLETE: the painting was examined.");
        }

        public void DiscoverClue(RodoviariaClue clue)
        {
            if (clue == null || !clue.Found) return;
            if (!notes.Exists(n => n.Title == clue.Title))
            {
                notes.Add(new RodoviariaNote { Title = clue.Title, Note = clue.Note });
                if (notes.Count < clues.Count && clues[notes.Count] != null)
                    clues[notes.Count].gameObject.SetActive(true);
            }
            if (CanteenDoor != null) CanteenDoor.RefreshSeals(notes.Count);
            ClueRead?.Invoke(clue);
            Debug.Log($"RODOVIARIA CLUE: {clue.Title} ({notes.Count}/{ClueCount})");
        }

        // A clue is a small paper or plaque the player can aim at. It only
        // needs a collider and the component; the prompt and the journal do
        // the rest. A seal key hangs beside the paper and disappears when the
        // note is read, so the four keys the player carries match the four
        // padlocks on the canteen door.
        private RodoviariaClue AddClue(string title, string note, string label, Vector3 position, Vector3 facing,
            float width = .56f, float height = .42f)
        {
            var go = new GameObject("Clue — " + title);
            go.transform.SetParent(props, false);
            go.transform.position = position;
            go.transform.rotation = Quaternion.LookRotation(facing.sqrMagnitude > .001f ? facing.normalized : Vector3.forward);
            var paper = GameObject.CreatePrimitive(PrimitiveType.Cube);
            paper.name = "Paper";
            paper.transform.SetParent(go.transform, false);
            paper.transform.localPosition = Vector3.zero;
            paper.transform.localScale = new Vector3(width, height, .035f);
            paper.GetComponent<MeshRenderer>().sharedMaterial = Art.Paper;
            // The band sits on the readable face, not behind the sheet.
            var band = GameObject.CreatePrimitive(PrimitiveType.Cube);
            band.name = "Band";
            band.transform.SetParent(go.transform, false);
            band.transform.localPosition = new Vector3(0f, height * .5f - .045f, .019f);
            band.transform.localScale = new Vector3(width * .96f, .075f, .010f);
            band.GetComponent<MeshRenderer>().sharedMaterial = Art.RedPaint;
            Destroy(band.GetComponent<Collider>());

            // Without a printed mark the note is just a blank tan rectangle.
            // This label makes the seal number and the next stop readable
            // before the player interacts with it.
            Signs.PlateWidth(go.transform, "Seal label", label,
                go.transform.TransformPoint(new Vector3(-.05f, -.02f, .022f)), go.transform.forward,
                width * .78f, new Color(.17f, .12f, .07f), new Color(.86f, .82f, .66f));

            // The key overlaps the sheet instead of hovering beside it, so the
            // note reads as one object: paper, band and key pinned together.
            var keyVisual = AddSealKey(go.transform,
                new Vector3(width * .5f - .065f, -height * .5f + .17f, .032f));
            var clue = go.AddComponent<RodoviariaClue>();
            clue.World = this;
            clue.Title = title;
            clue.Note = note;
            clue.KeyVisual = keyVisual;
            clues.Add(clue);
            ClueCount++;
            return clue;
        }

        // A tiny brass silhouette rather than a detailed model: a ring, a shaft
        // and two teeth are enough to read as a key at arm's length.
        private GameObject AddSealKey(Transform parent, Vector3 localPosition)
        {
            var key = new GameObject("Seal key");
            key.transform.SetParent(parent, false);
            key.transform.localPosition = localPosition;
            key.transform.localRotation = Quaternion.Euler(0f, 0f, 14f);

            var ring = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ring.name = "Key ring";
            ring.transform.SetParent(key.transform, false);
            ring.transform.localPosition = new Vector3(0f, .045f, 0f);
            ring.transform.localScale = new Vector3(.075f, .075f, .018f);
            ring.GetComponent<MeshRenderer>().sharedMaterial = Art.Metal;
            Destroy(ring.GetComponent<Collider>());

            var shaft = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shaft.name = "Key shaft";
            shaft.transform.SetParent(key.transform, false);
            shaft.transform.localPosition = new Vector3(0f, -.075f, 0f);
            shaft.transform.localScale = new Vector3(.022f, .17f, .014f);
            shaft.GetComponent<MeshRenderer>().sharedMaterial = Art.Metal;
            Destroy(shaft.GetComponent<Collider>());

            var tooth = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tooth.name = "Key tooth";
            tooth.transform.SetParent(key.transform, false);
            tooth.transform.localPosition = new Vector3(.035f, -.15f, 0f);
            tooth.transform.localScale = new Vector3(.06f, .026f, .014f);
            tooth.GetComponent<MeshRenderer>().sharedMaterial = Art.Metal;
            Destroy(tooth.GetComponent<Collider>());
            return key;
        }

        public void SetAmbientVolume(float volume)
        {
            // Kept intentionally small: the terminal is mostly environmental.
            AudioListener.volume = Mathf.Clamp01(volume);
        }

        private Transform Child(string name)
        {
            var child = new GameObject(name).transform;
            child.SetParent(transform, false);
            return child;
        }

        private Light AddPointLight(string name, Vector3 position, Color color, float range, float intensity,
            bool flicker = false, bool shadows = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(lights, false);
            go.transform.position = position;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.range = range;
            light.intensity = intensity;
            light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            light.shadowStrength = shadows ? .55f : 0f;
            light.renderMode = LightRenderMode.Auto;
            light.bounceIntensity = 0f;
            if (flicker) go.AddComponent<RodoviariaFlicker>();
            roomLights.Add(light);
            LightCount++;
            return light;
        }

        private Light AddSpotLight(string name, Vector3 position, Vector3 direction, Color color, float range,
            float angle, float intensity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(lights, false);
            go.transform.position = position;
            go.transform.rotation = Quaternion.LookRotation(direction);
            var light = go.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = color;
            light.range = range;
            light.spotAngle = angle;
            light.innerSpotAngle = angle * .55f;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            light.bounceIntensity = 0f;
            roomLights.Add(light);
            LightCount++;
            return light;
        }

        private float Range(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());

        private GameObject Model(string name, string label, Vector3 center, Vector3 front, float baseY,
            Color? tint = null, bool collider = true)
        {
            var go = Art.Place(name, models, center, front, 0f, baseY, tint, collider);
            if (go != null)
            {
                go.name = label;
                ModelsPlaced++;
            }
            return go;
        }

        private void OnDestroy()
        {
            if (disposed) return;
            disposed = true;
            if (Art != null) Art.Dispose();
            if (Signs != null) Signs.Dispose();
            if (geo != null) geo.Dispose();
            if (puddleMaterial != null) Destroy(puddleMaterial);
        }
    }

    // Marks one of the repeated closed snack bars. The goal bar also carries
    // the painting; all the others are deliberately interchangeable.
    public sealed class RodoviariaSnackBar : MonoBehaviour
    {
        public int Index;
        public bool IsGoal;
        public Vector3 AisleDirection;
    }
}
