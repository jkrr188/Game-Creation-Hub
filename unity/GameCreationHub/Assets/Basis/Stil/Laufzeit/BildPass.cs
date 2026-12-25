using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Stil
{
    /// Rechnet den Stil nach der Nachbearbeitung über das fertige Bild: erst in ein eigenes (bei Retro kleines) Bild, dann scharf zurück.
    /// Legt Stil.Schalter zur Laufzeit an, in der Szene ist davon nichts gespeichert.
    [System.Serializable]
    public class BildPass : CustomPass
    {
        static readonly int QUELLE = Shader.PropertyToID("_StilQuelle"), TIEFE = Shader.PropertyToID("_StilTiefe"), MASS = Shader.PropertyToID("_StilMass"), TIEFE_MASS = Shader.PropertyToID("_StilTiefeMass"), TON = Shader.PropertyToID("_StilTon"), NEON = Shader.PropertyToID("_StilNeon");
        const int HOCH = 3;

        public Material stoff;
        /// Durchgang in StilBild.shader: 0 Retro, 1 Comic, 2 Neon
        public int durchgang;
        /// Gewünschte Bildzeilen, 0 = volle Auflösung
        public int zeilen;
        /// Farbstufen je Kanal minus 1: 31 = 15 Bit
        public float stufen = 31;
        /// Sättigung, Kontrast, Randabdunklung, Dithering
        public Vector4 ton = new(1, 1, 0, 1);
        /// Neon: Laub beruhigen, Leuchtfarben behalten, Himmel dämpfen
        public Vector4 neon;
        RTHandle klein;

        protected override bool executeInSceneView => false;

        /// Kantenlänge eines groben Bildpunkts: immer ganze Bildpunkte, sonst werden manche breiter als andere
        public static int Kante(int hoehe, int zeilen) => zeilen > 0 ? Mathf.Max(1, Mathf.RoundToInt(hoehe / (float)zeilen)) : 1;

        protected override void Execute(CustomPassContext ctx)
        {
            if (!stoff) return;
            var kam = ctx.hdCamera.camera;
            int b = kam.pixelWidth, h = kam.pixelHeight, f = Kante(h, zeilen), kb = (b + f - 1) / f, kh = (h + f - 1) / f;
            if (klein == null || klein.rt == null || klein.rt.width != kb || klein.rt.height != kh)
            {
                klein?.Release();
                klein = RTHandles.Alloc(kb, kh, TextureXR.slices, colorFormat: GraphicsFormat.R8G8B8A8_SRGB, dimension: TextureXR.dimension, name: "StilKlein");
            }
            var p = ctx.propertyBlock;
            p.SetTexture(QUELLE, ctx.cameraColorBuffer);
            p.SetTexture(TIEFE, ctx.cameraDepthBuffer);
            p.SetVector(MASS, new Vector4(b, h, f, stufen));
            // Die Farbe ist hier schon auf Monitorgröße hochgerechnet, die Tiefe nicht
            float s = DynamicResolutionHandler.instance.GetCurrentScale();
            p.SetVector(TIEFE_MASS, new Vector4(Mathf.Ceil(b * s), Mathf.Ceil(h * s)));
            p.SetVector(TON, ton);
            p.SetVector(NEON, neon);
            CoreUtils.SetRenderTarget(ctx.cmd, klein);
            CoreUtils.DrawFullScreen(ctx.cmd, stoff, p, durchgang);
            p.SetTexture(QUELLE, klein);
            CoreUtils.SetRenderTarget(ctx.cmd, ctx.cameraColorBuffer);
            CoreUtils.DrawFullScreen(ctx.cmd, stoff, p, HOCH);
        }

        protected override void Cleanup() { klein?.Release(); klein = null; }
    }
}
