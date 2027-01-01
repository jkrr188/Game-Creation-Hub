using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using R = UnityEngine.Random;

namespace Rallye
{
    /// Was am Wagen lebt: Fehlzündungen mit Flamme, Blitz und Rauch, glühende Bremsscheiben, leichtes Nicken und Wanken des Aufbaus.
    /// Hängt sich in Wagen.Awake selbst an, nie am Geist. Die Stoffe für Flamme und Rauch legt Editor/WageneffekteBau.cs an.
    public class Wageneffekte : MonoBehaviour
    {
        /// Mündung des Auspuffs in Aufbau-Achsen (x rechts, y hoch, z vorn)
        public static readonly Vector3 AUSPUFF = new(-.625f, .37f, -1.92f);

        const float CANDELA = 5000, GLUT = 9000; // Lichtblitz und Scheibenglut (Nits)
        const float NICKEN = .085f, WANKEN = .11f, MAXNICK = .9f, MAXWANK = 1.2f; // Grad je m/s², Grad
        static readonly Vector3 DREHPUNKT = new(0, .30f, 0);
        static readonly int EMISSION = Shader.PropertyToID("_EmissiveColor");

        Wagen wagen;
        bool da;

        /// Aufruf einmal beim Start, nach AddComponent
        public void Richte(Wagen w)
        {
            wagen = w;
            BremsenSuchen();
            if (!w.aufbau) return;
            if (w.flammenStoff is { Length: 4 } && System.Array.TrueForAll(w.flammenStoff, m => m)) FlammeAnlegen();
            if (w.rauchStoff) RauchAnlegen();
        }

        /// Je Bild aus Wagen.Zeige, nachdem der Wagen an seinem Platz steht
        public void Schritt(in Stand s, bool innen, float dt)
        {
            this.innen = innen;
            // Zurückgesetzt oder erstes Bild: nichts aus der alten Lage mitnehmen
            bool sprung = !da || (s.ort - altOrt).sqrMagnitude > 16;
            if (sprung)
            {
                altTempo = s.tempo; altVorn = s.haltung * Vector3.forward; altGang = s.gang; gasVorher = s.gas;
                laengs = quer = nick = nickV = wank = wankV = heissVorn = heissHinten = 0;
                knaller = 0; rauchZeit = 0;
                da = true;
            }
            altOrt = s.ort;
            if (dt > 0)
            {
                dt = Mathf.Min(dt, .05f);
                Zuende(s, dt);
                Bremsen(s, dt);
                Schwingen(s, dt);
            }
            Aufbau();
        }

        // ---------- Aufbau ----------
        Vector3 altOrt, altVorn;
        float altTempo, laengs, quer, nick, nickV, wank, wankV;
        bool innen;

        /// Die Fahrphysik neigt den ganzen Wagen schon. Hier kommt nur das weiche Nachschwingen der Karosserie dazu
        void Schwingen(in Stand s, float dt)
        {
            var vorn = s.haltung * Vector3.forward;
            float dreht = Vector3.SignedAngle(altVorn, vorn, s.haltung * Vector3.up) * Mathf.Deg2Rad / dt, glatt = 1 - Mathf.Exp(-dt * 9);
            float a = s.luft ? 0 : Mathf.Clamp((s.tempo - altTempo) / dt, -11, 11), q = s.luft ? 0 : Mathf.Clamp(s.tempo * dreht, -11, 11);
            altVorn = vorn;
            altTempo = s.tempo;
            laengs += (a - laengs) * glatt;
            quer += (q - quer) * glatt;
            // Sind die Federn schon weit drin, bleibt im Radhaus kein Platz mehr für Extraneigung
            float tief = 0;
            if (s.federweg != null) for (int i = 0; i < 4; i++) tief = Mathf.Max(tief, s.federweg[i]);
            float platz = 1 - Mathf.InverseLerp(.06f, .12f, tief);
            float zielNick = Mathf.Clamp(-laengs * NICKEN, -MAXNICK, MAXNICK) * platz, zielWank = Mathf.Clamp(quer * WANKEN, -MAXWANK, MAXWANK) * platz;
            // Feder mit rund 1,7 Hz, schwingt einmal sichtbar nach
            int n = Mathf.Clamp(Mathf.CeilToInt(dt * 120), 1, 8);
            float h = dt / n;
            for (int i = 0; i < n; i++)
            {
                nickV += ((zielNick - nick) * 114 - nickV * 10) * h; nick += nickV * h;
                wankV += ((zielWank - wank) * 114 - wankV * 10) * h; wank += wankV * h;
            }
            nick = Mathf.Clamp(nick, -MAXNICK * 1.3f, MAXNICK * 1.3f);
            wank = Mathf.Clamp(wank, -MAXWANK * 1.3f, MAXWANK * 1.3f);
        }

        /// Im Cockpit steht der Aufbau still: Dort bewegt Sicht.cs schon den Kopf
        void Aufbau()
        {
            if (!wagen.aufbau) return;
            var ort = new Vector3(0, 0, Wagen.VERSATZ);
            var dreh = innen ? Quaternion.identity : Quaternion.Euler(nick, 0, wank);
            wagen.aufbau.localPosition = innen ? ort : DREHPUNKT + dreh * (ort - DREHPUNKT);
            wagen.aufbau.localRotation = dreh;
        }

        // ---------- Bremsscheiben ----------
        readonly MeshRenderer[] scheibe = new MeshRenderer[4];
        readonly int[] fach = new int[4];
        readonly float[] gezeigt = new float[4];
        MaterialPropertyBlock block;
        float heissVorn, heissHinten;

        void BremsenSuchen()
        {
            block = new MaterialPropertyBlock();
            for (int i = 0; i < 4; i++)
            {
                if (!wagen.raeder[i]) continue;
                var r = wagen.raeder[i].GetComponentInChildren<MeshRenderer>(true);
                // StartsWith: Im Retro-Stil heißt die Kopie „bremse (Retro)“
                int k = r ? System.Array.FindIndex(r.sharedMaterials, m => m && m.name.StartsWith("bremse")) : -1;
                if (k < 0) continue;
                scheibe[i] = r;
                fach[i] = k;
            }
        }

        void Bremsen(in Stand s, float dt)
        {
            float v = Mathf.Abs(s.tempo), reibt = Mathf.Clamp01(v / 28) * dt, kalt = (.20f + v * .004f) * dt, b = s.bremse * s.bremse;
            heissVorn = Mathf.Clamp01(heissVorn + b * .62f * reibt - heissVorn * kalt);
            heissHinten = Mathf.Clamp01(heissHinten + Mathf.Max(b * .40f, s.handbremse ? .45f : 0) * reibt - heissHinten * kalt);
            for (int i = 0; i < 4; i++)
            {
                if (!scheibe[i]) continue;
                float g = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.22f, 1, i < 2 ? heissVorn : heissHinten));
                if (g < .004f) g = 0;
                if (g == gezeigt[i] || g > 0 && Mathf.Abs(g - gezeigt[i]) < .004f) continue;
                gezeigt[i] = g;
                if (g <= 0) { scheibe[i].SetPropertyBlock(null, fach[i]); continue; }
                // Erst dunkles Rot, heiß dann Orange
                block.SetVector(EMISSION, new Vector4(1, Mathf.Lerp(.05f, .22f, g), Mathf.Lerp(.004f, .025f, g), 1) * (GLUT * g));
                scheibe[i].SetPropertyBlock(block, fach[i]);
            }
        }

        // ---------- Fehlzündungen ----------
        float gasVorher, sperre, bisKnall, drehzahl, rauchZeit, rauchRest;
        int altGang, knaller;
        Vector3 fahrt;

        void Zuende(in Stand s, float dt)
        {
            drehzahl = s.drehzahl;
            fahrt = s.haltung * Vector3.forward * s.tempo;
            sperre -= dt;
            bisKnall -= dt;
            // Gas weg bei hoher Drehzahl: eine kurze Salve, danach erst einmal Ruhe
            if (gasVorher - s.gas > .45f && drehzahl > 4600 && sperre <= 0) { knaller = R.Range(2, 5); bisKnall = .03f; sperre = 1.1f; }
            // Gangwechsel: hoch unter Last ein kräftiger Schlag, herunter beim Bremsen manchmal einer
            else if (s.gang > altGang && altGang > 0 && drehzahl > 5400 && s.gas > .6f && R.value < .75f) { knaller = Mathf.Max(knaller, 1); bisKnall = 0; }
            else if (s.gang < altGang && s.gang > 0 && drehzahl > 4200 && s.gas < .2f && R.value < .5f) { knaller = Mathf.Max(knaller, 1); bisKnall = .05f; }
            altGang = s.gang;
            gasVorher += (s.gas - gasVorher) * (1 - Mathf.Exp(-dt * 5));
            if (drehzahl < 3000) knaller = 0;
            if (knaller > 0 && bisKnall <= 0)
            {
                knaller--;
                bisKnall = R.Range(.07f, .2f);
                Knall(Mathf.Lerp(.55f, 1.05f, Mathf.InverseLerp(3200, 7000, drehzahl)) * R.Range(.75f, 1.15f));
            }
            // Rauchfahne zieht kurz nach
            rauchZeit -= dt;
            if (rauchZeit <= 0) return;
            for (rauchRest += 16 * dt; rauchRest >= 1; rauchRest--) Puff(R.Range(.07f, .11f), 1.2f, .30f);
        }

        void Knall(float kraft)
        {
            staerke = kraft;
            alter = 0;
            dauer = R.Range(.07f, .12f);
            if (flamme)
            {
                flamme.transform.localRotation = Quaternion.Euler(R.Range(-4f, 4f), R.Range(-4f, 4f), R.Range(0f, 360f));
                streckung = R.Range(.8f, 1.35f);
            }
            Puff(R.Range(.10f, .15f) * kraft, 3.2f, .55f);
            Puff(R.Range(.08f, .12f) * kraft, 1.8f, .45f);
            rauchZeit = .35f;
        }

        // ---------- Flamme und Blitz ----------
        MeshRenderer flamme;
        Mesh netz;
        Light blitz;
        float alter = 1, dauer = .1f, staerke, streckung = 1;

        void FlammeAnlegen()
        {
            netz = Flammennetz();
            var o = new GameObject("Auspuffflamme");
            o.transform.SetParent(wagen.aufbau, false);
            o.transform.localPosition = AUSPUFF;
            o.AddComponent<MeshFilter>().sharedMesh = netz;
            flamme = o.AddComponent<MeshRenderer>();
            flamme.sharedMaterials = wagen.flammenStoff;
            flamme.shadowCastingMode = ShadowCastingMode.Off;
            flamme.receiveShadows = false;
            flamme.lightProbeUsage = LightProbeUsage.Off;
            flamme.reflectionProbeUsage = ReflectionProbeUsage.Off;
            flamme.enabled = false;
            Stil.Schalter.Melde(o);

            var l = new GameObject("Auspuffblitz");
            l.transform.SetParent(wagen.aufbau, false);
            // ein Stück hinter dem Blech, damit Stoßfänger und Boden aufleuchten
            l.transform.localPosition = AUSPUFF + new Vector3(0, .05f, -.30f);
            l.AddHDLight(LightType.Point);
            blitz = l.GetComponent<Light>();
            blitz.lightUnit = LightUnit.Candela;
            blitz.useColorTemperature = false;
            blitz.color = new Color(1, .62f, .34f);
            blitz.range = 4;
            blitz.shadows = LightShadows.None;
            blitz.enabled = false;
        }

        /// Vier Lagen in der Reihenfolge von Wagen.flammenStoff: Zunge orange, Zunge blau, Schein orange, Kern blau. Alles zeigt nach hinten (−Z)
        static Mesh Flammennetz()
        {
            var p = new List<Vector3>();
            var uv = new List<Vector2>();
            var teile = new List<int>[4];
            void Viereck(int lage, Vector3 a, Vector3 u, Vector3 v)
            {
                int o = p.Count;
                p.Add(a); p.Add(a + u); p.Add(a + u + v); p.Add(a + v);
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(0, 1));
                (teile[lage] ??= new List<int>()).AddRange(new[] { o, o + 1, o + 2, o, o + 2, o + 3 });
            }
            void Zunge(int lage, float lang, float breit)
            {
                foreach (var q in new[] { Vector3.right, Vector3.up }) Viereck(lage, -q * breit / 2, Vector3.back * lang, q * breit);
            }
            void Scheibe(int lage, float weite, float z) => Viereck(lage, new Vector3(-weite / 2, -weite / 2, z), Vector3.right * weite, Vector3.up * weite);
            Zunge(0, .44f, .17f);
            Zunge(1, .20f, .09f);
            Scheibe(2, .60f, -.07f);
            Scheibe(3, .20f, -.03f);
            var m = new Mesh { name = "Auspuffflamme", subMeshCount = 4 };
            m.SetVertices(p);
            m.SetUVs(0, uv);
            for (int i = 0; i < 4; i++) m.SetTriangles(teile[i], i);
            m.RecalculateBounds();
            return m;
        }

        /// Klingt von selbst aus, auch wenn die Pause mitten im Knall kommt und Wagen.Zeige nicht mehr läuft
        void LateUpdate()
        {
            if (!flamme || !flamme.enabled && alter >= dauer) return;
            float t = alter / dauer;
            alter += Time.deltaTime;
            bool an = t < 1;
            flamme.enabled = an;
            // Innen schiene das Licht ohne Schatten durch das Blech
            blitz.enabled = an && !innen;
            if (!an) return;
            float g = staerke * (t < .2f ? Mathf.Lerp(.55f, 1, t * 5) : Mathf.Sqrt(1 - (t - .2f) / .8f));
            flamme.transform.localScale = new Vector3(g, g, g * streckung);
            blitz.intensity = CANDELA * staerke * (1 - t) * (1 - t);
        }

        void OnDisable()
        {
            alter = dauer;
            if (flamme) flamme.enabled = false;
            if (blitz) blitz.enabled = false;
            da = false;
        }
        void OnDestroy() { if (netz) Destroy(netz); }

        // ---------- Rauch ----------
        ParticleSystem rauch;

        void RauchAnlegen()
        {
            var o = new GameObject("Auspuffrauch");
            o.SetActive(false);
            o.transform.SetParent(transform, false);
            rauch = o.AddComponent<ParticleSystem>();
            var h = rauch.main;
            h.maxParticles = 48;
            h.simulationSpace = ParticleSystemSimulationSpace.World;
            h.gravityModifier = -.02f;
            h.playOnAwake = h.loop = true;
            h.startSpeed = 0;
            h.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            var e = rauch.emission; e.enabled = false;
            var f = rauch.shape; f.enabled = false;
            var g = rauch.sizeOverLifetime;
            g.enabled = true;
            g.size = new ParticleSystem.MinMaxCurve(5, new AnimationCurve(new Keyframe(0, .2f, 0, 2.6f), new Keyframe(.25f, .55f, 1, 1), new Keyframe(1, 1, .2f, 0)));
            var verlauf = new Gradient();
            verlauf.SetKeys(new[] { new GradientColorKey(Color.white, 0) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .08f), new GradientAlphaKey(.45f, .4f), new GradientAlphaKey(0, 1) });
            var c = rauch.colorOverLifetime;
            c.enabled = true; c.color = verlauf;
            var l = rauch.limitVelocityOverLifetime;
            l.enabled = true; l.limit = .4f; l.dampen = .10f;
            var w = rauch.rotationOverLifetime;
            w.enabled = true; w.z = new ParticleSystem.MinMaxCurve(-.5f, .5f);
            var t = rauch.textureSheetAnimation;
            t.enabled = true;
            t.mode = ParticleSystemAnimationMode.Grid;
            t.numTilesX = t.numTilesY = 4;
            t.animation = ParticleSystemAnimationType.SingleRow;
            t.rowMode = ParticleSystemAnimationRowMode.Random;
            t.frameOverTime = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0, 1, .74f));
            var r = o.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = wagen.rauchStoff;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.sortMode = ParticleSystemSortMode.Distance;
            // Genau die Reihenfolge, die Staub.shader liest
            r.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
            {
                ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV,
                ParticleSystemVertexStream.UV2, ParticleSystemVertexStream.AnimBlend, ParticleSystemVertexStream.SizeX,
            });
            o.SetActive(true);
            Stil.Schalter.Melde(o);
        }

        void Puff(float groesse, float schub, float dichte)
        {
            if (!rauch) return;
            var a = wagen.aufbau;
            rauch.Emit(new ParticleSystem.EmitParams
            {
                position = a.TransformPoint(AUSPUFF + new Vector3(0, 0, -.06f)),
                velocity = fahrt * R.Range(.35f, .55f) - a.forward * schub + new Vector3(R.Range(-.3f, .3f), R.Range(.1f, .5f), R.Range(-.3f, .3f)),
                startSize = groesse, startLifetime = R.Range(.6f, 1.1f), startColor = new Color(1, 1, 1, dichte),
            }, 1);
        }
    }
}
