using UnityEngine;

namespace Ermo
{
    public sealed partial class RodoviariaWorld
    {
        private Vector3 GatePosition(int index) => new Vector3(GateFirstX + GateSpacing * index, 0f, HallNorth);

        private Material Tiled(Material source, string key, float u, float v, float meters)
            => Art.Tiled(source, key, u, v, meters);

        private void WallAlongX(string name, float z, float x0, float x1, float y0, float y1, Material material,
            float thickness = .5f)
        {
            if (x1 - x0 < .01f || y1 - y0 < .01f) return;
            geo.Box(name, new Vector3((x0 + x1) * .5f, (y0 + y1) * .5f, z),
                new Vector3(x1 - x0, y1 - y0, thickness), material);
        }

        private void WallAlongZ(string name, float x, float z0, float z1, float y0, float y1, Material material,
            float thickness = .5f)
        {
            if (z1 - z0 < .01f || y1 - y0 < .01f) return;
            geo.Box(name, new Vector3(x, (y0 + y1) * .5f, (z0 + z1) * .5f),
                new Vector3(thickness, y1 - y0, z1 - z0), material);
        }

        private void BuildGround()
        {
            geo.Box("Nave terrazzo floor", new Vector3(0f, -.25f, -45f), new Vector3(150f, .5f, 140f),
                Tiled(Art.FloorTile, "nave", 150f, 140f, 2.4f));
            geo.Box("Platform asphalt", new Vector3(0f, -.26f, 122.5f), new Vector3(150f, .5f, 195f),
                Tiled(Art.Asphalt, "platform", 150f, 195f, 6f));
            geo.Box("Wing slab", new Vector3(115f, MezzanineY - .3f, 42.5f), new Vector3(80f, .6f, 165f),
                Tiled(Art.FloorTerrazzo, "wing", 80f, 165f, 2f));
            geo.Box("South threshold", new Vector3(0f, .01f, -115.8f), new Vector3(24f, .2f, 1.6f),
                Art.Concrete, false);
            // Long painted lane lines keep the apron readable in fog.
            for (int i = 0; i < 7; i++)
            {
                float x = -66f + i * 22f;
                geo.Box("Lane line", new Vector3(x, .015f, 122f), new Vector3(.12f, .01f, 176f),
                    Art.YellowPaint, false, false);
            }
            for (int i = 0; i < 9; i++)
                geo.Box("Crosswalk", new Vector3(-12f + i * 3f, .02f, 30f), new Vector3(1.4f, .01f, 5f),
                    Art.WhitePaint, false, false);
        }

        private void BuildHallShell()
        {
            var wall = Tiled(Art.WallPlaster, "shell", 160f, 20f, 3.5f);
            var band = Tiled(Art.WallBand, "band", 160f, 1.3f, 3f);

            // South entrance: a wide glazed portal between two full-height walls.
            WallAlongX("South wall west", HallSouth - .3f, HallWest, -9f, 0f, 20f, wall, .6f);
            WallAlongX("South wall east", HallSouth - .3f, 9f, HallEast, 0f, 20f, wall, .6f);
            WallAlongX("South portal header", HallSouth - .3f, -9f, 9f, 6.1f, 20f, wall, .6f);
            geo.Box("Entrance glass", new Vector3(0f, 3f, HallSouth + .02f), new Vector3(18f, 6f, .10f), Art.Glass);
            for (int i = 0; i <= 6; i++)
                geo.Box("Entrance mullion", new Vector3(-9f + i * 3f, 3f, HallSouth + .08f),
                    new Vector3(.12f, 6f, .22f), Art.DarkMetal, false);
            geo.Box("Entrance threshold", new Vector3(0f, .08f, HallSouth + .45f), new Vector3(18.6f, .16f, .9f),
                Art.DarkMetal, false);
            geo.Barrier("Closed entrance barrier", new Vector3(0f, 3f, HallSouth + .3f), new Vector3(18.8f, 6f, .5f));

            // Deep side walls. The east one opens into the elevated food court.
            WallAlongZ("West wall", HallWest - .3f, HallSouth, HallNorth, 0f, 20f, wall, .6f);
            WallAlongZ("East wall south", HallEast + .3f, HallSouth, -12f, 0f, 20f, wall, .6f);
            WallAlongZ("East wall north", HallEast + .3f, 4f, HallNorth, 0f, 20f, wall, .6f);
            WallAlongZ("East wall underpass", HallEast + .3f, -12f, 4f, 0f, MezzanineY, wall, .6f);
            WallAlongZ("East wall over pass", HallEast + .3f, -12f, 4f, 12.6f, 20f, wall, .6f);
            geo.Box("Food court portal header", new Vector3(HallEast + .05f, 12.4f, -4f),
                new Vector3(1.4f, .5f, 16f), Art.DarkMetal);
            geo.Box("Food court portal jamb south", new Vector3(HallEast + .05f, 9.95f, -12f),
                new Vector3(1.4f, 5.5f, .5f), Art.DarkMetal);
            geo.Box("Food court portal jamb north", new Vector3(HallEast + .05f, 9.95f, 4f),
                new Vector3(1.4f, 5.5f, .5f), Art.DarkMetal);

            // Horizontal painted bands and pilasters give the long walls a scale.
            foreach (float x in new[] { HallWest + .32f, HallEast - .32f })
            {
                geo.Box("Wall band", new Vector3(x, 4.2f, -45f), new Vector3(.06f, 1.1f, 140f), band, false);
                geo.Box("Wall band upper", new Vector3(x, 13.2f, -45f), new Vector3(.06f, .5f, 140f), band, false);
            }
            for (int i = 0; i < 12; i++)
            {
                float z = HallSouth + 8f + i * 12f;
                foreach (float x in new[] { HallWest + .45f, HallEast - .45f })
                    geo.Box("Wall pilaster", new Vector3(x, 10f, z), new Vector3(.7f, 20f, .7f), wall, false);
            }

            // North wall becomes the twelve boarding gates.
            float cursor = HallWest;
            for (int i = 0; i < GateCount; i++)
            {
                float gateX = GateFirstX + GateSpacing * i;
                WallAlongX("Gate pier " + i, HallNorth - .3f, cursor, gateX - 2.4f, 0f, 5.2f, wall, .6f);
                cursor = gateX + 2.4f;
                geo.Box("Gate frame left " + i, new Vector3(gateX - 2.45f, 2.6f, HallNorth - .15f),
                    new Vector3(.22f, 5.2f, .5f), Art.DarkMetal, false);
                geo.Box("Gate frame right " + i, new Vector3(gateX + 2.45f, 2.6f, HallNorth - .15f),
                    new Vector3(.22f, 5.2f, .5f), Art.DarkMetal, false);
                geo.Box("Gate lintel " + i, new Vector3(gateX, 5.22f, HallNorth - .15f),
                    new Vector3(5.1f, .24f, .5f), Art.DarkMetal, false);
                geo.Box("Gate rubber threshold " + i, new Vector3(gateX, .03f, HallNorth - .2f),
                    new Vector3(4.8f, .06f, .8f), Art.Rubber, false, false);
            }
            WallAlongX("Gate pier last", HallNorth - .3f, cursor, HallEast, 0f, 5.2f, wall, .6f);
            WallAlongX("Gate wall upper", HallNorth - .3f, HallWest, HallEast, 5.2f, 20f, wall, .6f);
            geo.Box("Gate wall band", new Vector3(0f, 5.9f, HallNorth - .62f), new Vector3(150f, .55f, .06f), band, false);
        }

        private void BuildMezzanine()
        {
            var floor = Tiled(Art.FloorTerrazzo, "mezz", 150f, 140f, 2f);
            geo.Box("South mezzanine", new Vector3(0f, MezzanineY - .3f, HallSouth + MezzanineDepth * .5f),
                new Vector3(150f, .6f, MezzanineDepth), floor);
            // The south band already spans the full width, so the side bands
            // must start where it ends. Spanning them all the way to the south
            // wall duplicated the corner slabs at exactly the same height and
            // the terrazzo floor shimmered/flickered there (z-fighting).
            float sideStartZ = HallSouth + MezzanineDepth;
            float sideDepth = HallNorth - sideStartZ;
            float sideCenterZ = (sideStartZ + HallNorth) * .5f;
            geo.Box("East mezzanine", new Vector3(HallEast - MezzanineDepth * .5f, MezzanineY - .3f, sideCenterZ),
                new Vector3(MezzanineDepth, .6f, sideDepth), floor);
            geo.Box("West mezzanine", new Vector3(HallWest + MezzanineDepth * .5f, MezzanineY - .3f, sideCenterZ),
                new Vector3(MezzanineDepth, .6f, sideDepth), floor);
            geo.Box("South mezzanine fascia", new Vector3(0f, MezzanineY - .62f, -99f),
                new Vector3(150f, .65f, .35f), Art.WallBand, false);
            // The fascias still run the full length: they trim the south band's
            // side edges in the corners the slabs no longer cover.
            geo.Box("East mezzanine fascia", new Vector3(59f, MezzanineY - .62f, -45f),
                new Vector3(.35f, .65f, 140f), Art.WallBand, false);
            geo.Box("West mezzanine fascia", new Vector3(-59f, MezzanineY - .62f, -45f),
                new Vector3(.35f, .65f, 140f), Art.WallBand, false);

            // Cross bridges make the ring a real loop.
            foreach (float z in new[] { -60f, -5f })
            {
                geo.Box("Cross bridge", new Vector3(0f, MezzanineY - .18f, z), new Vector3(118f, .36f, 5f), floor);
                geo.Beam("Bridge beam", new Vector3(-59f, MezzanineY - .55f, z - 2.2f),
                    new Vector3(59f, MezzanineY - .55f, z - 2.2f), .35f, Art.DarkMetal);
                geo.Beam("Bridge beam", new Vector3(-59f, MezzanineY - .55f, z + 2.2f),
                    new Vector3(59f, MezzanineY - .55f, z + 2.2f), .35f, Art.DarkMetal);
                geo.Railing(new Vector3(-59f, MezzanineY, z - 2.5f), new Vector3(59f, MezzanineY, z - 2.5f), 1.05f, Art.DarkMetal);
                geo.Railing(new Vector3(-59f, MezzanineY, z + 2.5f), new Vector3(59f, MezzanineY, z + 2.5f), 1.05f, Art.DarkMetal);
                foreach (float x in new[] { -30f, 30f })
                    geo.Beam("Bridge hanger", new Vector3(x, MezzanineY + 7.4f, z),
                        new Vector3(x, RoofHeight(x) - .5f, z), .11f, Art.DarkMetal);
            }

            // Inner-edge railings, split around stairs, escalators and bridges.
            // They start where the south band really opens onto the nave: the
            // two corners belong to the side mezzanines and used to be fenced
            // off, forcing the player to jump the railing to reach the ring.
            RailingLineZ(-99f, -59f, -50.6f);
            RailingLineZ(-99f, -45.4f, -37f);
            RailingLineZ(-99f, -31f, 31f);
            RailingLineZ(-99f, 37f, 45.4f);
            RailingLineZ(-99f, 50.6f, 59f);
            foreach (float x in new[] { 59f, -59f })
            {
                RailingLineX(x, -99f, -62.5f);
                RailingLineX(x, -57.5f, -7.5f);
                RailingLineX(x, -2.5f, HallNorth);
            }
        }

        private void RailingLineZ(float z, float x0, float x1)
        {
            for (float x = x0; x < x1 - .1f; x += 12f)
                geo.Railing(new Vector3(x, MezzanineY, z), new Vector3(Mathf.Min(x1, x + 12f), MezzanineY, z), 1.05f, Art.DarkMetal);
        }

        private void RailingLineX(float x, float z0, float z1)
        {
            for (float z = z0; z < z1 - .1f; z += 12f)
                geo.Railing(new Vector3(x, MezzanineY, z), new Vector3(x, MezzanineY, Mathf.Min(z1, z + 12f)), 1.05f, Art.DarkMetal);
        }

        private void BuildStairs()
        {
            foreach (float x in new[] { -34f, 34f })
                geo.StairFlight("Nave stairs", new Vector3(x, MezzanineY, -99f), 16f, 6f, MezzanineY, 24,
                    Art.Concrete, Art.DarkMetal);
            foreach (float x in new[] { -48f, 48f })
                geo.Escalator("Escalator", new Vector3(x, MezzanineY, -99f), 20f, 4.4f, MezzanineY,
                    Art.Metal, Art.Glass);
            // The escalator wells read as machinery from the hall floor; the
            // soffit has to follow the flight, otherwise a flat slab hangs in
            // the air above the steps. The old motor block at the foot read as
            // a black square and boxed in the landing, so the exit is left open
            // like the other flights.
            foreach (float x in new[] { -48f, 48f })
                geo.Slab("Escalator well", new Vector3(x, MezzanineY - .5f, -99f),
                    new Vector3(x, -.5f, -79f), 5.2f, .4f, Art.DarkMetal);
        }

        private void BuildHallRoof()
        {
            float ySide = 20f, yRidge = 28f;
            var roof = Tiled(Art.Roof, "roof", 150f, 140f, 3f);
            geo.Slab("West roof slope", new Vector3(HallWest, ySide, -45f), new Vector3(0f, yRidge, -45f),
                140f, .45f, roof, false);
            geo.Slab("East roof slope", new Vector3(0f, yRidge, -45f), new Vector3(HallEast, ySide, -45f),
                140f, .45f, roof, false);
            geo.Box("Ridge skylight", new Vector3(0f, yRidge + .06f, -45f), new Vector3(12f, .12f, 136f),
                Art.Skylight, false, false);
            foreach (float z in new[] { -111f, -99f, -87f, -75f, -63f, -51f, -39f, -27f, -15f, -3f, 9f, 21f })
            {
                geo.Box("Skylight rib", new Vector3(0f, yRidge + .16f, z), new Vector3(13.2f, .22f, .22f),
                    Art.DarkMetal, false, false);
                geo.Beam("Roof truss chord", new Vector3(-72f, ySide + .45f, z), new Vector3(72f, ySide + .45f, z),
                    .34f, Art.DarkMetal);
                geo.Beam("Roof king post", new Vector3(0f, ySide + .45f, z), new Vector3(0f, yRidge - .2f, z),
                    .26f, Art.DarkMetal);
                foreach (float x in new[] { -48f, -24f, 24f, 48f })
                {
                    Vector3 foot = new Vector3(x, ySide + .45f, z);
                    Vector3 apex = new Vector3(0f, yRidge - .2f, z);
                    geo.Beam("Roof rafter", foot, apex, .22f, Art.DarkMetal);
                    geo.Beam("Roof web", foot, new Vector3(x * .45f, Mathf.Lerp(ySide + .45f, yRidge - .2f, .55f), z),
                        .15f, Art.DarkMetal);
                }
            }
            foreach (float x in new[] { -62f, -44f, -22f, 22f, 44f, 62f })
            {
                float y = RoofHeight(x) - .55f;
                geo.Beam("Purlins", new Vector3(x, y, -113f), new Vector3(x, y, 23f), .16f, Art.DarkMetal);
            }
            // Fine roof ribs give the underside a readable grain from below.
            for (float x = -66f; x <= 66f; x += 11f)
            {
                if (Mathf.Abs(Mathf.Abs(x) - 62f) < 1f || Mathf.Abs(Mathf.Abs(x) - 44f) < 1f ||
                    Mathf.Abs(Mathf.Abs(x) - 22f) < 1f) continue;
                float y = RoofHeight(x) - .28f;
                geo.Beam("Roof rib", new Vector3(x, y, -113f), new Vector3(x, y, 23f), .07f, Art.DarkMetal);
            }
            // Transverse deck seams, following the pitch on both slopes. They
            // stop the roof reading as a smooth tent from the mezzanine.
            for (float z = -110f; z <= 22f; z += 12f)
            {
                geo.Beam("Roof seam west", new Vector3(-72f, RoofHeight(-72f) - .05f, z),
                    new Vector3(0f, 27.95f, z), .035f, Art.DarkMetal);
                geo.Beam("Roof seam east", new Vector3(0f, 27.95f, z),
                    new Vector3(72f, RoofHeight(72f) - .05f, z), .035f, Art.DarkMetal);
            }

            // The gables must overlap the roof edge: placed half a metre
            // outside it, the seam left a slot that let the low sun into the
            // nave as a bright stripe. Centering them just .1 m outside keeps
            // the .55 m thick gable engaged with both the roof and the wall.
            BuildGable(HallSouth - .1f, ySide, yRidge, "South");
            BuildGable(HallNorth + .1f, ySide, yRidge, "North");

            // High clerestory windows in both gables; fog and sky pass through.
            geo.Box("South clerestory", new Vector3(0f, 22.4f, HallSouth + .02f), new Vector3(92f, 1.4f, .10f), Art.Glass, false, false);
            geo.Box("North clerestory", new Vector3(0f, 22.4f, HallNorth - .02f), new Vector3(92f, 1.4f, .10f), Art.Glass, false, false);

            // Orange structural columns from the floor to the eaves.
            for (int i = 0; i < 8; i++)
            {
                float z = HallSouth + 10f + i * 17f;
                foreach (float x in new[] { -62f, 62f })
                {
                    geo.Cylinder("Column", new Vector3(x, 10f, z), .62f, 20f, Art.OrangePaint, true);
                    geo.Box("Column base", new Vector3(x, .35f, z), new Vector3(1.5f, .7f, 1.5f), Art.Concrete);
                }
            }
            for (int i = 0; i < 6; i++)
            {
                float x = -60f + i * 24f;
                foreach (float z in new[] { -93f, -7f })
                {
                    // Keep the stair bays clear: at z=-93 the x=±36 supports
                    // would otherwise pierce the ramp in the middle of the
                    // flight. The z=-7 row supports the upper bridge.
                    if (z < -90f && Mathf.Abs(Mathf.Abs(x) - 34f) < 4f) continue;
                    geo.Cylinder("Mezzanine column", new Vector3(x, MezzanineY * .5f, z), .38f, MezzanineY,
                        Art.OrangePaint, true);
                }
            }
            // The ridge skylight is a real opening in the narrative: a long
            // emissive strip under the roof instead of a hidden box on top.
            geo.Box("Ridge skylight glow", new Vector3(0f, 27.42f, -45f), new Vector3(11.4f, .10f, 134f),
                Art.SkylightGlow, false, false);
        }

        private void BuildGable(float z, float ySide, float yRidge, string label)
        {
            int bands = 8;
            for (int i = 0; i < bands; i++)
            {
                float y0 = ySide + (yRidge - ySide) * i / bands;
                float y1 = ySide + (yRidge - ySide) * (i + 1) / bands;
                float mid = (y0 + y1) * .5f;
                float half = Mathf.Max(.4f, (1f - (mid - ySide) / (yRidge - ySide)) * 75f);
                geo.Box(label + " gable", new Vector3(0f, mid, z), new Vector3(half * 2f, y1 - y0 + .02f, .55f),
                    Art.WallPlaster, false);
            }
        }

        private static float RoofHeight(float x)
        {
            float t = Mathf.Clamp01(1f - Mathf.Abs(x) / 75f);
            return Mathf.Lerp(20f, 28f, t);
        }

        private void BuildPlatforms()
        {
            for (int row = 0; row < 2; row++)
            {
                float z = row == 0 ? 63f : 124f;
                for (int i = 0; i < 6; i++)
                {
                    float x = -65f + i * 26f;
                    var canopy = Model("PontoDeOnibus", "Platform canopy " + (row * 6 + i + 1),
                        new Vector3(x, 0f, z), Vector3.forward, 0f);
                    if (canopy == null) continue;
                    for (int b = 0; b < 3; b++)
                    {
                        var bench = Art.Place("Banco", props, new Vector3(x - 8f + b * 8f, 0f, z - 8.5f), Vector3.forward,
                            0f, 0f, b % 2 == 0 ? new Color(.15f, .32f, .62f) : new Color(.78f, .32f, .08f));
                        if (bench != null) { bench.name = "Platform bench"; BenchCount++; ModelsPlaced++; }
                    }
                    Art.Place("Lixeira", props, new Vector3(x + 9.2f, 0f, z + 8.4f), Vector3.forward, 0f, 0f);
                    if (row == 0)
                        // Bolt the number board to the canopy's middle pillar
                        // instead of leaving it hanging in mid-air 2.5 m in
                        // front of the structure. The pillar's rear face (the
                        // side the buses nose into) sits at local z=-8.54 and
                        // its axis at local x=0.22.
                        Signs.Plate(props, "Platform canopy number", (i * 2 + 1).ToString("00") + " - " + (i * 2 + 2).ToString("00"),
                            new Vector3(x + .22f, 3.4f, z - 8.56f), Vector3.back, .55f,
                            new Color(.92f, .87f, .66f), new Color(.10f, .15f, .13f));
                }
            }

            // Buses nose in toward the terminal, half hidden by fog. The near
            // row is abandoned scenery (bus 23 lives here); the far row runs
            // the timetable and receives the RodoviariaBus behaviour.
            Color[] tints =
            {
                new Color(.78f, .78f, .74f), new Color(.55f, .12f, .10f), new Color(.15f, .27f, .50f),
                new Color(.78f, .63f, .16f), new Color(.18f, .40f, .25f), new Color(.62f, .60f, .52f)
            };
            string[] destinations = { "SAO PAULO", "JOAO PESSOA", "RIO DE JANEIRO", "BELO HORIZONTE", "SALVADOR", "" };
            int busIndex = 0;
            for (int row = 0; row < 2; row++)
            {
                float z = row == 0 ? 42f : 103f;
                for (int i = 0; i < 6; i++)
                {
                    float x = (row == 0 ? -66f : -54f) + i * 24f;
                    var bus = Model("Onibus", "Abandoned bus " + (++busIndex), new Vector3(x, 0f, z), Vector3.back, 0f,
                        tints[i % tints.Length]);
                    if (bus == null) continue;
                    BusCount++;
                    if (row == 1 && i < RodoviariaTimetable.Count)
                    {
                        var departure = RodoviariaTimetable.At(i);
                        var scheduled = bus.AddComponent<RodoviariaBus>();
                        scheduled.Setup(i, departure.Gate, departure.Destination);
                        scheduledBuses.Add(scheduled);
                        bus.name = "Scheduled bus " + (i + 1) + " - " + departure.Destination;
                    }
                    if (!string.IsNullOrEmpty(destinations[i]))
                        Signs.Plate(row == 1 ? bus.transform : props, "Bus destination", destinations[i],
                            new Vector3(x, 2.92f, z - 5.48f), Vector3.back, .26f,
                            new Color(1f, .72f, .18f), new Color(.03f, .03f, .025f), true, 1.5f);
                    // Bus 23 is the one the restroom note points at; its route
                    // plate sits beside the destination blind.
                    if (row == 0 && i == 1)
                        Signs.Plate(props, "Bus route 23", "23",
                            new Vector3(x, 2.45f, z - 5.50f), Vector3.back, .22f,
                            new Color(.92f, .87f, .66f), new Color(.10f, .15f, .13f));
                    if (i == 2 && row == 0)
                    {
                        var puddle = geo.Box("Bus puddle", new Vector3(x + 3f, .012f, z + 8f), new Vector3(7f, .01f, 4f),
                            Puddle(), false, false);
                        puddle.transform.rotation = Quaternion.Euler(0, 14f, 0);
                    }
                }
            }

            // Traffic cones in the driving lane between the two rows.
            for (int i = 0; i < 5; i++)
            {
                geo.Cylinder("Cone", new Vector3(30f + i * 1.4f, .3f, 88f + i * 1.2f), .18f, .6f, Art.OrangePaint, false);
                geo.Box("Cone base", new Vector3(30f + i * 1.4f, .03f, 88f + i * 1.2f), new Vector3(.5f, .06f, .5f),
                    Art.Rubber, false, false);
            }

            // Perimeter: a low wall and mesh fence dissolving into the fog.
            WallAlongX("Platform boundary", PlatformEnd, HallWest, HallEast, 0f, .9f, Art.Concrete, .5f);
            geo.Barrier("Platform limit", new Vector3(0f, 1.6f, PlatformEnd + .1f), new Vector3(150f, 3.2f, .4f));
            for (int i = 0; i <= 15; i++)
                geo.Beam("Fence post", new Vector3(-75f + i * 10f, .9f, PlatformEnd),
                    new Vector3(-75f + i * 10f, 4.2f, PlatformEnd), .08f, Art.Rust);
            foreach (float y in new[] { 1.7f, 2.6f, 3.5f })
                geo.Beam("Fence rail", new Vector3(-75f, y, PlatformEnd), new Vector3(75f, y, PlatformEnd),
                    .035f, Art.Rust);
            foreach (float xSide in new[] { HallWest, HallEast })
            {
                WallAlongZ("Platform side wall", xSide, HallNorth, PlatformEnd, 0f, .9f, Art.Concrete, .5f);
                geo.Barrier("Platform side limit", new Vector3(xSide, 1.6f, 100f), new Vector3(.4f, 3.2f, 150f));
            }

            // Walkway from the gates to the canopies.
            geo.Box("Apron walkway", new Vector3(0f, .005f, 36f), new Vector3(138f, .01f, 3.4f),
                Art.FloorPlatform, false, false);
        }

        private Material Puddle()
        {
            if (puddleMaterial == null)
            {
                puddleMaterial = new Material(Art.LitShader) { name = "Terminal puddle" };
                puddleMaterial.SetColor("_BaseColor", new Color(.070f, .085f, .088f));
                // No reflection probe in the hall: a mirror-smooth puddle would
                // pick up the blue skybox and read as a blue mat. Keep it damp
                // and dark, with only a narrow specular sheen.
                puddleMaterial.SetFloat("_Smoothness", .42f);
                puddleMaterial.SetFloat("_Metallic", 0f);
            }
            return puddleMaterial;
        }
    }
}
