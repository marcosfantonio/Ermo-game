using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ermo
{
    // A sector is a sampling window, never an enclosed park/prefab. Its roads use world coordinates.
    public sealed class BalnearioLayout
    {
        public const float SectorSize = 160, HalfSector = SectorSize/2;
        public const float LowerDeck = .22f, UpperDeck = 3.42f, PoolDepth = .77f, SlidePoolDepth = 2.82f;
        public sealed class Pool
        {
            public Vector2 center, size;
            public float deck;
            public float depth = PoolDepth;
            // Deep pools get a raised wading shelf on their western side; the
            // northern exit spur ends at the supplied treaded pool ladder.
            public float shallowDepth = PoolDepth;
            public bool hasShallowShelf;
            public int shape;
            public int exitEdge = 16;
            public readonly List<Vector2> outline = new List<Vector2>();
            public float Surface => deck-.22f;
            public float Floor => deck-depth;
            public float ShallowEdge => center.x-size.x*.22f;
            public bool OnShallowShelf(Vector2 p) => hasShallowShelf && p.x < ShallowEdge;
            public float FloorAt(Vector2 p) => deck-(OnShallowShelf(p) ? shallowDepth : depth);
            public bool Contains(Vector2 p)
            {
                bool inside = false;
                for (int i = 0, j = outline.Count-1; i < outline.Count; j = i++)
                {
                    Vector2 a = outline[i], b = outline[j];
                    if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x-a.x)*(p.y-a.y)/(b.y-a.y)+a.x) inside = !inside;
                }
                return inside;
            }
            public float EdgeDistance(Vector2 p)
            {
                float distance = float.MaxValue;
                for (int i = 0; i < outline.Count; i++)
                {
                    Vector2 a = outline[i], ab = outline[(i+1)%outline.Count]-a;
                    distance = Mathf.Min(distance,Vector2.Distance(p,a+ab*Mathf.Clamp01(Vector2.Dot(p-a,ab)/ab.sqrMagnitude)));
                }
                return distance;
            }
        }
        public struct Site { public Vector2 position; public float radius, yaw, scale; public int kind; }
        // Deterministic placement of the authored tobogã inside the sector. The
        // geometry consumes this exact plan, so furniture never has to guess
        // where the tower body, stairs and tube mouth sit.
        public sealed class SlidePlan
        {
            public int edgeIndex;
            public Vector3 position;
            public Quaternion rotation;
            public float scale;
            public readonly List<Vector3> path = new List<Vector3>();
            public readonly List<Vector2> footprint = new List<Vector2>();
            public readonly List<Vector2> lowPath = new List<Vector2>();
            public Vector2 mouth;
            public Vector3 approach;
            public float approachYaw;
            public Vector2 specialTable;
            public float specialTableYaw;
            public bool hasSpecialTable;
        }
        public const float SlideFootprintGap = 1f, SlideFlumeGap = 1.6f,
            SlideMouthGap = 1.6f, SlideApproachGap = 2f, SlideClueGap = 2.2f;
        public SlidePlan slidePlan;
        public readonly List<Pool> pools = new List<Pool>();
        public readonly List<Site> sites = new List<Site>();
        public readonly List<List<Vector2>> paths = new List<List<Vector2>>();
        public readonly List<Vector2> kiosks = new List<Vector2>();
        public readonly int seed, theme;
        public readonly Vector2Int coordinate;
        public readonly int slidePool = -1;
        public readonly bool playground, waterfall, raisedGarden;
        public readonly Vector2 tower;
        // The flume kit varies per sector: a taller or shorter tower, more or
        // fewer spiral turns, and an optional open-top run. The arrival keeps
        // the original canonical slide so the first descent stays readable.
        public readonly int slideVariant;
        public readonly float slideHeight;
        public readonly float slideTurns;
        public readonly float slideOpenAt;
        public readonly float slideScale = 1f;
        public readonly bool slideSpecial;
        public const float SpecialSlideDistance = PassageChance.MinimumDistance;
        public const float SpecialSlideChance = PassageChance.BaseChance;
        // A slide sector occurs on average once every four 160 m sectors.
        public const float SpecialSlideSpacing = 640f;
        private readonly System.Random random;
        private readonly int worldHash;
        public bool IsArrival => coordinate == Vector2Int.zero;

        public static Vector2Int Coordinate(Vector2 p) => new Vector2Int(
            Mathf.FloorToInt((p.x+HalfSector)/SectorSize),Mathf.FloorToInt((p.y+HalfSector)/SectorSize));
        public static int Hash(string text)
        {
            unchecked { uint h = 2166136261; foreach (char c in text ?? "ermo-001") h = (h^c)*16777619; return (int)h; }
        }
        public BalnearioLayout(string worldSeed) : this(worldSeed,Vector2Int.zero) { }
        public BalnearioLayout(string worldSeed, Vector2Int cell)
        {
            coordinate = cell; worldHash = Hash(worldSeed);
            unchecked { seed = Hash(worldSeed+"/balneario/"+cell.x+"/"+cell.y); }
            random = new System.Random(seed);
            theme = IsArrival ? 0 : random.Next(4); // lagoons, family, flumes, quiet gardens
            bool slides = IsArrival || theme == 2;
            playground = theme == 1; waterfall = theme == 0;
            // Quiet gardens always have the raised plaza; other non-arrival
            // sectors also get one in a third of cases, raising it from 25% to 50%.
            raisedGarden = theme == 3 || (!IsArrival &&
                (uint)Hash(worldHash+"/praca-elevada/"+coordinate.x+"/"+coordinate.y)%3u == 0);
            if (raisedGarden) kiosks.Add(new Vector2(-28,-60));
            else if (IsArrival || random.Next(3) != 0) kiosks.Add(new Vector2(-35,Range(-64,-58)));
            BuildPromenades();
            if (IsArrival) AddPool(Vector2.zero,new Vector2(Range(26,29),Range(20,22)),0);
            if (slides)
            {
                slidePool = pools.Count;
                AddPool(new Vector2(Range(33,41),Range(-41,-33)),
                    new Vector2(Range(15,18.5f),Range(8.5f,11f)),2);
                pools[slidePool].depth = SlidePoolDepth;
                tower = pools[slidePool].center+new Vector2(20,51);
                // The arrival keeps the canonical closed spiral. Every other
                // slide sector rolls its own model, scale and runout basin.
                if (IsArrival)
                {
                    slideVariant = 1;
                    slideScale = 1f;
                    slideHeight = 11.45f;
                    slideTurns = 1f;
                    slideOpenAt = 1f;
                }
                else
                {
                    int slideHash = Hash(worldHash+"/toboga-variacao/"+
                        coordinate.x+"/"+coordinate.y);
                    // Neighbouring sectors step through different models instead
                    // of relying on a clustered random roll.
                    int variantOffset = (int)(((uint)Hash(worldHash+"/toboga-variante-base")>>4)%3u);
                    int pattern = ((coordinate.x*2+coordinate.y)%3+3)%3;
                    slideVariant = (pattern+variantOffset)%3;
                    slideScale = .93f+((uint)(slideHash >> 9)%1000u)/1000f*.14f;
                    slideHeight = 9.45f + slideVariant * 2.5f;
                    slideTurns = 1.25f + slideVariant * .5f;
                    slideOpenAt = slideVariant == 0 ? 1f : slideVariant == 1 ? .78f : .6f;
                }
                slideSpecial = IsSpecialSlide();
                // The special passage is the low or medium concrete model;
                // the tall open channel stays in ordinary slide sectors.
                if (slideSpecial && !IsArrival)
                {
                    int slideHash = Hash(worldHash+"/toboga-variacao/"+
                        coordinate.x+"/"+coordinate.y);
                    slideVariant = (int)(((uint)slideHash >> 7)&1u);
                }
                if (slideSpecial) slideOpenAt = 1f;
            }
            // Plan the authored tobogã before the remaining pools so every
            // later placement can avoid its real body footprint instead of a
            // sector-sized rectangle.
            if (slidePool >= 0)
                slidePlan = TobogaModel.TryPlan(this,pools[slidePool],slideVariant);
            // Dense pool courtyards: four to five basins per sector, with the
            // paving bands close enough to read as one continuous pool deck.
            int desired = IsArrival ? 4 : random.Next(4,6);
            for (int attempt = 0; attempt < 500 && pools.Count < desired; attempt++)
            {
                Vector2 center = new Vector2(Range(-46,46),Range(-42,32));
                Vector2 size = theme == 3 ? new Vector2(Range(8,13),Range(6,9)) : new Vector2(Range(10,19),Range(8,13));
                float radius = Mathf.Max(size.x,size.y)*1.16f;
                if (Mathf.Abs(center.x)+radius > 62 || center.y-radius < -68 || center.y+radius > 46) continue;
                if (InAttraction(center,radius+4)) continue;
                int shape = theme == 1 ? random.Next(1,3) : (random.Next(5) == 0 ? 2 : 0);
                Pool candidate = MakePool(center,size,shape);
                bool valid = true;
                foreach (Pool pool in pools)
                {
                    float other = Mathf.Max(pool.size.x,pool.size.y)*1.16f;
                    Vector2 poolExit = EdgeMidpoint(pool,pool.exitEdge);
                    Vector2 candidateExit = EdgeMidpoint(candidate,candidate.exitEdge);
                    if (!PoolsClear(candidate,pool,4.5f) ||
                        SegmentDistance(center,poolExit,new Vector2(poolExit.x,66)) < radius+1.5f ||
                        SegmentDistance(pool.center,candidateExit,new Vector2(candidateExit.x,66)) < other+1.5f) valid = false;
                }
                if (valid) pools.Add(candidate);
            }
            AssignDepths();
            // Every pool gets a north exit spur from the flat wall chosen for its ladder.
            foreach (Pool pool in pools)
            {
                Vector2 edge = EdgeMidpoint(pool,pool.exitEdge); var path = new List<Vector2>();
                float end = HorizontalRoad(edge.x);
                for (int i = 0; i <= 16; i++)
                {
                    float u = i/16f;
                    path.Add(new Vector2(edge.x+Mathf.Sin(u*Mathf.PI)*1.5f,Mathf.Lerp(edge.y,end,u)));
                }
                paths.Add(path);
            }
            // Service buildings are occasional stops, not an entrance gate repeated in every tile.
            if (!raisedGarden) foreach (Vector2 kiosk in kiosks)
            {
                Vector2 start = kiosk+Vector2.down*4.5f;
                var servicePath = new List<Vector2>();
                for (int i = 0; i <= 12; i++)
                {
                    float u = i/12f;
                    servicePath.Add(new Vector2(Mathf.Lerp(start.x,VerticalRoad(start.y),u),start.y+Mathf.Sin(u*Mathf.PI)));
                }
                paths.Add(servicePath);
            }
            // Poolside furniture: the same density as before, but the slide
            // pool is sampled twice as often so tables and loungers also wrap
            // the coping faces the authored tower leaves free.
            for (int p = 0; p < pools.Count; p++)
            {
                Pool pool = pools[p];
                int step = p == slidePool ? 2 : 4;
                for (int i = 0; i < pool.outline.Count; i += step)
                {
                    Vector2 edge = pool.outline[i]; Vector2 outward = (edge-pool.center).normalized;
                    TrySite(edge+outward*Range(3.3f,4.5f),i%3 == 0 ? 1 : 0,1.9f,
                        Mathf.Atan2(-outward.x,-outward.y)*Mathf.Rad2Deg,1);
                }
            }
            for (int cluster = 0; cluster < 150; cluster++)
            {
                Vector2 anchor = new Vector2(Range(-74,74),Range(-74,74));
                for (int member = 0; member < 3; member++)
                    TrySite(anchor+new Vector2(Range(-3.2f,3.2f),Range(-3.2f,3.2f)),member == 0 ? 2 : 3,
                        member == 0 ? 1.7f : 1.05f,Range(0,360),Range(.8f,1.35f));
            }
        }
        // The passage is rare and only exists after the player has left the
        // familiar ring around the arrival. It is deterministic per sector, so
        // returning to a discarded sector shows the same special slide.
        private bool IsSpecialSlide()
        {
            if (slidePool < 0 || IsArrival) return false;
            Vector2 point = new Vector2(coordinate.x*SectorSize+tower.x,coordinate.y*SectorSize+tower.y);
            uint roll = (uint)Hash(worldHash+"/toboga-especial/"+coordinate.x+"/"+coordinate.y)%1000u;
            return PassageChance.Rolls(point.magnitude,SpecialSlideSpacing,roll,SpecialSlideDistance,SpecialSlideChance);
        }
        private float Range(float a, float b) => Mathf.Lerp(a,b,(float)random.NextDouble());
        // Depth is derived from seed/coordinate instead of the placement RNG so the
        // furniture and site distribution stay exactly as they were.
        private void AssignDepths()
        {
            for (int i = 0; i < pools.Count; i++)
            {
                var pool = pools[i];
                if (IsArrival && i == 0) continue;          // safe shallow emergence lagoon
                if (i == slidePool)                        // deep flume runout
                {
                    pool.depth = SlidePoolDepth;
                    pool.shallowDepth = .82f;
                    pool.hasShallowShelf = true;
                    continue;
                }
                int hash = unchecked(seed*397 ^ (i+1)*7919 ^ coordinate.x*104729 ^ coordinate.y*1299709);
                float u = ((uint)hash)%1000/1000f;
                switch (theme)
                {
                    case 1: pool.depth = Mathf.Lerp(.55f,.95f,u); break;       // family wading pools
                    case 2: pool.depth = Mathf.Lerp(1.25f,1.9f,u); break;      // flume sector secondary pools
                    case 3: pool.depth = Mathf.Lerp(.8f,1.5f,u); break;        // quiet garden pools
                    default:
                        pool.depth = u < .45f ? Mathf.Lerp(2.2f,3.0f,u/.45f)
                            : Mathf.Lerp(.55f,1.0f,(u-.45f)/.55f);
                        break;
                }
                if (pool.depth >= 1.8f)
                {
                    pool.hasShallowShelf = true;
                    pool.shallowDepth = Mathf.Lerp(.55f,.9f,((uint)(hash>>8))%1000/1000f);
                }
            }
        }
        // Coordinate-independent phase keeps both sides of every sector seam identical.
        private float Phase => (worldHash & 65535)*.001f;
        public float HorizontalRoad(float localX) => 60+10*(float)Math.Sin((coordinate.x*(double)SectorSize+localX)*.017+Phase+coordinate.y*.713);
        public float VerticalRoad(float localZ) => -65+6*(float)Math.Sin((coordinate.y*(double)SectorSize+localZ)*.019+Phase+coordinate.x*.977);
        private void BuildPromenades()
        {
            var horizontal = new List<Vector2>(); var vertical = new List<Vector2>();
            for (int i = 0; i <= 40; i++)
            {
                float p = -HalfSector+i*SectorSize/40;
                horizontal.Add(new Vector2(p,HorizontalRoad(p))); vertical.Add(new Vector2(VerticalRoad(p),p));
            }
            paths.Add(horizontal); paths.Add(vertical);
        }
        private void AddPool(Vector2 center, Vector2 size, int shape) => pools.Add(MakePool(center,size,shape));
        private Pool MakePool(Vector2 center, Vector2 size, int shape)
        {
            var pool = new Pool { center = center, size = size, deck = LowerDeck, shape = shape };
            float phase = Range(-Mathf.PI,Mathf.PI);
            for (int i = 0; i < 64; i++)
            {
                float a = i*Mathf.PI*2/64, x = Mathf.Cos(a), z = Mathf.Sin(a);
                if (shape == 2) { x = Mathf.Sign(x)*Mathf.Pow(Mathf.Abs(x),.42f); z = Mathf.Sign(z)*Mathf.Pow(Mathf.Abs(z),.42f); }
                float bend = Mathf.DeltaAngle(a*Mathf.Rad2Deg,phase*Mathf.Rad2Deg)*Mathf.Deg2Rad;
                float r = shape == 0 ? 1+.09f*Mathf.Cos(2*a+phase)-.35f*Mathf.Exp(-bend*bend/.5f) : 1;
                pool.outline.Add(center+new Vector2(x*size.x,z*size.y)*r);
            }
            pool.exitEdge = BestExitEdge(pool);
            return pool;
        }
        // Pick a nearly straight, convex edge on the north side. Organic pools can
        // have a dent near the old fixed index, which made the ladder sit crooked
        // and away from the wall; this keeps its frame flush with a real wall face.
        public static int BestExitEdge(Pool pool)
        {
            int count = pool.outline.Count;
            if (count < 8) return 0;
            int best = Mathf.Min(16,count-1);
            float bestScore = float.NegativeInfinity;
            int first = Mathf.Max(0,count/8), last = Mathf.Min(count-1,count*3/8);
            for (int i = first; i <= last; i++)
            {
                Vector2 a = pool.outline[i], b = pool.outline[(i+1)%count], c = pool.outline[(i+2)%count];
                Vector2 e0 = b-a, e1 = c-b;
                float l0 = e0.magnitude, l1 = e1.magnitude;
                if (l0 < .20f || l1 < .20f) continue;
                Vector2 t0 = e0/l0, t1 = e1/l1;
                float straight = Vector2.Dot(t0,t1);
                float turn = t0.x*t1.y-t0.y*t1.x;
                if (straight < .50f || turn < -.01f) continue; // skip corners and concave dents
                Vector2 outward = new Vector2(t0.y,-t0.x);
                if (Vector2.Dot(outward,a-pool.center) < 0) outward = -outward;
                if (outward.y < .15f) continue;
                float score = straight*3f + outward.y*2f + Mathf.Min(l0,.8f)*.5f - Mathf.Abs(i-count*2/8)*.02f;
                if (score <= bestScore) continue;
                bestScore = score; best = i;
            }
            return best;
        }
        public static Vector2 EdgeMidpoint(Pool pool, int edge)
        {
            int count = pool.outline.Count;
            edge = ((edge%count)+count)%count;
            return (pool.outline[edge]+pool.outline[(edge+1)%count])*.5f;
        }
        public static Vector2 OutwardNormal(Pool pool, int edge)
        {
            int count = pool.outline.Count;
            edge = ((edge%count)+count)%count;
            Vector2 a = pool.outline[edge], b = pool.outline[(edge+1)%count];
            Vector2 tangent = (b-a).normalized;
            Vector2 outward = new Vector2(tangent.y,-tangent.x);
            if (Vector2.Dot(outward,a-pool.center) < 0) outward = -outward;
            return outward;
        }
        private static bool PoolsClear(Pool a, Pool b, float gap)
        {
            float boundA = Mathf.Max(a.size.x,a.size.y)*1.16f, boundB = Mathf.Max(b.size.x,b.size.y)*1.16f;
            if (Vector2.Distance(a.center,b.center) > boundA+boundB+gap) return true;
            foreach (Vector2 p in a.outline) if (b.Contains(p) || b.EdgeDistance(p) < gap) return false;
            foreach (Vector2 p in b.outline) if (a.Contains(p) || a.EdgeDistance(p) < gap) return false;
            return true;
        }
        public static float DeckAt(Vector2 p) => LowerDeck;
        public static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b-a; return Vector2.Distance(p,a+ab*Mathf.Clamp01(Vector2.Dot(p-a,ab)/Mathf.Max(ab.sqrMagnitude,.000001f)));
        }
        public bool InCirculation(Vector2 p, float radius)
        {
            foreach (var path in paths) for (int i = 1; i < path.Count; i++)
                // Keep the whole footprint (including table/chair/canopy overhang) away from routes.
                if (SegmentDistance(p,path[i-1],path[i]) < radius+2.4f) return true;
            return false;
        }
        // True when a disc at p with the given radius would touch the authored
        // tobogã body, its stair landing, the tube mouth or the special clue.
        public bool BlockedBySlide(Vector2 p, float radius)
        {
            if (slidePlan == null) return false;
            foreach (Vector2 point in slidePlan.footprint)
            {
                float gap = radius+SlideFootprintGap;
                if ((p-point).sqrMagnitude < gap*gap) return true;
            }
            float flume = radius+SlideFlumeGap;
            for (int i = 0; i < slidePlan.lowPath.Count; i++)
            {
                if ((p-slidePlan.lowPath[i]).sqrMagnitude < flume*flume) return true;
                if (i > 0 && SegmentDistance(p,slidePlan.lowPath[i-1],slidePlan.lowPath[i]) < flume) return true;
            }
            Vector2 approach = new Vector2(slidePlan.approach.x,slidePlan.approach.z);
            if (Vector2.Distance(p,approach) < radius+SlideApproachGap) return true;
            if (Vector2.Distance(p,slidePlan.mouth) < radius+SlideMouthGap) return true;
            if (slidePlan.hasSpecialTable && Vector2.Distance(p,slidePlan.specialTable) < radius+SlideClueGap) return true;
            return false;
        }
        public bool InAttraction(Vector2 p, float radius)
        {
            if (raisedGarden && p.x > -42-radius && p.x < 12+radius && p.y > -70-radius && p.y < -48+radius) return true;
            if (BlockedBySlide(p,radius)) return true;
            foreach (Vector2 kiosk in kiosks) if (Vector2.Distance(p,kiosk) < radius+7.5f) return true;
            return false;
        }
        private void TrySite(Vector2 p, int kind, float radius, float yaw, float scale)
        {
            if (Mathf.Abs(p.x)+radius > 76 || Mathf.Abs(p.y)+radius > 76 || InCirculation(p,radius) || InAttraction(p,radius)) return;
            foreach (Pool pool in pools)
                if (pool.Contains(p) || pool.EdgeDistance(p) < radius+.6f ||
                    (kind >= 2 && pool.EdgeDistance(p) < radius+6)) return;
            foreach (Site site in sites) if (Vector2.Distance(p,site.position) < radius+site.radius+.5f) return;
            sites.Add(new Site { position = p, kind = kind, radius = radius, yaw = yaw, scale = scale });
        }
        public bool IsWater(Vector3 feet)
        {
            Vector2 p = new Vector2(feet.x,feet.z);
            foreach (Pool pool in pools) if (feet.y < pool.Surface+.08f && feet.y > pool.FloorAt(p)-.2f && pool.Contains(p)) return true;
            return false;
        }
        public void Validate()
        {
            if (IsArrival && (!pools[0].Contains(Vector2.zero) || pools[0].EdgeDistance(Vector2.zero) < 10))
                throw new InvalidOperationException("Arrival must be inside the unobstructed lagoon.");
            foreach (Pool pool in pools) foreach (Vector2 p in pool.outline)
                if (Mathf.Abs(p.x) > 70 || Mathf.Abs(p.y) > 70) throw new InvalidOperationException("Pool crosses sector ownership.");
            for (int i = 0; i < pools.Count; i++) for (int j = i+1; j < pools.Count; j++)
                if (!PoolsClear(pools[i],pools[j],.5f)) throw new InvalidOperationException("Pool basins overlap.");
            if (slidePlan != null)
            {
                foreach (Vector2 p in slidePlan.footprint)
                {
                    if (Mathf.Abs(p.x) > 78 || Mathf.Abs(p.y) > 78) throw new InvalidOperationException("Slide body crosses sector ownership.");
                    for (int i = 0; i < pools.Count; i++)
                    {
                        if (i == slidePool) continue;
                        Pool pool = pools[i];
                        if (pool.Contains(p) || pool.EdgeDistance(p) < .5f) throw new InvalidOperationException("Slide body overlaps another pool.");
                    }
                }
            }
            for (int i = 0; i < sites.Count; i++)
            {
                Site a = sites[i];
                if (InCirculation(a.position,a.radius) || InAttraction(a.position,a.radius)) throw new InvalidOperationException("Blocked route/attraction.");
                foreach (Pool pool in pools) if (pool.Contains(a.position) || pool.EdgeDistance(a.position) < a.radius+.59f)
                    throw new InvalidOperationException("Blocked pool coping.");
                for (int j = i+1; j < sites.Count; j++) if (Vector2.Distance(a.position,sites[j].position) < a.radius+sites[j].radius+.49f)
                    throw new InvalidOperationException("Overlapping decoration.");
            }
        }
    }
}
