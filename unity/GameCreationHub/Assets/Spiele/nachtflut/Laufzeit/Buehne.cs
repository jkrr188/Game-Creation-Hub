using System.Collections.Generic;
using Kampf;
using UnityEngine;

namespace Nachtflut
{
    using Lage = Kampf.Lage; // Motocross hat eine eigene Klasse „Lage“

    /// Alles auf der Insel, was die Einsätze bewegen: Batterien, Lichtringe und Impuls am Mast, Boot, Licht, Munitionskisten.
    /// Der Szenenbau setzt die Verweise, die Missionen rufen nur auf
    public class Buehne : MonoBehaviour
    {
        public static Buehne eins;
        /// Positionen der Insel (Assets/Daten/nachtflut/insel.json)
        public TextAsset inselDaten;
        /// Kisten in den Schuppen b1 … b3
        public GameObject[] batterien = System.Array.Empty<GameObject>();
        /// Lampenkränze am Mast, von unten nach oben: einer je Batterie
        public GameObject[] relais = System.Array.Empty<GameObject>();
        public Transform impuls, boot;
        public Light mastlicht;
        public GameObject kiste;
        public Inselklang klang;
        public Lampe lampe;

        const float IMPULS_DAUER = .7f, KISTE_BLEIBT = 40, BOOT_WEIT = 70;
        class Kiste { public GameObject o; public float t; }
        readonly List<Kiste> kisten = new();
        readonly System.Random zufall = new(3);
        float impulsZeit = -1, impulsWeite, mastHell;
        Vector3 bootZiel;
        Quaternion bootLage;
        bool bootDa;
        /// Wie nah das Boot ist: 0 draußen im Nebel … 1 am Steg
        float bootT = 1;

        void Awake()
        {
            eins = this;
            Strom(0);
            if (mastlicht) { mastHell = mastlicht.intensity; mastlicht.gameObject.SetActive(true); mastlicht.enabled = false; }
            if (impuls) impuls.gameObject.SetActive(false);
            if (kiste) kiste.SetActive(false);
            if (boot) { bootZiel = boot.position; bootLage = boot.rotation; bootDa = true; }
        }
        void Start() { Lausche(); Feld(); }
        /// Das Schwarze Brett wird beim Laden geleert (KampfDaten): darum hier noch einmal anmelden
        void Lausche() { Lage.Getoetet -= Gefallen; Lage.Getoetet += Gefallen; }
        /// Lauffeld der Horde ohne das Boot abtasten: Es liegt erst am Ende am Steg, und an Bord klettert keiner nach
        public void Feld()
        {
            if (boot) boot.gameObject.SetActive(false);
            _ = Hordenregie.eins.Horde;
            if (boot) boot.gameObject.SetActive(bootT > 0);
        }
        void OnEnable() => Lausche();
        void OnDisable() => Lage.Getoetet -= Gefallen;
        void OnDestroy() { if (eins == this) eins = null; }

        /// Batterie nehmen (die Kiste verschwindet). true = war noch da
        public bool Nimm(int i)
        {
            if (i >= batterien.Length || !batterien[i] || !batterien[i].activeSelf) return false;
            batterien[i].SetActive(false);
            return true;
        }
        /// Strom am Mast, Stufe 0–3: je Stufe ein leuchtender Ring
        public void Strom(int stufe) { for (int i = 0; i < relais.Length; i++) if (relais[i]) relais[i].SetActive(i < stufe); }
        public void Impuls(float weite)
        {
            impulsZeit = 0;
            impulsWeite = weite;
            if (klang) klang.Entlade();
        }
        /// 0 = noch draußen, 1 = liegt an
        public void Boot(float t) => bootT = Mathf.Clamp01(t);

        void Gefallen(Gegner g, Treffer t)
        {
            // Jeder vierte hatte Munition dabei
            if (!kiste || !Infizierter.Einer(g.typ) || zufall.NextDouble() > KampfDaten.GegnerW.basis.drop) return;
            var p = Einsatz.Boden(g.transform.position + new Vector3((float)zufall.NextDouble() - .5f, .5f, (float)zufall.NextDouble() - .5f));
            var o = Instantiate(kiste, p, Quaternion.Euler(0, (float)zufall.NextDouble() * 360, 0), transform);
            o.SetActive(true);
            Stil.Schalter.Melde(o);
            kisten.Add(new Kiste { o = o });
        }

        void Update()
        {
            float dt = Time.deltaTime;
            Kisten(dt);
            if (bootDa)
            {   // kommt mit langsamer werdender Fahrt vom Meer und wiegt sich in den Wellen
                float weit = (1 - bootT) * (1 - bootT) * BOOT_WEIT, z = Time.time;
                boot.gameObject.SetActive(bootT > 0);
                boot.SetPositionAndRotation(bootZiel + new Vector3(0, Mathf.Sin(z * .9f) * .04f, -weit), bootLage * Quaternion.Euler(Mathf.Sin(z * .7f) * .8f, 0, Mathf.Sin(z * 1.1f) * 1.3f));
            }
            if (impulsZeit < 0) return;
            impulsZeit += dt;
            float t = Mathf.Clamp01(impulsZeit / IMPULS_DAUER);
            bool an = t < 1;
            if (impuls)
            {
                impuls.gameObject.SetActive(an);
                float r = Mathf.Lerp(.8f, impulsWeite, 1 - (1 - t) * (1 - t));
                impuls.localScale = new Vector3(r, 1.2f - t, r);
            }
            if (mastlicht) { mastlicht.enabled = an; mastlicht.intensity = mastHell * (1 - t) * (1 - t); }
            if (!an) impulsZeit = -1;
        }
        void Kisten(float dt)
        {
            var s = Lage.spieler;
            for (int i = kisten.Count - 1; i >= 0; i--)
            {
                var k = kisten[i];
                k.t += dt;
                bool nimmt = s is { Lebt: true } && (k.o.transform.position - s.Koerper.position).sqrMagnitude < 1.3f * 1.3f;
                if (nimmt) s.Munition(.2f); // ein Magazin je Waffe
                if (!nimmt && k.t < KISTE_BLEIBT) continue;
                Destroy(k.o);
                kisten.RemoveAt(i);
            }
        }
    }
}
