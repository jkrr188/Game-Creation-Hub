using System.Collections.Generic;
using UnityEngine;

namespace Spiele.Inselreiche
{
    public enum Haltung { Schlaf, Wach, Flug, Feuer, Bruellen }

    /// <summary>
    /// Der Körper des Drachen: die Vorlage aus dem Katalog mit ihren Clips (oder über ihre Knochen bewegt), sonst ein eigener Drache aus Netzen.
    /// Wird auch als riesiges Hologramm im Kampf benutzt. <see cref="Lebe"/> jedes Bild aufrufen.
    /// </summary>
    public sealed class DrachenBildKoerper
    {
        public readonly Transform wurzel;
        public readonly List<Renderer> bilder = new List<Renderer>();
        /// <summary>1 = normal schneller Flügelschlag.</summary>
        public float schlag = 1f;
        public Haltung Haltung { get; private set; } = Haltung.Schlaf;

        readonly Transform gestalt;
        readonly Animator film;
        readonly Animation altFilm;
        readonly string[] clips = { "", "", "", "" };
        readonly List<Gelenk> gelenke = new List<Gelenk>();
        readonly Transform maul, hals;
        readonly bool eigener, hatClips;
        readonly float gross;
        float zeit = Random.value * 10f, wach, offen, spreiz, kiefer;

        sealed class Gelenk { public Transform t; public Quaternion ruhe; public string art; public float seite, stufe; }

        public DrachenBildKoerper(Transform eltern, float hoehe, bool hologramm)
        {
            gross = hoehe / Mass.Drache;
            wurzel = new GameObject("Drache").transform;
            wurzel.SetParent(eltern, false);
            GameObject vorlage = Katalog.Da == null ? null : Katalog.Da.drache;
            if (vorlage != null)
            {
                GameObject g = Object.Instantiate(vorlage, wurzel);
                g.name = "Gestalt";
                g.transform.localPosition = Vector3.zero; g.transform.localRotation = Quaternion.identity; g.transform.localScale = vorlage.transform.localScale * gross;
                g.SetActive(true);
                foreach (Collider c in g.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
                gestalt = g.transform;
                film = g.GetComponentInChildren<Animator>(); altFilm = g.GetComponentInChildren<Animation>();
                string[] k = Katalog.Da.drachenClips;
                for (int i = 0; i < 4 && k != null && i < k.Length; i++)
                {
                    string c = k[i];
                    if (string.IsNullOrEmpty(c)) continue;
                    if (film != null && film.runtimeAnimatorController != null && film.HasState(0, Animator.StringToHash(c)) || altFilm != null && altFilm[c] != null) { clips[i] = c; hatClips = true; }
                }
                if (film != null) film.applyRootMotion = false;
                foreach (Transform t in g.GetComponentsInChildren<Transform>(true))
                {
                    string n = t.name.ToLowerInvariant();
                    if (maul == null && (n.Contains("jaw") || n.Contains("mouth") || n.Contains("maul") || n.Contains("kiefer"))) maul = t;
                    if (hals == null && (n.Contains("neck") || n.Contains("hals"))) hals = t;
                    if (hatClips) continue;
                    float seite = n.EndsWith("r") || n.Contains("right") || n.Contains(".r") || n.Contains("_r") ? -1f : 1f;
                    if ((n.Contains("wing") || n.Contains("fluegel")) && t.GetComponent<Renderer>() == null) gelenke.Add(new Gelenk { t = t, ruhe = t.localRotation, art = "wing", seite = seite, stufe = Tiefe(t, "wing", "fluegel") });
                    else if (n.Contains("tail") || n.Contains("schwanz")) gelenke.Add(new Gelenk { t = t, ruhe = t.localRotation, art = "tail", stufe = gelenke.Count });
                }
                if (maul == null) foreach (Transform t in g.GetComponentsInChildren<Transform>(true)) if (t.name.ToLowerInvariant().Contains("head")) { maul = t; break; }
            }
            else
            {
                eigener = true;
                gestalt = new GameObject("Gestalt").transform;
                gestalt.SetParent(wurzel, false);
                gestalt.localScale = Vector3.one * gross;
                Material haut = null, fluegel = null;
                Katalog kat = Katalog.Da;
                if (kat != null)
                {
                    Material vor = kat.teamStoff.Length > 0 ? kat.teamStoff[0] : kat.fels;
                    if (vor != null) { haut = Toene(new Material(vor), new Color(0.30f, 0.045f, 0.03f), 0.55f); fluegel = Toene(new Material(vor), new Color(0.42f, 0.12f, 0.05f), 0.4f); }
                }
                DrachenBildNetz.Baue(gestalt, haut, fluegel, (t, art, seite, stufe) => gelenke.Add(new Gelenk { t = t, ruhe = t.localRotation, art = art, seite = seite, stufe = stufe }), out maul, out hals);
            }
            bilder.AddRange(wurzel.GetComponentsInChildren<Renderer>(true));
            if (hologramm) foreach (Renderer r in bilder) Effekt.MachHolo(r);
            Stelle(Haltung.Schlaf);
        }

        static Material Toene(Material m, Color f, float glanz)
        {
            foreach (string n in new[] { "_BaseColor", "_Color" }) if (m.HasProperty(n)) m.SetColor(n, f);
            if (m.HasProperty("_BaseColorMap")) m.SetTexture("_BaseColorMap", null);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", glanz);
            return m;
        }

        static float Tiefe(Transform t, string a, string b)
        {
            int n = 0;
            for (Transform p = t.parent; p != null; p = p.parent) { string s = p.name.ToLowerInvariant(); if (s.Contains(a) || s.Contains(b)) n++; }
            return n;
        }

        public Transform Hals => hals;
        /// <summary>Lage eines Halsbands: Ort und Richtung des Halses aus zwei Knochen, unabhängig davon, wie deren Achsen liegen.</summary>
        public bool HalsLage(out Vector3 ort, out Quaternion drehung)
        {
            ort = wurzel.position; drehung = wurzel.rotation;
            if (hals == null) return false;
            Transform weiter = null;
            foreach (Transform k in hals) { string n = k.name.ToLowerInvariant(); if (n.Contains("hals") || n.Contains("neck") || n.Contains("kopf") || n.Contains("head")) { weiter = k; break; } }
            if (weiter == null) return false;
            Vector3 v = weiter.position - hals.position;
            if (v.sqrMagnitude < 1e-6f) return false;
            ort = hals.position + v * 0.4f; drehung = Quaternion.LookRotation(v, wurzel.up);
            return true;
        }
        /// <summary>Spitze des Mauls in der Welt; ohne Knochen aus der Größe geschätzt.</summary>
        public Vector3 Maul => maul != null ? (eigener ? maul.position : maul.position + wurzel.forward * (0.30f * gross)) : wurzel.TransformPoint(new Vector3(0, 0.85f, 0.9f) * gross);

        public void Stelle(Haltung h)
        {
            Haltung = h;
            if (!hatClips) return;
            int i = h == Haltung.Schlaf ? 0 : h == Haltung.Feuer ? 2 : h == Haltung.Bruellen ? 3 : 1;
            string c = clips[i];
            if (c == "" && h == Haltung.Wach) c = clips[3];
            if (c == "" && i != 0) c = clips[1];
            if (c == "") return;
            if (film != null && film.runtimeAnimatorController != null) film.CrossFadeInFixedTime(c, 0.25f, 0);
            else if (altFilm != null) altFilm.CrossFade(c, 0.25f);
        }

        /// <summary>Bewegt alles, was kein Clip bewegt: Atmen, Flügel, Hals, Schwanz, Kiefer.</summary>
        public void Lebe(float dt)
        {
            zeit += dt;
            bool flug = Haltung == Haltung.Flug || Haltung == Haltung.Feuer;
            wach = Mathf.MoveTowards(wach, Haltung == Haltung.Schlaf ? 0f : 1f, dt * 1.8f);
            offen = Mathf.MoveTowards(offen, flug ? 1f : 0f, dt * 2.5f);
            spreiz = Mathf.MoveTowards(spreiz, flug || Haltung == Haltung.Bruellen ? 1f : 0f, dt * 2.5f);
            kiefer = Mathf.MoveTowards(kiefer, Haltung == Haltung.Feuer || Haltung == Haltung.Bruellen ? 1f : 0f, dt * 6f);
            if (film != null) film.speed = flug ? schlag : 1f;
            if (altFilm != null) foreach (string c in clips) if (c != "" && altFilm[c] != null) altFilm[c].speed = flug ? schlag : 1f;
            float atem = Mathf.Sin(zeit * (Haltung == Haltung.Schlaf ? 1.5f : 2.6f));
            if (hatClips) return;
            float takt = zeit * 8.5f * schlag, w = Mathf.Sin(takt);
            if (!eigener)
            {
                gestalt.localPosition = Vector3.up * (offen * -w * 0.06f * gross);
                gestalt.localRotation = Quaternion.Euler(Haltung == Haltung.Bruellen ? -14f : Haltung == Haltung.Feuer ? 10f : 0f, 0f, 0f);
                Vector3 s = gestalt.localScale; s.y = s.x * (1f + 0.025f * atem); gestalt.localScale = s;
                foreach (Gelenk g in gelenke)
                    g.t.localRotation = g.art == "wing" ? Quaternion.AngleAxis(g.seite * (w * 32f * offen + spreiz * 10f) * (g.stufe > 0 ? 0.5f : 1f), Quaternion.Inverse(g.t.parent.rotation) * wurzel.forward) * g.ruhe : g.ruhe * Quaternion.Euler(0, Mathf.Sin(zeit * 1.7f - g.stufe * 0.5f) * 7f, 0);
                return;
            }
            gestalt.localPosition = Vector3.up * ((-0.13f * (1f - wach) - offen * w * 0.07f) * gross);
            foreach (Gelenk g in gelenke)
            {
                Quaternion q = Quaternion.identity;
                switch (g.art)
                {
                    case "leib": g.t.localScale = new Vector3(1f + 0.03f * atem, 1f + 0.04f * atem, 1f); q = Quaternion.Euler(Haltung == Haltung.Bruellen ? -16f * wach : 0f, 0, 0); break;
                    case "arm": q = Quaternion.Euler(0, g.seite * Mathf.Lerp(58f, 0f, spreiz), 0) * Quaternion.Euler(0, 0, g.seite * (Mathf.Lerp(20f, 12f, spreiz) + offen * w * 38f + (1f - offen) * spreiz * (22f + 5f * Mathf.Sin(zeit * 9f)))) * Quaternion.Euler(Mathf.Lerp(-52f, 0f, spreiz), 0, 0); g.t.localScale = new Vector3(1f, 1f, Mathf.Lerp(0.55f, 1f, spreiz)); break;
                    case "hand": q = Quaternion.Euler(0, g.seite * Mathf.Lerp(16f, 0f, spreiz), g.seite * (offen * Mathf.Sin(takt - 1.1f) * 30f - (1f - spreiz) * 26f)); g.t.localScale = new Vector3(Mathf.Lerp(0.9f, 1f, spreiz), 1f, Mathf.Lerp(0.42f, 1f, spreiz)); break;
                    case "hals": q = Quaternion.Euler(Mathf.Lerp(20f, Haltung == Haltung.Bruellen ? -30f : Haltung == Haltung.Feuer ? 5f : flug ? 2f : -20f, wach) + atem * 1.5f, Mathf.Lerp(34f, Mathf.Sin(zeit * 0.9f) * (flug ? 2f : 8f), wach), 0); break;
                    case "kopf": q = Quaternion.Euler(Mathf.Lerp(-6f, Haltung == Haltung.Bruellen ? 38f : flug ? 6f : 42f, wach), Mathf.Lerp(20f, 0f, wach), 0); break;
                    case "auge": g.t.localScale = new Vector3(1f, Mathf.Lerp(0.02f, 1f, wach), 1f); break;
                    case "kiefer": q = Quaternion.Euler(kiefer * 34f, 0, 0); break;
                    case "tail": q = Quaternion.Euler(Mathf.Lerp(3f, flug ? 0f : -4f, wach), Mathf.Lerp(-34f, Mathf.Sin(zeit * 2.1f - g.stufe * 0.7f) * 12f, wach), 0); break;
                    case "bein": q = Quaternion.Euler(offen * 58f + (1f - wach) * (g.stufe > 0 ? -38f : 30f), 0, 0); break;
                }
                g.t.localRotation = g.ruhe * q;
            }
        }
    }

    /// <summary>Eigener Drache aus Netzen, etwa 1,5 hoch mit gehobenem Kopf, Blick nach +Z. Jedes Glied ist ein starres Teil an einem Gelenk.</summary>
    static class DrachenBildNetz
    {
        public delegate void Melde(Transform t, string art, float seite, float stufe);

        public static void Baue(Transform eltern, Material haut, Material fluegel, Melde melde, out Transform maul, out Transform hals)
        {
            Transform leib = Gelenk("Leib", eltern, new Vector3(0, 0.34f, 0));
            melde(leib, "leib", 0, 0);
            var n = new EffektNetz();
            n.Schlauch(Weg(new Vector3(0, 0.02f, -0.62f), new Vector3(0, 0.03f, -0.45f), new Vector3(0, 0.02f, -0.15f), new Vector3(0, 0.05f, 0.18f), new Vector3(0, 0.12f, 0.42f), new Vector3(0, 0.17f, 0.56f)),
                Dick(0.10f, 0.11f, 0.19f, 0.20f, 0.25f, 0.26f, 0.27f, 0.29f, 0.19f, 0.21f, 0.11f, 0.12f), 20);
            for (int i = 0; i < 7; i++) Zacke(n, new Vector3(0, 0.23f + (i > 3 ? 0.03f * (i - 3) : 0.01f * i), -0.45f + i * 0.14f), 0.13f);
            Teil("Rumpf", leib, n, haut);

            // Hals aus vier Gliedern, dann Kopf mit Kiefer
            Transform p = leib;
            var ort = new Vector3(0, 0.15f, 0.48f);
            hals = null;
            float[] d = { 0.150f, 0.120f, 0.100f, 0.088f, 0.085f };
            for (int i = 0; i < 4; i++)
            {
                p = Gelenk("Hals" + i, p, ort);
                melde(p, "hals", 0, i);
                if (i == 1) hals = p;
                n = new EffektNetz();
                n.Schlauch(Weg(new Vector3(0, 0, -0.05f), Vector3.zero, new Vector3(0, 0.01f, 0.11f), new Vector3(0, 0, 0.22f), new Vector3(0, 0, 0.26f)), Dick(d[i] * 0.6f, d[i] * 0.6f, d[i], d[i], (d[i] + d[i + 1]) * 0.5f, (d[i] + d[i + 1]) * 0.52f, d[i + 1], d[i + 1], d[i + 1] * 0.5f, d[i + 1] * 0.5f), 14);
                Zacke(n, new Vector3(0, d[i] - 0.02f, 0.03f), 0.09f); Zacke(n, new Vector3(0, d[i] - 0.02f, 0.14f), 0.08f);
                Teil("Glied", p, n, haut);
                ort = new Vector3(0, 0, 0.21f);
            }
            Transform kopf = Gelenk("Kopf", p, ort);
            melde(kopf, "kopf", 0, 0);
            n = new EffektNetz();
            n.Schlauch(Weg(new Vector3(0, 0, -0.06f), new Vector3(0, 0.02f, 0.02f), new Vector3(0, 0.04f, 0.12f), new Vector3(0, 0.02f, 0.24f), new Vector3(0, 0.015f, 0.36f), new Vector3(0, 0.01f, 0.41f)), Dick(0.05f, 0.05f, 0.10f, 0.085f, 0.115f, 0.085f, 0.072f, 0.048f, 0.060f, 0.040f, 0.02f, 0.02f), 14);
            for (int s = -1; s <= 1; s += 2)
            {
                n.Schlauch(Weg(new Vector3(s * 0.06f, 0.08f, 0.02f), new Vector3(s * 0.10f, 0.15f, -0.10f), new Vector3(s * 0.12f, 0.17f, -0.24f), new Vector3(s * 0.11f, 0.22f, -0.36f)), Dick(0.032f, 0.032f, 0.027f, 0.027f, 0.017f, 0.017f, 0.002f, 0.002f), 8);
                n.Schlauch(Weg(new Vector3(s * 0.09f, 0.0f, 0.02f), new Vector3(s * 0.15f, 0.01f, -0.06f), new Vector3(s * 0.18f, 0.02f, -0.16f)), Dick(0.022f, 0.022f, 0.014f, 0.014f, 0.001f, 0.001f), 6);
                Zahn(n, new Vector3(s * 0.040f, -0.02f, 0.34f)); Zahn(n, new Vector3(s * 0.052f, -0.02f, 0.27f)); Zahn(n, new Vector3(s * 0.055f, -0.015f, 0.20f));
            }
            Teil("Schaedel", kopf, n, haut);
            var augen = new EffektNetz();
            for (int s = -1; s <= 1; s += 2) augen.Schlauch(Weg(new Vector3(s * 0.088f, 0.075f, 0.125f), new Vector3(s * 0.093f, 0.077f, 0.15f), new Vector3(s * 0.084f, 0.068f, 0.18f)), Dick(0.002f, 0.002f, 0.017f, 0.014f, 0.002f, 0.002f), 8);
            Transform lid = Gelenk("Lider", kopf, new Vector3(0, 0.07f, 0));
            melde(lid, "auge", 0, 0);
            Renderer a = Teil("Augen", lid, augen, Effekt.HoloStoff);
            a.transform.localPosition = new Vector3(0, -0.07f, 0);
            Effekt.Holo(a, new Color(1f, 0.55f, 0.10f), 1600f, deckung: 1f, zeilen: 0f);
            Transform kiefer = Gelenk("Kiefer", kopf, new Vector3(0, -0.035f, 0.06f));
            melde(kiefer, "kiefer", 0, 0);
            n = new EffektNetz();
            n.Schlauch(Weg(new Vector3(0, 0, -0.04f), new Vector3(0, 0, 0.02f), new Vector3(0, -0.005f, 0.14f), new Vector3(0, 0, 0.27f), new Vector3(0, 0, 0.30f)), Dick(0.03f, 0.02f, 0.085f, 0.035f, 0.058f, 0.026f, 0.042f, 0.02f, 0.01f, 0.01f), 12);
            Teil("Unterkiefer", kiefer, n, haut);
            maul = Gelenk("Maul", kopf, new Vector3(0, -0.01f, 0.38f));

            // Schwanz
            p = leib; ort = new Vector3(0, 0.02f, -0.56f);
            float[] e = { 0.120f, 0.098f, 0.078f, 0.058f, 0.040f, 0.022f, 0.012f };
            for (int i = 0; i < 6; i++)
            {
                p = Gelenk("Schwanz" + i, p, ort);
                melde(p, "tail", 0, i);
                n = new EffektNetz();
                n.Schlauch(Weg(new Vector3(0, 0, -0.27f), new Vector3(0, 0, -0.23f), new Vector3(0, 0, -0.11f), Vector3.zero, new Vector3(0, 0, 0.05f)), Dick(e[i + 1] * 0.6f, e[i + 1] * 0.6f, e[i + 1], e[i + 1], (e[i] + e[i + 1]) * 0.5f, (e[i] + e[i + 1]) * 0.5f, e[i], e[i], e[i] * 0.6f, e[i] * 0.6f), 12);
                Zacke(n, new Vector3(0, e[i] - 0.02f, -0.06f), 0.08f - i * 0.006f); Zacke(n, new Vector3(0, e[i + 1] - 0.01f, -0.18f), 0.075f - i * 0.006f);
                if (i == 5) for (int s = -1; s <= 1; s += 2) { n.Flach(new Vector3(0, 0, -0.18f), new Vector3(s * 0.11f, 0.01f, -0.30f), new Vector3(0, 0, -0.42f), Vector3.up); n.Flach(new Vector3(0, 0, -0.18f), new Vector3(s * 0.11f, 0.01f, -0.30f), new Vector3(0, 0, -0.42f), Vector3.down); }
                Teil("Glied", p, n, haut);
                ort = new Vector3(0, 0, -0.23f);
            }

            for (int s = -1; s <= 1; s += 2)
            {
                // Beine
                for (int v = 0; v < 2; v++)
                {
                    float b = v == 0 ? 1.15f : 0.85f;
                    Transform bein = Gelenk("Bein", leib, new Vector3(s * 0.19f, -0.02f, v == 0 ? -0.30f : 0.30f));
                    melde(bein, "bein", s, v);
                    n = new EffektNetz();
                    n.Schlauch(Weg(new Vector3(0, 0.10f, 0), new Vector3(s * 0.03f, 0, 0.02f), new Vector3(s * 0.05f, -0.13f, 0.06f * b), new Vector3(s * 0.05f, -0.24f, -0.03f), new Vector3(s * 0.05f, -0.30f, 0.0f)), Dick(0.03f, 0.03f, 0.085f * b, 0.11f * b, 0.055f * b, 0.07f * b, 0.035f, 0.042f, 0.035f, 0.035f), 10, Vector3.forward);
                    for (int z = -1; z <= 1; z++) n.Schlauch(Weg(new Vector3(s * 0.05f, -0.295f, -0.02f), new Vector3(s * 0.05f + z * 0.03f, -0.30f, 0.07f), new Vector3(s * 0.05f + z * 0.05f, -0.325f, 0.15f)), Dick(0.028f, 0.024f, 0.02f, 0.02f, 0.002f, 0.002f), 6);
                    Teil("Bein", bein, n, haut);
                }
                // Flügel: Arm und Hand, dazwischen Haut mit durchhängendem Rand
                Transform arm = Gelenk("Fluegel", leib, new Vector3(s * 0.13f, 0.24f, 0.24f));
                melde(arm, "arm", s, 0);
                n = new EffektNetz();
                n.Schlauch(Weg(Vector3.zero, new Vector3(s * 0.25f, 0.04f, 0.05f), new Vector3(s * 0.55f, 0.02f, 0.10f)), Dick(0.050f, 0.050f, 0.036f, 0.036f, 0.030f, 0.030f), 8);
                Teil("Armknochen", arm, n, haut);
                n = new EffektNetz();
                Haut(n, Vector3.zero, new Vector3(s * 0.02f, -0.02f, -0.50f), new Vector3(s * 0.55f, 0.02f, 0.10f), new Vector3(s * 0.62f, -0.02f, -0.62f), 0.10f);
                Teil("Armhaut", arm, n, fluegel);
                Transform hand = Gelenk("Hand", arm, new Vector3(s * 0.55f, 0.02f, 0.10f));
                melde(hand, "hand", s, 1);
                n = new EffektNetz(); var h = new EffektNetz();
                Vector3[] spitzen = { new Vector3(s * 0.95f, 0, 0.02f), new Vector3(s * 0.78f, -0.01f, -0.40f), new Vector3(s * 0.46f, -0.02f, -0.66f), new Vector3(s * 0.07f, -0.04f, -0.72f) };
                foreach (Vector3 sp in spitzen) n.Schlauch(Weg(Vector3.zero, sp * 0.5f + Vector3.up * 0.025f, sp), Dick(0.026f, 0.026f, 0.016f, 0.016f, 0.002f, 0.002f), 6);
                n.Schlauch(Weg(Vector3.zero, new Vector3(s * 0.01f, 0.05f, 0.09f), new Vector3(0, 0.05f, 0.16f)), Dick(0.024f, 0.024f, 0.014f, 0.014f, 0.001f, 0.001f), 6);
                for (int i = 0; i < 3; i++) Haut(h, Vector3.zero, spitzen[i], Vector3.zero, spitzen[i + 1], 0.13f);
                Teil("Finger", hand, n, haut); Teil("Handhaut", hand, h, fluegel);
            }
        }

        static Transform Gelenk(string name, Transform eltern, Vector3 ort)
        {
            Transform t = new GameObject(name).transform;
            t.SetParent(eltern, false);
            t.localPosition = ort;
            return t;
        }

        static Renderer Teil(string name, Transform eltern, EffektNetz n, Material m) => Effekt.Teil(name, eltern, n.Fertig(name), m, true);

        static Vector3[] Weg(params Vector3[] p) => p;
        static Vector2[] Dick(params float[] z) { var d = new Vector2[z.Length / 2]; for (int i = 0; i < d.Length; i++) d[i] = new Vector2(z[i * 2], z[i * 2 + 1]); return d; }

        static void Zacke(EffektNetz n, Vector3 fuss, float hoch)
        {
            Vector3 spitze = fuss + new Vector3(0, hoch, -hoch * 0.55f), v = fuss + new Vector3(0, 0, hoch * 0.55f), h = fuss + new Vector3(0, 0, -hoch * 0.45f);
            for (int s = -1; s <= 1; s += 2) { Vector3 q = fuss + new Vector3(s * hoch * 0.22f, -0.01f, 0); n.Flach(v, q, spitze, Vector3.right * s + Vector3.forward * 0.2f); n.Flach(q, h, spitze, Vector3.right * s); }
        }

        static void Zahn(EffektNetz n, Vector3 p) => n.Schlauch(Weg(p, p + new Vector3(0, -0.045f, 0.004f)), Dick(0.010f, 0.010f, 0.001f, 0.001f), 5, Vector3.forward);

        /// <summary>Flügelhaut zwischen den Strahlen a-b und c-d, zum Rand hin eingebuchtet, beide Seiten.</summary>
        static void Haut(EffektNetz n, Vector3 a, Vector3 b, Vector3 c, Vector3 d, float bucht)
        {
            const int m = 7;
            for (int seite = 0; seite < 2; seite++)
            {
                Vector3 oben = seite == 0 ? Vector3.up : Vector3.down;
                var q = new int[m + 1, m + 1];
                for (int i = 0; i <= m; i++)
                    for (int k = 0; k <= m; k++)
                    {
                        float u = i / (float)m, v = k / (float)m, bogen = Mathf.Sin(v * Mathf.PI);
                        Vector3 p = Vector3.Lerp(Vector3.Lerp(a, b, u), Vector3.Lerp(c, d, u), v);
                        Vector3 innen = Vector3.Lerp(Vector3.Lerp(a, b, 0.4f), Vector3.Lerp(c, d, 0.4f), v);
                        p = Vector3.Lerp(p, innen, bogen * bucht * 2f * u * u) + Vector3.down * (bogen * u * 0.03f) + oben * 0.002f;
                        q[i, k] = n.Punkt(p, oben, new Vector2(u, v), Color.white);
                    }
                bool dreh = Vector3.Dot(Vector3.Cross(b - a + (d - c), (c - a) + (d - b)), oben) < 0f;
                for (int i = 0; i < m; i++)
                    for (int k = 0; k < m; k++)
                        if (dreh) n.Viereck(q[i, k], q[i, k + 1], q[i + 1, k + 1], q[i + 1, k]); else n.Viereck(q[i, k], q[i + 1, k], q[i + 1, k + 1], q[i, k + 1]);
            }
        }
    }
}
