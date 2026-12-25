#if ENABLE_INPUT_SYSTEM && HUB_INPUTSYSTEM
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;

namespace Basis.Hub
{
    /// <summary>
    /// F8 im laufenden Spiel: Es hält an, man tippt einen Wunsch an Claude, Enter schickt ihn ab, und man spielt weiter.
    /// Oben steht, wie weit Claude und der Bau sind. Ist der neue Stand fertig, lädt das Spiel neu (F9 sofort).
    /// Gilt für jedes Spiel, das der Hub mit "-hubWunsch &lt;ordner&gt;" startet; ohne das Startargument passiert hier nichts.
    /// Gegenstück im Hub: tools/unity/wunsch.mjs. Verbindung sind Dateien in diesem Ordner, immer ganz geschrieben:
    /// wunsch-&lt;id&gt;.json/.jpg und neustart.json vom Spiel, stand.json vom Hub.
    /// </summary>
    public sealed class HubWunsch : MonoBehaviour
    {
        const int MaxZeichen = 2000;
        const int MaxBreite = 1600;
        const float Abstand = 0.4f;
        /// <summary>So lange ohne Lebenszeichen, dann gilt der Hub als aus.</summary>
        const double HubWegSek = 8;
        /// <summary>Zeit zwischen "fertig" und dem Neuladen.</summary>
        const float Vorlauf = 5f;

        [Serializable]
        class Wunsch
        {
            public string id, text, szene;
            public Vector3 ort, blick;
            public List<string> vorn = new List<string>();
            public List<Ding> dinge = new List<Ding>();
        }

        /// <summary>Was im Bild zu sehen ist, so genannt und gemessen, wie welt.json es braucht (HubWelt). bild = Prozent von links und oben.</summary>
        [Serializable]
        class Ding
        {
            public string pfad;
            public Vector3 ort, gross;
            public float weit;
            public Vector2 bild;
        }

        /// <summary>Vom Hub. lage: ruhe · arbeit · fehler · fertig</summary>
        [Serializable]
        class Stand
        {
            public double zeit;
            public string lage = "ruhe", text = "", auftrag = "";
            public double seit;
            public int wartend;
            public bool neu;
            /// <summary>Neu ist nur, was gerade nicht zu sehen ist (andere Strecken): kein Grund, von selbst neu zu laden.</summary>
            public bool rest;
        }

        [Serializable] class Neustart { public bool weiter; }

        enum Fenster { Zu, Offen, Abgeschickt }

        string ordner;
        Stand stand = new Stand();
        DateTime gelesen;
        Fenster fenster;
        bool holt, laedt;
        string text = "", fehler = "";
        float naechste, geschickt, countdown = -1f;
        byte[] bild;
        Wunsch lage;
        Tafel tafel;

        // ---------- Start ----------

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Anlegen()
        {
            if (Application.isEditor || HubDatei.Argument("-hubPruefung") != null) return;
            string ziel = HubDatei.Argument("-hubWunsch");
            if (string.IsNullOrEmpty(ziel) || !Directory.Exists(ziel)) return;
            var go = new GameObject("Hub Wunsch") { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(go);
            var w = go.AddComponent<HubWunsch>();
            w.ordner = Path.GetFullPath(ziel);
            w.tafel = go.AddComponent<Tafel>();
            w.tafel.w = w;
            w.tafel.enabled = false;
            // Daran sieht der Hub, dass dieses Programm neu laden kann. Ältere beendet er vor dem Bauen
            try { HubDatei.SchreibeAtomar(Path.Combine(w.ordner, "da.json"), "{}"); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogWarning("Hub: " + e.Message); }
        }

        void OnDestroy()
        {
            HubStopp.Weiter();
        }

        // ---------- Je Bild ----------

        void Update()
        {
            Hoere();
            Keyboard k = Keyboard.current;
            if (k != null && k.f8Key.wasPressedThisFrame && !holt && !laedt) { holt = true; StartCoroutine(Oeffne()); }
            Lade(k != null && k.f9Key.wasPressedThisFrame);
        }

        /// <summary>Solange das Spiel steht, statt Update.</summary>
        void Takt()
        {
            Hoere();
            HubWelt.Takt();
            // Das Enter vom Abschicken soll nicht gleich weiterspielen lassen
            if (fenster == Fenster.Abgeschickt && Time.unscaledTime > geschickt + 0.15f && Los()) Schliesse();
        }

        static bool Los()
        {
            Keyboard k = Keyboard.current;
            if (k != null)
                foreach (KeyControl t in k.allKeys)
                    if (t != null && t.wasPressedThisFrame && t.keyCode != Key.Enter && t.keyCode != Key.NumpadEnter) return true;
            Mouse m = Mouse.current;
            if (m != null && m.leftButton.wasPressedThisFrame) return true;
            Gamepad g = Gamepad.current;
            return g != null && (g.buttonSouth.wasPressedThisFrame || g.startButton.wasPressedThisFrame || g.rightTrigger.wasPressedThisFrame || g.leftTrigger.wasPressedThisFrame);
        }

        bool HubDa => (DateTime.UtcNow - DateTime.UnixEpoch).TotalMilliseconds - stand.zeit < HubWegSek * 1000;

        void Hoere()
        {
            if (Time.unscaledTime < naechste) return;
            naechste = Time.unscaledTime + Abstand;
            string pfad = Path.Combine(ordner, "stand.json");
            try
            {
                DateTime am = File.GetLastWriteTimeUtc(pfad);
                if (am != gelesen && File.Exists(pfad))
                {
                    stand = JsonUtility.FromJson<Stand>(File.ReadAllText(pfad)) ?? stand;
                    gelesen = am;
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException) { /* beim nächsten Mal */ }
            tafel.enabled = fenster != Fenster.Zu || laedt || HubDa && (stand.neu || stand.lage != "ruhe");
        }

        // ---------- Neu laden ----------

        bool VonSelbst => !stand.rest && HubWeiter.LaedtSelbst;

        /// <summary>Kann das Spiel an derselben Stelle weitermachen, lädt es nach kurzem Vorlauf von selbst. Sonst erst mit F9: Der Lauf wäre weg.</summary>
        void Lade(bool sofort)
        {
            if (laedt) return;
            if (!stand.neu || !HubDa) { countdown = -1f; return; }
            if (countdown < 0f) countdown = Vorlauf;
            // Schaut gerade niemand zu (anderes Fenster), wartet es: Sonst liefe das neue Spiel schon ohne Spieler los
            else if (VonSelbst && Application.isFocused) countdown -= Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            if (!sofort && countdown > 0f) return;
            laedt = true;
            tafel.enabled = true;
            StartCoroutine(Wechsle());
        }

        IEnumerator Wechsle()
        {
            // Zwei Bilder für den Hinweis "lädt", dann übernimmt der Hub: Er wartet auf das Ende dieses Programms und startet das neue
            yield return null;
            yield return null;
            string verlauf = HubWeiter.Text();
            try
            {
                HubDatei.SchreibeAtomar(Path.Combine(ordner, "weiter.json"), verlauf);
                HubDatei.SchreibeAtomar(Path.Combine(ordner, "neustart.json"), JsonUtility.ToJson(new Neustart { weiter = verlauf.Length > 0 }));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("Hub: Neuladen ging nicht: " + e.Message);
                laedt = false;
                stand.neu = false;
                yield break;
            }
            Application.Quit(0);
        }

        // ---------- Fenster ----------

        IEnumerator Oeffne()
        {
            yield return new WaitForEndOfFrame();
            holt = false;
            bild = null;
            try { lage = Umschau(); bild = Knipse(); }
            catch (Exception e) { Debug.LogWarning("Hub: Der Wunsch geht ohne Bild ab: " + e.Message); }
            lage = lage ?? new Wunsch();
            fehler = "";
            fenster = Fenster.Offen;
            tafel.enabled = true;
            tafel.Frisch();
            HubStopp.Halte(Takt);
        }

        void Schliesse()
        {
            fenster = Fenster.Zu;
            bild = null;
            naechste = 0f;
            HubStopp.Weiter();
        }

        void Sende()
        {
            string t = text.Trim();
            if (t.Length == 0) return;
            if (!HubDa) { fehler = "Der Hub antwortet nicht. Starte ihn über das Symbol auf dem Desktop, dein Text bleibt hier stehen."; return; }
            lage.id = DateTime.UtcNow.ToString("yyyyMMddHHmmss") + "-" + Guid.NewGuid().ToString("N").Substring(0, 6);
            lage.text = t;
            try
            {
                if (bild != null) File.WriteAllBytes(Path.Combine(ordner, "wunsch-" + lage.id + ".jpg"), bild);
                HubDatei.SchreibeAtomar(Path.Combine(ordner, "wunsch-" + lage.id + ".json"), JsonUtility.ToJson(lage));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                fehler = "Abschicken ging nicht: " + e.Message;
                return;
            }
            text = "";
            fenster = Fenster.Abgeschickt;
            geschickt = Time.unscaledTime;
        }

        // ---------- Was der Spieler gerade sieht ----------

        static byte[] Knipse()
        {
            Texture2D voll = ScreenCapture.CaptureScreenshotAsTexture();
            if (voll == null) return null;
            try
            {
                int b = voll.width, h = voll.height, zb = Mathf.Min(b, MaxBreite), zh = Mathf.Max(1, Mathf.RoundToInt(h * (zb / (float)b)));
                Color32[] punkte = voll.GetPixels32();
                var klein = new Texture2D(zb, zh, TextureFormat.RGB24, false);
                klein.SetPixels32(zb == b ? punkte : HubPruefung.Verkleinere(punkte, b, h, zb, zh));
                klein.Apply(false);
                byte[] jpg = klein.EncodeToJPG(85);
                Destroy(klein);
                return jpg;
            }
            finally { Destroy(voll); }
        }

        /// <summary>Ort, Blickrichtung und die nächsten Dinge in der Bildmitte, damit "der Hügel da vorn" zu finden ist.</summary>
        static Wunsch Umschau()
        {
            var w = new Wunsch { szene = SceneManager.GetActiveScene().path };
            Camera k = Camera.main;
            if (k == null) k = Camera.allCameras.FirstOrDefault(c => c.targetTexture == null);
            if (k == null) return w;
            var strahl = new Ray(k.transform.position, k.transform.forward);
            w.ort = strahl.origin;
            w.blick = strahl.direction;
            var da = new List<KeyValuePair<float, string>>();
            foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                // Sehr Großes (Gelände, Himmel) und alles am eigenen Körper sagt nichts
                if (!r.enabled || r.bounds.size.magnitude > 120f || r.bounds.Contains(strahl.origin)) continue;
                if (r.bounds.IntersectRay(strahl, out float weit) && weit > 0.5f && weit < 300f) da.Add(new KeyValuePair<float, string>(weit, Pfad(r.transform)));
            }
            foreach (KeyValuePair<float, string> p in da.OrderBy(p => p.Key).Take(6)) w.vorn.Add(p.Value + " · " + Mathf.RoundToInt(p.Key) + " m");
            w.dinge = ImBild(k);
            return w;
        }

        /// <summary>Die 40 Dinge, die im Bild am größten sind. Was hinter einem anderen steht, ist mit dabei.</summary>
        static List<Ding> ImBild(Camera k)
        {
            Plane[] rand = GeometryUtility.CalculateFrustumPlanes(k);
            Vector3 auge = k.transform.position;
            var schon = new HashSet<Transform>();
            var ganz = new Dictionary<Transform, bool>();
            var l = new List<KeyValuePair<float, Ding>>();
            foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || r is ParticleSystemRenderer || r.bounds.size.magnitude > 120f || !GeometryUtility.TestPlanesAABB(rand, r.bounds)) continue;
                LODGroup stufen = r.GetComponentInParent<LODGroup>();
                Transform t = Ganzes(stufen != null ? stufen.transform : r.transform, ganz);
                if (!schon.Add(t)) continue;
                Bounds b = HubWelt.Grenzen(t);
                float weit = Vector3.Distance(b.center, auge);
                if (weit > 300f || b.Contains(auge)) continue;
                if (!Sichtbar(k, b, out Vector2 p)) continue;
                l.Add(new KeyValuePair<float, Ding>(b.size.magnitude / Mathf.Max(1f, weit), new Ding { pfad = Pfad(t), ort = HubWelt.Fuss(b), gross = b.size, weit = weit, bild = new Vector2(p.x * 100f, (1f - p.y) * 100f) }));
            }
            return l.OrderByDescending(p => p.Key).Take(40).Select(p => p.Value).ToList();
        }

        /// <summary>Teile eines Fahrzeugs oder einer Figur zählen als ein Ding: das oberste Elternteil, das sich selbst bewegt (Skript, Körper) und nicht die halbe Welt umfasst.</summary>
        static Transform Ganzes(Transform t, Dictionary<Transform, bool> ganz)
        {
            Transform best = t;
            for (Transform o = t; o != null; o = o.parent)
            {
                if (!ganz.TryGetValue(o, out bool gilt))
                    ganz[o] = gilt = (o.GetComponent<MonoBehaviour>() != null || o.GetComponent<Rigidbody>() != null || o.GetComponent<CharacterController>() != null || o.GetComponent<Animator>() != null)
                        && HubWelt.Grenzen(o).size.magnitude < 15f;
                if (gilt) best = o;
            }
            return best;
        }

        /// <summary>Mitte des Teils, der im Bild liegt (0 bis 1, von links unten). false = nichts davon ist im Bild.</summary>
        static bool Sichtbar(Camera k, Bounds b, out Vector2 mitte)
        {
            Vector2 von = new Vector2(float.MaxValue, float.MaxValue), bis = -von;
            for (int i = 0; i < 8; i++)
            {
                Vector3 e = k.WorldToViewportPoint(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)));
                if (e.z <= 0f) continue; // hinter der Kamera
                von = Vector2.Min(von, e);
                bis = Vector2.Max(bis, e);
            }
            von = Vector2.Max(von, Vector2.zero);
            bis = Vector2.Min(bis, Vector2.one);
            mitte = (von + bis) / 2f;
            return von.x < bis.x && von.y < bis.y;
        }

        static string Pfad(Transform t)
        {
            string p = t.name;
            for (int i = 0; i < 3 && t.parent != null; i++) { t = t.parent; p = t.name + "/" + p; }
            return p;
        }

        // ---------- Bild ----------

        /// <summary>Zeichnet Hinweis und Fenster. Ausgeschaltet, wenn nichts zu zeigen ist, damit sie dann keine Zeit kostet.</summary>
        sealed class Tafel : MonoBehaviour
        {
            const string Feldname = "hub-wunsch";
            static readonly Color Grund = new Color(0.07f, 0.085f, 0.095f, 0.94f), Mulde = new Color(0.13f, 0.155f, 0.17f, 1f);
            static readonly Color Hell = new Color(0.93f, 0.95f, 0.96f), Matt = new Color(0.62f, 0.68f, 0.71f);
            static readonly Color Gelb = new Color(1f, 0.76f, 0.1f), Rot = new Color(1f, 0.45f, 0.34f), Gruen = new Color(0.3f, 0.8f, 0.7f);

            public HubWunsch w;
            Font schrift;
            GUIStyle zeile, eingabe;
            bool fokus, f8Oben;
            float da;

            public void Frisch()
            {
                fokus = true;
                f8Oben = false;
                da = Time.unscaledTime;
            }

            void OnGUI()
            {
                // Vor allen Anzeigen des Spiels: liegt oben und bekommt Tasten und Klicks zuerst
                GUI.depth = -30000;
                if (zeile == null) Stile();
                Matrix4x4 alt = GUI.matrix;
                Color farbe = GUI.color;
                float s = Mathf.Max(0.5f, Screen.height / 1080f);
                GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
                GUI.color = Color.white;
                float b = Screen.width / s;
                if (w.fenster == Fenster.Zu) { if (Event.current.type == EventType.Repaint) Leiste(b); }
                else Zeige(b);
                GUI.matrix = alt;
                GUI.color = farbe;
            }

            void Stile()
            {
                schrift = Font.CreateDynamicFontFromOSFont(new[] { "Ubuntu", "Noto Sans", "DejaVu Sans", "Liberation Sans", "Arial" }, 22);
                zeile = new GUIStyle { font = schrift, fontSize = 20, wordWrap = false, clipping = TextClipping.Clip, alignment = TextAnchor.MiddleLeft, richText = false };
                zeile.normal.textColor = Color.white;
                eingabe = new GUIStyle { font = schrift, fontSize = 24, wordWrap = true, clipping = TextClipping.Clip, alignment = TextAnchor.UpperLeft, richText = false, padding = new RectOffset(16, 16, 12, 12) };
                foreach (GUIStyleState z in new[] { eingabe.normal, eingabe.focused, eingabe.hover, eingabe.active }) z.textColor = Hell;
            }

            static void Kasten(Rect r, Color c, float rund)
            {
                // DrawTexture mit runden Ecken rechnet die Farbe im linearen Farbraum nicht um, sie käme viel zu hell an
                if (QualitySettings.activeColorSpace == ColorSpace.Linear) c = c.linear;
                GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, c, 0f, rund);
            }

            void Schreib(Rect r, string t, Color c, int groesse, TextAnchor wo = TextAnchor.MiddleLeft, bool fett = false, bool umbruch = false)
            {
                zeile.fontSize = groesse;
                zeile.alignment = wo;
                zeile.fontStyle = fett ? FontStyle.Bold : FontStyle.Normal;
                zeile.wordWrap = umbruch;
                zeile.normal.textColor = c;
                GUI.Label(r, t, zeile);
            }

            /// <summary>Die kleine Zeile oben in der Mitte, während man weiterspielt.</summary>
            void Leiste(float b)
            {
                Stand z = w.stand;
                string t;
                Color c;
                if (w.laedt) { t = "Neuer Stand wird geladen …"; c = Gruen; }
                else if (z.neu)
                {
                    c = Gruen;
                    t = z.rest ? "Die übrigen Szenen sind auch fertig · F9 lädt sie" : w.VonSelbst ? "Neuer Stand ist fertig, lädt in " + Mathf.Max(1, Mathf.CeilToInt(w.countdown)) + " s · F9 sofort" : "Neuer Stand ist fertig · F9 lädt ihn";
                }
                else if (z.lage == "arbeit")
                {
                    c = Gelb;
                    double sek = Math.Max(0, ((DateTime.UtcNow - DateTime.UnixEpoch).TotalMilliseconds - z.seit) / 1000);
                    t = z.text + (z.seit > 0 ? " · " + (int)(sek / 60) + ":" + ((int)sek % 60).ToString("00") : "") + (z.wartend > 0 ? " · " + z.wartend + " wartet" : "");
                }
                else { t = z.text; c = z.lage == "fehler" ? Rot : Gruen; }
                if (string.IsNullOrEmpty(t)) return;

                zeile.fontSize = 18;
                zeile.fontStyle = FontStyle.Normal;
                zeile.wordWrap = false;
                float breit = Mathf.Min(zeile.CalcSize(new GUIContent(t)).x + 58f, Mathf.Min(b - 40f, 1100f));
                var r = new Rect((b - breit) / 2f, 14f, breit, 36f);
                Kasten(r, new Color(Grund.r, Grund.g, Grund.b, 0.78f), 18f);
                float puls = z.lage == "arbeit" && !z.neu ? 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 4f) : 1f;
                Kasten(new Rect(r.x + 16f, r.y + 13f, 10f, 10f), new Color(c.r, c.g, c.b, puls), 5f);
                Schreib(new Rect(r.x + 36f, r.y, breit - 50f, 36f), t, Hell, 18);
            }

            void Zeige(float b)
            {
                Event e = Event.current;
                bool offen = w.fenster == Fenster.Offen;
                if (offen) Tasten(e);
                float auf = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Time.unscaledTime - da) / 0.16f));
                Kasten(new Rect(0f, 0f, b, 1080f), new Color(0f, 0f, 0f, 0.42f * auf), 0f);

                const float Breit = 900f, Hoch = 330f;
                var r = new Rect((b - Breit) / 2f, 1080f - Hoch - 90f + (1f - auf) * 24f, Breit, Hoch);
                Kasten(r, Grund, 18f);
                Kasten(new Rect(r.x + 30f, r.y + 34f, 12f, 12f), offen ? Gelb : Gruen, 6f);
                Schreib(new Rect(r.x + 54f, r.y + 20f, 500f, 40f), offen ? "Wunsch an Claude" : "Abgeschickt", Hell, 26, TextAnchor.MiddleLeft, true);
                Schreib(new Rect(r.x + 400f, r.y + 20f, Breit - 430f, 40f), offen ? "Das Spiel steht. Claude sieht dein aktuelles Bild." : "", Matt, 17, TextAnchor.MiddleRight);

                var feld = new Rect(r.x + 28f, r.y + 74f, Breit - 56f, 166f);
                if (offen)
                {
                    Kasten(feld, Mulde, 12f);
                    GUI.skin.settings.cursorColor = Gelb;
                    GUI.skin.settings.selectionColor = new Color(1f, 0.76f, 0.1f, 0.35f);
                    GUI.SetNextControlName(Feldname);
                    w.text = GUI.TextArea(feld, w.text, MaxZeichen, eingabe);
                    if (w.text.Length == 0) Schreib(new Rect(feld.x + 18f, feld.y + 10f, feld.width - 36f, 34f), "Was soll sich ändern?", Matt, 24);
                    if (fokus && e.type == EventType.Repaint) { GUI.FocusControl(Feldname); fokus = false; }
                }
                else
                {
                    Schreib(feld, "Claude legt los. Oben im Bild siehst du, wie weit er ist.\nDrück eine beliebige Taste, dann geht es genau hier weiter.", Hell, 24, TextAnchor.MiddleCenter, false, true);
                }

                string unten = w.fehler;
                Color c = Rot;
                if (unten.Length == 0 && !w.HubDa) unten = "Der Hub antwortet gerade nicht.";
                if (unten.Length == 0 && offen && w.stand.lage == "arbeit") { unten = "Claude arbeitet noch" + (string.IsNullOrEmpty(w.stand.auftrag) ? "" : " an „" + w.stand.auftrag + "“") + ". Dein Wunsch kommt danach dran."; c = Gelb; }
                if (unten.Length == 0 && offen) { unten = "Regler-Werte wirken sofort. Alles andere wird neu gebaut, während du spielst."; c = Matt; }
                Schreib(new Rect(r.x + 32f, r.y + 246f, Breit - 64f, 30f), unten, c, 17);
                if (offen) Schreib(new Rect(r.x + 32f, r.y + 282f, Breit - 64f, 30f), "Enter schickt ab  ·  Umschalt + Enter neue Zeile  ·  Esc spielt weiter", Matt, 17);

                // Nichts davon soll bei den Menüs des Spiels ankommen
                if (e.isKey || e.isMouse || e.type == EventType.ScrollWheel) e.Use();
            }

            void Tasten(Event e)
            {
                if (e.type == EventType.KeyUp && e.keyCode == KeyCode.F8) f8Oben = true;
                if (e.type != EventType.KeyDown) return;
                bool enter = e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter;
                if ((enter || e.character == '\n') && !e.shift)
                {
                    if (enter) w.Sende();
                    e.Use();
                }
                else if (e.keyCode == KeyCode.Escape || e.keyCode == KeyCode.F8 && f8Oben)
                {
                    e.Use();
                    w.Schliesse();
                }
                else if (e.character == '\t' || e.keyCode == KeyCode.Tab) e.Use();
            }
        }
    }
}
#endif
