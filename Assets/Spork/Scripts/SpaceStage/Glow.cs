using System.Collections.Generic;
using Spork.Cell;
using UnityEngine;

namespace Spork.SpaceStage
{
    /// Everything on a planet's ground that is made of light: beams, balls, bubbles, rings and tall lights. It is drawn anew each moment, in one mesh.
    public class Glow : MonoBehaviour
    {
        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<Color> colours = new List<Color>();
        readonly List<Vector4> cards = new List<Vector4>();
        readonly List<int> tris = new List<int>();
        Mesh mesh;
        MeshRenderer drawn;
        Camera cam;
        public int Corners => verts.Count;

        public static Glow Make(Camera c)
        {
            var g = new GameObject("Light").AddComponent<Glow>();
            g.cam = c;
            g.mesh = new Mesh { name = "light", hideFlags = HideFlags.DontSave };
            g.mesh.MarkDynamic();
            g.gameObject.AddComponent<MeshFilter>().sharedMesh = g.mesh;
            g.drawn = g.gameObject.AddComponent<MeshRenderer>();
            g.drawn.sharedMaterial = Sea.Look("SpaceGlow");
            g.drawn.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            g.drawn.receiveShadows = false;
            return g;
        }
        void OnDestroy() => CellAssets.Kill(mesh);

        public void Begin() { verts.Clear(); colours.Clear(); cards.Clear(); tris.Clear(); }
        public void Done()
        {
            mesh.Clear();
            drawn.enabled = verts.Count > 0;
            if (verts.Count == 0) return;
            mesh.SetVertices(verts);
            mesh.SetColors(colours);
            mesh.SetUVs(0, cards);
            mesh.SetTriangles(tris, 0);
        }

        void Four(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector4 ua, Vector4 ub, Vector4 uc, Vector4 ud, Color x, Color y)
        {
            int n = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
            cards.Add(ua); cards.Add(ub); cards.Add(uc); cards.Add(ud);
            colours.Add(x); colours.Add(x); colours.Add(y); colours.Add(y);
            tris.Add(n); tris.Add(n + 1); tris.Add(n + 2); tris.Add(n); tris.Add(n + 2); tris.Add(n + 3);
        }

        void Card(Vector3 at, float r, Color c, float kind, float own)
        {
            var t = cam.transform;
            Vector3 x = t.right * r, y = t.up * r;
            Four(at - x - y, at + x - y, at + x + y, at - x + y, new Vector4(-1f, -1f, kind, own), new Vector4(1f, -1f, kind, own), new Vector4(1f, 1f, kind, own), new Vector4(-1f, 1f, kind, own), c, c);
        }
        public void Orb(Vector3 at, float r, Color c, float own = 0f) => Card(at, r, c, 1f, own);
        /// Only soft light, with nothing bright in its middle.
        public void Haze(Vector3 at, float r, Color c) => Card(at, r, c, 6f, 0f);
        public void Bubble(Vector3 at, float r, Color c, float own = 0f) => Card(at, r, c, 2f, own);
        public void Star(Vector3 at, float r, Color c) => Card(at, r, c, 4f, 0f);

        public void Beam(Vector3 a, Vector3 b, float wide, Color c, Color? end = null, float own = 0f)
        {
            var way = b - a;
            float far = way.magnitude;
            if (far < 1e-4f) return;
            var side = Vector3.Cross(way, (a + b) * 0.5f - cam.transform.position).normalized * wide;
            Four(a - side, a + side, b + side, b - side, new Vector4(-1f, 0f, 0f, own), new Vector4(1f, 0f, 0f, own), new Vector4(1f, far, 0f, own), new Vector4(-1f, far, 0f, own), c, end ?? c);
        }

        /// A ring round that way.
        public void Ring(Vector3 at, Vector3 round, float r, float wide, Color c, int parts = 40)
        {
            var x = Vector3.Cross(round, Mathf.Abs(round.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            var y = Vector3.Cross(round, x).normalized;
            var eye = cam.transform.position;
            int first = verts.Count;
            for (int i = 0; i <= parts; i++)
            {
                float a = i * 2f * Mathf.PI / parts;
                var o = x * Mathf.Cos(a) + y * Mathf.Sin(a);
                var p = at + o * r;
                // (Each corner turns to the eye by itself, so that the pieces meet.)
                var side = Vector3.Cross(y * Mathf.Cos(a) - x * Mathf.Sin(a), p - eye).normalized * wide;
                verts.Add(p - side); verts.Add(p + side);
                cards.Add(new Vector4(-1f, i * 0.35f, 0f, 0f)); cards.Add(new Vector4(1f, i * 0.35f, 0f, 0f));
                colours.Add(c); colours.Add(c);
                if (i == parts) break;
                int k = first + i * 2;
                tris.Add(k); tris.Add(k + 1); tris.Add(k + 3); tris.Add(k); tris.Add(k + 3); tris.Add(k + 2);
            }
        }

        /// A tall light over a spot.
        public void Pillar(Vector3 foot, float high, float r, Color c, float own = 0f)
        {
            var side = Vector3.Cross(Vector3.up, foot - cam.transform.position).normalized * r;
            Four(foot - side, foot + side, foot + side + Vector3.up * high, foot - side + Vector3.up * high, new Vector4(-1f, 0f, 3f, own), new Vector4(1f, 0f, 3f, own), new Vector4(1f, 1f, 3f, own), new Vector4(-1f, 1f, 3f, own), c, c);
        }

        /// A strip that lies on the ground, along a way (from 0 to 1): with bright edges, or, if it burns, like a beam. fades: how much sooner its beginning is dark.
        public void Lying(Site site, System.Func<float, Vector3> way, int parts, float half, Color c, bool burns = false, float fades = 0f)
        {
            int first = verts.Count;
            float far = 0f;
            var last = way(0f);
            for (int i = 0; i <= parts; i++)
            {
                float q = i / (float)parts;
                var p = way(q);
                var on = way(Mathf.Min(1f, q + 0.01f)) - way(Mathf.Min(1f, q + 0.01f) - 0.02f);
                var side = new Vector3(on.z, 0f, -on.x).normalized * half;
                far += new Vector2(p.x - last.x, p.z - last.z).magnitude;
                last = p;
                for (int j = -1; j <= 1; j++)
                {
                    var o = p + side * j;
                    o.y = site.land.Height(o.x, o.z);
                    if (site.land.water || site.land.clouds) o.y = Mathf.Max(o.y, 0f);
                    verts.Add(o + Vector3.up * 0.16f);
                    cards.Add(new Vector4(j, far, burns ? 0f : 7f, 0f));
                    colours.Add(c * (fades > 0f ? Mathf.Pow(q, fades) : 1f));
                }
                if (i == parts) break;
                for (int j = 0; j < 2; j++) { int k = first + i * 3 + j; tris.Add(k); tris.Add(k + 1); tris.Add(k + 4); tris.Add(k); tris.Add(k + 4); tris.Add(k + 3); }
            }
        }

        /// A soft round light on the ground, lying on it as it goes up and down.
        public void Patch(Site site, Vector3 at, float r, Color c)
        {
            const int n = 6;
            int first = verts.Count;
            for (int j = 0; j <= n; j++)
                for (int i = 0; i <= n; i++)
                {
                    float u = i * 2f / n - 1f, v = j * 2f / n - 1f;
                    var p = new Vector3(at.x + u * r, 0f, at.z + v * r);
                    p.y = site.land.Height(p.x, p.z);
                    if (site.land.water || site.land.clouds) p.y = Mathf.Max(p.y, 0f);
                    verts.Add(p + Vector3.up * 0.14f);
                    cards.Add(new Vector4(u, v, 5f, 0f));
                    colours.Add(c);
                    if (i == n || j == n) continue;
                    int k = first + j * (n + 1) + i;
                    tris.Add(k); tris.Add(k + n + 1); tris.Add(k + 1); tris.Add(k + 1); tris.Add(k + n + 1); tris.Add(k + n + 2);
                }
        }
    }
}
