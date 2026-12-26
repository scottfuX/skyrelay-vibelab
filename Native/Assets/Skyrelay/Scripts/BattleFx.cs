using System.Collections.Generic;
using UnityEngine;

namespace Skyrelay
{
    // All trails, steam, ripples and sparks share one board-local mesh, including in stereo.
    sealed partial class BattleFx
    {
        readonly Mesh mesh = new Mesh { name = "Wake and stardust" };
        readonly Material material = new Material(Resources.Load<Shader>("Wisp"));
        readonly Transform board;
        readonly List<Vector3> vertices = new List<Vector3>(8192);
        readonly List<Color> colors = new List<Color>(8192);
        readonly List<int> indices = new List<int>(12288);
        readonly List<(Vector3 at, int side, ImpactKind kind, float start)> bursts = new List<(Vector3, int, ImpactKind, float)>();
        readonly List<(CardKind card, Vector3 at, float start)> cardEffects = new List<(CardKind, Vector3, float)>();
        readonly List<(Vector3 at, float start)> bolts = new List<(Vector3, float)>();
        static readonly Color Gold = new Color(1, .69f, .21f);
        static readonly Color Ice = new Color(.32f, 1, .86f);
        static readonly Color Frost = new Color(.44f, .92f, 1f);
        static readonly Color Ember = new Color(1f, .34f, .09f);
        static readonly Color Storm = new Color(.68f, .52f, 1f);
        internal TableLayout Layout;
        float time, night;
        float victoryStart = float.NegativeInfinity;
        Vector3 viewer;
        Vector3 right, up;

        public BattleFx(Transform parent)
        {
            board = parent;
            mesh.MarkDynamic();
            Visuals.MeshObject("Battle effects", mesh, parent, Vector3.zero, Vector3.one, material);
        }

        public void Dispose()
        {
            Deck.Release(mesh);
            Deck.Release(material);
        }

        public void Clear()
        {
            mesh.Clear();
            victoryStart = float.NegativeInfinity;
            bursts.Clear();
            cardEffects.Clear();
            bolts.Clear();
            signals.Clear();
        }

        public void Begin(Camera eye, float clock, float darkness)
        {
            night = darkness;
            time = clock;
            viewer = eye.transform.position;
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

        public void CardEffect(CardKind card, Vector3 at)
        {
            if (cardEffects.Count < 16) cardEffects.Add((card, at, time));
            if (card == CardKind.Thunderstorm) Lightning(at);
        }

        public void Lightning(Vector3 at)
        {
            if (bolts.Count < 16) bolts.Add((at, time));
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
            bool rallied = false, bool inspired = false, bool criticalDanger = false,
            bool ironWall = false, bool frozen = false)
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
                if (night > .001f)
                {
                    var lamp=p+new Vector3(-1.36f,2.616f,.28f)*scale;
                    var direction=Radial(time*.7854f);
                    var side=Vector3.Cross(Vector3.up,direction)*scale;
                    var end=lamp+direction*(4.6f*scale);
                    var warm=new Color(1,.59f,.12f,.28f*night);
                    var clear=new Color(1,.59f,.12f,0);
                    Quad(lamp-side*.14f,lamp+side*.14f,end+side*.84f,end-side*.84f,warm);
                    colors[colors.Count-1]=colors[colors.Count-2]=clear;
                }
                for (int i = 0; i < 12; i++)
                {
                    float t = Mathf.Repeat(time*.83f+i*.087f, 1);
                    var point = p + new Vector3(-.65f+.18f*Mathf.Sin(i*8)-.13f*t, -.22f-2.13f*t, -1.4f-.22f*t)*scale;
                    var w = right*.017f;
                    var h = Vector3.up*.089f;
                    Quad(point-w, point+h, point+w, point-h, new Color(.51f, .99f, 1, (.73f-.52f*night)*(1-t)));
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
            if (ironWall)
            {
                // Golden protective shield dome rings around fortified keep.
                var wallGold = new Color(1f, .80f, .24f, .82f);
                var wallEdge = new Color(1f, .92f, .58f, .62f);
                Ripple(p + Vector3.up * .24f, tower.Radius + .04f, .095f, wallGold);
                Ripple(p + Vector3.up * (.82f * scale), tower.Radius * .86f, .07f, wallEdge);
                for (int j = 0; j < 6; j++)
                {
                    float a = phase * .85f + j * (Mathf.PI / 3f);
                    Vector3 basePt = p + Radial(a) * (tower.Radius + .06f);
                    Vector3 w = right * .055f;
                    var pillar = new Color(1f, .84f, .34f, .46f + .2f * Mathf.Sin(phase * 3.5f + j));
                    Quad(basePt + Vector3.up * .15f - w, basePt + Vector3.up * (1.28f * scale) - w,
                         basePt + Vector3.up * (1.28f * scale) + w, basePt + Vector3.up * .15f + w, pillar);
                }
            }
            if (frozen)
            {
                // Crystalline frost seal ring + orbiting frost shards.
                var iceRing = new Color(.44f, .92f, 1f, .90f);
                Ripple(p + Vector3.up * .18f, tower.Radius + .06f, .105f, iceRing);
                Ripple(p + Vector3.up * (.64f * scale), tower.Radius * .78f, .065f, new Color(.78f, .98f, 1f, .72f));
                for (int j = 0; j < 6; j++)
                {
                    float a = phase * 1.15f + j * (Mathf.PI / 3f);
                    var shard = p + Radial(a) * (tower.Radius * .88f) + Vector3.up * (.52f + .28f * Mathf.Sin(phase * 2.4f + j));
                    var c = j % 2 == 0 ? Frost : Color.white;
                    c.a = .92f;
                    Star(shard, .135f, c);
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
                var steam = Color.Lerp(new Color(.85f,.94f,1,.7f*(1-t)),new Color(.18f,.31f,.5f,.47f*(1-t)),night);
                Quad(point-w, point+h, point+w, point-h, steam);
            }
        }

        public void Wake(MatchModel match, FlightState flight, bool boosted = false, bool slowed = false)
        {
            Vector2 travel = match.Towers[flight.To].Position - match.Towers[flight.From].Position;
            var normal = new Vector3(-travel.y, 0, travel.x).normalized;
            var dye = boosted ? Gold : slowed ? Storm : Color.Lerp(Voyage.Factions[flight.Side].linear, Color.white, .18f);
            int tailSteps = boosted ? 14 : 10;
            float widthMul = boosted ? .075f : .05f;
            for (int side = -1; side <= 1; side += 2)
            {
                var last = Layout.Project(flight.Position + normal*(side*.17f));
                for (int j = 1; j <= tailSteps; j++)
                {
                    float t = j / (float)tailSteps;
                    float progress = flight.Progress - (boosted ? .38f : .29f)*t/flight.Duration;
                    var point = match.FlightPosition(flight, Mathf.Max(progress, 0)) + normal*(side*.17f*(1-t));
                    if(match.HasWarFog && flight.Side!=MatchModel.PlayerSide && !WithinSight(match,point)) break;
                    point = Layout.Project(point);
                    dye.a = .95f*(1-t);
                    var w = up*(widthMul*(1-t));
                    Quad(last-w, last+w, point+w, point-w, dye);
                    if (progress <= 0) break;
                    last = point;
                }
            }
            if (slowed)
            {
                var spark = Storm;
                spark.a = .85f;
                Star(Layout.Project(flight.Position) + Vector3.up * .25f + right * (Mathf.Sin(time * 18f + flight.From) * .22f), .095f, spark);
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

        void DrawBolt(Vector3 target, float t)
        {
            float fade = 1f - t;
            Vector3 top = target + new Vector3(Mathf.Sin(target.x * 3.1f) * 1.1f, 5.4f, Mathf.Cos(target.z * 2.7f) * 0.9f);
            Vector3 prev = top;
            const int segs = 7;
            for (int s = 1; s <= segs; s++)
            {
                float u = s / (float)segs;
                Vector3 next = Vector3.Lerp(top, target, u);
                if (s < segs)
                    next += right * (Mathf.Sin(s * 7.3f + target.x * 5f) * .36f * (1f - u * .4f));
                Vector3 w = right * (.085f * fade);
                var c = Color.Lerp(Storm, Color.white, .55f);
                c.a = fade;
                Quad(prev - w, prev + w, next + w, next - w, c);
                prev = next;
            }
            var ring = Storm;
            ring.a = fade * .9f;
            Ripple(target + Vector3.up * .16f, .35f + t * 1.45f, .10f * fade, ring);
        }

        public void Celebrate(float start) => victoryStart = start;

        // Two side blooms, a high crown and two late, smaller echoes. Keep the
        // depth shallow relative to the shell radius so sparks stay behind the UI.
        void Fireworks(float age)
        {
            for (int shell = 0; shell < 5; shell++)
            {
                bool echo = shell >= 3;
                float t = age - shell * .41f;
                if (t < 0 || t > 2.22f) continue;
                float x = shell == 2 ? 0 : (shell is 0 or 4 ? -1 : 1) * (echo ? 11f : 8.2f);
                Vector3 center = new(x, shell == 2 ? 5.2f : echo ? 2.6f : 4.42f, echo ? 6.4f : 4.8f);
                float radius = echo ? 2.55f : shell == 2 ? 3.84f : 4.42f;
                float clearance = Vector3.Distance(viewer, board.TransformPoint(center)) - radius * board.lossyScale.x;
                float fade = Mathf.Clamp01((clearance - .32f) / .16f);
                if (fade <= 0) continue;
                Color hue = shell switch
                {
                    0 => new Color(1,.055f,.038f), 1 => new Color(.015f,.35f,1),
                    2 => new Color(1,.43f,.015f), 3 => Storm, _ => Ice
                };
                if (t < .38f)
                {
                    for (int j = 0; j < 9; j++)
                    {
                        float u = Mathf.Clamp01(t / .38f - j * .045f);
                        var trail = Gold;
                        trail.a = fade * (9 - j) * .085f;
                        Star(center - Vector3.up * (4f * (1-u)), .15f - j * .014f, trail);
                    }
                    continue;
                }
                t -= .38f;
                int count = echo ? 56 : 112;
                for (int i = 0; i < count; i++)
                {
                    float a = i * 2.39996f + shell;
                    float depth = (i + .5f) * 2f / count - 1;
                    float reach = radius * Mathf.Sqrt(1 - depth*depth);
                    bool core = i % 4 == 0;
                    float u = t - (core ? .19f : 0);
                    if (u <= 0) continue;
                    Vector3 dir = new(Mathf.Cos(a)*reach, Mathf.Sin(a)*reach, depth*radius*.5f);
                    if (core) dir *= .59f;
                    Vector3 At(float v) => center + dir * (1 - Mathf.Exp(-3.05f*v)) - Vector3.up * (v*v*.81f);
                    Color spark = core ? Gold : hue;
                    spark.a = fade * Mathf.Clamp01(u*7) * Mathf.Clamp01((1.63f-u-.045f*(i%6))*1.28f) * .9f;
                    if (spark.a <= .001f) continue;
                    Vector3 tip = At(u);
                    Star(tip, (core ? .125f : .168f) * (1-.27f*u), spark);
                    Vector3 tail = At(Mathf.Max(0, u - .24f));
                    Vector3 edge = Vector3.Cross(tip-tail, Vector3.Cross(right, up)).normalized * .042f;
                    spark.a *= .74f;
                    Quad(tip-edge, tip+edge, tail+edge*.12f, tail-edge*.12f, spark);
                }
            }
        }

        public void Draw()
        {
            if (time - victoryStart < 3.87f) Fireworks(time - victoryStart);
            // Render dramatic Decree & Celestial Card 3D effects (zero extra draw calls / zero GC).
            for (int i = cardEffects.Count - 1; i >= 0; i--)
            {
                var e = cardEffects[i];
                e.at = Layout.Project(e.at);
                float dur = e.card == CardKind.Skyfire ? 1.55f : e.card == CardKind.Conscript ? 1.25f : 1.15f;
                float t = (time - e.start) / dur;
                if (t >= 1f) { cardEffects.RemoveAt(i); continue; }
                float ease = 1f - (1f - t) * (1f - t);

                if(e.card is CardKind.ScoutFlare or CardKind.CloudBridge or CardKind.Rally)
                    ChartCard(e.card,e.at,t);
                else if (e.card == CardKind.Skyfire)
                {
                    // Phase 1: Blazing meteor descends from the upper sky (0 .. 0.30).
                    if (t < 0.32f)
                    {
                        float mt = t / 0.32f;
                        Vector3 skyStart = e.at + new Vector3(2.2f, 5.6f, -1.1f);
                        Vector3 head = Vector3.Lerp(skyStart, e.at + Vector3.up * .35f, mt * mt);
                        Vector3 tail = Vector3.Lerp(skyStart, head, 0.55f);
                        Vector3 w = right * .26f;
                        Quad(tail - w * .35f, tail + w * .35f, head + w, head - w, new Color(1f, .45f, .10f, .92f));
                        Star(head, .55f, new Color(1f, .92f, .55f, 1f));
                    }
                    // Phase 2: Fiery shockwave crater + blazing ember pillars (0.18 .. 1.0).
                    if (t >= 0.16f)
                    {
                        float bt = (t - 0.16f) / 0.84f;
                        float be = 1f - (1f - bt) * (1f - bt);
                        var c1 = Ember; c1.a = (1f - bt) * .95f;
                        var c2 = Gold; c2.a = (1f - bt) * .90f;
                        Ripple(e.at + Vector3.up * .18f, .45f + be * 2.55f, .24f * (1f - bt), c1);
                        Ripple(e.at + Vector3.up * .30f, .25f + be * 1.90f, .18f * (1f - bt), c2);
                        for (int j = 0; j < 34; j++)
                        {
                            var dir = Radial(j * 2.399f);
                            var sp = e.at + dir * (.35f + be * (1.25f + (j % 5) * .36f));
                            sp.y += .22f + (2.4f + (j % 4) * .65f) * bt * (1f - bt * .65f);
                            var col = j % 3 == 0 ? Color.white : j % 3 == 1 ? Gold : Ember;
                            col.a = (1f - bt) * .95f;
                            Star(sp, (.16f + .05f * (j % 3)) * (1f - bt * .6f), col);
                        }
                    }
                }
                else if (e.card == CardKind.Conscript)
                {
                    var beamCol = new Color(1f, .86f, .38f, (1f - t) * .78f);
                    for (int k = 0; k < 4; k++)
                    {
                        float a = time * 1.8f + k * (Mathf.PI * .5f);
                        Vector3 offset = Radial(a) * (.48f * (1f - t * .35f));
                        Vector3 w = right * (.18f * (1f - t * .4f));
                        Quad(e.at + offset - w, e.at + offset + Vector3.up * (3.6f * ease) - w,
                             e.at + offset + Vector3.up * (3.6f * ease) + w, e.at + offset + w, beamCol);
                    }
                    Ripple(e.at + Vector3.up * .20f, .35f + ease * 1.75f, .16f * (1f - t), beamCol);
                    for (int j = 0; j < 18; j++)
                    {
                        float a = j * 1.7f + time * 2.2f;
                        var sp = e.at + Radial(a) * (.45f + (j % 4) * .24f) + Vector3.up * (.25f + ease * (2.6f + (j % 3) * .6f));
                        var c = j % 2 == 0 ? Gold : Color.white; c.a = 1f - t;
                        Star(sp, .13f * (1f - t * .5f), c);
                    }
                }
                else if (e.card == CardKind.FrostSeal)
                {
                    var col = Frost; col.a = (1f - t) * .95f;
                    Ripple(e.at + Vector3.up * .20f, .30f + ease * 1.95f, .18f * (1f - t), col);
                    for (int j = 0; j < 20; j++)
                    {
                        var sp = e.at + Radial(j * 1.9f) * (.55f + ease * 1.35f) + Vector3.up * (.3f + (j % 4) * .35f);
                        var c = j % 2 == 0 ? Frost : Color.white; c.a = 1f - t;
                        Star(sp, .16f * (1f - t * .45f), c);
                    }
                }
                else if (e.card == CardKind.IronWall)
                {
                    var col = Gold; col.a = (1f - t) * .92f;
                    Ripple(e.at + Vector3.up * .26f, .40f + ease * 1.85f, .20f * (1f - t), col);
                    Ripple(e.at + Vector3.up * .95f, .30f + ease * 1.45f, .14f * (1f - t), new Color(1f, .95f, .62f, (1f - t) * .85f));
                }
                else if (e.card == CardKind.ForcedMarch)
                {
                    var col = Ice; col.a = (1f - t) * .85f;
                    Ripple(e.at + Vector3.up * .35f, .80f + ease * 5.2f, .24f * (1f - t), col);
                    var g = Gold; g.a = (1f - t) * .80f;
                    Ripple(e.at + Vector3.up * .55f, .40f + ease * 4.2f, .18f * (1f - t), g);
                }
                else if (e.card == CardKind.Thunderstorm)
                {
                    var col = Storm; col.a = (1f - t) * .85f;
                    Ripple(e.at + Vector3.up * .35f, .70f + ease * 5.4f, .24f * (1f - t), col);
                }
            }

            for (int i = bolts.Count - 1; i >= 0; i--)
            {
                var b = bolts[i];
                float t = (time - b.start) / 0.42f;
                if (t >= 1f) { bolts.RemoveAt(i); continue; }
                DrawBolt(Layout.Project(b.at), t);
            }

            for (int i = bursts.Count - 1; i >= 0; i--)
            {
                var b = bursts[i];
                b.at = Layout.Project(b.at);
                bool capture = b.kind == ImpactKind.Capture;
                bool aid = b.kind == ImpactKind.Aid;
                float t = (time-b.start) / (capture ? .93f : .60f);
                if (t >= 1) { bursts.RemoveAt(i); continue; }
                float ease = 1-(1-t)*(1-t);
                var color = aid ? Ice : Color.Lerp(Voyage.Factions[b.side].linear, Gold, .38f);
                color.a = 1-t;
                float size = capture ? 1.85f : aid ? 1.24f : .92f;
                if(aid || capture) Pennants(b.at,aid,t,color);
                if(!aid) Ripple(b.at + Vector3.up*.16f, size*(.35f+ease*.92f), (capture ? .16f : .12f)*(1-t), color);
                if (capture)
                {
                    var crest = Gold;
                    crest.a = (1f - t) * .92f;
                    Ripple(b.at + Vector3.up * .24f, size * (.18f + ease * 1.18f), .11f * (1f - t), crest);
                }
                for (int j = 0; j < (capture ? 14 : 8); j++)
                {
                    var direction = Radial(j*2.4f);
                    var p = b.at + direction*size*(.45f+ease*(.24f+j%5*.094f));
                    p.y += .22f + size*(aid ? ease : (capture ? 1.85f : 1.5f + j%4*.5f)*t*(1-t));
                    var spark = j%3 == 0 ? Color.white : j%3 == 1 ? Gold : color;
                    spark.a = 1-t;
                    if(!capture && !aid)
                    {
                        var trail=direction*(.27f*(1-t));
                        Quad(p-up*.032f,p+trail,p+up*.032f,p-trail*.26f,spark);
                    }
                    else Star(p, ((capture ? .11f : .09f) + .035f*(j%3))*(1-t), spark);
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
