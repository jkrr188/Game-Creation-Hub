using System;
using UnityEngine;

namespace Sternensprung
{
    /// Ein Level in der Szene: verbindet die gerechneten Teile mit ihren Bildern. SternBau füllt die Felder
    public class LevelWelt : MonoBehaviour
    {
        public TextAsset daten;
        /// Bild je Baustein, Platz = Baustein.nr
        public Transform[] teile = new Transform[0];

        struct Bild { public Transform wurzel, kissen, fahne, aus, an, gefahr, wirbel; public Renderer gurt; public Vector3 kissenMass; public float fahneY, hoch; }
        Bild[] bilder;
        MaterialPropertyBlock block;
        static readonly int ST = Shader.PropertyToID("_BaseColorMap_ST"), BILD = Shader.PropertyToID("_BaseColorMap");
        Vector4[] gurtMass;

        public Level Lies() => JsonUtility.FromJson<Level>(daten.text);

        static Transform Finde(Transform t, string name)
        {
            if (!t) return null;
            foreach (var k in t.GetComponentsInChildren<Transform>(true)) if (k.name == name) return k;
            return null;
        }

        void Bereit(Lauf l)
        {
            if (bilder != null) return;
            bilder = new Bild[teile.Length]; gurtMass = new Vector4[teile.Length]; block = new MaterialPropertyBlock();
            for (int i = 0; i < teile.Length; i++)
            {
                var t = teile[i]; string art = l.welt.teile[i].b.art;
                var b = new Bild { wurzel = t };
                if (!t) { bilder[i] = b; continue; }
                switch (art)
                {
                    case "trampolin": b.kissen = Finde(t, "Kissen"); if (b.kissen) b.kissenMass = b.kissen.localScale; break;
                    case "checkpoint":
                        b.fahne = Finde(t, "Fahne"); b.aus = Finde(t, "FahneAus"); b.an = Finde(t, "FahneAn");
                        if (b.fahne) b.fahneY = b.fahne.localPosition.y;
                        break;
                    case "band":
                        var g = Finde(t, "Gurt");
                        b.gurt = g ? g.GetComponentInChildren<Renderer>() : null;
                        var m = b.gurt ? b.gurt.sharedMaterial : null;
                        if (m && m.HasProperty(BILD))
                        {
                            Vector2 k = m.GetTextureScale(BILD), v = m.GetTextureOffset(BILD);
                            gurtMass[i] = new(k.x, k.y, v.x, v.y);
                        }
                        else b.gurt = null;
                        break;
                    case "balken": b.gefahr = Finde(t, "Arme"); break;
                    case "stacheln": b.gefahr = Finde(t, "Spitzen"); break;
                    case "ziel": b.wirbel = Finde(t, "Wirbel"); break;
                }
                bilder[i] = b;
            }
        }

        /// a = Anteil zwischen letztem und jetzigem Schritt
        public void Zeige(Lauf l, float a, float uhr, float dt)
        {
            Bereit(l);
            var welt = l.welt;
            for (int i = 0; i < bilder.Length && i < welt.teile.Length; i++)
            {
                ref var b = ref bilder[i]; var t = welt.teile[i];
                if (!b.wurzel || t.b.art is "stern" or "muenze") continue;
                if (t.bewegt) Bewege(b.wurzel, t, a, uhr);
                if (b.kissen)
                {
                    float k = Mathf.Sin(t.stauch * Mathf.PI * 3) * t.stauch;
                    b.kissen.localScale = Vector3.Scale(b.kissenMass, new(1 + k * .15f, 1 - k * .6f, 1 + k * .15f));
                }
                if (b.gurt)
                {
                    var st = gurtMass[i];
                    st.w = Mathf.Repeat(st.w - uhr * t.b.tempo * l.werte.plattformTempo * Mathf.Abs(st.y), 1);
                    b.gurt.GetPropertyBlock(block); block.SetVector(ST, st); b.gurt.SetPropertyBlock(block);
                }
                if (b.gefahr && b.gefahr.gameObject.activeSelf != l.werte.gefahren) b.gefahr.gameObject.SetActive(l.werte.gefahren);
                if (b.wirbel) b.wirbel.localRotation = Quaternion.Euler(0, 0, -uhr * 92);
                if (b.fahne || b.an) Fahne(ref b, l.checkpoints.IndexOf(t) <= l.checkpoint, dt);
            }
            foreach (var f in l.funde) Fund(f, uhr);
        }
        static void Bewege(Transform w, Teil t, float a, float uhr)
        {
            var p = Vector3.Lerp(t.vorPos, t.pos, a);
            if (t.broeckel == Broeckel.Wackelt) p += new Vector3(Mathf.Sin(uhr * 70), 0, Mathf.Cos(uhr * 63)) * .05f;
            w.SetPositionAndRotation(p, Quaternion.Euler(0, Mathf.Lerp(t.vorGier, t.gier, a) * Mathf.Rad2Deg, 0));
            if (t.b.art != "wackel") return;
            if (w.gameObject.activeSelf != t.sichtbar) w.gameObject.SetActive(t.sichtbar);
            float g = t.broeckel == Broeckel.Kommt ? Mathf.SmoothStep(0, 1, t.broeckelZeit / .35f) : 1;
            w.localScale = Vector3.one * Mathf.Max(.01f, g);
        }
        static void Fahne(ref Bild b, bool an, float dt)
        {
            b.hoch = Mathf.MoveTowards(b.hoch, an ? 1 : 0, dt * (an ? 1.8f : 3));
            if (b.fahne) { var p = b.fahne.localPosition; p.y = b.fahneY + Mathf.SmoothStep(0, 1, b.hoch) * 1.65f; b.fahne.localPosition = p; }
            if (b.an && b.an.gameObject.activeSelf != an) b.an.gameObject.SetActive(an);
            if (b.aus && b.aus.gameObject.activeSelf == an) b.aus.gameObject.SetActive(!an);
        }
        void Fund(Fund f, float uhr)
        {
            var w = f.b.nr < teile.Length ? teile[f.b.nr] : null;
            if (!w) return;
            float ph = f.b.nr * 1.7f, dauer = f.stern ? .45f : .3f, k = f.weg ? 1 - f.t / dauer : 1;
            if (w.gameObject.activeSelf != k > 0) w.gameObject.SetActive(k > 0);
            if (k <= 0) return;
            float dreh = (f.stern ? 126 : 172) * uhr + ph * 57 + (f.weg ? f.t * 1300 : 0);
            float hub = Mathf.Sin(uhr * 2.2f + ph) * (f.stern ? .15f : .08f) + (f.weg ? f.t * 4 : 0);
            w.SetPositionAndRotation(f.pos + Vector3.up * hub, Quaternion.Euler(0, dreh, 0));
            w.localScale = Vector3.one * Mathf.Max(.01f, k * (f.weg ? 1 + f.t * 1.4f : 1));
        }
    }
}
