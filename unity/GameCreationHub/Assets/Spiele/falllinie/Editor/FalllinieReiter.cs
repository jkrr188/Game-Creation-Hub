using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Falllinie
{
    /// Netz des Downhill-Fahrers, aus MotocrossFahrer abgeleitet: lockeres Trikot, enge Hose mit Knieschonern, flache Schuhe,
    /// kurze Handschuhe mit einem Finger am Bremshebel, Vollvisierhelm. Rumpf, Arme und Beine sind je ein Netz mit Knochen.
    /// Gebaut wird gestreckt (y entlang des Glieds), Laufzeit/Reiter.cs beugt es
    public static class FalllinieReiter
    {
        const float ARM_A = .295f, ARM_B = .285f, BEIN_A = .435f, BEIN_B = .40f, VORN = Mathf.PI / 2;
        const int SEG = 28;
        const string HELM = "Assets/Spiele/motocross/CCBY/helm.glb";

        static Vector4 R(float y, float x, float z, float v = 0) => new(y, x, z, v);
        static float Glocke(float v, float mitte, float breite) { v = (v - mitte) / breite; return Mathf.Exp(-v * v); }
        static float Weich(float a, float b, float v) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, v));

        /// Falten im Stoff: schräge, verschieden starke Wülste
        static float Falte(float w, float y, float dichte, float n)
        {
            float a = Mathf.Sin(y * dichte + 1.3f * Mathf.Sin(w + n) + .8f * Mathf.Sin(2 * w + n * 2.1f));
            float b = Mathf.Sin(y * dichte * 1.7f + 1.9f * Mathf.Sin(w * 2 + n * 3) + n);
            return (a + .5f * b) * .6f;
        }

        static Transform Leer(string n, Transform e, Vector3 ort = default)
        {
            var o = new GameObject(n).transform;
            o.SetParent(e, false);
            o.localPosition = ort;
            return o;
        }

        static Renderer Haengen(string n, Transform wurzel, Bauteil h, Transform[] knochen, Matrix4x4[] ruhe)
        {
            var r = Leer(n, wurzel).gameObject.AddComponent<SkinnedMeshRenderer>();
            var m = h.AlsMesh(n, out var mats);
            m.bindposes = ruhe.Select(x => x.inverse).ToArray();
            r.sharedMesh = FalllinieBild.Lege(m, 0);
            r.bones = knochen;
            r.rootBone = wurzel;
            r.sharedMaterials = mats.Select(Stoffe.Hol).ToArray();
            r.localBounds = new Bounds(new Vector3(0, .1f, .1f), new Vector3(2.4f, 2.6f, 2.4f));
            return r;
        }

        // ---------- Querschnitte: Höhe, Halbmesser x, Halbmesser z, Versatz z ----------
        static readonly Vector4[] BECKEN =
        {
            R(-.13f, .096f, .102f, -.030f), R(-.08f, .146f, .136f, -.030f), R(-.02f, .164f, .145f, -.026f), R(.045f, .150f, .122f, -.014f), R(.10f, .125f, .100f, -.004f),
        };
        static readonly Vector4[] TRIKOT =
        {
            R(-.075f, .176f, .158f, -.022f), R(-.03f, .182f, .160f, -.020f), R(.04f, .176f, .150f, -.012f), R(.12f, .170f, .138f), R(.20f, .172f, .134f, .004f),
            R(.29f, .182f, .138f, .006f), R(.37f, .184f, .134f, .002f), R(.425f, .160f, .112f, -.006f), R(.47f, .110f, .088f, -.006f), R(.505f, .080f, .076f, .002f), R(.53f, .070f, .070f, .008f),
        };
        static readonly Vector4[] AERMEL =
        {
            R(-.13f, .056f, .060f), R(-.07f, .073f, .078f), R(0, .076f, .078f), R(.06f, .070f, .072f), R(.15f, .063f, .065f), R(.23f, .060f, .061f), R(.295f, .059f, .061f),
            R(.35f, .058f, .059f), R(.43f, .053f, .054f), R(.50f, .046f, .047f), R(.548f, .040f, .041f),
        };
        static readonly Vector4[] ELLE = { R(.50f, .035f, .037f), R(.56f, .030f, .031f), R(.60f, .028f, .027f) };
        static readonly Vector4[] HOSE =
        {
            R(-.13f, .070f, .080f, -.01f), R(-.06f, .090f, .104f, -.006f), R(.03f, .095f, .108f), R(.10f, .092f, .102f), R(.20f, .083f, .092f), R(.31f, .073f, .082f),
            R(.39f, .069f, .080f, .006f), R(.435f, .068f, .083f, .011f), R(.49f, .064f, .076f, .004f), R(.55f, .061f, .071f, -.007f), R(.62f, .057f, .065f, -.011f),
            R(.70f, .049f, .055f, -.007f), R(.775f, .043f, .049f, -.002f),
        };
        static readonly Vector4[] KNOECHEL = { R(.74f, .036f, .041f), R(.80f, .037f, .043f, .002f), R(.86f, .039f, .047f, .003f) };

        public static void Material()
        {
            string t = FalllinieBild.Spiel + "/Texturen/", m = "Assets/Spiele/motocross/Texturen/";
            var falten = Stoffe.Tex(m + "falten_normal.jpg", normal: true, klemmen: true);
            foreach (var n in new[] { "trikot", "aermel", "hose" })
            {
                var satz = new Stoffe.Satz { farbe = Stoffe.Tex(t + n + ".jpg", klemmen: true), normal = falten };
                Stoffe.Lit(n, satz, 1, Color.white, 0, .20f, n == "hose" ? .7f : 1, x => x.SetFloat("_Metallic", 0));
            }
            var helm = new Stoffe.Satz { farbe = Stoffe.Tex(t + "helm_farbe.jpg", klemmen: true), normal = Stoffe.Tex(m + "helm_normal.jpg", normal: true, klemmen: true), maske = Stoffe.Tex(m + "helm_maske.png", linear: true, klemmen: true) };
            Stoffe.Lit("helm", helm, 1, Color.white, 0, .85f, 1, x => x.SetFloat("_CoatMask", .6f));
            Stoffe.Glatt("handschuh", "#1a1c20", .28f);
            Stoffe.Glatt("handruecken", "#e4501b", .30f);
            Stoffe.Glatt("polster", "#23262b", .5f);
            Stoffe.Glatt("polster_hell", "#d9d6cc", .5f);
            Stoffe.Glatt("naht", "#101216", .2f);
            Stoffe.Glatt("haut", "#a8765a", .42f);
            Stoffe.Glatt("brille", "#241004", .95f, .3f);
            Stoffe.Glatt("schuh", "#22252a", .32f);
            Stoffe.Glatt("sohle", "#b98d58", .25f);
        }

        public static Reiter Baue(Rad rad)
        {
            var o = Leer("Fahrer", rad.koerper);
            var f = o.gameObject.AddComponent<Reiter>();
            f.rad = rad;
            f.becken = Leer("Becken", o);
            f.torso = Leer("Torso", o, Reiter.LENDE);
            f.brust = Leer("Brust", f.torso, Reiter.BRUST);
            f.kopf = Leer("Kopf", f.brust, Reiter.HALS);
            f.rumpf = new[] { Rumpf(o, f) }.Concat(Kopf(f.kopf)).ToArray();
            f.arme = new[] { Arm(o, -1), Arm(o, 1) };
            f.beine = new[] { Bein(o, -1), Bein(o, 1) };
            return f;
        }

        static Renderer Rumpf(Transform o, Reiter f)
        {
            float y1 = Reiter.LENDE.y, y2 = y1 + Reiter.BRUST.y, y3 = y2 + Reiter.HALS.y;
            var h = new Bauteil
            {
                knochen = p => p.y < y1 + .09f ? (0, 1, Weich(y1 - .07f, y1 + .07f, p.y)) : p.y < y2 + .12f ? (1, 2, Weich(y2 - .09f, y2 + .09f, p.y)) : (2, 3, Weich(.515f, y3, p.y)),
            };
            h.Rohr("hose", BECKEN, SEG + 8, .012f, null, 2.3f, true, (w, y) => .003f * Falte(w, y, 95, 1));
            // Das Trikot hängt locker über den Bund, hinten flattert es ein wenig
            h.Rohr("trikot", TRIKOT, SEG + 16, .009f, null, 2.25f, false, (w, y) =>
            {
                float hinten = Mathf.Max(0, -Mathf.Sin(w));
                float stark = .0095f * Glocke(y, .06f, .09f) + .0055f * Glocke(y, .22f, .11f) + .0035f * Glocke(y, .36f, .06f) + .0016f;
                return stark * Falte(w, y, 78, 2) + .020f * hinten * Glocke(y, .06f, .12f) - .010f * Glocke(y, -.075f, .02f);
            });
            h.Rohr("naht", new[] { R(.512f, .080f, .079f, .003f), R(.530f, .078f, .078f, .007f), R(.545f, .072f, .072f, .010f) }, SEG, .008f);
            h.Rohr("naht", new[] { R(.50f, .064f, .064f, .006f), R(.58f, .060f, .062f, .012f), R(.66f, .062f, .066f, .016f) }, SEG, .012f);
            var knochen = new[] { f.becken, f.torso, f.brust, f.kopf };
            var ruhe = new[] { Matrix4x4.identity, Matrix4x4.Translate(Reiter.LENDE), Matrix4x4.Translate(Reiter.LENDE + Reiter.BRUST), Matrix4x4.Translate(Reiter.LENDE + Reiter.BRUST + Reiter.HALS) };
            return Haengen("Rumpf", o, h, knochen, ruhe);
        }

        static Renderer[] Kopf(Transform kopf)
        {
            var h = Glb.Lies(HELM, true, null, n => n == "Object_4")[0];
            var bb = h.mesh.bounds;
            float hs = .275f / bb.size.x;
            h.mesh.vertices = h.mesh.vertices.Select(v => (v - bb.center) * hs).ToArray();
            h.mesh.RecalculateBounds();
            var a = Leer("Helm", kopf, new Vector3(0, .085f, .035f)).gameObject;
            a.AddComponent<MeshFilter>().sharedMesh = FalllinieBild.Lege(h.mesh, 0);
            var ra = a.AddComponent<MeshRenderer>();
            ra.sharedMaterials = new[] { Stoffe.Hol("helm") };
            // Gesicht, Brille mit Rahmen und gewölbtem Glas
            var g = new Bauteil();
            g.Rohr("naht", new[] { R(-.10f, .058f, .062f), R(0, .066f, .078f, .008f), R(.09f, .086f, .096f, .010f), R(.19f, .072f, .080f) }, 20, .02f);
            var brille = new[] { R(.030f, .092f, .118f, .014f), R(.10f, .100f, .126f, .014f), R(.17f, .092f, .118f, .010f) };
            g.Platte("polster", brille, 2.5f, VORN, 1.00f, .100f, .048f, .016f);
            g.Platte("polster_hell", brille, 2.5f, VORN, .93f, .100f, .042f, .021f);
            g.Platte("brille", brille, 2.5f, VORN, .84f, .101f, .034f, .026f);
            g.Platte("polster", brille, 2.5f, VORN, .22f, .052f, .020f, .022f);
            var m = g.AlsMesh("Gesicht", out var mats);
            var b = Leer("Gesicht", kopf).gameObject;
            b.AddComponent<MeshFilter>().sharedMesh = FalllinieBild.Lege(m, 0);
            var rb = b.AddComponent<MeshRenderer>();
            rb.sharedMaterials = mats.Select(Stoffe.Hol).ToArray();
            return new Renderer[] { ra, rb };
        }

        static Reiter.Glied Arm(Transform o, int s)
        {
            string l = s < 0 ? " links" : " rechts";
            var g = new Reiter.Glied
            {
                s = s, a = ARM_A, b = ARM_B, wurzel = Leer("Schulter" + l, o), oben = Leer("Oberarm" + l, o), unten = Leer("Unterarm" + l, o), huelse = Leer("Bund" + l, o), ende = Leer("Hand" + l, o),
            };
            // Ruhelage: Hand gerade in Verlängerung des Unterarms, Handrücken zeigt wie der Ellbogen (+z)
            float z0 = ARM_A + ARM_B;
            var bund = Matrix4x4.TRS(new Vector3(0, z0, 0), Quaternion.LookRotation(Vector3.up, Vector3.forward), Vector3.one);
            var hand = bund * Matrix4x4.Translate(-Reiter.HANDGELENK);
            var h = new Bauteil { knochen = p => p.y < .10f ? (0, 1, Weich(-.07f, .06f, p.y)) : (1, 2, Weich(ARM_A - .065f, ARM_A + .065f, p.y)) };
            // Lockerer Ärmel mit großen Falten am Ellbogen, vorn ein enger Saum
            h.Rohr("aermel", AERMEL, SEG, .007f, null, 2, true, (w, y) =>
                (.0085f * Glocke(y, ARM_A - .01f, .085f) + .0060f * Glocke(y, .44f, .08f) + .0045f * Glocke(y, .06f, .05f) + .0016f) * Falte(w, y, 98, s + 3), new Rect(0, 1, 1, -1));
            h.Rohr("naht", new[] { R(.538f, .0415f, .0425f), R(.546f, .0420f, .0430f), R(.556f, .0405f, .0410f) }, SEG, .004f);
            h.Rohr("haut", ELLE, 20, .012f);

            Hand(h, s, z0, bund, hand);
            var knochen = new[] { g.wurzel, g.oben, g.unten, g.huelse, g.ende };
            var ruhe = new[] { Matrix4x4.identity, Matrix4x4.identity, Matrix4x4.Translate(new Vector3(0, ARM_A, 0)), bund, hand };
            Haengen("Arm" + l, o, h, knochen, ruhe);
            return g;
        }

        /// Handschuh: kurzer Bund mit Klettlasche, Mittelhand, vier Finger um den Griff (der Zeigefinger am Bremshebel), Daumen von unten
        static void Hand(Bauteil h, int s, float z0, Matrix4x4 bund, Matrix4x4 hand)
        {
            h.knochen = p => (3, 4, Weich(z0 - .035f, z0 + .02f, p.y));
            var MH = bund * Matrix4x4.TRS(default, Quaternion.Euler(90, 0, 0), new Vector3(1, 1, -1)); // y des Rohrs = Richtung Finger, z = Handrücken
            var mittel = new[]
            {
                R(-.034f, .0335f, .0330f), R(-.018f, .0325f, .0310f), R(.004f, .0335f, .0280f, -.001f), R(.030f, .0415f, .0245f, -.001f), R(.060f, .0460f, .0220f, .001f), R(.084f, .0455f, .0188f, .003f), R(.098f, .0425f, .0130f, .003f),
            };
            h.Rohr("handschuh", mittel, SEG, .005f, MH, 2.5f, true, (w, y) => (.0020f * Glocke(y, 0, .025f) + .0005f) * Falte(w, y, 260, 5));
            h.Rohr("naht", new[] { R(-.040f, .0345f, .0340f), R(-.034f, .0360f, .0352f), R(-.026f, .0350f, .0338f) }, SEG, .004f, MH, 2.4f);
            h.Platte("handruecken", mittel, 2.5f, VORN, 1.12f, .042f, .040f, .0050f, MH);
            h.Platte("polster", mittel, 2.5f, VORN, .60f, -.012f, .012f, .0062f, MH);
            h.Platte("polster_hell", mittel, 2.5f, VORN + s * .15f, .50f, .038f, .010f, .0070f, MH);
            h.Platte("polster", mittel, 2.5f, VORN, 1.0f, .074f, .013f, .0060f, MH);
            h.knochen = _ => (4, 4, 0);
            for (int i = 0; i < 4; i++)
            {
                float x = (i - 1.5f) * .0218f, k = i is 0 or 3 ? .93f : 1, d = .0118f * k;
                bool zeige = i == (s > 0 ? 0 : 3);
                Vector3 P(float grad, float rr) => hand.MultiplyPoint3x4(new Vector3(x, Mathf.Sin(grad * Mathf.Deg2Rad) * rr, Mathf.Cos(grad * Mathf.Deg2Rad) * rr));
                var bahn = zeige
                    ? new[] { P(118, .036f), P(84, .037f), P(52, .046f), P(30, .062f), P(12, .076f), P(-2, .079f), P(-12, .072f) }
                    : new[] { P(118, .036f), P(82, .0375f), P(48, .036f), P(12, .032f), P(-28, .0305f), P(-68, .0295f), P(-104, .029f) };
                var dick = zeige ? new[] { .9f * d, 1.12f * d, d, 1.04f * d, .92f * d, .86f * d, .70f * d } : new[] { .9f * d, 1.14f * d, d, 1.08f * d, .95f * d, .92f * d, .72f * d };
                h.Schlauch("handschuh", bahn, dick);
                var lage = Quaternion.LookRotation(hand.MultiplyVector(Vector3.forward), hand.MultiplyVector(Vector3.up));
                h.Kugel("polster", P(78, .0440f), new Vector3(.0084f, .0046f, .0100f), lage * Quaternion.Euler(25, 0, 0), 10);
                h.Kugel("naht", zeige ? P(38, .0645f) : P(28, .0420f), new Vector3(.0074f, .0052f, .0090f), lage * Quaternion.Euler(zeige ? 40 : 70, 0, 0), 10);
            }
            Vector3 D(float x, float y, float z) => hand.MultiplyPoint3x4(new Vector3(-s * x, y, z));
            h.Schlauch("handschuh", new[] { D(.022f, .020f, -.062f), D(.044f, .006f, -.046f), D(.056f, -.014f, -.026f), D(.058f, -.028f, -.004f), D(.052f, -.029f, .016f), D(.046f, -.024f, .029f) },
                new[] { .017f, .0160f, .0136f, .0126f, .0114f, .0088f });
        }

        static Reiter.Glied Bein(Transform o, int s)
        {
            string l = s < 0 ? " links" : " rechts";
            const float K = BEIN_A, FUSS = BEIN_A + BEIN_B;
            var g = new Reiter.Glied { s = s, a = BEIN_A, b = BEIN_B, wurzel = Leer("Hüftgelenk" + l, o), oben = Leer("Oberschenkel" + l, o), unten = Leer("Unterschenkel" + l, o), ende = Leer("Fuß" + l, o) };
            float aussen = s > 0 ? Mathf.PI : 0; // im Bein zeigt y nach unten, x ist deshalb gespiegelt
            var fuss = Matrix4x4.TRS(new Vector3(0, FUSS, 0), Quaternion.Euler(0, 0, 180), Vector3.one);
            var h = new Bauteil { knochen = p => p.y < .14f ? (0, 1, Weich(-.09f, .09f, p.y)) : (1, 2, Weich(K - .075f, K + .075f, p.y)) };
            h.Rohr("hose", HOSE, SEG + 4, .008f, null, 2.15f, true, (w, y) =>
                (.0060f * Glocke(y, K - .04f, .075f) * (1.1f - .8f * Mathf.Max(0, Mathf.Sin(w))) + .0050f * Glocke(y, .06f, .06f) + .0045f * Glocke(y, .72f, .06f) + .0012f) * Falte(w, y, 105, s + 7));
            // Knieschoner über der Hose: weiche Unterlage, harte Kappe, Schienbeinteil, zwei Riemen
            h.Platte("polster", HOSE, 2.15f, VORN, 1.02f, K + .030f, .135f, .012f);
            h.Platte("polster_hell", HOSE, 2.15f, VORN, .66f, K - .010f, .062f, .023f);
            h.Platte("polster", HOSE, 2.15f, VORN, .40f, K - .012f, .034f, .028f);
            h.Platte("polster_hell", HOSE, 2.15f, VORN, .46f, K + .105f, .042f, .018f);
            foreach (float y in new[] { K - .070f, K + .135f }) h.Platte("naht", HOSE, 2.15f, -VORN, 2.3f, y, .016f, .007f);

            // Flacher Schuh mit griffiger Sohle, weich in den Knöchel übergehend
            h.knochen = p => (2, 3, Weich(FUSS - .050f, FUSS + .030f, p.y));
            h.Rohr("naht", KNOECHEL, 22, .012f, null, 2.2f, true, (w, y) => .0012f * Falte(w, y, 210, 4));
            h.knochen = _ => (3, 3, 0);
            var FM = fuss * Matrix4x4.TRS(new Vector3(0, -.026f, 0), Quaternion.Euler(90, 0, 0), new Vector3(1, 1, -1)); // y des Rohrs = Richtung Zehen, z = Spann
            var schuh = new[]
            {
                R(-.078f, .030f, .034f), R(-.060f, .038f, .046f, .002f), R(-.025f, .042f, .056f, .004f), R(.020f, .041f, .052f), R(.060f, .044f, .042f, -.008f), R(.105f, .049f, .034f, -.016f), R(.150f, .047f, .029f, -.020f), R(.188f, .036f, .022f, -.025f),
            };
            h.Rohr("schuh", schuh, SEG, .009f, FM, 2.5f);
            h.Platte("handruecken", schuh, 2.5f, aussen, .34f, .030f, .052f, .0042f, FM);
            h.Platte("polster", schuh, 2.5f, VORN, 1.1f, .165f, .030f, .0045f, FM);
            h.Platte("polster_hell", schuh, 2.5f, VORN, .42f, .062f, .044f, .0060f, FM);
            for (int i = 0; i < 5; i++) h.Platte("naht", schuh, 2.5f, VORN, .55f, .030f + i * .017f, .0036f, .0092f, FM); // Schnürung
            var SM = fuss * Matrix4x4.TRS(new Vector3(0, -.070f, 0), Quaternion.Euler(90, 0, 0), new Vector3(1, 1, -1));
            h.Rohr("sohle", new[] { R(-.088f, .034f, .012f), R(-.060f, .044f, .014f), R(0, .045f, .014f), R(.060f, .048f, .013f), R(.120f, .053f, .013f), R(.165f, .049f, .012f, .002f), R(.200f, .035f, .010f, .005f) }, SEG, .014f, SM, 3.2f);
            var ruhe = new[] { Matrix4x4.identity, Matrix4x4.identity, Matrix4x4.Translate(new Vector3(0, K, 0)), fuss };
            Haengen("Bein" + l, o, h, new[] { g.wurzel, g.oben, g.unten, g.ende }, ruhe);
            return g;
        }
    }
}
