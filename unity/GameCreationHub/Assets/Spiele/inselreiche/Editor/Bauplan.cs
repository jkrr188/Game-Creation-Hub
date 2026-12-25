using System;
using Basis.Hub.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Bau = Basis.Hub.Editor.HubSzenenBau;

namespace Spiele.Inselreiche
{
    /// <summary>
    /// Baut die Szene per Code: Tisch mit Seekarte und Messingring, Kerzen, Kaminzimmer, dazu alle Vorlagen für den Katalog.
    /// Maßstab: Sechseck-Radius 1 (<see cref="Mass"/>). Team 0 sitzt im Süden (-Z), Team 1 im Norden (+Z); beide sehen ein gleich schönes Bild.
    /// Teile: BauplanVorlagen (Modelle und Materialien), BauplanTisch (Tisch, Karte, Ring, Deko), BauplanRaum (Zimmer).
    /// </summary>
    public static partial class Bauplan
    {
        /// <summary>Feste Belichtung. Weiß liegt damit bei etwa 80 Nits, volles Licht bei 500 bis 900 lx.</summary>
        const float Belichtung = 6f;

        static Katalog katalog;

        [HubSzene("inselreiche")]
        public static void Baue()
        {
            var spiel = new GameObject("Spiel");
            // Das Hauptskript kommt aus einem anderen Arbeitsgang: Fehlt es noch, steht die Szene trotzdem.
            Type haupt = Type.GetType("Spiele.Inselreiche.Spiel, Assembly-CSharp");
            katalog = spiel.AddComponent<Katalog>();
            foreach (Type t in new[] { typeof(Brett), typeof(Kampfbild), typeof(DrachenBild), typeof(WetterBild), typeof(Klang), typeof(Oberflaeche), haupt })
                if (t != null && typeof(Component).IsAssignableFrom(t) && spiel.GetComponent(t) == null) spiel.AddComponent(t);
            if (haupt == null) Bau.Hinweis("Die Klasse Spiele.Inselreiche.Spiel fehlt, die Szene hat noch keinen Ablauf");

            OberflaecheBau.Baue(spiel.GetComponent<Oberflaeche>());
            Materialien();
            Vorlagen(spiel.transform);

            katalog.sonne = Brettlicht();
            katalog.himmel = Himmel();
            Tisch();
            Seekarte();
            Ring();
            Deko();
            Raum();
            Bau.Reflexionssonde("Spiegelung Tisch", new Vector3(0f, 5.5f, 0f), new Vector3(64f, 40f, 60f));

            Camera kamera = Bau.Kamera(new Vector3(0f, 10.5f, -11.5f), new Vector3(0f, 0f, -0.6f), 45f);
            kamera.nearClipPlane = 0.2f;
            kamera.farClipPlane = 160f;
            var stil = StilBau.Baue(null, kamera, "inselreiche", "realistisch", "retro", "neon", "comic");
            stil.neon = new Vector4(.4f, 1f, 0f, 0f);
            stil.dunst = new Vector4(60f, 160f, 0f, 1f); // am Tisch gibt es keinen Dunst
            stil.hinweisImMenue = false; // die Maus ist hier immer zu sehen

            Bau.FotoPunkt("Süd Brett", new Vector3(0f, 10.5f, -11.5f), new Vector3(0f, 0f, -0.6f), 45f);
            Bau.FotoPunkt("Nord Brett", new Vector3(0f, 10.5f, 11.5f), new Vector3(0f, 0f, 0.6f), 45f);
            Bau.FotoPunkt("Nah Heimat", new Vector3(2.2f, 2.5f, -7.6f), new Vector3(0f, 0.25f, -3.6f), 40f);
            Bau.FotoPunkt("Drachenberg nah", new Vector3(-1.9f, 2.4f, -3.4f), new Vector3(0f, 0.6f, 0f), 40f);
            Bau.FotoPunkt("Tisch Totale", new Vector3(-17f, 13f, -23f), new Vector3(0f, -1f, 2f), 50f);

            EditorUtility.SetDirty(katalog);
        }

        /// <summary>
        /// Schlüssellicht über dem Brett. Es steht im Westen, so liegen die Schatten für beide Seiten gleich.
        /// Ein Lichtkegel als Maske lässt es zum Rand des Tischs auslaufen. Der Kegel ist bis zum Ring voll und auf der Karte ein Drittel schwächer. Mitte des Kegels = Ort des Lichts, deshalb steht es im Ursprung und darf gedreht werden.
        /// </summary>
        static Light Brettlicht()
        {
            Light licht = Bau.Sonne(hoehe: 52f, richtung: 270f, lux: 790f, kelvin: 4800f);
            licht.name = "Brettlicht";
            licht.transform.position = Vector3.zero;
            var hd = licht.GetComponent<HDAdditionalLightData>();
            hd.angularDiameter = 3f;
            hd.interactsWithSky = false;
            Texture2D kegel = Bild("Texturen/lichtkegel.png", false, 512, TextureWrapMode.Clamp);
            if (kegel != null) hd.SetCookie(kegel, new Vector2(38f, 38f));
            return licht;
        }

        static Volume Himmel()
        {
            Volume v = Bau.Himmel(new HimmelWerte
            {
                // Innenraum als Umgebung: warmes Restlicht statt blauem Himmel.
                hdri = "Texturen/kaminzimmer.hdr", hdriLux = 38f, hdriDrehung = 0f,
                nebelSicht = 230f, nebelUnten = -12f, nebelHoehe = 60f, nebelTiefe = 60f, nebelFarbe = new Color(1f, 0.86f, 0.70f),
                belichtungMin = Belichtung, belichtungMax = Belichtung, korrektur = 0f,
                schattenWeite = 46f, umgebungsSchatten = 1.15f, bluete = 0.16f,
                kontrast = 10f, saettigung = 6f, waerme = 3f, vignette = 0.24f, korn = 0.08f, bewegungsunschaerfe = 0f,
            });
            VolumeProfile p = v.sharedProfile;
            if (p.TryGet(out Exposure belichtung))
            {
                belichtung.mode.Override(ExposureMode.Fixed);
                belichtung.fixedExposure.Override(Belichtung);
                belichtung.compensation.Override(0f);
            }
            if (p.TryGet(out Fog nebel))
            {
                nebel.maxFogDistance.Override(120f);
                nebel.anisotropy.Override(0.35f);
            }
            // Alles steht 10 bis 25 Einheiten entfernt: Kaskaden, Kontaktschatten und Umgebungsschatten auf Miniaturen abstimmen.
            if (p.TryGet(out HDShadowSettings schatten))
            {
                schatten.cascadeShadowSplit0.Override(0.20f);
                schatten.cascadeShadowSplit1.Override(0.34f);
                schatten.cascadeShadowSplit2.Override(0.55f);
            }
            if (p.TryGet(out ContactShadows kontakt))
            {
                kontakt.length.Override(0.07f);
                kontakt.maxDistance.Override(36f);
                kontakt.thicknessScale.Override(0.1f);
            }
            if (p.TryGet(out ScreenSpaceAmbientOcclusion ao))
            {
                ao.radius.Override(0.5f);
                ao.directLightingStrength.Override(0.25f);
            }
            if (p.TryGet(out Bloom bluete)) bluete.scatter.Override(0.62f);
            if (p.TryGet(out DepthOfField schaerfe))
            {
                schaerfe.focusMode.Override(DepthOfFieldMode.Manual);
                schaerfe.nearFocusStart.Override(1f); // die Tischkamera zieht Nah und Fern mit
                schaerfe.nearFocusEnd.Override(3f);
                schaerfe.farFocusStart.Override(21f);
                schaerfe.farFocusEnd.Override(32f);
                schaerfe.quality.Override((int)ScalableSettingLevelParameter.Level.Medium);
            }
            EditorUtility.SetDirty(p);
            foreach (VolumeComponent t in p.components) EditorUtility.SetDirty(t);
            AssetDatabase.SaveAssetIfDirty(p);
            return v;
        }
    }
}
