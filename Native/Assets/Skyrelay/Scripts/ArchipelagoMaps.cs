using System;
using UnityEngine;

namespace Skyrelay
{
    // Coordinates in tenths of a board unit, positive z toward the back of the table.
    // Every pass has a permanent way around it. The weather only changes shortcuts.
    sealed class ArchipelagoMap : Chart
    {
        internal const int First = 23;
        internal readonly int[] sites;
        internal readonly CardKind?[] prizes;
        internal readonly bool[] passes;
        internal readonly int[] weather, events;

        internal static Atlas Extend(Atlas atlas)
        {
            var chapter = new[] {
                // Open crescent. Both lighthouse branches reach the workshop in the inlet.
                new ArchipelagoMap("雾灯浅湾", new[]{(11,2,21)}, Array.Empty<int>(), 1,
                    new[] {(-57,-15),(-53,18),(-31,-30),(-29,4),(-17,31),(-3,-16),
                           (7,15),(20,-32),(33,1),(38,30),(58,-20),(59,14)},
                    new[]{3,8}, Array.Empty<int>(), Array.Empty<int>(),
                    new[]{(2,CardKind.ScoutFlare),(6,CardKind.IronWall),(7,CardKind.Rally)},
                    new[]{4,5}, new[]{9}, -1, Array.Empty<(int,int)>(), new[]{5}),
                // The central crystal has two exposed flanks and a saddle on either side.
                new ArchipelagoMap("分潮峡", new[]{(12,2,29)}, new[]{2}, 2,
                    new[] {(-59,0),(-47,-30),(-45,30),(-29,0),(-16,28),(-15,-29),
                           (0,0),(17,29),(16,-29),(30,0),(46,30),(46,-30),(59,0)},
                    new[]{3,9}, new[]{5,7}, Array.Empty<int>(),
                    new[]{(2,CardKind.CloudBridge),(6,CardKind.FrostSeal),(11,CardKind.ScoutFlare)},
                    new[]{4,8}, new[]{3,9}, 6, new[]{(3,6),(6,9)}, new[]{6}),
                // Sheltered low road below the north ridge, or climb to the wind anchors.
                new ArchipelagoMap("锚风台", new[]{(11,2,30)}, new[]{1,2}, 3,
                    new[] {(-59,-26),(-58,10),(-40,32),(-32,-12),(-13,10),(-6,-32),
                           (10,32),(14,-4),(30,-29),(33,15),(56,32),(60,-5),(-15,36),(56,-32)},
                    new[]{3,9}, new[]{5,6}, new[]{4,7},
                    new[]{(2,CardKind.ScoutFlare),(5,CardKind.Skyfire),(8,CardKind.Rally)},
                    new[]{12,8}, new[]{4}, -1, new[]{(4,7),(5,7)}, new[]{4,7,3,9}),
                // An open ring with a fortified east gate. The southern port can bypass the rim.
                new ArchipelagoMap("月门环礁", new[]{(6,2,33),(13,2,11)}, new[]{4,3}, 4,
                    new[] {(-59,2),(-47,30),(-46,-29),(-20,34),(-20,-32),(6,30),
                           (59,0),(7,-33),(32,33),(34,-29),(-29,1),(0,0),(29,1),(57,29)},
                    new[]{10,12}, new[]{4,8}, new[]{3,9},
                    new[]{(1,CardKind.CloudBridge),(11,CardKind.ForcedMarch),(7,CardKind.ScoutFlare)},
                    new[]{5,7}, new[]{6,12}, -1, new[]{(10,11),(11,12)}, new[]{11,7,5,12}),
                // Two pockets meet at a narrow waist. The amber fleet starts on the north shore.
                new ArchipelagoMap("双帆袋", new[]{(12,2,29),(11,2,12),(8,3,19)}, new[]{1,3}, 0,
                    new[] {(-56,-25),(-59,12),(-40,34),(-34,1),(-31,-35),(-12,27),
                           (1,5),(1,-36),(17,31),(33,4),(40,-29),(56,22),(60,-9),(-14,-15),(17,-16)},
                    new[]{3,9}, new[]{5,7}, new[]{4,8},
                    new[]{(1,CardKind.Conscript),(6,CardKind.CloudBridge),(10,CardKind.IronWall)},
                    new[]{2,10}, new[]{3,9}, -1, new[]{(3,6),(6,9)}, new[]{3,9,4,8}),
                // Four corners contest a high central observatory. No one owns it at dawn.
                new ArchipelagoMap("星海王座", new[]{(12,2,29),(2,3,17),(10,4,17)}, new[]{4,1,2}, 4,
                    new[] {(-60,-27),(-59,7),(-49,34),(-36,-10),(-22,10),(-8,-33),
                           (2,0),(2,31),(22,-16),(32,11),(38,-36),(58,-12),(58,26),
                           (-34,-36),(-23,36),(27,36)},
                    new[]{3,9}, new[]{5,7}, new[]{4,8},
                    new[]{(1,CardKind.Rally),(6,CardKind.ScoutFlare),(11,CardKind.CloudBridge)},
                    new[]{13,15}, new[]{4,8}, 6, new[]{(4,6),(6,8)}, new[]{6,3,9,5,7})
            };
            Array.Resize(ref atlas.maps, First + chapter.Length);
            Array.Copy(chapter, 0, atlas.maps, First, chapter.Length);
            return atlas;
        }

        ArchipelagoMap(string name, (int index,int side,int units)[] rivals, int[] cycle, int sky, (int x,int z)[] points, int[] lights, int[] ferries,
            int[] anchors, (int index,CardKind card)[] awards, int[] mills, int[] forts, int crystal,
            (int a,int b)[] gates, int[] centers)
        {
            title = name;
            region = sky;
            scale = .55f;
            weather = centers;
            events = cycle;
            int n = points.Length;
            sites = new int[n];
            prizes = new CardKind?[n];
            towers = new Site[n];
            obstacles = new Obstacle[gates.Length];
            routes = new Route[n*n];
            passes = new bool[n*n];
            foreach (int i in lights) sites[i] = 1;
            foreach (int i in ferries) sites[i] = 2;
            foreach (int i in anchors) sites[i] = 3;
            foreach (var (i, card) in awards)
            {
                prizes[i] = card;
                if (sites[i] == 0) sites[i] = 4;
            }
            for (int i = 0; i < n; i++)
            {
                bool guard = Array.IndexOf(forts,i) >= 0;
                bool factory = Array.IndexOf(mills,i) >= 0;
                var (x,z) = points[i];
                towers[i] = new Site {
                    point = new Vector3(.1f*x, i == crystal ? .48f : guard ? .35f : sites[i] == 1 ? .22f : 0, -.1f*z),
                    kind = i == crystal ? "Beacon" : guard ? "Guard" : factory ? "Factory" : "Tower",
                    max = i == crystal ? 48 : guard ? 42 : factory ? 34 : 38,
                    units = i == crystal ? 9 : guard ? 5 : factory ? 7 : 3 + i%3
                };
            }
            void Fleet(int i,int owner,int count)
            {
                towers[i].owner = owner;
                towers[i].units = count;
                towers[i].tier = 1;
            }
            Fleet(0,1,28);
            foreach (var (i,side,count) in rivals) Fleet(i,side,count);
            for (int k=0; k<gates.Length; k++)
            {
                var (a,b) = gates[k];
                var p = (towers[a].point + towers[b].point)*.5f;
                obstacles[k] = new Obstacle {kind="ridge",x=p.x,z=p.z,summit=.68f};
                passes[a*n+b] = passes[b*n+a] = true;
            }
            for (int i=0; i<n; i++)
            for (int j=0; j<n; j++)
            {
                var a = towers[i].point;
                var b = towers[j].point;
                bool block = i==j || Vector3.Distance(a,b) > (gates.Length == 0 ? 6.5f : 9f);
                foreach (var peak in obstacles)
                {
                    Vector2 start = new Vector2(a.x,a.z), delta = new Vector2(b.x-a.x,b.z-a.z);
                    Vector2 p = new Vector2(peak.x,peak.z) - start;
                    if (!block && (p - delta*Mathf.Clamp01(Vector2.Dot(p,delta)/delta.sqrMagnitude)).sqrMagnitude < .66f)
                        block = true;
                }
                routes[i*n+j] = new Route {blocked=block,hits=Array.Empty<Contact>()};
            }
        }
    }
}
