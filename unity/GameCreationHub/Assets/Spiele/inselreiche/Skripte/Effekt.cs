using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace Spiele.Inselreiche
{
    /// <summary>
    /// Funken, Rauch, Feuer, Lichtringe, Blitz und kurze Lichter. Alles läuft über vier gemeinsame Teilchensysteme, die beim ersten Aufruf entstehen,
    /// Material zur Laufzeit aus Resources/Inselreiche. Fehlt ein Shader, passiert einfach nichts.
    /// </summary>
    public sealed class Effekt : MonoBehaviour
    {
        static Effekt da;
        Material punktStoff, rauchStoff, feuerStoff, bandStoff;
        ParticleSystem striche, punkte, rauch, feuer;
        Mesh ring;
        Transform lager;
        static MaterialPropertyBlock block;
        static readonly int IdFarbe = Shader.PropertyToID("_Farbe"), IdStaerke = Shader.PropertyToID("_Staerke"), IdDeckung = Shader.PropertyToID("_Deckung"),
            IdZeilen = Shader.PropertyToID("_Zeilen"), IdSchnitt = Shader.PropertyToID("_Schnitt"), IdSchnitt2 = Shader.PropertyToID("_Schnitt2"), IdInnen = Shader.PropertyToID("_Innen");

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

        void Richte()
        {
            lager = new GameObject("Lager").transform;
            lager.SetParent(transform, false);
            lager.gameObject.SetActive(false);
            Shader s = Resources.Load<Shader>("Inselreiche/Funken");
            if (s == null) return;
            punktStoff = Stoff(s, 900f, 0f, 0f, 0.05f); bandStoff = Stoff(s, 420f, 0f, 0f, 0.10f);
            feuerStoff = Stoff(s, 1100f, 0f, 1f, 0.15f); rauchStoff = Stoff(s, 26f, 1f, 0f, 0.35f);
            striche = System("Funken", punktStoff, 1500, true); punkte = System("Lichtpunkte", punktStoff, 3000, false);
            feuer = System("Feuer", feuerStoff, 1500, false); rauch = System("Rauch", rauchStoff, 600, false);
            var netz = new EffektNetz();
            netz.Kreis(0.86f, 0, 0, 1f, 0, 0.5f, _ => Color.white); netz.Kreis(1f, 0, 0.5f, 1.03f, 0, 1f, _ => Color.white);
            netz.Kreis(1f, 0, 0.5f, 1.02f, 0.10f, 1f, _ => new Color(1, 1, 1, 0.6f));
            ring = netz.Fertig("Lichtring");
        }

        static Material Stoff(Shader s, float nits, float rauchig, float zacken, float weich)
        {
            var m = new Material(s);
            m.SetFloat("_Nits", nits); m.SetFloat("_Rauch", rauchig); m.SetFloat("_Zacken", zacken); m.SetFloat("_Weich", weich);
            return m;
        }

        ParticleSystem System(string name, Material stoff, int hoechstens, bool strich)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule m = ps.main;
            m.loop = true; m.playOnAwake = false; m.simulationSpace = ParticleSystemSimulationSpace.World; m.maxParticles = hoechstens; m.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            m.gravityModifier = strich ? 0.55f : 0f; m.startSpeed = 0f;
            ParticleSystem.EmissionModule e = ps.emission; e.enabled = false;
            ParticleSystem.ShapeModule f = ps.shape; f.enabled = false;
            ParticleSystem.ColorOverLifetimeModule c = ps.colorOverLifetime; c.enabled = true;
            var g = new Gradient();
            if (stoff == feuerStoff)
                g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.90f, 0.62f), 0f), new GradientColorKey(new Color(1f, 0.55f, 0.16f), 0.28f), new GradientColorKey(new Color(0.85f, 0.20f, 0.03f), 0.65f), new GradientColorKey(new Color(0.35f, 0.04f, 0.01f), 1f) },
                    new[] { new GradientAlphaKey(0.7f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.7f, 0.6f), new GradientAlphaKey(0f, 1f) });
            else if (stoff == rauchStoff)
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.55f, 0.5f), new GradientAlphaKey(0f, 1f) });
            else
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.5f), new GradientAlphaKey(0f, 1f) });
            c.color = g;
            ParticleSystem.SizeOverLifetimeModule z = ps.sizeOverLifetime; z.enabled = true;
            z.size = new ParticleSystem.MinMaxCurve(1f, stoff == feuerStoff ? AnimationCurve.EaseInOut(0, 0.35f, 1, 1.25f) : stoff == rauchStoff ? AnimationCurve.EaseInOut(0, 0.35f, 1, 1.5f) : AnimationCurve.EaseInOut(0, 1f, 1, 0.25f));
            ParticleSystem.LimitVelocityOverLifetimeModule b = ps.limitVelocityOverLifetime; b.enabled = !strich && stoff != feuerStoff; b.dampen = 0.05f; b.limit = 0.35f;
            if (stoff == punktStoff || stoff == rauchStoff)
            {
                ParticleSystem.NoiseModule n = ps.noise; n.enabled = true; n.strength = strich ? 0.05f : 0.22f; n.frequency = 0.9f; n.scrollSpeed = 0.3f; n.quality = ParticleSystemNoiseQuality.Medium;
            }
            if (stoff == rauchStoff || stoff == feuerStoff) { ParticleSystem.RotationOverLifetimeModule r = ps.rotationOverLifetime; r.enabled = true; r.z = new ParticleSystem.MinMaxCurve(-1.1f, 1.1f); }
            var bild = go.GetComponent<ParticleSystemRenderer>();
            bild.sharedMaterial = stoff;
            bild.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; bild.receiveShadows = false;
            bild.sortMode = stoff == rauchStoff ? ParticleSystemSortMode.Distance : ParticleSystemSortMode.None;
            bild.maxParticleSize = 1f;
            bild.SetActiveVertexStreams(new List<ParticleSystemVertexStream> { ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV, ParticleSystemVertexStream.StableRandomXY });
            if (strich) { bild.renderMode = ParticleSystemRenderMode.Stretch; bild.lengthScale = 1.4f; bild.velocityScale = 0.06f; }
            ps.Play();
            return ps;
        }

        static void Setze(ParticleSystem ps, Vector3 ort, Vector3 tempo, Color farbe, float groesse, float dauer)
        {
            if (ps == null) return;
            var p = new ParticleSystem.EmitParams { position = ort, velocity = tempo, startColor = farbe, startSize = groesse, startLifetime = Mathf.Max(0.05f, dauer), rotation = Random.value * 360f };
            ps.Emit(p, 1);
        }

        /// <summary>Spielt einen Ablauf samt allem, was er verschachtelt aufruft, und hört auf, sobald weiter() falsch liefert (Rückblick abgebrochen).</summary>
        public static IEnumerator Solange(IEnumerator ablauf, Func<bool> weiter)
        {
            var stapel = new Stack<IEnumerator>();
            stapel.Push(ablauf);
            while (stapel.Count > 0)
            {
                if (!weiter()) yield break;
                IEnumerator oben = stapel.Peek();
                if (!oben.MoveNext()) { stapel.Pop(); continue; }
                if (oben.Current is IEnumerator tiefer) stapel.Push(tiefer); else yield return oben.Current;
            }
        }

        static Vector3 Streu(float r) => Random.insideUnitSphere * r;

        // ---------- Teilchen ----------

        /// <summary>Funken, die nach allen Seiten wegspritzen und fallen.</summary>
        public static void Funken(Vector3 ort, Color farbe, int anzahl, float tempo, float dauer)
        {
            for (int i = 0; i < anzahl; i++)
            {
                Vector3 d = Random.onUnitSphere; d.y = Mathf.Abs(d.y) * 0.9f + 0.1f;
                Setze(Da.striche, ort + d * 0.03f, d * (tempo * Random.Range(0.35f, 1f)), Color.Lerp(farbe, Color.white, Random.value * 0.4f), Random.Range(0.035f, 0.075f), dauer * Random.Range(0.5f, 1f));
            }
        }

        /// <summary>Ein einzelner schwebender Lichtpunkt.</summary>
        public static void Punkt(Vector3 ort, Vector3 tempo, Color farbe, float groesse, float dauer) => Setze(Da.punkte, ort, tempo, farbe, groesse, dauer);

        /// <summary>Wolke aus Lichtpunkten, die langsam aufsteigt (Zerfall, Verzauberung).</summary>
        public static void Staub(Vector3 ort, float radius, Color farbe, int anzahl, float dauer)
        {
            for (int i = 0; i < anzahl; i++) Setze(Da.punkte, ort + Streu(radius), Streu(0.35f) + Vector3.up * Random.Range(0.1f, 0.7f), farbe, Random.Range(0.04f, 0.11f), dauer * Random.Range(0.6f, 1f));
        }

        /// <summary>Eine Flamme (Farbe kommt aus dem Feuerverlauf).</summary>
        public static void Flamme(Vector3 ort, Vector3 tempo, float groesse, float dauer) => Setze(Da.feuer, ort, tempo, Color.white, groesse, dauer);

        /// <summary>Weiche Rauchwolke, steigt langsam.</summary>
        public static void Rauch(Vector3 ort, float groesse, float dauer) => Rauch(ort, groesse, dauer, new Color(0.62f, 0.58f, 0.54f, 0.55f), 5);

        public static void Rauch(Vector3 ort, float groesse, float dauer, Color farbe, int anzahl)
        {
            for (int i = 0; i < anzahl; i++) Setze(Da.rauch, ort + Streu(groesse * 0.35f), Vector3.up * (groesse * Random.Range(0.3f, 0.8f)) + Streu(groesse * 0.25f), farbe, groesse * Random.Range(0.7f, 1.2f), dauer * Random.Range(0.7f, 1f));
        }

        // ---------- Licht ----------

        /// <summary>Material für Lichtstreifen (Funken-Shader, weicher), null wenn der Shader fehlt.</summary>
        public static Material BandStoff => Da.bandStoff;

        static Material holo;
        /// <summary>Hologramm-Material: aus dem Katalog, sonst zur Laufzeit gebaut.</summary>
        public static Material HoloStoff
        {
            get
            {
                if (Katalog.Da != null && Katalog.Da.hologramm != null) return Katalog.Da.hologramm;
                if (holo != null) return holo;
                Shader s = Resources.Load<Shader>("Inselreiche/Hologramm");
                return s == null ? null : holo = new Material(s) { enableInstancing = true };
            }
        }

        static Material tiefenStoff;
        /// <summary>
        /// Macht aus dem Renderer ein Lichtbild. Bei einteiligen Netzen kommt ein zweites Material dazu, das vor allen Lichtbildern nur die Tiefe zeichnet:
        /// So sieht man bei Figuren aus vielen Teilen keine inneren Nähte.
        /// </summary>
        public static void MachHolo(Renderer r)
        {
            Material h = HoloStoff;
            if (r == null || h == null) return;
            if (tiefenStoff == null)
            {
                tiefenStoff = new Material(h) { renderQueue = 3009 };
                tiefenStoff.SetShaderPassEnabled("ForwardOnly", false);
            }
            Material[] alt = r.sharedMaterials;
            var m = new Material[alt.Length <= 1 ? 2 : alt.Length];
            for (int i = 0; i < m.Length; i++) m[i] = h;
            if (alt.Length <= 1) m[1] = tiefenStoff;
            r.sharedMaterials = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>Setzt die Werte des Hologramm-Shaders an einem Renderer.</summary>
        public static void Holo(Renderer r, Color farbe, float nits, float schnitt = 999f, float schnitt2 = -999f, float deckung = 0.4f, float zeilen = 0.6f, float innen = 1f)
        {
            if (r == null) return;
            block ??= new MaterialPropertyBlock();
            block.Clear();
            block.SetColor(IdFarbe, farbe); block.SetFloat(IdStaerke, nits); block.SetFloat(IdSchnitt, schnitt); block.SetFloat(IdSchnitt2, schnitt2); block.SetFloat(IdDeckung, deckung); block.SetFloat(IdZeilen, zeilen); block.SetFloat(IdInnen, innen);
            r.SetPropertyBlock(block);
        }

        /// <summary>Farbe (mit Deckkraft) an einem Lichtstreifen.</summary>
        public static void Tint(Renderer r, Color farbe)
        {
            if (r == null) return;
            block ??= new MaterialPropertyBlock();
            block.Clear();
            block.SetColor(IdFarbe, farbe);
            r.SetPropertyBlock(block);
        }

        /// <summary>Leeres Objekt mit Netz, ohne Schatten.</summary>
        public static MeshRenderer Teil(string name, Transform eltern, Mesh netz, Material stoff, bool schatten = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(eltern, false);
            go.AddComponent<MeshFilter>().sharedMesh = netz;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = stoff;
            r.shadowCastingMode = schatten ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return r;
        }

        /// <summary>Punktlicht nach dem Vorbild einer Tischkerze (mit allen HDRP-Einheiten). null, wenn es keine Kerze gibt.</summary>
        public static EffektLicht Licht(string name, Transform eltern, Color farbe, float reichweite = 7f)
        {
            Light vorbild = null;
            if (Katalog.Da != null) foreach (Light l in Katalog.Da.kerzen) if (l != null) { vorbild = l; break; }
            if (vorbild == null) return new EffektLicht(null, 0f, 1f);
            GameObject go = Instantiate(vorbild.gameObject, Da.lager); // im ausgeschalteten Lager: fremde Skripte laufen nicht los
            go.name = name;
            for (int i = go.transform.childCount - 1; i >= 0; i--) DestroyImmediate(go.transform.GetChild(i).gameObject);
            foreach (Component c in go.GetComponents<Component>())
                if (!(c is Transform) && !(c is Light) && c.GetType().Name != "HDAdditionalLightData") DestroyImmediate(c);
            var licht = go.GetComponent<Light>();
            licht.type = LightType.Point; licht.shadows = LightShadows.None; licht.useColorTemperature = false; licht.color = farbe; licht.range = reichweite; licht.enabled = false;
            go.transform.SetParent(eltern, false);
            go.transform.localPosition = Vector3.zero;
            go.SetActive(true);
            return new EffektLicht(licht, vorbild.intensity, Mathf.Max(0.2f, vorbild.color.maxColorComponent));
        }

        /// <summary>Kurzes Aufleuchten.</summary>
        public static void Schein(Vector3 ort, Color farbe, float staerke, float dauer) => Da.StartCoroutine(Da.ScheinLauf(ort, farbe, staerke, dauer));

        IEnumerator ScheinLauf(Vector3 ort, Color farbe, float staerke, float dauer)
        {
            EffektLicht l = Licht("Schein", transform, farbe);
            l.Ort = ort;
            for (float t = 0; t < dauer; t += Time.deltaTime) { float k = 1 - t / dauer; l.Setze(staerke * k * k); yield return null; }
            l.Weg();
        }

        /// <summary>Lichtring, der sich flach ausbreitet und verlischt.</summary>
        public static void Ring(Vector3 ort, Color farbe, float radius, float dauer) => Da.StartCoroutine(Da.RingLauf(ort, farbe, radius, Mathf.Max(0.05f, dauer)));

        IEnumerator RingLauf(Vector3 ort, Color farbe, float radius, float dauer)
        {
            if (ring == null) yield break;
            MeshRenderer r = Teil("Ring", transform, ring, bandStoff);
            r.transform.position = ort;
            for (float t = 0; t < dauer; t += Time.deltaTime)
            {
                float k = t / dauer, s = radius * (1 - (1 - k) * (1 - k) * (1 - k));
                r.transform.localScale = new Vector3(Mathf.Max(0.01f, s), Mathf.Max(0.01f, radius), Mathf.Max(0.01f, s));
                Tint(r, new Color(farbe.r, farbe.g, farbe.b, (1 - k) * (1 - k)));
                yield return null;
            }
            Destroy(r.gameObject);
        }

        /// <summary>Lichtstreifen von a nach b, der kurz aufleuchtet (Schildstoß, Klingenbahn).</summary>
        public static void Strahl(IList<Vector3> weg, Color farbe, float breite, float dauer) => Da.StartCoroutine(Da.StrahlLauf(new List<Vector3>(weg), farbe, breite, Mathf.Max(0.05f, dauer)));

        IEnumerator StrahlLauf(List<Vector3> weg, Color farbe, float breite, float dauer)
        {
            if (bandStoff == null || weg.Count < 2) yield break;
            var n = new EffektNetz();
            n.Band(weg, breite, ZurKamera(weg[weg.Count / 2]), Color.white);
            Mesh m = n.Fertig("Strahl");
            MeshRenderer r = Teil("Strahl", transform, m, bandStoff);
            for (float t = 0; t < dauer; t += Time.deltaTime) { float k = 1 - t / dauer; Tint(r, new Color(farbe.r, farbe.g, farbe.b, k * k * 1.6f)); yield return null; }
            Destroy(r.gameObject); Destroy(m);
        }

        static Vector3 ZurKamera(Vector3 ort)
        {
            Camera k = Camera.main;
            return k == null ? new Vector3(0, 0.69f, -0.72f) : (k.transform.position - ort).normalized;
        }

        /// <summary>Gezackter Blitz vom Himmel auf den Ort: zweimal kurz hintereinander, mit Licht, Funken und Ring.</summary>
        public static void Blitz(Vector3 ort) => Da.StartCoroutine(Da.BlitzLauf(ort));

        IEnumerator BlitzLauf(Vector3 ort)
        {
            var farbe = new Color(0.72f, 0.84f, 1f);
            EffektLicht licht = Licht("Blitzlicht", transform, farbe, 16f);
            licht.Ort = ort + Vector3.up * 1.2f;
            Vector3 oben = ort + new Vector3(Random.Range(-1.6f, 1.6f), 9f, Random.Range(-0.5f, 1.2f));
            Funken(ort + Vector3.up * 0.1f, farbe, 70, 4.5f, 0.8f);
            Ring(ort + Vector3.up * 0.15f, farbe, 1.6f, 0.6f);
            Rauch(ort + Vector3.up * 0.1f, 0.55f, 1.6f);
            for (int schlag = 0; schlag < 2; schlag++)
            {
                var n = new EffektNetz();
                Vector3 blick = ZurKamera(ort);
                List<Vector3> weg = Zacken(oben, ort, 5, 0.17f);
                n.Band(weg, 0.55f, blick, new Color(0.35f, 0.55f, 1f, 0.45f)); n.Band(weg, 0.16f, blick, new Color(1f, 1f, 1f, 3f));
                for (int i = 0; i < 6; i++)
                {
                    int k = Random.Range(4, weg.Count - 6);
                    Vector3 ende = weg[k] + new Vector3(Random.Range(-1.7f, 1.7f), Random.Range(-1.8f, -0.5f), Random.Range(-0.8f, 0.8f));
                    List<Vector3> ast = Zacken(weg[k], ende, 4, 0.2f);
                    n.Band(ast, 0.07f, blick, new Color(0.8f, 0.9f, 1f, 1.4f)); n.Band(ast, 0.25f, blick, new Color(0.35f, 0.55f, 1f, 0.25f));
                }
                Mesh m = n.Fertig("Blitz");
                MeshRenderer r = bandStoff == null ? null : Teil("Blitz", transform, m, bandStoff);
                float dauer = schlag == 0 ? 0.13f : 0.32f;
                for (float t = 0; t < dauer; t += Time.deltaTime)
                {
                    float k = 1 - t / dauer;
                    Tint(r, new Color(1, 1, 1, 0.4f + 2.6f * k)); licht.Setze((schlag == 0 ? 9f : 14f) * k * k);
                    yield return null;
                }
                if (r != null) Destroy(r.gameObject);
                Destroy(m); licht.Setze(0f);
                if (schlag == 0) for (float t = 0; t < 0.05f; t += Time.deltaTime) yield return null;
            }
            licht.Weg();
        }

        static List<Vector3> Zacken(Vector3 a, Vector3 b, int stufen, float unruhe)
        {
            var l = new List<Vector3> { a, b };
            float w = Vector3.Distance(a, b) * unruhe;
            for (int s = 0; s < stufen; s++, w *= 0.52f)
                for (int i = l.Count - 1; i > 0; i--) l.Insert(i, (l[i - 1] + l[i]) * 0.5f + Streu(w * 0.7f));
            return l;
        }

        void OnDestroy() { if (da == this) da = null; }
    }

    /// <summary>Flammenstrahl vom Maul zum Ziel: heller Kern, breiter Mantel, dazu dichte Flammen. Jedes Bild Setze aufrufen, am Ende Weg.</summary>
    public sealed class EffektFeuerstrahl
    {
        readonly MeshRenderer kern, mantel;
        readonly float gross;
        float rest;
        static Mesh netz;

        public EffektFeuerstrahl(Transform eltern, float gross)
        {
            this.gross = gross;
            if (Effekt.BandStoff == null) return;
            if (netz == null)
            {
                // Entlang +Z von 0 bis 1, X quer: vorn schmal, zum Ziel hin breit und dunkler
                var n = new EffektNetz();
                int start = 0;
                for (int i = 0; i <= 12; i++)
                {
                    float t = i / 12f, b = Mathf.Lerp(0.10f, 0.5f, Mathf.Pow(t, 0.8f));
                    Color c = Color.Lerp(new Color(1f, 0.80f, 0.42f), new Color(1f, 0.26f, 0.04f), t);
                    c.a = Mathf.Min(1f, t * 9f) * Mathf.Lerp(1f, 0.35f, t) * (i == 12 ? 0f : 1f);
                    int e = n.Punkt(new Vector3(-b, 0, t), Vector3.up, new Vector2(0.5f, 0f), c);
                    n.Punkt(new Vector3(b, 0, t), Vector3.up, new Vector2(0.5f, 1f), c);
                    if (i == 0) start = e;
                }
                for (int i = 0; i < 12; i++) { int a = start + i * 2; n.Viereck(a, a + 2, a + 3, a + 1); }
                netz = n.Fertig("Feuerstrahl");
            }
            mantel = Effekt.Teil("Feuermantel", eltern, netz, Effekt.BandStoff); kern = Effekt.Teil("Feuerkern", eltern, netz, Effekt.BandStoff);
            mantel.enabled = kern.enabled = false;
        }

        /// <summary>staerke 0 bis 1; jeSekunde = Zahl der Flammen.</summary>
        public void Setze(Vector3 von, Vector3 nach, float staerke, float jeSekunde)
        {
            if (kern != null) kern.enabled = mantel.enabled = staerke > 0.01f;
            if (staerke <= 0.01f) return;
            Vector3 v = nach - von;
            float lang = v.magnitude, t = Time.time;
            if (lang < 0.05f) return;
            if (kern != null)
            {
                Camera k = Camera.main;
                Vector3 blick = k != null ? k.transform.position - von : Vector3.up;
                Quaternion q = Quaternion.LookRotation(v, blick);
                kern.transform.SetPositionAndRotation(von, q); mantel.transform.SetPositionAndRotation(von, q);
                float f = 0.85f + 0.3f * Mathf.PerlinNoise(t * 19f, 0.5f);
                kern.transform.localScale = new Vector3(0.55f * gross * f, 1f, lang); mantel.transform.localScale = new Vector3(1.7f * gross * f, 1f, lang * 1.03f);
                Effekt.Tint(kern, new Color(1f, 1f, 1f, staerke * 1.5f * f)); Effekt.Tint(mantel, new Color(1f, 0.55f, 0.4f, staerke * 0.42f * f));
            }
            rest += Time.deltaTime * jeSekunde * staerke;
            for (; rest > 1f; rest -= 1f)
            {
                float dauer = Random.Range(0.24f, 0.36f);
                Effekt.Flamme(von + v * Random.Range(0f, 0.12f), (v * Random.Range(0.85f, 1.05f) + Random.insideUnitSphere * (0.55f * gross)) / dauer, Random.Range(0.45f, 0.95f) * gross, dauer * 1.25f);
            }
        }

        public void Weg() { if (kern != null) { Object.Destroy(kern.gameObject); Object.Destroy(mantel.gameObject); } }
    }

    /// <summary>Kurzlebiges Punktlicht; 1 = so hell wie eine Tischkerze. Ohne Vorbild tun alle Aufrufe nichts.</summary>
    public sealed class EffektLicht
    {
        readonly Light licht;
        readonly float kerze;
        internal EffektLicht(Light licht, float kerze, float farbe) { this.licht = licht; this.kerze = kerze * farbe; }
        public Vector3 Ort { set { if (licht != null) licht.transform.position = value; } }
        public Color Farbe { set { if (licht != null) licht.color = value; } }
        public void Setze(float staerke)
        {
            if (licht == null) return;
            licht.enabled = staerke > 0.001f;
            licht.intensity = kerze * staerke;
        }
        public void Weg() { if (licht != null) Object.Destroy(licht.gameObject); }
    }
}
