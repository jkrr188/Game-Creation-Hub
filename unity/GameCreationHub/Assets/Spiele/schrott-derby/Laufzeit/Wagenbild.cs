using System;
using System.Collections.Generic;
using UnityEngine;

namespace Derby
{
    /// Aussehen eines Wagens zur Laufzeit: Räder, Lenkrad, Turm, Beulen im Blech, abfallende Teile, Rauch, Feuer, ausgebranntes Wrack.
    /// Gebaut von Editor/DerbyAutos.cs. Braucht keine Kollider: abgefallene Teile rechnet Abfallteil selbst
    public class Wagenbild : WagenbildVertrag
    {
        [Serializable] public class Teil
        {
            /// Karosserieteil, das abreißen kann; der Ursprung liegt am Scharnier
            public Transform ort;
            /// Mitte im Wagen (Meter) und wie viel es aushält (Summe der Beulen in der Nähe)
            public Vector3 mitte;
            public float haelt = 1, reicht = 1;
            /// Klappern ab halbem Schaden: Achse und Winkel in Grad (0 = sitzt fest)
            public Vector3 klappt;
            [NonSerialized] public float schaden;
            [NonSerialized] public Quaternion ruhe;
        }
        public string typ = "muscle";
        Mass mass;
        public Transform[] naben = new Transform[0], laeufer = new Transform[0];
        /// Welches Rad des Spiels (0 … 3) eine Nabe steuert: beim Bosstruck folgt die zweite Hinterachse der ersten
        public int[] radNr = new int[0];
        public Transform lenkrad, turm, rohr, tachoNadel, drehNadel;
        public float lenkradNeigung = 24;
        /// Nur in der Cockpit-Sicht: Handschuhe am Kranz, dahinter Ober- und Unterarm (links, rechts)
        public Transform haende;
        public Transform[] oberarme = new Transform[0], unterarme = new Transform[0];
        public Teil[] teile = new Teil[0];
        /// Netze, die sich verbeulen lassen (liegen alle am Ursprung des Wagens oder an einem Teil)
        public MeshFilter[] blech = new MeshFilter[0];
        public MeshRenderer[] bemalt = new MeshRenderer[0];
        /// Beim Lackieren wechseln nur diese Materialien den Ton
        public Color[] toene = new Color[0];
        /// Nur außen sichtbar (verdeckt in der Cockpit-Sicht) bzw. nur innen
        public GameObject[] nurAussen = new GameObject[0], nurInnen = new GameObject[0];
        public GameObject brand, schein;
        public ParticleSystem qualm;
        /// Materialtausch beim Ausbrennen: heil[i] → verbrannt[i]
        public Material[] heil = new Material[0], verbrannt = new Material[0];

        Vector3[] nabenRuhe;
        readonly Dictionary<MeshFilter, (Mesh netz, Vector3[] ruhe, Vector3[] v, Vector3[] n)> offen = new();
        bool wrack, innen, bereit;
        float rest, flackern, wrackZeit;
        Vector3 letzter, tempo;
        MaterialPropertyBlock block;

        void Bereit()
        {
            if (bereit) return;
            bereit = true;
            mass = Mass.Von(typ);
            nabenRuhe = new Vector3[naben.Length];
            for (int i = 0; i < naben.Length; i++) nabenRuhe[i] = naben[i].localPosition;
            foreach (var t in teile) if (t.ort) t.ruhe = t.ort.localRotation;
            letzter = transform.position;
            if (brand) brand.SetActive(false);
            Sicht(false);
        }

        public override void Lack(int saat)
        {
            Bereit();
            if (toene.Length == 0) return;
            block ??= new MaterialPropertyBlock();
            block.SetColor("_BaseColor", toene[(saat & 0x7fffffff) % toene.Length]);
            foreach (var r in bemalt) if (r) for (int i = 0; i < r.sharedMaterials.Length; i++) if (r.sharedMaterials[i] && r.sharedMaterials[i].name.Contains("lack")) r.SetPropertyBlock(block, i);
        }

        void Sicht(bool von)
        {
            innen = von;
            foreach (var o in nurAussen) if (o) o.SetActive(!von);
            foreach (var o in nurInnen) if (o) o.SetActive(von);
        }

        public override void Zeige(Stand s, float dt)
        {
            Bereit();
            transform.SetPositionAndRotation(s.ort, s.haltung);
            if (dt > 0) tempo = Vector3.Lerp(tempo, (s.ort - letzter) / dt, .4f);
            if (tempo.sqrMagnitude > 10000) tempo = default;
            letzter = s.ort;
            if (s.innen != innen) Sicht(s.innen);
            for (int i = 0; i < naben.Length; i++)
            {
                int k = radNr[i];
                float f = s.federweg != null && k < s.federweg.Length ? s.federweg[k] : 0, d = s.raddreh != null && k < s.raddreh.Length ? s.raddreh[k] : 0;
                naben[i].localPosition = nabenRuhe[i] + Vector3.up * f;
                naben[i].localRotation = Quaternion.Euler(0, k < 2 ? s.lenk : 0, 0);
                // linke Räder sind um 180 Grad gedreht: Felge außen
                if (laeufer[i]) laeufer[i].localRotation = Quaternion.Euler(d, 0, 0) * Quaternion.Euler(0, (k & 1) == 0 ? 180 : 0, 0);
            }
            if (lenkrad) lenkrad.localRotation = Quaternion.Euler(lenkradNeigung, 0, 0) * Quaternion.Euler(0, 0, -s.lenk * 5) * Quaternion.Euler(-lenkradNeigung, 0, 0);
            if (innen) Arme(s.lenk * 5);
            if (turm) turm.localRotation = Quaternion.Euler(0, s.turm, 0);
            if (rohr) rohr.localRotation = Quaternion.Euler(-s.turmHoch, 0, 0);
            if (tachoNadel) tachoNadel.localRotation = Quaternion.Euler(0, 0, 135 - 270 * Mathf.Clamp01(Mathf.Abs(s.tempo) * 3.6f / 240));
            if (drehNadel) drehNadel.localRotation = Quaternion.Euler(0, 0, 135 - 270 * Mathf.Clamp01(.11f + s.drehzahl * .72f));
            Klappern(s);
            Qualmen(s.schaden, dt);
        }

        /// Die Hände wandern bis gut 30 Grad mit, danach läuft der Kranz durch die Handschuhe. Maße der Arme wie bei der Rallye
        void Arme(float rad)
        {
            if (!haende || oberarme.Length < 2 || unterarme.Length < 2) return;
            const float OBEN = .29f, UNTEN = .27f;
            haende.localRotation = Quaternion.Euler(lenkradNeigung, 0, 0) * Quaternion.Euler(0, 0, -26 * (float)Math.Tanh(rad / 48));
            for (int i = 0; i < 2; i++)
            {
                float seite = i == 0 ? -1 : 1;
                var griff = Quaternion.Euler(0, 0, seite * 14) * new Vector3(seite * .225f, -.023f, -.160f);
                Vector3 h = haende.localPosition + haende.localRotation * griff, a = haende.localPosition + new Vector3(seite * .20f, -.10f, -.60f), d = h - a;
                float l = Mathf.Min(d.magnitude, OBEN + UNTEN - .004f);
                d = d.normalized;
                float x = (OBEN * OBEN - UNTEN * UNTEN + l * l) / (2 * l), hoch = Mathf.Sqrt(Mathf.Max(0, OBEN * OBEN - x * x));
                var knick = new Vector3(seite * .75f, -.65f, -.1f);
                knick = (knick - d * Vector3.Dot(knick, d)).normalized;
                var e = a + d * x + knick * hoch;
                oberarme[i].localPosition = a;
                oberarme[i].localRotation = Quaternion.FromToRotation(Vector3.up, e - a);
                unterarme[i].localPosition = e;
                unterarme[i].localRotation = Quaternion.FromToRotation(Vector3.up, h - e);
            }
        }

        /// Lose Teile schlagen mit dem Tempo
        void Klappern(in Stand s)
        {
            float v = Mathf.Clamp01(Mathf.Abs(s.tempo) / 25);
            foreach (var t in teile)
            {
                if (!t.ort || t.klappt == default) continue;
                float lose = Mathf.Clamp01(t.schaden / t.haelt * 1.4f + s.schaden * .5f - .55f);
                if (lose <= 0) continue;
                float w = lose * (.35f + .65f * v) * (.55f + .45f * Mathf.Sin(Time.time * (9 + 9 * v) + t.mitte.x * 7));
                t.ort.localRotation = t.ruhe * Quaternion.Euler(t.klappt * w);
            }
        }

        void Qualmen(float schaden, float dt)
        {
            if (!qualm) return;
            float menge = wrack ? 13 : Mathf.Clamp01((schaden - .45f) / .5f) * 22, dunkel = wrack ? 1 : Mathf.Clamp01((schaden - .55f) / .4f);
            for (rest += menge * Mathf.Min(dt, .1f); rest >= 1; rest--)
            {
                var p = qualm.transform.position + UnityEngine.Random.insideUnitSphere * .25f;
qualm.Emit(new ParticleSystem.EmitParams
                {
                    position = p,
                    velocity = tempo * .45f + new Vector3(UnityEngine.Random.Range(-.5f, .5f) + .5f, UnityEngine.Random.Range(1.6f, 2.8f), UnityEngine.Random.Range(-.5f, .5f)),
                    startSize = UnityEngine.Random.Range(.5f, .9f) * (wrack ? 1.4f : 1),
                    startLifetime = UnityEngine.Random.Range(1.6f, 3.2f) * (wrack ? 1.4f : 1),
                    startColor = new Color(1, 1, 1, .3f + .6f * dunkel),
                }, 1);
            }
            if (!wrack) return;
            wrackZeit += dt;
            flackern += dt * 9;
            // das Feuer brennt langsam herunter
            float g = Mathf.Clamp01(1.15f - wrackZeit / 28) * (.9f + .1f * Mathf.Sin(flackern * 2.3f));
            if (brand) brand.transform.localScale = Vector3.one * Mathf.Max(.25f, g);
            if (schein) schein.SetActive(g > .3f);
        }

        // ---------- Beulen ----------
        public override void Beule(Vector3 lokal, float staerke)
        {
            Bereit();
            staerke = Mathf.Clamp01(staerke);
            if (staerke <= .05f) return;
            var mitte = new Vector3(0, mass.h * .45f, Mathf.Clamp(lokal.z, -.9f, .9f));
            var rein = (mitte - lokal).normalized;
            float r = .28f + .62f * staerke, tief = .07f + .38f * staerke;
            foreach (var f in blech) if (f) Druecke(f, lokal, rein, r, tief);
            for (int i = 0; i < teile.Length; i++)
            {
                var t = teile[i];
                if (!t.ort) continue;
                float nah = Mathf.Clamp01(1.4f - Vector3.Distance(lokal, t.mitte) / t.reicht);
                if (nah <= 0) continue;
                t.schaden += staerke * nah;
                if (staerke >= .3f && t.schaden >= t.haelt) Ab(t, -rein, staerke);
            }
        }

        void Druecke(MeshFilter f, Vector3 lokal, Vector3 rein, float r, float tief)
        {
            var zu = f.transform.worldToLocalMatrix * transform.localToWorldMatrix;
            Vector3 p = zu.MultiplyPoint3x4(lokal), d = zu.MultiplyVector(rein);
            var quelle = f.sharedMesh;
            if (!quelle) return;
            var b = quelle.bounds;
            b.Expand(r * 2);
            if (!b.Contains(p)) return;
            if (!offen.TryGetValue(f, out var o))
            {
                if (!quelle.isReadable) return;
                var neu = Instantiate(quelle);
                neu.MarkDynamic();
                f.sharedMesh = neu;
                o = offen[f] = (neu, quelle.vertices, quelle.vertices, quelle.normals);
            }
            bool was = false;
            float r2 = r * r;
            for (int i = 0; i < o.v.Length; i++)
            {
                float q = (o.ruhe[i] - p).sqrMagnitude;
                if (q >= r2) continue;
                float k = 1 - q / r2;
                k *= Mathf.Sqrt(k);
                // Knitterfalten: gleiche Stelle → gleiche Falte, damit Nähte zu bleiben
                var w = o.ruhe[i] * 9.5f;
                float falte = Mathf.Sin(w.x * 1.7f + w.y * 2.3f) * Mathf.Sin(w.z * 1.9f + w.y * 1.1f + 1);
                falte = 1 - 2 * Mathf.Sqrt(Mathf.Abs(falte));
                var ziel = o.v[i] + d * (tief * k * (1 + .5f * falte));
                var weg = Vector3.ClampMagnitude(ziel - o.ruhe[i], .48f);
                o.v[i] = o.ruhe[i] + weg;
                var kipp = new Vector3(Mathf.Cos(w.x * 1.7f + w.y * 2.3f), Mathf.Sin(w.y * 2.1f + w.z), Mathf.Cos(w.z * 1.9f + w.y * 1.1f + 1));
                o.n[i] = (o.n[i] + kipp * (k * tief * 3.2f)).normalized;
                was = true;
            }
            if (!was) return;
            o.netz.vertices = o.v;
            o.netz.normals = o.n;
            o.netz.RecalculateBounds();
        }

        void OnDestroy() { foreach (var o in offen.Values) if (o.netz) Destroy(o.netz); foreach (var n in kopien) if (n) Destroy(n); }

        void Ab(Teil t, Vector3 hinaus, float staerke)
        {
            var o = t.ort;
            t.ort = null;
            // Das Netz gehört jetzt dem Teil: nicht mehr verbeulen und beim Wegwerfen des Wagens nicht löschen
            foreach (var f in o.GetComponentsInChildren<MeshFilter>()) offen.Remove(f);
            var welt = transform.TransformDirection(hinaus);
            Abfallteil.Los(o, tempo * .8f + welt * (2.5f + 5 * staerke) + Vector3.up * (2 + 3.5f * staerke));
        }

        /// Scheiben (glas, glas_alt, glas_hell, glaskante) und Birnen gibt es am Wrack nicht mehr
        static bool Weg(Material m)
        {
            if (!m) return false;
            string n = Stil.Schalter.Original(m).name;
            return n.StartsWith("glas") || n == "lampen";
        }

        /// Scheiben, die mit anderem in einem Netz stecken (Tür, Scheinwerfer): nur ihre Dreiecke weglassen
        void OhneScheiben(MeshRenderer r, Material[] m)
        {
            if (!System.Array.Exists(m, Weg) || !r.TryGetComponent(out MeshFilter f) || !f.sharedMesh || !f.sharedMesh.isReadable) return;
            bool eigenes = offen.TryGetValue(f, out var o) && o.netz; // verbeultes Netz gehört schon diesem Wagen
            var netz = eigenes ? o.netz : Instantiate(f.sharedMesh);
            for (int i = 0; i < m.Length && i < netz.subMeshCount; i++) if (Weg(m[i])) netz.SetTriangles(System.Array.Empty<int>(), i);
            if (!eigenes) { f.sharedMesh = netz; kopien.Add(netz); }
        }
        readonly List<Mesh> kopien = new();

        public override void Wrack()
        {
            Bereit();
            if (wrack) return;
            wrack = true;
            wrackZeit = 0;
            var tausch = new Dictionary<Material, Material>();
            for (int i = 0; i < heil.Length && i < verbrannt.Length; i++) if (heil[i]) tausch[heil[i]] = verbrannt[i];
            foreach (var r in GetComponentsInChildren<MeshRenderer>(true))
            {
                var m = r.sharedMaterials;
                // Fahrer und Scheiben sind weg
                if (r.name == "Fahrer" || System.Array.TrueForAll(m, Weg)) { r.enabled = false; continue; }
                OhneScheiben(r, m);
                bool neu = false;
                for (int i = 0; i < m.Length; i++) if (m[i] && tausch.TryGetValue(Stil.Schalter.Original(m[i]), out var v)) { m[i] = v; neu = true; }
                if (!neu) continue;
                r.sharedMaterials = m;
                for (int i = 0; i < m.Length; i++) r.SetPropertyBlock(null, i);
            }
            // Im Retro-Stil trugen die Flächen Kopien, die verbrannten Stoffe brauchen auch eine
            Stil.Schalter.Melde(gameObject);
            // Die Explosion wirft weg, was noch lose hängt, und drückt den Wagen ein
            Beule(new Vector3(.3f, .9f, mass.achse * .8f), .7f);
            Beule(new Vector3(-mass.b * .5f, .8f, -.6f), .7f);
            Beule(new Vector3(mass.b * .5f, .8f, .4f), .8f);
            Beule(new Vector3(.4f, mass.h * .92f, .35f), .4f);
            foreach (var t in teile) if (t.ort && t.klappt != default) Ab(t, (t.mitte + Vector3.up).normalized, .8f);
            if (brand) brand.SetActive(true);
        }
    }
}
