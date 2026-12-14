using System.Collections.Generic;
using UnityEngine;

namespace Ermo
{
    // Loads the three authored tobogãs from the reworked .blend exports. The
    // concrete tube is the real mesh; the pool edge comes from the "borda"
    // block and the ride line from a baked "ride_path" cloud of tiny
    // tetrahedra. Only the tube tip crosses the waterline: the bordered face
    // is snapped to the coping and the whole body stays on the deck.
    public static class TobogaModel
    {
        static readonly string[] ResourcePaths =
        {
            "Ermo/Toboga/toboga_baixo",
            "Ermo/Toboga/toboga_medio",
            "Ermo/Toboga/toboga_alto"
        };
        sealed class Model
        {
            public GameObject prefab;
            public List<Vector3> centres;
            // Deck-side body samples, already projected to the plan and
            // deduplicated on a coarse grid; used only for edge scoring.
            public List<Vector2> footprint;
            public Vector3 face, inward;
            public bool valid;
        }
        static readonly Model[] models = new Model[3];
        static readonly bool[] tried = new bool[3];
        const float FootprintGrid = .35f;

        public static bool Build(Transform sectorRoot,BalnearioLayout layout,BalnearioLayout.Pool runout,
            int variant,out GameObject model,out List<Vector3> path,out Vector3 start,out Vector3 exit,
            out Vector3 approach,out float approachYaw,out int edgeIndex)
        {
            model = null; path = null; start = exit = approach = Vector3.zero;
            approachYaw = 0f; edgeIndex = -1;
            var data = Load(variant);
            if (data == null || !data.valid || data.prefab == null) return false;
            var instance = Object.Instantiate(data.prefab,sectorRoot,false);
            instance.name = "Authored tobogã "+variant;
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one;

            if (!ChooseEdge(layout,runout,data,out Vector3 edgePoint,out Vector2 inward,out edgeIndex))
            {
                // Last resort: the pool edge opposite the ladder, never the
                // middle of the water.
                int index = (runout.exitEdge+runout.outline.Count/2)%runout.outline.Count;
                Vector2 edge = runout.outline[index];
                edgePoint = new Vector3(edge.x,0f,edge.y);
                inward = -BalnearioLayout.OutwardNormal(runout,index).normalized;
                edgeIndex = index;
            }
            Vector3 localInward = data.inward; localInward.y = 0f;
            Vector3 worldInward = new Vector3(inward.x,0f,inward.y);
            float yaw = localInward.sqrMagnitude > .001f && worldInward.sqrMagnitude > .001f
                ? Vector3.SignedAngle(localInward.normalized,worldInward.normalized,Vector3.up) : 0f;
            Quaternion rotation = Quaternion.Euler(0,yaw,0);
            Vector3 facePlan = new Vector3(data.face.x,0f,data.face.z);
            Vector3 position = new Vector3(edgePoint.x,BalnearioLayout.LowerDeck,edgePoint.y)-rotation*facePlan;
            // The bordered face is only the alignment plane; nudge the model
            // toward the water until the tube tip sits clearly inside the pool
            // instead of stopping on the coping.
            Vector3 tipPlan = data.centres[data.centres.Count-1];
            float tipDepth = Vector3.Dot(rotation*new Vector3(tipPlan.x-data.face.x,0f,tipPlan.z-data.face.z),
                worldInward);
            if (tipDepth < 1.1f) position += worldInward*(1.1f-tipDepth);
            position.y = BalnearioLayout.LowerDeck;
            instance.transform.localPosition = position;
            instance.transform.localRotation = rotation;
            instance.transform.localScale = Vector3.one;

            var trs = Matrix4x4.TRS(position,rotation,Vector3.one);
            path = new List<Vector3>(data.centres.Count);
            for (int i = 0; i < data.centres.Count; i++)
                path.Add(trs.MultiplyPoint3x4(data.centres[i]));
            start = path[0];
            exit = path[path.Count-1];

            // Standing spot at the top of the model's own stairs, a little
            // behind the tube mouth and facing the descent.
            Vector3 flow = path[1]-path[0]; flow.y = 0f;
            if (flow.sqrMagnitude < .0001f) flow = Vector3.forward;
            flow.Normalize();
            approach = path[0]-flow*1.6f;
            approach.y = path[0].y+.06f;
            approachYaw = Mathf.Atan2(flow.x,flow.z)*Mathf.Rad2Deg;

            Prepare(instance,FindSlider(instance));
            model = instance;
            return true;
        }

        static Model Load(int variant)
        {
            variant = Mathf.Clamp(variant,0,2);
            if (tried[variant]) return models[variant];
            tried[variant] = true;
            var model = new Model();
            models[variant] = model;
            model.prefab = Resources.Load<GameObject>(ResourcePaths[variant]);
            if (model.prefab == null) return model;
            var template = Object.Instantiate(model.prefab);
            template.name = "Toboga template";
            template.SetActive(false);
            try
            {
                var filters = template.GetComponentsInChildren<MeshFilter>(true);
                MeshFilter tube = null; int most = 0;
                foreach (var filter in filters)
                {
                    if (filter.sharedMesh == null || filter.sharedMesh.vertexCount <= most) continue;
                    tube = filter; most = filter.sharedMesh.vertexCount;
                }
                var pathFilter = FindFilter(template,"ride_path");
                var bordaFilter = FindFilter(template,"borda");
                if (tube == null || pathFilter == null || bordaFilter == null ||
                    pathFilter.sharedMesh == null || !pathFilter.sharedMesh.isReadable ||
                    bordaFilter.sharedMesh == null || !bordaFilter.sharedMesh.isReadable) return model;

                model.centres = ExtractPath(pathFilter.sharedMesh,
                    template.transform.worldToLocalMatrix*pathFilter.transform.localToWorldMatrix);
                if (model.centres == null || model.centres.Count < 4) { model.centres = null; return model; }

                Matrix4x4 bordaToRoot = template.transform.worldToLocalMatrix*bordaFilter.transform.localToWorldMatrix;
                Vector3[] borda = bordaFilter.sharedMesh.vertices;
                if (borda.Length == 0) { model.centres = null; return model; }
                bool first = true; Bounds bounds = new Bounds();
                for (int i = 0; i < borda.Length; i++)
                {
                    Vector3 p = bordaToRoot.MultiplyPoint3x4(borda[i]);
                    if (first) { bounds = new Bounds(p,Vector3.zero); first = false; }
                    else bounds.Encapsulate(p);
                }
                Vector3 centre = bounds.center;
                Vector3 tip = model.centres[model.centres.Count-1];
                Vector3 inward = new Vector3(tip.x-centre.x,0f,tip.z-centre.z);
                if (inward.sqrMagnitude < .0001f)
                {
                    // A ring-shaped borda can share its centre with the tip;
                    // the end of the ride line still gives the water direction.
                    Vector3 previous = model.centres[model.centres.Count-2];
                    inward = new Vector3(tip.x-previous.x,0f,tip.z-previous.z);
                }
                if (inward.sqrMagnitude < .0001f) { model.centres = null; return model; }
                inward.Normalize();
                // The water-facing face is the borda's extreme plane toward
                // the tube tip.
                float half = 0f;
                for (int i = 0; i < borda.Length; i++)
                {
                    Vector3 p = bordaToRoot.MultiplyPoint3x4(borda[i]);
                    half = Mathf.Max(half,Vector3.Dot(p-centre,inward));
                }
                model.inward = inward;
                model.face = centre+inward*half;
                model.footprint = Footprint(filters,tube,pathFilter,bordaFilter,centre,inward,half);
                // If the borda plane is unusual, the deck-side filter can
                // discard every sample; keep the body samples rather than
                // rejecting the whole attraction.
                if (model.footprint.Count == 0)
                    model.footprint = Footprint(filters,tube,pathFilter,bordaFilter,centre,inward,
                        float.PositiveInfinity);
                model.valid = model.centres.Count >= 4 && model.footprint.Count > 0;
            }
            finally
            {
                Object.Destroy(template);
            }
            return model;
        }

        // Only body samples on the deck side of the borda face are relevant:
        // supports and the tube tip may legitimately overhang the water.
        static List<Vector2> Footprint(MeshFilter[] filters,MeshFilter tube,MeshFilter pathFilter,
            MeshFilter bordaFilter,Vector3 centre,Vector3 inward,float half)
        {
            var cells = new Dictionary<Vector2Int,Vector3>();
            var counts = new Dictionary<Vector2Int,int>();
            var root = tube.transform.root;
            foreach (var filter in filters)
            {
                if (filter == tube || filter == pathFilter || filter == bordaFilter) continue;
                if (filter.sharedMesh == null) continue;
                Matrix4x4 toRoot = root.worldToLocalMatrix*filter.transform.localToWorldMatrix;
                foreach (Vector3 p in filter.sharedMesh.vertices)
                {
                    Vector3 local = toRoot.MultiplyPoint3x4(p);
                    if (Vector3.Dot(local-centre,inward) > half-.02f) continue;
                    var key = new Vector2Int(Mathf.RoundToInt(local.x/FootprintGrid),
                        Mathf.RoundToInt(local.z/FootprintGrid));
                    if (!cells.TryGetValue(key,out Vector3 sum)) { sum = Vector3.zero; counts.Add(key,0); }
                    cells[key] = sum+new Vector3(local.x,0f,local.z);
                    counts[key] = counts[key]+1;
                }
            }
            var points = new List<Vector2>(cells.Count);
            foreach (var pair in cells)
            {
                Vector3 sum = pair.Value;
                points.Add(new Vector2(sum.x/counts[pair.Key],sum.z/counts[pair.Key]));
            }
            return points;
        }

        // Choose the coping face that leaves the body on clear deck, away
        // from the pool ladder, with the tip in deep water.
        static bool ChooseEdge(BalnearioLayout layout,BalnearioLayout.Pool pool,Model data,
            out Vector3 point,out Vector2 inward,out int edgeIndex)
        {
            point = Vector3.zero; inward = Vector2.zero; edgeIndex = -1;
            if (pool == null || pool.outline.Count < 8 || data.footprint.Count == 0) return false;
            Vector2 local = new Vector2(data.inward.x,data.inward.z).normalized;
            if (local.sqrMagnitude < .5f) return false;
            int count = pool.outline.Count;
            Vector2 ladder = BalnearioLayout.EdgeMidpoint(pool,pool.exitEdge);
            float best = float.MinValue;
            for (int i = 0; i < count; i++)
            {
                Vector2 edge = BalnearioLayout.EdgeMidpoint(pool,i);
                Vector2 direction = -BalnearioLayout.OutwardNormal(pool,i).normalized;
                if (direction.sqrMagnitude < .5f) continue;
                float yaw = Vector3.SignedAngle(new Vector3(local.x,0f,local.y),
                    new Vector3(direction.x,0f,direction.y),Vector3.up);
                Quaternion rotation = Quaternion.Euler(0,yaw,0);
                Vector3 root = new Vector3(edge.x,0f,edge.y)-rotation*new Vector3(data.face.x,0f,data.face.z);
                Vector3 tip = data.centres[data.centres.Count-1];
                Vector3 waterward = new Vector3(direction.x,0f,direction.y);
                float tipDepth = Vector3.Dot(rotation*new Vector3(tip.x-data.face.x,0f,tip.z-data.face.z),
                    waterward);
                root += waterward*Mathf.Max(0f,1.1f-tipDepth);
                Vector3 tipWorld = root+rotation*new Vector3(tip.x,0f,tip.z);
                Vector2 tipPlan = new Vector2(tipWorld.x,tipWorld.z);
                if (!pool.Contains(tipPlan) || pool.OnShallowShelf(tipPlan)) continue;
                if (pool.EdgeDistance(tipPlan) < .25f) continue;

                float margin = float.MaxValue, overflow = 0f, ladderGap = float.MaxValue;
                int blocked = 0;
                foreach (Vector2 p in data.footprint)
                {
                    Vector3 world = root+rotation*new Vector3(p.x,0f,p.y);
                    Vector2 plan = new Vector2(world.x,world.z);
                    float clearance = Mathf.Min(78f-Mathf.Abs(plan.x),78f-Mathf.Abs(plan.y));
                    margin = Mathf.Min(margin,clearance);
                    if (clearance < 0f) overflow -= clearance;
                    ladderGap = Mathf.Min(ladderGap,Vector2.Distance(plan,ladder));
                    if (pool.Contains(plan)) blocked++;
                    foreach (var other in layout.pools)
                    {
                        if (other == pool) continue;
                        if (other.Contains(plan) || other.EdgeDistance(plan) < .9f) { blocked++; break; }
                    }
                }
                if (margin == float.MaxValue) continue;
                // Never park the body over the pool's own exit ladder.
                if (ladderGap < 2.5f) continue;
                Vector2 a = pool.outline[(i+count-1)%count], b = pool.outline[i], c = pool.outline[(i+1)%count];
                float straight = Vector2.Dot((b-a).normalized,(c-b).normalized);
                float score = margin+Mathf.Min(ladderGap,14f)*1.5f+straight*2f-
                    overflow*1.5f-blocked*60f-(1f-straight)*20f;
                if (score <= best) continue;
                best = score; point = new Vector3(edge.x,0f,edge.y); inward = direction; edgeIndex = i;
            }
            return edgeIndex >= 0;
        }

        static MeshFilter FindFilter(GameObject root,string name)
        {
            MeshFilter partial = null;
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                string candidate = filter.gameObject.name;
                if (candidate == name) return filter;
                if (partial == null && candidate.IndexOf(name,System.StringComparison.OrdinalIgnoreCase) >= 0)
                    partial = filter;
            }
            return partial;
        }

        static MeshFilter FindSlider(GameObject root)
        {
            MeshFilter best = null; int most = 0;
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = filter.sharedMesh;
                if (mesh == null || mesh.vertexCount <= most) continue;
                best = filter; most = mesh.vertexCount;
            }
            return best;
        }

        static void Prepare(GameObject root,MeshFilter tube)
        {
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                string name = filter.gameObject.name;
                if (name == "ride_path")
                {
                    // Destroy is deferred to the end of the frame, so switch
                    // the renderer off first; batching runs before that.
                    var marker = filter.GetComponent<MeshRenderer>();
                    if (marker != null) marker.enabled = false;
                    Object.Destroy(filter.gameObject);
                    continue;
                }
                var renderer = filter.GetComponent<MeshRenderer>();
                if (name == "borda")
                {
                    // Keep the imported marker out of the batching pass; it is
                    // only an alignment guide.
                    if (renderer != null) renderer.enabled = false;
                    continue;
                }
                if (filter == tube)
                {
                    // The rider follows the scripted centreline; the tube
                    // itself must not block the character.
                    if (renderer != null) renderer.enabled = true;
                    continue;
                }
                if (filter.sharedMesh == null || filter.GetComponent<Collider>() != null) continue;
                var collider = filter.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = filter.sharedMesh;
            }
        }

        // Each baked point is a disconnected tetrahedron. Recover one centre
        // per component and walk from the highest (entry) to the tip.
        static List<Vector3> ExtractPath(Mesh mesh,Matrix4x4 toRoot)
        {
            Vector3[] vertices = mesh.vertices;
            int[] triangles = mesh.triangles;
            var parent = new int[vertices.Length];
            for (int i = 0; i < parent.Length; i++) parent[i] = i;
            for (int i = 0; i+2 < triangles.Length; i += 3)
            {
                Union(parent,triangles[i],triangles[i+1]);
                Union(parent,triangles[i+1],triangles[i+2]);
                Union(parent,triangles[i+2],triangles[i]);
            }
            var sums = new Dictionary<int,Vector3>();
            var counts = new Dictionary<int,int>();
            for (int i = 0; i < vertices.Length; i++)
            {
                int root = Find(parent,i);
                if (!sums.TryGetValue(root,out Vector3 sum)) { sum = Vector3.zero; counts.Add(root,0); }
                sums[root] = sum+toRoot.MultiplyPoint3x4(vertices[i]);
                counts[root] = counts[root]+1;
            }
            var centres = new List<Vector3>(sums.Count);
            foreach (var pair in sums)
                centres.Add(pair.Value/counts[pair.Key]);
            return OrderPath(centres);
        }

        static int Find(int[] parent,int index)
        {
            while (parent[index] != index)
            {
                parent[index] = parent[parent[index]];
                index = parent[index];
            }
            return index;
        }

        static void Union(int[] parent,int a,int b)
        {
            a = Find(parent,a); b = Find(parent,b);
            if (a != b) parent[a] = b;
        }

        // The tube is a single chain, so greedy nearest-neighbour from the
        // highest point reconstructs the authored order without the old
        // ring-walk limit.
        static List<Vector3> OrderPath(List<Vector3> points)
        {
            int count = points.Count;
            var used = new bool[count];
            var order = new List<Vector3>(count);
            int current = 0;
            for (int i = 1; i < count; i++)
                if (points[i].y > points[current].y) current = i;
            used[current] = true; order.Add(points[current]);
            for (int step = 1; step < count; step++)
            {
                int next = -1; float nearest = float.MaxValue;
                for (int i = 0; i < count; i++)
                {
                    if (used[i]) continue;
                    float distance = (points[i]-points[current]).sqrMagnitude;
                    if (distance >= nearest) continue;
                    nearest = distance; next = i;
                }
                if (next < 0) break;
                used[next] = true; order.Add(points[next]); current = next;
            }
            return order;
        }
    }
}
