using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Mx
{
    /// Bild der Sturmfront: eine Wand aus großen Staubwolken quer über der Strecke. Kommt sie näher, wird es dunkel und Böen ziehen am Fahrer vorbei.
    /// Benutzt den Staub aus Dreck.cs als Vorlage, damit Shader und Stoff sicher im Programm sind
    public class FrontBild
    {
        const float BREIT = 30, HOCH = 20, WOLKEN = 80, BOEEN = 26;
        readonly Strecke T;
        readonly ParticleSystem staub;
        readonly Volume dunkel;
        readonly System.Random zufall = new(11);
        float restWand, restBoe, naehe;

        public FrontBild(Strecke T, ParticleSystem vorlage, Transform wurzel)
        {
            this.T = T;
            if (vorlage)
            {
                staub = Object.Instantiate(vorlage, wurzel);
                staub.name = "Sturmfront";
                var h = staub.main;
                h.maxParticles = 420;
                staub.Clear();
                staub.Play();
            }
            var o = new GameObject("Sturmlicht");
            o.transform.SetParent(wurzel, false);
            dunkel = o.AddComponent<Volume>();
            dunkel.isGlobal = true;
            dunkel.priority = 11;
            dunkel.weight = 0;
            var p = dunkel.profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var farbe = p.Add<ColorAdjustments>();
            farbe.postExposure.Override(-1.1f);
            farbe.saturation.Override(-28);
            farbe.colorFilter.Override(new Color(1, .88f, .74f));
        }
        public void Weg()
        {
            if (staub) Object.Destroy(staub.gameObject);
            Object.Destroy(dunkel.gameObject);
        }
        public void Neustart()
        {
            naehe = restWand = restBoe = 0;
            dunkel.weight = 0;
            if (staub) staub.Clear();
        }

        float R(float a, float b) => a + (b - a) * (float)zufall.NextDouble();

        /// Jedes Bild. laeuft = die Front rollt schon (vor dem Start steht sie, wirbelt aber)
        public void Zeige(Front f, Fahrwerk b, bool laeuft, float dt)
        {
            naehe = Mathf.Lerp(naehe, laeuft ? f.Naehe : 0, 1 - Mathf.Exp(-3 * dt));
            dunkel.weight = naehe;
            if (!staub || dt <= 0) return;
            for (restWand += WOLKEN * dt; restWand >= 1; restWand--) Wand(f.s, laeuft);
            for (restBoe += BOEEN * naehe * naehe * dt; restBoe >= 1; restBoe--) Boe(b);
        }
        void Wand(float s, bool laeuft)
        {
            // Unten dicht und vorn, oben dünner und zurückhängend
            float hoch = R(0, 1);
            hoch *= hoch;
            var p = T.Ort(Mathf.Repeat(s - 2 - hoch * 14 - R(0, 6), T.L), R(-BREIT, BREIT), out float yaw);
            p.y += 1 + hoch * HOCH;
            var vorn = new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw));
            Wolke(p, vorn * (laeuft ? R(8, 18) : R(1, 3)) + Vector3.up * R(1, 5), R(4.5f, 8.5f), R(2, 3.4f), R(.75f, 1), .62f + .3f * hoch);
        }
        void Boe(Fahrwerk b)
        {
            var vorn = new Vector3(Mathf.Sin(b.yaw), 0, Mathf.Cos(b.yaw));
            var seite = new Vector3(vorn.z, 0, -vorn.x);
            var p = new Vector3(b.x, b.y, b.z) - vorn * R(1, 7) + seite * (R(1.5f, 7) * (R(0, 1) < .5f ? -1 : 1)) + Vector3.up * R(.2f, 3.5f);
            Wolke(p, vorn * (Mathf.Abs(b.tempo) + R(12, 24)), R(.9f, 2.2f), R(.7f, 1.4f), R(.25f, .5f), .8f);
        }
        void Wolke(Vector3 ort, Vector3 v, float groesse, float dauer, float dicht, float hell) => staub.Emit(new ParticleSystem.EmitParams
        {
            position = ort, velocity = v, startSize = groesse, startLifetime = dauer, startColor = new Color(hell, hell, hell, dicht),
        }, 1);
    }
}
