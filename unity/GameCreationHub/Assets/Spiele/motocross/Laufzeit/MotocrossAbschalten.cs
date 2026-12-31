using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

/// Zum Messen: einzelne Teile des Bildes weglassen, um zu sehen, was sie kosten
public partial class Motocross
{
    /// Reihenfolge der Messreihe (-reihe ohne Liste)
    const string REIHE = "schatten,schattentakt,kleinschatten,w60,kontakt,ssgi,ssr,ao,nebel,himmelslicht,bloom,verwischen,aufkleber,gras,natur,boden,kulisse,publikum,gegner,fahrer,staub,anzeige,ton,rechnen,prozent50,prozent64,spaethoch,bloomviertel,pixelfehler:4";

    /// Namen für -ohne und -reihe, mit Komma getrennt:
    ///   Licht    schatten kontakt ssgi ssr ao nebel himmelslicht (Spiegelsonden) bloom verwischen (Bewegungsunschärfe) aufkleber
    ///            s1024 s2048 s4096 (Auflösung je Schattenstufe) k1 k2 k3 (Schattenstufen) w40 … w160 (Schattenreichweite) bodenschatten
    ///            schattentakt (ferne Stufen wieder in jedem Bild) kleinschatten (Pfosten, Steine, Fahrbahn werfen wieder bis zum Rand): beide kosten dann mehr
    ///   Welt     gras natur boden kulisse publikum
    ///   Spiel    gegner (rechnen und zeigen) fahrer (Spieler samt Motorrad) staub anzeige ton rechnen (Spiel steht still)
    ///   Größe    prozent50 … prozent100 (gerechneter Anteil der Auflösung)
    ///   Sparen   spaethoch (Unschärfe und Bloom rechnen klein, hochgesetzt wird erst danach) bloomviertel pixelfehler:4 (Gelände gröber, gebaut mit 2): vorher ansehen, mit „-ohne spaethoch -fotos <ordner>“
    ///   Beliebig ding:<Name> (alle Objekte, deren Name so beginnt) · art:<Klasse> (alle Objekte mit dieser Komponente)
    /// Gibt zurück, wie man alles wieder einschaltet
    Action Weglassen(string was)
    {
        var zurueck = new List<Action>();
        if (string.IsNullOrEmpty(was)) return () => { };
        var v = new GameObject("Abgeschaltet").AddComponent<Volume>();
        v.isGlobal = true;
        v.priority = 1000;
        var p = v.profile = ScriptableObject.CreateInstance<VolumeProfile>();
        zurueck.Add(() => { Destroy(v.gameObject); Destroy(p); });
        T Wert<T>() where T : VolumeComponent => p.TryGet<T>(out var c) ? c : p.Add<T>();
        foreach (string w in was.Split(',')) Eins(w.Trim());
        return () => { foreach (var z in zurueck) z(); };

        void Aus(GameObject o)
        {
            if (!o || !o.activeSelf) return;
            o.SetActive(false);
            zurueck.Add(() => { if (o) o.SetActive(true); });
        }
        void Fuer<T>(Action<T> tu) where T : UnityEngine.Object { foreach (var o in FindObjectsByType<T>(FindObjectsSortMode.None)) tu(o); }
        void Bild(FrameSettingsField feld)
        {
            var hd = kamera.GetComponent<HDAdditionalCameraData>();
            var maske = hd.renderingPathCustomFrameSettingsOverrideMask.mask;
            bool galt = maske[(uint)feld], an = hd.renderingPathCustomFrameSettings.IsEnabled(feld);
            void Setze(bool gilt, bool wert)
            {
                hd.renderingPathCustomFrameSettings.SetEnabled(feld, wert);
                hd.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)feld] = gilt;
            }
            Setze(true, false);
            zurueck.Add(() => Setze(galt, an));
        }
        void Boden(Action<Terrain> tu, Action<Terrain> heil)
        {
            Fuer<Terrain>(t => { tu(t); zurueck.Add(() => { if (t) heil(t); }); });
        }
        void Eins(string w)
        {
            // Zum Ausprobieren im fertigen Programm, ohne die Strecke neu zu bauen: „-ohne kontrast:36,korrektur:.5“
            float Zahl(int ab) => float.Parse(w[ab..], System.Globalization.CultureInfo.InvariantCulture);
            if (w.StartsWith("lod:")) { float war = QualitySettings.lodBias; QualitySettings.lodBias = Zahl(4); zurueck.Add(() => QualitySettings.lodBias = war); return; }
            if (w == "hartwechsel") { Fuer<LODGroup>(g => { var war = g.fadeMode; g.fadeMode = LODFadeMode.None; zurueck.Add(() => { if (g) g.fadeMode = war; }); }); return; }
            if (w.StartsWith("kontrast:")) { Wert<ColorAdjustments>().contrast.Override(Zahl(9)); return; }
            if (w.StartsWith("korrektur:")) { Wert<Exposure>().compensation.Override(Zahl(10)); return; }
            if (w.StartsWith("himmelslicht:")) { Wert<IndirectLightingController>().indirectDiffuseLightingMultiplier.Override(Zahl(13)); return; }
            if (w.StartsWith("pixelfehler:")) { float px = Zahl(12); Fuer<Terrain>(t => { float war = t.heightmapPixelError; t.heightmapPixelError = px; zurueck.Add(() => { if (t) t.heightmapPixelError = war; }); }); return; }
            if (w.StartsWith("ding:")) { foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (t.name.StartsWith(w[5..], StringComparison.OrdinalIgnoreCase)) Aus(t.gameObject); return; } // auch schlafende: Im Park werden die Bäume feldweise geweckt
            if (w.StartsWith("art:")) { Fuer<Component>(c => { if (c.GetType().Name == w[4..]) Aus(c.gameObject); }); return; }
            if (w.StartsWith("prozent") && int.TryParse(w[7..], out int prozent)) { Guete.Erzwinge(prozent); zurueck.Add(() => Guete.Erzwinge(0)); return; }
            switch (w)
            {
                case "schatten": Fuer<Light>(l => { var art = l.shadows; l.shadows = LightShadows.None; zurueck.Add(() => { if (l) l.shadows = art; }); }); break;
                case "sonnenglanz": Fuer<HDAdditionalLightData>(l => { if (l.GetComponent<Light>().type == LightType.Directional) { l.affectSpecular = false; zurueck.Add(() => { if (l) l.affectSpecular = true; }); } }); break;
                case "kontakt": Bild(FrameSettingsField.ContactShadows); break;
                case "gi" or "ssgi": Bild(FrameSettingsField.SSGI); break;
                case "spiegel" or "ssr": Bild(FrameSettingsField.SSR); break;
                case "ao": Bild(FrameSettingsField.SSAO); break;
                case "nebel": Bild(FrameSettingsField.Volumetrics); break;
                case "himmelslicht": Bild(FrameSettingsField.ReflectionProbe); break;
                case "spaethoch": Guete.SpaetHoch = true; zurueck.Add(() => Guete.SpaetHoch = false); break;
                case "bloomviertel": Wert<Bloom>().quality.Override((int)ScalableSettingLevelParameter.Level.Low); break;
                case "bloom": Bild(FrameSettingsField.Bloom); break;
                case "nach": Bild(FrameSettingsField.Bloom); Bild(FrameSettingsField.FilmGrain); Bild(FrameSettingsField.Vignette); Bild(FrameSettingsField.ChromaticAberration); break;
                case "verwischen": Bild(FrameSettingsField.MotionBlur); break;
                case "aufkleber": Bild(FrameSettingsField.Decals); break;
                case "s1024" or "s2048" or "s4096":
                    Fuer<HDAdditionalLightData>(l => { int war = l.shadowResolution.@override; l.SetShadowResolution(int.Parse(w[1..])); zurueck.Add(() => { if (l) l.SetShadowResolution(war); }); });
                    break;
                case "schattentakt": Schattentakt.An = false; zurueck.Add(() => Schattentakt.An = true); break;
                case "kleinschatten": Schattenwurf.An = false; zurueck.Add(() => Schattenwurf.An = true); break;
                case "k1" or "k2" or "k3": Wert<HDShadowSettings>().cascadeShadowSplitCount.Override(w[1] - '0'); break;
                case "w40" or "w60" or "w80" or "w90" or "w120" or "w160":
                    // Die nahen Stufen behalten ihre Meter, nur die letzte wird kürzer
                    var neu = Wert<HDShadowSettings>(); HDShadowSettings jetzt = null; float rang = float.MinValue;
                    Fuer<Volume>(x => { if (x != v && x.isGlobal && x.sharedProfile && x.priority > rang && x.sharedProfile.TryGet<HDShadowSettings>(out var hs) && hs.maxShadowDistance.overrideState) { jetzt = hs; rang = x.priority; } }); float weit = int.Parse(w[1..]);
                    if (jetzt) { float f = jetzt.maxShadowDistance.value / weit; neu.cascadeShadowSplit0.Override(Mathf.Min(.7f, jetzt.cascadeShadowSplit0.value * f)); neu.cascadeShadowSplit1.Override(Mathf.Min(.8f, jetzt.cascadeShadowSplit1.value * f)); neu.cascadeShadowSplit2.Override(Mathf.Min(.9f, jetzt.cascadeShadowSplit2.value * f)); }
                    neu.maxShadowDistance.Override(weit);
                    break;
                case "bodenschatten": Boden(t => t.shadowCastingMode = ShadowCastingMode.Off, t => t.shadowCastingMode = ShadowCastingMode.On); break;
                case "gras":
                    Fuer<Terrain>(t => { bool war = t.drawTreesAndFoliage; t.drawTreesAndFoliage = false; zurueck.Add(() => { if (t) t.drawTreesAndFoliage = war; }); });
                    bool gras = Gras.An; Gras.An = false; zurueck.Add(() => Gras.An = gras);
                    break;
                case "natur": if (natur) Aus(natur.gameObject); break;
                case "boden": Boden(t => t.drawHeightmap = false, t => t.drawHeightmap = true); if (boden) Aus(boden.gameObject); break;
                case "kulisse":
                    foreach (string name in new[] { "Kulisse", "Ferne", "Rand", "Berge", "Wand", "Steinbruch", "Markierung" }) Eins("ding:" + name);
                    break;
                case "publikum": Eins("art:Publikum"); Eins("ding:Zuschauer"); break;
                case "gegner":
                    ohneGegner = true;
                    feld?.Verstecke(true);
                    zurueck.Add(() => { ohneGegner = false; feld?.Verstecke(false); });
                    break;
                case "fahrer":
                    foreach (var r in rad.GetComponentsInChildren<Renderer>()) if (r.enabled) { r.enabled = false; zurueck.Add(() => { if (r) r.enabled = true; }); }
                    break;
                case "staub": Fuer<ParticleSystemRenderer>(r => { r.enabled = false; zurueck.Add(() => { if (r) r.enabled = true; }); }); break;
                case "anzeige": ohneAnzeige = true; zurueck.Add(() => ohneAnzeige = false); break;
                case "ton": AudioListener.pause = true; zurueck.Add(() => AudioListener.pause = false); break;
                case "rechnen": steht = true; zurueck.Add(() => steht = false); break;
                default: Debug.LogWarning("MESSUNG kennt nicht: " + w); break;
            }
        }
    }
}
