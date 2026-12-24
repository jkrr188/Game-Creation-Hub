using System;
using System.Collections;
using System.Collections.Generic;
using Basis.Hub;
using Spiele.Inselreiche.Regeln;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Spiele.Inselreiche
{
    /// <summary>Wetter und Tageszeit über der Insel: Licht, Wolken, Regen, Schnee, Sternschnuppen, Blitze, Nebel. Shader und Bilder: Resources/InselWetter.</summary>
    public sealed class WetterBild : MonoBehaviour
    {
        public static WetterBild Da { get; private set; }

        const int Wolkenzahl = 42, Ballen = 11, Schnuppen = 3;

        WetterStimmung von, nach, jetzt;
        float misch = 1f, dauer = 1f, sekunde;
        Wetter wetter = Wetter.Sonne;

        // Licht der Szene mit seinen Startwerten
        Light sonne;
        float sonneStart, kelvinStart;
        Color farbeStart;
        Quaternion drehungStart;
        Vector3 ortStart;
        Light[] kerzen;
        float[] kerzenStart;

        sealed class Teil { public MeshRenderer bild; public Material stoff; }
        Teil wolken, regen, schnee, ringe, nebel, schleier, wuermchen, glitzer, wirbel, zeichen, moewen, blitz;
        readonly Teil[] schweif = new Teil[Schnuppen], einschlag = new Teil[Schnuppen];
        readonly Mesh[] schweifNetz = new Mesh[Schnuppen];
        readonly float[] schweifZeit = { -1f, -1f, -1f };
        Mesh blitzNetz;
        readonly List<UnityEngine.Object> eigenes = new List<UnityEngine.Object>();

        float zeitWolken, zeitRegen, zeitSchnee, naechsteSchnuppe, naechsterBlitz = 3f, blitzZeit = -1f, donnerIn = -1f, donnerLaut, boe, rufZeit = -1f, rufDauer = 1f, sortierIn;
        Vector3 blitzOrt, donnerOrt;

        // Wolkenballen von hinten nach vorn sortieren
        Mesh wolkenNetz;
        Vector3[] mitten, ballen;
        float[] tempo, abstand;
        int[] folge, dreiecke;

        static readonly int Zeit = Shader.PropertyToID("_Zeit"), Menge = Shader.PropertyToID("_Menge"), Farbe = Shader.PropertyToID("_Farbe"), Sonnenfarbe = Shader.PropertyToID("_Sonne"), Himmel = Shader.PropertyToID("_Himmel"),
            Licht = Shader.PropertyToID("_Licht"), Durch = Shader.PropertyToID("_Durch"), BlitzFarbe = Shader.PropertyToID("_Blitz"), BlitzOrt = Shader.PropertyToID("_BlitzOrt"), Wind = Shader.PropertyToID("_Wind"),
            Schatten = Shader.PropertyToID("_Schatten"), Frost = Shader.PropertyToID("_Frost"), Nass = Shader.PropertyToID("_Nass"), Fort = Shader.PropertyToID("_Fort"), Ort = Shader.PropertyToID("_Ort"), Zelle = Shader.PropertyToID("_Zelle"),
            Auf = Shader.PropertyToID("_Auf"), Kopf = Shader.PropertyToID("_Kopf"), Helle = Shader.PropertyToID("_Helle"), Reif = Shader.PropertyToID("_Reif");

        void Awake()
        {
            Da = this;
            von = nach = jetzt = WetterStimmung.Von(Wetter.Sonne);
            Texture2D bWolke = Bild("Wolke", TextureWrapMode.Clamp), bRausch = Bild("Rausch", TextureWrapMode.Repeat), bZeichen = Bild("Symbole", TextureWrapMode.Clamp);

            wolkenNetz = WetterNetz.Wolken(Wolkenzahl, Ballen, out mitten, out ballen, out tempo);
            abstand = new float[mitten.Length]; folge = new int[mitten.Length]; dreiecke = new int[mitten.Length * 6];
            wolken = Baue("Wolken", "Wolke", wolkenNetz, bWolke);

            Mesh fall = WetterNetz.Fall(3400);
            regen = Baue("Regen", "Fall", fall);
            schnee = Baue("Schnee", "Fall", WetterNetz.Fall(1500));
            Zahlen(regen, ("_Radius", 6.5f), ("_Hoehe", 3.0f), ("_Tempo", 1f), ("_Breite", 0.006f), ("_Laenge", 0.30f), ("_Deckung", 0.42f), ("_Taumel", 0f));
            Zahlen(schnee, ("_Radius", 7.0f), ("_Hoehe", 3.3f), ("_Tempo", 1f), ("_Breite", 0.020f), ("_Laenge", 0f), ("_Deckung", 0.85f), ("_Taumel", 0.13f));
            schnee?.stoff.SetVector(Farbe, new Vector4(88f, 94f, 104f, 1f));

            ringe = Baue("Ringe", "Ringe", WetterNetz.Ringe(190));
            nebel = Baue("Nebel", "Nebel", WetterNetz.Nebellagen(), bRausch);
            schleier = Baue("Schleier", "Schleier", WetterNetz.Kasten(7.7f, -0.6f, 3.4f), bRausch);
            wuermchen = Baue("Glühwürmchen", "Funke", WetterNetz.Funken(110, 5.4f, 0.45f, 0.95f, 0.050f, 0.55f));
            glitzer = Baue("Glitzern", "Funke", WetterNetz.Funken(320, 6.9f, 0f, 1f, 0.050f, 1f, null, 8));
            wirbel = Baue("Lichtwirbel", "Funke", WetterNetz.Funken(260, 1f, 0f, 1f, 0.055f, 0.5f, null, 12));
            zeichen = Baue("Wetterzeichen", "Zeichen", WetterNetz.Tafel(), bZeichen);
            moewen = Baue("Möwen", "Moewe", WetterNetz.Moewen(6));
            Zahlen(glitzer, ("_Art", 1f));
            Zahlen(wirbel, ("_Art", 2f));
            Zahlen(zeichen, ("_Groesse", 1.0f));
            wuermchen?.stoff.SetVector(Farbe, new Vector4(420f, 560f, 90f, 1f));
            glitzer?.stoff.SetVector(Farbe, new Vector4(420f, 520f, 640f, 1f));

            blitzNetz = WetterNetz.Blitz(Vector3.up * 3f, Vector3.zero, null);
            blitz = Baue("Blitz", "Strahl", blitzNetz);
            blitz?.stoff.SetVector(Farbe, new Vector4(620f, 740f, 1150f, 1f));
            for (int i = 0; i < Schnuppen; i++)
            {
                schweifNetz[i] = WetterNetz.Schnuppe(Vector3.up * 5f, Vector3.zero, null);
                schweif[i] = Baue("Sternschnuppe " + (i + 1), "Strahl", schweifNetz[i]);
                einschlag[i] = Baue("Einschlag " + (i + 1), "Funke", WetterNetz.Funken(26, 1f, 0f, 1f, 0.05f, 0.45f, null, 30 + i));
                schweif[i]?.stoff.SetVector(Farbe, new Vector4(560f, 760f, 1250f, 1f));
                Zahlen(schweif[i], ("_Schweif", 0.34f));
                einschlag[i]?.stoff.SetVector(Farbe, new Vector4(380f, 560f, 900f, 1f));
                Zahlen(einschlag[i], ("_Art", 3f));
            }
            foreach (Teil t in new[] { wolken, regen, schnee, ringe, nebel, schleier, wuermchen, glitzer, wirbel, zeichen, moewen, blitz }) Zeig(t, false);
            for (int i = 0; i < Schnuppen; i++) { Zeig(schweif[i], false); Zeig(einschlag[i], false); }
        }

        void OnDestroy()
        {
            if (sonne != null) { sonne.intensity = sonneStart; sonne.color = farbeStart; sonne.colorTemperature = kelvinStart; sonne.transform.SetPositionAndRotation(ortStart, drehungStart); }
            if (kerzen != null) for (int i = 0; i < kerzen.Length; i++) if (kerzen[i] != null) kerzen[i].intensity = kerzenStart[i];
            foreach (UnityEngine.Object o in eigenes) if (o != null) Destroy(o);
            if (Da == this) Da = null;
        }

        // ---------- Aufbau ----------

        /// <summary>PNG aus Resources, linear geladen (Wölbung und Dicke sind keine Farben).</summary>
        Texture2D Bild(string name, TextureWrapMode rand)
        {
            TextAsset t = Resources.Load<TextAsset>("InselWetter/" + name);
            if (t == null) return null;
            Texture2D b = new Texture2D(2, 2, TextureFormat.RGBA32, true, true) { name = name, hideFlags = HideFlags.DontSave };
            b.LoadImage(t.bytes, true);
            b.wrapMode = rand;
            b.filterMode = FilterMode.Trilinear;
            b.anisoLevel = 4;
            eigenes.Add(b);
            return b;
        }

        Teil Baue(string name, string shader, Mesh netz, Texture2D bild = null)
        {
            eigenes.Add(netz);
            Shader s = Resources.Load<Shader>("InselWetter/" + shader);
            if (s == null || !s.isSupported) return null;
            GameObject g = new GameObject(name) { layer = gameObject.layer };
            g.transform.SetParent(transform, false);
            g.AddComponent<MeshFilter>().sharedMesh = netz;
            Teil t = new Teil { stoff = new Material(s) { name = name, hideFlags = HideFlags.DontSave }, bild = g.AddComponent<MeshRenderer>() };
            eigenes.Add(t.stoff);
            if (bild != null) t.stoff.SetTexture("_Bild", bild);
            t.bild.sharedMaterial = t.stoff;
            t.bild.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            t.bild.receiveShadows = false;
            t.bild.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            t.bild.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            t.bild.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
            return t;
        }

        static void Zahlen(Teil t, params (string name, float wert)[] werte) { if (t != null) foreach ((string name, float wert) w in werte) t.stoff.SetFloat(w.name, w.wert); }
        static bool Zeig(Teil t, bool an) { if (t == null) return false; if (t.bild.enabled != an) t.bild.enabled = an; return an; }

        // ---------- Aufrufe von außen ----------

        /// <summary>Sofort umstellen.</summary>
        public void Setze(Wetter w)
        {
            wetter = w;
            von = nach = jetzt = WetterStimmung.Von(w);
            misch = 1f;
            Klang.Wetterbett(w);
        }

        /// <summary>WetterWechsel und WetterGerufen: Wolken ziehen auf, Licht blendet über.</summary>
        public IEnumerator Spiele(Ereignis e, float tempo)
        {
            if (e == null) yield break;
            tempo = Mathf.Max(0.1f, tempo);
            float warte;
            if (e.was == Was.WetterWechsel)
            {
                von = jetzt; nach = WetterStimmung.Von(e.wetter); misch = 0f; dauer = warte = 2f / tempo;
                if (e.wetter == Wetter.Sturm && wetter != Wetter.Sturm) naechsterBlitz = 1.2f / tempo;
                if (e.wetter == Wetter.Sterne) naechsteSchnuppe = 1.4f / tempo;
                wetter = e.wetter;
                Klang.Wetterbett(wetter);
            }
            else if (e.was == Was.WetterGerufen)
            {
                rufZeit = 0f; rufDauer = warte = 1.6f / tempo;
                Color f = WetterStimmung.Zeichenfarbe(e.wetter);
                zeichen?.stoff.SetVector(Farbe, f * 0.45f);
                zeichen?.stoff.SetFloat(Zelle, (int)e.wetter);
                wirbel?.stoff.SetVector(Farbe, f * 1.4f);
                Klang.Spiel(Ton.HoloAuf);
            }
            else yield break;
            for (float t = 0f; t < warte; t += Time.deltaTime) yield return null;
        }

        /// <summary>Glühwürmchen über diese Orte setzen (Mitten der Waldfelder). Ohne Aufruf schweben sie über der ganzen Insel.</summary>
        public void Waelder(IList<Vector3> orte)
        {
            if (wuermchen == null || orte == null || orte.Count == 0) return;
            Mesh m = WetterNetz.Funken(Mathf.Min(160, 12 * orte.Count), 1f, 0f, 1f, 0.050f, 0.55f, orte);
            eigenes.Add(m);
            wuermchen.bild.GetComponent<MeshFilter>().sharedMesh = m;
        }

        /// <summary>Ein Blitz schlägt an diesem Ort ein, mit Lichtzucken und Donner. Auch für den Zauber (BlitzSchlag) gedacht.</summary>
        public void Blitze(Vector3 ziel, float donner = 0.9f)
        {
            Vector2 weg = Random.insideUnitCircle * 0.8f;
            blitzOrt = ziel;
            blitzZeit = 0f;
            WetterNetz.Blitz(new Vector3(ziel.x + weg.x, 3.0f, ziel.z + weg.y), ziel, blitzNetz);
            donnerOrt = ziel; donnerLaut = donner; donnerIn = donner > 0.8f ? 0.08f : Random.Range(0.25f, 0.8f);
        }

        // ---------- Ablauf ----------

        void Update()
        {
            float dt = Time.deltaTime;
            sekunde += dt;
            if (misch < 1f)
            {
                misch = Mathf.Min(1f, misch + dt / Mathf.Max(0.05f, dauer));
                jetzt = WetterStimmung.Misch(von, nach, misch * misch * (3f - 2f * misch));
            }
            boe = Mathf.PerlinNoise(sekunde * 0.45f, 3.7f); // Böen im Sturm
            zeitWolken += dt * jetzt.tempo * (jetzt.blitze > 0.5f ? 0.7f + 0.8f * boe : 1f);
            zeitRegen += dt * jetzt.fall;
            zeitSchnee += dt * 0.55f;

            float zucken = Blitzlauf(dt);
            Beleuchte(zucken);
            Himmelsbild(zucken);
            Sternschnuppen(dt);
            Rufen(dt);
            if (jetzt.wolken > 0.01f && (sortierIn -= dt) <= 0f) { sortierIn = 0.12f; Sortiere(); }
        }

        void MerkeLicht()
        {
            Katalog k = Katalog.Da;
            if (k == null) return;
            if (sonne == null && k.sonne != null)
            {
                sonne = k.sonne; sonneStart = sonne.intensity; farbeStart = sonne.color; kelvinStart = sonne.colorTemperature; drehungStart = sonne.transform.rotation; ortStart = sonne.transform.position;
            }
            if (kerzen == null && k.kerzen != null && k.kerzen.Length > 0)
            {
                kerzen = k.kerzen; kerzenStart = new float[kerzen.Length];
                for (int i = 0; i < kerzen.Length; i++) kerzenStart[i] = kerzen[i] != null ? kerzen[i].intensity : 0f;
            }
        }

        void Beleuchte(float zucken)
        {
            MerkeLicht();
            if (sonne != null)
            {
                sonne.intensity = sonneStart * jetzt.sonne * Mathf.Max(0f, HubWerte.Zahl("licht", 1f)) * (1f + 1.1f * zucken);
                Color f = jetzt.ton;
                if (sonne.useColorTemperature) sonne.colorTemperature = jetzt.kelvin;
                else { Color w = Mathf.CorrelatedColorTemperatureToRGB(jetzt.kelvin); f *= w / Mathf.Max(0.01f, w.maxColorComponent); }
                f *= farbeStart; f.a = 1f;
                sonne.color = f;
                Quaternion d = Quaternion.AngleAxis(jetzt.drehung, Vector3.up) * Quaternion.AngleAxis(jetzt.neigung, drehungStart * Vector3.right);
                sonne.transform.rotation = d * drehungStart;
                if (sonne.type != LightType.Directional) sonne.transform.position = d * ortStart; // Lampe über dem Tisch wandert mit
            }
            if (kerzen != null)
            {
                float regler = Mathf.Max(0f, HubWerte.Zahl("kerzen", 1f)) * jetzt.kerzen;
                for (int i = 0; i < kerzen.Length; i++)
                {
                    if (kerzen[i] == null) continue;
                    float ruhig = Mathf.PerlinNoise(sekunde * 1.3f, i * 7.3f), schnell = Mathf.PerlinNoise(sekunde * 7.5f, 50f + i * 3.1f), zug = Mathf.Max(0f, Mathf.PerlinNoise(sekunde * 0.35f, 90f + i) - 0.62f);
                    kerzen[i].intensity = kerzenStart[i] * regler * (0.94f + 0.10f * ruhig + 0.05f * (schnell - 0.5f) - 0.7f * zug * schnell);
                }
            }
        }

        static Vector4 Mal(Color c, float f) => new Vector4(c.r * f, c.g * f, c.b * f, 1f);

        void Himmelsbild(float zucken)
        {
            Vector3 zumLicht = sonne != null ? -sonne.transform.forward : new Vector3(0.5f, 0.7f, 0.4f).normalized;
            Vector4 blitzHell = new Vector4(190f, 225f, 330f, 0f) * zucken;
            Vector4 wo = blitzOrt; wo.y = 2.9f;
            float regler = Mathf.Max(0f, HubWerte.Zahl("licht", 1f));

            if (Zeig(wolken, jetzt.wolken > 0.01f))
            {
                Material m = wolken.stoff;
                m.SetFloat(Zeit, zeitWolken); m.SetFloat(Menge, jetzt.wolken); m.SetFloat(Durch, jetzt.durch);
                m.SetVector(Sonnenfarbe, Mal(jetzt.wolkeHell, regler)); m.SetVector(Himmel, Mal(jetzt.wolkeDunkel, regler)); m.SetVector(Licht, zumLicht);
                m.SetVector(BlitzFarbe, blitzHell); m.SetVector(BlitzOrt, wo);
            }
            if (Zeig(regen, jetzt.regen > 0.01f))
            {
                float s = jetzt.schraege * (jetzt.blitze > 0.01f ? 0.55f + 0.9f * boe : 1f);
                regen.stoff.SetFloat(Zeit, zeitRegen); regen.stoff.SetFloat(Menge, jetzt.regen); regen.stoff.SetVector(Wind, new Vector4(s, 0f, s * 0.45f, 0f)); regen.stoff.SetVector(Farbe, Mal(jetzt.regenFarbe, 1f + 0.8f * zucken));
            }
            if (Zeig(ringe, jetzt.regen > 0.01f)) { ringe.stoff.SetFloat(Zeit, sekunde); ringe.stoff.SetFloat(Menge, jetzt.regen); }
            if (Zeig(schnee, jetzt.schnee > 0.01f)) { schnee.stoff.SetFloat(Zeit, zeitSchnee); schnee.stoff.SetFloat(Menge, jetzt.schnee); schnee.stoff.SetVector(Wind, new Vector4(0.16f, 0f, 0.08f, 0f)); }
            if (Zeig(nebel, jetzt.nebel > 0.01f))
            {
                nebel.stoff.SetFloat(Zeit, sekunde * 1.6f); nebel.stoff.SetFloat(Menge, jetzt.nebel); nebel.stoff.SetVector(Licht, zumLicht);
                nebel.stoff.SetVector(Sonnenfarbe, new Vector4(66f, 52f, 39f, 1f) * regler); nebel.stoff.SetVector(Himmel, new Vector4(23f, 26f, 31f, 1f) * regler);
            }
            if (Zeig(schleier, jetzt.schatten > 0.01f || jetzt.reif > 0.01f || jetzt.naesse > 0.01f || zucken > 0.01f))
            {
                Material m = schleier.stoff;
                m.SetFloat(Zeit, zeitWolken); m.SetFloat(Schatten, jetzt.schatten); m.SetFloat(Frost, jetzt.reif); m.SetFloat(Nass, jetzt.naesse);
                m.SetVector(Reif, new Vector4(56f, 66f, 80f, 1f) * regler); m.SetVector(BlitzFarbe, new Vector4(8f, 10f, 16f, 0f) * zucken); m.SetVector(BlitzOrt, blitzOrt);
            }
            if (Zeig(wuermchen, jetzt.gluehwuermchen > 0.01f)) { wuermchen.stoff.SetFloat(Zeit, sekunde); wuermchen.stoff.SetFloat(Menge, jetzt.gluehwuermchen); }
            if (Zeig(glitzer, jetzt.glitzer > 0.01f)) { glitzer.stoff.SetFloat(Zeit, sekunde); glitzer.stoff.SetFloat(Menge, jetzt.glitzer); }
            if (Zeig(moewen, jetzt.moewen > 0.02f)) { moewen.stoff.SetFloat(Zeit, sekunde); moewen.stoff.SetFloat(Menge, jetzt.moewen); }
        }

        /// <summary>Blitze im Sturm und auf Zuruf. Liefert das Zucken 0 bis 1: ein heller Schlag, ein schwächeres Nachleuchten, nie Dauerflackern.</summary>
        float Blitzlauf(float dt)
        {
            if (jetzt.blitze > 0.6f && (naechsterBlitz -= dt) <= 0f)
            {
                naechsterBlitz = Random.Range(4f, 9f);
                float w = Random.value * 6.2832f, r = Random.Range(6.0f, 7.1f); // ins Meer
                Blitze(new Vector3(r * Mathf.Cos(w), 0f, r * Mathf.Sin(w)), Random.Range(0.45f, 0.78f));
            }
            if (donnerIn >= 0f && (donnerIn -= dt) < 0f) Klang.Spiel(Ton.Donner, donnerLaut, donnerOrt);
            float z = 0f;
            if (blitzZeit >= 0f)
            {
                blitzZeit += dt;
                z = Mathf.Exp(-blitzZeit * 16f) + (blitzZeit > 0.16f ? 0.55f * Mathf.Exp(-(blitzZeit - 0.16f) * 7f) : 0f);
                if (blitzZeit > 0.75f) { blitzZeit = -1f; z = 0f; }
            }
            if (Zeig(blitz, blitzZeit >= 0f)) { blitz.stoff.SetFloat(Helle, Mathf.Min(1f, z * 1.3f)); blitz.stoff.SetFloat(Kopf, Mathf.Clamp01(blitzZeit / 0.05f + 0.2f)); }
            return z;
        }

        void Sternschnuppen(float dt)
        {
            if (jetzt.schnuppen > 0.6f && (naechsteSchnuppe -= dt) <= 0f)
            {
                naechsteSchnuppe = Random.Range(1.6f, 4.2f);
                int i = Array.FindIndex(schweifZeit, t => t < 0f);
                if (i >= 0 && schweif[i] != null)
                {
                    float w = Random.value * 6.2832f, a = w + Mathf.PI + Random.Range(-0.7f, 0.7f), r = Random.Range(6.7f, 7.2f);
                    Vector3 ziel = new Vector3(r * Mathf.Cos(w), 0.05f, r * Mathf.Sin(w)), start = new Vector3(8.5f * Mathf.Cos(a), Random.Range(3.6f, 4.8f), 8.5f * Mathf.Sin(a));
                    WetterNetz.Schnuppe(start, ziel, schweifNetz[i]);
                    einschlag[i]?.stoff.SetVector(Ort, ziel);
                    schweifZeit[i] = 0f;
                }
            }
            const float Flug = 1.25f, Verglueh = 0.8f;
            for (int i = 0; i < Schnuppen; i++)
            {
                if (schweifZeit[i] >= 0f && (schweifZeit[i] += dt) > Flug + Verglueh) schweifZeit[i] = -1f;
                float t = schweifZeit[i];
                if (Zeig(schweif[i], t >= 0f && t < Flug + 0.45f))
                {
                    float k = t / Flug;
                    schweif[i].stoff.SetFloat(Kopf, k); schweif[i].stoff.SetFloat(Helle, Mathf.Clamp01(k * 5f) * (0.75f + 0.25f * Mathf.Sin(t * 60f)));
                }
                if (Zeig(einschlag[i], t > Flug)) einschlag[i].stoff.SetFloat(Fort, (t - Flug) / Verglueh);
            }
        }

        void Rufen(float dt)
        {
            if (rufZeit >= 0f && (rufZeit += dt / Mathf.Max(0.05f, rufDauer)) > 1.25f) rufZeit = -1f;
            bool an = rufZeit >= 0f;
            if (Zeig(wirbel, an)) { wirbel.stoff.SetFloat(Fort, rufZeit); wirbel.stoff.SetVector(Ort, new Vector4(0f, 0.2f, 0f, 0f)); }
            float auf = Mathf.SmoothStep(0f, 1f, (rufZeit - 0.35f) / 0.25f) * Mathf.SmoothStep(1f, 0f, (rufZeit - 0.98f) / 0.27f);
            if (Zeig(zeichen, an && auf > 0f)) { zeichen.stoff.SetFloat(Auf, auf); zeichen.stoff.SetVector(Ort, new Vector4(0f, 2.95f + 0.12f * rufZeit, 0f, 0f)); }
        }

        /// <summary>Ferne Ballen zuerst zeichnen, sonst liegen hintere Wolken vor den vorderen.</summary>
        void Sortiere()
        {
            Camera c = Camera.main;
            if (c == null || wolken == null) return;
            Vector3 k = c.transform.position;
            for (int i = 0; i < mitten.Length; i++)
            {
                float w = zeitWolken * tempo[i], s = Mathf.Sin(w), o = Mathf.Cos(w);
                Vector3 p = mitten[i] + ballen[i];
                abstand[i] = -(new Vector3(p.x * o - p.z * s, p.y, p.x * s + p.z * o) - k).sqrMagnitude;
                folge[i] = i;
            }
            Array.Sort(abstand, folge);
            for (int i = 0, j = 0; i < folge.Length; i++)
            {
                int e = folge[i] * 4;
                dreiecke[j++] = e; dreiecke[j++] = e + 2; dreiecke[j++] = e + 1; dreiecke[j++] = e; dreiecke[j++] = e + 3; dreiecke[j++] = e + 2;
            }
            wolkenNetz.SetTriangles(dreiecke, 0, false);
        }
    }
}
