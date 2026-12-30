using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ermo
{
    // All meshes/textures are owned by the destination and released when its seed changes.
    public sealed partial class BalnearioGeometry
    {
        private readonly Transform root;
        private readonly BalnearioLayout layout;
        private readonly List<Object> owned;
        private readonly List<Object> materialResources;
        private readonly Dictionary<string,Material> sharedMaterials;
        private readonly Material paving, tile, coping, stone, grass, wood, thatch, white, metal, leaf, shrub, arbusto, orange, blue, yellow, red, water, specialWater;
        private readonly System.Random random;
        private readonly AudioClip cascadeClip;
        private readonly GameObject poolLadderModel;
        private readonly GameObject chairModel;
        private readonly GameObject coqueiroModel;
        private readonly GameObject arbustoModel;
        private readonly GameObject quiosqueModel;
        private readonly List<Vector2> radioPositions = new List<Vector2>();
        // The special tower casts no shadow: a patch of sunlight on the pool
        // where the tower should darken it is the quiet wrongness that marks it.
        private readonly List<Transform> shadowless = new List<Transform>();
        private const float RadioMinDistance = 20f;
        private const float ChairScale = 1.25f;
        private const float PoolLadderScale = .22f;
        // Push the visual ladder toward the coping so its treads hug the wall.
        private const float PoolLadderWallOffset = -.22f;
        // Keep the ladder raised above the coping/deck instead of sunk into it.
        private const float PoolLadderLift = .10f;
        // Tread heights below the deck, measured on the supplied Blender model.
        private static readonly float[] PoolLadderTreadDrops = { .55f, .286f, .022f };
        public BalnearioGeometry(Transform parent, BalnearioLayout plan, List<Object> resources,
            Dictionary<string,Material> shared = null, List<Object> paletteResources = null, AudioClip cascade = null)
        {
            root = parent; layout = plan; owned = resources; random = new System.Random(plan.seed);
            cascadeClip = cascade;
            poolLadderModel = Resources.Load<GameObject>("Ermo/escada_piscina");
            chairModel = Resources.Load<GameObject>("Ermo/cadeira_plastico");
            coqueiroModel = Resources.Load<GameObject>("Ermo/coqueiro");
            arbustoModel = Resources.Load<GameObject>("Ermo/Arbusto/arbusto");
            quiosqueModel = Resources.Load<GameObject>("Ermo/Quiosque/quiosque");
            sharedMaterials = shared ?? new Dictionary<string,Material>(); materialResources = paletteResources ?? resources;
            paving = Material("Warm non-slip paving",new Color(.93f,.83f,.61f),"paving");
            paving.SetFloat("_DepthBias",-3);
            tile = Material("Blue ceramic mosaic",new Color(.05f,.62f,.74f),"tile");
            tile.SetFloat("_Cull",0);
            coping = Material("Ivory rounded coping",new Color(.99f,.94f,.78f),"paving");
            stone = Material("Irregular stone retaining walls",new Color(.72f,.61f,.42f),"stone");
            grass = Material("Tropical planted beds",new Color(.30f,.53f,.11f),"grass");
            wood = Material("Weathered timber",new Color(.42f,.28f,.13f),"wood");
            thatch = Material("Palm thatch",new Color(.56f,.40f,.17f),"thatch");
            thatch.SetFloat("_Cull",0);
            white = Material("White plastic furniture",new Color(.98f,.99f,.94f));
            metal = Material("Galvanised slide supports",new Color(.70f,.78f,.78f));
            leaf = Material("Palm fronds",new Color(.26f,.52f,.09f)); leaf.SetFloat("_Cull",0);
            shrub = Material("Dense tropical foliage",new Color(.17f,.42f,.08f));
            arbusto = Material("Authored caatinga shrub",Color.white);
            arbusto.SetFloat("_Cull",0);
            orange = Material("Orange fibreglass",new Color(1f,.38f,.03f));
            blue = Material("Turquoise fibreglass",new Color(.02f,.68f,.88f));
            yellow = Material("Sun yellow",new Color(1f,.83f,.05f));
            red = Material("Faded coral",new Color(.93f,.18f,.08f));
            orange.SetFloat("_Cull",0); blue.SetFloat("_Cull",0); yellow.SetFloat("_Cull",0);
            if (!sharedMaterials.TryGetValue("Pool water",out water))
            {
                water = new Material(Resources.Load<Shader>("Ermo/Water/PoolWater")) { name = "Clear chlorinated pool water" };
                materialResources.Add(water); sharedMaterials.Add("Pool water",water);
            }
            if (!sharedMaterials.TryGetValue("Special slide pool water",out specialWater))
            {
                specialWater = new Material(water) { name = "Fanta orange special slide pool water" };
                specialWater.SetColor("_BaseColor",new Color(1f,.58f,.03f,1f));
                specialWater.SetColor("_DepthColor",new Color(.78f,.32f,0f,1f));
                specialWater.SetColor("_EmissionColor",new Color(1f,.55f,.03f,1f));
                specialWater.SetFloat("_Emission",1.3f);
                specialWater.SetFloat("_Opacity",.78f);
                materialResources.Add(specialWater); sharedMaterials.Add("Special slide pool water",specialWater);
            }
        }
        private float Range(float a, float b) => Mathf.Lerp(a,b,(float)random.NextDouble());
        private Material Material(string name, Color color, string texture = null)
        {
            if (sharedMaterials.TryGetValue(name,out var existing)) return existing;
            var material = new Material(Resources.Load<Shader>("Ermo/BalnearioSurface")) { name = name };
            material.enableInstancing = true;
            material.SetColor("_BaseColor",color); materialResources.Add(material); sharedMaterials.Add(name,material);
            if (texture != null) material.SetTexture("_MainTex",Texture(texture));
            return material;
        }
        private Material TexturedMaterial(string name, string texturePath, bool doubleSided = false)
        {
            if (sharedMaterials.TryGetValue(name,out var existing)) return existing;
            var material = new Material(Resources.Load<Shader>("Ermo/BalnearioSurface")) { name = name };
            material.enableInstancing = true;
            material.SetColor("_BaseColor",Color.white);
            if (doubleSided) material.SetFloat("_Cull",0);
            var texture = Resources.Load<Texture2D>(texturePath);
            if (texture != null)
            {
                texture.filterMode = FilterMode.Point;
                texture.wrapMode = TextureWrapMode.Repeat;
                material.SetTexture("_MainTex",texture);
            }
            materialResources.Add(material); sharedMaterials.Add(name,material);
            return material;
        }
        private Texture2D Texture(string kind)
        {
            const int size = 128;
            var texture = new Texture2D(size,size,TextureFormat.RGB24,false) { name = "Balneario / "+kind,
                wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            var pixels = new Color[size*size];
            for (int z = 0; z < size; z++) for (int x = 0; x < size; x++)
            {
                float noise = Mathf.PerlinNoise(x*.2f,z*.2f), value = .85f+noise*.22f;
                if (kind == "tile") value = x%16 < 1 || z%16 < 1 ? .55f : .85f+.15f*noise;
                if (kind == "paving") value = x%64 < 1 || (z+(x/64)*32)%64 < 1 ? .68f : .9f+.1f*noise;
                if (kind == "wood" || kind == "thatch") value = .7f+.3f*Mathf.PerlinNoise(x*.5f,z*.035f);
                if (kind == "stone")
                {
                    // Periodic jittered Voronoi with mortar; no photograph pasted over the geometry.
                    Vector2 p = new Vector2(x,z)/size*8;
                    int cx = Mathf.FloorToInt(p.x), cz = Mathf.FloorToInt(p.y);
                    float first = 100, second = 100, tint = 0;
                    for (int dz = -1; dz <= 1; dz++) for (int dx = -1; dx <= 1; dx++)
                    {
                        int sx = cx+dx, sz = cz+dz;
                        float h = Mathf.Repeat(Mathf.Sin((sx+8)%8*127.1f+(sz+8)%8*311.7f)*43758.5f,1);
                        float h2 = Mathf.Repeat(h*17.37f,1);
                        float distance = Vector2.Distance(p,new Vector2(sx+.2f+h*.6f,sz+.2f+h2*.6f));
                        if (distance < first) { second = first; first = distance; tint = h; }
                        else second = Mathf.Min(second,distance);
                    }
                    value = second-first < .065f ? .52f : .68f+tint*.4f+noise*.12f;
                }
                pixels[z*size+x] = new Color(value,value,value);
            }
            texture.SetPixels(pixels); texture.Apply(false,true); materialResources.Add(texture); return texture;
        }
        private Transform Group(string name, Vector3 position, float yaw = 0)
        {
            var go = new GameObject(name); go.transform.SetParent(root,false);
            go.transform.localPosition = position; go.transform.localRotation = Quaternion.Euler(0,yaw,0);
            return go.transform;
        }
        private GameObject Primitive(string name, PrimitiveType type, Transform parent, Vector3 position, Vector3 scale, Material mat, bool solid = true)
        {
            var go = GameObject.CreatePrimitive(type); go.name = name; go.transform.SetParent(parent,false);
            go.transform.localPosition = position; go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!solid) { var c = go.GetComponent<Collider>(); c.enabled = false; Object.Destroy(c); }
            return go;
        }
        private GameObject Box(string name, Transform parent, Vector3 p, Vector3 size, Material mat, bool solid = true)
            => Primitive(name,PrimitiveType.Cube,parent,p,size,mat,solid);
        private void Pole(string name, Transform parent, Vector3 a, Vector3 b, float radius, Material mat, bool solid = false)
        {
            var go = Primitive(name,PrimitiveType.Cylinder,parent,(a+b)*.5f,new Vector3(radius*2,(b-a).magnitude*.5f,radius*2),mat,solid);
            go.transform.localRotation = Quaternion.FromToRotation(Vector3.up,b-a);
        }
        private GameObject MeshObject(string name, Transform parent, List<Vector3> vertices, List<int> triangles, Material mat, bool solid = false)
        {
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices); mesh.SetTriangles(triangles,0);
            var uv = new List<Vector2>(); var colors = new List<Color>();
            foreach (Vector3 v in vertices) { uv.Add(new Vector2(v.x+v.y*.35f,v.z+v.y*.6f)); colors.Add(Color.white); }
            mesh.SetUVs(0,uv); mesh.SetColors(colors); mesh.RecalculateNormals(); mesh.RecalculateBounds(); owned.Add(mesh);
            var go = new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer)); go.transform.SetParent(parent,false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh; go.GetComponent<Renderer>().sharedMaterial = mat;
            if (solid) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }
        private static void Quad(List<Vector3> v, List<int> t, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int i = v.Count; v.Add(a); v.Add(b); v.Add(c); v.Add(d); t.AddRange(new[] { i,i+1,i+2,i,i+2,i+3 });
        }
        private static Vector3 At(Vector2 p, float y) => new Vector3(p.x,y,p.y);
        public void Build()
        {
            foreach (int step in BuildSteps()) { }
        }
        public IEnumerable<int> BuildSteps()
        {
            layout.Validate();
            foreach (int step in BuildDeckSteps(-BalnearioLayout.HalfSector,BalnearioLayout.HalfSector,BalnearioLayout.LowerDeck))
                yield return 0;
            BuildPaths();
            for (int p = 0; p < layout.pools.Count; p++)
            {
                var pool = layout.pools[p];
                BuildPool(pool); BuildPoolDeck(pool,p); yield return 0;
            }
            if (layout.slidePool >= 0) { BuildSlides(); yield return 0; }
            if (layout.raisedGarden) BuildRaisedGarden();
            foreach (Vector2 kiosk in layout.kiosks) BuildKiosk(kiosk,layout.IsArrival ? "Guichê / informações" : "Lanchonete");
            for (int i = 0; i < layout.sites.Count; i++)
            {
                var site = layout.sites[i];
                var group = Group(site.kind < 2 ? "Poolside furniture" : "Planted island",At(site.position,BalnearioLayout.DeckAt(site.position)),site.yaw);
                if (site.kind == 0) Table(group);
                else if (site.kind == 1) { Lounger(group,new Vector3(-.8f,0,0)); Lounger(group,new Vector3(.8f,0,0)); }
                else if (site.kind == 2) Palm(group,site.scale);
                else Bush(group,site.scale);
                if (i%6 == 5) yield return 0;
            }
            if (layout.playground && layout.pools.Count > 0)
            {
                Mushroom(layout.pools[0],new Vector2(-4,0),1.6f);
                Mushroom(layout.pools[0],new Vector2(4,2),1.15f);
            }
            BuildWaterPlay(); yield return 0;
            foreach (int step in BatchRenderersSteps()) yield return 0;
        }
        private IEnumerable<int> BuildDeckSteps(float minZ, float maxZ, float y)
        {
            // Subtract each star-shaped pool as a fan of convex triangles. This leaves real holes,
            // including concave kidney outlines, instead of hiding a solid plane under water.
            var vertices = new List<Vector3>(); var triangles = new List<int>();
            var cutouts = new List<BalnearioLayout.Pool>();
            foreach (var pool in layout.pools)
            {
                var cutout = new BalnearioLayout.Pool { center = pool.center, size = pool.size+Vector2.one*7, deck = pool.deck };
                for (int i = 0; i < pool.outline.Count; i++)
                {
                    Vector2 p = pool.outline[i]; cutout.outline.Add(p+(p-pool.center).normalized*PavingWidth(i));
                }
                cutouts.Add(cutout);
            }
            for (float z = minZ; z < maxZ; z += 4)
            {
                for (float x = -BalnearioLayout.HalfSector; x < BalnearioLayout.HalfSector; x += 4)
                {
                float endZ = Mathf.Min(z+4,maxZ);
                var pieces = new List<List<Vector2>> { new List<Vector2> { new Vector2(x,z),new Vector2(x+4,z),new Vector2(x+4,endZ),new Vector2(x,endZ) } };
                foreach (var pool in cutouts)
                {
                    if (Mathf.Abs(pool.deck-y) > .1f || Mathf.Abs(x+2-pool.center.x) > pool.size.x*1.4f+5 ||
                        Mathf.Abs(z+2-pool.center.y) > pool.size.y*1.4f+5) continue;
                    Vector2 cellCenter = new Vector2(x+2,(z+endZ)*.5f);
                    float cellRadius = new Vector2(2,(endZ-z)*.5f).magnitude;
                    if (pool.EdgeDistance(cellCenter) > cellRadius+.001f)
                    {
                        if (pool.Contains(cellCenter)) { pieces.Clear(); break; }
                        continue;
                    }
                    for (int edge = 0; edge < pool.outline.Count && pieces.Count > 0; edge++)
                    {
                        var cut = new[] { pool.center,pool.outline[edge],pool.outline[(edge+1)%pool.outline.Count] };
                        var next = new List<List<Vector2>>();
                        foreach (var piece in pieces) SubtractTriangle(piece,cut,next);
                        pieces = next;
                    }
                }
                foreach (var piece in pieces)
                {
                    if (piece.Count < 3) continue;
                    int start = vertices.Count;
                    foreach (Vector2 p in piece) vertices.Add(At(p,y));
                    for (int i = 1; i < piece.Count-1; i++)
                        if (Mathf.Abs(Cross(piece[i]-piece[0],piece[i+1]-piece[0])) > .00001f)
                            triangles.AddRange(new[] { start,start+i+1,start+i });
                }
                }
                yield return 0;
            }
            MeshObject("Continuous garden ground / real pool cutouts",root,vertices,triangles,grass,true);
        }
        private void BuildPoolDeck(BalnearioLayout.Pool pool,int index)
        {
            // Dense courtyards let neighbouring paving rings overlap; a tiny
            // per-pool lift keeps the shared paving material from z-fighting
            // while staying under the promenades (+.012) and the coping.
            float y = pool.deck+index*.0012f;
            var v = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i < pool.outline.Count; i++)
            {
                int j = (i+1)%pool.outline.Count;
                Vector2 a = pool.outline[i], b = pool.outline[j];
                Vector2 da = (a-pool.center).normalized, db = (b-pool.center).normalized;
                float wa = PavingWidth(i), wb = PavingWidth(j);
                Quad(v,t,At(a,y),At(b,y),At(b+db*wb,y),At(a+da*wa,y));
            }
            MeshObject("Organic sandstone pool surround",root,v,t,paving,true);
        }
        private float PavingWidth(int i) => 6+.7f*Mathf.Sin(i*.19f+layout.seed%11);
        private void BuildPaths()
        {
            var v = new List<Vector3>(); var t = new List<int>();
            for (int pathIndex = 0; pathIndex < layout.paths.Count; pathIndex++)
            {
                var path = layout.paths[pathIndex];
                float pathY = LowerPath+pathIndex*.0015f;
                for (int i = pathIndex < 2 ? 1 : 2; i < path.Count; i++)
                {
                    Vector2 a = path[i-1], b = path[i];
                    // Cardinal offsets at shared edges give matching cross-sections between sectors.
                    Vector2 right = pathIndex == 0 ? Vector2.up*2 : pathIndex == 1 ? Vector2.right*2 :
                        new Vector2((b-a).normalized.y,-(b-a).normalized.x)*2;
                    Quad(v,t,At(a-right,pathY),At(b-right,pathY),At(b+right,pathY),At(a+right,pathY));
                }
            }
            // Some strips wind clockwise and others counterclockwise; paving is two-sided.
            paving.SetFloat("_Cull",0);
            MeshObject("Winding connected promenades",root,v,t,paving,true);
        }
        private const float LowerPath = BalnearioLayout.LowerDeck+.012f;
        private static float Cross(Vector2 a, Vector2 b) => a.x*b.y-a.y*b.x;
        private static List<Vector2> Clip(List<Vector2> polygon, Vector2 a, Vector2 b, bool inside)
        {
            var result = new List<Vector2>();
            for (int i = 0; i < polygon.Count; i++)
            {
                Vector2 p = polygon[i], q = polygon[(i+1)%polygon.Count];
                float dp = Cross(b-a,p-a), dq = Cross(b-a,q-a);
                bool pIn = inside ? dp >= 0 : dp <= 0, qIn = inside ? dq >= 0 : dq <= 0;
                if (pIn) AddDistinct(result,p);
                if (pIn != qIn) AddDistinct(result,Vector2.Lerp(p,q,dp/(dp-dq)));
            }
            if (result.Count > 1 && (result[0]-result[result.Count-1]).sqrMagnitude < .00000001f) result.RemoveAt(result.Count-1);
            float area = 0;
            for (int i = 1; i < result.Count-1; i++) area += Cross(result[i]-result[0],result[i+1]-result[0]);
            // Reject zero-area boundary fragments immediately. Retaining them through successive
            // fan cuts can multiply collinear polygons and exhaust memory during preload.
            if (Mathf.Abs(area) < .00001f) result.Clear();
            return result;
        }
        private static void AddDistinct(List<Vector2> points, Vector2 p)
        {
            if (points.Count == 0 || (points[points.Count-1]-p).sqrMagnitude > .00000001f) points.Add(p);
        }
        private static void SubtractTriangle(List<Vector2> polygon, Vector2[] cut, List<List<Vector2>> output)
        {
            var remaining = polygon;
            for (int i = 0; i < 3 && remaining.Count >= 3; i++)
            {
                var outside = Clip(remaining,cut[i],cut[(i+1)%3],false);
                if (outside.Count >= 3) output.Add(outside);
                remaining = Clip(remaining,cut[i],cut[(i+1)%3],true);
            }
        }
        private void BuildPool(BalnearioLayout.Pool pool)
        {
            var floorV = new List<Vector3> { At(pool.center,pool.Floor) }; var floorT = new List<int>();
            foreach (Vector2 p in pool.outline) floorV.Add(At(p,pool.Floor));
            for (int i = 0; i < pool.outline.Count; i++) floorT.AddRange(new[] { 0,1+(i+1)%pool.outline.Count,1+i });
            MeshObject("Mosaic basin / walkable shallow floor",root,floorV,floorT,tile,true);
            var waterV = new List<Vector3>();
            foreach (Vector3 p in floorV) waterV.Add(new Vector3(p.x,pool.Surface,p.z));
            bool specialPool = layout.slideSpecial && layout.slidePool >= 0 && pool == layout.pools[layout.slidePool];
            MeshObject("Bounded swimming pool water",root,waterV,floorT,specialPool ? specialWater : water);
            var wallV = new List<Vector3>(); var wallT = new List<int>();
            var rimV = new List<Vector3>(); var rimT = new List<int>();
            for (int i = 0; i < pool.outline.Count; i++)
            {
                Vector2 a = pool.outline[i], b = pool.outline[(i+1)%pool.outline.Count];
                Vector2 oa = a+(a-pool.center).normalized*.36f, ob = b+(b-pool.center).normalized*.36f;
                Quad(wallV,wallT,At(a,pool.Floor),At(b,pool.Floor),At(b,pool.deck),At(a,pool.deck));
                Quad(rimV,rimT,At(a,pool.deck+.025f),At(b,pool.deck+.025f),At(ob,pool.deck+.025f),At(oa,pool.deck+.025f));
            }
            MeshObject("Blue mosaic pool walls",root,wallV,wallT,tile,true);
            MeshObject("Continuous ivory coping",root,rimV,rimT,coping);
            if (pool.hasShallowShelf && pool.shallowDepth < pool.depth-.25f) BuildShallowShelf(pool);
            // The reserved northern exit is the supplied treaded ladder; there
            // are no longer submerged stair blocks competing with it.
            BuildPoolLadder(pool);
        }
        private void BuildShallowShelf(BalnearioLayout.Pool pool)
        {
            float edgeX = pool.ShallowEdge, y = pool.deck-pool.shallowDepth;
            var shelf = Clip(pool.outline,new Vector2(edgeX,-1000),new Vector2(edgeX,1000),true);
            if (shelf.Count < 3) return;
            Vector2 center = Vector2.zero;
            foreach (Vector2 p in shelf) center += p;
            center /= shelf.Count;
            var fv = new List<Vector3> { At(center,y) }; var ft = new List<int>();
            foreach (Vector2 p in shelf) fv.Add(At(p,y));
            for (int i = 0; i < shelf.Count; i++) ft.AddRange(new[] { 0,1+(i+1)%shelf.Count,1+i });
            MeshObject("Raised mosaic wading shelf",root,fv,ft,tile,true);
            // Tile the vertical lip so the shallow-to-deep drop reads as a real pool shelf.
            Vector2 a = shelf[0], b = shelf[0];
            float farthest = -1;
            foreach (Vector2 p in shelf) if (Mathf.Abs(p.x-edgeX) < .002f)
                foreach (Vector2 q in shelf) if (Mathf.Abs(q.x-edgeX) < .002f && (p-q).sqrMagnitude > farthest)
                { farthest = (p-q).sqrMagnitude; a = p; b = q; }
            if (farthest <= 0) return;
            // A solid lip closes the shelf edge from both sides instead of a single quad.
            float drop = y-pool.Floor, length = Vector2.Distance(a,b);
            var lip = Box("Wading shelf lip",root,At((a+b)*.5f,pool.Floor+drop*.5f),
                new Vector3(.10f,drop,length),tile);
            lip.transform.localRotation = Quaternion.LookRotation(new Vector3(b.x-a.x,0,b.y-a.y).normalized,Vector3.up);
        }
        private void BuildPoolLadder(BalnearioLayout.Pool pool)
        {
            // Anchor on the middle of a straight wall face, using that face's
            // normal instead of the radial direction, so the ladder sits flush.
            Vector2 edge = BalnearioLayout.EdgeMidpoint(pool,pool.exitEdge);
            Vector2 inward = -BalnearioLayout.OutwardNormal(pool,pool.exitEdge);
            var ladder = Group("Pool ladder",At(edge,pool.Floor),Mathf.Atan2(inward.x,inward.y)*Mathf.Rad2Deg);
            if (poolLadderModel != null)
            {
                // Supplied metal/plastic ladder, mounted at the coping. The
                // imported model's treads sit on -X, which must face pool +Z.
                var model = Object.Instantiate(poolLadderModel,ladder,false);
                model.name = "Moulded pool ladder — metal / plastic";
                model.transform.localPosition = new Vector3(0,pool.depth+PoolLadderLift,PoolLadderWallOffset);
                model.transform.localRotation = Quaternion.Euler(0,-90,0);
                model.transform.localScale = Vector3.one*PoolLadderScale;
                foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>())
                {
                    bool plasticTread = renderer.name.IndexOf("Degrais",System.StringComparison.OrdinalIgnoreCase) >= 0;
                    renderer.sharedMaterial = plasticTread ? white : metal;
                    renderer.shadowCastingMode = ShadowCastingMode.On;
                    renderer.receiveShadows = true;
                }
            }
            else
            {
                // Asset-free fallback so a missing import never removes the exit.
                float top = pool.depth+.98f;
                foreach (float x in new[] { -.42f,.42f })
                {
                    Pole("Stainless ladder rail",ladder,new Vector3(x,0,.16f),new Vector3(x,top,.16f),.045f,metal);
                    Pole("Ladder grab end",ladder,new Vector3(x,top,.16f),new Vector3(x,top+.04f,-.46f),.045f,metal);
                    Box("Ladder deck anchor",ladder,new Vector3(x,pool.depth+.02f,-.30f),new Vector3(.20f,.045f,.52f),metal,false);
                }
                Pole("Ladder top grab",ladder,new Vector3(-.42f,top,.16f),new Vector3(.42f,top,.16f),.045f,metal);
                int rungs = Mathf.Max(3,Mathf.FloorToInt(pool.depth/.30f));
                for (int i = 0; i <= rungs; i++)
                {
                    float y = Mathf.Lerp(.16f,pool.depth+.05f,i/(float)rungs);
                    Pole("Ladder rung",ladder,new Vector3(-.42f,y,.16f),new Vector3(.42f,y,.16f),.034f,metal);
                }
            }
            var treads = new float[PoolLadderTreadDrops.Length];
            for (int i = 0; i < treads.Length; i++) treads[i] = pool.depth+PoolLadderLift-PoolLadderTreadDrops[i];
            ladder.gameObject.AddComponent<PoolLadderAccess>().Initialize(pool.depth,treads,layout.coordinate);
        }
        private void Fence(Vector3 a, Vector3 b)
        {
            int count = Mathf.CeilToInt(Vector3.Distance(a,b)/2.8f);
            for (int i = 0; i <= count; i++)
            {
                Vector3 p = Vector3.Lerp(a,b,i/(float)count);
                Pole("Timber fence post",root,p,p+Vector3.up*1.12f,.065f,wood);
            }
            Pole("Upper rail",root,a+Vector3.up,b+Vector3.up,.055f,wood);
            Pole("Lower rail",root,a+Vector3.up*.45f,b+Vector3.up*.45f,.045f,wood);
            // Continuous collision prevents falling out between decorative posts.
            Vector3 direction = b-a;
            var barrier = new GameObject("Fence collision",typeof(BoxCollider)); barrier.transform.SetParent(root,false);
            barrier.transform.localPosition = (a+b)*.5f+Vector3.up*.6f;
            barrier.transform.localRotation = Quaternion.LookRotation(direction.normalized,Vector3.up);
            barrier.GetComponent<BoxCollider>().size = new Vector3(.16f,1.2f,direction.magnitude);
        }
        private void BuildRaisedGarden()
        {
            Box("Local stone terrace",root,new Vector3(-28,1.81f,-60),new Vector3(24,3.18f,16),stone);
            Box("Terrace sandstone paving",root,new Vector3(-28,3.41f,-60),new Vector3(24,.02f,16),paving);
            var v = new List<Vector3>(); var t = new List<int>();
            Vector3 rampTopA = new Vector3(-16,3.42f,-62), rampTopB = new Vector3(-16,3.42f,-58);
            Vector3 rampBottomA = new Vector3(8,.22f,-62), rampBottomB = new Vector3(8,.22f,-58);
            Quad(v,t,rampTopA,rampTopB,rampBottomB,rampBottomA);
            MeshObject("Local garden access ramp",root,v,t,paving,true);
            var sideV = new List<Vector3>(); var sideT = new List<int>();
            // Close the wedge under the ramp with stone retaining walls on both sides.
            sideV.Add(new Vector3(-16,3.42f,-62)); sideV.Add(new Vector3(8,.22f,-62)); sideV.Add(new Vector3(-16,.22f,-62));
            sideT.AddRange(new[] { 0,1,2 });
            sideV.Add(new Vector3(-16,3.42f,-58)); sideV.Add(new Vector3(-16,.22f,-58)); sideV.Add(new Vector3(8,.22f,-58));
            sideT.AddRange(new[] { 3,4,5 });
            MeshObject("Local garden ramp retaining walls",root,sideV,sideT,stone,true);
            Fence(new Vector3(-16,3.42f,-62),new Vector3(8,.22f,-62));
            Fence(new Vector3(-16,3.42f,-58),new Vector3(8,.22f,-58));
            Fence(new Vector3(-40,3.42f,-68),new Vector3(-16,3.42f,-68));
            Fence(new Vector3(-40,3.42f,-52),new Vector3(-16,3.42f,-52));
            Fence(new Vector3(-40,3.42f,-68),new Vector3(-40,3.42f,-52));
        }
        private void Table(Transform group)
        {
            Primitive("Round white table",PrimitiveType.Cylinder,group,new Vector3(0,.76f,0),new Vector3(1.05f,.055f,1.05f),white);
            Pole("Table pedestal",group,Vector3.zero,Vector3.up*.75f,.09f,white);
            Umbrella(group,2.45f,1.8f,random.Next(3) == 0 ? thatch : (random.Next(2) == 0 ? blue : yellow));
            for (int i = 0; i < 4; i++)
            {
                float a = i*Mathf.PI*.5f;
                var seat = new GameObject("White plastic chair").transform; seat.SetParent(group,false);
                seat.localPosition = new Vector3(Mathf.Sin(a)*1.05f,0,Mathf.Cos(a)*1.05f);
                seat.localRotation = Quaternion.Euler(0,i*90+180,0);
                if (chairModel != null)
                {
                    var model = Object.Instantiate(chairModel,seat,false);
                    model.name = "Authored white plastic chair";
                    model.transform.localPosition = Vector3.zero;
                    // Keep the FBX importer's root rotation: the single-mesh chair
                    // stores Blender's Z-up orientation there. Overriding it lays
                    // the chairs over.
                    model.transform.localScale *= ChairScale;
                    foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        renderer.sharedMaterial = white;
                        renderer.shadowCastingMode = ShadowCastingMode.On;
                        renderer.receiveShadows = true;
                    }
                    var collider = seat.gameObject.AddComponent<BoxCollider>();
                    collider.center = new Vector3(0,.45f*ChairScale,0); collider.size = new Vector3(.47f,.07f,.46f)*ChairScale;
                }
                else
                {
                    Box("Seat",seat,new Vector3(0,.45f,0),new Vector3(.47f,.07f,.46f),white);
                    for (int slat = -1; slat <= 1; slat++)
                        Box("Open plastic back slat",seat,new Vector3(slat*.16f,.74f,-.2f),new Vector3(.055f,.54f,.055f),white,false);
                    Box("Chair back rim",seat,new Vector3(0,1,-.2f),new Vector3(.47f,.055f,.06f),white,false);
                    foreach (float x in new[] { -.19f,.19f }) foreach (float z in new[] { -.17f,.17f })
                        Pole("Chair leg",seat,new Vector3(x,0,z),new Vector3(x,.44f,z),.025f,white);
                }
                seat.gameObject.AddComponent<BalnearioSeat>().Initialize(chairModel != null ? 1.32f : 1.22f,layout.coordinate);
            }
            // Separate hash: radios do not perturb the existing furniture/layout RNG.
            int hash = unchecked(layout.seed*397 ^ Mathf.RoundToInt(group.localPosition.x*31) ^ Mathf.RoundToInt(group.localPosition.z*131));
            Vector2 table = new Vector2(group.localPosition.x,group.localPosition.z);
            if ((uint)hash%100 < 18 &&
                Mathf.Abs(table.x) <= BalnearioLayout.HalfSector-20f &&
                Mathf.Abs(table.y) <= BalnearioLayout.HalfSector-20f)
            {
                bool tooClose = false;
                foreach (Vector2 other in radioPositions)
                    if ((other-table).sqrMagnitude < RadioMinDistance*RadioMinDistance) { tooClose = true; break; }
                if (!tooClose)
                {
                    radioPositions.Add(table);
                    var radio = new GameObject("Small tabletop radio").transform; radio.SetParent(group,false);
                    radio.localPosition = new Vector3(.24f,.815f,.08f); radio.localRotation = Quaternion.Euler(0,hash%360,0);
                    Box("Radio casing",radio,new Vector3(0,.105f,0),new Vector3(.28f,.21f,.12f),wood,false);
                    Box("Speaker grille",radio,new Vector3(-.045f,.105f,-.064f),new Vector3(.15f,.15f,.012f),metal,false);
                    Primitive("Tuning knob",PrimitiveType.Sphere,radio,new Vector3(.095f,.14f,-.07f),Vector3.one*.035f,white,false);
                    Pole("Radio aerial",radio,new Vector3(.10f,.21f,0),new Vector3(.16f,.51f,0),.004f,metal);
                    radio.gameObject.AddComponent<BalnearioRadio>().Initialize(((uint)hash%1000)/1000f,layout.coordinate);
                }
            }
        }
        private void Lounger(Transform group, Vector3 p)
        {
            Box("Sun lounger seat",group,p+new Vector3(0,.35f,.25f),new Vector3(.64f,.09f,1.25f),white);
            var anchor = new GameObject("Sun lounger seat anchor").transform;
            anchor.SetParent(group,false);
            anchor.localPosition = p+new Vector3(0,0,.15f);
            anchor.gameObject.AddComponent<BalnearioSeat>().Initialize(1.02f,layout.coordinate);
            var back = Box("Reclining back",group,p+new Vector3(0,.59f,-.65f),new Vector3(.64f,.09f,.85f),white);
            back.transform.localRotation = Quaternion.Euler(32,0,0);
            foreach (float x in new[] { -.26f,.26f }) foreach (float z in new[] { -.6f,.7f })
                Pole("Lounger frame",group,p+new Vector3(x,0,z),p+new Vector3(x,.35f,z),.035f,white);
        }
        private void Umbrella(Transform parent, float height, float radius, Material mat)
        {
            float rise = mat == thatch ? radius*.45f : .65f;
            Pole("Umbrella pole",parent,Vector3.zero,Vector3.up*(height+rise+.05f),.045f,wood,true);
            Canopy(parent,height,radius,mat);
        }
        private void Canopy(Transform parent, float height, float radius, Material mat)
        {
            var v = new List<Vector3>(); var t = new List<int>();
            float rise = mat == thatch ? radius*.45f : .65f;
            for (int i = 0; i < 24; i++)
            {
                float a = i*Mathf.PI*2/24, b = (i+1)*Mathf.PI*2/24;
                Quad(v,t,new Vector3(0,height+rise,0),new Vector3(Mathf.Sin(a)*radius,height,Mathf.Cos(a)*radius),
                    new Vector3(Mathf.Sin(b)*radius,height,Mathf.Cos(b)*radius),new Vector3(0,height+rise,0));
            }
            if (mat == thatch) for (int i = 0; i < 96; i++)
            {
                float a = i*Mathf.PI*2/96, b = (i+.7f)*Mathf.PI*2/96;
                Vector3 p = new Vector3(Mathf.Sin(a)*radius,height,Mathf.Cos(a)*radius);
                Vector3 q = new Vector3(Mathf.Sin(b)*radius,height,Mathf.Cos(b)*radius);
                Quad(v,t,p,p-Vector3.up*Range(.12f,.28f),q-Vector3.up*.16f,q);
            }
            MeshObject("Conical shade canopy",parent,v,t,mat);
        }
        private void Palm(Transform parent, float scale)
        {
            if (coqueiroModel != null)
            {
                var model = Object.Instantiate(coqueiroModel,parent,false);
                model.name = "Authored coconut palm";
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
                model.transform.localScale = Vector3.one*scale;
                var trunkMaterial = TexturedMaterial("Coqueiro / tronco","Ermo/Coqueiro/tex_tronco");
                var leafMaterial = TexturedMaterial("Coqueiro / folhas","Ermo/Coqueiro/tex_folha",true);
                var nutMaterial = TexturedMaterial("Coqueiro / cocos","Ermo/Coqueiro/tex_coco");
                foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var filter = renderer.GetComponent<MeshFilter>();
                    if (filter == null || filter.sharedMesh == null) continue;
                    string part = filter.gameObject.name.ToLowerInvariant();
                    if (part.Contains("tronco"))
                    {
                        renderer.sharedMaterial = trunkMaterial;
                        if (filter.GetComponent<Collider>() == null)
                        {
                            var collider = filter.gameObject.AddComponent<MeshCollider>();
                            collider.sharedMesh = filter.sharedMesh;
                        }
                    }
                    else if (part.Contains("folhas")) renderer.sharedMaterial = leafMaterial;
                    else if (part.Contains("cocos")) renderer.sharedMaterial = nutMaterial;
                    renderer.shadowCastingMode = ShadowCastingMode.On;
                    renderer.receiveShadows = true;
                }
                return;
            }
            float h = Range(4.8f,7.4f)*scale;
            Pole("Leaning palm trunk",parent,Vector3.zero,new Vector3(.3f,h,0),.15f*scale,wood,true);
            var v = new List<Vector3>(); var t = new List<int>();
            for (int frond = 0; frond < 11; frond++)
            {
                float a = frond*Mathf.PI*2/11+Range(-.1f,.1f), length = Range(2.3f,3.5f)*scale;
                Vector3 direction = new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));
                Vector3 right = new Vector3(direction.z,0,-direction.x);
                for (int segment = 0; segment < 7; segment++)
                {
                    float u = segment/7f, w = (segment+1)/7f;
                    Vector3 p = new Vector3(.3f,h,0)+direction*(length*u)+Vector3.up*(Mathf.Sin(u*Mathf.PI)*.65f-u*u*.9f);
                    Vector3 q = new Vector3(.3f,h,0)+direction*(length*w)+Vector3.up*(Mathf.Sin(w*Mathf.PI)*.65f-w*w*.9f);
                    // A thin rachis with paired leaflets, not eleven solid banana-leaf ribbons.
                    Quad(v,t,p-right*.025f,q-right*.02f,q+right*.02f,p+right*.025f);
                    float width = Mathf.Sin((u*.8f+.1f)*Mathf.PI)*.48f*scale*(1-u*.65f);
                    foreach (float side in new[] { -1f,1f })
                    {
                        Vector3 tip = p+right*(width*side)+direction*(length*.12f)-Vector3.up*.12f;
                        Quad(v,t,p,q,tip+direction*.09f,tip);
                    }
                }
            }
            MeshObject("Drooping palm fronds",parent,v,t,leaf);
        }
        private void Bush(Transform parent, float scale)
        {
            if (arbustoModel != null)
            {
                var model = Object.Instantiate(arbustoModel,parent,false);
                model.name = "Authored caatinga shrub";
                model.transform.localPosition = Vector3.zero;
                // The imported FBX root carries the -90° X upright correction
                // for Blender's Z-up mesh; keeping it stands the shrub upright.
                model.transform.localRotation = arbustoModel.transform.localRotation;
                model.transform.localScale = Vector3.one*scale;
                foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>(true))
                {
                    renderer.sharedMaterial = arbusto;
                    renderer.shadowCastingMode = ShadowCastingMode.On;
                    renderer.receiveShadows = true;
                    var filter = renderer.GetComponent<MeshFilter>();
                    if (filter == null || filter.sharedMesh == null || filter.GetComponent<Collider>() != null) continue;
                    var bounds = filter.sharedMesh.bounds;
                    var capsule = filter.gameObject.AddComponent<CapsuleCollider>();
                    capsule.direction = 2;
                    capsule.center = bounds.center;
                    capsule.height = bounds.size.z;
                    capsule.radius = Mathf.Min(bounds.extents.x,bounds.extents.y);
                }
                return;
            }
            for (int i = 0; i < 3; i++)
                Primitive("Tropical shrub",PrimitiveType.Sphere,parent,new Vector3(Range(-.35f,.35f),.4f,Range(-.35f,.35f)),new Vector3(1.1f,.95f,1.1f)*scale,shrub);
        }
        private static readonly Color[] KioskWallColors =
        {
            new Color(1f,.83f,.05f), new Color(.04f,.64f,.86f), new Color(.93f,.22f,.10f),
            new Color(1f,.42f,.04f), new Color(.18f,.64f,.38f), new Color(.96f,.46f,.56f)
        };
        private Material KioskWallMaterial(Color color)
        {
            var material = new Material(Resources.Load<Shader>("Ermo/BalnearioSurface")) { name = "Quiosque / parede" };
            material.enableInstancing = true;
            material.SetColor("_BaseColor",color);
            var texture = Resources.Load<Texture2D>("Ermo/Quiosque/parede");
            if (texture != null)
            {
                texture.filterMode = FilterMode.Point; texture.wrapMode = TextureWrapMode.Repeat;
                material.SetTexture("_MainTex",texture);
            }
            owned.Add(material); return material;
        }
        private void BuildKiosk(Vector2 p, string label)
        {
            var group = Group(label,At(p,layout.raisedGarden ? BalnearioLayout.UpperDeck : BalnearioLayout.LowerDeck));
            if (quiosqueModel == null) return;
            var model = Object.Instantiate(quiosqueModel,group,false);
            model.name = "Authored beach kiosk";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.Euler(0,180,0);
            model.transform.localScale = Vector3.one;
            int colorSeed = unchecked(layout.seed*397 ^ Mathf.RoundToInt(p.x*100)*31 ^ Mathf.RoundToInt(p.y*100)*17);
            Material wall = KioskWallMaterial(KioskWallColors[(colorSeed & int.MaxValue)%KioskWallColors.Length]);
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
            {
                var renderer = filter.GetComponent<MeshRenderer>();
                if (renderer == null) continue;
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    string name = materials[i] != null ? materials[i].name.ToLowerInvariant() : "";
                    if (name.Contains("parede")) materials[i] = wall;
                    else if (name.Length > 0)
                        materials[i] = TexturedMaterial("Quiosque / "+name,"Ermo/Quiosque/"+name,
                            name == "palha" || name == "folha" || name.StartsWith("guarda_sol"));
                }
                renderer.sharedMaterials = materials;
                renderer.shadowCastingMode = ShadowCastingMode.On;
                renderer.receiveShadows = true;
                string part = filter.gameObject.name.ToLowerInvariant();
                if (part == "paredes" || part == "balcao" || part == "balcao_tampo" ||
                    part == "estrutura" || part == "prateleiras")
                {
                    var collider = filter.GetComponent<Collider>();
                    if (collider == null) collider = filter.gameObject.AddComponent<MeshCollider>();
                    if (collider is MeshCollider meshCollider) meshCollider.sharedMesh = filter.sharedMesh;
                }
            }
        }
        private void Mushroom(BalnearioLayout.Pool pool, Vector2 offset, float radius)
        {
            var group = Group("Mushroom splash fountain",At(pool.center+offset,pool.Floor));
            Pole("Fountain column",group,Vector3.zero,Vector3.up*2,.13f,yellow,true);
            var v = new List<Vector3>(); var t = new List<int>();
            for (int ring = 0; ring <= 6; ring++) for (int i = 0; i <= 32; i++)
            {
                float r = ring/6f, a = i*Mathf.PI*2/32;
                v.Add(new Vector3(Mathf.Sin(a)*radius*r,1.85f+.45f*Mathf.Sqrt(1-r*r),Mathf.Cos(a)*radius*r));
                if (ring == 0 || i == 0) continue;
                int index = ring*33+i;
                t.AddRange(new[] { index,index-1,index-34,index,index-34,index-33 });
            }
            MeshObject("Rounded blue mushroom cap",group,v,t,blue);
            MushroomWater(group,pool,radius);
        }
        private void MushroomWater(Transform parent, BalnearioLayout.Pool pool, float radius)
        {
            const float rimY = 1.84f, gravity = 9.81f;
            float surfaceY = pool.Surface-pool.Floor;
            MushroomCurtain(parent,radius,rimY,surfaceY);
            float fall = Mathf.Max(.2f,rimY-surfaceY);
            float fallTime = (-.95f+Mathf.Sqrt(.95f*.95f+2f*gravity*fall))/gravity;

            // Dense falling threads shed around the mushroom rim. Stretched drops
            // carry the motion while the film mesh supplies the continuous body.
            var dropsObject = new GameObject("Mushroom falling water droplets");
            dropsObject.layer = 4;
            dropsObject.transform.SetParent(parent,false);
            dropsObject.transform.localPosition = new Vector3(0,rimY,0);
            dropsObject.transform.localRotation = Quaternion.Euler(90f,0f,0f);
            var drops = dropsObject.AddComponent<ParticleSystem>();
            drops.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var dropsMain = drops.main;
            dropsMain.loop = true; dropsMain.playOnAwake = true;
            dropsMain.startLifetime = new ParticleSystem.MinMaxCurve(fallTime*.86f,fallTime*1.04f);
            dropsMain.startSpeed = new ParticleSystem.MinMaxCurve(.55f,1.45f);
            dropsMain.startSize = new ParticleSystem.MinMaxCurve(.011f,.034f);
            dropsMain.gravityModifier = 1f;
            dropsMain.maxParticles = 640;
            dropsMain.simulationSpace = ParticleSystemSimulationSpace.Local;
            dropsMain.startColor = new ParticleSystem.MinMaxGradient(
                new Color(.58f,.83f,.96f,.42f),new Color(.94f,.99f,1f,.8f));
            var dropsEmission = drops.emission;
            dropsEmission.enabled = true;
            dropsEmission.rateOverTime = 720f+radius*180f;
            var dropsShape = drops.shape;
            dropsShape.enabled = true;
            dropsShape.shapeType = ParticleSystemShapeType.Cone;
            dropsShape.angle = 9f;
            dropsShape.radius = radius*.97f;
            dropsShape.radiusThickness = .05f;
            dropsShape.length = .01f;
            var dropsNoise = drops.noise;
            dropsNoise.enabled = true;
            dropsNoise.strength = .035f;
            dropsNoise.frequency = .65f;
            dropsNoise.scrollSpeed = .25f;
            dropsNoise.quality = ParticleSystemNoiseQuality.Low;
            FadeShowerParticle(drops,.05f);
            var dropsSize = drops.sizeOverLifetime;
            dropsSize.enabled = true;
            dropsSize.size = new ParticleSystem.MinMaxCurve(1f,new AnimationCurve(
                new Keyframe(0f,.5f),new Keyframe(.14f,1f),new Keyframe(.72f,.92f),new Keyframe(1f,.58f)));
            var dropsRenderer = dropsObject.GetComponent<ParticleSystemRenderer>();
            dropsRenderer.renderMode = ParticleSystemRenderMode.Stretch;
            dropsRenderer.sharedMaterial = ShowerParticleMaterial();
            dropsRenderer.lengthScale = 3.2f;
            dropsRenderer.velocityScale = .22f;
            dropsRenderer.cameraVelocityScale = 0f;
            dropsRenderer.shadowCastingMode = ShadowCastingMode.Off;
            dropsRenderer.receiveShadows = false;
            drops.Play(true);

            // Fine mist hanging around the impact ring and lower curtain.
            var mistObject = new GameObject("Mushroom water mist");
            mistObject.layer = 4;
            mistObject.transform.SetParent(parent,false);
            mistObject.transform.localPosition = new Vector3(0,surfaceY+.02f,0);
            mistObject.transform.localRotation = Quaternion.Euler(-90f,0f,0f);
            var mist = mistObject.AddComponent<ParticleSystem>();
            mist.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var mistMain = mist.main;
            mistMain.loop = true; mistMain.playOnAwake = true;
            mistMain.startLifetime = new ParticleSystem.MinMaxCurve(.65f,1.25f);
            mistMain.startSpeed = new ParticleSystem.MinMaxCurve(.12f,.42f);
            mistMain.startSize = new ParticleSystem.MinMaxCurve(.18f,.52f);
            mistMain.startRotation = new ParticleSystem.MinMaxCurve(0f,Mathf.PI*2f);
            mistMain.gravityModifier = .04f;
            mistMain.maxParticles = 90;
            mistMain.simulationSpace = ParticleSystemSimulationSpace.Local;
            mistMain.startColor = new ParticleSystem.MinMaxGradient(
                new Color(.78f,.92f,.98f,.05f),new Color(.97f,1f,1f,.14f));
            var mistEmission = mist.emission;
            mistEmission.enabled = true;
            mistEmission.rateOverTime = 18f+radius*10f;
            var mistShape = mist.shape;
            mistShape.enabled = true;
            mistShape.shapeType = ParticleSystemShapeType.Cone;
            mistShape.angle = 58f;
            mistShape.radius = radius*1.03f;
            mistShape.radiusThickness = .12f;
            mistShape.length = .01f;
            var mistNoise = mist.noise;
            mistNoise.enabled = true;
            mistNoise.strength = .12f;
            mistNoise.frequency = .4f;
            mistNoise.scrollSpeed = .18f;
            mistNoise.quality = ParticleSystemNoiseQuality.Low;
            FadeShowerMist(mist);
            var mistRenderer = mistObject.GetComponent<ParticleSystemRenderer>();
            mistRenderer.renderMode = ParticleSystemRenderMode.Billboard;
            mistRenderer.sharedMaterial = ShowerParticleMaterial();
            mistRenderer.shadowCastingMode = ShadowCastingMode.Off;
            mistRenderer.receiveShadows = false;
            mist.Play(true);

            // Impact spray thrown up where the curtain meets the pool surface.
            var sprayObject = new GameObject("Mushroom water impact spray");
            sprayObject.layer = 4;
            sprayObject.transform.SetParent(parent,false);
            sprayObject.transform.localPosition = new Vector3(0,surfaceY+.015f,0);
            sprayObject.transform.localRotation = Quaternion.Euler(-90f,0f,0f);
            var spray = sprayObject.AddComponent<ParticleSystem>();
            spray.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var sprayMain = spray.main;
            sprayMain.loop = true; sprayMain.playOnAwake = true;
            sprayMain.startLifetime = new ParticleSystem.MinMaxCurve(.2f,.5f);
            sprayMain.startSpeed = new ParticleSystem.MinMaxCurve(.55f,1.9f);
            sprayMain.startSize = new ParticleSystem.MinMaxCurve(.01f,.045f);
            sprayMain.startRotation = new ParticleSystem.MinMaxCurve(0f,Mathf.PI*2f);
            sprayMain.gravityModifier = 1.25f;
            sprayMain.maxParticles = 160;
            sprayMain.simulationSpace = ParticleSystemSimulationSpace.Local;
            sprayMain.startColor = new ParticleSystem.MinMaxGradient(
                new Color(.68f,.88f,.98f,.34f),new Color(.98f,1f,1f,.72f));
            var sprayEmission = spray.emission;
            sprayEmission.enabled = true;
            sprayEmission.rateOverTime = 110f+radius*28f;
            var sprayShape = spray.shape;
            sprayShape.enabled = true;
            sprayShape.shapeType = ParticleSystemShapeType.Cone;
            sprayShape.angle = 52f;
            sprayShape.radius = radius*1.03f;
            sprayShape.radiusThickness = .08f;
            sprayShape.length = .01f;
            FadeShowerParticle(spray,.04f);
            var sprayRenderer = sprayObject.GetComponent<ParticleSystemRenderer>();
            sprayRenderer.renderMode = ParticleSystemRenderMode.Billboard;
            sprayRenderer.sharedMaterial = ShowerParticleMaterial();
            sprayRenderer.shadowCastingMode = ShadowCastingMode.Off;
            sprayRenderer.receiveShadows = false;
            spray.Play(true);
        }
        private void MushroomCurtain(Transform parent, float radius, float rimY, float surfaceY)
        {
            if (!sharedMaterials.TryGetValue("Shower falling water curtain",out var film))
            {
                var shader = Resources.Load<Shader>("Ermo/Water/ShowerWater");
                if (shader == null) shader = Shader.Find("Ermo/Shower Water");
                if (shader == null) return;
                film = new Material(shader) { name = "Shower falling water curtain" };
                film.SetColor("_BaseColor",new Color(.10f,.52f,.72f,1f));
                film.SetColor("_FoamColor",new Color(.92f,.98f,1f,1f));
                film.SetFloat("_Opacity",.22f);
                film.SetFloat("_FlowSpeed",2.4f);
                materialResources.Add(film); sharedMaterials.Add("Shower falling water curtain",film);
            }
            int streams = Mathf.RoundToInt(26f+radius*14f);
            float bottomY = surfaceY+.01f;
            float fall = Mathf.Max(.2f,rimY-bottomY);
            const int segments = 7;
            var v = new List<Vector3>(); var tris = new List<int>();
            var uv = new List<Vector2>(); var colors = new List<Color>();
            var rng = new System.Random(unchecked(layout.seed ^ 0x5A17E));
            for (int stream = 0; stream < streams; stream++)
            {
                float jitter = ((float)rng.NextDouble()-.5f)*.6f;
                float a = (stream+jitter)*Mathf.PI*2f/streams;
                float phase = (float)rng.NextDouble()*Mathf.PI*2f;
                float wobble = .008f+(float)rng.NextDouble()*.018f;
                float outward = radius*(1.02f+(float)rng.NextDouble()*.04f);
                float width = (.035f+(float)rng.NextDouble()*.055f)*Mathf.Lerp(.75f,1.15f,radius/1.6f);
                Vector3 radial = new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));
                Vector3 tangent = new Vector3(Mathf.Cos(a),0,-Mathf.Sin(a));
                int start = v.Count;
                for (int s = 0; s <= segments; s++)
                {
                    float t = s/(float)segments;
                    float y = Mathf.Lerp(rimY,bottomY,.72f*t+.28f*t*t);
                    float r = Mathf.Lerp(radius*.965f,outward,t)+Mathf.Sin(t*Mathf.PI*1.3f+phase)*.012f*t;
                    Vector3 center = radial*r+tangent*(Mathf.Sin(t*Mathf.PI*1.8f+phase*1.7f)*wobble*t);
                    center.y = y;
                    float w = width*(.55f+.55f*t+.08f*Mathf.Sin(t*7f+phase));
                    v.Add(center-tangent*w*.5f); v.Add(center+tangent*w*.5f);
                    uv.Add(new Vector2(0,t*fall)); uv.Add(new Vector2(1,t*fall));
                    colors.Add(new Color(t,1,1,1)); colors.Add(new Color(t,1,1,1));
                }
                for (int s = 0; s < segments; s++)
                {
                    int i = start+s*2;
                    tris.AddRange(new[] { i,i+1,i+2,i+1,i+3,i+2 });
                }
            }
            var go = MeshObject("Mushroom falling water curtain",parent,v,tris,film);
            var mesh = go.GetComponent<MeshFilter>().sharedMesh;
            mesh.SetUVs(0,uv);
            mesh.colors = colors.ToArray();
        }
        private static void FadeShowerMist(ParticleSystem ps)
        {
            var color = ps.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white,0f), new GradientColorKey(Color.white,1f) },
                new[] {
                    new GradientAlphaKey(0f,0f), new GradientAlphaKey(1f,.18f),
                    new GradientAlphaKey(.65f,.7f), new GradientAlphaKey(0f,1f)
                });
            color.color = new ParticleSystem.MinMaxGradient(gradient);
        }
        private static void FadeShowerParticle(ParticleSystem ps, float fadeIn)
        {
            var color = ps.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white,0f), new GradientColorKey(Color.white,1f) },
                new[] {
                    new GradientAlphaKey(0f,0f), new GradientAlphaKey(1f,fadeIn),
                    new GradientAlphaKey(.8f,.74f), new GradientAlphaKey(0f,1f)
                });
            color.color = new ParticleSystem.MinMaxGradient(gradient);
        }
        private Material ShowerParticleMaterial()
        {
            if (sharedMaterials.TryGetValue("Shower water particles",out var existing)) return existing;
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null) return null;
            var material = new Material(shader) { name = "Shower water particles" };
            var droplet = ShowerDropletTexture();
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap",droplet);
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex",droplet);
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
            materialResources.Add(material);
            sharedMaterials.Add("Shower water particles",material);
            return material;
        }
        private Texture2D ShowerDropletTexture()
        {
            const int size = 64;
            var texture = new Texture2D(size,size,TextureFormat.RGBA32,false) { name = "Shower water droplet",
                wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var pixels = new Color[size*size];
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
            {
                float dx = (x+.5f)/size*2f-1f, dy = (y+.5f)/size*2f-1f;
                float d = Mathf.Sqrt(dx*dx+dy*dy);
                float alpha = Mathf.Clamp01((1f-d)*2.1f);
                alpha = alpha*alpha*(3f-2f*alpha);
                float core = Mathf.Clamp01(1f-d*1.4f);
                Color shade = Color.Lerp(new Color(.62f,.82f,.93f),Color.white,core);
                pixels[y*size+x] = new Color(shade.r,shade.g,shade.b,Mathf.Clamp01(alpha*.85f+core*.35f));
            }
            texture.SetPixels(pixels);
            texture.Apply(false,false);
            materialResources.Add(texture);
            return texture;
        }
        private void BuildSlides()
        {
            BuildTobogaSet();
        }

        private void BuildWaterPlay()
        {
            if (layout.playground && layout.pools.Count > 0) BuildPlayground(layout.pools[0]);
            if (layout.waterfall && layout.pools.Count > 0) BuildWaterfall(layout.pools[0]);
            if (layout.playground && layout.pools.Count > 0)
                FlowAudio("Splash fountain showers",root,
                    At(layout.pools[0].center,layout.pools[0].Surface+.2f),.14f,2.5f,24f);
        }
        private void BuildPlayground(BalnearioLayout.Pool kids)
        {
            var play = Group("Children's aqua playground",At(kids.center+new Vector2(2,0),kids.Floor));
            Box("Raised splash platform",play,new Vector3(0,1.9f,0),new Vector3(3,.18f,3),blue);
            foreach (float x in new[] { -1.3f,1.3f }) foreach (float z in new[] { -1.3f,1.3f })
                Pole("Play tower post",play,new Vector3(x,0,z),new Vector3(x,3.9f,z),.065f,red,true);
            Canopy(play,3.8f,2.2f,yellow);
            for (int i = 0; i < 10; i++)
                Box("Children's access steps",play,new Vector3(0,(i+1)*.19f-.095f,4.05f-i*.27f),new Vector3(1.3f,.19f,.29f),blue);
            for (int i = 0; i < 9; i++)
            {
                float x = -1.4f+i*.35f;
                Pole("Play balustrade",play,new Vector3(x,1.9f,1.4f),new Vector3(x,2.8f,1.4f),.025f,yellow);
            }
            Pole("Play guard rail",play,new Vector3(-1.4f,2.8f,1.4f),new Vector3(1.4f,2.8f,1.4f),.045f,yellow);
            var path = new List<Vector3>();
            for (int i = 0; i <= 24; i++)
            {
                float u = i/24f;
                path.Add(At(kids.center+new Vector2(2,-1.5f-u*4.2f),kids.Floor+3.05f-u*1.45f));
            }
            Flume(path,yellow,false);
            root.gameObject.AddComponent<WaterSlideRide>().Initialize(path,kids.Surface,kids.Floor,false,FlowClip());
            BuildSlideWater(path,kids.Surface);
            // Rainbow spray arches in the circular splash pool.
            var splash = kids;
            for (int arch = 0; arch < 4; arch++)
            {
                Vector3 origin = At(splash.center+new Vector2(-3+arch*1.8f,-4),splash.Floor);
                for (int segment = 0; segment < 16; segment++)
                {
                    float a = segment*Mathf.PI/16, b = (segment+1)*Mathf.PI/16;
                    Vector3 p = origin+new Vector3(0,Mathf.Sin(a)*2.4f,Mathf.Cos(a)*1.3f);
                    Vector3 q = origin+new Vector3(0,Mathf.Sin(b)*2.4f,Mathf.Cos(b)*1.3f);
                    Pole("Rainbow spray arch",root,p,q,.045f,arch%2 == 0 ? yellow : blue);
                }
            }
        }
        private void BuildWaterfall(BalnearioLayout.Pool leisure)
        {
            // A local stone-clad cascade, not a retaining wall that divides the whole world.
            Vector2 edge = leisure.outline[32];
            Box("Stone waterfall wall",root,At(edge+Vector2.left*.6f,leisure.deck+1.25f),new Vector3(.8f,2.5f,6),stone);
            Box("Waterfall lip",root,At(edge,leisure.deck+2.45f),new Vector3(1.1f,.18f,5),coping);
            for (int i = 0; i < 48; i++)
            {
                float z = -2.3f+i*4.6f/47;
                Pole("Cascade ribbon",root,At(edge+new Vector2(.15f,z),leisure.deck+2.38f),
                    At(edge+new Vector2(.65f,z),leisure.Surface+.01f),.025f,water);
            }
            FlowAudio("Waterfall cascade",root,At(edge+Vector2.left*.2f,leisure.deck+1.2f),.30f,3f,40f);
        }
        private void BuildSlideWater(List<Vector3> path, float surface, bool upward = false)
        {
            string key = upward ? "Flowing slide water (wrong way)" : "Flowing slide water";
            if (!sharedMaterials.TryGetValue(key,out var flow))
            {
                flow = new Material(Resources.Load<Shader>("Ermo/Water/SlideWater"));
                flow.SetFloat("_FlowDirection",upward ? -1f : 1f);
                flow.SetColor("_BaseColor",new Color(.015f,.46f,.64f));
                flow.SetColor("_DepthColor",new Color(.004f,.21f,.35f));
                flow.SetColor("_FoamColor",new Color(.86f,.95f,.98f));
                flow.SetFloat("_Opacity",.54f);
                flow.SetFloat("_FlowSpeed",5f);
                sharedMaterials.Add(key,flow); materialResources.Add(flow);
            }
            var v = new List<Vector3>(); var t = new List<int>(); var uv = new List<Vector2>();
            float length = 0;
            for (int i = 0; i < path.Count; i++)
            {
                if (i > 0) length += Vector3.Distance(path[i],path[i-1]);
                Vector3 right = Vector3.Cross(Vector3.up,path[Mathf.Min(i+1,path.Count-1)]-path[Mathf.Max(0,i-1)]).normalized;
                for (int j = 0; j <= 6; j++)
                {
                    float x = (j/6f-.5f)*.95f;
                    v.Add(path[i]+right*x-Vector3.up*(Mathf.Sqrt(1.12f*1.12f-x*x)-.025f));
                    uv.Add(new Vector2(j/6f,length));
                    if (i > 0 && j > 0) { int n = v.Count-1; t.AddRange(new[] { n,n-1,n-8,n,n-8,n-7 }); }
                }
            }
            Vector3 end = path[path.Count-1]-Vector3.up*1.08f;
            Vector3 direction = (path[path.Count-1]-path[path.Count-2]).normalized;
            Vector3 across = Vector3.Cross(Vector3.up,direction).normalized*.45f;
            Vector3 splash = end+new Vector3(direction.x,0,direction.z)*.7f; splash.y = surface+.025f;
            int filmVertices = v.Count;
            Vector3 previous = end;
            float spillLength = length;
            for (int i = 1; i <= 16; i++)
            {
                float u = i/16f;
                Vector3 point = Vector3.Lerp(end,splash,u); point.y = Mathf.Lerp(end.y,splash.y,u*u);
                float nextLength = spillLength+Vector3.Distance(previous,point);
                float width = Mathf.Lerp(1,.78f,u);
                float previousWidth = Mathf.Lerp(1,.78f,(i-1)/16f);
                Quad(v,t,previous-across*previousWidth,previous+across*previousWidth,point+across*width,point-across*width);
                uv.Add(new Vector2(0,spillLength)); uv.Add(new Vector2(1,spillLength));
                uv.Add(new Vector2(1,nextLength)); uv.Add(new Vector2(0,nextLength));
                previous = point; spillLength = nextLength;
            }
            var mesh = MeshObject("Running flume water and spilling lip",root,v,t,flow).GetComponent<MeshFilter>().sharedMesh;
            mesh.SetUVs(0,uv);
            var flowColors = new Color[v.Count];
            for (int i = 0; i < flowColors.Length; i++) flowColors[i] = i < filmVertices ? Color.black : Color.white;
            mesh.colors = flowColors;
            FlowAudio("Slide water spill",root,splash,.24f,2f,28f);
            // Water is heard inside the whole flume, not only at its midpoint.
            // Small, close spatial sources follow the trough so the rush never drops out.
            for (int i = 6; i < path.Count-4; i += 12)
                FlowAudio("Flume water flow",root,path[i]-Vector3.up*.28f,.11f,1.4f,16f);
        }
        private AudioClip FlowClip() => cascadeClip != null ? cascadeClip : MakeFlowSound();
        private void FlowAudio(string name, Transform parent, Vector3 position, float volume, float minDistance, float maxDistance)
        {
            var go = new GameObject(name,typeof(AudioSource));
            go.transform.SetParent(parent,false); go.transform.localPosition = position;
            var source = go.GetComponent<AudioSource>();
            source.clip = FlowClip(); source.loop = true; source.spatialBlend = 1;
            source.volume = volume; source.minDistance = minDistance; source.maxDistance = maxDistance;
            source.dopplerLevel = 0; source.rolloffMode = AudioRolloffMode.Logarithmic; source.playOnAwake = true;
        }
        private AudioClip flowSound;
        private AudioClip MakeFlowSound()
        {
            if (flowSound != null) return flowSound;
            const int rate = 24000;
            var samples = new float[rate*3]; var rng = new System.Random(layout.seed); float low = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                float noise = (float)rng.NextDouble()*2-1; low += (noise-low)*.14f;
                float phase = i/(float)samples.Length*Mathf.PI*2;
                samples[i] = (low*.7f+noise*.11f)*(.7f+.15f*Mathf.Sin(phase*7)+.1f*Mathf.Sin(phase*13));
            }
            // Crossfade the loop seam.
            for (int i = 0; i < 480; i++) samples[samples.Length-480+i] = Mathf.Lerp(samples[samples.Length-480+i],samples[i],i/479f);
            flowSound = AudioClip.Create("Continuous flume rush and splash",samples.Length,1,rate,false);
            flowSound.SetData(samples,0); owned.Add(flowSound); return flowSound;
        }
        private GameObject Flume(List<Vector3> path, Material mat, bool tube, float openAt = 1f, Transform parent = null)
        {
            parent = parent != null ? parent : root;
            var v = new List<Vector3>(); var t = new List<int>();
            const int sides = 16;
            for (int i = 0; i < path.Count; i++)
            {
                Vector3 forward = path[Mathf.Min(i+1,path.Count-1)]-path[Mathf.Max(i-1,0)];
                Vector3 right = Vector3.Cross(Vector3.up,forward).normalized;
                float u = path.Count > 1 ? i/(float)(path.Count-1) : 1f;
                float open = tube
                    ? (openAt >= .999f ? 0f : Mathf.SmoothStep(0,1,Mathf.InverseLerp(openAt,Mathf.Min(1f,openAt+.16f),u)))
                    : 1f;
                float arc = Mathf.Lerp(Mathf.PI*2,Mathf.PI,open);
                for (int j = 0; j <= sides; j++)
                {
                    float a = j/(float)sides*arc;
                    v.Add(path[i]+right*(Mathf.Cos(a)*1.12f)-Vector3.up*(Mathf.Sin(a)*1.12f));
                    if (i == 0 || j == 0) continue;
                    int index = i*(sides+1)+j;
                    t.AddRange(new[] { index,index-1,index-sides-2,index,index-sides-2,index-sides-1 });
                }
            }
            var flume = MeshObject(tube ? "Orange spiral tube / open runout" : "Open turquoise water slide",parent,v,t,mat,true);
            // Structural hoops make the tube read as assembled fibreglass rather than a smooth pipe.
            if (tube) for (int i = 4; i < path.Count-4; i += 5)
            {
                if (openAt < .999f && i/(float)path.Count > openAt) break;
                Vector3 forward = (path[i+1]-path[i-1]).normalized, right = Vector3.Cross(Vector3.up,forward).normalized;
                for (int j = 0; j < 16; j++)
                {
                    float a = j*Mathf.PI*2/16, b = (j+1)*Mathf.PI*2/16;
                    Pole("Tube joint hoop",parent,path[i]+right*Mathf.Cos(a)*1.14f+Vector3.up*Mathf.Sin(a)*1.14f,
                        path[i]+right*Mathf.Cos(b)*1.14f+Vector3.up*Mathf.Sin(b)*1.14f,.025f,red);
                }
            }
            return flume;
        }
        private bool IsDetailTransform(Transform node)
        {
            while (node != null && node != root)
            {
                string name = node.name;
                if (name == "Poolside furniture" || name == "Planted island" || name == "Pool ladder") return true;
                node = node.parent;
            }
            return false;
        }

        private bool CastsShadow(Material mat)
        {
            if (mat == null) return false;
            if (mat == grass || mat == paving || mat == tile || mat == coping || mat == water || mat == specialWater) return false;
            if (mat.renderQueue >= (int)RenderQueue.Transparent) return false;
            return true;
        }
        private IEnumerable<int> BatchRenderersSteps()
        {
            // One mesh per material/sector. Discard source renderers, not thousands of disabled copies.
            var batches = new Dictionary<Material,List<CombineInstance>>();
            var detailBatches = new Dictionary<Material,List<CombineInstance>>();
            // The special tower keeps its own batch so it can cast no shadow
            // without splitting every ordinary material in the sector.
            var shadowlessBatches = new Dictionary<Material,List<CombineInstance>>();
            var sources = root.GetComponentsInChildren<MeshFilter>(true);
            foreach (var filter in sources)
            {
                var renderer = filter.GetComponent<MeshRenderer>();
                if (renderer == null || filter.sharedMesh == null || !renderer.enabled) continue;
                var target = IsShadowless(filter.transform) ? shadowlessBatches :
                    IsDetailTransform(filter.transform) ? detailBatches : batches;
                var mesh = filter.sharedMesh;
                var materials = renderer.sharedMaterials;
                int submeshes = Mathf.Max(1,mesh.subMeshCount);
                for (int submesh = 0; submesh < submeshes; submesh++)
                {
                    Material mat = submesh < materials.Length ? materials[submesh] : renderer.sharedMaterial;
                    if (mat == null) continue;
                    if (!target.TryGetValue(mat,out var list)) { list = new List<CombineInstance>(); target.Add(mat,list); }
                    list.Add(new CombineInstance
                    {
                        mesh = mesh, subMeshIndex = submesh,
                        transform = root.worldToLocalMatrix*filter.transform.localToWorldMatrix
                    });
                }
                renderer.enabled = false;
            }
            foreach (var pair in batches)
            {
                var mesh = new Mesh { name = "Balneario batch / "+pair.Key.name, indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(pair.Value.ToArray(),true,true); owned.Add(mesh);
                var go = new GameObject(mesh.name,typeof(MeshFilter),typeof(MeshRenderer)); go.transform.SetParent(root,false);
                if (pair.Key == water || pair.Key == specialWater || pair.Key.shader.name == "Ermo/Slide Water" ||
                    pair.Key.shader.name == "Ermo/Shower Water") go.layer = 4;
                var renderer = go.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = pair.Key;
                renderer.shadowCastingMode = CastsShadow(pair.Key) ? ShadowCastingMode.On : ShadowCastingMode.Off;
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                yield return 0;
            }
            var detailRenderers = new List<Renderer>();
            foreach (var pair in detailBatches)
            {
                var mesh = new Mesh { name = "Balneario detail batch / "+pair.Key.name, indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(pair.Value.ToArray(),true,true); owned.Add(mesh);
                var go = new GameObject(mesh.name,typeof(MeshFilter),typeof(MeshRenderer)); go.transform.SetParent(root,false);
                var renderer = go.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = pair.Key;
                renderer.shadowCastingMode = GraphicsPresets.Current == GraphicsPreset.Baixo ? ShadowCastingMode.Off : ShadowCastingMode.On;
                detailRenderers.Add(renderer);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                yield return 0;
            }
            if (detailRenderers.Count > 0)
                LodProxy.AttachDetail(root.gameObject, detailRenderers.ToArray(), 150f,
                    new Vector3(0f,4f,0f),
                    new Vector3(BalnearioLayout.HalfSector,16f,BalnearioLayout.HalfSector));
            foreach (var pair in shadowlessBatches)
            {
                var mesh = new Mesh { name = "Balneario shadowless batch / "+pair.Key.name, indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(pair.Value.ToArray(),true,true); owned.Add(mesh);
                var go = new GameObject(mesh.name,typeof(MeshFilter),typeof(MeshRenderer)); go.transform.SetParent(root,false);
                var renderer = go.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = pair.Key;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                yield return 0;
            }
            int cleanup = 0;
            foreach (var filter in sources)
            {
                var collider = filter.GetComponent<Collider>();
                if ((collider == null || !collider.enabled) && filter.transform.childCount == 0) Object.Destroy(filter.gameObject);
                else { Object.Destroy(filter.GetComponent<MeshRenderer>()); Object.Destroy(filter); }
                if (++cleanup%64 == 0) yield return 0;
            }
        }
    }
}
