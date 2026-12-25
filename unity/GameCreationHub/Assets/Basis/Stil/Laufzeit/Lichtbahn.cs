using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stil
{
    /// Leuchtendes Band hinter einem Fahrzeug, nur im Stil Neon. Angehängt vom Szenenbau mit StilNeon.Bahn(…), Kopien des Fahrzeugs nehmen es mit.
    /// In den anderen Stilen ist das Bauteil abgeschaltet und legt nichts an: keine Rechnung, kein Netz, kein Objekt.
    [DefaultExecutionOrder(500)]
    public class Lichtbahn : MonoBehaviour
    {
        /// Wo die Bänder am Fahrzeug beginnen, knapp über dem Boden
        public Vector3[] punkte = { new(0, .03f, -.7f) };
        public float hoch = .3f, breit = .14f;
        /// Sekunden, bis das Band an einer Stelle verloschen ist
        public float dauer = 1.4f;
        /// Autos fahren auch rückwärts: Dann läge das Band vor der Frontscheibe
        public bool nurVorwaerts;
        public Color farbe = new(1, .55f, .08f);
        /// Gespeichertes Material, damit der Shader im fertigen Programm ist
        public Material stoff;

        /// Zum Messen: „-ohnebahn“ lässt die Bänder weg
        static readonly bool AUSGELASSEN = Array.IndexOf(Environment.GetCommandLineArgs(), "-ohnebahn") >= 0;
        const float AN = 3, AUS = 1.5f; // m/s
        static readonly int FARBE = Shader.PropertyToID("_UnlitColor");
        [NonSerialized] Lichtband[] baender;
        [NonSerialized] Vector3[] ecken;
        [NonSerialized] Mesh netz;
        [NonSerialized] MeshRenderer bild;
        [NonSerialized] MaterialPropertyBlock block;
        [NonSerialized] Vector3 letzter;
        [NonSerialized] float tempo;
        [NonSerialized] bool da, zieht;

        void Awake()
        {
            Schalter.Gewechselt += Stelle;
            Stelle(Schalter.Aktuell);
        }
        void OnDestroy()
        {
            Schalter.Gewechselt -= Stelle;
            if (bild) Destroy(bild.gameObject);
            if (netz) Destroy(netz);
        }
        void Stelle(string stil) => enabled = stil == Schalter.NEON && !AUSGELASSEN;

        // Auch beim Ausblenden des Fahrzeugs: Danach beginnt ein neues Band
        void OnDisable()
        {
            da = zieht = false;
            if (baender != null) foreach (var b in baender) b.Loesche();
            if (bild) bild.enabled = false;
        }

        /// Farbe setzen. ersatz gilt, wenn die erste fast schwarz ist
        public void Faerbe(Color f, Color? ersatz = null)
        {
            farbe = ersatz != null && f.maxColorComponent < .25f ? ersatz.Value : f;
            if (bild) Male();
        }

        /// Kräftige Leuchtfarbe zum Lack, linear. Weiß und Grau werden kühles Weiß, dunkles Blau und Violett heller
        public static Vector4 Leuchtfarbe(Color f)
        {
            Color.RGBToHSV(f, out float ton, out float satt, out float hell);
            // Orange wird im Neon-Bild beige, weil es wie sonnige Erde aussieht. Als Gelb leuchtet das Band
            if (ton > .03f && ton < .148f) ton = .148f;
            var c = satt < .2f || hell < .12f ? new Color(.62f, .80f, 1) : Color.HSVToRGB(ton, Mathf.Max(satt, .92f), 1).linear;
            float l = .2126f * c.r + .7152f * c.g + .0722f * c.b;
            if (l < .16f) c = Color.Lerp(c, Color.white, (.16f - l) / (1 - l));
            return new Vector4(c.r, c.g, c.b, 1) * 1.9f;
        }
        void Male()
        {
            block ??= new MaterialPropertyBlock();
            block.SetVector(FARBE, Leuchtfarbe(farbe));
            bild.SetPropertyBlock(block);
        }

        void Baue()
        {
            int z = punkte.Length, r = Lichtband.PUNKTE * 3;
            baender = new Lichtband[z];
            ecken = new Vector3[z * r];
            var t = new List<int>();
            for (int i = 0; i < z; i++)
            {
                baender[i] = new Lichtband();
                for (int k = 0; k < Lichtband.PUNKTE - 1; k++) Lichtband.Flaechen(t, i * r + k * 3, i * r + k * 3 + 3);
            }
            netz = new Mesh { name = "Lichtbahn" };
            netz.MarkDynamic();
            netz.SetVertices(ecken);
            netz.SetTriangles(t, 0);
            // Die Ecken stehen in Weltmaßen, deshalb hängt das Bild nicht am Fahrzeug
            var o = new GameObject("Lichtbahn " + name) { layer = gameObject.layer };
            o.AddComponent<MeshFilter>().sharedMesh = netz;
            bild = o.AddComponent<MeshRenderer>();
            bild.sharedMaterial = stoff;
            bild.shadowCastingMode = ShadowCastingMode.Off;
            bild.receiveShadows = false;
            bild.lightProbeUsage = LightProbeUsage.Off;
            bild.reflectionProbeUsage = ReflectionProbeUsage.Off;
            bild.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
            bild.enabled = false;
            Male();
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime, jetzt = Time.time;
            if (dt <= 0 || !stoff) return;
            if (!bild) Baue();
            var ort = transform.position;
            var weg = ort - letzter;
            // Zurückgesetzt, Neustart, neu eingeblendet: weiter, als man in einem Bild fahren kann
            bool riss = !da || weg.sqrMagnitude > (1.5f + 70 * dt) * (1.5f + 70 * dt);
            float v = riss ? 0 : (nurVorwaerts ? Vector3.Dot(weg, transform.forward) : weg.magnitude) / dt;
            tempo = riss ? 0 : Mathf.Lerp(tempo, v, 1 - Mathf.Exp(-12 * dt));
            letzter = ort;
            da = true;
            zieht = tempo > (zieht ? AUS : AN);

            Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
            bool leer = true;
            for (int i = 0; i < baender.Length; i++)
            {
                var b = baender[i];
                b.Folge(transform.TransformPoint(punkte[i]), jetzt, dauer, zieht, riss);
                leer &= b.Leer;
            }
            if (bild.enabled == leer) bild.enabled = !leer;
            if (leer) return;
            for (int i = 0; i < baender.Length; i++) baender[i].Ecken(ecken, i * Lichtband.PUNKTE * 3, jetzt, dauer, hoch, breit, ref min, ref max);
            netz.SetVertices(ecken, 0, ecken.Length, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
            var rahmen = new Bounds();
            rahmen.SetMinMax(min - Vector3.one * (hoch + breit), max + Vector3.one * (hoch + breit));
            netz.bounds = rahmen;
        }
    }
}
