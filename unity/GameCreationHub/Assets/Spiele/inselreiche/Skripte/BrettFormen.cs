using System.Collections.Generic;
using UnityEngine;

namespace Spiele.Inselreiche
{
    /// <summary>Woraus ein Teil einer eigenen Form besteht. Dach und Tuch tragen die Teamfarbe.</summary>
    public enum Stoffart { Holz, Stein, Putz, Dunkel, Nadel, Laub, Gold, Licht, Team, Halm, Metall, Weiss }

    /// <summary>Eigene kleine Netze: Ersatz für fehlende Vorlagen und die fliegenden Waren. Unterseite y = 0, Blick nach +Z.</summary>
    public static class BrettFormen
    {
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static BrettNetz Neu() => new BrettNetz(12);
        static void Aus(BrettNetz b, Stoffart s) { b.teil = (int)s; }
        static Matrix4x4 Dreh(float grad, float x = 0f, float y = 0f, float z = 0f, float gross = 1f) => Matrix4x4.TRS(V(x, y, z), Quaternion.AngleAxis(grad, Vector3.up), Vector3.one * gross);

        public static BrettNetz Haus(int art)
        {
            var b = Neu(); float l = art == 1 ? 0.23f : 0.19f, t = 0.15f, w = art == 2 ? 0.17f : 0.13f;
            Aus(b, Stoffart.Stein); b.Quader(V(0, 0.01f, 0), V(l + 0.02f, 0.03f, t + 0.02f));
            Aus(b, Stoffart.Putz); b.Quader(V(0, w * 0.5f + 0.02f, 0), V(l, w, t));
            Aus(b, Stoffart.Holz);
            foreach (float x in new[] { -0.5f, 0.5f }) foreach (float z in new[] { -0.5f, 0.5f }) b.Quader(V(x * l, w * 0.5f + 0.02f, z * t), V(0.016f, w, 0.016f));
            b.Quader(V(0, w * 0.55f + 0.02f, 0), V(l + 0.008f, 0.012f, t + 0.008f));
            b.Quader(V(l * 0.2f, 0.055f, t * 0.5f), V(0.042f, 0.075f, 0.012f));
            b.Quader(V(0, w + 0.022f, 0), V(l + 0.03f, 0.012f, t + 0.04f));
            Aus(b, Stoffart.Team); b.Dach(V(0, w + 0.026f, 0), l + 0.045f, t + 0.06f, 0.115f);
            Aus(b, Stoffart.Stein); b.Quader(V(-l * 0.28f, w + 0.10f, -t * 0.2f), V(0.032f, 0.12f, 0.032f));
            Aus(b, Stoffart.Licht);
            foreach (float s in new[] { 1f, -1f }) { b.Flaeche(V(0, 0, s), V(-l * 0.32f, 0.055f, s * (t * 0.5f + 0.003f)), V(-l * 0.1f, 0.055f, s * (t * 0.5f + 0.003f)), V(-l * 0.1f, 0.095f, s * (t * 0.5f + 0.003f)), V(-l * 0.32f, 0.095f, s * (t * 0.5f + 0.003f))); }
            foreach (float s in new[] { 1f, -1f }) b.Flaeche(V(s, 0, 0), V(s * (l * 0.5f + 0.003f), 0.06f, -0.02f), V(s * (l * 0.5f + 0.003f), 0.06f, 0.02f), V(s * (l * 0.5f + 0.003f), 0.1f, 0.02f), V(s * (l * 0.5f + 0.003f), 0.1f, -0.02f));
            return b;
        }

        static void Zinnen(BrettNetz b, Vector3 m, float r, int n) { for (int i = 0; i < n; i++) { b.lage = Dreh(i * 360f / n, m.x, m.y, m.z); b.Quader(V(r, 0.018f, 0), V(0.026f, 0.036f, r * 3.4f / n)); } b.lage = Matrix4x4.identity; }

        public static BrettNetz Burg()
        {
            var b = Neu(); const float a = 0.25f;
            Aus(b, Stoffart.Stein);
            b.Rund(V(0, 0, 0), V(0, 0.05f, 0), 0.39f, 0.36f, 24);
            for (int i = 0; i < 4; i++)
            {
                b.lage = Dreh(i * 90f); b.Quader(V(0, 0.15f, a), V(2f * a, 0.22f, 0.055f));
                for (int k = -3; k <= 3; k++) b.Quader(V(k * 0.066f, 0.278f, a + 0.016f), V(0.034f, 0.04f, 0.02f));
                b.lage = Matrix4x4.identity;
                float x = i < 2 ? a : -a, z = i % 2 == 0 ? a : -a;
                b.Rund(V(x, 0, z), V(x, 0.37f, z), 0.082f, 0.072f, 12); b.Rund(V(x, 0.37f, z), V(x, 0.41f, z), 0.09f, 0.09f, 12); Zinnen(b, V(x, 0.41f, z), 0.078f, 7);
            }
            b.Quader(V(0, 0.28f, -0.03f), V(0.23f, 0.5f, 0.21f));
            b.Quader(V(0, 0.545f, -0.03f), V(0.26f, 0.035f, 0.24f));
            Aus(b, Stoffart.Team);
            b.Dach(V(0, 0.56f, -0.03f), 0.28f, 0.27f, 0.16f);
            foreach (float x in new[] { a, -a }) b.Rund(V(x, 0.41f, -a), V(x, 0.62f, -a), 0.095f, 0f, 12);
            Aus(b, Stoffart.Dunkel); b.Flaeche(V(0, 0, 1), V(-0.05f, 0.05f, a + 0.03f), V(0.05f, 0.05f, a + 0.03f), V(0.05f, 0.14f, a + 0.03f), V(0, 0.18f, a + 0.03f), V(-0.05f, 0.14f, a + 0.03f));
            Aus(b, Stoffart.Licht);
            foreach (float x in new[] { -0.06f, 0.06f }) foreach (float y in new[] { 0.32f, 0.43f }) foreach (float s in new[] { 1f, -1f }) { float z = -0.03f + s * 0.108f; b.Flaeche(V(0, 0, s), V(x - 0.014f, y, z), V(x + 0.014f, y, z), V(x + 0.014f, y + 0.055f, z), V(x - 0.014f, y + 0.055f, z)); }
            return b;
        }

        public static BrettNetz Nadelbaum()
        {
            var b = Neu(); Aus(b, Stoffart.Holz); b.Rund(V(0, 0, 0), V(0, 0.12f, 0), 0.022f, 0.016f, 6);
            Aus(b, Stoffart.Nadel); b.Rund(V(0, 0.07f, 0), V(0, 0.24f, 0), 0.115f, 0.03f, 8); b.Rund(V(0, 0.17f, 0), V(0, 0.34f, 0), 0.09f, 0.02f, 8); b.Rund(V(0, 0.27f, 0), V(0, 0.45f, 0), 0.062f, 0f, 8);
            return b;
        }

        public static BrettNetz Laubbaum()
        {
            var b = Neu(); Aus(b, Stoffart.Holz); b.Rund(V(0, 0, 0), V(0, 0.2f, 0), 0.024f, 0.015f, 6);
            Aus(b, Stoffart.Laub); b.Kugel(V(0, 0.29f, 0), V(0.115f, 0.13f, 0.115f), 9, 6); b.Kugel(V(0.06f, 0.23f, 0.03f), V(0.075f, 0.07f, 0.075f), 8, 5); b.Kugel(V(-0.055f, 0.25f, -0.03f), V(0.08f, 0.075f, 0.08f), 8, 5);
            return b;
        }

        public static BrettNetz Busch() { var b = Neu(); Aus(b, Stoffart.Laub); b.Kugel(V(0, 0.05f, 0), V(0.08f, 0.06f, 0.08f), 8, 5); b.Kugel(V(0.06f, 0.035f, 0.02f), V(0.05f, 0.045f, 0.05f), 7, 4); return b; }

        /// <summary>Kantiger Stein, Höhe etwa 1.</summary>
        public static BrettNetz Felsen(int art)
        {
            var b = Neu(); Aus(b, Stoffart.Stein);
            Vector3 P(int i, int j)
            {
                float w = i % 7 * Mathf.PI * 2f / 7f, h = j / 4f * Mathf.PI * 0.62f, r = 0.62f * (0.85f + 0.25f * BrettNetz.Rausch(i % 7 * 1.7f + art * 9f, j * 1.3f, art));
                return V(Mathf.Sin(h) * Mathf.Cos(w) * r, Mathf.Max(-0.05f, 0.32f + Mathf.Cos(h) * 0.68f * (0.9f + 0.2f * BrettNetz.Rausch(i % 7 * 2.1f, j * 2f, art + 7) * (j > 0 ? 1f : 0f))), Mathf.Sin(h) * Mathf.Sin(w) * r);
            }
            for (int j = 0; j < 4; j++) for (int i = 0; i < 7; i++) { Vector3 o = P(i, j) + P(i + 1, j + 1) - V(0, 0.6f, 0); if (j > 0) b.Flaeche(o, P(i, j), P(i + 1, j), P(i + 1, j + 1)); b.Flaeche(o, P(i, j), P(i + 1, j + 1), P(i, j + 1)); }
            return b;
        }

        public static BrettNetz Ritter()
        {
            var b = Neu();
            Aus(b, Stoffart.Holz); b.Rund(V(0, 0, 0), V(0, 0.022f, 0), 0.085f, 0.078f, 16);
            Aus(b, Stoffart.Metall); b.Rund(V(-0.028f, 0.02f, 0), V(-0.024f, 0.14f, 0), 0.02f, 0.026f, 7); b.Rund(V(0.028f, 0.02f, 0), V(0.024f, 0.14f, 0), 0.02f, 0.026f, 7);
            b.Kugel(V(0, 0.335f, 0), V(0.045f, 0.05f, 0.048f), 10, 7); b.Rund(V(-0.055f, 0.24f, 0), V(-0.085f, 0.16f, 0.03f), 0.02f, 0.017f, 6); b.Rund(V(0.055f, 0.24f, 0), V(0.09f, 0.17f, 0.04f), 0.02f, 0.017f, 6);
            Aus(b, Stoffart.Team); b.Rund(V(0, 0.12f, 0), V(0, 0.27f, 0), 0.068f, 0.05f, 10); b.Rund(V(0, 0.27f, 0), V(0, 0.295f, 0), 0.05f, 0.026f, 10);
            b.Rund(V(0, 0.378f, 0), V(0, 0.42f, -0.02f), 0.012f, 0.002f, 6);
            Aus(b, Stoffart.Dunkel); b.Quader(V(0, 0.335f, 0.044f), V(0.05f, 0.009f, 0.01f));
            Aus(b, Stoffart.Metall); b.Quader(V(0.095f, 0.25f, 0.05f), V(0.012f, 0.19f, 0.006f));
            Aus(b, Stoffart.Gold); b.Quader(V(0.095f, 0.165f, 0.05f), V(0.045f, 0.01f, 0.012f));
            Aus(b, Stoffart.Team); b.lage = Matrix4x4.TRS(V(-0.095f, 0.19f, 0.045f), Quaternion.AngleAxis(-18f, Vector3.up), Vector3.one); b.Quader(V(0, 0.01f, 0), V(0.07f, 0.085f, 0.012f));
            Aus(b, Stoffart.Gold); b.Quader(V(0, 0.01f, 0.007f), V(0.016f, 0.07f, 0.004f)); b.lage = Matrix4x4.identity;
            return b;
        }

        public static BrettNetz Muehle()
        {
            var b = Neu(); Aus(b, Stoffart.Stein); b.Rund(V(0, 0, 0), V(0, 0.07f, 0), 0.105f, 0.098f, 12);
            Aus(b, Stoffart.Putz); b.Rund(V(0, 0.07f, 0), V(0, 0.32f, 0), 0.095f, 0.065f, 12); Aus(b, Stoffart.Holz); b.Rund(V(0, 0.32f, 0), V(0, 0.43f, 0), 0.08f, 0f, 12);
            b.Rund(V(0, 0.33f, 0.03f), V(0, 0.33f, 0.115f), 0.012f, 0.012f, 6); b.Quader(V(0, 0.09f, 0.09f), V(0.05f, 0.08f, 0.02f));
            Aus(b, Stoffart.Licht); b.Flaeche(V(0, 0, 1), V(-0.015f, 0.2f, 0.084f), V(0.015f, 0.2f, 0.084f), V(0.015f, 0.235f, 0.08f), V(-0.015f, 0.235f, 0.08f));
            return b;
        }

        /// <summary>Flügelkreuz, dreht sich um Z.</summary>
        public static BrettNetz Fluegel()
        {
            var b = Neu();
            for (int i = 0; i < 4; i++)
            {
                b.lage = Matrix4x4.TRS(Vector3.zero, Quaternion.AngleAxis(i * 90f, Vector3.forward), Vector3.one);
                Aus(b, Stoffart.Holz); b.Quader(V(0, 0.12f, 0), V(0.01f, 0.24f, 0.01f)); for (int k = 0; k < 4; k++) b.Quader(V(0.022f, 0.07f + k * 0.05f, 0), V(0.05f, 0.006f, 0.006f));
                Aus(b, Stoffart.Weiss); b.Blatt(V(0.006f, 0.06f, 0.004f), V(0.048f, 0.06f, 0.012f), V(0.048f, 0.235f, 0.012f), V(0.006f, 0.235f, 0.004f));
            }
            b.lage = Matrix4x4.identity; return b;
        }

        public static BrettNetz Mine()
        {
            var b = Neu(); Aus(b, Stoffart.Stein); b.Quader(V(0, 0.09f, -0.07f), V(0.2f, 0.18f, 0.12f));
            Aus(b, Stoffart.Dunkel); b.Flaeche(Vector3.forward, V(-0.055f, 0, 0), V(0.055f, 0, 0), V(0.055f, 0.13f, 0), V(-0.055f, 0.13f, 0));
            Aus(b, Stoffart.Holz); foreach (float x in new[] { -0.062f, 0.062f }) b.Quader(V(x, 0.07f, 0.01f), V(0.022f, 0.14f, 0.03f)); b.Quader(V(0, 0.147f, 0.01f), V(0.17f, 0.024f, 0.036f));
            for (int i = 0; i < 4; i++) b.Quader(V(0, 0.004f, 0.03f + i * 0.045f), V(0.075f, 0.008f, 0.014f));
            Aus(b, Stoffart.Metall); foreach (float x in new[] { -0.024f, 0.024f }) b.Quader(V(x, 0.012f, 0.1f), V(0.007f, 0.008f, 0.19f));
            Aus(b, Stoffart.Holz); b.Quader(V(0, 0.05f, 0.13f), V(0.066f, 0.045f, 0.085f)); Aus(b, Stoffart.Gold); b.Kugel(V(0, 0.072f, 0.13f), V(0.03f, 0.022f, 0.038f), 7, 4);
            Aus(b, Stoffart.Licht); b.Kugel(V(0.062f, 0.125f, 0.035f), V(0.011f, 0.014f, 0.011f), 6, 4);
            return b;
        }

        /// <summary>Steg nach +Z aufs Wasser.</summary>
        public static BrettNetz Hafen()
        {
            var b = Neu(); Aus(b, Stoffart.Holz);
            for (int i = 0; i < 9; i++) b.Quader(V(0, 0.07f, 0.02f + i * 0.055f), V(0.15f, 0.014f, 0.046f));
            for (int i = 0; i < 4; i++) foreach (float x in new[] { -0.075f, 0.075f }) b.Rund(V(x, -0.15f, 0.05f + i * 0.14f), V(x, 0.115f, 0.05f + i * 0.14f), 0.013f, 0.012f, 6);
            for (int i = 0; i < 4; i++) b.Quader(V(0.13f + i * 0.055f, 0.07f, 0.40f), V(0.046f, 0.014f, 0.13f));
            b.Quader(V(-0.02f, 0.1f, 0.12f), V(0.05f, 0.05f, 0.05f)); b.Rund(V(0.03f, 0.076f, 0.2f), V(0.03f, 0.13f, 0.2f), 0.024f, 0.022f, 8);
            b.Quader(V(-0.17f, 0.1f, -0.04f), V(0.16f, 0.1f, 0.13f));
            Aus(b, Stoffart.Team); b.Dach(V(-0.17f, 0.15f, -0.04f), 0.19f, 0.17f, 0.08f);
            Aus(b, Stoffart.Licht); foreach (float x in new[] { -0.075f, 0.075f }) b.Kugel(V(x, 0.13f, 0.47f), V(0.014f, 0.017f, 0.014f), 7, 5);
            return b;
        }

        public static BrettNetz Schiff()
        {
            var b = Neu(); Aus(b, Stoffart.Holz);
            float[] breit = { 0.055f, 0.085f, 0.09f, 0.075f, 0.004f }, z = { -0.2f, -0.1f, 0.02f, 0.13f, 0.25f }, oben = { 0.105f, 0.075f, 0.065f, 0.075f, 0.115f };
            for (int i = 0; i < 4; i++)
            {
                foreach (float s in new[] { -1f, 1f }) { b.Flaeche(V(s, -0.3f, 0), V(0, -0.045f, z[i]), V(0, -0.045f, z[i + 1]), V(s * breit[i + 1], oben[i + 1], z[i + 1]), V(s * breit[i], oben[i], z[i])); b.Flaeche(V(-s, 0.3f, 0), V(0, -0.03f, z[i]), V(0, -0.03f, z[i + 1]), V(s * breit[i + 1] * 0.86f, oben[i + 1], z[i + 1]), V(s * breit[i] * 0.86f, oben[i], z[i])); }
                b.Flaeche(Vector3.up, V(-breit[i] * 0.8f, 0.045f, z[i]), V(breit[i] * 0.8f, 0.045f, z[i]), V(breit[i + 1] * 0.8f, 0.045f, z[i + 1]), V(-breit[i + 1] * 0.8f, 0.045f, z[i + 1]));
            }
            b.Flaeche(Vector3.back, V(0, -0.045f, -0.2f), V(-0.055f, 0.105f, -0.2f), V(0.055f, 0.105f, -0.2f));
            b.Rund(V(0, 0.03f, 0.02f), V(0, 0.44f, 0.02f), 0.011f, 0.006f, 6); b.Rund(V(-0.12f, 0.35f, 0.03f), V(0.12f, 0.35f, 0.03f), 0.006f, 0.006f, 6);
            Aus(b, Stoffart.Weiss); const int n = 5;
            for (int i = 0; i < n; i++) { float a = i / (float)n, c = (i + 1f) / n; Vector3 P(float x, float t) => V(x * (0.11f + 0.015f * t), 0.345f - t * 0.22f, 0.035f + 0.055f * Mathf.Sin(t * Mathf.PI)); b.Blatt(P(-1, a), P(1, a), P(1, c), P(-1, c)); }
            Aus(b, Stoffart.Team); b.Blatt(V(0, 0.44f, 0.02f), V(0, 0.4f, 0.02f), V(0.01f, 0.42f, -0.09f));
            Aus(b, Stoffart.Licht); b.Kugel(V(0, 0.15f, -0.2f), V(0.012f, 0.015f, 0.012f), 6, 4);
            return b;
        }

        /// <summary>Leuchtturm der Sterne, Stufe 1 bis 3.</summary>
        public static BrettNetz Wunder(int stufe)
        {
            var b = Neu(); Aus(b, Stoffart.Stein); b.Rund(V(0, 0, 0), V(0, 0.05f, 0), 0.2f, 0.18f, 16); b.Rund(V(0, 0.05f, 0), V(0, 0.09f, 0), 0.16f, 0.15f, 16);
            Aus(b, Stoffart.Putz); b.Rund(V(0, 0.09f, 0), V(0, 0.36f, 0), 0.12f, 0.095f, 14); Aus(b, Stoffart.Gold); b.Rund(V(0, 0.35f, 0), V(0, 0.375f, 0), 0.112f, 0.112f, 14);
            if (stufe >= 2) { Aus(b, Stoffart.Putz); b.Rund(V(0, 0.375f, 0), V(0, 0.68f, 0), 0.085f, 0.066f, 14); Aus(b, Stoffart.Gold); b.Rund(V(0, 0.67f, 0), V(0, 0.7f, 0), 0.09f, 0.09f, 14); Aus(b, Stoffart.Team); b.Rund(V(0, 0.5f, 0), V(0, 0.55f, 0), 0.08f, 0.077f, 14); }
            if (stufe >= 3)
            {
                Aus(b, Stoffart.Licht); b.Kugel(V(0, 0.77f, 0), V(0.045f, 0.055f, 0.045f), 12, 8);
                Aus(b, Stoffart.Metall); for (int i = 0; i < 6; i++) { float w = i * Mathf.PI / 3f; b.Rund(V(Mathf.Cos(w) * 0.06f, 0.7f, Mathf.Sin(w) * 0.06f), V(Mathf.Cos(w) * 0.06f, 0.84f, Mathf.Sin(w) * 0.06f), 0.005f, 0.005f, 5); }
                Aus(b, Stoffart.Gold); b.Rund(V(0, 0.84f, 0), V(0, 0.95f, 0), 0.08f, 0f, 14); b.Kugel(V(0, 0.96f, 0), V(0.016f, 0.016f, 0.016f), 7, 5);
            }
            return b;
        }

        public static BrettNetz Stange(float hoch) { var b = Neu(); Aus(b, Stoffart.Holz); b.Rund(V(0, 0, 0), V(0, hoch, 0), 0.011f, 0.008f, 7); Aus(b, Stoffart.Gold); b.Kugel(V(0, hoch + 0.008f, 0), V(0.014f, 0.016f, 0.014f), 8, 5); return b; }

        /// <summary>Bündel Getreide in zwei Reihen entlang X, Fläche etwa 0.26 mal 0.24.</summary>
        public static BrettNetz Halme(int art)
        {
            var b = Neu(); Aus(b, Stoffart.Halm); var z = new System.Random(art * 77 + 5); float R(float a, float c) => a + (c - a) * (float)z.NextDouble();
            for (int reihe = 0; reihe < 2; reihe++)
                for (int i = 0; i < 26; i++)
                {
                    float h = R(0.10f, 0.14f), w = R(0f, 180f); Vector3 f = V(-0.13f + (i + R(0f, 1f)) * 0.26f / 26f, 0, (reihe - 0.5f) * 0.12f + R(-0.026f, 0.026f)), k = f + V(R(-0.02f, 0.02f), h, R(-0.02f, 0.02f));
                    Vector3 q = Quaternion.AngleAxis(w, Vector3.up) * V(0.0032f, 0, 0), p = Quaternion.AngleAxis(w + 90f, Vector3.up) * V(0.0105f, 0, 0), p2 = Quaternion.AngleAxis(w, Vector3.up) * V(0.0105f, 0, 0), o = V(0, 0.05f, 0);
                    b.Blatt(f - q, f + q, k); 
                    b.Blatt(k - o * 0.35f, k + p, k + o, k - p); b.Blatt(k - o * 0.35f, k + p2, k + o, k - p2);
                }
            return b;
        }

        /// <summary>Fliegende Ware: 0 Baumstamm, 1 Steinblock, 2 Garbe, 3 Münzstapel. Mitte im Ursprung.</summary>
        public static BrettNetz Ware(int art)
        {
            var b = Neu();
            switch (art)
            {
                case 0:
                    Aus(b, Stoffart.Holz); for (int i = 0; i < 3; i++) { float x = i == 2 ? 0f : (i - 0.5f) * 0.085f, y = i == 2 ? 0.037f : -0.037f; b.Rund(V(x, y, -0.12f), V(x, y, 0.12f), 0.042f, 0.042f, 10); }
                    Aus(b, Stoffart.Putz); for (int i = 0; i < 3; i++) { float x = i == 2 ? 0f : (i - 0.5f) * 0.085f, y = i == 2 ? 0.037f : -0.037f; b.Rund(V(x, y, -0.123f), V(x, y, 0.123f), 0.034f, 0.034f, 10); }
                    break;
                case 1: Aus(b, Stoffart.Stein); b.Quader(V(-0.045f, -0.035f, 0), V(0.085f, 0.07f, 0.1f)); b.Quader(V(0.046f, -0.035f, 0.005f), V(0.085f, 0.07f, 0.1f)); b.Quader(V(0, 0.037f, 0), V(0.088f, 0.07f, 0.1f)); break;
                case 2:
                    Aus(b, Stoffart.Halm); b.Rund(V(0, -0.12f, 0), V(0, 0f, 0), 0.06f, 0.028f, 9); b.Rund(V(0, 0f, 0), V(0, 0.1f, 0), 0.028f, 0.075f, 9);
                    for (int i = 0; i < 12; i++) { float w = i * 2.4f, r = 0.02f + 0.004f * i; Vector3 k = V(Mathf.Cos(w) * r, 0.095f, Mathf.Sin(w) * r); b.Rund(k, k + V(k.x * 0.4f, 0.055f, k.z * 0.4f), 0.011f, 0f, 5); }
                    Aus(b, Stoffart.Holz); b.Rund(V(0, -0.012f, 0), V(0, 0.012f, 0), 0.034f, 0.034f, 9); break;
                default: Aus(b, Stoffart.Gold); for (int i = 0; i < 6; i++) b.Rund(V((i * 37 % 5 - 2) * 0.004f, -0.06f + i * 0.022f, (i * 23 % 5 - 2) * 0.004f), V((i * 37 % 5 - 2) * 0.004f, -0.042f + i * 0.022f, (i * 23 % 5 - 2) * 0.004f), 0.058f, 0.058f, 14); break;
            }
            return b;
        }
    }
}
