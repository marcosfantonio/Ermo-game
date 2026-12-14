using System.Collections.Generic;
using UnityEngine;

namespace Ermo
{
    // Gives the prologue coach a Transbrothers livery and the interior liner
    // materials. The original bus topology is preserved: no triangle is
    // dropped or reclassified, so the exterior never develops holes.
    public static class PrologoBusSkin
    {
        public static Material SeatMaterial { get; private set; }
        public static Material FrameMaterial { get; private set; }
        public static Material WallMaterial { get; private set; }
        public static Material CeilingMaterial { get; private set; }
        public static Material FloorMaterial { get; private set; }
        public static Material TrimMaterial { get; private set; }

        private sealed class Buffers
        {
            public readonly List<Vector3> verts = new List<Vector3>();
            public readonly List<Vector3> normals = new List<Vector3>();
            public readonly List<Vector2> uvs = new List<Vector2>();
            public readonly List<List<int>> submeshes = new List<List<int>>();
            public readonly List<Material> materials = new List<Material>();
        }

        public static void Apply(GameObject bus, EstacaoAssets art)
        {
            if (bus == null || art == null) return;
            Material exterior = art.Lit("Transbrothers bus exterior", Color.white, Load("bus_exterior"), .42f, .08f);
            Material wall = art.Lit("Bus interior wall panels", new Color(.72f, .70f, .65f), Load("bus_interior_wall"), .2f);
            Material ceiling = art.Lit("Bus interior ceiling", new Color(.58f, .59f, .56f), Load("bus_interior_ceiling"), .16f);
            Material floor = art.Lit("Bus interior floor", new Color(.72f, .72f, .72f), Load("bus_interior_floor"), .34f);
            var seatTexture = Resources.Load<Texture2D>("Ermo/Rodoviaria/Modelos/tex_poltrona");
            if (seatTexture != null)
            {
                seatTexture.filterMode = FilterMode.Point;
                seatTexture.wrapMode = TextureWrapMode.Repeat;
            }
            Material seat = art.Lit("Bus seat original fabric", Color.white,
                seatTexture != null ? seatTexture : Load("bus_seat_fabric"), .20f);
            Material glass = art.BusGlass;
            Material rubber = art.BusDark;
            Material metal = art.Metal;
            Material lightWarm = art.Base.LightWarm;
            Material lightRed = art.Base.RedPaint;
            SeatMaterial = seat;
            FrameMaterial = metal;
            WallMaterial = wall;
            CeilingMaterial = ceiling;
            FloorMaterial = floor;
            TrimMaterial = rubber;

            foreach (var renderer in bus.GetComponentsInChildren<MeshRenderer>(true))
            {
                var filter = renderer.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null) continue;
                var source = renderer.sharedMaterials;
                bool hasBody = false;
                foreach (var material in source)
                {
                    string name = MaterialName(material);
                    if (name.Contains("carroce") || name == "body") { hasBody = true; break; }
                }
                if (hasBody)
                {
                    var buffer = new Buffers();
                    Mesh old = filter.sharedMesh;
                    var oldVerts = old.vertices;
                    var oldNormals = old.normals;
                    var oldUvs = old.uv;
                    for (int s = 0; s < old.subMeshCount; s++)
                    {
                        var mat = s < source.Length ? source[s] : null;
                        string name = MaterialName(mat);
                        int[] tris = old.GetTriangles(s);
                        bool body = name.Contains("carroce") || name == "body";
                        var indices = new List<int>(tris.Length);
                        for (int i = 0; i + 2 < tris.Length; i += 3)
                        {
                            Vector3 a = oldVerts[tris[i]], b = oldVerts[tris[i + 1]], c = oldVerts[tris[i + 2]];
                            Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
                            int first = buffer.verts.Count;
                            for (int k = 0; k < 3; k++)
                            {
                                int v = tris[i + k];
                                buffer.verts.Add(oldVerts[v]);
                                buffer.normals.Add(v < oldNormals.Length ? oldNormals[v] : normal);
                                buffer.uvs.Add(body ? ExteriorUv(oldVerts[v], normal)
                                    : (v < oldUvs.Length ? oldUvs[v] : Vector2.zero));
                            }
                            indices.Add(first); indices.Add(first + 1); indices.Add(first + 2);
                        }
                        buffer.submeshes.Add(indices);
                        buffer.materials.Add(body ? exterior
                            : Remap(mat, seat, glass, metal, rubber, lightWarm, lightRed) ?? mat);
                    }
                    var mesh = new Mesh { name = "Transbrothers bus coach" };
                    mesh.SetVertices(buffer.verts);
                    mesh.SetNormals(buffer.normals);
                    mesh.SetUVs(0, buffer.uvs);
                    mesh.subMeshCount = buffer.submeshes.Count;
                    for (int s = 0; s < buffer.submeshes.Count; s++)
                        mesh.SetTriangles(buffer.submeshes[s], s, false);
                    mesh.RecalculateBounds();
                    filter.sharedMesh = mesh;
                    renderer.sharedMaterials = buffer.materials.ToArray();
                }
                else
                {
                    RemapOnly(renderer, source, seat, glass, metal, rubber, lightWarm, lightRed);
                }
            }
        }

        private static Texture2D Load(string name) => Resources.Load<Texture2D>("Ermo/PrologoBus/" + name);

        private static string MaterialName(Material material)
        {
            if (material == null) return "";
            return material.name.Replace("Model ", "").Replace(" (Instance)", "").ToLowerInvariant();
        }

        private static void RemapOnly(MeshRenderer renderer, Material[] source, Material seat, Material glass,
            Material metal, Material rubber, Material lightWarm, Material lightRed)
        {
            var changed = false;
            for (int i = 0; i < source.Length; i++)
            {
                var replacement = Remap(source[i], seat, glass, metal, rubber, lightWarm, lightRed);
                if (replacement != null && replacement != source[i]) { source[i] = replacement; changed = true; }
            }
            if (changed) renderer.sharedMaterials = source;
        }

        private static Material Remap(Material source, Material seat, Material glass, Material metal,
            Material rubber, Material lightWarm, Material lightRed)
        {
            string name = MaterialName(source);
            if (name.Contains("pneu") || name.Contains("tire") || name.Contains("rubber")) return rubber;
            if (name.Contains("vidro") || name.Contains("glass")) return glass;
            if (name.Contains("poltrona") || name.Contains("seat")) return seat;
            if (name.Contains("farol") || name.Contains("lightwarm")) return lightWarm;
            if (name.Contains("lanterna") || name.Contains("redpaint")) return lightRed;
            if (name.Contains("metal")) return metal;
            return null;
        }

        // Body texture is mapped in the coach's own space: horizontal bands
        // follow real height and the Transbrothers text sits on both sides.
        private static Vector2 ExteriorUv(Vector3 p, Vector3 normal)
        {
            if (Mathf.Abs(normal.y) > .6f)
                return new Vector2(.5f + p.x / 8f, .88f + Mathf.Clamp01(p.z / 10.9f + .5f) * .09f);
            if (Mathf.Abs(normal.x) > Mathf.Abs(normal.z))
            {
                // Sides: the whole livery width fits once along the coach.
                return new Vector2(.5f + p.z / 14f, p.y / 3.54f);
            }
            // Front/back: sample the clean left border of the texture so the
            // side lettering never wraps cut off around the nose or tail.
            return new Vector2(.08f + Mathf.Clamp01(p.x / 3.36f + .5f) * .12f, p.y / 3.54f);
        }
    }
}
