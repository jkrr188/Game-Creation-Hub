using System.Collections.Generic;
using UnityEngine;

namespace Mx
{
    /// Startgatter: ein Bügel je Startplatz quer vor den Motorrädern. Beim Start klappen alle zu den Fahrern hin flach auf den Boden.
    /// Netz entsteht beim Start aus Code, der Stoff kommt vom Motorrad in der Szene
    public class Startgatter
    {
        const float VOR = 1.75f, HOCH = .52f, BREIT = 1.15f, ROHR = .035f, FALL = .22f;
        readonly GameObject wurzel;
        readonly Mesh netz;
        readonly List<(Transform t, Quaternion steht)> buegel = new();
        float offen;
        bool auf;

        public Startgatter(Strecke T, Material stoff, Transform eltern)
        {
            wurzel = new GameObject("Startgatter");
            wurzel.transform.SetParent(eltern, false);
            netz = Buegel();
            int n = Mathf.FloorToInt((T.Halb(T.Start) * 2 - .6f) / BREIT);
            for (int i = 0; i < n; i++)
            {
                float quer = (i - (n - 1) / 2f) * BREIT;
                var p = T.Ort(T.Start + VOR, quer, out float yaw);
                p.y = T.Sicht(p.x, p.z) + .03f;
                var o = new GameObject("Bügel " + (i + 1));
                o.transform.SetParent(wurzel.transform, false);
                o.transform.SetPositionAndRotation(p, Quaternion.Euler(0, yaw * Mathf.Rad2Deg, 0));
                o.AddComponent<MeshFilter>().sharedMesh = netz;
                o.AddComponent<MeshRenderer>().sharedMaterial = Stil.Schalter.Stoff(stoff);
                buegel.Add((o.transform, o.transform.localRotation));
            }
        }
        public void Weg()
        {
            Object.Destroy(wurzel);
            Object.Destroy(netz);
        }
        public void Zu() { auf = false; offen = 0; Stelle(); }
        public void Auf() => auf = true;
        public void Zeige(float dt)
        {
            if (!auf || offen >= 1) return;
            offen = Mathf.Min(1, offen + dt / FALL);
            Stelle();
        }
        void Stelle()
        {
            float grad = -88 * offen * offen;
            foreach (var (t, steht) in buegel) t.localRotation = steht * Quaternion.Euler(grad, 0, 0);
        }

        /// Rahmen aus zwei Pfosten, zwei Querrohren und drei Streben, Drehpunkt unten
        static Mesh Buegel()
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var u = new List<Vector2>();
            var d = new List<int>();
            void Kasten(Vector3 m, Vector3 halb)
            {
                foreach (var achse in new[] { Vector3.right, Vector3.up, Vector3.forward }) foreach (int s in new[] { -1, 1 })
                {
                    var a = new Vector3(achse.y, achse.z, achse.x);
                    var b = Vector3.Cross(achse * s, a);
                    int e = v.Count;
                    foreach (var (i, j) in new[] { (-1, -1), (-1, 1), (1, 1), (1, -1) })
                    {
                        v.Add(m + Vector3.Scale(achse * s + a * i + b * j, halb));
                        n.Add(achse * s);
                        u.Add(new Vector2(i, j) * .1f);
                    }
                    d.AddRange(new[] { e, e + 2, e + 1, e, e + 3, e + 2 });
                }
            }
            const float X = BREIT / 2 - .04f, R = ROHR / 2;
            foreach (int s in new[] { -1, 1 }) Kasten(new Vector3(X * s, HOCH / 2, 0), new Vector3(R, HOCH / 2, R));
            foreach (float y in new[] { .06f, HOCH }) Kasten(new Vector3(0, y, 0), new Vector3(X, R, R));
            foreach (int s in new[] { -1, 0, 1 }) Kasten(new Vector3(s * .27f, HOCH / 2, 0), new Vector3(R * .7f, HOCH / 2, R * .7f));
            var m = new Mesh { name = "Gatterbügel" };
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetUVs(0, u);
            m.SetTriangles(d, 0);
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }
    }
}
