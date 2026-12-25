using System.Collections.Generic;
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
        static readonly int QUELLE = Shader.PropertyToID("_StilQuelle"), TIEFE = Shader.PropertyToID("_StilTiefe"), MASS = Shader.PropertyToID("_StilMass"), TIEFE_MASS = Shader.PropertyToID("_StilTiefeMass"), TON = Shader.PropertyToID("_StilTon"), NEON = Shader.PropertyToID("_StilNeon"), GEGNER = Shader.PropertyToID("_StilGegner"), GEGNER_DA = Shader.PropertyToID("_StilGegnerDa");
        const int HOCH = 3, FEINDE = 5, NEONBILD = 2;

        public Material stoff;
        /// Durchgang in StilBild.shader: 0 Retro, 1 Comic, 2 Neon
        public int durchgang;
        /// Gewünschte Bildzeilen, 0 = volle Auflösung
        public int zeilen;
        /// Farbstufen je Kanal minus 1: 31 = 15 Bit
        public float stufen = 31;
        /// Sättigung, Kontrast, Randabdunklung, Dithering
        public Vector4 ton = new(1, 1, 0, 1);
        /// Neon: Laub beruhigen, Leuchtfarben behalten, Himmel dämpfen, hohes Gras beruhigen
        public Vector4 neon;
        RTHandle klein, feinde;
        readonly Dictionary<Kampf.Gegner, Renderer[]> koerper = new();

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
            if (durchgang == NEONBILD) p.SetFloat(GEGNER_DA, Gegner(ctx, p, b, h) ? 1 : 0);
            CoreUtils.SetRenderTarget(ctx.cmd, klein);
            CoreUtils.DrawFullScreen(ctx.cmd, stoff, p, durchgang);
            p.SetTexture(QUELLE, klein);
            CoreUtils.SetRenderTarget(ctx.cmd, ctx.cameraColorBuffer);
            CoreUtils.DrawFullScreen(ctx.cmd, stoff, p, HOCH);
        }

        static int Teile(Renderer r) => (r is SkinnedMeshRenderer s ? s.sharedMesh : r.TryGetComponent(out MeshFilter f) ? f.sharedMesh : null) is { } m && m ? m.subMeshCount : 0;
        /// Neon: lebende Gegner in ein eigenes Bild zeichnen, damit sie rot leuchten können. Spiele ohne Gegner zahlen dafür nichts
        bool Gegner(CustomPassContext ctx, MaterialPropertyBlock p, int b, int h)
        {
            bool da = false;
            foreach (var g in Kampf.Lage.gegner)
            {
                if (!g || !g.Lebt) continue;
                if (!koerper.TryGetValue(g, out var teile))
                {
                    if (koerper.Count > 300) koerper.Clear(); // die Toten der letzten Wellen
                    koerper[g] = teile = System.Array.FindAll(g.GetComponentsInChildren<Renderer>(true), r => r is MeshRenderer or SkinnedMeshRenderer);
                }
                foreach (var r in teile)
                {
                    if (!r || !r.enabled || !r.isVisible) continue; // isVisible lässt auch die gerade nicht benutzten Detailstufen weg
                    if (!da)
                    {
                        da = true;
                        if (feinde == null || feinde.rt == null || feinde.rt.width != b || feinde.rt.height != h)
                        {
                            feinde?.Release();
                            feinde = RTHandles.Alloc(b, h, TextureXR.slices, colorFormat: GraphicsFormat.R8_UNorm, dimension: TextureXR.dimension, name: "StilGegner");
                        }
                        CoreUtils.SetRenderTarget(ctx.cmd, feinde, ClearFlag.Color, Color.clear);
                        ctx.cmd.SetGlobalTexture(TIEFE, ctx.cameraDepthBuffer);
                        ctx.cmd.SetGlobalVector(MASS, p.GetVector(MASS));
                        ctx.cmd.SetGlobalVector(TIEFE_MASS, p.GetVector(TIEFE_MASS));
                    }
                    int netzteile = Teile(r);
                    for (int i = 0; i < netzteile; i++) ctx.cmd.DrawRenderer(r, stoff, i, FEINDE);
                }
            }
            if (da) p.SetTexture(GEGNER, feinde); else p.SetTexture(GEGNER, TextureXR.GetBlackTexture());
            return da;
        }

        protected override void Cleanup() { klein?.Release(); klein = null; feinde?.Release(); feinde = null; koerper.Clear(); }
    }
}
