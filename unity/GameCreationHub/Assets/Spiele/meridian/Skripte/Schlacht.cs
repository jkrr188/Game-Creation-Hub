using System;
using System.Collections;
using System.Collections.Generic;
using Spiele.Meridian.Regeln;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Spiele.Meridian
{
    /// <summary>
    /// Der Film zu einem Kampf: Unten vor der Kamera fallen die Würfel und stellen sich paarweise auf, auf dem Globus schießen die Figuren beider Gebiete aufeinander,
    /// Verluste fallen, sobald ein Paar entschieden ist. Der Ausgang steht vorher fest (Ereignis.wuerfe), hier wird nur gezeigt.
    /// Bahnen: WuerfelBahn, Zeiten und Gewinner je Paar: SchlachtPlan (beides ohne Unity geprüft), Luftangriff: SchlachtLuft.
    /// </summary>
    public sealed class Schlacht : MonoBehaviour
    {
        public static Schlacht Da { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zurueck() { Da = null; }
        void Awake() { Da = this; }
        void OnDestroy() { if (Da == this) Da = null; if (buehne != null) Destroy(buehne.gameObject); }

        public bool Laeuft { get; private set; }
        /// <summary>true = schnell zum Ende springen (Leertaste oder Klick). Gilt für die laufende Schlacht.</summary>
        public bool Abkuerzen { get; set; }

        // Bühne: Würfel hängen an der Kamera, 3 Einheiten davor, im unteren Drittel über der Phasenleiste (untere 100 von 1080 Punkten). Werte gelten für 40 Grad Blickwinkel, Richte passt sie an.
        const float Tiefe = 3f, Hoehe = -0.61f, Kante = 0.19f, Kippen = 45f;
        static readonly Quaternion Schraeg = Quaternion.Euler(-Kippen, 0f, 0f);
        /// <summary>Punkt der Ablage unter der Bildmitte der Bühne und ihre Normale.</summary>
        static readonly Vector3 Ablage = new Vector3(0f, -0.10f, 0.2f), Hoch = Schraeg * Vector3.up;

        Transform buehne;
        MeshRenderer tafel, plusEins, mond;
        GameObject bunker, hauptstadt;
        Wuerfel[] angriff, abwehr;
        SchlachtLuft luft;
        Camera kamera;

        // Laufende Schlacht
        Ereignis e;
        int nummer, verbucht, truppenAn, truppenAb;
        /// <summary>So viele stehen nach den bisher gezeigten Würfen noch.</summary>
        public int TruppenAngriff => Mathf.Max(0, truppenAn);
        public int TruppenAbwehr => Mathf.Max(0, truppenAb);
        float tempo, uebrig, letzteExplosion, letzterTon, schussIn, dunkel;
        bool feuer;
        float[] hellAn, hellAb; // Zielhelligkeit je Würfel nach dem Vergleich
        List<Transform> figurenAn, figurenAb;
        Vector3 obenAn, obenAb;

        // ---------- Aufruf ----------

        /// <summary>
        /// Ganzer Film zu Was.Kampf. s ist schon der Stand danach. Die Figuren des Verteidigers und Angreifers müssen noch so stehen wie vor dem Kampf,
        /// Verluste nimmt Armeen.Falle genau einmal weg. Lässt sich mit yield return oder StartCoroutine abspielen.
        /// </summary>
        public IEnumerator Spiele(Ereignis kampf, Spielstand s, float schnell)
        {
            Raeume();
            if (kampf == null || kampf.wuerfe == null || kampf.wuerfe.Count == 0) yield break;
            int meine = nummer;
            e = kampf;
            tempo = Mathf.Max(0.1f, schnell);
            truppenAn = e.truppenAngriff; truppenAb = e.truppenAbwehr;
            verbucht = 0; uebrig = 0f; schussIn = 0.15f; letzterTon = letzteExplosion = -9f; dunkel = 0f;
            Laeuft = true;
            // Verschachteltes von Hand abspielen: So endet alles sofort, wenn Raeume dazwischenkommt
            var stapel = new Stack<IEnumerator>();
            stapel.Push(Ablauf(s));
            while (stapel.Count > 0)
            {
                IEnumerator oben = stapel.Peek();
                bool weiter = oben.MoveNext();
                if (nummer != meine) yield break;
                if (!weiter) { stapel.Pop(); continue; }
                if (oben.Current is IEnumerator tiefer) { stapel.Push(tiefer); continue; }
                yield return oben.Current;
                if (nummer != meine) yield break;
            }
            Raeume();
        }

        /// <summary>Bricht ab und räumt weg, was die Schlacht gebaut hat. Noch nicht gezeigte Verluste holt danach Armeen.Stelle nach.</summary>
        public void Raeume()
        {
            nummer++;
            feuer = false; Abkuerzen = false;
            figurenAn = figurenAb = null; e = null;
            if (luft != null) luft.Weg();
            Verstecke();
            if (Laeuft && Oberflaeche.Da != null) Oberflaeche.Da.Kampfstand(null, 0, 0, 0);
            Laeuft = false;
        }

        void Verstecke() { if (buehne != null) buehne.gameObject.SetActive(false); }

        // ---------- Ablauf ----------

        IEnumerator Ablauf(Spielstand s)
        {
            List<Wurf> w = e.wuerfe;
            int n = w.Count;
            float[] zeiten = SchlachtPlan.Zeiten(n);
            HoleFiguren();
            Baue();
            if (e.luft)
            {
                if (luft == null) luft = new SchlachtLuft(transform);
                if (luft.Moeglich)
                {
                    luft.Starte(e.von, e.gebiet, e.spieler, e.truppenAngriff - 1);
                    yield return Warte(SchlachtPlan.Anflug, null);
                }
            }
            Oeffne(s);
            feuer = true;
            for (int i = 0; i < n && !Abkuerzen; i++)
                yield return zeiten[i] >= SchlachtPlan.Voll ? Wirf(i, zeiten[i]) : Kippe(i, zeiten[i]);
            feuer = false;
            if (Abkuerzen)
            {
                Abkuerzen = false; // der Rest ist kurz und läuft durch
                if (luft != null) luft.Springe();
                Stelle(n - 1);
                Verbuche(n - 1);
                uebrig = 0f;
            }
            if (e.gewonnen && Erde.Da != null) Effekt.Rauch(Erde.Da.Ort(e.gebiet), obenAb, 0.5f * Erde.Da.Massstab, 1.8f);
            yield return Warte(SchlachtPlan.Ausklang - 0.25f, null);
            yield return Warte(0.25f, k =>
            {
                float g = 1f - k;
                g *= g;
                dunkel = Mathf.Min(dunkel, g);
                ZeigeAlle(angriff, g); ZeigeAlle(abwehr, g);
                Zeichen(g);
                if (luft != null) luft.Schrumpfe(1f - k);
            });
        }

        /// <summary>Wartet dauer Sekunden bei Tempo 1 und ruft bild mit 0 bis 1 auf. Was über das Ende hinausläuft, zählt zum nächsten Abschnitt: So bleiben auch sehr schnelle Würfe im Takt.</summary>
        IEnumerator Warte(float dauer, Action<float> bild)
        {
            float t = uebrig;
            uebrig = 0f;
            while (t < dauer)
            {
                if (Abkuerzen) yield break;
                bild?.Invoke(t / dauer);
                yield return null;
                float dt = Time.deltaTime * tempo;
                t += dt;
                Gefecht(dt);
            }
            bild?.Invoke(1f);
            uebrig = Mathf.Min(t - dauer, 0.25f);
        }

        static float Glatt(float k) { k = Mathf.Clamp01(k); return k * k * (3f - 2f * k); }

        // ---------- Bühne ----------

        void Baue()
        {
            kamera = Camera.main;
            if (kamera == null) return;
            if (buehne == null)
            {
                buehne = new GameObject("Wuerfelbuehne").transform;
                angriff = new[] { new Wuerfel(buehne), new Wuerfel(buehne), new Wuerfel(buehne) };
                abwehr = new[] { new Wuerfel(buehne), new Wuerfel(buehne) };
                hellAn = new float[3]; hellAb = new float[2];
                if (Effekt.SchattenStoff != null)
                {
                    tafel = Effekt.Teil("Tafel", buehne, EffektFormen.Fleck, Effekt.SchattenStoff);
                    tafel.transform.localPosition = new Vector3(0f, -0.1f, 3.2f);
                    tafel.transform.localScale = new Vector3(13f, 6.6f, 1f);
                    plusEins = Effekt.Teil("Plus eins", buehne, EffektFormen.PlusEins, Effekt.ZeichenStoff);
                    mond = Effekt.Teil("Mond", buehne, EffektFormen.Mond, Effekt.ZeichenStoff);
                }
                Katalog k = Katalog.Da;
                bunker = Miniatur(k == null ? null : k.bunker, Mass.Bunker, 0.62f); hauptstadt = Miniatur(k == null ? null : k.hauptstadt, Mass.Hauptstadt, 1.15f);
            }
            buehne.SetParent(kamera.transform, false);
            Richte();
            Verstecke();
        }

        GameObject Miniatur(GameObject vorlage, float hoehe, float gross)
        {
            if (vorlage == null) return null;
            GameObject g = Instantiate(vorlage, buehne, false);
            g.transform.localScale = vorlage.transform.localScale * (gross / hoehe);
            g.transform.localRotation = Schraeg * Quaternion.Euler(0f, 200f, 0f);
            foreach (Renderer r in g.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            g.SetActive(false);
            return g;
        }

        /// <summary>Ort und Größe vor der Kamera. Steht sie nah am Globus, rücken die Würfel heran und werden gleich viel kleiner, damit nichts davor gerät.</summary>
        void Richte()
        {
            if (buehne == null || kamera == null) return;
            float weite = Mathf.Tan(kamera.fieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Tan(20f * Mathf.Deg2Rad), nah = Tiefe;
            if (Erde.Da == null || Erde.Da.Flach < 0.5f) nah = Mathf.Clamp(kamera.transform.position.magnitude - Mass.Radius - 1.3f, 1.4f, Tiefe);
            float g = nah / Tiefe;
            buehne.localPosition = new Vector3(0f, Hoehe * weite, Tiefe) * g;
            buehne.localRotation = Quaternion.identity;
            buehne.localScale = Vector3.one * (Kante * weite * g);
        }

        void Oeffne(Spielstand s)
        {
            if (buehne == null) return;
            Richte();
            foreach (Wuerfel w in angriff) { w.Faerbe(e.spieler); w.Zeige(false); }
            foreach (Wuerfel w in abwehr) { w.Faerbe(e.gegner); w.Zeige(false); }
            bool stadt = s != null && s.gebiete != null && e.gebiet >= 0 && e.gebiet < s.gebiete.Count && s.gebiete[e.gebiet].hauptstadtVon >= 0;
            foreach (GameObject g in new[] { bunker, hauptstadt }) if (g != null) { if (Katalog.Da != null) Katalog.Da.Faerbe(g, e.gegner); g.SetActive(false); }
            zeichenDa = false; mondDa = false; mini = !e.bonus ? null : stadt && hauptstadt != null ? hauptstadt : bunker;
            Zeichen(0f);
            Tafel();
            buehne.gameObject.SetActive(true);
        }

        GameObject mini;
        bool zeichenDa, mondDa;

        /// <summary>„+1“ mit Bunker neben dem ersten Würfel der Verteidigung, Mond neben dem des Angreifers, wenn er den Gleichstand bei Nacht gewinnt.</summary>
        void Zeichen(float g)
        {
            float y = Platz(false, 0).y;
            bool plus = e != null && e.bonus && zeichenDa && g > 0.01f;
            if (mini != null)
            {
                mini.SetActive(plus);
                if (plus) mini.transform.localPosition = new Vector3(3.05f, y - 0.35f, 0f);
            }
            if (plusEins != null)
            {
                plusEins.enabled = plus;
                plusEins.transform.localPosition = new Vector3(2.05f, y, -0.1f);
                plusEins.transform.localScale = Vector3.one * (0.52f * Mathf.Max(0.01f, g));
                Effekt.Tint(plusEins, new Color(Mass.Gold.r, Mass.Gold.g, Mass.Gold.b, 0.55f * g));
            }
            if (mond != null)
            {
                mond.enabled = mondDa && g > 0.01f;
                mond.transform.localPosition = new Vector3(-1.95f, Platz(true, 0).y, -0.1f);
                mond.transform.localScale = Vector3.one * (0.62f * Mathf.Max(0.01f, g));
                Effekt.Tint(mond, new Color(0.62f, 0.76f, 1f, 0.5f * g));
            }
        }

        void Tafel() { if (tafel != null) { tafel.enabled = dunkel > 0.01f; Effekt.Tint(tafel, new Color(0.004f, 0.012f, 0.018f, 0.62f * dunkel)); } }

        /// <summary>Wo Würfel i aufgereiht steht: Paare untereinander, Angreifer links, Verteidiger rechts. Der dritte Würfel des Angreifers bleibt daneben.</summary>
        Vector3 Platz(bool vomAngriff, int i)
        {
            bool zwei = zahlAb > 1 && zahlAn > 1;
            float y = zwei ? 0.70f : 0f;
            if (vomAngriff && i >= Mathf.Min(zahlAn, zahlAb)) return new Vector3(-2.35f - 1.15f * (i - Mathf.Min(zahlAn, zahlAb)), zwei ? -0.70f : 0f, 0.35f);
            if (!vomAngriff && i >= Mathf.Min(zahlAn, zahlAb)) return new Vector3(2.35f + 1.15f * (i - Mathf.Min(zahlAn, zahlAb)), -0.2f, 0.35f);
            return new Vector3(vomAngriff ? -0.86f : 0.86f, i == 0 ? y : -y, 0f);
        }
        int zahlAn, zahlAb;

        /// <summary>Lage eines aufgereihten Würfels: Die Zahl schaut zur Kamera, leicht nach oben gekippt, damit er wie auf der Ablage liegend wirkt.</summary>
        Quaternion Aufgereiht(Vector3 ort, int zahl, Quaternion jetzt)
        {
            Vector3 blick = (buehne.InverseTransformPoint(kamera.transform.position) - ort).normalized;
            blick = (blick + new Vector3(0f, 0.30f, 0f)).normalized;
            return WuerfelBahn.Zeige(zahl, blick, Vector3.ProjectOnPlane(Vector3.up, blick).normalized, jetzt);
        }

        static Vector3 HinterWuerfel => new Vector3(0f, 0.30f, -1f).normalized;

        void ZeigeAlle(Wuerfel[] alle, float g)
        {
            if (alle == null) return;
            foreach (Wuerfel w in alle) if (w.Da) w.Lege(w.ort, w.lage, g, w.ort, HinterWuerfel, g);
        }

        void LateUpdate()
        {
            if (!Laeuft) return;
            Richte();
            float ziel = feuer ? 1f : dunkel;
            dunkel = Mathf.MoveTowards(dunkel, ziel, Time.deltaTime * tempo * 4f);
            Tafel();
        }

        void Update()
        {
            if (Laeuft && luft != null) luft.Laufe(Time.deltaTime * tempo);
        }

        // ---------- Ein Wurf ----------

        void Beginne(Wurf w)
        {
            zahlAn = w.angriff.Length; zahlAb = w.abwehr.Length;
            mondDa = false;
            if (buehne == null) return;
            for (int i = 0; i < 3; i++) { hellAn[i] = 1f; if (i >= zahlAn) angriff[i].Zeige(false); }
            for (int i = 0; i < 2; i++) { hellAb[i] = 1f; if (i >= zahlAb) abwehr[i].Zeige(false); }
            foreach (Wuerfel x in angriff) if (x.Da) x.Leuchte(1f, 0f, Color.black);
            foreach (Wuerfel x in abwehr) if (x.Da) x.Leuchte(1f, 0f, Color.black);
        }

        /// <summary>Richtiger Wurf: fallen, ausrollen, aufreihen, vergleichen.</summary>
        IEnumerator Wirf(int nr, float dauer)
        {
            Wurf w = e.wuerfe[nr];
            Beginne(w);
            Melde(nr);
            zeichenDa = false; Zeichen(0f);
            if (buehne == null) { yield return Warte(dauer * 0.65f, null); Verbuche(nr); yield return Warte(dauer * 0.35f, null); yield break; }

            // Welcher Würfel welche Zahl zeigt, ist gemischt: Sortiert wird erst beim Aufreihen
            foreach (Wuerfel x in angriff) x.Zeige(false);
            foreach (Wuerfel x in abwehr) x.Zeige(false);
            Mische(angriff, zahlAn); Mische(abwehr, zahlAb);
            var zufall = new Zufall((uint)Random.Range(1, int.MaxValue));
            var bahnAn = new WuerfelBahn(Zahlen(w, true), -1, zufall);
            yield return null; // die zweite Rechnung im nächsten Bild, damit nichts ruckelt
            uebrig += Time.deltaTime * tempo;
            var bahnAb = new WuerfelBahn(Zahlen(w, false), 1, zufall);
            const float spaeter = 0.10f;
            float lang = Mathf.Max(bahnAn.Dauer, bahnAb.Dauer + spaeter);
            int tonAn = 0, tonAb = 0;
            Klang.Spiel(Ton.WuerfelRollen, 0.9f);
            yield return Warte(dauer * 0.54f, k =>
            {
                float t = k * lang;
                Rolle(angriff, zahlAn, bahnAn, t, ref tonAn);
                Rolle(abwehr, zahlAb, bahnAb, t - spaeter, ref tonAb);
            });
            if (Abkuerzen) yield break;

            // Aufreihen, wer mehr hat, steht oben
            var von = new Vector3[5]; var vonLage = new Quaternion[5];
            for (int i = 0; i < 5; i++) { Wuerfel x = i < 3 ? angriff[i] : abwehr[i - 3]; von[i] = x.ort; vonLage[i] = x.lage; }
            yield return Warte(dauer * 0.13f, k =>
            {
                float g = Glatt(k);
                for (int i = 0; i < zahlAn; i++) Reihe(angriff[i], true, i, w, von[i], vonLage[i], g);
                for (int i = 0; i < zahlAb; i++) Reihe(abwehr[i], false, i, w, von[3 + i], vonLage[3 + i], g);
                zeichenDa = true; Zeichen(g);
            });
            if (Abkuerzen) yield break;

            // Vergleich: Die Sieger geben gut sichtbar noch einen Schuss ab, der den Verlust bringt
            Vergleiche(w);
            Entscheidung(w, 0.2f / tempo);
            bool offen = true;
            float dazu = 0.2f / (dauer * 0.33f);
            yield return Warte(dauer * 0.33f, k =>
            {
                Glanz(w, Mathf.Clamp01(k * 5f), Mathf.Clamp01(k * 4f - 0.3f), 1f - 0.55f * Glatt((k - 0.45f) * 2f));
                Zeichen(1f);
                if (offen && k >= dazu) { offen = false; Verbuche(nr); }
            });
        }

        /// <summary>Schneller Wurf: Die aufgereihten Würfel kippen an Ort und Stelle auf die neue Zahl.</summary>
        IEnumerator Kippe(int nr, float dauer)
        {
            Wurf w = e.wuerfe[nr];
            Beginne(w);
            zeichenDa = true;
            Vergleiche(w);
            if (buehne == null) { yield return Warte(dauer, null); Verbuche(nr); yield break; }
            var von = new Vector3[5]; var vonLage = new Quaternion[5]; var um = new Vector3[5];
            for (int i = 0; i < 5; i++)
            {
                bool an = i < 3;
                int j = an ? i : i - 3;
                Wuerfel x = an ? angriff[j] : abwehr[j];
                bool war = x.Da;
                if (j < (an ? zahlAn : zahlAb)) x.Zeige(true);
                von[i] = war ? x.ort : Platz(an, j); vonLage[i] = x.lage; um[i] = Random.onUnitSphere;
            }
            if (Time.time - letzterTon > 0.09f) { letzterTon = Time.time; Klang.Spiel(Ton.WuerfelLiegt, Mathf.Lerp(0.45f, 0.8f, dauer)); }
            float teil = nr == e.wuerfe.Count - 1 ? 0.45f : 0.62f;
            bool offen = true;
            yield return Warte(dauer, k =>
            {
                float g = Mathf.Clamp01(k / teil);
                for (int i = 0; i < 5; i++)
                {
                    bool an = i < 3;
                    int j = an ? i : i - 3;
                    if (j >= (an ? zahlAn : zahlAb)) continue;
                    Vector3 ziel = Platz(an, j), p = Vector3.Lerp(von[i], ziel, Glatt(g)) + new Vector3(0f, 0.18f, -0.75f) * (Mathf.Sin(g * Mathf.PI) * Mathf.Clamp01(dauer * 4f));
                    Quaternion q = Quaternion.AngleAxis(360f * Glatt(g), um[i]) * Quaternion.Slerp(vonLage[i], Aufgereiht(ziel, SchlachtPlan.Augen(e, w, an, j), vonLage[i]), Glatt(g));
                    (an ? angriff[j] : abwehr[j]).Lege(p, q, 1f, ziel, HinterWuerfel);
                }
                Zeichen(1f);
                if (g < 1f) return;
                if (offen) { offen = false; Verbuche(nr); }
                Glanz(w, 1f, 1f, 1f);
            });
            if (offen && !Abkuerzen) Verbuche(nr);
        }

        /// <summary>Alles sofort so, wie es nach Wurf nr aussieht.</summary>
        void Stelle(int nr)
        {
            Wurf w = e.wuerfe[nr];
            Beginne(w);
            Vergleiche(w);
            zeichenDa = true;
            if (buehne == null) return;
            dunkel = 1f;
            for (int i = 0; i < zahlAn; i++) { angriff[i].Zeige(true); Vector3 p = Platz(true, i); angriff[i].Lege(p, Aufgereiht(p, SchlachtPlan.Augen(e, w, true, i), angriff[i].lage), 1f, p, HinterWuerfel); }
            for (int i = 0; i < zahlAb; i++) { abwehr[i].Zeige(true); Vector3 p = Platz(false, i); abwehr[i].Lege(p, Aufgereiht(p, SchlachtPlan.Augen(e, w, false, i), abwehr[i].lage), 1f, p, HinterWuerfel); }
            Glanz(w, 1f, 1f, 0.7f);
            Zeichen(1f);
        }

        int[] Zahlen(Wurf w, bool an)
        {
            var z = new int[an ? zahlAn : zahlAb];
            for (int i = 0; i < z.Length; i++) z[i] = SchlachtPlan.Augen(e, w, an, i);
            return z;
        }

        /// <summary>Nur die Plätze der gerade benutzten Würfel tauschen, damit nicht immer der höchste an derselben Stelle liegt.</summary>
        static void Mische(Wuerfel[] alle, int n)
        {
            for (int i = n - 1; i > 0; i--) { int j = Random.Range(0, i + 1); Wuerfel t = alle[i]; alle[i] = alle[j]; alle[j] = t; }
        }

        void Rolle(Wuerfel[] alle, int n, WuerfelBahn b, float t, ref int ton)
        {
            if (t < 0f) return;
            float bild = Mathf.Min(t / WuerfelBahn.Takt, b.bilder - 1.001f);
            int a = Mathf.Max(0, (int)bild);
            for (int i = 0; i < n; i++)
            {
                if (!alle[i].Da) alle[i].Zeige(true);
                alle[i].Lege(Ablage + Schraeg * Vector3.Lerp(b.orte[i][a], b.orte[i][a + 1], bild - a), Schraeg * Quaternion.Slerp(b.lagen[i][a], b.lagen[i][a + 1], bild - a), Mathf.Clamp01(t * 12f + 0.1f), Ablage, Hoch);
            }
            for (; ton < b.toene.Count && b.toene[ton].bild <= bild; ton++)
            {
                if (Time.time - letzterTon < 0.07f) continue;
                letzterTon = Time.time;
                Klang.Spiel(Ton.WuerfelLiegt, 0.25f + 0.65f * b.toene[ton].kraft);
            }
        }

        void Reihe(Wuerfel x, bool an, int i, Wurf w, Vector3 von, Quaternion vonLage, float g)
        {
            Vector3 ziel = Platz(an, i);
            // Jeder hebt verschieden hoch ab, sonst laufen sie beim Tauschen durcheinander hindurch
            Vector3 p = Vector3.Lerp(von, ziel, g) + new Vector3(0f, 0.25f, -1f) * (Mathf.Sin(g * Mathf.PI) * (0.35f + 0.85f * i));
            x.Lege(p, Quaternion.Slerp(vonLage, Aufgereiht(ziel, SchlachtPlan.Augen(e, w, an, i), vonLage), g), 1f, Vector3.Lerp(Ablage, ziel, g), Vector3.Slerp(Hoch, HinterWuerfel, g));
        }

        void Vergleiche(Wurf w)
        {
            int paare = SchlachtPlan.Paare(w);
            if (hellAn == null) return;
            for (int i = 0; i < 3; i++) hellAn[i] = i >= paare ? 0.62f : SchlachtPlan.AngriffGewinnt(e, w, i) ? 2f : 0.42f;
            for (int i = 0; i < 2; i++) hellAb[i] = i >= paare ? 0.62f : SchlachtPlan.AngriffGewinnt(e, w, i) ? 0.42f : 2f;
            mondDa = e.nacht && paare > 0 && w.angriff[0] == w.abwehr[0];
        }

        /// <summary>Sieger (Ziel 2) treten vor und leuchten, Verlierer sinken zurück und werden dunkel. auf und ab laufen von 0 bis 1, schein dimmt das Leuchten.</summary>
        void Glanz(Wurf w, float auf, float ab, float schein)
        {
            for (int k = 0; k < 5; k++)
            {
                bool an = k < 3;
                int i = an ? k : k - 3;
                if (i >= (an ? zahlAn : zahlAb)) continue;
                Wuerfel x = an ? angriff[i] : abwehr[i];
                float ziel = an ? hellAn[i] : hellAb[i];
                bool sieger = ziel > 1f, paar = ziel < 0.5f;
                Vector3 p = Platz(an, i);
                float s = Glatt(sieger ? auf : ab);
                if (sieger) p += new Vector3(an ? 0.10f : -0.10f, 0f, -0.20f) * s; else if (paar) p += new Vector3(an ? -0.10f : 0.10f, -0.05f, 0.55f) * s;
                x.Lege(p, x.lage, sieger ? 1f + 0.07f * s : paar ? 1f - 0.08f * s : 1f, Platz(an, i), HinterWuerfel);
                x.Leuchte(sieger ? 1f + 0.12f * s : Mathf.Lerp(1f, ziel, s), sieger ? s * schein : 0f, Lichtfarbe(an));
            }
        }

        Color Lichtfarbe(bool an) { int s = an ? e.spieler : e.gegner; return s < 0 || s >= Mass.Licht.Length ? Mass.Frei : Mass.Licht[s]; }

        // ---------- Gefecht auf dem Globus ----------

        void HoleFiguren()
        {
            if (Armeen.Da == null || e == null) { figurenAn = figurenAb = null; return; }
            figurenAn = e.luft || e.von < 0 ? null : Armeen.Da.Figuren(e.von);
            figurenAb = e.gebiet < 0 ? null : Armeen.Da.Figuren(e.gebiet);
            if (Erde.Da == null) return;
            if (e.von >= 0) obenAn = Erde.Da.Oben(e.luft ? e.gebiet : e.von);
            if (e.gebiet >= 0) obenAb = Erde.Da.Oben(e.gebiet);
        }

        static float Massstab => Erde.Da == null ? 1f : Erde.Da.Massstab;

        /// <summary>Ein Punkt an einer Figur der Seite. Ohne Figuren die Mitte des Gebiets. schwer = Panzer oder Läufer.</summary>
        bool Waehle(bool vomAngriff, out Vector3 fuss, out float hoch, out bool schwer)
        {
            fuss = default; hoch = 0.17f * Massstab; schwer = false;
            if (Erde.Da == null) return false;
            if (vomAngriff && e.luft && luft != null && luft.Zahl > 0)
            {
                int ab = Random.Range(0, luft.Zahl);
                for (int i = 0; i < luft.Zahl; i++) { Vector3? p = luft.Ort((ab + i) % luft.Zahl); if (p.HasValue) { fuss = p.Value; return true; } }
                return false;
            }
            List<Transform> l = vomAngriff ? figurenAn : figurenAb;
            if (l != null && l.Count > 0)
            {
                int ab = Random.Range(0, l.Count);
                for (int i = 0; i < l.Count; i++)
                {
                    Transform t = l[(ab + i) % l.Count];
                    if (t == null || !t.gameObject.activeInHierarchy) continue;
                    fuss = t.position;
                    string name = t.name;
                    if (name.IndexOf("panzer", StringComparison.OrdinalIgnoreCase) >= 0) { schwer = true; hoch = 0.13f * Massstab; }
                    else if (name.IndexOf("laeufer", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("läufer", StringComparison.OrdinalIgnoreCase) >= 0) { schwer = true; hoch = 0.30f * Massstab; }
                    return true;
                }
            }
            int gebiet = vomAngriff ? (e.luft ? -1 : e.von) : e.gebiet;
            if (gebiet < 0) return false;
            fuss = Erde.Da.Ort(gebiet);
            return true;
        }

        /// <summary>Dauerfeuer während der Würfe: beide Seiten im Wechsel, mehr Figuren schießen öfter.</summary>
        void Gefecht(float dt)
        {
            if (!feuer || e == null) return;
            schussIn -= dt;
            if (schussIn > 0f) return;
            int zahl = (figurenAn == null ? 2 : figurenAn.Count) + (figurenAb == null ? 1 : figurenAb.Count);
            schussIn = Random.Range(0.6f, 1.4f) / Mathf.Clamp(3f + zahl * 0.7f, 4f, 11f);
            Feuere(Random.value < 0.5f, false, 0f);
        }

        void Feuere(bool vomAngriff, bool immerSchwer, float flug)
        {
            if (!Waehle(vomAngriff, out Vector3 von, out float hochVon, out bool schwer) || !Waehle(!vomAngriff, out Vector3 nach, out float hochNach, out _)) return;
            // Schwere Geschütze feuern im Dauerfeuer meist mit dem Maschinengewehr, sonst übertönt der Rauch alles
            schwer = immerSchwer || schwer && Random.value < 0.35f;
            Vector3 obenVon = vomAngriff ? obenAn : obenAb, obenNach = vomAngriff ? obenAb : obenAn, ziel = nach + obenNach * (hochNach * Random.Range(0.3f, 0.9f)) + Random.insideUnitSphere * (0.05f * Massstab), ab = von + obenVon * hochVon;
            ab += Vector3.ProjectOnPlane(ziel - ab, obenVon).normalized * (0.07f * Massstab);
            float weite = Vector3.Distance(ab, ziel);
            Effekt.Schuss(ab, ziel, (obenVon + obenNach).normalized, Lichtfarbe(vomAngriff), flug > 0f ? flug : Mathf.Clamp(weite / (schwer ? 5f : 11f), 0.07f, schwer ? 0.55f : 0.35f) / Mathf.Max(1f, tempo), schwer);
            Klang.Spiel(schwer ? Ton.Kanone : Ton.Schuss, schwer ? 0.55f : Random.Range(0.3f, 0.5f), ab);
        }

        /// <summary>Für jeden Verlust ein sichtbarer Treffer der anderen Seite, der ankommt, wenn die Truppen fallen.</summary>
        void Entscheidung(Wurf w, float flug)
        {
            for (int i = 0; i < w.verlustAbwehr; i++) Feuere(true, true, flug * (0.8f + 0.2f * i));
            for (int i = 0; i < w.verlustAngriff; i++) Feuere(false, true, flug * (0.8f + 0.2f * i));
        }

        /// <summary>Verluste aller Würfe bis nr abziehen, jeder genau einmal, und den Stand über den Würfeln melden.</summary>
        void Verbuche(int nr)
        {
            int an = 0, ab = 0;
            for (; verbucht <= nr && verbucht < e.wuerfe.Count; verbucht++) { an += e.wuerfe[verbucht].verlustAngriff; ab += e.wuerfe[verbucht].verlustAbwehr; }
            if (an == 0 && ab == 0) return;
            truppenAn -= an; truppenAb -= ab;
            Treffer(true, an); Treffer(false, ab);
            Melde(nr);
        }

        void Melde(int nr) { if (Oberflaeche.Da != null) Oberflaeche.Da.Kampfstand(e, nr, Mathf.Max(0, truppenAn), Mathf.Max(0, truppenAb)); }

        void Treffer(bool angreifer, int truppen)
        {
            if (truppen <= 0) return;
            int gebiet = angreifer ? e.von : e.gebiet;
            Vector3 oben = angreifer ? obenAn : obenAb, weg = Vector3.zero;
            // Lange Schlachten: nicht jeder schnelle Wurf bekommt seine eigene Explosion
            bool knall = Time.time - letzteExplosion > 0.11f;
            if (knall && Waehle(angreifer, out Vector3 ort, out float hoch, out bool schwer))
            {
                letzteExplosion = Time.time;
                Effekt.Explosion(ort + oben * (hoch * 0.4f), oben, Mathf.Min(1.5f, (schwer ? 0.95f : 0.7f) + 0.08f * truppen));
                Klang.Spiel(schwer || truppen > 2 ? Ton.Explosion : Ton.Einschlag, 0.75f, ort);
                Klang.Spiel(Ton.Fallen, 0.6f, ort);
            }
            if (Erde.Da != null && e.von >= 0 && e.gebiet >= 0) weg = Vector3.ProjectOnPlane(Erde.Da.Ort(gebiet) - Erde.Da.Ort(angreifer ? e.gebiet : e.von), Erde.Da.Oben(gebiet)).normalized;
            if (Armeen.Da != null && gebiet >= 0) Armeen.Da.Falle(gebiet, truppen, weg);
            if (angreifer && e.luft && luft != null) luft.Falle(truppen);
            HoleFiguren();
        }
    }
}
