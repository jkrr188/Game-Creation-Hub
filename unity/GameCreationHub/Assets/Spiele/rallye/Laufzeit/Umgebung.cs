using System;
using UnityEngine;
using R = UnityEngine.Random;

namespace Rallye
{
    /// Alles, was sich um den Wagen herum tut: Beim Start wird der Wald aufgestellt (Plan: Landschaft.cs), beim Fahren kommen
    /// Staub oder Schneefahne, Steine, Reifenspuren und Schneeflocken dazu. Gebaut von Editor/RallyeBild.cs, läuft ohne weiteren Aufruf.
    public class Umgebung : MonoBehaviour
    {
        [Serializable]
        public struct Vorlagen { public Gewaechs art; public GameObject[] formen, weit; }

        public const int STAUB = 420, STEINE = 260, FLOCKEN = 260, SPUR = 640;
        const float KASTEN = 14, HOCH = 6, SCHRITT = .32f, SPURBREIT = .105f;

        public int variante;
        public Vorlagen[] vorlagen = new Vorlagen[0];
        public ParticleSystem staub, steine, flocken;
        public Material spurStoff;
        public Wagen wagen;
        /// 1 = normal, 0 = keine Teilchen
        public float menge = 1;

        Strecke T;
        readonly Vector3[] letzter = new Vector3[4], spurLetzter = new Vector3[4];
        readonly float[] rest = new float[4], restStein = new float[4];
        bool da;

        void Start()
        {
            T = new Strecke(variante);
            Pflanze(new Landschaft(T));
            SpurAnlegen();
        }

        // ---------- Wald und Felsen ----------
        void Pflanze(Landschaft L)
        {
            foreach (var d in L.Bepflanzen())
            {
                var v = Array.Find(vorlagen, x => x.art == d.art);
                var formen = d.weit && v.weit is { Length: > 0 } ? v.weit : v.formen;
                if (formen == null || formen.Length == 0) continue;
                var t = Instantiate(formen[d.form % formen.Length], transform).transform;
                // Bäume und Wände stehen gerade, Brocken liegen im Hang
                var hoch = d.art == Gewaechs.Fels ? Vector3.Slerp(Vector3.up, L.Normale(d.ort.x, d.ort.z), .8f) : Vector3.up;
                float tief = d.art == Gewaechs.Fels ? .22f : d.art == Gewaechs.Baum ? .12f : 0;
                var dreh = Quaternion.FromToRotation(Vector3.up, hoch) * Quaternion.Euler(0, d.yaw, 0) * Quaternion.Euler(-d.lehnt, 0, 0);
                t.SetPositionAndRotation(d.ort + Vector3.down * tief * d.groesse, dreh);
                t.localScale = Vector3.one * d.groesse;
            }
        }

        // ---------- Jedes Bild ----------
        void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, .05f);
            if (dt <= 0 || T == null) return;
            Schneien(dt);
            if (!wagen || !wagen.gezeigt || !wagen.isActiveAndEnabled) return;

            // Nur wenn der Wagen in diesem Bild bewegt wurde: In der Pause staubt nichts weiter
            wagen.gezeigt = false;
            var s = wagen.stand;
            for (int i = 0; i < 4; i++)
            {
                if (!wagen.naben[i]) return;
                var p = wagen.naben[i].position - s.haltung * Vector3.up * Masse.RAD;
                // Nach dem Zurücksetzen keine Fahne quer über den Berg
                bool sprung = !da || (p - letzter[i]).sqrMagnitude > 36;
                if (sprung) { letzter[i] = spurLetzter[i] = p; spurDa[i] = false; }
                float rutscht = s.schlupf != null ? s.schlupf[i] : 0;
                bool boden = !s.luft && p.y < T.Hoch(p.x, p.z) + .16f;
                if (boden) Wirbeln(s, i, p, rutscht, dt);
                Spur(s, i, p, boden, rutscht);
                letzter[i] = p;
            }
            da = true;
            SpurZeigen();
        }

        // ---------- Staub, Schnee, Steine ----------
        void Wirbeln(in Stand s, int i, Vector3 p, float rutscht, float dt)
        {
            float v = Mathf.Abs(s.tempo), an = Mathf.Clamp01((v - 2) / 6), hinten = i > 1 ? 1 : .35f;
            // Auf Asphalt raucht nur ein rutschendes Rad, neben der Straße staubt es überall
            bool daneben = T.Abstand(p.x, p.z) > T.pts[0].breite / 2 + .3f;
            float grund = variante == 1 ? (daneben ? .7f : 0) : variante == 0 ? 1 : .85f;
            float rate = an * hinten * (Mathf.Min(v, 40) * .75f * grund + rutscht * (variante == 1 ? 26 : 34)) * menge;
            Vector3 vorn = s.haltung * Vector3.forward, rechts = s.haltung * Vector3.right, fahrt = vorn * s.tempo;

            for (rest[i] += rate * dt; rest[i] >= 1; rest[i]--)
            {
                var ort = Vector3.Lerp(letzter[i], p, R.value) + rechts * R.Range(-.16f, .16f) + Vector3.up * .12f;
                var weg = fahrt * R.Range(.22f, .5f) + rechts * R.Range(-1.1f, 1.1f) + Vector3.up * R.Range(.5f, variante == 2 ? 2.6f : 1.8f);
                float dichte = Mathf.Clamp01((variante == 1 && !daneben ? .25f : .45f) + v / 90 + rutscht * .3f);
                Teilchen(staub, ort, weg, R.Range(1.2f, 2.3f), variante == 2 ? R.Range(1.2f, 2.6f) : R.Range(2.2f, 4.4f), dichte * R.Range(.65f, 1));
            }

            if (variante == 1 && !daneben) return;
            float graben = an * hinten * (rutscht * 46 + s.gas * s.gas * 16) * menge;
            for (restStein[i] += graben * dt; restStein[i] >= 1; restStein[i]--)
            {
                float g = R.value;
                var weg = fahrt * .3f - vorn * R.Range(1f, 6f) * s.gas + rechts * R.Range(-1.6f, 1.6f) + Vector3.up * R.Range(1.2f, 4.6f);
                Teilchen(steine, Vector3.Lerp(letzter[i], p, R.value) + Vector3.up * .05f, weg, .012f + .05f * g * g * g, R.Range(.5f, .95f), 1);
            }
        }

        static void Teilchen(ParticleSystem p, Vector3 ort, Vector3 weg, float groesse, float dauer, float dichte)
        {
            if (!p) return;
            p.Emit(new ParticleSystem.EmitParams { position = ort, velocity = weg, startSize = groesse, startLifetime = dauer, startColor = new Color(1, 1, 1, dichte) }, 1);
        }

        // ---------- Schneeflocken ----------
        readonly ParticleSystem.Particle[] punkte = new ParticleSystem.Particle[FLOCKEN];
        bool flockenDa;

        /// Feste Zahl Flocken in einem Kasten um die Kamera: Wer herausfällt, kommt auf der anderen Seite wieder herein
        void Schneien(float dt)
        {
            var k = Camera.main;
            if (!flocken || !k) return;
            var m = k.transform.position + k.transform.forward * KASTEN * .6f;
            if (!flockenDa)
            {
                flockenDa = true;
                for (int i = 0; i < FLOCKEN; i++)
                {
                    var ort = m + new Vector3(R.Range(-KASTEN, KASTEN), R.Range(-HOCH, HOCH), R.Range(-KASTEN, KASTEN));
                    punkte[i] = new ParticleSystem.Particle { position = ort, startSize = R.Range(.012f, .034f), startLifetime = 1e4f, remainingLifetime = 1e4f,
                        randomSeed = (uint)i + 1 };
                }
            }
            float t = Time.time;
            for (int i = 0; i < FLOCKEN; i++)
            {
                var wind = new Vector3(.9f + Mathf.Sin(t * .9f + i) * .5f, -.75f - i % 7 * .06f, .5f + Mathf.Cos(t * .8f + i * 1.7f) * .5f);
                var d = punkte[i].position + wind * dt - m;
                d.x -= Mathf.Round(d.x / (2 * KASTEN)) * 2 * KASTEN;
                d.y -= Mathf.Round(d.y / (2 * HOCH)) * 2 * HOCH;
                d.z -= Mathf.Round(d.z / (2 * KASTEN)) * 2 * KASTEN;
                punkte[i].position = m + d;
                float rand = Mathf.Max(Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.z)) / KASTEN, Mathf.Abs(d.y) / HOCH);
                punkte[i].startColor = new Color(1, 1, 1, Mathf.Clamp01((1 - rand) * 3) * menge);
            }
            flocken.SetParticles(punkte, FLOCKEN);
        }

        // ---------- Reifenspuren ----------
        /// Ringspeicher aus Streifen: je Stück vier Ecken, die ältesten werden überschrieben. Deckung steckt in v des Bilds
        readonly Vector3[] ecken = new Vector3[SPUR * 4], normalen = new Vector3[SPUR * 4];
        readonly Vector2[] uv = new Vector2[SPUR * 4];
        readonly Vector3[] alteL = new Vector3[4], alteR = new Vector3[4];
        readonly float[] alteStaerke = new float[4];
        readonly bool[] spurDa = new bool[4];
        Mesh spurNetz;
        int naechstes;
        bool spurNeu;

        void SpurAnlegen()
        {
            if (!spurStoff) return;
            var o = new GameObject("Reifenspuren");
            o.transform.SetParent(transform, false);
            spurNetz = new Mesh { name = "Reifenspuren", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            spurNetz.MarkDynamic();
            var t = new int[SPUR * 6];
            for (int i = 0; i < SPUR; i++)
            {
                int a = i * 4, k = i * 6;
                t[k] = a; t[k + 1] = a + 2; t[k + 2] = a + 1;
                t[k + 3] = a + 1; t[k + 4] = a + 2; t[k + 5] = a + 3;
            }
            for (int i = 0; i < normalen.Length; i++) normalen[i] = Vector3.up;
            var tangenten = new Vector4[SPUR * 4];
            for (int i = 0; i < tangenten.Length; i++) tangenten[i] = new Vector4(1, 0, 0, -1);
            spurNetz.vertices = ecken; spurNetz.normals = normalen; spurNetz.tangents = tangenten; spurNetz.uv = uv; spurNetz.triangles = t;
            spurNetz.bounds = new Bounds(Vector3.zero, Vector3.one * 9000);
            o.AddComponent<MeshFilter>().sharedMesh = spurNetz;
            var r = o.AddComponent<MeshRenderer>();
            r.sharedMaterial = spurStoff;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void Spur(in Stand s, int i, Vector3 p, bool boden, float rutscht)
        {
            if (!spurNetz) return;
            // Auf Schotter und Schnee drückt sich jedes Rad ein, auf Asphalt nur ein blockiertes oder durchdrehendes
            float stark = variante == 1 ? Mathf.Clamp01((rutscht - .25f) * 1.8f) : Mathf.Clamp01(.38f + rutscht * .6f);
            if (!boden || stark < .03f) { spurDa[i] = false; return; }
            var weg = p - spurLetzter[i];
            weg.y = 0;
            if (spurDa[i] && weg.sqrMagnitude < SCHRITT * SCHRITT) return;
            var quer = weg.sqrMagnitude > .0001f ? Vector3.Cross(Vector3.up, weg.normalized) : s.haltung * Vector3.right;
            float breit = SPURBREIT * (1 + rutscht * .5f);
            Vector3 l = Auf(p - quer * breit), r = Auf(p + quer * breit);
            if (spurDa[i])
            {
                int a = naechstes * 4;
                ecken[a] = alteL[i]; ecken[a + 1] = alteR[i]; ecken[a + 2] = l; ecken[a + 3] = r;
                uv[a] = new Vector2(0, alteStaerke[i]); uv[a + 1] = new Vector2(1, alteStaerke[i]);
                uv[a + 2] = new Vector2(0, stark); uv[a + 3] = new Vector2(1, stark);
                naechstes = (naechstes + 1) % SPUR;
                spurNeu = true;
            }
            alteL[i] = l; alteR[i] = r; alteStaerke[i] = stark; spurLetzter[i] = p; spurDa[i] = true;
        }

        Vector3 Auf(Vector3 p) => new Vector3(p.x, T.Hoch(p.x, p.z) + Landschaft.HUB + (variante == 1 ? .012f : .022f), p.z);

        void SpurZeigen()
        {
            if (!spurNeu) return;
            spurNeu = false;
            spurNetz.SetVertices(ecken, 0, ecken.Length, UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds);
            spurNetz.SetUVs(0, uv, 0, uv.Length, UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds);
        }
    }
}
