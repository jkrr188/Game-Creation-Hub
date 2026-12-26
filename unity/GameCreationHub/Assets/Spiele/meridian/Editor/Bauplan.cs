using Basis.Hub.Editor;
using UnityEditor;
using UnityEngine;
using Bau = Basis.Hub.Editor.HubSzenenBau;

namespace Spiele.Meridian
{
    /// <summary>
    /// Baut die Szene per Code: Sternwarte mit Messingring, Licht, alle Vorlagen und Materialien für den Katalog. Die Erde selbst baut <see cref="Erde"/> beim Start aus erde.bytes.
    /// Maßstab in <see cref="Mass"/>. Teile: BauplanVorlagen (Figuren), BauplanErde (Bilder der Erde, eigene Shader), BauplanRaum (Sternwarte und Licht), OberflaecheBau (Anzeigen).
    /// </summary>
    public static partial class Bauplan
    {
        /// <summary>Feste Belichtung. Weiß liegt damit bei etwa 80 Nits.</summary>
        const float Belichtung = 6f;

        static Katalog katalog;

        [HubSzene("meridian")]
        public static void Baue()
        {
            var spiel = new GameObject("Spiel");
            katalog = spiel.AddComponent<Katalog>();
            spiel.AddComponent<Klang>();
            spiel.AddComponent<Oberflaeche>();
            spiel.AddComponent<Erde>();
            spiel.AddComponent<Armeen>();
            spiel.AddComponent<Schlacht>();
            spiel.AddComponent<Spiel>();

            OberflaecheBau.Baue(spiel.GetComponent<Oberflaeche>());
            Materialien();
            Erdstoffe();
            Vorlagen(spiel.transform);
            Raum();
            Licht();

            Camera kamera = Bau.Kamera(new Vector3(0f, 0f, -15.2f), Vector3.zero, 40f);
            kamera.nearClipPlane = 0.2f;
            kamera.farClipPlane = 160f;
            kamera.gameObject.AddComponent<Weltkamera>();
            var stil = StilBau.Baue(null, kamera, "meridian", "realistisch", "retro", "neon", "comic");
            stil.neon = new Vector4(.4f, 1f, 0f, 0f);
            stil.dunst = new Vector4(60f, 160f, 0f, 1f); // im Saal gibt es keinen Dunst
            stil.hinweisZeigen = false; // links und rechts stehen Tafeln, Spiel.cs meldet den Stil selbst

            Bau.FotoPunkt("Globus", new Vector3(0f, 0f, -15.2f), Vector3.zero, 40f);
            Bau.FotoPunkt("Globus nah", new Vector3(1.6f, -2.6f, -8.4f), new Vector3(0f, 0.8f, -4.6f), 40f);
            Bau.FotoPunkt("Sternwarte", new Vector3(-11f, 1.5f, -17f), new Vector3(1f, -0.5f, 2f), 50f);

            EditorUtility.SetDirty(katalog);
        }
    }
}
