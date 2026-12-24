using System.Collections;
using System.Collections.Generic;
using Spiele.Inselreiche.Regeln;
using UnityEngine;

namespace Spiele.Inselreiche
{
    /// <summary>Der Drache auf dem Berg: schläft, grollt bei steigender Glut, fliegt los und speit Feuer.</summary>
    public sealed class DrachenBild : MonoBehaviour
    {
        public static DrachenBild Da { get; private set; }
        void Awake() { Da = this; }

        /// <summary>Kraterrand, auf dem der Drache liegt (Bergfeld q = 0, r = 0). Der Zusammenbau darf ihn an den Berg anpassen.</summary>
        public Vector3 krater = new Vector3(0f, Mass.Land + 1.3f, 0f);
        /// <summary>Blickrichtung im Schlaf: quer zu beiden Teams, damit ihn jeder von der Seite sieht.</summary>
        public float blick = 90f;
        /// <summary>Wo der Drache gerade ist (für die Kamera).</summary>
        public Vector3 Ort => koerper != null ? koerper.wurzel.position : krater;
        /// <summary>Kameravorschlag für das laufende Ereignis: Ziel, Entfernung und Neigung. Jedes Bild an Tischkamera.Blick geben, solange Spiele läuft.</summary>
        public Vector3 BlickOrt { get; private set; } = new Vector3(0f, 1.4f, 0f);
        public float BlickWeit { get; private set; } = 8f;
        public float BlickNeigung { get; private set; } = 28f;
        public bool Fliegt => koerper != null && (koerper.Haltung == Haltung.Flug || koerper.Haltung == Haltung.Feuer);

        static readonly Color Glutrot = new Color(1f, 0.16f, 0.02f), Glutgelb = new Color(1f, 0.52f, 0.14f);
        DrachenBildKoerper koerper;
        EffektLicht kraterlicht, feuerlicht;
        MeshRenderer band;
        EffektFeuerstrahl strahl;
        Renderer lava;
        float lavaSuche, saeule;
        MaterialPropertyBlock lavaWerte;
        Coroutine flug;
        int glut, herr = -1, nummer;
        float stoss, funkenRest, rauchRest, schimmerRest, fluegelRest, schwebt, wachBis;

        /// <summary>Setzt den Drachen schlafend auf den Berg. herr = Team, dem er folgt, -1 = wild. glut 0 bis Zahlen.GlutVoll.</summary>
        public void Zeige(int glut, int herr)
        {
            this.glut = Mathf.Clamp(glut, 0, Zahlen.GlutVoll); this.herr = herr;
            Baue();
            Zaume();
            nummer++; // bricht ein laufendes Ereignis ab
            strahl.Setze(krater, krater, 0f, 0f); feuerlicht.Setze(0f);
            if (flug == null && !Fliegt) Lege();
            else if (flug == null) schwebt = 3f; // mitten im Flug: gleich heim
        }

        void Baue()
        {
            if (koerper != null) return;
            koerper = new DrachenBildKoerper(transform, Mass.Drache, false);
            kraterlicht = Effekt.Licht("Kraterglut", transform, Glutrot, 1.75f);
            kraterlicht.Ort = krater + Vector3.up * 0.35f;
            strahl = new EffektFeuerstrahl(transform, 1f);
            feuerlicht = Effekt.Licht("Drachenfeuer", transform, Glutgelb, 4.2f);
            Lege();
        }

        /// <summary>Hier liegt er: etwas im Krater, sonst schwebt der Bauch über dem Rand.</summary>
        Vector3 Bett => krater + Vector3.down * 0.17f;

        void Lege()
        {
            koerper.wurzel.SetPositionAndRotation(Bett, Quaternion.Euler(0, blick, 0));
            koerper.Stelle(Haltung.Schlaf);
        }

        /// <summary>Halsband aus Licht in der Farbe des Herrn.</summary>
        void Zaume()
        {
            if (herr < 0 || herr > 1) { if (band != null) band.gameObject.SetActive(false); return; }
            if (band == null)
            {
                var weg = new Vector3[33]; var dick = new Vector2[33];
                for (int i = 0; i < 33; i++) { float w = i * Mathf.PI / 16f; weg[i] = new Vector3(Mathf.Cos(w), Mathf.Sin(w), 0) * 0.135f; dick[i] = Vector2.one * 0.022f; }
                var n = new EffektNetz();
                n.Schlauch(weg, dick, 8, Vector3.forward);
                band = Effekt.Teil("Halsband", transform, n.Fertig("Halsband"), Effekt.HoloStoff);
            }
            band.gameObject.SetActive(true);
            Effekt.Holo(band, Mass.TeamLicht[herr], 700f, deckung: 1f, zeilen: 0.2f);
        }

        void Update()
        {
            if (koerper == null) return;
            float dt = Time.deltaTime, t = Time.time, g = glut / (float)Zahlen.GlutVoll;
            koerper.Lebe(dt);
            if (band != null && band.gameObject.activeSelf)
            {
                bool da = koerper.HalsLage(out Vector3 o, out Quaternion q);
                band.transform.SetPositionAndRotation(da ? o : koerper.wurzel.TransformPoint(new Vector3(0, 0.55f, 0.45f)), q);
            }
            stoss = Mathf.MoveTowards(stoss, 0f, dt * 0.8f);

            // Kraterglut: je heißer, desto heller, röter und unruhiger
            float puls = 0.75f + 0.25f * Mathf.Sin(t * Mathf.Lerp(1.4f, 5.5f, g)) + 0.18f * (Mathf.PerlinNoise(t * 7f, 0.3f) - 0.5f);
            kraterlicht.Farbe = Color.Lerp(Glutgelb, Glutrot, Mathf.Clamp01(g * 0.7f));
            kraterlicht.Setze((0.05f + 0.16f * g * g + stoss * 0.45f) * puls); // reicht nur über Krater und Bergflanken
            Lavaglut(g, puls, dt);
            // Rauchsäule aus dem Krater, je heißer, desto dichter und dunkler
            saeule += dt * (g < 0.3f ? 0f : Mathf.Lerp(0.5f, 3.2f, g)) + (stoss > 0.95f ? dt * 6f : 0f);
            for (; saeule > 1f; saeule -= 1f) Effekt.Rauch(krater + Vector3.up * 0.1f, 0.26f + 0.24f * g, 2.8f, Color.Lerp(new Color(0.5f, 0.46f, 0.43f, 0.35f), new Color(0.24f, 0.18f, 0.16f, 0.6f), g), 1);
            funkenRest += dt * (1.5f + 26f * g * g + stoss * 70f);
            for (; funkenRest > 1f; funkenRest -= 1f)
            {
                Vector2 r = Random.insideUnitCircle * 0.28f;
                Effekt.Punkt(krater + new Vector3(r.x, 0.02f, r.y), new Vector3(r.x * 0.6f, Random.Range(0.4f, 1.1f), r.y * 0.6f), Color.Lerp(Glutrot, Glutgelb, Random.value), Random.Range(0.03f, 0.065f), Random.Range(0.8f, 2f));
            }

            // Rauch aus den Nüstern im Takt des Atems
            rauchRest += dt * (koerper.Haltung == Haltung.Schlaf ? 1f : 1.8f);
            if (rauchRest > 1.9f - 0.9f * g && !Fliegt)
            {
                rauchRest = 0f;
                for (int s = -1; s <= 1; s += 2) Effekt.Rauch(koerper.Maul + koerper.wurzel.right * (0.04f * s), 0.10f + 0.10f * g, 1.8f, new Color(0.6f, 0.55f, 0.52f, 0.5f), 2);
                if (g > 0.6f) Effekt.Flamme(koerper.Maul, koerper.wurzel.forward * 0.5f + Vector3.up * 0.2f, 0.10f, 0.4f);
            }
            if (herr >= 0 && herr < 2)
            {
                schimmerRest += dt * 7f;
                for (; schimmerRest > 1f; schimmerRest -= 1f) Effekt.Punkt(koerper.wurzel.position + Vector3.up * 0.35f + Random.insideUnitSphere * 0.6f, Vector3.up * 0.15f, Mass.TeamLicht[herr], Random.Range(0.025f, 0.05f), 1.2f);
            }
            if (Fliegt)
            {
                fluegelRest += dt * koerper.schlag;
                if (fluegelRest > 0.74f) { fluegelRest = 0f; Klang.Spiel(Ton.Fluegel, 0.7f, Ort); }
                schwebt = flug == null ? schwebt + dt : 0f;
                if (schwebt > 3f) { schwebt = 0f; flug = StartCoroutine(Heim(1f)); } // niemand schickt ihn weiter: zurück ins Nest
            }
            else if (wachBis > 0f && t > wachBis) { wachBis = 0f; koerper.Stelle(Haltung.Schlaf); }
        }

        /// <summary>Lässt die Lavaadern des Bergs (Objekt "Lava" im Brett) mit der Glut heller werden.</summary>
        void Lavaglut(float g, float puls, float dt)
        {
            if (lava == null)
            {
                lavaSuche -= dt;
                if (lavaSuche > 0f || Brett.Da == null) return;
                lavaSuche = 1f;
                foreach (Renderer r in Brett.Da.GetComponentsInChildren<Renderer>()) if (r.name == "Lava") { lava = r; break; }
                if (lava == null) return;
            }
            lavaWerte ??= new MaterialPropertyBlock();
            lava.GetPropertyBlock(lavaWerte);
            lavaWerte.SetFloat("_Staerke", (900f + 3600f * g * g + 3500f * stoss) * puls);
            lava.SetPropertyBlock(lavaWerte);
        }

        void Schaue(Vector3 ort, float weit, float neigung) { BlickOrt = ort; BlickWeit = weit; BlickNeigung = neigung; }

        /// <summary>GlutSteigt, HornGeblasen, DracheErwacht, FeldVerbrannt (Flug und Feuerstoß auf e.feld), DracheGezaehmt. Rest ignorieren.</summary>
        public IEnumerator Spiele(Ereignis e, float tempo)
        {
            if (e == null) return Effekt.Solange(Warte(0f), () => false);
            int meine = e.was == Was.GlutSteigt ? nummer : ++nummer;
            return Effekt.Solange(Ablauf(e, tempo), () => nummer == meine);
        }

        IEnumerator Ablauf(Ereignis e, float tempo)
        {
            tempo = Mathf.Max(0.1f, tempo);
            switch (e.was)
            {
                case Was.GlutSteigt:
                    Baue();
                    glut = Mathf.Clamp(e.anzahl, 0, Zahlen.GlutVoll);
                    stoss = 1f;
                    Klang.Spiel(Ton.Grollen, 0.35f + 0.65f * glut / Zahlen.GlutVoll, krater);
                    Effekt.Ring(krater + Vector3.up * 0.1f, Color.Lerp(Glutgelb, Glutrot, 0.5f), 1.1f, 0.7f / tempo);
                    yield return Warte(0.45f / tempo);
                    break;
                case Was.HornGeblasen: Baue(); yield return Horn(e, tempo); break;
                case Was.DracheErwacht: Baue(); yield return Erwache(tempo); break;
                case Was.FeldVerbrannt: Baue(); yield return Brenne(e, tempo); break;
                case Was.DracheGezaehmt: Baue(); yield return Zaehme(e, tempo); break;
            }
        }

        IEnumerator Horn(Ereignis e, float tempo)
        {
            int team = Mathf.Clamp(e.team, 0, 1);
            Vector3 start = new Vector3(0, 0.9f, team == 0 ? -6.4f : 6.4f);
            Klang.Spiel(Ton.Horn, 1f, start);
            for (int i = 0; i < 4; i++)
            {
                Effekt.Ring(Vector3.Lerp(start, krater + Vector3.up * 0.2f, i / 3f), Mass.TeamLicht[team], 1.5f + 0.5f * i, 0.9f / tempo);
                if (i == 2) Weck(2.2f / tempo);
                yield return Warte(0.24f / tempo);
            }
            Klang.Spiel(Ton.Grollen, 0.9f, krater);
            stoss = 1f;
            Effekt.Rauch(koerper.Maul, 0.35f, 1.4f);
            yield return Warte(0.7f / tempo);
        }

        void Weck(float dauer)
        {
            if (Fliegt) return;
            koerper.Stelle(Haltung.Wach);
            wachBis = Time.time + dauer;
        }

        IEnumerator Erwache(float tempo)
        {
            Halte();
            wachBis = 0f;
            glut = Zahlen.GlutVoll; stoss = 1f;
            Schaue(krater + Vector3.up * 0.35f, 5.6f, 20f);
            koerper.Stelle(Haltung.Bruellen);
            yield return Warte(0.30f / tempo);
            Klang.Spiel(Ton.Bruellen, 1f, krater);
            for (int i = 0; i < 3; i++)
            {
                stoss = 1f;
                Effekt.Ring(koerper.Maul, Glutgelb, 2.2f + i * 0.8f, 0.8f / tempo);
                Effekt.Funken(krater, Glutgelb, 26, 3.4f, 1.2f);
                for (int k = 0; k < 6; k++) Effekt.Flamme(koerper.Maul, koerper.wurzel.forward * 1.6f + Random.insideUnitSphere * 0.5f + Vector3.up * 0.5f, Random.Range(0.15f, 0.32f), 0.5f);
                yield return Warte(0.32f / tempo);
            }
            koerper.Stelle(Haltung.Flug); koerper.schlag = 1.4f;
            Effekt.Rauch(krater, 0.7f, 1.6f);
            Vector3 a = koerper.wurzel.position;
            float dauer = 0.75f / tempo;
            for (float t = 0; t < dauer; t += Time.deltaTime) { float k = t / dauer; koerper.wurzel.position = a + Vector3.up * (1.3f * k * k * (3 - 2 * k)); Schaue(Ort - Vector3.up * 0.2f, 6.5f, 20f); yield return null; }
            glut = 0; // wie in den Regeln: Der Zorn ist verraucht, sobald er fliegt
        }

        IEnumerator Brenne(Ereignis e, float tempo)
        {
            Halte();
            wachBis = 0f;
            Vector3 ziel = Brett.Da != null && e.feld >= 0 ? Brett.Da.Ort(e.feld) : new Vector3(3f, Mass.Land, 0f);
            // Er kommt quer zum Bild herein, damit man Drachen, Strahl und Feld von der Seite sieht
            Camera kam = Camera.main;
            Vector3 d = kam != null ? kam.transform.right : Vector3.right;
            d.y = 0f; d = d.sqrMagnitude < 0.01f ? Vector3.right : d.normalized;
            Vector3 hinten = Vector3.Cross(d, Vector3.up); // vom Betrachter weg
            if (Vector3.Dot(ziel, d) > 0f) d = -d; // von der Inselmitte her
            Vector3 stand = ziel + d * 2.1f;
            if (new Vector2(stand.x, stand.z).magnitude < 1.25f) d = -d; // nicht im Berg stehen
            Vector3 an = ziel + d * 3.7f + Vector3.up * 2.4f, ab = ziel + d * 2.1f + Vector3.up * 1.55f;
            float w0 = Mathf.Atan2(an.z, an.x), dreh = Random.value < 0.5f ? 1f : -1f;
            koerper.Stelle(Haltung.Flug); koerper.schlag = 1.1f;
            // Eine enge, tiefe Runde um den Berg, dann herab zum Feld
            var weg = new List<Vector3> { Ort };
            for (int i = 0; i <= 5; i++) { float w = w0 - dreh * Mathf.Lerp(4.6f, 0.7f, i / 5f); weg.Add(new Vector3(Mathf.Cos(w) * 3.7f, 2.5f + 0.35f * Mathf.Sin(i * 1.4f), Mathf.Sin(w) * 3.7f)); }
            weg.Add(an + d * 0.8f + Vector3.up * 0.2f); weg.Add(an);
            yield return Fliege(weg, 4.0f / tempo, null);

            koerper.Stelle(Haltung.Feuer); koerper.schlag = 1.5f;
            Klang.Spiel(Ton.Bruellen, 0.7f, Ort);
            Quaternion vorher = koerper.wurzel.rotation, hin = Quaternion.LookRotation(Vector3.ProjectOnPlane(ziel - ab, Vector3.up).normalized + Vector3.down * 0.22f);
            float dauer = 2.3f / tempo, brand = 0f;
            bool laut = false;
            Schaue(ziel + d * 1.0f + Vector3.up * 0.95f, 6.6f, 24f);
            for (float t = 0; t < dauer; t += Time.deltaTime)
            {
                float k = t / dauer, g = Mathf.SmoothStep(0, 1, Mathf.Clamp01(k * 2.2f));
                koerper.wurzel.SetPositionAndRotation(Vector3.Lerp(an, ab, g) + Vector3.up * (Mathf.Sin(t * 5f) * 0.05f), Quaternion.Slerp(vorher, hin, Mathf.Clamp01(k * 5f)));
                float speit = Mathf.Clamp01(Mathf.Min((k - 0.22f) * 9f, (0.92f - k) * 9f));
                if (speit > 0f)
                {
                    if (!laut) { laut = true; Klang.Spiel(Ton.Feuer, 1f, ziel); }
                    // Der Strahl wandert langsam über das ganze Feld
                    Vector3 punkt = ziel + Vector3.up * 0.12f + d * (0.45f * Mathf.Cos(k * 9f)) + hinten * (0.40f * Mathf.Sin(k * 9f));
                    strahl.Setze(koerper.Maul, punkt, speit, 230f * tempo);
                    if (k > 0.30f) brand = Mathf.Min(1f, brand + Time.deltaTime * 3.5f * tempo);
                }
                else strahl.Setze(ziel, ziel, 0f, 0f);
                Brand(ziel, brand);
                yield return null;
            }
            strahl.Setze(ziel, ziel, 0f, 0f);
            Effekt.Rauch(ziel + Vector3.up * 0.4f, 1.1f, 2.6f, new Color(0.22f, 0.20f, 0.19f, 0.75f), 9);
            flug = StartCoroutine(Heim(tempo)); // fliegt weiter, während das Brett das verbrannte Feld zeigt
            StartCoroutine(Nachbrand(ziel, 1.8f / tempo));
        }

        /// <summary>Feuer am Boden mit flackerndem Licht, staerke 0 bis 1.</summary>
        void Brand(Vector3 ziel, float staerke)
        {
            if (staerke <= 0.01f) { feuerlicht.Setze(0f); return; }
            float t = Time.time;
            feuerlicht.Ort = ziel + Vector3.up * 0.8f;
            feuerlicht.Setze(staerke * 0.65f * (1.5f + 0.9f * Mathf.PerlinNoise(t * 13f, 0f) + 0.35f * Mathf.Sin(t * 31f)));
            if (Random.value < staerke * Time.deltaTime * 75f)
            {
                Vector2 r = Random.insideUnitCircle * 0.72f;
                Effekt.Flamme(ziel + new Vector3(r.x, 0.08f, r.y), new Vector3(-r.x * 0.3f, Random.Range(0.7f, 1.7f), -r.y * 0.3f), Random.Range(0.35f, 0.80f), Random.Range(0.4f, 0.8f));
                if (Random.value < 0.4f) Effekt.Punkt(ziel + new Vector3(r.x, 0.2f, r.y), new Vector3(r.x * 0.5f, Random.Range(0.9f, 2f), r.y * 0.5f), Glutgelb, Random.Range(0.03f, 0.06f), 1.6f);
            }
        }

        IEnumerator Nachbrand(Vector3 ziel, float dauer)
        {
            for (float t = 0; t < dauer; t += Time.deltaTime) { Brand(ziel, 1f - t / dauer); yield return null; }
            feuerlicht.Setze(0f);
        }

        IEnumerator Heim(float tempo)
        {
            koerper.Stelle(Haltung.Flug); koerper.schlag = 1f;
            Vector3 her = Ort, weg = her - krater; weg.y = 0;
            weg = weg.sqrMagnitude < 0.5f ? Quaternion.Euler(0, blick, 0) * Vector3.back : weg.normalized;
            Vector3 quer = Vector3.Cross(Vector3.up, weg);
            var punkte = new List<Vector3> { her, her * 0.6f + krater * 0.4f + quer * 1.6f + Vector3.up * 2.2f, krater + quer * 1.8f - weg * 1.4f + Vector3.up * 1.9f, krater - Quaternion.Euler(0, blick, 0) * Vector3.forward * 1.3f + Vector3.up * 1.1f, Bett };
            yield return Fliege(punkte, 2.3f / tempo, Quaternion.Euler(0, blick, 0));
            Lege();
            Effekt.Rauch(krater, 0.45f, 1.2f);
            koerper.schlag = 1f;
            flug = null;
        }

        void Halte()
        {
            if (flug != null) StopCoroutine(flug);
            flug = null; schwebt = 0f;
            strahl?.Setze(krater, krater, 0f, 0f);
        }

        /// <summary>Fliegt eine weiche Bahn durch alle Punkte, gleichmäßig schnell, mit Schräglage. ende = Drehung beim Ankommen.</summary>
        IEnumerator Fliege(List<Vector3> p, float dauer, Quaternion? ende)
        {
            const int fein = 14;
            var bahn = new List<Vector3>(); var laenge = new List<float>();
            for (int i = 0; i < p.Count - 1; i++)
                for (int k = 0; k < fein; k++) bahn.Add(Kurve(p[Mathf.Max(0, i - 1)], p[i], p[i + 1], p[Mathf.Min(p.Count - 1, i + 2)], k / (float)fein));
            bahn.Add(p[p.Count - 1]);
            float ganz = 0f;
            laenge.Add(0f);
            for (int i = 1; i < bahn.Count; i++) { ganz += Vector3.Distance(bahn[i - 1], bahn[i]); laenge.Add(ganz); }
            if (ganz < 0.01f) yield break;
            Transform w = koerper.wurzel;
            int j = 0;
            float neigung = 0f;
            for (float t = 0; t < dauer; t += Time.deltaTime)
            {
                float k = t / dauer, s = ganz * (ende.HasValue ? 1f - (1f - k) * (1f - k) * (1f - 0.35f * k) : k * (1.25f - 0.25f * k * k) - 0.0f);
                s = Mathf.Clamp(s, 0f, ganz);
                while (j < bahn.Count - 2 && laenge[j + 1] < s) j++;
                Vector3 ort = Vector3.Lerp(bahn[j], bahn[j + 1], Mathf.InverseLerp(laenge[j], laenge[j + 1], s));
                Vector3 v = bahn[Mathf.Min(j + 4, bahn.Count - 1)] - bahn[j];
                w.position = ort;
                Vector3 voraus = bahn[Mathf.Min(j + 6, bahn.Count - 1)]; // etwas voraus, weil die Kamera träge folgt
                Schaue(Vector3.Lerp(ort, voraus, 0.8f) * 0.85f + Vector3.down * 0.25f, 8.2f, 27f);
                if (v.sqrMagnitude > 1e-4f)
                {
                    Vector3 flach = v; flach.y *= 0.55f;
                    Quaternion q = Quaternion.LookRotation(flach.sqrMagnitude > 1e-4f ? flach.normalized : w.forward);
                    float kurve = Mathf.DeltaAngle(w.eulerAngles.y, q.eulerAngles.y);
                    neigung = Mathf.Lerp(neigung, Mathf.Clamp(-kurve * 1.6f, -38f, 38f), 1f - Mathf.Exp(-5f * Time.deltaTime));
                    q *= Quaternion.Euler(0, 0, neigung);
                    if (ende.HasValue && k > 0.72f) q = Quaternion.Slerp(q, ende.Value, (k - 0.72f) / 0.28f);
                    w.rotation = Quaternion.Slerp(w.rotation, q, 1f - Mathf.Exp(-7f * Time.deltaTime * Mathf.Max(1f, 3f / dauer)));
                }
                yield return null;
            }
            w.position = bahn[bahn.Count - 1];
        }

        static Vector3 Kurve(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t) =>
            0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t));

        IEnumerator Zaehme(Ereignis e, float tempo)
        {
            Halte();
            int team = Mathf.Clamp(e.team, 0, 1);
            Color licht = Mass.TeamLicht[team];
            Schaue(krater + Vector3.up * 0.2f, 5.6f, 24f);
            Lege();
            koerper.Stelle(Haltung.Wach); wachBis = 0f;
            Klang.Spiel(Ton.Grollen, 0.7f, krater);
            yield return Warte(0.7f / tempo);
            glut = 0; herr = team;
            Zaume();
            for (int i = 0; i < 3; i++)
            {
                Effekt.Ring(krater + Vector3.up * (0.15f + 0.3f * i), licht, 1.7f - i * 0.3f, 0.9f / tempo);
                Effekt.Staub(krater + Vector3.up * 0.5f, 0.7f, licht, 36, 1.6f);
                if (i == 1) { Effekt.Schein(krater + Vector3.up * 1.2f, licht, 3f, 1.2f / tempo); Klang.Spiel(Ton.Glocke, 1f, krater); koerper.Stelle(Haltung.Schlaf); } // senkt den Kopf: Verneigung
                yield return Warte(0.42f / tempo);
            }
            yield return Warte(0.5f / tempo);
        }

        /// <summary>Fliegt im Auftritt einmal um die Insel und legt sich schlafen (etwa 5 s).</summary>
        public IEnumerator Auftritt()
        {
            Baue();
            Halte();
            koerper.wurzel.SetPositionAndRotation(new Vector3(-10.5f, 4.6f, 8f), Quaternion.Euler(0, 120f, 0));
            koerper.Stelle(Haltung.Flug); koerper.schlag = 1f;
            var weg = new List<Vector3> { Ort };
            for (int i = 0; i <= 7; i++) { float w = 2.4f + i * 0.80f; weg.Add(new Vector3(Mathf.Cos(w) * (7.3f - i * 0.25f), 3.4f + 0.5f * Mathf.Sin(i * 1.3f), Mathf.Sin(w) * (6.8f - i * 0.25f))); }
            Klang.Spiel(Ton.Bruellen, 0.6f, Ort);
            yield return Fliege(weg, 3.4f, null);
            flug = StartCoroutine(Heim(1.3f));
            while (flug != null) yield return null;
        }

        static IEnumerator Warte(float s) { for (float t = 0; t < s; t += Time.deltaTime) yield return null; }

        void OnDisable() { flug = null; }
    }
}
