using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kampf
{
    /// Tickende Ladung zu einem „benutzen“-Ziel mit Frist: Uhr und rote Lampe, in der letzten Minute Piepen (immer schneller).
    /// Ist das Ziel geschafft, wird die Lampe grün. Läuft die Frist ab, geht sie hoch.
    /// Sprengsatz.Stelle(M, "auto", ort, yaw, wagen) – Lampe und Uhr zeigen nach yaw
    public class Sprengsatz : MonoBehaviour
    {
        const float RADIUS = 7, SCHADEN = 150;
        static readonly Color ROT = new(1, .10f, .05f), GRUEN = new(.12f, 1, .32f);
        /// Welche Balken eine Ziffer hat: oben, oben links, oben rechts, Mitte, unten links, unten rechts, unten
        static readonly string[] ZIFFERN = { "1110111", "0010010", "1011101", "1011011", "0111010", "1101011", "1101111", "1010010", "1111111", "1111011" };

        public bool Scharf { get; private set; } = true;
        public event Action Entschaerft;

        Zielkette.Ziel ziel;
        Einsatz einsatz;
        Fahrzeug wagen;
        float wagenLeben, takt;
        bool an = true, vorbei;
        int sekunde = -1;
        Renderer lampe;
        Material lampenStoff, ziffernStoff, dunkel, ladung, band;
        readonly List<GameObject> balken = new();
        AudioSource ton;
        static AudioClip piep;

        /// Sekunden zwischen zwei Lampenwechseln
        public static float Takt(float rest) => rest > 60 ? 1 : rest > 30 ? .5f : rest > 10 ? .25f : .125f;

        public static Sprengsatz Stelle(Einsatz m, string ziel, Vector3 ort, float yaw, Fahrzeug wagen = null)
        {
            var o = new GameObject("Sprengsatz " + ziel);
            o.transform.SetParent(m.transform, false);
            o.transform.SetPositionAndRotation(ort, Quaternion.Euler(0, yaw, 0));
            var s = o.AddComponent<Sprengsatz>();
            s.einsatz = m;
            s.wagen = wagen;
            s.zielName = ziel;
            // Der Wagen hält Beschuss aus: Hoch geht er nur über die Uhr
            if (wagen) { s.wagenLeben = Mathf.Min(wagen.leben, 420); wagen.leben = 1e6f; }
            s.Baue(m.ringStoff);
            m.Vorbei += s.Schluss;
            return s;
        }
        string zielName;

        // ---------- Aussehen ----------
        void Baue(Material vorlage)
        {
            // Vom gespeicherten Leuchtstoff abgeleitet: So bleibt der Shader im fertigen Programm
            Material Stoff(Color farbe, float glatt, Color leucht)
            {
                if (!vorlage) return null;
                var m = new Material(vorlage);
                m.SetColor("_BaseColor", farbe);
                m.SetFloat("_Smoothness", glatt);
                m.SetFloat("_UseEmissiveIntensity", 0);
                m.SetColor("_EmissiveColor", leucht);
                return m;
            }
            dunkel = Stoff(new Color(.028f, .030f, .034f), .42f, Color.black);
            ladung = Stoff(new Color(.34f, .13f, .055f), .30f, Color.black);
            band = Stoff(new Color(.015f, .015f, .016f), .62f, Color.black);
            lampenStoff = Stoff(Color.black, .8f, ROT * 9000);
            ziffernStoff = Stoff(Color.black, .8f, ROT * 1500);
            // Drei Stangen, zwei Klebebänder, davor der Zünder mit Uhr, Lampe, Kabeln
            for (int i = 0; i < 3; i++) Teil(PrimitiveType.Cylinder, new Vector3(0, (i - 1) * .072f, -.02f), new Vector3(.07f, .19f, .07f), ladung, new Vector3(0, 0, 90));
            foreach (float x in new[] { -.13f, .13f }) Teil(PrimitiveType.Cube, new Vector3(x, 0, -.02f), new Vector3(.03f, .225f, .082f), band);
            Teil(PrimitiveType.Cube, new Vector3(-.01f, .005f, .043f), new Vector3(.21f, .135f, .05f), dunkel);
            Teil(PrimitiveType.Cube, new Vector3(-.035f, .012f, .070f), new Vector3(.135f, .066f, .006f), band);
            foreach (float x in new[] { -.075f, -.045f, .05f, .075f })
                Teil(PrimitiveType.Cylinder, new Vector3(x, .082f, .02f), new Vector3(.007f, .035f, .007f), x < 0 ? ladung : band, new Vector3(-35, 0, x * 300));
            lampe = Teil(PrimitiveType.Sphere, new Vector3(.068f, .035f, .068f), Vector3.one * .026f, lampenStoff).GetComponent<Renderer>();
            Teil(PrimitiveType.Cylinder, new Vector3(.068f, -.028f, .070f), new Vector3(.022f, .005f, .022f), band, new Vector3(90, 0, 0));
            for (int i = 0; i < 3; i++) Ziffer(-.035f + new[] { .046f, .004f, -.030f }[i]);
            // Doppelpunkt
            foreach (float y in new[] { .002f, .022f }) Teil(PrimitiveType.Cube, new Vector3(-.0095f, y, .0745f), Vector3.one * .0045f, ziffernStoff);

            ton = gameObject.AddComponent<AudioSource>();
            ton.playOnAwake = false;
            ton.spatialBlend = 1;
            ton.dopplerLevel = 0;
            ton.minDistance = 2.5f;
            ton.maxDistance = 45;
            ton.rolloffMode = AudioRolloffMode.Linear;
            if (!piep) piep = Schrittklang.Clip("Zünder", Piep(AudioSettings.outputSampleRate), 1);
            ton.clip = piep;
        }
        /// Sieben Balken; von vorn gesehen (Blick auf +Z) liegt links bei +X
        void Ziffer(float x)
        {
            const float B = .020f, H = .042f, D = .0045f;
            const float Y = .012f, Z = .0745f;
            void Balken(float dx, float dy, bool quer) =>
                balken.Add(Teil(PrimitiveType.Cube, new Vector3(x + dx, Y + dy, Z), quer ? new Vector3(B - D, D, .002f) : new Vector3(D, H / 2 - D, .002f), ziffernStoff));
            Balken(0, H / 2, true);
            Balken(B / 2, H / 4, false);
            Balken(-B / 2, H / 4, false);
            Balken(0, 0, true);
            Balken(B / 2, -H / 4, false);
            Balken(-B / 2, -H / 4, false);
            Balken(0, -H / 2, true);
        }
        GameObject Teil(PrimitiveType art, Vector3 ort, Vector3 mass, Material m, Vector3 dreh = default)
        {
            var o = GameObject.CreatePrimitive(art);
            Destroy(o.GetComponent<Collider>());
            o.transform.SetParent(transform, false);
            o.transform.localPosition = ort;
            o.transform.localRotation = Quaternion.Euler(dreh);
            o.transform.localScale = mass;
            if (m) o.GetComponent<Renderer>().sharedMaterial = m;
            return o;
        }
        static float[] Piep(float rate)
        {
            var d = new float[(int)(rate * .09f)];
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / rate, w = t * Mathf.PI * 2, huelle = Mathf.Min(1, t * 900) * Mathf.Min(1, (.09f - t) * 70);
                d[i] = (Mathf.Sin(w * 2350) + .35f * Mathf.Sin(w * 4700)) * huelle * .5f;
            }
            return d;
        }

        // ---------- Uhr ----------
        void Update()
        {
            if (!Scharf || vorbei || einsatz.Kette == null) return;
            ziel ??= einsatz.Kette.ziele.Find(z => z.werte.id == zielName);
            if (ziel == null) return;
            if (ziel.stand == Zielkette.Stand.Geschafft) { Entschaerfe(); return; }
            float rest = ziel.rest;
            if (ziel.stand != Zielkette.Stand.Aktiv || rest < 0) return;
            Zeige(Mathf.CeilToInt(rest));
            takt -= Time.deltaTime;
            if (takt > 0) return;
            takt = Takt(rest);
            an = !an;
            Leuchte(an ? ROT * 9000 : Color.black);
            if (!an || rest > 60) return;
            ton.pitch = rest <= 10 ? 1.25f : 1;
            ton.volume = rest <= 10 ? 1 : .7f;
            ton.Play();
        }
        void Zeige(int s)
        {
            if (s == sekunde) return;
            sekunde = s;
            int[] z = { Mathf.Min(9, s / 60), s % 60 / 10, s % 10 };
            for (int i = 0; i < balken.Count; i++) balken[i].SetActive(ZIFFERN[z[i / 7]][i % 7] == '1');
        }
        void Leuchte(Color c) { if (lampenStoff) lampenStoff.SetColor("_EmissiveColor", c); }

        void Entschaerfe()
        {
            Scharf = false;
            Leuchte(GRUEN * 6000);
            if (ziffernStoff) ziffernStoff.SetColor("_EmissiveColor", GRUEN * 900);
            if (wagen) wagen.leben = wagenLeben;
            Entschaerft?.Invoke();
        }
        void Schluss(Ergebnis e)
        {
            if (vorbei) return;
            vorbei = true;
            // Der letzte Zünder beendet den Einsatz selbst: Auch er wird noch grün
            if (Scharf && ziel is { stand: Zielkette.Stand.Geschafft }) { Entschaerfe(); return; }
            if (!Scharf || e.geschafft || e.grund != "frist") return;
            Scharf = false;
            if (wagen) wagen.leben = 1; // die Druckwelle zündet ihn
            foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = false;
            Schuss.Explodiere?.Invoke(transform.position + Vector3.up * .3f, RADIUS, SCHADEN, Seite.Neutral, "sprengsatz");
        }
        void OnDestroy()
        {
            if (einsatz) einsatz.Vorbei -= Schluss;
            foreach (var m in new[] { dunkel, ladung, band, lampenStoff, ziffernStoff }) if (m) Destroy(m);
        }
    }
}
