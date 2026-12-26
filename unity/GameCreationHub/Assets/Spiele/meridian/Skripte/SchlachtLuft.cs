using UnityEngine;

namespace Spiele.Meridian
{
    /// <summary>Luftangriff: Das Flugzeug kommt im Bogen über die Erde, setzt über dem Ziel Fallschirme ab und zieht weiter. Schlacht ruft Laufe in jedem Bild auf.</summary>
    public sealed class SchlachtLuft
    {
        /// <summary>Sekunden, bis das Flugzeug über dem Ziel ist, Fallzeit und Sekunden, bis es verschwunden ist.</summary>
        const float Ziel = 1.15f, Fall = 0.8f, Fort = 2.6f, HoechstWinkel = 120f;
        const int Meiste = 5;

        readonly Transform wurzel;
        readonly GameObject flieger;
        readonly Mann[] maenner = new Mann[Meiste];
        readonly Material[] schirmStoff = new Material[7];
        int zahl, farbe = -9;
        float uhr, spanne, achsSchwung;
        bool laeuft;
        Vector3 a, b, achse, hoch;
        bool flach;

        sealed class Mann { public Transform t; public GameObject figur; public MeshRenderer schirm; public Vector3 von, nach; public Quaternion dreh; public bool abgesetzt, gelandet, weg; public float ab; }

        public SchlachtLuft(Transform eltern)
        {
            wurzel = new GameObject("Luftangriff").transform;
            wurzel.SetParent(eltern, false);
            Katalog k = Katalog.Da;
            if (k == null) return;
            if (k.flugzeug != null) { flieger = Object.Instantiate(k.flugzeug, wurzel, false); flieger.SetActive(false); }
            for (int i = 0; i < Meiste; i++)
            {
                var m = new Mann { t = new GameObject("Fallschirm").transform };
                m.t.SetParent(wurzel, false);
                if (k.soldat != null) { m.figur = Object.Instantiate(k.soldat, m.t, false); m.figur.transform.localPosition = Vector3.zero; m.figur.transform.localRotation = Quaternion.identity; m.figur.SetActive(true); }
                m.schirm = Effekt.Teil("Schirm", m.t, EffektFormen.Schirm, null);
                m.schirm.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                m.t.gameObject.SetActive(false);
                maenner[i] = m;
            }
        }

        public bool Moeglich => flieger != null;
        public int Zahl => zahl;
        /// <summary>Ort des Soldaten i am Boden, null solange er noch schwebt oder schon gefallen ist.</summary>
        public Vector3? Ort(int i) => i < zahl && maenner[i] != null && maenner[i].gelandet && !maenner[i].weg ? maenner[i].t.position : (Vector3?)null;

        static float Groesse => Erde.Da == null ? 1f : Erde.Da.Massstab;

        public void Starte(int von, int nach, int spieler, int truppen)
        {
            Weg();
            if (Erde.Da == null || Katalog.Da == null) return;
            a = Erde.Da.Ort(von); b = Erde.Da.Ort(nach); hoch = Erde.Da.Oben(nach);
            flach = Erde.Da.Flach > 0.5f;
            uhr = 0f; laeuft = true;
            zahl = Mathf.Clamp(truppen, 3, Meiste);
            if (!flach)
            {
                Vector3 na = a.normalized, nb = b.normalized;
                achse = Vector3.Cross(na, nb);
                achse = achse.sqrMagnitude < 1e-4f ? Vector3.Cross(na, Mathf.Abs(na.y) < 0.9f ? Vector3.up : Vector3.right).normalized : achse.normalized;
                float winkel = Vector3.Angle(na, nb);
                spanne = Mathf.Min(winkel, HoechstWinkel);
                // Weite Wege beginnen näher am Ziel, sonst rast es
                a = Quaternion.AngleAxis(winkel - spanne, achse) * na;
                achsSchwung = Mathf.Max(0.65f * spanne / Ziel, 22f);
            }
            else achsSchwung = Mathf.Max(0.65f * Vector3.Distance(a, b) / Ziel, 2f);
            if (spieler != farbe)
            {
                farbe = spieler;
                if (flieger != null) Katalog.Da.Faerbe(flieger, spieler);
                foreach (Mann m in maenner) { if (m == null) continue; if (m.figur != null) Katalog.Da.Faerbe(m.figur, spieler); m.schirm.sharedMaterial = SchirmStoff(spieler); }
            }
            Vector3 her = Vector3.ProjectOnPlane(a - b, hoch).normalized;
            if (her.sqrMagnitude < 0.5f) her = Vector3.ProjectOnPlane(Vector3.right, hoch).normalized;
            for (int i = 0; i < zahl; i++)
            {
                Mann m = maenner[i];
                if (m == null) { zahl = i; break; }
                // Halbkreis auf der Seite, von der sie kommen, Blick zum Ziel
                Vector3 r = Quaternion.AngleAxis(((i + 0.5f) / zahl - 0.5f) * 200f, hoch) * her, p = b + r * ((0.40f + 0.06f * (i % 2)) * Groesse);
                if (!flach) p = p.normalized * b.magnitude;
                m.nach = p; m.dreh = Quaternion.LookRotation(Vector3.ProjectOnPlane(b - p, hoch).normalized, flach ? hoch : p.normalized);
                m.ab = Ziel - 0.32f + 0.11f * i; m.abgesetzt = m.gelandet = m.weg = false;
            }
            if (flieger != null) flieger.SetActive(true);
            Fliege();
            Klang.Spiel(Ton.Flugzeug, 1f, b);
        }

        /// <summary>Wo ist das Flugzeug zur Zeit t? Auch für die Absprungstelle.</summary>
        Vector3 Bahn(float t, out Vector3 vorn, out Vector3 oben)
        {
            float p = t / Ziel, hoehe = (0.55f + 0.45f * Mathf.Sin(Mathf.Clamp01(p) * Mathf.PI)) * Mathf.Max(0.5f, Groesse), weiter = Mathf.Max(0f, t - Ziel) * achsSchwung;
            float teil = p >= 1f ? 1f : p * (1.35f - 0.35f * p);
            if (flach)
            {
                Vector3 ab = b - a;
                vorn = ab.sqrMagnitude < 1e-4f ? Vector3.right : ab.normalized;
                oben = hoch;
                return Vector3.LerpUnclamped(a, b, teil) + vorn * weiter + hoch * hoehe;
            }
            Vector3 dir = Quaternion.AngleAxis(spanne * teil + weiter, achse) * a;
            vorn = Vector3.Cross(achse, dir); oben = dir;
            return dir * (b.magnitude + hoehe);
        }

        void Fliege()
        {
            if (flieger == null) return;
            Vector3 p = Bahn(uhr, out Vector3 vorn, out Vector3 oben);
            // Leichte Schräglage im Abdrehen
            float quer = Mathf.Clamp01((uhr - Ziel) * 1.4f) * 24f;
            flieger.transform.SetPositionAndRotation(p, Quaternion.LookRotation(vorn, oben) * Quaternion.Euler(-quer * 0.4f, 0f, quer));
            float g = 1.45f * Mathf.Max(0.5f, Groesse) * Mathf.Clamp01(uhr * 5f) * Mathf.Clamp01((Fort - uhr) * 2.5f);
            flieger.transform.localScale = Katalog.Da.flugzeug.transform.localScale * Mathf.Max(0.001f, g);
        }

        public void Laufe(float dt)
        {
            if (!laeuft) return;
            uhr += dt;
            if (flieger != null && flieger.activeSelf) { if (uhr >= Fort) flieger.SetActive(false); else Fliege(); }
            for (int i = 0; i < zahl; i++)
            {
                Mann m = maenner[i];
                if (m.weg || uhr < m.ab) continue;
                if (!m.abgesetzt) { m.abgesetzt = true; m.von = Bahn(m.ab, out _, out Vector3 o) - o * 0.08f; m.t.gameObject.SetActive(true); m.schirm.enabled = true; }
                float k = Mathf.Clamp01((uhr - m.ab) / Fall), g = 0.9f * Groesse, auf = Mathf.Clamp01(k * 4f);
                // Erst schnell, dann am Schirm gebremst; nach vorn getragen und leicht pendelnd
                float f = 1f - (1f - k) * (1f - k), pendel = Mathf.Sin(uhr * 7f + i * 1.7f) * 9f * (1f - k);
                m.t.SetPositionAndRotation(Vector3.Lerp(m.von, m.nach, f), m.dreh * Quaternion.Euler(pendel, 0f, pendel * 0.6f));
                m.t.localScale = Vector3.one * (g * Mathf.Max(0.05f, auf));
                float zu = Mathf.Clamp01((uhr - m.ab - Fall) / 0.25f); // Schirm sinkt am Boden zusammen
                m.schirm.transform.localScale = new Vector3(0.44f * (1f + 0.3f * zu), 0.46f * (1f - 0.97f * zu), 0.44f * (1f + 0.3f * zu));
                if (zu >= 1f) m.schirm.enabled = false;
                if (k >= 1f && !m.gelandet) { m.gelandet = true; Effekt.Rauch(m.nach, hoch, 0.12f * Groesse, 0.6f); Klang.Spiel(Ton.Truppe, 0.5f, m.nach); }
            }
        }

        /// <summary>Alle sofort am Boden (Abkürzen).</summary>
        public void Springe() { if (laeuft && uhr < Fort) Laufe(Fort - uhr); }

        /// <summary>So viele gelandete Soldaten verschwinden, einer bleibt bis zum Schluss.</summary>
        public void Falle(int truppen)
        {
            int da = 0;
            for (int i = 0; i < zahl; i++) if (!maenner[i].weg) da++;
            for (int i = zahl - 1; i >= 0 && truppen > 0 && da > 1; i--)
            {
                Mann m = maenner[i];
                if (m.weg) continue;
                m.weg = true; truppen--; da--;
                m.t.gameObject.SetActive(false);
                Effekt.Rauch(m.t.position, hoch, 0.18f * Groesse, 0.8f);
            }
        }

        /// <summary>Am Ende der Schlacht: 1 = volle Größe, 0 = weg.</summary>
        public void Schrumpfe(float g)
        {
            if (!laeuft) return;
            for (int i = 0; i < zahl; i++) if (!maenner[i].weg) maenner[i].t.localScale = Vector3.one * Mathf.Max(0.001f, 0.9f * Groesse * g);
        }

        public void Weg()
        {
            laeuft = false; zahl = 0;
            if (flieger != null) flieger.SetActive(false);
            foreach (Mann m in maenner) if (m != null && m.t != null) m.t.gameObject.SetActive(false);
        }

        /// <summary>Stoff der Schirme: Lack des Spielers ohne Bilder, matt.</summary>
        Material SchirmStoff(int spieler)
        {
            int n = Mathf.Clamp(spieler, -1, 5) + 1;
            if (schirmStoff[n] != null) return schirmStoff[n];
            Katalog k = Katalog.Da;
            Material vorlage = spieler < 0 ? k.lackFrei : k.lack[n - 1];
            if (vorlage == null) return null;
            var m = new Material(vorlage);
            foreach (string bild in new[] { "_BaseColorMap", "_MainTex" }) if (m.HasProperty(bild)) m.SetTexture(bild, null);
            Color c = Color.Lerp(spieler < 0 ? Mass.Frei : Mass.Karte[n - 1], Color.white, 0.25f);
            c.a = 1f;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            void Zahl(string name, float w) { if (m.HasProperty(name)) m.SetFloat(name, w); }
            Zahl("_Metallic", 0f); Zahl("_Smoothness", 0.25f); Zahl("_NormalScale", 0f); Zahl("_CoatMask", 0f);
            // Mit Maskenbild zählen statt der festen Werte die Grenzen
            Zahl("_SmoothnessRemapMin", 0.2f); Zahl("_SmoothnessRemapMax", 0.3f); Zahl("_MetallicRemapMin", 0f); Zahl("_MetallicRemapMax", 0f); Zahl("_AORemapMin", 1f);
            return schirmStoff[n] = m;
        }
    }
}
