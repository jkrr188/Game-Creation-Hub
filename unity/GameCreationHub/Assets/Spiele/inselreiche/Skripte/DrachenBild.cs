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
        public bool Fliegt => koerper != null && (koerper.Haltung == Haltung.Flug || koerper.Haltung == Haltung.Feuer);

        static readonly Color Glutrot = new Color(1f, 0.16f, 0.02f), Glutgelb = new Color(1f, 0.52f, 0.14f);
        DrachenBildKoerper koerper;
        EffektLicht kraterlicht, feuerlicht;
        MeshRenderer band;
        Coroutine flug;
        int glut, herr = -1;
        float stoss, funkenRest, rauchRest, schimmerRest, fluegelRest, schwebt, wachBis;

        /// <summary>Setzt den Drachen schlafend auf den Berg. herr = Team, dem er folgt, -1 = wild. glut 0 bis Zahlen.GlutVoll.</summary>
        public void Zeige(int glut, int herr)
        {
            this.glut = Mathf.Clamp(glut, 0, Zahlen.GlutVoll); this.herr = herr;
            Baue();
            Zaume();
            if (flug == null && !Fliegt) Lege();
        }

        void Baue()
        {
            if (koerper != null) return;
            koerper = new DrachenBildKoerper(transform, Mass.Drache, false);
            kraterlicht = Effekt.Licht("Kraterglut", transform, Glutrot, 5f);
            kraterlicht.Ort = krater + Vector3.up * 0.35f;
            feuerlicht = Effekt.Licht("Drachenfeuer", transform, Glutgelb, 9f);
            Lege();
        }

        void Lege()
        {
            koerper.wurzel.SetPositionAndRotation(krater, Quaternion.Euler(0, blick, 0));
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
                band = Effekt.Teil("Halsband", koerper.Hals != null ? koerper.Hals : koerper.wurzel, n.Fertig("Halsband"), Effekt.HoloStoff);
                if (koerper.Hals == null) band.transform.localPosition = new Vector3(0, 0.75f, 0.5f);
            }
            band.gameObject.SetActive(true);
            Effekt.Holo(band, Mass.TeamLicht[herr], 700f, deckung: 1f, zeilen: 0.2f);
        }

        void Update()
        {
            if (koerper == null) return;
            float dt = Time.deltaTime, t = Time.time, g = glut / (float)Zahlen.GlutVoll;
            koerper.Lebe(dt);
            stoss = Mathf.MoveTowards(stoss, 0f, dt * 0.8f);

            // Kraterglut: je heißer, desto heller, röter und unruhiger
            float puls = 0.75f + 0.25f * Mathf.Sin(t * Mathf.Lerp(1.4f, 5.5f, g)) + 0.18f * (Mathf.PerlinNoise(t * 7f, 0.3f) - 0.5f);
            kraterlicht.Farbe = Color.Lerp(Glutgelb, Glutrot, Mathf.Clamp01(g * 0.7f));
            kraterlicht.Setze((0.10f + 0.55f * g * g + stoss * 1.6f) * puls);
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

        /// <summary>GlutSteigt, HornGeblasen, DracheErwacht, FeldVerbrannt (Flug und Feuerstoß auf e.feld), DracheGezaehmt. Rest ignorieren.</summary>
        public IEnumerator Spiele(Ereignis e, float tempo)
        {
            if (e == null) yield break;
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
            for (float t = 0; t < dauer; t += Time.deltaTime) { float k = t / dauer; koerper.wurzel.position = a + Vector3.up * (1.5f * k * k * (3 - 2 * k)); yield return null; }
            glut = 0; // wie in den Regeln: Der Zorn ist verraucht, sobald er fliegt
        }

        IEnumerator Brenne(Ereignis e, float tempo)
        {
            Halte();
            wachBis = 0f;
            Vector3 ziel = Brett.Da != null && e.feld >= 0 ? Brett.Da.Ort(e.feld) : new Vector3(3f, Mass.Land, 0f);
            Vector3 d = new Vector3(ziel.x, 0, ziel.z);
            d = d.sqrMagnitude < 0.2f ? Vector3.right : d.normalized;
            float w0 = Mathf.Atan2(d.z, d.x), dreh = Random.value < 0.5f ? 1f : -1f;
            koerper.Stelle(Haltung.Flug); koerper.schlag = 1.1f;
            // Weiter Bogen über den Messingring, dann von außen herab
            var weg = new List<Vector3> { Ort, Ort + new Vector3(Mathf.Cos(w0 - dreh * 3.4f), 0.5f, Mathf.Sin(w0 - dreh * 3.4f)) * 2.8f };
            for (int i = 0; i <= 4; i++) { float w = w0 - dreh * Mathf.Lerp(2.9f, 0.45f, i / 4f); weg.Add(new Vector3(Mathf.Cos(w) * 7.6f, 3.3f + 0.7f * Mathf.Sin(i * 1.2f), Mathf.Sin(w) * 7.6f)); }
            Vector3 an = ziel + d * 3.0f + Vector3.up * 2.5f;
            weg.Add(an);
            yield return Fliege(weg, 3.3f / tempo, null);

            koerper.Stelle(Haltung.Feuer); koerper.schlag = 1.5f;
            Klang.Spiel(Ton.Bruellen, 0.7f, Ort);
            Vector3 ab = ziel + d * 1.75f + Vector3.up * 1.75f;
            Quaternion vorher = koerper.wurzel.rotation, hin = Quaternion.LookRotation((ziel - ab).normalized + Vector3.up * 0.45f);
            float dauer = 1.7f / tempo, rest = 0f, brand = 0f;
            bool laut = false;
            for (float t = 0; t < dauer; t += Time.deltaTime)
            {
                float k = t / dauer, g = Mathf.SmoothStep(0, 1, Mathf.Clamp01(k * 1.6f));
                koerper.wurzel.SetPositionAndRotation(Vector3.Lerp(an, ab, g) + Vector3.up * (Mathf.Sin(t * 9f) * 0.05f), Quaternion.Slerp(vorher, hin, Mathf.Clamp01(k * 5f)));
                if (k > 0.16f && k < 0.9f)
                {
                    if (!laut) { laut = true; Klang.Spiel(Ton.Feuer, 1f, ziel); }
                    rest += Time.deltaTime * 170f * tempo;
                    Vector3 maul = koerper.Maul, strahl = ziel + Vector3.up * 0.1f - maul;
                    for (; rest > 1f; rest -= 1f)
                    {
                        float fliegt = Random.Range(0.26f, 0.40f);
                        Effekt.Flamme(maul + strahl.normalized * Random.Range(0f, 0.3f), (strahl + Random.insideUnitSphere * 0.42f) / fliegt, Random.Range(0.28f, 0.62f), fliegt * 1.15f);
                    }
                    if (k > 0.30f) brand = Mathf.Min(1f, brand + Time.deltaTime * 5f);
                }
                Brand(ziel, brand);
                yield return null;
            }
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
            feuerlicht.Setze(staerke * (4.2f + 2.4f * Mathf.PerlinNoise(t * 13f, 0f) + 1.2f * Mathf.Sin(t * 31f)));
            if (Random.value < staerke * Time.deltaTime * 75f)
            {
                Vector2 r = Random.insideUnitCircle * 0.72f;
                Effekt.Flamme(ziel + new Vector3(r.x, 0.08f, r.y), new Vector3(-r.x * 0.3f, Random.Range(0.7f, 1.7f), -r.y * 0.3f), Random.Range(0.25f, 0.55f), Random.Range(0.4f, 0.8f));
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
            var punkte = new List<Vector3> { her, her * 0.6f + krater * 0.4f + quer * 1.6f + Vector3.up * 2.2f, krater + quer * 1.8f - weg * 1.4f + Vector3.up * 1.9f, krater - Quaternion.Euler(0, blick, 0) * Vector3.forward * 1.3f + Vector3.up * 1.1f, krater };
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
