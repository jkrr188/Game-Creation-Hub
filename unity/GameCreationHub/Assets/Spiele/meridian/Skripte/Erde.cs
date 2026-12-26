using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Spiele.Meridian.Regeln;
using UnityEngine;
using UnityEngine.Rendering;

namespace Spiele.Meridian
{
    /// <summary>
    /// Der Globus: Meer, 51 Gebiete als dicke Platten, Nacht mit Stadtlichtern. Rollt sich zur flachen Karte aus.
    /// Daten: Resources/Meridian/erde.bytes, erzeugt von unity/werkzeuge/meridian/erde.py. Farben, Seewege, Pfeile und Wetter stehen in ErdeZeichen.cs.
    /// </summary>
    public sealed partial class Erde : MonoBehaviour
    {
        public static Erde Da { get; private set; }

        /// <summary>Land mit Rand und Schleier, dazu alles, was darauf steht.</summary>
        sealed class Stueck
        {
            public Transform halter;
            public Netzteil teil;
            public Vector2[] plaetze;
            public Vector2 mitte;
            public float abstand;
            public List<Vector2[]> umrisse = new List<Vector2[]>();
            public Material land, kante;
            public MeshRenderer bild;
            public float heb, hebZiel;
            // Farben
            public Color farbe, farbeZiel, glut;
            public float wechsel = 1f;
            public Transform vulkan;
        }

        /// <summary>Etwas, das am Globus klebt und beim Ausrollen mitgeht.</summary>
        public sealed class Haftend { public Transform t; public float laenge, breite, hoehe, drehung, neigung, groesse; }

        const int KarteB = 2048, KarteH = 1024;
        const float Fuss = -0.03f;

        Stueck[] stuecke;
        Netzteil meer;
        MeshRenderer meerBild;
        readonly List<Netzteil> teile = new List<Netzteil>();
        readonly List<Haftend> haftend = new List<Haftend>();
        readonly byte[] wo = new byte[KarteB * KarteH]; // Gebiet + 1 je Bildpunkt der Weltkarte
        readonly float[] hoch = new float[KarteB * KarteH];
        readonly List<Vector2[]> wege = new List<Vector2[]>();
        float gebautBei = -1f;
        bool fertig;

        /// <summary>0 = Globus, 1 = Karte.</summary>
        public float Flach { get; private set; }
        public Transform Wurzel { get; private set; }
        /// <summary>Größe der Figuren.</summary>
        public float Massstab => Mathf.Lerp(1f, 0.86f, Flach);

        void Awake() { Da = this; }
        void OnDestroy() { if (Da == this) Da = null; }
        void Start() { Bereit(); }

        // ---------- Fragen ----------

        public void Lage(float laenge, float breite, float hoehe, out Vector3 ort, out Quaternion dreh)
        {
            Bereit();
            Gestalt.Ort(laenge, breite, hoehe, Flach, out Vector3 p, out _, out Vector3 nord, out Vector3 oben);
            ort = Wurzel.TransformPoint(p);
            dreh = Wurzel.rotation * Quaternion.LookRotation(nord, oben);
        }

        /// <summary>Hauptplatz des Gebiets auf der Landoberfläche, plus hoehe.</summary>
        public Vector3 Ort(int gebiet, float hoehe = 0f)
        {
            Vector2 p = Platz(gebiet, 0);
            Lage(p.x, p.y, Boden(p) + hoehe + stuecke[gebiet].heb, out Vector3 ort, out _);
            return ort;
        }

        public Vector3 Oben(int gebiet)
        {
            Bereit();
            Vector2 p = Platz(gebiet, 0);
            Gestalt.Ort(p.x, p.y, 0f, Flach, out _, out _, out _, out Vector3 oben);
            return Wurzel.rotation * oben;
        }

        /// <summary>Zeigt es zur Kamera?</summary>
        public bool Sichtbar(int gebiet) => Zugewandt(gebiet) > 0.10f;

        /// <summary>1 = genau zur Kamera, 0 = am Rand, negativ = dahinter.</summary>
        public float Zugewandt(int gebiet)
        {
            Bereit();
            if (Flach > 0.6f) return 1f;
            Camera k = Auge;
            if (k == null) return 1f;
            Vector3 o = Ort(gebiet);
            return Vector3.Dot(Oben(gebiet), (k.transform.position - o).normalized);
        }

        Camera auge;
        Camera Auge { get { if (auge == null) auge = Camera.main; return auge; } }

        /// <summary>Stellplätze eines Gebiets in Grad, der erste ist der Hauptplatz.</summary>
        public Vector2 Platz(int gebiet, int nr) { Bereit(); Vector2[] p = stuecke[gebiet].plaetze; return p[Mathf.Clamp(nr, 0, p.Length - 1)]; }
        public int Plaetze(int gebiet) { Bereit(); return stuecke[gebiet].plaetze.Length; }
        /// <summary>Größe der Figuren hier: In engen Gebieten sind sie kleiner. Ohne <see cref="Massstab"/>.</summary>
        public float Enge(int gebiet) { Bereit(); return Mathf.Clamp(stuecke[gebiet].abstand * Mathf.Deg2Rad * Mass.Radius / 0.30f, 0.72f, 1.05f); }
        /// <summary>Halter des Gebiets: Was daran hängt, hebt sich mit.</summary>
        public Transform Halter(int gebiet) { Bereit(); return stuecke[gebiet].halter; }

        /// <summary>Höhe der Landoberfläche an diesem Punkt, 0 = Meer.</summary>
        public float Boden(Vector2 ort) { int i = Bildpunkt(ort.x, ort.y); return wo[i] == 0 ? 0f : Mass.Land + hoch[i]; }

        static int Bildpunkt(float laenge, float breite)
        {
            int x = Mathf.Clamp((int)((Gestalt.Norm(laenge) - Gestalt.Schnitt) / 360f * KarteB), 0, KarteB - 1), y = Mathf.Clamp((int)((breite + 90f) / 180f * KarteH), 0, KarteH - 1);
            return y * KarteB + x;
        }

        /// <summary>Gebiet unter dem Mauszeiger, -1 = keins. Knapp daneben zählt noch, damit kleine Inseln leicht zu treffen sind.</summary>
        public int GebietUnter(Ray strahl)
        {
            Bereit();
            Vector3 von = Wurzel.InverseTransformPoint(strahl.origin), ri = Wurzel.InverseTransformDirection(strahl.direction);
            if (!Gestalt.Treffer(von, ri, Mass.Land, Flach, out float laenge, out float breite)) return -1;
            int g = wo[Bildpunkt(laenge, breite)] - 1;
            if (g >= 0) return g;
            var hier = new Vector2(laenge, breite);
            float nah = 3.2f;
            for (int i = 0; i < stuecke.Length; i++)
            {
                float w = Gestalt.Winkel(hier, stuecke[i].plaetze[0]) - (stuecke[i].plaetze.Length < 9 ? 1.5f : 0f);
                if (w < nah) { nah = w; g = i; }
            }
            return g;
        }

        // ---------- Aufbau ----------

        public bool Bereit()
        {
            if (fertig) return true;
            fertig = true;
            Wurzel = new GameObject("Erde").transform;
            Katalog k = Katalog.Da;
            if (k.nacht != null) { nachtStoff = new Material(k.nacht); nachtVoll = new Material(k.nacht); nachtVoll.SetFloat("_Finster", 1f); }
            Lies();
            BaueMeer();
            BaueZeichen();
            Forme(0f);
            return true;
        }

        void Lies()
        {
            var datei = Resources.Load<TextAsset>("Meridian/erde");
            if (datei == null) { Debug.LogError("Meridian: Resources/Meridian/erde.bytes fehlt"); stuecke = new Stueck[0]; return; }
            Katalog k = Katalog.Da;
            using (var r = new BinaryReader(new MemoryStream(datei.bytes)))
            {
                r.ReadBytes(4);
                int n = r.ReadInt32();
                stuecke = new Stueck[n];
                var punkte = new List<float[]>(); var ecken = new List<int[]>();
                for (int g = 0; g < n; g++)
                {
                    var s = stuecke[g] = new Stueck { mitte = new Vector2(r.ReadSingle(), r.ReadSingle()) };
                    s.abstand = r.ReadSingle();
                    s.plaetze = Orte(r);
                    for (int u = r.ReadInt32(); u > 0; u--) s.umrisse.Add(Orte(r));
                    int zahl = r.ReadInt32();
                    var p = new float[zahl * 5];
                    for (int i = 0; i < p.Length; i++) p[i] = r.ReadSingle();
                    var e = new int[r.ReadInt32()];
                    for (int i = 0; i < e.Length; i++) e[i] = r.ReadUInt16();
                    punkte.Add(p); ecken.Add(e);
                    Male(g, p, e);
                }
                for (int w = r.ReadInt32(); w > 0; w--) { r.ReadInt32(); r.ReadInt32(); wege.Add(Orte(r)); }
                // Erst jetzt steht die ganze Karte, die Ränder fragen dort nach, welche Seite außen ist
                for (int g = 0; g < n; g++) BaueLand(g, punkte[g], ecken[g], k);
            }
        }

        static Vector2[] Orte(BinaryReader r) { var o = new Vector2[r.ReadInt32()]; for (int i = 0; i < o.Length; i++) o[i] = new Vector2(r.ReadSingle(), r.ReadSingle()); return o; }

        /// <summary>Zeichnet die Dreiecke in die Suchkarte: welches Gebiet, wie hoch.</summary>
        void Male(int g, float[] p, int[] e)
        {
            for (int i = 0; i < e.Length; i += 3)
            {
                int a = e[i] * 5, b = e[i + 1] * 5, c = e[i + 2] * 5;
                float ax = (p[a] - Gestalt.Schnitt) / 360f * KarteB, ay = (p[a + 1] + 90f) / 180f * KarteH, bx = (p[b] - Gestalt.Schnitt) / 360f * KarteB, by = (p[b + 1] + 90f) / 180f * KarteH, cx = (p[c] - Gestalt.Schnitt) / 360f * KarteB, cy = (p[c + 1] + 90f) / 180f * KarteH;
                float d = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy);
                if (Mathf.Abs(d) < 1e-9f) continue;
                int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(ax, Mathf.Min(bx, cx)))), x1 = Mathf.Min(KarteB - 1, Mathf.CeilToInt(Mathf.Max(ax, Mathf.Max(bx, cx))));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(ay, Mathf.Min(by, cy)))), y1 = Mathf.Min(KarteH - 1, Mathf.CeilToInt(Mathf.Max(ay, Mathf.Max(by, cy))));
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float u = ((by - cy) * (x + 0.5f - cx) + (cx - bx) * (y + 0.5f - cy)) / d, v = ((cy - ay) * (x + 0.5f - cx) + (ax - cx) * (y + 0.5f - cy)) / d, w = 1f - u - v;
                        if (u < -0.02f || v < -0.02f || w < -0.02f) continue;
                        wo[y * KarteB + x] = (byte)(g + 1);
                        hoch[y * KarteB + x] = u * p[a + 2] + v * p[b + 2] + w * p[c + 2];
                    }
            }
        }

        void BaueLand(int g, float[] p, int[] land, Katalog k)
        {
            Stueck s = stuecke[g];
            int n = p.Length / 5;
            var punkt = new List<float>(n * 3); var uv = new List<Vector4>(n); var norm = new List<float>(n * 3);
            for (int i = 0; i < n; i++) { punkt.Add(p[i * 5]); punkt.Add(p[i * 5 + 1]); punkt.Add(Mass.Land + p[i * 5 + 2]); uv.Add(new Vector4(p[i * 5 + 3], p[i * 5 + 4], 0f, 0f)); }

            // Normalen aus den Dreiecken auf der Kugel, gespeichert in Osten, Norden, Oben
            var orte = new Vector3[n]; var summe = new Vector3[n];
            for (int i = 0; i < n; i++) orte[i] = Gestalt.Ort(punkt[i * 3], punkt[i * 3 + 1], punkt[i * 3 + 2], 0f);
            for (int i = 0; i < land.Length; i += 3)
            {
                int a = land[i], b = land[i + 1], c = land[i + 2];
                Vector3 f = Vector3.Cross(orte[b] - orte[a], orte[c] - orte[a]);
                if (Vector3.Dot(f, orte[a]) < 0f) { land[i + 1] = c; land[i + 2] = b; f = -f; }
                summe[a] += f; summe[b] += f; summe[c] += f;
            }
            for (int i = 0; i < n; i++)
            {
                Gestalt.Ort(punkt[i * 3], punkt[i * 3 + 1], 0f, 0f, out _, out Vector3 ost, out Vector3 nord, out Vector3 oben);
                Vector3 v = summe[i].normalized;
                if (v == Vector3.zero) v = oben;
                norm.Add(Vector3.Dot(v, ost)); norm.Add(Vector3.Dot(v, nord)); norm.Add(Vector3.Dot(v, oben));
            }

            var rand = new List<int>();
            foreach (Vector2[] u in s.umrisse) BaueRand(g, u, punkt, norm, uv, rand);
            int[] kante = rand.ToArray(), alles = new int[land.Length + kante.Length];
            land.CopyTo(alles, 0); kante.CopyTo(alles, land.Length);

            s.halter = new GameObject("Gebiet " + Welt.Name(g)).transform;
            s.halter.SetParent(Wurzel, false);
            s.teil = new Netzteil("Gebiet " + g, punkt, norm, uv, true, land, kante, alles);
            teile.Add(s.teil);
            s.land = new Material(k.land); s.kante = new Material(k.kante);
            s.bild = s.halter.gameObject.AddComponent<MeshRenderer>();
            s.halter.gameObject.AddComponent<MeshFilter>().sharedMesh = s.teil.netz;
            s.bild.sharedMaterials = nachtStoff == null ? new[] { s.land, s.kante } : new[] { s.land, s.kante, nachtStoff };
            s.farbe = s.farbeZiel = Mass.Frei;
            s.land.SetColor("_BaseColor", s.farbe);
        }

        /// <summary>Seitenwand der Platte entlang eines Umrisses.</summary>
        void BaueRand(int g, Vector2[] u, List<float> punkt, List<float> norm, List<Vector4> uv, List<int> rand)
        {
            int m = u.Length, erster = punkt.Count / 3, rechtsInnen = 0;
            if (m < 3) return;
            for (int i = 0; i < m; i++)
            {
                Vector2 a = u[i], b = u[(i + 1) % m], d = b - a;
                if (d.sqrMagnitude < 1e-8f) continue;
                Vector2 r = new Vector2(d.y, -d.x).normalized * 0.35f, h = (a + b) * 0.5f;
                rechtsInnen += (wo[Bildpunkt(h.x + r.x, h.y + r.y)] == g + 1 ? 1 : 0) - (wo[Bildpunkt(h.x - r.x, h.y - r.y)] == g + 1 ? 1 : 0);
            }
            float seite = rechtsInnen > 0 ? -1f : 1f;
            for (int i = 0; i < m; i++)
            {
                Vector2 d = u[(i + 1) % m] - u[(i + m - 1) % m];
                d.x *= Mathf.Max(0.05f, Mathf.Cos(u[i].y * Mathf.Deg2Rad));
                Vector2 aussen = new Vector2(d.y, -d.x).normalized * seite;
                for (int o = 0; o < 2; o++)
                {
                    punkt.Add(u[i].x); punkt.Add(u[i].y); punkt.Add(o == 0 ? Mass.Land : Fuss);
                    norm.Add(aussen.x); norm.Add(aussen.y); norm.Add(0.15f);
                    uv.Add(new Vector4((u[i].x - Gestalt.Schnitt) / 360f, (u[i].y + 90f) / 180f, 0f, 0f));
                }
            }
            for (int i = 0; i < m; i++)
            {
                int a = erster + i * 2, b = erster + (i + 1) % m * 2;
                Vector3 pa = Gestalt.Ort(punkt[a * 3], punkt[a * 3 + 1], Mass.Land, 0f), pb = Gestalt.Ort(punkt[b * 3], punkt[b * 3 + 1], Mass.Land, 0f), pu = Gestalt.Ort(punkt[a * 3], punkt[a * 3 + 1], Fuss, 0f);
                Gestalt.Ort(punkt[a * 3], punkt[a * 3 + 1], 0f, 0f, out _, out Vector3 ost, out Vector3 nord, out _);
                Vector3 n = ost * norm[a * 3] + nord * norm[a * 3 + 1];
                // Unity zeigt Dreiecke, deren Ecken im Uhrzeigersinn laufen
                if (Vector3.Dot(Vector3.Cross(pb - pa, pu - pa), n) > 0f) { rand.Add(a); rand.Add(b); rand.Add(a + 1); rand.Add(b); rand.Add(b + 1); rand.Add(a + 1); }
                else { rand.Add(a); rand.Add(a + 1); rand.Add(b); rand.Add(b); rand.Add(a + 1); rand.Add(b + 1); }
            }
        }

        void BaueMeer()
        {
            const int nx = 288, ny = 144;
            var punkt = new List<float>(); var norm = new List<float>(); var uv = new List<Vector4>(); var ecken = new List<int>();
            for (int y = 0; y <= ny; y++)
                for (int x = 0; x <= nx; x++)
                {
                    float u = x / (float)nx, v = y / (float)ny;
                    punkt.Add(Gestalt.Schnitt + u * 360f); punkt.Add(v * 180f - 90f); punkt.Add(0f);
                    norm.Add(0f); norm.Add(0f); norm.Add(1f);
                    uv.Add(new Vector4(u, v, 0f, 0f));
                    if (x == nx || y == ny) continue;
                    int a = y * (nx + 1) + x, b = a + nx + 1;
                    ecken.Add(a); ecken.Add(b); ecken.Add(b + 1); ecken.Add(a); ecken.Add(b + 1); ecken.Add(a + 1);
                }
            int[] e = ecken.ToArray();
            meer = new Netzteil("Meer", punkt, norm, uv, true, e, e);
            teile.Add(meer);
            var go = new GameObject("Meer");
            go.transform.SetParent(Wurzel, false);
            go.AddComponent<MeshFilter>().sharedMesh = meer.netz;
            meerBild = go.AddComponent<MeshRenderer>();
            meerBild.sharedMaterials = nachtStoff == null ? new[] { Katalog.Da.meer } : new[] { Katalog.Da.meer, nachtStoff };
        }

        // ---------- Ausrollen ----------

        /// <summary>Stellt die Erde zwischen Globus (0) und Karte (1) ein.</summary>
        public void Forme(float t)
        {
            Bereit();
            t = Mathf.Clamp01(t);
            Flach = t;
            if (Mathf.Abs(t - gebautBei) < 1e-5f) return;
            gebautBei = t;
            Parallel.For(0, teile.Count, i => teile[i].Rechne(t));
            foreach (Netzteil n in teile) n.Lade();
            foreach (Haftend h in haftend) Hefte(h);
            if (Armeen.Da != null) Armeen.Da.NeuStellen();
        }

        /// <summary>Hängt etwas an die Erde. drehung = Grad um die Hochachse (0 = Norden), neigung = Grad nach Norden gekippt.</summary>
        public Haftend Klebe(Transform t, float laenge, float breite, float hoehe, float drehung = 0f, float neigung = 0f, float groesse = 1f)
        {
            var h = new Haftend { t = t, laenge = laenge, breite = breite, hoehe = hoehe, drehung = drehung, neigung = neigung, groesse = groesse };
            haftend.Add(h);
            Hefte(h);
            return h;
        }

        void Hefte(Haftend h)
        {
            if (h.t == null) return;
            Stelle(h.laenge, h.breite, h.hoehe, h.drehung, h.neigung, out Vector3 p, out Quaternion q);
            h.t.localPosition = p; h.t.localRotation = q; h.t.localScale = Vector3.one * (h.groesse * Massstab);
        }

        /// <summary>Lage im Raum der Erde für etwas, das auf dem Boden steht.</summary>
        public void Stelle(float laenge, float breite, float hoehe, float drehung, float neigung, out Vector3 ort, out Quaternion dreh)
        {
            Gestalt.Ort(laenge, breite, hoehe, Flach, out ort, out Vector3 ost, out Vector3 nord, out Vector3 oben);
            float w = neigung * Mathf.Deg2Rad;
            Vector3 hoch2 = oben * Mathf.Cos(w) + nord * Mathf.Sin(w), vor = nord * Mathf.Cos(w) - oben * Mathf.Sin(w);
            dreh = Quaternion.LookRotation(vor, hoch2) * Quaternion.Euler(0f, drehung, 0f);
        }
    }
}
