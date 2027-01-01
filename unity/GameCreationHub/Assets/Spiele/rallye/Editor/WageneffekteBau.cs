using UnityEditor;
using UnityEngine;

namespace Rallye
{
    /// Stoffe für Laufzeit/Wageneffekte.cs. Sie müssen gespeichert am Wagen hängen, sonst fehlen die Shader im fertigen Programm
    public static class WageneffekteBau
    {
        const string BLITZ = "Assets/Basis/Kampf/Texturen/blitz.png", STAUB = "Assets/Spiele/motocross/Texturen/staub.png";

        /// Aufruf in RallyeAuto.Baue, solange der Wagen noch kein Geist ist
        public static void Baue(Wagen w)
        {
            // Nur laden: Die Einstellungen des Bilds gehören WaffenBau
            var bild = AssetDatabase.LoadAssetAtPath<Texture2D>(BLITZ);
            if (!bild || !Shader.Find("Basis/Blitz") || !Shader.Find("Basis/Staub")) { Debug.LogError("RALLYE Auspuffflamme: blitz.png oder Shader fehlt"); return; }
            // Kanal: G = Zunge, B = Schein. Reihenfolge wie Wageneffekte.Flammennetz
            Material Feuer(string n, Vector4 kanal, float nits, string farbe)
            {
                var x = Stoffe.Neu("auspuff_" + n, "Basis/Blitz");
                x.SetTexture("_Bild", bild);
                x.SetVector("_Kanal", kanal);
                x.SetFloat("_Nits", nits);
                x.SetColor("_Farbe", Stoffe.Hex(farbe));
                x.enableInstancing = false;
                EditorUtility.SetDirty(x); // kein ValidateMaterial: Das kennt nur HDRPs eigene Shader
                return x;
            }
            Vector4 zunge = new(0, 1, 0, 0), schein = new(0, 0, 1, 0);
            w.flammenStoff = new[] { Feuer("zunge", zunge, 42000, "#ff7a22"), Feuer("zunge_blau", zunge, 60000, "#3f6cff"), Feuer("schein", schein, 9000, "#ff8a35"), Feuer("kern", schein, 30000, "#4a78ff") };

            var r = w.rauchStoff = Stoffe.Neu("auspuff_rauch", "Basis/Staub");
            r.SetTexture("_Bild", Stoffe.Tex(STAUB, linear: true, klemmen: true, strom: false));
            r.SetColor("_Farbe", new Color(.34f, .34f, .36f));
            r.SetFloat("_Dichte", .55f);
            r.SetFloat("_Weich", .3f);
            r.SetFloat("_Nah", .8f);
            r.SetFloat("_Glut", .6f);
            r.enableInstancing = false;
            EditorUtility.SetDirty(r);

            // Die Glut der Bremsscheiben läuft über einen MaterialPropertyBlock, den kennt der GPU-Zeichner nicht
            var ohneGpu = System.Type.GetType("UnityEngine.Rendering.DisallowGPUDrivenRendering, Unity.RenderPipelines.GPUDriven.Runtime");
            if (ohneGpu == null) Debug.LogWarning("RALLYE DisallowGPUDrivenRendering nicht gefunden: Räder laufen über den GPU-Zeichner");
            else foreach (var rad in w.raeder) if (rad && rad.GetComponent<MeshRenderer>() && !rad.GetComponent(ohneGpu)) rad.gameObject.AddComponent(ohneGpu);
            EditorUtility.SetDirty(w);
        }
    }
}
