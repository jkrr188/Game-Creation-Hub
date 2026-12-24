using System;
using System.Collections;
using System.Collections.Generic;
using Spiele.Inselreiche.Regeln;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Spiele.Inselreiche
{
    /// <summary>Schlacht als Hologramm über dem Feld, dazu echte Würfel, die auf einem Lichttablett davor rollen.</summary>
    public sealed class Kampfbild : MonoBehaviour
    {
        public static Kampfbild Da { get; private set; }
        void Awake() { Da = this; }

        /// <summary>Wohin die Kamera während des Kampfs schauen soll und aus welcher Entfernung und mit welcher Neigung. Nur gültig, solange Laeuft.</summary>
        public Vector3 Blickpunkt { get; private set; }
        public float BlickAbstand { get; private set; } = 12f;
        public float BlickNeigung { get; private set; } = 30f;
        public bool Laeuft { get; private set; }

        /// <summary>Sattere Teamfarben als auf dem Brett, damit Rot und Blau als Licht klar auseinanderfallen.</summary>
        static readonly Color[] KampfLicht = { new Color(1f, 0.13f, 0.06f), new Color(0.10f, 0.42f, 1f) };
        static readonly Color Gold = new Color(1f, 0.72f, 0.26f), DrachenLicht = new Color(1f, 0.42f, 0.10f);
        readonly List<KampfbildFigur> angreifer = new List<KampfbildFigur>(), verteidiger = new List<KampfbildFigur>(), kulisse = new List<KampfbildFigur>();
        int nummer;
        Transform wurzel;
        KampfbildBuehne buehne;
        WuerfelWurf wurfAn, wurfAb;
        DrachenBildKoerper drache;
        int bekannteRitter = -1;
        Bauwerk bekannterBau = Bauwerk.Nichts;

        /// <summary>
        /// Vor dem Aufruf von Spiele: wie viele Ritter vor dem Kampf auf dem Feld standen und was dort gebaut war, damit die Lichtfiguren stimmen.
        /// Gilt einmal. Ohne Angabe wird aus Würfeln und Verlusten geschätzt.
        /// </summary>
        public void Abwehr(int ritter, Bauwerk bau) { bekannteRitter = ritter; bekannterBau = bau; }

        /// <summary>
        /// Spielt Kampf, DrachenKampf und BlitzSchlag ab: Hologramm auf, Angreifer würfelt, wartet auf warteAbwehr (darf null sein),
        /// Verteidiger würfelt, Ergebnis, Verluste, Hologramm zu. seite = Team, das gerade auf den Bildschirm schaut (0 = von Süden).
        /// </summary>
        public IEnumerator Spiele(Ereignis e, int seite, float tempo, Func<IEnumerator> warteAbwehr)
        {
            if (e == null) yield break;
            tempo = Mathf.Max(0.1f, tempo);
            Raeume();
            int meine = nummer;
            Vector3 feld = Brett.Da != null && e.feld >= 0 ? Brett.Da.Ort(e.feld) : new Vector3(0, Mass.Land, 0);
            if (e.was == Was.BlitzSchlag) yield return Effekt.Solange(Blitz(feld, e, tempo), () => nummer == meine);
            else if (e.was == Was.Kampf || e.was == Was.DrachenKampf) yield return Effekt.Solange(Schlacht(feld, e, seite, tempo, warteAbwehr), () => nummer == meine);
            if (nummer != meine) yield break; // abgebrochen, vielleicht läuft schon der nächste Kampf
            bekannteRitter = -1; bekannterBau = Bauwerk.Nichts;
            Raeume();
        }

        /// <summary>Bricht einen laufenden Kampf ab und räumt weg.</summary>
        public void Raeume()
        {
            Laeuft = false;
            nummer++;
            wurfAn = wurfAb = null; buehne = null; drache = null;
            angreifer.Clear(); verteidiger.Clear(); kulisse.Clear();
            if (wurzel != null) Destroy(wurzel.gameObject);
            wurzel = null;
        }

        void Update() { if (drache != null) drache.Lebe(Time.deltaTime); }

        // ---------- Blitz ----------

        IEnumerator Blitz(Vector3 feld, Ereignis e, float tempo)
        {
            Laeuft = true;
            Blickpunkt = feld + Vector3.up * 0.9f; BlickAbstand = 6.5f; BlickNeigung = 32f;
            wurzel = new GameObject("Kampf").transform;
            wurzel.SetParent(transform, false);
            yield return Lauf(0.35f / tempo, k => { if (Random.value < 0.35f) Effekt.Punkt(feld + Random.insideUnitSphere * 0.6f + Vector3.up * 0.7f, Vector3.up * 1.2f, new Color(0.6f, 0.8f, 1f), 0.05f, 0.4f); });
            Klang.Spiel(Ton.Donner, 1f, feld);
            Effekt.Blitz(feld);
            // Der getroffene Ritter steht als Lichtfigur auf und zerfällt
            int opfer = Mathf.Clamp(1 - e.team, 0, 1);
            var f = new KampfbildFigur(wurzel, Vorlage(false), 1.8f, Mass.Ritter * 1.8f, Mass.TeamLicht[opfer], 420f, 0.35f, false);
            f.t.position = feld + Vector3.up * 0.05f;
            f.Zeichne(1f);
            yield return Lauf(0.35f / tempo, k => f.Zeichne(1f, 1f - k));
            Klang.Spiel(Ton.Fallen, 1f, feld);
            yield return Lauf(0.7f / tempo, k => { f.t.position = feld + Vector3.up * (0.05f + 0.5f * k); f.Zeichne(1f - k); f.Zerstaeube(1f - k, Menge(70f)); });
            f.Zeichne(0f);
            yield return Lauf(0.3f / tempo, null);
        }

        // ---------- Schlacht ----------

        static GameObject Vorlage(bool haus) => Katalog.Da == null ? null : haus ? (Katalog.Da.haeuser.Length > 0 ? Katalog.Da.haeuser[0] : null) : Katalog.Da.ritter;

        IEnumerator Schlacht(Vector3 feld, Ereignis e, int seite, float tempo, Func<IEnumerator> warteAbwehr)
        {
            bool gegenDrache = e.was == Was.DrachenKampf;
            int team = Mathf.Clamp(e.team, 0, 1);
            int[] an = e.wuerfelAngriff ?? new int[0], ab = e.wuerfelAbwehr ?? new int[0];
            Color licht = KampfLicht[team], gegner = gegenDrache ? DrachenLicht : KampfLicht[1 - team];
            Laeuft = true;
            if (gegenDrache && DrachenBild.Da != null) feld.y = Mathf.Max(feld.y, DrachenBild.Da.krater.y);
            wurzel = new GameObject("Kampf").transform;
            wurzel.SetParent(transform, false);
            buehne = new KampfbildBuehne(wurzel, feld, seite, licht, gegner, true);
            KampfbildBuehne b = buehne;
            BlickNeigung = 30f;
            Schau(0.4f, 7.4f);

            // Figuren: links die Angreifer, rechts die Verteidiger (aus Sicht des Betrachters)
            int zahlAn = Mathf.Clamp(e.anzahl > 0 ? e.anzahl : an.Length, 1, Zahlen.MaxAngreifer);
            zahlAn = Mathf.Max(zahlAn, Mathf.Min(e.verluste, 5));
            Stelle(angreifer, zahlAn, -1.30f, b.rechts, licht);
            if (gegenDrache)
            {
                drache = new DrachenBildKoerper(wurzel, 2.4f, true);
                drache.wurzel.SetPositionAndRotation(b.kreis + b.rechts * 1.45f + b.vor * 0.25f, Quaternion.LookRotation(-b.rechts - b.vor * 0.35f));
                drache.Stelle(Haltung.Wach);
                foreach (Renderer r in drache.bilder) r.enabled = false;
            }
            else
            {
                int zahlAb = bekannteRitter >= 0 ? bekannteRitter : Mathf.Max(e.verluste2, Mathf.Min(3, ab.Length));
                Stelle(verteidiger, Mathf.Min(zahlAb, 5), 1.15f, -b.rechts, gegner);
                if (bekannterBau == Bauwerk.Burg) Kulisse(Katalog.Da != null ? Katalog.Da.burg : null, 2.1f, Mass.Burg * 2.1f, b.rechts * 1.45f + b.vor * 1.55f, gegner);
                else if (bekannterBau == Bauwerk.Dorf) { Kulisse(Vorlage(true), 3f, Mass.Haus * 3f, b.rechts * 0.75f + b.vor * 1.95f, gegner); Kulisse(Vorlage(true), 2.6f, Mass.Haus * 2.6f, b.rechts * 2.0f + b.vor * 1.15f, gegner); }
            }

            // 1. Hologramm auf
            Klang.Spiel(Ton.HoloAuf, 1f, feld);
            Effekt.Ring(feld + Vector3.up * 0.2f, Color.Lerp(licht, gegner, 0.5f), 1.6f, 0.6f / tempo);
            yield return Lauf(0.7f / tempo, k =>
            {
                b.Oeffne(Glatt(k * 1.5f), Glatt(k * 1.4f - 0.4f));
                Zeichne(Mathf.Clamp01(k * 1.7f - 0.7f));
            });
            if (gegenDrache) { drache.Stelle(Haltung.Bruellen); Klang.Spiel(Ton.Bruellen, 0.9f, b.kreis); }

            // 2. Angreifer würfelt
            Schau(0.98f, 7.0f); // Kreis in der Mitte, Tablett im unteren Drittel
            Vector3 zurKamera = (Kamera - Blickpunkt).normalized;
            const float halb = 1.62f;
            float tief = KampfbildBuehne.TablettTief - 0.06f;
            wurfAn = new WuerfelWurf(wurzel, b.tablett - b.rechts * 1.74f, b.rechts, b.tablettVor, b.tablettHoch, halb, tief, an, team, true);
            yield return MitBuehne(wurfAn.Rolle(tempo, licht));
            if (gegenDrache) drache.Stelle(Haltung.Wach);
            yield return MitBuehne(wurfAn.Ordne(tempo, zurKamera));

            // 3. Verteidiger würfelt
            if (ab.Length > 0)
            {
                if (warteAbwehr != null)
                {
                    IEnumerator warte = warteAbwehr();
                    if (warte != null)
                    {
                        Schau(1.75f, 8.2f); // Unten steht die Aufforderung: Tablett darüber heben
                        yield return warte;
                        Schau(0.98f, 7.0f);
                    }
                }
                if (gegenDrache) { drache.Stelle(Haltung.Bruellen); Klang.Spiel(Ton.Grollen, 1f, b.kreis); }
                wurfAb = new WuerfelWurf(wurzel, b.tablett + b.rechts * 1.74f, b.rechts, b.tablettVor, b.tablettHoch, halb, tief, ab, gegenDrache ? Wuerfel.Drache : 1 - team, false);
                yield return MitBuehne(wurfAb.Rolle(tempo, gegner));
                if (gegenDrache) drache.Stelle(Haltung.Wach);
                yield return MitBuehne(wurfAb.Ordne(tempo, zurKamera));
            }

            // 4. Auszählen: Schilde löschen Schwerter, erst die einen, dann die anderen
            yield return Zaehle(wurfAn, wurfAb, licht, gegner, tempo);
            if (wurfAb != null) yield return Zaehle(wurfAb, wurfAn, gegner, licht, tempo);

            // 5. Kampf der Lichtfiguren
            Schau(-0.08f, 5.9f);
            WuerfelWurf w1 = wurfAn, w2 = wurfAb;
            yield return Lauf(0.3f / tempo, k => { b.Oeffne(1f, 1f - k); w1.Groesse(1f - k); w2?.Groesse(1f - k); });
            w1.Weg(); w2?.Weg();
            if (gegenDrache) yield return GegenDrache(e, tempo);
            else yield return Ritterkampf(e, tempo);

            // 6. Hologramm zu
            Klang.Spiel(Ton.HoloZu, 1f, feld);
            yield return Lauf(0.4f / tempo, k => { b.Oeffne(1f - k, 0f); Zeichne(1f - Mathf.Clamp01(k * 1.3f)); });
        }

        /// <summary>Kamera so, dass der Kreis hoehe Einheiten über der Bildmitte liegt.</summary>
        void Schau(float hoehe, float abstand)
        {
            float w = BlickNeigung * Mathf.Deg2Rad;
            Blickpunkt = buehne.kreis - (Vector3.up * Mathf.Cos(w) + buehne.vor * Mathf.Sin(w)) * hoehe;
            BlickAbstand = abstand;
        }

        Vector3 Kamera { get { float w = BlickNeigung * Mathf.Deg2Rad; return Blickpunkt + (Vector3.up * Mathf.Sin(w) - buehne.vor * Mathf.Cos(w)) * BlickAbstand; } }

        void Stelle(List<KampfbildFigur> liste, int zahl, float x, Vector3 blick, Color farbe)
        {
            KampfbildBuehne b = buehne;
            for (int i = 0; i < zahl; i++)
            {
                var f = new KampfbildFigur(wurzel, Vorlage(false), 3.5f, Mass.Ritter * 3.5f, farbe, 300f, 0.35f, false);
                float reihe = i - (zahl - 1) * 0.5f, eng = zahl > 3 ? 0.62f : 0.92f;
                f.platz = b.kreis + b.rechts * (x + reihe * 0.62f) + b.vor * (reihe * eng); // schräge Reihe, damit sich niemand verdeckt
                f.lage = Quaternion.LookRotation(blick);
                f.t.SetPositionAndRotation(f.platz, f.lage);
                f.Zeichne(0f);
                liste.Add(f);
            }
        }

        void Kulisse(GameObject vorlage, float mass, float hoehe, Vector3 versatz, Color farbe)
        {
            var f = new KampfbildFigur(wurzel, vorlage, mass, hoehe, farbe, 170f, 0.25f, true);
            f.t.SetPositionAndRotation(buehne.kreis + versatz, Quaternion.LookRotation(-buehne.rechts));
            f.Zeichne(0f);
            kulisse.Add(f);
        }

        /// <summary>Baut alles Lebende vom Boden her auf (0 bis 1).</summary>
        void Zeichne(float auf)
        {
            foreach (KampfbildFigur f in angreifer) if (!f.gefallen) f.Zeichne(auf);
            foreach (KampfbildFigur f in verteidiger) if (!f.gefallen) f.Zeichne(auf);
            foreach (KampfbildFigur f in kulisse) f.Zeichne(auf);
            if (drache != null) DrachenGlanz(auf, 0f);
        }

        void DrachenGlanz(float auf, float blitz)
        {
            float y = auf >= 0.999f ? 999f : buehne.kreis.y + auf * 3.4f;
            foreach (Renderer r in drache.bilder) { if (r == null) continue; r.enabled = auf > 0.01f; Effekt.Holo(r, Color.Lerp(DrachenLicht, Color.white, blitz * 0.6f), 290f * (1f + blitz * 1.4f), y, -999f, 0.4f, 0.75f, 0.34f); }
        }

        /// <summary>Lässt die Bühne weiter leuchten und die Figuren atmen, während die Würfel laufen.</summary>
        IEnumerator MitBuehne(IEnumerator lauf)
        {
            while (lauf.MoveNext()) { if (buehne != null) buehne.Oeffne(1f, 1f); Atme(angreifer); Atme(verteidiger); yield return lauf.Current; }
        }

        static void Atme(List<KampfbildFigur> liste)
        {
            for (int i = 0; i < liste.Count; i++) if (!liste[i].gefallen) liste[i].t.position = liste[i].platz + Vector3.up * (0.03f + 0.03f * Mathf.Sin(Time.time * 2.6f + i * 1.7f));
        }

        // ---------- Auszählen ----------

        IEnumerator Zaehle(WuerfelWurf schlaeger, WuerfelWurf blocker, Color farbe, Color blockfarbe, float tempo)
        {
            var schwerter = new List<WuerfelStueck>(); var schilde = new List<WuerfelStueck>();
            foreach (WuerfelStueck s in schlaeger.stuecke) if (s.Schwert) schwerter.Add(s);
            if (blocker != null) foreach (WuerfelStueck s in blocker.stuecke) if (s.Schild) schilde.Add(s);
            if (schwerter.Count == 0) yield break;
            // Der nächste Schild hält das nächste Schwert auf, dann kreuzen sich die Strahlen nicht
            yield return Lauf(0.22f / tempo, k => { foreach (WuerfelStueck s in schwerter) s.Leuchte(k, Gold); foreach (WuerfelStueck s in schilde) s.Leuchte(k * 0.8f, blockfarbe); });
            int paare = Mathf.Min(schwerter.Count, schilde.Count);
            for (int i = 0; i < paare; i++)
            {
                WuerfelStueck a = schwerter[i], c = schilde[i];
                Vector3 m = (a.Ort + c.Ort) * 0.5f + Vector3.up * 0.9f;
                var weg = new List<Vector3>();
                for (int q = 0; q <= 12; q++) { float t = q / 12f; weg.Add(Vector3.Lerp(Vector3.Lerp(c.Ort, m, t), Vector3.Lerp(m, a.Ort, t), t) + Vector3.up * 0.1f); }
                Effekt.Strahl(weg, blockfarbe, 0.16f, 0.35f / tempo);
                Effekt.Funken(a.Ort + Vector3.up * 0.35f, blockfarbe, 14, 2.2f, 0.4f);
                Klang.Spiel(Ton.Block, 0.9f, a.Ort);
                yield return Lauf(0.17f / tempo, k => { a.Leuchte(1f - k, Gold); c.Leuchte(0.8f * (1f - k), blockfarbe); a.wurzel.localScale = c.wurzel.localScale = Vector3.one * (1f - 0.14f * k); });
                a.Leuchte(0f, Gold); c.Leuchte(0f, blockfarbe);
            }
            if (schwerter.Count > paare)
            {
                Klang.Spiel(Ton.Treffer, 1f, schwerter[paare].Ort);
                for (int i = paare; i < schwerter.Count; i++) { Effekt.Ring(schwerter[i].Ort + Vector3.down * 0.3f, farbe, 0.75f, 0.5f / tempo); Effekt.Funken(schwerter[i].Ort + Vector3.up * 0.3f, Gold, 12, 1.8f, 0.5f); }
                yield return Lauf(0.36f / tempo, k => { for (int i = paare; i < schwerter.Count; i++) { schwerter[i].Leuchte(1.8f - 0.8f * k, Gold); schwerter[i].wurzel.localScale = Vector3.one * (1f + 0.22f * Mathf.Sin(k * Mathf.PI)); } });
            }
            foreach (WuerfelStueck s in schwerter) { s.Leuchte(0f, Gold); s.wurzel.localScale = Vector3.one; }
            foreach (WuerfelStueck s in schilde) { s.Leuchte(0f, blockfarbe); s.wurzel.localScale = Vector3.one; }
        }

        // ---------- Kampf der Ritter ----------

        IEnumerator Ritterkampf(Ereignis e, float tempo)
        {
            KampfbildBuehne b = buehne;
            Vector3 mitte = b.kreis;
            bool leer = verteidiger.Count == 0;
            // Ansturm
            var zielA = new Vector3[angreifer.Count]; var zielV = new Vector3[verteidiger.Count];
            for (int i = 0; i < angreifer.Count; i++) zielA[i] = leer ? angreifer[i].platz + b.rechts * 1.7f : Treff(i, angreifer.Count, -0.40f);
            for (int i = 0; i < verteidiger.Count; i++) zielV[i] = Treff(i, verteidiger.Count, 0.40f);
            Klang.Spiel(Ton.Marsch, 1f, mitte);
            yield return Lauf((leer ? 0.6f : 0.42f) / tempo, k => { Renne(angreifer, zielA, k); Renne(verteidiger, zielV, k); b.Oeffne(1f, 0f); });

            if (!leer)
            {
                int schlaege = Mathf.Max(2, Mathf.Min(4, e.verluste + e.verluste2 + 1));
                for (int s = 0; s < schlaege; s++)
                {
                    bool links = s % 2 == 0;
                    int paare = Mathf.Max(angreifer.Count, verteidiger.Count);
                    for (int i = 0; i < paare; i++)
                    {
                        Vector3 p = (zielA[i % zielA.Length] + zielV[i % zielV.Length]) * 0.5f + Vector3.up * (0.75f + Random.Range(-0.15f, 0.2f));
                        Effekt.Funken(p, Gold, 12, 2.6f, 0.45f);
                        Hieb(p, links ? 1f : -1f, links ? KampfLicht[Mathf.Clamp(e.team, 0, 1)] : KampfLicht[1 - Mathf.Clamp(e.team, 0, 1)], tempo);
                    }
                    b.Stoss(Gold, 0.9f, 0.18f / tempo);
                    Klang.Spiel(links ? Ton.Treffer : Ton.Block, 0.8f, mitte);
                    yield return Lauf(0.26f / tempo, k => { float w = Mathf.Sin(k * Mathf.PI); Schlage(angreifer, zielA, links ? w : -0.35f * w); Schlage(verteidiger, zielV, links ? -0.35f * w : w); b.Oeffne(1f, 0f); });
                }
            }

            // Verluste
            var tote = new List<KampfbildFigur>();
            for (int i = 0; i < Mathf.Min(e.verluste, angreifer.Count); i++) tote.Add(angreifer[i]);
            for (int i = 0; i < Mathf.Min(e.verluste2, verteidiger.Count); i++) tote.Add(verteidiger[i]);
            yield return Zerfall(tote, tempo);

            // Sieger
            List<KampfbildFigur> sieger = e.gewonnen ? angreifer : Uebrig(verteidiger) > 0 ? verteidiger : null;
            Color jubel = e.gewonnen ? KampfLicht[Mathf.Clamp(e.team, 0, 1)] : KampfLicht[1 - Mathf.Clamp(e.team, 0, 1)];
            if (sieger != null) yield return Jubel(sieger, jubel, tempo);
            else yield return Lauf(0.3f / tempo, k => b.Oeffne(1f, 0f));
        }

        static int Uebrig(List<KampfbildFigur> l) { int n = 0; foreach (KampfbildFigur f in l) if (!f.gefallen) n++; return n; }

        Vector3 Treff(int i, int zahl, float x) => buehne.kreis + buehne.rechts * (x + (i - (zahl - 1) * 0.5f) * 0.55f) + buehne.vor * ((i - (zahl - 1) * 0.5f) * (zahl > 3 ? 0.6f : 0.85f));

        static void Renne(List<KampfbildFigur> liste, Vector3[] ziel, float k)
        {
            float g = k * k * (1.6f - 0.6f * k);
            for (int i = 0; i < liste.Count; i++)
                liste[i].t.SetPositionAndRotation(Vector3.Lerp(liste[i].platz, ziel[i], g) + Vector3.up * (Mathf.Abs(Mathf.Sin(k * 9f + i)) * 0.10f), liste[i].lage * Quaternion.Euler(16f * Mathf.Sin(k * Mathf.PI), 0, Mathf.Sin(k * 9f + i) * 6f));
        }

        /// <summary>wucht 1 = voller Ausfallschritt, unter 0 = zurückgeworfen.</summary>
        static void Schlage(List<KampfbildFigur> liste, Vector3[] ort, float wucht)
        {
            for (int i = 0; i < liste.Count; i++)
            {
                KampfbildFigur f = liste[i];
                f.t.SetPositionAndRotation(ort[i] + f.lage * Vector3.forward * (0.17f * wucht) + Vector3.up * (0.08f * Mathf.Max(0f, wucht)), f.lage * Quaternion.Euler(26f * wucht, -34f * wucht, 0));
                f.Zeichne(1f, Mathf.Max(0f, wucht) * 0.35f);
            }
        }

        /// <summary>Leuchtende Bahn einer Klinge vor der Kamera.</summary>
        void Hieb(Vector3 p, float seite, Color farbe, float tempo)
        {
            Vector3 auf = Vector3.up * 0.72f + buehne.vor * 0.69f;
            var weg = new List<Vector3>();
            float start = Random.Range(0.5f, 1.1f);
            for (int i = 0; i <= 14; i++) { float w = start + i / 14f * 2.1f; weg.Add(p + (buehne.rechts * (Mathf.Cos(w) * seite) + auf * (Mathf.Sin(w) - 0.55f)) * 0.62f); }
            Effekt.Strahl(weg, Color.Lerp(farbe, Color.white, 0.25f), 0.13f, 0.22f / tempo);
        }

        IEnumerator Zerfall(List<KampfbildFigur> tote, float tempo)
        {
            if (tote.Count == 0) yield break;
            Klang.Spiel(Ton.Fallen, 1f, buehne.kreis);
            foreach (KampfbildFigur f in tote) { f.gefallen = true; Effekt.Ring(f.t.position + Vector3.up * 0.05f, new Color(0.5f, 0.55f, 0.6f), 0.6f, 0.5f / tempo); }
            yield return Lauf(0.55f / tempo, k =>
            {
                buehne.Oeffne(1f, 0f);
                foreach (KampfbildFigur f in tote)
                {
                    f.t.rotation = f.lage * Quaternion.Euler(-14f * k, 0, 10f * k);
                    f.Zeichne(1f - k, (1f - k) * 0.5f); f.Zerstaeube(1f - k, Menge(90f));
                }
            });
            foreach (KampfbildFigur f in tote) f.Zeichne(0f);
        }

        /// <summary>Die Übrigen rücken zusammen, springen und recken das Schwert, Licht steigt auf.</summary>
        IEnumerator Jubel(List<KampfbildFigur> liste, Color farbe, float tempo)
        {
            var da = new List<KampfbildFigur>();
            foreach (KampfbildFigur f in liste) if (!f.gefallen) da.Add(f);
            if (da.Count == 0) yield break;
            var von = new Vector3[da.Count];
            for (int i = 0; i < da.Count; i++) von[i] = da[i].t.position;
            Vector3 zuUns = -buehne.vor;
            Effekt.Ring(buehne.kreis + Vector3.up * 0.06f, farbe, 2.3f, 0.8f / tempo);
            buehne.Stoss(farbe, 1.6f, 0.7f / tempo);
            bool glanz = false;
            yield return Lauf(0.75f / tempo, k =>
            {
                buehne.Oeffne(1f, 0f);
                float g = Glatt(k * 2.2f), sprung = Mathf.Sin(Mathf.Clamp01(k * 1.6f - 0.25f) * Mathf.PI);
                for (int i = 0; i < da.Count; i++)
                {
                    da[i].t.SetPositionAndRotation(Vector3.Lerp(von[i], Treff(i, da.Count, 0f) + zuUns * 0.1f, g) + Vector3.up * (0.34f * sprung), Quaternion.Slerp(da[i].lage, Quaternion.LookRotation(zuUns), g * 0.75f) * Quaternion.Euler(-16f * sprung, 0, 0));
                    da[i].Zeichne(1f, sprung * 0.6f);
                    if (k > 0.35f && !glanz) { Effekt.Funken(da[i].t.position + Vector3.up * (da[i].hoehe * 1.05f), Gold, 16, 1.6f, 0.8f); Effekt.Punkt(da[i].t.position + Vector3.up * (da[i].hoehe * 1.05f), Vector3.zero, Color.white, 0.55f, 0.4f); }
                }
                if (k > 0.35f) glanz = true;
            });
        }

        // ---------- Kampf gegen den Drachen ----------

        IEnumerator GegenDrache(Ereignis e, float tempo)
        {
            KampfbildBuehne b = buehne;
            var ziel = new Vector3[angreifer.Count];
            for (int i = 0; i < ziel.Length; i++) ziel[i] = Treff(i, ziel.Length, -1.05f);
            Klang.Spiel(Ton.Marsch, 1f, b.kreis);
            yield return Lauf(0.42f / tempo, k => { Renne(angreifer, ziel, k); b.Oeffne(1f, 0f); });

            // Der Drache faucht, danach fallen die Verluste
            drache.Stelle(Haltung.Feuer);
            Klang.Spiel(Ton.Feuer, 1f, b.kreis);
            var strahl = new EffektFeuerstrahl(wurzel, 0.7f);
            yield return Lauf(0.85f / tempo, k =>
            {
                b.Oeffne(1f, 0f);
                // Der Strahl streicht über die Reihe der Angreifer
                Vector3 z = Vector3.Lerp(ziel[0], ziel[ziel.Length - 1], 0.5f - 0.5f * Mathf.Cos(k * Mathf.PI * 2f)) + Vector3.up * 0.45f;
                strahl.Setze(drache.Maul, z, Mathf.Clamp01(Mathf.Min(k * 8f, (1f - k) * 6f)), 170f * tempo);
                Schlage(angreifer, ziel, -0.3f * Mathf.Sin(k * Mathf.PI));
            });
            strahl.Weg();
            var tote = new List<KampfbildFigur>();
            for (int i = 0; i < Mathf.Min(e.verluste, angreifer.Count); i++) tote.Add(angreifer[i]);
            yield return Zerfall(tote, tempo);

            // Jeder Treffer schlägt Licht aus dem Drachen
            Vector3 brust = b.kreis + b.rechts * 0.75f + Vector3.up * 1.0f;
            drache.Stelle(Haltung.Wach);
            for (int s = 0; s < Mathf.Max(1, e.verluste2); s++)
            {
                bool sitzt = s < e.verluste2;
                Vector3 p = brust + Random.insideUnitSphere * 0.35f;
                Hieb(p - b.rechts * 0.2f, 1f, KampfLicht[Mathf.Clamp(e.team, 0, 1)], tempo);
                Effekt.Funken(p, sitzt ? Gold : DrachenLicht, sitzt ? 40 : 12, sitzt ? 3.4f : 1.8f, 0.6f);
                if (sitzt) { Effekt.Staub(p, 0.4f, DrachenLicht, 26, 1.2f); b.Stoss(Gold, 1.6f, 0.3f / tempo); }
                Klang.Spiel(sitzt ? Ton.Treffer : Ton.Block, 1f, p);
                yield return Lauf(0.32f / tempo, k => { float w = Mathf.Sin(k * Mathf.PI); b.Oeffne(1f, 0f); Lebende(ziel, w); DrachenGlanz(1f, sitzt ? 1f - k : 0f); drache.wurzel.position = b.kreis + b.vor * 0.25f + b.rechts * (1.45f + (sitzt ? 0.12f * w : 0f)); });
            }
            Klang.Spiel(Ton.Bruellen, e.gewonnen ? 0.5f : 1f, b.kreis);
            if (e.gewonnen)
            {
                drache.Stelle(Haltung.Schlaf);
                yield return Jubel(angreifer, KampfLicht[Mathf.Clamp(e.team, 0, 1)], tempo);
            }
            else
            {
                drache.Stelle(Haltung.Bruellen);
                Effekt.Ring(drache.Maul, DrachenLicht, 2f, 0.6f / tempo);
                yield return Lauf(0.6f / tempo, k => b.Oeffne(1f, 0f));
            }
        }

        void Lebende(Vector3[] ziel, float wucht)
        {
            for (int i = 0; i < angreifer.Count; i++)
            {
                KampfbildFigur f = angreifer[i];
                if (f.gefallen) continue;
                f.t.SetPositionAndRotation(ziel[i] + f.lage * Vector3.forward * (0.75f * wucht) + Vector3.up * (0.3f * wucht), f.lage * Quaternion.Euler(24f * wucht, -30f * wucht, 0));
            }
        }

        // ---------- Hilfen ----------

        static float Glatt(float k) { k = Mathf.Clamp01(k); return k * k * (3f - 2f * k); }

        /// <summary>Teilchen je Bild bei dieser Zahl je Sekunde, unabhängig von der Bildrate.</summary>
        static int Menge(float jeSekunde) { float n = jeSekunde * Time.deltaTime; return (int)n + (Random.value < n % 1f ? 1 : 0); }

        /// <summary>Ruft tu mit 0 bis 1 über die Dauer auf, am Ende sicher einmal mit 1.</summary>
        static IEnumerator Lauf(float dauer, Action<float> tu)
        {
            for (float t = 0; t < dauer; t += Time.deltaTime) { tu?.Invoke(t / dauer); yield return null; }
            tu?.Invoke(1f);
        }

        void OnDisable() { Raeume(); }
    }
}
