using System.Collections;
using System.Collections.Generic;
using Spiele.Inselreiche.Regeln;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Spiele.Inselreiche
{
    /// <summary>
    /// Ein Wurf mit mehreren Würfeln und feststehendem Ergebnis: Die Bahn rechnet eine eigene Physikwelt vorab aus, danach wird nur noch das Bild im Körper gedreht
    /// und die Bahn abgespielt. Alle Orte in einem Kasten um mitte, rechts/vor aus Sicht des Betrachters.
    /// </summary>
    public sealed class WuerfelWurf
    {
        public readonly List<WuerfelStueck> stuecke = new List<WuerfelStueck>();
        readonly Transform wurzel;
        readonly Vector3 mitte, rechts, vor, hoch;
        readonly float halbBreit, halbTief;
        readonly Color licht;
        int schritte;
        static Mesh scheinNetz;

        const float Takt = 1f / 60f;
        static Scene welt;
        static readonly List<GameObject> waende = new List<GameObject>();

        /// <summary>hoch = Normale der Wurffläche (sie darf zum Betrachter geneigt sein), vor liegt darin. vonLinks: Der Wurf kommt von links herein, sonst von rechts.</summary>
        public WuerfelWurf(Transform eltern, Vector3 mitte, Vector3 rechts, Vector3 vor, Vector3 hoch, float halbBreit, float halbTief, int[] seiten, int art, bool vonLinks)
        {
            this.mitte = mitte; this.rechts = rechts; this.vor = vor; this.hoch = hoch; this.halbBreit = halbBreit; this.halbTief = halbTief;
            wurzel = new GameObject("Wurf").transform;
            wurzel.SetParent(eltern, false);
            foreach (int s in seiten) stuecke.Add(Wuerfel.Neu(wurzel, art, (Seite)Mathf.Clamp(s, 0, 2)));
        if (scheinNetz == null) scheinNetz = Fleck();
            foreach (WuerfelStueck w in stuecke)
            {
                w.wurzel.gameObject.SetActive(false);
                if (Effekt.BandStoff == null) continue;
                w.schein = Effekt.Teil("Schein", wurzel, scheinNetz, Effekt.BandStoff);
                w.schein.gameObject.SetActive(false);
            }
            licht = art == Wuerfel.Drache ? new Color(1f, 0.35f, 0.08f) : Mass.TeamLicht[art];
            if (stuecke.Count > 0) Rechne(vonLinks);
        }

        // ---------- Vorausrechnen ----------

        /// <summary>Rechnet im eigenen Raum (x = rechts, z = vor, Boden y = 0) und legt die Bahn in Weltkoordinaten ab.</summary>
        void Rechne(bool vonLinks)
        {
            if (!welt.IsValid() || !welt.isLoaded) { welt = SceneManager.CreateScene("Wuerfelprobe", new CreateSceneParameters(LocalPhysicsMode.Physics3D)); waende.Clear(); }
            PhysicsScene physik = welt.GetPhysicsScene();
            foreach (GameObject g in waende) if (g != null) Object.DestroyImmediate(g);
            waende.Clear();
            Wand(new Vector3(0, -0.5f, 0), new Vector3(40, 1, 40), 0.35f, 0.55f);
            Wand(new Vector3(-halbBreit - 0.5f, 5, 0), new Vector3(1, 14, 40), 0.35f, 0.1f); Wand(new Vector3(halbBreit + 0.5f, 5, 0), new Vector3(1, 14, 40), 0.35f, 0.1f);
            Wand(new Vector3(0, 5, -halbTief - 0.5f), new Vector3(40, 14, 1), 0.35f, 0.1f); Wand(new Vector3(0, 5, halbTief + 0.5f), new Vector3(40, 14, 1), 0.35f, 0.1f);

            int n = stuecke.Count;
            Quaternion inWelt = Quaternion.LookRotation(vor, hoch);
            var koerper = new Rigidbody[n];
            for (int i = 0; i < n; i++)
            {
                var g = new GameObject("Probe" + i);
                SceneManager.MoveGameObjectToScene(g, welt);
                var k = g.AddComponent<BoxCollider>();
                k.size = Vector3.one * Wuerfel.Kante;
                var m = k.material; m.bounciness = 0.32f; m.dynamicFriction = 0.42f; m.staticFriction = 0.5f;
                koerper[i] = g.AddComponent<Rigidbody>();
                koerper[i].useGravity = false; koerper[i].maxAngularVelocity = 40f; koerper[i].collisionDetectionMode = CollisionDetectionMode.Continuous; koerper[i].sleepThreshold = 0f;
            }
            bool gut = false;
            for (int versuch = 0; versuch < 40 && !gut; versuch++) gut = Versuche(physik, koerper, inWelt, vonLinks ? 1f : -1f);
            for (int i = 0; i < n; i++)
            {
                WuerfelStueck s = stuecke[i];
                Quaternion ende = s.lagen[schritte - 1];
                Vector3 oben = Vector3.up;
                float best = -2f;
                foreach (Vector3 f in Wuerfel.Flaeche) { float d = Vector3.Dot(ende * f, Vector3.up); if (d > best) { best = d; oben = f; } }
                s.bild.localRotation = Wuerfel.Drehe(s.seite, oben, out s.flaeche);
                Object.DestroyImmediate(koerper[i].gameObject);
            }
        }

        bool Versuche(PhysicsScene physik, Rigidbody[] k, Quaternion inWelt, float vonLinks)
        {
            int n = k.Length;
            var orte = new List<Vector3>[n];
            var lagen = new List<Quaternion>[n];
            for (int i = 0; i < n; i++)
            {
                orte[i] = new List<Vector3>(); lagen[i] = new List<Quaternion>();
                k[i].isKinematic = true; // löscht den Schwung vom letzten Versuch
                Transform t = k[i].transform;
                int lage = i / 4;
                t.SetPositionAndRotation(new Vector3(-vonLinks * (halbBreit - 0.55f - 1.0f * (i % 2)), 1.0f + 0.98f * lage + 0.1f * (i % 2), (i / 2 % 2 == 0 ? -0.5f : 0.5f) * Mathf.Min(1f, (halbTief - 0.45f) * 2f)), Random.rotation);
                k[i].isKinematic = false;
            }
            Physics.SyncTransforms();
            for (int i = 0; i < n; i++)
            {
                k[i].AddForce(new Vector3(vonLinks * Random.Range(3.5f, 6.5f), Random.Range(-1f, 1.2f), Random.Range(-1.6f, 1.6f)), ForceMode.VelocityChange);
                k[i].AddTorque(new Vector3(Random.Range(-9f, 9f), Random.Range(-7f, 7f), -vonLinks * Random.Range(7f, 16f)), ForceMode.VelocityChange);
            }
            int ruhig = 0;
            for (int s = 0; s < 210 && ruhig < 10; s++)
            {
                for (int i = 0; i < n; i++) k[i].AddForce(Vector3.down * 26f, ForceMode.Acceleration); // Größe 10:1, deshalb mehr als echte Schwere
                physik.Simulate(Takt);
                bool still = true;
                for (int i = 0; i < n; i++)
                {
                    Vector3 p = k[i].transform.position;
                    Quaternion q = k[i].transform.rotation;
                    if (orte[i].Count > 0 && ((p - orte[i][orte[i].Count - 1]).sqrMagnitude > 2e-6f || Quaternion.Angle(q, lagen[i][lagen[i].Count - 1]) > 0.25f)) still = false;
                    orte[i].Add(p); lagen[i].Add(q);
                }
                ruhig = still && s > 5 ? ruhig + 1 : 0;
            }
            schritte = orte[0].Count;
            bool gut = ruhig >= 10;
            for (int i = 0; i < n; i++)
            {
                Vector3 p = orte[i][schritte - 1];
                float gerade = 0f;
                foreach (Vector3 f in Wuerfel.Flaeche) gerade = Mathf.Max(gerade, Vector3.Dot(lagen[i][schritte - 1] * f, Vector3.up));
                if (gerade < 0.995f || p.y > Wuerfel.Kante * 0.5f + 0.04f || p.y < Wuerfel.Kante * 0.5f - 0.05f || Mathf.Abs(p.x) > halbBreit || Mathf.Abs(p.z) > halbTief) gut = false;
                stuecke[i].orte = new Vector3[schritte]; stuecke[i].lagen = new Quaternion[schritte];
                for (int s = 0; s < schritte; s++) { stuecke[i].orte[s] = mitte + inWelt * orte[i][s]; stuecke[i].lagen[s] = inWelt * lagen[i][s]; }
            }
            return gut;
        }

        static void Wand(Vector3 ort, Vector3 groesse, float reibung, float sprung)
        {
            var g = new GameObject("Wand");
            SceneManager.MoveGameObjectToScene(g, welt);
            g.transform.position = ort;
            var k = g.AddComponent<BoxCollider>();
            k.size = groesse;
            var m = k.material; m.dynamicFriction = reibung; m.staticFriction = reibung; m.bounciness = sprung;
            waende.Add(g);
        }

        // ---------- Abspielen ----------

        static Mesh Fleck()
        {
            var n = new EffektNetz();
            int a = n.Punkt(new Vector3(-0.5f, 0, -0.5f), Vector3.up, Vector2.zero, Color.white);
            n.Punkt(new Vector3(-0.5f, 0, 0.5f), Vector3.up, Vector2.up, Color.white); n.Punkt(new Vector3(0.5f, 0, 0.5f), Vector3.up, Vector2.one, Color.white); n.Punkt(new Vector3(0.5f, 0, -0.5f), Vector3.up, Vector2.right, Color.white);
            n.Viereck(a, a + 1, a + 2, a + 3);
            return n.Fertig("Fleck");
        }

        /// <summary>Lichtfleck unter jedem Würfel: Je tiefer der Würfel, desto heller, das ersetzt den Schatten auf dem Lichttablett.</summary>
        void Scheine()
        {
            foreach (WuerfelStueck s in stuecke)
            {
                if (s.schein == null) continue;
                float h = Mathf.Max(0f, Vector3.Dot(s.Ort - mitte, hoch) - Wuerfel.Kante * 0.5f);
                s.schein.gameObject.SetActive(true);
                s.schein.transform.SetPositionAndRotation(s.Ort - hoch * (h + Wuerfel.Kante * 0.5f - 0.02f), Quaternion.LookRotation(vor, hoch));
                s.schein.transform.localScale = Vector3.one * (1.25f + h * 0.7f);
                Effekt.Tint(s.schein, new Color(licht.r, licht.g, licht.b, 0.13f / (1f + h * 2.5f)));
            }
        }

        /// <summary>Spielt die Bahn ab, mit Funken und Ton bei harten Aufschlägen.</summary>
        public IEnumerator Rolle(float tempo, Color funken)
        {
            if (stuecke.Count == 0) yield break;
            foreach (WuerfelStueck s in stuecke) s.wurzel.gameObject.SetActive(true);
            Klang.Spiel(Ton.WuerfelRollen, 1f, mitte);
            float laenge = (schritte - 1) * Takt, schnell = Mathf.Max(0.1f, tempo) * Mathf.Max(1f, laenge / 1.7f), letzterTon = -1f;
            int zuvor = 1;
            for (float t = 0; t < laenge; t += Time.deltaTime * schnell)
            {
                float k = t / Takt;
                int a = Mathf.Min((int)k, schritte - 2);
                foreach (WuerfelStueck s in stuecke) s.wurzel.SetPositionAndRotation(Vector3.Lerp(s.orte[a], s.orte[a + 1], k - a), Quaternion.Slerp(s.lagen[a], s.lagen[a + 1], k - a));
                Scheine();
                for (int i = Mathf.Max(1, zuvor); i <= a; i++)
                    foreach (WuerfelStueck s in stuecke)
                    {
                        float ein = s.orte[i].y - s.orte[i - 1].y, aus = s.orte[i + 1].y - s.orte[i].y;
                        if (ein > -0.035f || aus < ein + 0.045f) continue; // Aufschlag: fällt schnell, danach nicht mehr
                        Effekt.Funken(s.orte[i] - hoch * 0.28f, funken, 5, 1.8f, 0.35f);
                        if (t - letzterTon > 0.09f) { letzterTon = t; Klang.Spiel(Ton.WuerfelLiegt, Mathf.Clamp01(-ein * 5f), s.orte[i]); }
                    }
                zuvor = Mathf.Max(zuvor, a + 1);
                yield return null;
            }
            foreach (WuerfelStueck s in stuecke) s.wurzel.SetPositionAndRotation(s.orte[schritte - 1], s.lagen[schritte - 1]);
            Klang.Spiel(Ton.WuerfelLiegt, 0.8f, mitte);
        }

        /// <summary>Hebt die Würfel an und reiht sie so auf, dass die gewürfelten Zeichen in Richtung blick (zur Kamera) schauen.</summary>
        public IEnumerator Ordne(float tempo, Vector3 blick)
        {
            int n = stuecke.Count;
            if (n == 0) yield break;
            int jeReihe = n <= 4 ? n : (n + 1) / 2, reihen = (n + jeReihe - 1) / jeReihe;
            var von = new Vector3[n]; var nach = new Vector3[n];
            var vonQ = new Quaternion[n]; var nachQ = new Quaternion[n];
            // Wer links liegt, bleibt links, damit sich keine Bahnen kreuzen
            stuecke.Sort((x, y) => Vector3.Dot(x.Ort - y.Ort, rechts).CompareTo(0f));
            float abstand = Mathf.Min(0.92f, (halbBreit * 2f + 0.15f) / Mathf.Max(1, jeReihe));
            for (int i = 0; i < n; i++)
            {
                int reihe = i % reihen, spalte = i / reihen, inReihe = Mathf.CeilToInt((n - reihe) / (float)reihen);
                nach[i] = mitte + rechts * ((spalte - (inReihe - 1) * 0.5f) * abstand) + vor * (reihen == 1 ? -0.22f : 0.24f - reihe * 0.86f) + hoch * 0.5f;
                von[i] = stuecke[i].Ort; vonQ[i] = stuecke[i].wurzel.rotation;
                nachQ[i] = stuecke[i].Zeige(blick, Vector3.ProjectOnPlane(vor, blick).normalized);
            }
            float dauer = 0.42f / Mathf.Max(0.1f, tempo);
            for (float t = 0; ; t += Time.deltaTime)
            {
                float k = Mathf.Clamp01(t / dauer), g = k * k * (3 - 2 * k);
                for (int i = 0; i < n; i++) stuecke[i].wurzel.SetPositionAndRotation(Vector3.Lerp(von[i], nach[i], g) + Vector3.up * (Mathf.Sin(g * Mathf.PI) * 0.25f), Quaternion.Slerp(vonQ[i], nachQ[i], g));
                Scheine();
                if (k >= 1f) break;
                yield return null;
            }
        }

        /// <summary>0 = weg, 1 = volle Größe.</summary>
        public void Groesse(float g)
        {
            foreach (WuerfelStueck s in stuecke)
            {
                if (s.wurzel != null) s.wurzel.localScale = Vector3.one * Mathf.Max(0.001f, g);
                if (s.schein != null) s.schein.enabled = g > 0.5f;
            }
        }

        public void Weg() { if (wurzel != null) Object.Destroy(wurzel.gameObject); }
    }
}
