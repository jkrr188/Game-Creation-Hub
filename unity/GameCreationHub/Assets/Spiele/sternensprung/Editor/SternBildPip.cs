using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sternensprung
{
    /// Pip: Bohne mit großen Augen, Schal und Spross. Haut ist ein durchgehendes Netz aus weich verschmolzenen Körpern,
    /// Augen echte Kugeln mit Lidern, Mund mit zwei Formen (offen, oh). Bewegt wird er von Laufzeit/PipBild
    public static partial class SternBild
    {
        static Vector3 S(Vector3 v, float q) => new(v.x * q, v.y, v.z);

        static float KopfForm(Vector3 p)
        {
            float d = Haut.Kugel(p, new(0, 1.0f, 0), new(.435f, .39f, .4f));
            // Backen links und rechts einzeln, sonst entsteht in der Mitte eine Kante
            foreach (int q in new[] { -1, 1 }) d = Haut.Weich(d, Haut.Kugel(p, new(q * .19f, .885f, .225f), new(.17f, .13f, .15f)), .18f);
            return d;
        }
        static float BauchForm(Vector3 p)
        {
            float d = Haut.Kugel(p, new(0, .475f, 0), new(.325f, .325f, .295f));
            return Haut.Weich(d, Haut.Kugel(p, new(0, .33f, -.3f), new(.085f, .08f, .085f)), .09f); // Stummelschwanz
        }
        static float ArmForm(Vector3 p)
        {
            var w = new Vector3(Mathf.Abs(p.x), p.y, p.z);
            Vector3 a = PipBild.SCHULTER, b = PipBild.ELLE, c = PipBild.HAND;
            float d = Haut.Weich(Haut.Kapsel(w, a, b, .078f, .066f), Haut.Kapsel(w, b, c, .066f, .062f), .03f);
            d = Haut.Weich(d, Haut.Kugel(w, c + new Vector3(.02f, -.035f, .008f), new(.082f, .1f, .088f)), .045f);
            return Haut.Weich(d, Haut.Kapsel(w, c + new Vector3(-.015f, -.01f, .05f), c + new Vector3(-.03f, .0f, .115f), .036f, .03f), .035f);
        }
        static float BeinForm(Vector3 p)
        {
            return Haut.Weich(Haut.Kapsel(p, S(PipBild.HUEFTE, -1), S(PipBild.KNOECHEL, -1), .125f, .092f), Haut.Kapsel(p, PipBild.HUEFTE, PipBild.KNOECHEL, .125f, .092f), .06f);
        }
        static float PipForm(Vector3 p) => Haut.Weich(Haut.Weich(Haut.Weich(KopfForm(p), BauchForm(p), .17f), ArmForm(p), .075f), BeinForm(p), .1f);
        /// Oberfläche von vorn: z an der Stelle x, y
        static float Vorn(float x, float y)
        {
            float z = .8f;
            for (int i = 0; i < 60; i++) { float d = PipForm(new(x, y, z)); z -= d * .9f; if (Mathf.Abs(d) < .0005f) break; }
            return z;
        }

        static void PipStoffe()
        {
            if (Stoffe.Gibt("st_pip")) return;
            // u = Blau → Creme, v = Rosa: die Haut braucht nur weiche Übergänge
            Color blau = Stoffe.Hex("#4cc4f2"), tief = Stoffe.Hex("#1f8fdc"), creme = Stoffe.Hex("#fff0da"), rosa = Stoffe.Hex("#ff8fa3");
            var farbe = Bild("pip", 128, 128, (x, y) =>
            {
                float u = x / 127f, v = y / 127f, k = Mathf.Clamp01((u - .5f) * 5 + .5f);
                var c = Color.Lerp(Color.Lerp(tief, blau, Mathf.Clamp01(u * 2.6f)), creme, k * k * (3 - 2 * k));
                return Color.Lerp(c, rosa, v * .85f);
            }, klemmen: true);
            // feiner Flaum: Normale in G und A, Helligkeit in R, Glätte in B
            var flaum = Bild("flaum", 256, 256, (x, y) =>
            {
                float H(int a, int b) => Rausch.KachelFbm(a / 256f, b / 256f, 48, 2, 3);
                float gx = H(x - 1, y) - H(x + 1, y), gy = H(x, y - 1) - H(x, y + 1);
                return new Color(.5f + (H(x, y) - .5f) * .14f, .5f + gy * 1.6f, .5f, .5f + gx * 1.6f);
            }, linear: true);
            Stoffe.Lit("st_pip", new Stoffe.Satz { farbe = farbe }, 1, Color.white, 0, .46f, 1, m =>
            {
                m.SetTexture("_DetailMap", flaum);
                m.SetTextureScale("_DetailMap", Vector2.one * 5);
                m.SetFloat("_LinkDetailsWithBase", 0);
                m.SetFloat("_UVDetail", 1);
                m.SetColor("_UVDetailsMappingMask", new Color(0, 1, 0, 0));
                m.SetFloat("_DetailAlbedoScale", 1);
                m.SetFloat("_DetailNormalScale", .55f);
                m.SetFloat("_DetailSmoothnessScale", 0);
            });
            var auge = Bild("auge", 512, 512, (x, y) =>
            {
                float u = (x + .5f) / 256 - 1, v = (y + .5f) / 256 - 1, r = Mathf.Sqrt(u * u + v * v), w = Mathf.Atan2(v, u);
                const float I = .69f, PU = .43f;
                var weiss = Color.Lerp(Stoffe.Hex("#fffdf8"), Stoffe.Hex("#d6dfec"), Mathf.Clamp01((r - .7f) * 2.4f));
                float strahl = .5f + .5f * Rausch.Kachel(w / 6.2832f + .5f, r * .25f, 42, 9);
                // Iris: unten hell wie eingefangenes Licht, außen dunkler Ring
                var iris = Color.Lerp(Stoffe.Hex("#7a3d12"), Stoffe.Hex("#ffb545"), Mathf.Clamp01(.42f - v * .95f + (strahl - .7f) * .55f));
                iris = Color.Lerp(iris, Stoffe.Hex("#2c1208"), Mathf.Clamp01((r - (I - .10f)) * 10));
                var c = Color.Lerp(iris, weiss, Mathf.Clamp01((r - I) * 60 + .5f));
                return Color.Lerp(Stoffe.Hex("#0a0608"), c, Mathf.Clamp01((r - PU) * 45 + .5f));
            }, klemmen: true);
            Stoffe.Lit("st_auge", new Stoffe.Satz { farbe = auge }, 1, Color.white, 0, .95f, 1, m => { m.SetFloat("_CoatMask", 1); });
            Stoffe.Glatt("st_glanz_auge", "#ffffff", .9f, 0, m => Glimmt(m, "#ffffff", 1.4f));
            var mund = Bild("mund", 64, 64, (x, y) =>
            {
                float u = x / 31.5f - 1, v = y / 63f, zunge = Mathf.Clamp01((.5f - .22f * u * u - v) * 9);
                return Color.Lerp(Stoffe.Hex("#4a0f1c"), Stoffe.Hex("#ff6f7f"), zunge);
            }, klemmen: true);
            Stoffe.Lit("st_mund", new Stoffe.Satz { farbe = mund }, 1, Color.white, 0, .5f, 1, Doppelt);
            var schal = Bild("schal", 64, 512, (x, y) =>
            {
                float v = y / 512f, masche = .86f + .14f * Mathf.Abs(Mathf.Sin(x / 64f * Mathf.PI * 8 + Mathf.Abs(Mathf.Repeat(y / 9f, 1) - .5f) * 2));
                float streif = v > .84f && v < .885f || v > .92f && v < .965f ? 1 : 0;
                return Color.Lerp(Stoffe.Hex("#ef3340"), Stoffe.Hex("#ffe9c8"), streif) * masche;
            }, klemmen: true);
            Stoffe.Lit("st_schal", new Stoffe.Satz { farbe = schal }, 1, Color.white, 0, .22f, 1, Doppelt);
            Stoffe.Glatt("st_schuh", "#ffb91c", .66f, 0, m => { m.SetFloat("_CoatMask", .5f); });
            Stoffe.Glatt("st_braue", "#1b3f86", .3f);
        }

        public static GameObject Pip(Transform eltern)
        {
            Bereit();
            PipStoffe();
            var o = Leer(eltern, "Pip");
            var b = o.AddComponent<PipBild>();
            Transform K(Transform e, string n, Vector3 p) { var t = Leer(e, n).transform; t.localPosition = p; return t; }
            Transform[] Paar(Func<int, float, Transform> f) => new[] { f(0, -1), f(1, 1) };

            // Gelenke in Ruhelage
            b.quetsch = K(o.transform, "Quetsch", Vector3.zero);
            b.dreh = K(b.quetsch, "Dreh", new(0, PipBild.MITTE, 0));
            float hy = PipBild.HUEFTE.y, ny = PipBild.NACKEN;
            b.koerper = K(b.dreh, "Körper", new(0, hy - PipBild.MITTE, 0));
            b.kopf = K(b.koerper, "Kopf", new(0, ny - hy, 0));
            b.arm = Paar((i, q) => K(b.koerper, "Arm " + i, S(PipBild.SCHULTER, q) - Vector3.up * hy));
            b.unterarm = Paar((i, q) => K(b.arm[i], "Unterarm " + i, S(PipBild.ELLE - PipBild.SCHULTER, q)));
            b.bein = Paar((i, q) => K(b.dreh, "Bein " + i, S(PipBild.HUEFTE, q) - Vector3.up * PipBild.MITTE));
            b.fuss = Paar((i, q) => K(b.dreh, "Fuß " + i, S(PipBild.KNOECHEL, q) - Vector3.up * PipBild.MITTE));

            HautNetz(o.transform, b);
            Kopfteile(b, K, Paar);
            Schuhe(b);
            Schal(o.transform, b);
            return o;
        }

        static readonly (float x, float y, float r)[] TUPFEN = { (0, 1.2f, .046f), (.13f, 1.11f, .036f), (0, 1.03f, .038f), (.15f, .52f, .034f), (.05f, .60f, .026f) };

        static void HautNetz(Transform o, PipBild b)
        {
            var (v, n, t) = Haut.Netz(PipForm, new(-.66f, .06f, -.52f), new(.66f, 1.5f, .56f), .0185f);
            var knochen = new[] { b.koerper, b.kopf, b.arm[0], b.arm[1], b.unterarm[0], b.unterarm[1], b.bein[0], b.bein[1] };
            var uv = new Vector2[v.Count];
            var uv1 = new Vector2[v.Count];
            var g = new BoneWeight[v.Count];
            float W(float a, float e0, float e1) { float k = Mathf.Clamp01((a - e0) / (e1 - e0)); return k * k * (3 - 2 * k); }
            for (int i = 0; i < v.Count; i++)
            {
                var p = v[i];
                float ax = Mathf.Abs(p.x);
                // Farbe: Bauch, Schnauze und Hände creme, Wangen rosa
                float vorne = W(n[i].z, -.1f, .35f);
                float bauch = 1 - new Vector2(p.x / .235f, (p.y - .43f) / .26f).magnitude, schnauze = 1 - new Vector2(p.x / .185f, (p.y - .845f) / .105f).magnitude;
                float hand = .5f + (Vector3.Dot(new Vector3(ax, p.y, p.z) - PipBild.HAND, (PipBild.HAND - PipBild.ELLE).normalized) + .012f) * 13 * W(ax, .37f, .4f) - (1 - W(ax, .37f, .4f));
                float schwanz = .5f - ((p - new Vector3(0, .33f, -.35f)).magnitude - .062f) * 9;
                float hell = Mathf.Max((bauch * 1.7f + .5f) * vorne, Mathf.Max(hand, schwanz));
                float grund = .38f * W(p.y, .3f, 1.25f) * (.55f + .45f * W(n[i].y, -.8f, .9f)); // oben eine Spur heller
                // Schnauze nur eine Spur heller, auf dem Rücken helle Tupfen: die Kamera sieht Pip meist von hinten
                grund = Mathf.Max(grund, .4f * W(schnauze, -.25f, .6f) * vorne);
                if (n[i].z < 0) foreach (var (tx, ty, tr) in TUPFEN) hell = Mathf.Max(hell, .5f + (tr - new Vector2(ax - tx, p.y - ty).magnitude) * 11);
                float wange = 1 - new Vector2((ax - .27f) / .085f, (p.y - .885f) / .062f).magnitude;
                uv[i] = new(Mathf.Clamp(Mathf.Max(grund, hell), .01f, .99f), W(wange, 0, .75f) * .8f * vorne);
                uv1[i] = new(Mathf.Atan2(p.x, p.z) * .36f, p.y);
                // Knochen: nächster Körper gewinnt, Übergänge weich
                float dk = Mathf.Min(KopfForm(p), BauchForm(p)), da = ArmForm(p), db = BeinForm(p);
                float wa = W(ax, .235f, .335f) * W(dk - da, -.03f, .05f), wu = W(Vector3.Dot(new Vector3(ax, p.y, p.z) - PipBild.ELLE, (PipBild.HAND - PipBild.SCHULTER).normalized), -.045f, .045f);
                float wb = W(PipBild.HUEFTE.y - p.y, -.02f, .13f) * W(dk - db, -.05f, .06f), wk = W(p.y, .62f, .77f);
                int r = p.x < 0 ? 0 : 1;
                g[i] = Gewicht((0, (1 - wa) * (1 - wb) * (1 - wk)), (1, (1 - wa) * (1 - wb) * wk), (2 + r, wa * (1 - wu)), (4 + r, wa * wu), (6 + r, (1 - wa) * wb));
            }
            var m = new Mesh { name = "Pip Haut", indexFormat = IndexFormat.UInt32 };
            m.SetVertices(v);
            m.SetNormals(n);
            m.uv = uv;
            m.uv2 = uv1;
            m.SetTriangles(t, 0);
            m.boneWeights = g;
            m.bindposes = knochen.Select(k => k.worldToLocalMatrix * o.localToWorldMatrix).ToArray();
            m.RecalculateBounds();
            m.RecalculateTangents();
            var h = Leer(o, "Haut").AddComponent<SkinnedMeshRenderer>();
            h.sharedMesh = Lege(m);
            h.bones = knochen;
            h.rootBone = b.koerper;
            h.sharedMaterial = Stoffe.Hol("st_pip");
            h.localBounds = new Bounds(new Vector3(0, .35f, 0), new Vector3(2, 2.2f, 2));
            h.quality = SkinQuality.Bone4;
        }
        /// Die vier stärksten, auf Summe 1
        static BoneWeight Gewicht(params (int k, float w)[] l)
        {
            var q = l.OrderByDescending(a => a.w).Take(4).ToArray();
            float s = q.Sum(a => a.w);
            if (s < 1e-5f) return new BoneWeight { boneIndex0 = 0, weight0 = 1 };
            return new BoneWeight
            {
                boneIndex0 = q[0].k, weight0 = q[0].w / s, boneIndex1 = q[1].k, weight1 = q[1].w / s,
                boneIndex2 = q[2].k, weight2 = q[2].w / s, boneIndex3 = q[3].k, weight3 = q[3].w / s,
            };
        }

        static void Kopfteile(PipBild b, Func<Transform, string, Vector3, Transform> K, Func<Func<int, float, Transform>, Transform[]> Paar)
        {
            var nk = Vector3.up * PipBild.NACKEN;
            const float R = .142f;
            Vector2 blau = new(.3f, .02f);
            var kugel = new Modell();
            kugel.Kugel("st_auge", Vector3.zero, Vector3.one * R, 40, null, d => d.z > 0 ? new Vector2(d.x * .5f + .5f, d.y * .5f + .5f) : new Vector2(.5f + d.normalized.x * .499f, .98f));
            var augNetz = Lege(kugel.AlsMesh("Auge", out _));
            Mesh Lid(int s)
            {
                // halbe Schale mit gerundeter Kante, liegt knapp über dem Augapfel
                var m = new Modell();
                var profil = new Vector2[] { new(R * .99f, 0), new(R * 1.03f, -s * .006f), new(R * 1.085f, s * .004f), new(R * 1.08f, s * R * .2f), new(R * .95f, s * R * .52f),
                    new(R * .62f, s * R * .88f), new(.003f, s * R * 1.08f) };
                m.Dreh("st_pip", s > 0 ? profil : profil.Reverse().ToArray(), 36, null, (_, _) => blau, 3);
                return Lege(m.AlsMesh("Lid", out _));
            }
            Mesh lo = Lid(1), lu = Lid(-1);
            var pip = new[] { Stoffe.Hol("st_pip") };
            // Höhle: Augen sind höher als breit, alles darin wird mitgestreckt
            var hoehle = Paar((i, q) => { var t = K(b.kopf, "Höhle " + i, S(PipBild.AUGE, q) - nk); t.localScale = new(1, 1.2f, 1); t.localRotation = Quaternion.Euler(0, q * 9, 0); return t; });
            b.auge = Paar((i, q) => Setze(hoehle[i], "Auge " + i, augNetz, new[] { Stoffe.Hol("st_auge") }).transform);
            b.lidOben = Paar((i, q) => Setze(hoehle[i], "Lid oben " + i, lo, pip).transform);
            b.lidUnten = Paar((i, q) => Setze(hoehle[i], "Lid unten " + i, lu, pip).transform);
            for (int i = 0; i < 2; i++)
            {
                b.lidOben[i].localRotation = Quaternion.Euler(-54, 0, 0);
                b.lidUnten[i].localRotation = Quaternion.Euler(62, 0, 0);
                // Lichtpunkte bleiben stehen, auch wenn das Auge sich dreht
                var g = new Modell();
                foreach (var (d, r) in new[] { (new Vector3(.34f, .42f, .84f), .027f), (new Vector3(-.3f, -.32f, .9f), .0125f) })
                    g.Kugel("st_glanz_auge", d.normalized * R * 1.005f, new(r, r * .9f, r * .3f), 14, null, null, Quaternion.LookRotation(d.normalized));
                Setze(hoehle[i], "Glanz", g, false);
            }
            b.braue = Paar((i, q) =>
            {
                var t = K(b.kopf, "Braue " + i, PipBild.BRAUE(q));
                var m = new Modell();
                m.Schlauch("st_braue", Enumerable.Range(0, 9).Select(k => { float u = k / 4f - 1; return new Vector3(u * .062f, -.018f * u * u, -.012f * u * u + .022f);
                    }).ToList(), u => .0165f * (1 - .5f * Mathf.Pow(Mathf.Abs(u * 2 - 1), 2)), 10);
                Setze(t, "Braue", m);
                return t;
            });

            // Nase
            var nase = new Modell();
            nase.Kugel("st_glanz", new Vector3(0, .938f, Vorn(0, .938f) + .006f) - nk, new(.03f, .021f, .022f), 18, null, d => P(F.Blau, .3f + .2f * d.y));
            Setze(b.kopf, "Nase", nase);
            Mund(b, nk);

            // Spross: Stängel mit zwei dicken Blättern
            b.spross = K(b.kopf, "Spross", new Vector3(0, 1.375f, -.01f) - nk);
            var st = new Modell();
            st.Schlauch("st_bunt", new[] { new Vector3(0, -.03f, 0), new(.006f, .05f, -.004f), new(0, .115f, 0) }, u => .021f - .006f * u, 9, (_, u) => P(F.Laub1, .45f + .3f * u));
            Setze(b.spross, "Stängel", st);
            Transform Blatt(string n, float q)
            {
                var t = K(b.spross, n, new(0, .11f, 0));
                var m = new Modell();
                // gewölbtes Blatt: Oberseite hell, Mittelrippe als Kerbe
                m.Kugel("st_glanz", Vector3.zero, Vector3.one, 28, null, d => P(F.Laub1, .55f + .3f * d.y - .12f * Mathf.Exp(-d.z * d.z * 90)), null);
                var netz = m.AlsMesh("Blatt", out var mats);
                netz.vertices = netz.vertices.Select(p =>
                {
                    float l = (p.x + 1) / 2, breit = Mathf.Pow(Mathf.Max(0, Mathf.Sin(Mathf.Pow(l, .8f) * Mathf.PI)), .75f);
                    return new Vector3(q * l * .19f, .085f * Mathf.Sin(l * 2.1f) + p.y * .014f - Mathf.Exp(-p.z * p.z * 60) * .004f + .018f * p.z * p.z, p.z * .072f * Mathf.Max(.25f, breit));
                }).ToArray();
                if (q < 0) netz.triangles = netz.triangles.Reverse().ToArray();
                netz.RecalculateNormals();
                netz.RecalculateBounds();
                netz.RecalculateTangents();
                Setze(t, "Blatt", Lege(netz), mats.Select(Stoffe.Hol).ToArray());
                return t;
            }
            b.blattL = Blatt("Blatt links", -1);
            b.blattR = Blatt("Blatt rechts", 1);
        }

        /// Mund als Fläche, die der Schnauze folgt. Grundform = Lächeln, Formen: offen, oh
        static void Mund(PipBild b, Vector3 nk)
        {
            const int U = 24, V = 8;
            Vector3[] Form(Func<float, float, Vector2> f)
            {
                var r = new Vector3[(U + 1) * (V + 1)];
                for (int j = 0; j <= V; j++) for (int i = 0; i <= U; i++)
                {
                    var p = f(i / (float)U * 2 - 1, j / (float)V);
                    r[j * (U + 1) + i] = new Vector3(p.x, p.y, Vorn(p.x, p.y) + .0035f) - nk;
                }
                return r;
            }
            float Rund(float u) => Mathf.Sqrt(Mathf.Max(0, 1 - u * u));
            var ruhe = Form((u, v) => new(u * .088f, .862f + .034f * u * u * (1.35f - .35f * u * u) + (v - .5f) * .015f * Mathf.Pow(Rund(u), .7f)));
            var offen = Form((u, v) => new(u * .094f, Mathf.Lerp(.875f + .022f * u * u - .092f * Mathf.Pow(Rund(u), .9f), .878f + .022f * u * u, v)));
            var oh = Form((u, v) => new(u * .043f, .853f + (v - .5f) * .098f * Rund(u)));
            var m = new Mesh { name = "Mund" };
            m.vertices = ruhe;
            m.normals = ruhe.Select(p => Haut.Steigung(PipForm, p + nk)).ToArray();
            m.uv = Enumerable.Range(0, ruhe.Length).Select(k => new Vector2(k % (U + 1) / (float)U, k / (U + 1) / (float)V)).ToArray();
            var t = new List<int>();
            for (int j = 0; j < V; j++) for (int i = 0; i < U; i++) { int a = j * (U + 1) + i, c = a + U + 1; t.AddRange(new[] { a, a + 1, c, a + 1, c + 1, c }); }
            m.triangles = t.ToArray();
            Vector3[] Ab(Vector3[] q) => q.Select((p, i) => p - ruhe[i]).ToArray();
            m.AddBlendShapeFrame("offen", 100, Ab(offen), null, null);
            m.AddBlendShapeFrame("oh", 100, Ab(oh), null, null);
            m.RecalculateBounds();
            m.RecalculateTangents();
            var r2 = Leer(b.kopf, "Mund").AddComponent<SkinnedMeshRenderer>();
            r2.sharedMesh = Lege(m);
            r2.sharedMaterial = Stoffe.Hol("st_mund");
            r2.shadowCastingMode = ShadowCastingMode.Off;
            r2.localBounds = new Bounds(new Vector3(0, .1f, .35f), Vector3.one * .4f);
            b.mund = r2;
        }

        static void Schuhe(PipBild b)
        {
            for (int i = 0; i < 2; i++)
            {
                float q = i == 0 ? -1 : 1;
                var m = new Modell();
                // knubbeliger Schuh, vorn dicker; Ursprung = Knöchel, Sohle auf −.12
                Vector3 Leib(Vector3 d)
                {
                    float vor = Mathf.Clamp01(d.z * .5f + .5f);
                    return new(d.x * Mathf.Lerp(.098f, .138f, vor), Mathf.Max(-.078f, d.y * Mathf.Lerp(.1f, .115f, vor) + .004f), .045f + d.z * .178f);
                }
                Kugelig(m, "st_schuh", Leib, 30);
                // Sohle folgt dem Umriss des Schuhs
                Vector3 Sohle(int k, int j)
                {
                    float a = k % 36 * Mathf.PI * 2 / 36, y = j / 6f * Mathf.PI, dick = .82f + .2f * Mathf.Sin(y);
                    float x = Mathf.Cos(a), z = Mathf.Sin(a), r = j == 0 || j == 6 ? 0 : 1;
                    return new(x * Mathf.Lerp(.108f, .146f, z * .5f + .5f) * dick * r, -.094f - .026f * Mathf.Cos(y), .045f + z * .185f * dick * r);
                }
                m.Gitter("st_weiss", 36, 6, Sohle, (k, j) => new(k * .03f, j * .02f), true, p => p - new Vector3(0, -.094f, .045f));
                m.Schlauch("st_schuh", Kreis(.078f, .07f, 29), _ => .03f, 10, null, false); // Bund
                m.Schlauch("st_weiss", Enumerable.Range(0, 9).Select(k => { float u = k / 4f - 1; return new Vector3(u * .085f, .062f - .055f * u * u, .118f - .018f * u * u);
                    }).ToList(), _ => .014f, 8);
                Setze(b.fuss[i], "Schuh", m);
            }
        }
        static void Kugelig(Modell m, string mat, Func<Vector3, Vector3> f, int seg)
        {
            m.Gitter(mat, seg, seg / 2, (i, j) =>
            {
                float a = i % seg * Mathf.PI * 2 / seg, b = Mathf.PI * j / (seg / 2);
                return f(new(Mathf.Cos(a) * Mathf.Sin(b), -Mathf.Cos(b), Mathf.Sin(a) * Mathf.Sin(b)));
            }, (i, j) => new(i, j), true, p => p - new Vector3(0, 0, .045f));
        }

        static void Schal(Transform o, PipBild b)
        {
            float hy = PipBild.HUEFTE.y;
            var m = new Modell();
            // zwei Lagen um den Hals, folgen der Haut
            for (int lage = 0; lage < 2; lage++)
            {
                const int N = 48;
                float schief = lage == 0 ? .012f : -.016f, h0 = lage == 0 ? .725f : .665f, dick = lage == 0 ? .066f : .056f;
                Vector3 Um(int i)
                {
                    float a = i % N * Mathf.PI * 2 / N;
                    var d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                    float y = h0 + schief * Mathf.Sin(a * 2 + 1) - .016f * Mathf.Cos(a), r = .2f;
                    while (r < .6f && PipForm(new Vector3(0, y, 0) + d * r) < 0 && r < .345f) r += .004f;
                    return new Vector3(0, y - hy, 0) + d * (r + dick * .28f);
                }
                m.Schlauch("st_schal", Enumerable.Range(0, N + 1).Select(Um).ToList(),
                    t => dick * (1 + .09f * Mathf.Sin(t * Mathf.PI * 20 + lage) + .05f * Mathf.Sin(t * Mathf.PI * 8)), 14, (u, t) => new(Mathf.Repeat(u * 2, 1),
                        .1f + .6f * Mathf.Abs(t * 2 - 1)), false, Vector3.up);
            }
            // Knoten hinten links
            var kn = new Vector3(-.13f, .69f - hy, -.335f);
            m.Kugel("st_schal", kn, new(.082f, .068f, .06f), 20, d => 1 + .06f * Mathf.Sin(d.x * 11), d => new(d.x * .5f + .5f, .3f));
            Setze(b.koerper, "Schal", m);
            b.knoten = new[] { kn + new Vector3(-.035f, -.02f, -.03f), kn + new Vector3(.04f, -.02f, -.025f) };
            var z = Leer(o, "Schal-Enden");
            b.schal = z.AddComponent<MeshFilter>();
            var r2 = z.AddComponent<MeshRenderer>();
            r2.sharedMaterial = Stoffe.Hol("st_schal");
        }
    }
}
