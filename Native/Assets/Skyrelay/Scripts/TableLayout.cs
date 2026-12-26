using UnityEngine;

namespace Skyrelay
{
    // Fixed board-local projection. Model distances, fog queries and clocks always
    // use chart coordinates. No ownership, visibility, head pose or zoom inputs.
    internal readonly struct TableLayout
    {
        readonly int mission;
        readonly float spread;
        public TableLayout(MatchModel match)
        {
            mission = match.Mission;
            spread = match.Towers.Count < 9 ? 0 : match.Towers.Count == 9 ? .45f : 1;
        }
        public bool Dense => spread > 0;

        public Vector3 Project(Vector3 p)
        {
            if (!Dense) return p;
            // Widen the far ranks against perspective. Slide the second row of
            // keeps out from behind the first row's pins on asymmetric charts.
            float back = Mathf.SmoothStep(0, 1, (p.z - 1.35f) / 1.55f);
            float stagger = mission switch
            {
                23 => -1.55f * Mathf.SmoothStep(0,1,p.x/3),
                25 => Mathf.Clamp(1.03f-.12f*p.x,0,1.25f),
                26 => -1.52f,
                28 => 1.17f + .85f * Mathf.SmoothStep(0,1,p.x/3) - 1.24f * Mathf.SmoothStep(0,1,(p.x-3)/2.8f),
                _ => 0
            };
            float x = p.x * (1.19f + .019f * p.z) + .12f * p.z + stagger * back;
            // Keep the near lip clear of the order strip and limit diagonal reach.
            float front = Mathf.SmoothStep(0,1,(-p.z-1.75f)/1.75f);
            if (mission == 28) x += .91f * front;
            if (mission == 26) x += .7f * Mathf.Clamp01(1-Mathf.Abs(p.x)/2.8f) * Mathf.Clamp01(1-Mathf.Abs(p.z)/2);
            float z = 1.12f * p.z - .46f + .4f * front;
            // In the last two maps the middle belt has a second, near-side rank.
            if (mission >= 27) z += .20f * Mathf.Clamp01(1-Mathf.Abs(p.z+1.5f)*.67f);
            if (mission == 25) x += .54f * Mathf.Clamp01(1-Mathf.Abs(p.z-1.5f)*.65f) * Mathf.Clamp01(p.x/3);
            z -= .22f * Mathf.Max(0,Mathf.Abs(x)-6.25f) * back;
            return Vector3.Lerp(p,new Vector3(x,p.y,z),spread);
        }

        public float Lift(float z) => spread * Mathf.Lerp(-.16f,(mission == 28 ? .64f : .48f),Mathf.SmoothStep(0,1,(z-.8f)/1.8f));
    }
}
