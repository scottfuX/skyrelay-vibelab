using System.Collections.Generic;
using UnityEngine;

namespace Skyrelay
{
    // All trails, steam, ripples and sparks share one board-local mesh, including in stereo.
    sealed class BattleFx
    {
        readonly Mesh mesh = new Mesh { name = "Wake and stardust" };
        readonly Material material = new Material(Resources.Load<Shader>("Wisp"));
        readonly Transform board;
        readonly List<Vector3> vertices = new List<Vector3>(4096);
        readonly List<Color> colors = new List<Color>(4096);
        readonly List<int> indices = new List<int>(6144);
        readonly List<(Vector3 at, int side, ImpactKind kind, float start)> bursts = new List<(Vector3, int, ImpactKind, float)>();
        static readonly Color Gold = new Color(1, .69f, .21f);
        static readonly Color Ice = new Color(.32f, 1, .86f);
        float time;
        Vector3 right, up;

        public BattleFx(Transform parent)
        {
            board = parent;
            mesh.MarkDynamic();
            Visuals.MeshObject("Battle effects", mesh, parent, Vector3.zero, Vector3.one, material);
        }

        public void Dispose()
        {
            Object.Destroy(mesh);
            Object.Destroy(material);
        }

        public void Clear()
        {
            mesh.Clear();
            bursts.Clear();
        }

        public void Begin(Camera eye, float clock)
        {
            time = clock;
            vertices.Clear();
            colors.Clear();
            indices.Clear();
            right = board.InverseTransformDirection(eye.transform.right);
            up = board.InverseTransformDirection(eye.transform.up);
        }

        public void Burst(Vector3 at, int side, ImpactKind kind)
        {
            if (bursts.Count < 32) bursts.Add((at, side, kind, time));
        }

        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
        {
            int i = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
            for (int j = 0; j < 4; j++) colors.Add(color);
            indices.Add(i); indices.Add(i+1); indices.Add(i+2);
            indices.Add(i); indices.Add(i+2); indices.Add(i+3);
        }

        void Star(Vector3 p, float radius, Color color)
        {
            var w = right * radius;
            var h = up * radius;
            Quad(p-w*.33f, p+h, p+w*.33f, p-h, color);
            Quad(p-w, p+h*.26f, p+w, p-h*.26f, color);
        }

        static Vector3 Radial(float a) => new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));

        void Ripple(Vector3 p, float radius, float width, Color color)
        {
            var prev = Vector3.right;
            for (int i = 1; i <= 40; i++)
            {
                var next = Radial(i * Mathf.PI / 20);
                Quad(p+prev*radius, p+next*radius, p+next*(radius+width), p+prev*(radius+width), color);
                prev = next;
            }
        }

        void Shade(Vector3 p, float radius)
        {
            var shadow = new Color(.018f, .026f, .069f, .41f);
            var edge = shadow;
            edge.a = 0;
            int center = vertices.Count;
            vertices.Add(p);
            colors.Add(shadow);
            for (int i = 0; i <= 18; i++)
            {
                vertices.Add(p + Radial(i*Mathf.PI/9)*radius);
                colors.Add(edge);
                if (i == 0) continue;
                indices.Add(center);
                indices.Add(center+i);
                indices.Add(center+i+1);
            }
        }

        public void Island(TowerState tower, Vector3 p, float scale, bool warning, bool selected,
            bool rallied = false, bool inspired = false, bool criticalDanger = false)
        {
            float phase = time + tower.Index * 1.7f;
            if (!tower.Port)
            {
                var foot = p + new Vector3(.18f*tower.Radius, .069f, .13f*tower.Radius);
                Shade(foot, tower.Radius*.85f);
                Shade(foot + Vector3.right * (.21f*tower.Radius), tower.Radius*.59f);
            }
            else
            {
                for (int i = 0; i < 12; i++)
                {
                    float t = Mathf.Repeat(time*.83f+i*.087f, 1);
                    var point = p + new Vector3(-.65f+.18f*Mathf.Sin(i*8)-.13f*t, -.22f-2.13f*t, -1.4f-.22f*t)*scale;
                    var w = right*.017f;
                    var h = Vector3.up*.089f;
                    Quad(point-w, point+h, point+w, point-h, new Color(.51f, .99f, 1, .73f*(1-t)));
                }
            }
            if (criticalDanger)
            {
                for (int r = 0; r < 2; r++)
                {
                    float t = Mathf.Repeat(phase * 1.95f + r * 0.5f, 1f);
                    var red = new Color(1f, .14f, .06f, (1f - t) * .95f);
                    Ripple(p + Vector3.up * .15f, tower.Radius + .08f + .44f * t, .095f * (1f - t * .35f), red);
                }
            }
            else if (warning || selected)
            {
                float t = Mathf.Repeat(phase * (rallied ? 1.65f : 1.25f), 1);
                var tint = warning ? new Color(1, .25f, .035f) : rallied ? Color.Lerp(Ice, Gold, .52f) : Ice;
                tint.a = (1-t)*.88f;
                Ripple(p + Vector3.up*.12f, tower.Radius+.1f+.32f*t, rallied ? .085f : .065f, tint);
                if (rallied)
                {
                    var inner = Color.Lerp(Gold, Color.white, .35f);
                    inner.a = .55f + .35f * Mathf.Sin(phase * 6f);
                    Ripple(p + Vector3.up * .14f, tower.Radius + .05f, .055f, inner);
                }
            }
            if (inspired)
            {
                float aura = Mathf.Repeat(phase * 1.4f, 1f);
                var glow = Color.Lerp(Gold, Ice, .30f);
                glow.a = (1f - aura) * .72f;
                Ripple(p + Vector3.up * .16f, tower.Radius + .06f + .26f * aura, .06f, glow);
                for (int j = 0; j < 4; j++)
                {
                    float mt = Mathf.Repeat(phase * .95f + j * .25f, 1f);
                    float a = phase * 2.4f + j * 1.57f;
                    var mote = Radial(a) * (tower.Radius * .68f) + Vector3.up * (.38f + mt * 1.35f);
                    var c = j % 2 == 0 ? Gold : Color.white;
                    c.a = (1f - mt) * .92f;
                    Star(p + mote, .072f * (1f - mt * .4f), c);
                }
            }
            if (tower.Kind == TowerKind.Beacon)
            {
                for (int j = 0; j < 5; j++)
                {
                    float a = phase*1.67f + j*1.257f;
                    var glint = Radial(a)*.58f + Vector3.up*(1.18f + .36f*Mathf.Sin(a*2));
                    Star(p + glint*scale, .07f+.035f*Mathf.Cos(a*3), Gold);
                }
            }
            if (tower.Kind != TowerKind.Factory) return;
            for (int side = -1; side <= 1; side += 2)
            for (int j = 0; j < 5; j++)
            {
                float t = Mathf.Repeat(phase*.73f + j*.2f + side*.15f, 1);
                var point = p + new Vector3(.36f*side + .51f*t*t, 1.77f + .091f*side + t*.5f, .235f)*scale;
                float size = (.044f+t*.15f)*scale;
                var w = right*size;
                var h = up*size;
                var steam = new Color(.85f, .94f, 1, .7f*(1-t));
                Quad(point-w, point+h, point+w, point-h, steam);
            }
        }

        public void Wake(MatchModel match, FlightState flight)
        {
            Vector2 travel = match.Towers[flight.To].Position - match.Towers[flight.From].Position;
            var normal = new Vector3(-travel.y, 0, travel.x).normalized;
            var dye = Color.Lerp(Voyage.Factions[flight.Side].linear, Color.white, .18f);
            for (int side = -1; side <= 1; side += 2)
            {
                var last = flight.Position + normal*(side*.17f);
                for (int j = 1; j <= 10; j++)
                {
                    float t = j*.1f;
                    float progress = flight.Progress - .29f*t/flight.Duration;
                    var point = match.FlightPosition(flight, Mathf.Max(progress, 0)) + normal*(side*.17f*(1-t));
                    dye.a = .95f*(1-t);
                    var w = up*(.05f*(1-t));
                    Quad(last-w, last+w, point+w, point-w, dye);
                    if (progress <= 0) break;
                    last = point;
                }
            }
        }

        public void ClashSparks(Vector3 at)
        {
            for (int j = 0; j < 6; j++)
            {
                float t = Mathf.Repeat(time * 3.8f + j * .17f, 1f);
                float a = time * 5.2f + j * 1.05f;
                var dir = new Vector3(Mathf.Cos(a), .35f + Mathf.Sin(a * 2f) * .4f, Mathf.Sin(a));
                var p = at + dir * (.14f + t * .42f);
                var c = j % 2 == 0 ? Gold : Color.white;
                c.a = (1f - t) * .95f;
                Star(p, (.085f + .03f * (j % 2)) * (1f - t * .5f), c);
            }
        }

        public void Draw()
        {
            for (int i = bursts.Count - 1; i >= 0; i--)
            {
                var b = bursts[i];
                bool capture = b.kind == ImpactKind.Capture;
                bool aid = b.kind == ImpactKind.Aid;
                float t = (time-b.start) / (capture ? 1.35f : .66f);
                if (t >= 1) { bursts.RemoveAt(i); continue; }
                float ease = 1-(1-t)*(1-t);
                var color = aid ? Ice : Color.Lerp(Voyage.Factions[b.side].linear, Gold, .38f);
                color.a = 1-t;
                float size = capture ? 1.85f : aid ? 1.24f : .92f;
                Ripple(b.at + Vector3.up*.16f, size*(.35f+ease*.92f), (capture ? .16f : .12f)*(1-t), color);
                if (capture)
                {
                    var crest = Gold;
                    crest.a = (1f - t) * .92f;
                    Ripple(b.at + Vector3.up * .24f, size * (.18f + ease * 1.18f), .11f * (1f - t), crest);
                }
                for (int j = 0; j < (capture ? 28 : 13); j++)
                {
                    var direction = Radial(j*2.4f);
                    var p = b.at + direction*size*(.45f+ease*(.24f+j%5*.094f));
                    p.y += .22f + size*(aid ? ease : (capture ? 1.85f : 1.5f + j%4*.5f)*t*(1-t));
                    var spark = j%3 == 0 ? Color.white : j%3 == 1 ? Gold : color;
                    spark.a = 1-t;
                    Star(p, ((capture ? .11f : .09f) + .035f*(j%3))*(1-t), spark);
                }
            }
            mesh.Clear();
            if (indices.Count == 0) return;
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0);
        }
    }
}
