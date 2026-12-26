using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
using Random = UnityEngine.Random;

namespace Spiele.Meridian
{
    /// <summary>
    /// Schüsse, Explosionen, Rauch, Vulkan und Feuerwerk in Miniatur. Fünf gemeinsame Teilchensysteme, ein Vorrat an Leuchtspuren und vier kurze Lichter,
    /// alles entsteht beim ersten Aufruf und wird wiederverwendet. Die Schwere zieht zur Erdmitte (auf der flachen Karte: in die Karte), das rechnet Update selbst.
    /// Material: Katalog.funken oder Resources/Meridian/Funken. Fehlt der Shader, passiert nichts.
    /// </summary>
    public sealed class Effekt : MonoBehaviour
    {
        static Effekt da;
        static MaterialPropertyBlock block;
        static readonly int IdFarbe = Shader.PropertyToID("_Farbe");

        const int Lampen = 4, Spuren = 48;
        static readonly Color Glut = new Color(1f, 0.42f, 0.10f), Warm = new Color(1f, 0.80f, 0.52f);

        Material punktStoff, rauchStoff, feuerStoff, splitterStoff, spurStoff, zeichenStoff, schattenStoff;
        ParticleSystem striche, punkte, rauch, feuer, splitter;
        ParticleSystem.Particle[] puffer;
        readonly List<Geschoss> geschosse = new List<Geschoss>();
        readonly List<Ausbruch> ausbrueche = new List<Ausbruch>();
        readonly Lampe[] lampen = new Lampe[Lampen];
        Transform auge;

        sealed class Geschoss
        {
            public MeshRenderer spur, schein;
            public bool an, schwer, rakete;
            public Vector3 von, nach, oben;
            public float bogen, alter, dauer, lang, gequalmt;
            public Color farbe;
        }
        sealed class Ausbruch { public Vector3 ort, oben; public float alter, dauer, lava, asche, glut; public bool an; }
        struct Lampe { public Light licht; public float alter, dauer, candela; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zurueck() { da = null; block = null; }

        static Effekt Da
        {
            get
            {
                if (da != null) return da;
                da = new GameObject("Effekte").AddComponent<Effekt>();
                da.Richte();
                return da;
            }
        }

        void OnDestroy() { if (da == this) da = null; }

        // ---------- Einrichten ----------

        void Richte()
        {
            Katalog k = Katalog.Da;
            Shader s = k != null && k.funken != null ? k.funken.shader : Resources.Load<Shader>("Meridian/Funken");
            if (s != null)
            {
                punktStoff = Stoff(s, 900f, 0.02f); spurStoff = Stoff(s, 800f, 0.02f); zeichenStoff = Stoff(s, 190f, 0.002f);
                feuerStoff = Stoff(s, 900f, 0.05f, zacken: 1f); rauchStoff = Stoff(s, 46f, 0.10f, rauchig: 1f);
                splitterStoff = Stoff(s, 60f, 0.005f, fleck: 1f, kern: 1f); schattenStoff = Stoff(s, 1f, 0.01f, fleck: 1f, kern: 0f);
                striche = System("Funken", striche: true, punktStoff, 900); punkte = System("Lichtpunkte", false, punktStoff, 700);
                feuer = System("Feuer", false, feuerStoff, 500); rauch = System("Rauch", false, rauchStoff, 500); splitter = System("Splitter", true, splitterStoff, 200);
                puffer = new ParticleSystem.Particle[900];
            }
            for (int i = 0; i < Lampen; i++) lampen[i].licht = NeueLampe();
        }

        static Material Stoff(Shader s, float nits, float weich, float rauchig = 0f, float zacken = 0f, float fleck = 0f, float kern = 0.5f)
        {
            var m = new Material(s);
            m.SetFloat("_Nits", nits); m.SetFloat("_Weich", weich); m.SetFloat("_Rauch", rauchig); m.SetFloat("_Zacken", zacken); m.SetFloat("_Fleck", fleck); m.SetFloat("_Kern", kern);
            return m;
        }

        ParticleSystem System(string name, bool striche, Material stoff, int hoechstens)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule m = ps.main;
            m.loop = true; m.playOnAwake = false; m.simulationSpace = ParticleSystemSimulationSpace.World; m.maxParticles = hoechstens; m.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            m.gravityModifier = 0f; m.startSpeed = 0f;
            ParticleSystem.EmissionModule e = ps.emission; e.enabled = false;
            ParticleSystem.ShapeModule f = ps.shape; f.enabled = false;
            bool qualm = stoff == rauchStoff, flamme = stoff == feuerStoff;
            ParticleSystem.ColorOverLifetimeModule c = ps.colorOverLifetime; c.enabled = true;
            var g = new Gradient();
            var weiss = new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) };
            if (flamme)
                g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.90f, 0.62f), 0f), new GradientColorKey(new Color(1f, 0.55f, 0.16f), 0.28f), new GradientColorKey(new Color(0.85f, 0.20f, 0.03f), 0.65f), new GradientColorKey(new Color(0.35f, 0.04f, 0.01f), 1f) },
                    new[] { new GradientAlphaKey(0.7f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.7f, 0.6f), new GradientAlphaKey(0f, 1f) });
            else if (qualm) g.SetKeys(weiss, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.6f, 0.5f), new GradientAlphaKey(0f, 1f) });
            else g.SetKeys(weiss, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.9f, 0.5f), new GradientAlphaKey(0f, 1f) });
            c.color = g;
            ParticleSystem.SizeOverLifetimeModule z = ps.sizeOverLifetime; z.enabled = true;
            z.size = new ParticleSystem.MinMaxCurve(1f, flamme ? AnimationCurve.EaseInOut(0, 0.4f, 1, 1.2f) : qualm ? AnimationCurve.EaseInOut(0, 0.35f, 1, 1.5f) : AnimationCurve.EaseInOut(0, 1f, 1, 0.3f));
            ParticleSystem.LimitVelocityOverLifetimeModule b = ps.limitVelocityOverLifetime; b.enabled = qualm; b.dampen = 0.06f; b.limit = 0.12f;
            if (qualm || flamme) { ParticleSystem.RotationOverLifetimeModule r = ps.rotationOverLifetime; r.enabled = true; r.z = new ParticleSystem.MinMaxCurve(-0.9f, 0.9f); }
            if (stoff == punktStoff && !striche)
            {
                ParticleSystem.NoiseModule n = ps.noise; n.enabled = true; n.strength = 0.06f; n.frequency = 2.5f; n.scrollSpeed = 0.4f; n.quality = ParticleSystemNoiseQuality.Medium;
            }
            var bild = go.GetComponent<ParticleSystemRenderer>();
            bild.sharedMaterial = stoff;
            bild.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; bild.receiveShadows = false;
            bild.sortMode = qualm ? ParticleSystemSortMode.Distance : ParticleSystemSortMode.None;
            bild.maxParticleSize = 1f;
            bild.SetActiveVertexStreams(new List<ParticleSystemVertexStream> { ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV, ParticleSystemVertexStream.StableRandomXY });
            if (striche) { bild.renderMode = ParticleSystemRenderMode.Stretch; bild.lengthScale = stoff == splitterStoff ? 1f : 1.3f; bild.velocityScale = stoff == splitterStoff ? 0f : 0.045f; }
            ps.Play();
            return ps;
        }

        /// <summary>Punktlicht nach dem Vorbild eines Lichts aus der Szene (samt allen HDRP-Angaben), so wie in Inselreiche. null, wenn es kein Vorbild gibt.</summary>
        Light NeueLampe()
        {
            Katalog k = Katalog.Da;
            Light vorbild = k == null ? null : k.sonnenarm != null ? k.sonnenarm.GetComponentInChildren<Light>(true) : null;
            if (vorbild == null && k != null) vorbild = k.randlicht;
            if (vorbild == null) return null;
            var lager = new GameObject("Lager");
            lager.SetActive(false); // im ausgeschalteten Lager läuft nichts Fremdes los
            GameObject go = Instantiate(vorbild.gameObject, lager.transform);
            go.name = "Blitzlicht";
            for (int i = go.transform.childCount - 1; i >= 0; i--) DestroyImmediate(go.transform.GetChild(i).gameObject);
            foreach (Component c in go.GetComponents<Component>()) if (!(c is Transform) && !(c is Light) && !(c is HDAdditionalLightData)) DestroyImmediate(c);
            var licht = go.GetComponent<Light>();
            licht.type = LightType.Point; licht.shadows = LightShadows.None; licht.useColorTemperature = false; licht.color = Warm; licht.range = 2.2f; licht.enabled = false;
            var hd = go.GetComponent<HDAdditionalLightData>();
            if (hd != null) { hd.shapeRadius = 0.05f; hd.volumetricDimmer = 0f; }
            go.transform.SetParent(transform, false);
            go.SetActive(true);
            Destroy(lager);
            return licht;
        }

        // ---------- Erde ----------

        static float Kruemmung => Erde.Da == null ? 1f : 1f - Mathf.Clamp01(Erde.Da.Flach);
        static float Mal => Erde.Da == null ? 1f : Mathf.Clamp(Erde.Da.Massstab, 0.3f, 1f);
        static Vector3 Kartenoben()
        {
            Erde.Da.Lage(0f, 0f, 0f, out _, out Quaternion dreh);
            return dreh * Vector3.up;
        }
        /// <summary>Weg von der Erde an diesem Ort.</summary>
        static Vector3 Hoch(Vector3 ort)
        {
            if (Erde.Da != null && Erde.Da.Flach > 0.5f) return Kartenoben();
            return ort.sqrMagnitude < 1e-4f ? Vector3.up : ort.normalized;
        }

        // ---------- Teilchen ----------

        static void Setze(ParticleSystem ps, Vector3 ort, Vector3 tempo, Color farbe, float groesse, float dauer)
        {
            if (ps == null) return;
            var p = new ParticleSystem.EmitParams { position = ort, velocity = tempo, startColor = farbe, startSize = groesse, startLifetime = Mathf.Max(0.04f, dauer), rotation = Random.value * 360f };
            ps.Emit(p, 1);
        }

        /// <summary>Funken, die von der Erde wegspritzen und zurückfallen. tempo in Einheiten je Sekunde.</summary>
        public static void Funken(Vector3 ort, Color farbe, int zahl, float tempo, float dauer) => Da.Spritze(ort, Hoch(ort), farbe, zahl, tempo, dauer, 0.25f);

        void Spritze(Vector3 ort, Vector3 oben, Color farbe, int zahl, float tempo, float dauer, float auf)
        {
            float mal = Mal;
            for (int i = 0; i < zahl; i++)
            {
                Vector3 d = Random.onUnitSphere;
                float h = Vector3.Dot(d, oben);
                d += oben * (Mathf.Abs(h) - h + auf); // immer von der Erde weg
                Setze(striche, ort + d * 0.015f, d * (tempo * Random.Range(0.3f, 1f)), Color.Lerp(farbe, Color.white, Random.value * 0.4f), Random.Range(0.016f, 0.034f) * mal, dauer * Random.Range(0.5f, 1f));
            }
        }

        /// <summary>Weiche Rauchwolke, steigt langsam auf. groesse = Breite in Einheiten.</summary>
        public static void Rauch(Vector3 ort, Vector3 oben, float groesse, float dauer) => Da.Qualm(ort, oben, groesse, dauer, new Color(0.62f, 0.60f, 0.58f, 0.5f), 5);

        void Qualm(Vector3 ort, Vector3 oben, float groesse, float dauer, Color farbe, int zahl)
        {
            for (int i = 0; i < zahl; i++)
                Setze(rauch, ort + Random.insideUnitSphere * (groesse * 0.3f) + oben * (groesse * 0.25f), oben * (groesse * Random.Range(0.4f, 1.1f)) + Random.insideUnitSphere * (groesse * 0.3f), farbe, groesse * Random.Range(0.55f, 0.95f), dauer * Random.Range(0.7f, 1f));
        }

        /// <summary>Blitz, Feuerball, Splitter, Rauch und ein kurzes Licht. groesse 1 = etwa so groß wie ein Panzer.</summary>
        public static void Explosion(Vector3 ort, Vector3 oben, float groesse)
        {
            Effekt e = Da;
            float g = Mathf.Max(0.05f, groesse) * Mal;
            oben = oben.normalized;
            Vector3 kern = ort + oben * (0.07f * g);
            Setze(e.punkte, kern, Vector3.zero, new Color(1f, 0.90f, 0.72f), 0.85f * g, 0.11f);
            Setze(e.punkte, kern, Vector3.zero, new Color(1f, 0.55f, 0.20f, 0.55f), 1.25f * g, 0.26f);
            int zahl = Mathf.Clamp(Mathf.RoundToInt(9 * Mathf.Sqrt(groesse)), 4, 18);
            for (int i = 0; i < zahl; i++)
                Setze(e.feuer, kern + Random.insideUnitSphere * (0.08f * g), (oben * Random.Range(0.15f, 0.75f) + Random.insideUnitSphere * 0.45f) * g, Color.white, Random.Range(0.20f, 0.36f) * g, Random.Range(0.32f, 0.62f));
            e.Spritze(kern, oben, new Color(1f, 0.66f, 0.28f), Mathf.Clamp(Mathf.RoundToInt(20 * groesse), 6, 44), 2.1f * Mathf.Sqrt(g), 0.75f, 0.35f);
            for (int i = 0; i < Mathf.Clamp(Mathf.RoundToInt(8 * groesse), 3, 16); i++)
            {
                float grau = Random.Range(0.10f, 0.30f);
                Setze(e.splitter, kern, (oben * Random.Range(0.6f, 1.5f) + Random.insideUnitSphere * 0.9f) * Mathf.Sqrt(g), new Color(grau, grau * 0.92f, grau * 0.85f), Random.Range(0.022f, 0.046f) * g, Random.Range(0.5f, 0.95f));
            }
            // Dunkler Qualm zuerst: Auf hellem Land sieht man Feuer nur davor
            e.Qualm(ort, oben, 0.42f * g, 1.7f, new Color(0.40f, 0.37f, 0.35f, 0.9f), Mathf.Clamp(Mathf.RoundToInt(8 * groesse), 4, 12));
            e.Leuchte(ort + oben * (0.28f * g), Warm, 150f * g * g, 0.38f);
        }

        // ---------- Lichter ----------

        void Leuchte(Vector3 ort, Color farbe, float candela, float dauer)
        {
            // Freies Licht nehmen, sonst das, das am weitesten abgebrannt ist
            int platz = 0;
            float am = -1f;
            for (int i = 0; i < Lampen; i++)
            {
                float k = lampen[i].dauer <= 0f ? 9f : lampen[i].alter / lampen[i].dauer;
                if (k > am) { am = k; platz = i; }
            }
            Light l = lampen[platz].licht;
            if (l == null) return;
            lampen[platz].alter = 0f; lampen[platz].dauer = dauer; lampen[platz].candela = candela;
            l.transform.position = ort; l.color = farbe; l.intensity = candela; l.enabled = true;
        }

        // ---------- Schüsse ----------

        /// <summary>
        /// Leicht: kurze Leuchtspur mit Mündungsfeuer und Funken am Ziel. Schwer: glühende Granate im Bogen mit Rauchspur und kleiner Explosion am Ziel.
        /// Die Bahn hebt sich über die Erdkrümmung, dauer = Flugzeit in Sekunden.
        /// </summary>
        public static void Schuss(Vector3 von, Vector3 nach, Vector3 oben, Color farbe, float dauer, bool schwer)
        {
            Effekt e = Da;
            if (e.spurStoff == null) return;
            oben = oben.normalized;
            float weite = Vector3.Distance(von, nach), flach = SchlachtPlan.Bogen(weite, 1000f, schwer), rund = SchlachtPlan.Bogen(weite, Mass.Radius, schwer);
            Geschoss g = e.NeuesGeschoss();
            if (g == null) return;
            g.von = von; g.nach = nach; g.oben = oben; g.farbe = farbe; g.schwer = schwer; g.rakete = false;
            g.bogen = Mathf.Lerp(flach, rund, Kruemmung); g.dauer = Mathf.Max(0.04f, dauer); g.lang = schwer ? 0.16f : Mathf.Min(0.5f, 0.35f / Mathf.Max(0.05f, weite));
            float mal = Mal;
            Setze(e.punkte, von, Vector3.zero, Color.Lerp(farbe, Warm, 0.7f), (schwer ? 0.30f : 0.15f) * mal, schwer ? 0.12f : 0.07f);
            if (schwer) e.Qualm(von, oben, 0.12f * mal, 0.7f, new Color(0.6f, 0.58f, 0.56f, 0.4f), 2);
        }

        Geschoss NeuesGeschoss()
        {
            foreach (Geschoss f in geschosse) if (!f.an) return Scharf(f);
            if (geschosse.Count >= Spuren) return null;
            var g = new Geschoss { spur = Teil("Leuchtspur", transform, EffektFormen.Spur, spurStoff), schein = Teil("Schein", transform, EffektFormen.Spur, spurStoff) };
            geschosse.Add(g);
            return Scharf(g);
        }

        static Geschoss Scharf(Geschoss g) { g.an = true; g.alter = 0f; g.gequalmt = 0f; return g; }

        static Vector3 Bahn(Geschoss g, float t) => Vector3.LerpUnclamped(g.von, g.nach, t) + g.oben * (g.bogen * 4f * t * (1f - t));

        void Fliege(Geschoss g, float dt)
        {
            g.alter += dt;
            float t = g.alter / g.dauer;
            if (t >= 1f) { Ende(g); return; }
            Vector3 kopf = Bahn(g, t), ende = Bahn(g, Mathf.Max(0f, t - g.lang)), v = kopf - ende;
            bool sichtbar = v.sqrMagnitude > 1e-6f;
            g.spur.enabled = g.schein.enabled = sichtbar;
            if (sichtbar)
            {
                Vector3 blick = auge != null ? auge.position - kopf : g.oben;
                Quaternion q = Quaternion.LookRotation(v, blick);
                // Aus der Ferne etwas breiter, sonst flimmert die Spur
                float fern = Mathf.Clamp(blick.magnitude / 9f, 0.8f, 2f), breit = (g.schwer ? 0.055f : g.rakete ? 0.035f : 0.030f) * fern, lang = v.magnitude;
                g.spur.transform.SetPositionAndRotation(ende, q); g.schein.transform.SetPositionAndRotation(ende, q);
                g.spur.transform.localScale = new Vector3(breit, 1f, lang); g.schein.transform.localScale = new Vector3(breit * 4f, 1f, lang * 1.02f);
                Color kern = Color.Lerp(g.farbe, Color.white, 0.25f); kern.a = 1.3f;
                Color hof = g.farbe; hof.a = 0.5f;
                Tint(g.spur, kern); Tint(g.schein, hof);
            }
            if (!g.schwer && !g.rakete) return;
            float weit = Vector3.Distance(g.von, g.nach) + g.bogen, jede = g.rakete ? 0.05f : 0.085f;
            for (float strecke = t * weit; g.gequalmt < strecke; g.gequalmt += jede)
            {
                Vector3 p = Bahn(g, g.gequalmt / weit);
                if (g.rakete) Setze(punkte, p, Random.insideUnitSphere * 0.05f, new Color(1f, 0.7f, 0.35f, 0.7f), 0.03f, 0.35f);
                else Setze(rauch, p, Random.insideUnitSphere * 0.03f, new Color(0.66f, 0.64f, 0.62f, 0.34f), Random.Range(0.06f, 0.10f), Random.Range(0.5f, 0.9f));
            }
        }

        void Ende(Geschoss g)
        {
            g.an = g.spur.enabled = g.schein.enabled = false;
            if (g.rakete) Platze(g);
            else if (g.schwer) Explosion(g.nach, Hoch(g.nach), 0.55f);
            else Spritze(g.nach, Hoch(g.nach), Color.Lerp(g.farbe, Warm, 0.5f), 4, 0.9f, 0.3f, 0.2f);
        }

        /// <summary>Eine Rakete steigt auf und platzt in der Farbe des Spielers.</summary>
        public static void Feuerwerk(Vector3 ort, Vector3 oben, Color farbe)
        {
            Effekt e = Da;
            if (e.spurStoff == null) return;
            Geschoss g = e.NeuesGeschoss();
            if (g == null) return;
            oben = oben.normalized;
            Vector3 quer = Vector3.ProjectOnPlane(Random.insideUnitSphere, oben) * 0.3f;
            g.von = ort; g.nach = ort + oben * Random.Range(0.9f, 1.4f) + quer; g.oben = oben; g.farbe = farbe; g.schwer = false; g.rakete = true;
            g.bogen = 0.1f; g.dauer = Random.Range(0.45f, 0.65f); g.lang = 0.3f;
        }

        void Platze(Geschoss g)
        {
            Vector3 ort = g.nach;
            Setze(punkte, ort, Vector3.zero, Color.Lerp(g.farbe, Color.white, 0.6f), 0.6f, 0.14f);
            Setze(punkte, ort, Vector3.zero, new Color(g.farbe.r, g.farbe.g, g.farbe.b, 0.5f), 1.3f, 0.3f);
            for (int i = 0; i < 70; i++)
                Setze(striche, ort, Random.onUnitSphere * Random.Range(1.0f, 1.35f) + g.oben * 0.35f, i % 4 == 0 ? Color.Lerp(g.farbe, Color.white, 0.75f) : g.farbe, Random.Range(0.022f, 0.036f), Random.Range(0.6f, 1.05f));
            for (int i = 0; i < 18; i++) Setze(punkte, ort + Random.onUnitSphere * Random.Range(0.2f, 0.55f), g.oben * -0.12f, Color.Lerp(Warm, Color.white, 0.4f), Random.Range(0.018f, 0.035f), Random.Range(0.8f, 1.5f));
            Leuchte(ort, g.farbe, 120f, 0.5f);
        }

        // ---------- Vulkan ----------

        /// <summary>Lavafontäne, Aschewolke und Glut. ort = Öffnung des Kraters.</summary>
        public static void Vulkan(Vector3 ort, Vector3 oben, float dauer)
        {
            Effekt e = Da;
            Ausbruch a = null;
            foreach (Ausbruch x in e.ausbrueche) if (!x.an) a = x;
            if (a == null) { if (e.ausbrueche.Count >= 4) return; e.ausbrueche.Add(a = new Ausbruch()); }
            a.an = true; a.ort = ort; a.oben = oben.normalized; a.alter = 0f; a.dauer = Mathf.Max(0.3f, dauer); a.lava = a.asche = a.glut = 0f;
            Explosion(ort, oben, 1.1f);
            e.Leuchte(ort + a.oben * 0.3f, Glut, 90f, a.dauer * 1.3f);
        }

        void Spucke(Ausbruch a, float dt)
        {
            a.alter += dt;
            float t = a.alter / a.dauer;
            if (t >= 1f) { a.an = false; return; }
            // Schwillt an, pulsiert und läuft aus
            float kraft = Mathf.Clamp01(t * 6f) * Mathf.Clamp01((1f - t) * 2.5f), stoss = 0.55f + 0.75f * Mathf.PerlinNoise(a.alter * 3.5f, a.ort.x), mal = Mal;
            for (a.lava += dt * 85f * kraft * stoss; a.lava > 1f; a.lava -= 1f)
            {
                Vector3 v = (a.oben * Random.Range(1.3f, 2.5f) * stoss + Random.insideUnitSphere * 0.36f) * mal;
                Setze(striche, a.ort + Random.insideUnitSphere * 0.03f, v, Color.Lerp(Glut, new Color(1f, 0.75f, 0.3f), Random.value), Random.Range(0.028f, 0.055f) * mal, Random.Range(0.8f, 1.3f));
                if (Random.value < 0.35f) Setze(feuer, a.ort + Random.insideUnitSphere * 0.03f, v * 0.4f, Color.white, Random.Range(0.10f, 0.20f) * mal, Random.Range(0.25f, 0.45f));
            }
            for (a.asche += dt * 24f * kraft; a.asche > 1f; a.asche -= 1f)
            {
                float grau = Random.Range(0.32f, 0.52f);
                Setze(rauch, a.ort + a.oben * 0.10f + Random.insideUnitSphere * 0.06f, a.oben * Random.Range(1.2f, 2.4f) + Random.insideUnitSphere * 0.3f, new Color(grau * 1.08f, grau, grau * 0.94f, 0.75f), Random.Range(0.30f, 0.58f) * mal, Random.Range(1.8f, 3f));
            }
            for (a.glut += dt * 16f * kraft; a.glut > 1f; a.glut -= 1f)
            {
                // Glühender Schlund und Funken, die mit der Asche aufsteigen
                Setze(punkte, a.ort + a.oben * 0.05f, a.oben * 0.3f, new Color(1f, 0.45f, 0.12f, 0.7f), Random.Range(0.30f, 0.50f) * mal, 0.22f);
                Setze(punkte, a.ort + Random.insideUnitSphere * 0.22f + a.oben * 0.2f, a.oben * Random.Range(0.15f, 0.5f) + Random.insideUnitSphere * 0.15f, Glut, Random.Range(0.016f, 0.032f), Random.Range(1f, 2f));
            }
        }

        // ---------- Je Bild ----------

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (auge == null) { Camera k = Camera.main; auge = k == null ? null : k.transform; }
            for (int i = 0; i < geschosse.Count; i++) if (geschosse[i].an) Fliege(geschosse[i], dt);
            for (int i = 0; i < ausbrueche.Count; i++) if (ausbrueche[i].an) Spucke(ausbrueche[i], dt);
            for (int i = 0; i < Lampen; i++)
            {
                if (lampen[i].dauer <= 0f) continue;
                float t = (lampen[i].alter += dt) / lampen[i].dauer, k = Mathf.Clamp01(1f - t);
                if (lampen[i].licht != null) { lampen[i].licht.enabled = k > 0f; lampen[i].licht.intensity = lampen[i].candela * k * k * (lampen[i].dauer > 1f ? 0.7f + 0.6f * Mathf.PerlinNoise(lampen[i].alter * 9f, 0.5f) : 1f); }
                if (k <= 0f) lampen[i].dauer = 0f;
            }
            Ziehe(striche, dt, 3.0f); Ziehe(splitter, dt, 3.6f);
        }

        /// <summary>Schwere zur Erde hin, kleine Hüpfer am Boden.</summary>
        void Ziehe(ParticleSystem ps, float dt, float schwere)
        {
            if (ps == null || ps.particleCount == 0) return;
            bool kugel = Kruemmung > 0.5f;
            Vector3 hoch = kugel ? Vector3.up : Kartenoben();
            const float boden = Mass.Radius + Mass.Land * 0.5f;
            int n = ps.GetParticles(puffer);
            for (int i = 0; i < n; i++)
            {
                Vector3 p = puffer[i].position, v = puffer[i].velocity;
                if (kugel)
                {
                    float r = p.magnitude;
                    if (r < 0.1f) continue;
                    hoch = p / r;
                    float ab = Vector3.Dot(v, hoch);
                    if (r < boden && ab < 0f) { v -= hoch * (ab * 1.35f); v *= 0.6f; }
                }
                puffer[i].velocity = v * (1f - 0.7f * dt) - hoch * (schwere * dt);
            }
            ps.SetParticles(puffer, n);
        }

        /// <summary>Alles sofort weg.</summary>
        public static void Raeume()
        {
            if (da == null) return;
            foreach (ParticleSystem ps in new[] { da.striche, da.punkte, da.rauch, da.feuer, da.splitter }) if (ps != null) ps.Clear();
            foreach (Geschoss g in da.geschosse) g.an = g.spur.enabled = g.schein.enabled = false;
            foreach (Ausbruch a in da.ausbrueche) a.an = false;
            for (int i = 0; i < Lampen; i++) { da.lampen[i].dauer = 0f; if (da.lampen[i].licht != null) da.lampen[i].licht.enabled = false; }
        }

        // ---------- Für die Schlacht ----------

        /// <summary>Material für leuchtende Zeichen und Höfe, für weiche dunkle Flecken. null, wenn der Shader fehlt.</summary>
        internal static Material ZeichenStoff => Da.zeichenStoff;
        internal static Material SchattenStoff => Da.schattenStoff;

        /// <summary>Farbe (mit Deckkraft) an einem Lichtbild.</summary>
        internal static void Tint(Renderer r, Color farbe)
        {
            if (r == null) return;
            block ??= new MaterialPropertyBlock();
            block.Clear();
            block.SetColor(IdFarbe, farbe);
            r.SetPropertyBlock(block);
        }

        /// <summary>Leeres Objekt mit Netz, ohne Schatten.</summary>
        internal static MeshRenderer Teil(string name, Transform eltern, Mesh netz, Material stoff)
        {
            var go = new GameObject(name);
            go.transform.SetParent(eltern, false);
            go.AddComponent<MeshFilter>().sharedMesh = netz;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = stoff;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return r;
        }
    }
}
