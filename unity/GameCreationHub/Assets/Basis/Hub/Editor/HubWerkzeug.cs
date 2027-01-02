using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.Compilation;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

namespace Basis.Hub.Editor
{
    /// <summary>
    /// Nimmt Aufträge vom Hub an: Code übersetzen, Szene bauen, Spiel bauen. Alles läuft über Dateien in Library/Hub:
    /// auftrag.json rein, ergebnis-&lt;id&gt;.json raus, editor.json = Lebenszeichen.
    /// Offener Editor: von selbst. Ohne Fenster: -batchmode -executeMethod Basis.Hub.Editor.HubWerkzeug.Batch -hubAuftrag &lt;datei&gt;
    /// (ohne -quit, das Werkzeug beendet Unity selbst).
    /// </summary>
    [InitializeOnLoad]
    public static class HubWerkzeug
    {
        const string LaufSchluessel = "Basis.Hub.Lauf";
        const string MeldungenSchluessel = "Basis.Hub.Meldungen";
        const string PlayerSchluessel = "Basis.Hub.Player";
        const double LebenszeichenSek = 2, SchauSek = 0.4, RuheSek = 1;
        const long GeduldMs = 15 * 60 * 1000;

        [Serializable]
        class Auftrag
        {
            public string id = "", art = "", slug = "", szene = "", ausgabe = "";
        }

        [Serializable]
        class Fehler
        {
            public string datei = "";
            public int zeile;
            public string text = "";
        }

        [Serializable]
        class Ergebnis
        {
            public string id = "";
            public bool ok;
            public string meldung = "";
            public List<Fehler> fehler = new List<Fehler>();
            public int warnungen;
            public double sekunden;
        }

        [Serializable]
        class Lebenszeichen
        {
            public int pid;
            public string stand = "";
            public long zeit;
        }

        /// <summary>Der laufende Auftrag. Liegt im SessionState, damit er das Neuladen des Codes übersteht.</summary>
        [Serializable]
        class Lauf
        {
            public Auftrag auftrag = new Auftrag();
            public string phase = Warten;
            public long start;
            public bool stapel;
            public bool nachgefragt;
            public bool gewechselt;
            public bool eingelesen;
        }

        const string Warten = "warten", Arbeiten = "arbeiten";

        [Serializable]
        class Meldungen
        {
            public List<Fehler> fehler = new List<Fehler>();
            public int warnungen;
        }

        [Serializable]
        class PlayerStand
        {
            public string produkt;
            public int breite, hoehe, modus;
            public bool frei, hintergrund, nativ, logo;
        }

        class HubFehler : Exception
        {
            public readonly List<Fehler> Liste;
            public HubFehler(string text, List<Fehler> liste = null) : base(text) { Liste = liste ?? new List<Fehler>(); }
        }

        static readonly string Projekt = Directory.GetParent(Application.dataPath).FullName;
        static readonly string Ordner = Path.Combine(Projekt, "Library", "Hub");
        static string AuftragDatei => Path.Combine(Ordner, "auftrag.json");
        static string LaufendDatei => Path.Combine(Ordner, "laufend.json");
        static string EditorDatei => Path.Combine(Ordner, "editor.json");

        static Lauf lauf;
        static double naechstesZeichen, naechstesSchauen, ruhigSeit = -1;

        // ---------- Anmelden ----------

        static HubWerkzeug()
        {
            if (AssetDatabase.IsAssetImportWorkerProcess()) return;

            CompilationPipeline.compilationStarted += _ => SessionState.EraseString(MeldungenSchluessel);
            CompilationPipeline.assemblyCompilationFinished += (_, m) => MerkeMeldungen(m);

            string alt = SessionState.GetString(LaufSchluessel, "");
            if (alt.Length > 0) lauf = JsonUtility.FromJson<Lauf>(alt);

            if (!Application.isBatchMode || lauf != null) EditorApplication.update += Takt;
            if (!Application.isBatchMode) EditorApplication.quitting += () => Loesche(EditorDatei);
        }

        static void Takt()
        {
            if (!Application.isBatchMode && EditorApplication.timeSinceStartup >= naechstesZeichen)
            {
                naechstesZeichen = EditorApplication.timeSinceStartup + LebenszeichenSek;
                SchreibeZeichen(Stand());
            }
            try
            {
                if (lauf == null) Schaue();
                else Weiter();
            }
            catch (Exception e)
            {
                if (lauf != null) Fertig(AusFehler(e));
                else Debug.LogException(e);
            }
        }

        static string Stand()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "spielmodus";
            return lauf != null || EditorApplication.isCompiling || EditorApplication.isUpdating ? "beschaeftigt" : "bereit";
        }

        // ---------- Auftrag annehmen ----------

        static void Schaue()
        {
            if (Application.isBatchMode || EditorApplication.timeSinceStartup < naechstesSchauen) return;
            naechstesSchauen = EditorApplication.timeSinceStartup + SchauSek;

            // Übrig von einem Unity, das mitten im Auftrag beendet wurde.
            if (File.Exists(LaufendDatei))
            {
                Auftrag rest = LiesAuftrag(LaufendDatei);
                Loesche(LaufendDatei);
                if (!File.Exists(ErgebnisDatei(rest.id)))
                    SchreibeErgebnis(new Ergebnis { id = rest.id, meldung = "Unity wurde mitten im Auftrag beendet. Bitte noch einmal starten." });
            }

            if (!File.Exists(AuftragDatei)) return;
            try { File.Move(AuftragDatei, LaufendDatei); }
            catch (IOException) { return; }
            Beginne(LiesAuftrag(LaufendDatei), false);
        }

        static void Beginne(Auftrag auftrag, bool stapel)
        {
            lauf = new Lauf { auftrag = auftrag, start = Jetzt(), stapel = stapel };
            Merke();
            SchreibeZeichen(Stand());
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new HubFehler("Im Unity-Editor läuft gerade ein Spiel. Dort erst auf Stopp drücken.");
            PruefeAuftrag(auftrag);
            using (new Puls()) AssetDatabase.Refresh();
            ruhigSeit = -1;
        }

        static Auftrag LiesAuftrag(string pfad)
        {
            try
            {
                Auftrag a = JsonUtility.FromJson<Auftrag>(File.ReadAllText(pfad)) ?? new Auftrag();
                if (string.IsNullOrEmpty(a.id)) a.id = "unbekannt";
                return a;
            }
            catch (Exception e) when (e is ArgumentException || e is IOException || e is UnauthorizedAccessException)
            {
                return new Auftrag { id = "unbekannt" };
            }
        }

        static void PruefeAuftrag(Auftrag a)
        {
            if (a.art != "kompilieren" && a.art != "skripte" && a.art != "szene" && a.art != "bauen")
                throw new HubFehler("Unbekannter Auftrag: \"" + a.art + "\".");
            if (a.art == "kompilieren" || a.art == "skripte") return;
            if (!Regex.IsMatch(a.slug ?? "", "^[a-z0-9][a-z0-9_-]*$"))
                throw new HubFehler("Ungültiger Spielname: \"" + a.slug + "\".");
            if (!Directory.Exists(Path.Combine(Projekt, SpielOrdner(a.slug))))
                throw new HubFehler("Der Ordner " + SpielOrdner(a.slug) + " fehlt.");
            if (string.IsNullOrEmpty(a.szene)) a.szene = AusSpielJson(a.slug, "szene");
            if (string.IsNullOrEmpty(a.szene) || !a.szene.StartsWith("Assets/", StringComparison.Ordinal)
                || !a.szene.EndsWith(".unity", StringComparison.Ordinal) || a.szene.Contains(".."))
                throw new HubFehler("Ungültiger Szenen-Pfad: \"" + a.szene + "\".");
            if (a.art == "bauen" && (string.IsNullOrEmpty(a.ausgabe) || !Path.IsPathRooted(a.ausgabe)))
                throw new HubFehler("Für den Bau fehlt der volle Pfad der Ausgabe.");
        }

        // ---------- Warten, bis Unity übersetzt hat, dann arbeiten ----------

        static void Weiter()
        {
            if (lauf.phase == Arbeiten)
            {
                StellePlayerZurueck();
                throw new HubFehler("Unity hat mitten im Auftrag den Code neu geladen. Bitte noch einmal starten.");
            }
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new HubFehler("Im Unity-Editor läuft gerade ein Spiel. Dort erst auf Stopp drücken.");
            if (Jetzt() - lauf.start > GeduldMs)
                throw new HubFehler("Unity war nach 15 Minuten noch mit Übersetzen oder Importieren beschäftigt.");

            if (EditorApplication.isCompiling || EditorApplication.isUpdating) { ruhigSeit = -1; return; }
            // Das Übersetzen beginnt oft erst einen Moment nach dem Einlesen.
            if (ruhigSeit < 0) { ruhigSeit = EditorApplication.timeSinceStartup; return; }
            if (EditorApplication.timeSinceStartup - ruhigSeit < RuheSek) return;

            if (EditorUtility.scriptCompilationFailed && LiesMeldungen().fehler.Count == 0 && !lauf.nachgefragt)
            {
                // Fehler von früher, deren Text wir nicht kennen: einmal neu übersetzen lassen.
                lauf.nachgefragt = true;
                Merke();
                ruhigSeit = -1;
                CompilationPipeline.RequestScriptCompilation();
                return;
            }

            if (LiesLoseSkripteNeu()) { ruhigSeit = -1; return; }

            if (lauf.auftrag.art == "bauen" && !lauf.gewechselt && !EditorUtility.scriptCompilationFailed
                && EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneLinux64)
            {
                lauf.gewechselt = true;
                Merke();
                ruhigSeit = -1;
                WechsleZiel();
                return;
            }

            Fertig(Erledige(lauf.auftrag));
        }

        /// <summary>
        /// Manchmal merkt sich Unity ein Skript ohne seine Klasse (nach einem Update des Hubs mit altem Library-Ordner). Bauteile daraus landen
        /// kaputt in der Szene, und das gebaute Spiel stürzt beim Laden ab. Solche Skripte einmal neu einlesen und den Code neu laden.
        /// true = es geht gleich weiter, erst wieder warten.
        /// </summary>
        static bool LiesLoseSkripteNeu()
        {
            if (lauf.eingelesen || lauf.auftrag.art == "kompilieren" || EditorUtility.scriptCompilationFailed) return false;
            var orte = (lauf.auftrag.art == "skripte" ? new[] { "Assets/Basis", "Assets/Spiele" } : new[] { "Assets/Basis/Hub/Runtime", SpielOrdner(lauf.auftrag.slug) }).Where(AssetDatabase.IsValidFolder).ToArray();
            string[] lose = AssetDatabase.FindAssets("t:MonoScript", orte).Select(AssetDatabase.GUIDToAssetPath).Distinct()
                .Where(p => IstLose(AssetDatabase.LoadAssetAtPath<MonoScript>(p))).ToArray();
            if (lose.Length == 0) return false;

            lauf.eingelesen = true;
            Merke();
            Debug.Log("Hub: Skripte ohne Klasse, lese sie neu ein: " + string.Join(", ", lose.Select(Path.GetFileName)));
            foreach (string pfad in lose) AssetDatabase.ImportAsset(pfad, ImportAssetOptions.ForceUpdate);
            EditorUtility.RequestScriptReload();
            return true;
        }

        static bool IstLose(MonoScript skript)
        {
            return skript != null && skript.GetClass() == null
                && Regex.IsMatch(skript.text, @"\bclass\s+" + Regex.Escape(skript.name) + @"\s*:\s*[\w.]*(MonoBehaviour|ScriptableObject)\b");
        }

        /// <summary>Die eigentliche Arbeit, in einem Rutsch. Wirft nie.</summary>
        static Ergebnis Erledige(Auftrag a)
        {
            if (lauf != null) { lauf.phase = Arbeiten; Merke(); }
            using (new Puls())
            {
                try
                {
                    Meldungen m = LiesMeldungen();
                    if (EditorUtility.scriptCompilationFailed) throw UebersetzungsFehler(a, m);
                    if (a.art == "kompilieren")
                        return new Ergebnis { ok = true, meldung = "Der Code ist ohne Fehler übersetzt.", warnungen = m.warnungen };

                    // Vor eigenen Bau-Methoden nach einem Update (editor.mjs): LiesLoseSkripteNeu war schon dran
                    if (a.art == "skripte") return new Ergebnis { ok = true, meldung = "Unity kennt alle Skripte.", warnungen = m.warnungen };

                    string offen = SichereOffene();
                    if (offen != null) throw new HubFehler(offen);
                    if (a.art == "szene") return new Ergebnis { ok = true, meldung = BaueSzene(a.slug, a.szene), warnungen = m.warnungen };
                    return BaueSpiel(a);
                }
                catch (Exception e)
                {
                    return AusFehler(e);
                }
            }
        }

        static HubFehler UebersetzungsFehler(Auftrag a, Meldungen m)
        {
            if (m.fehler.Count == 0)
                return new HubFehler("Der Code lässt sich nicht übersetzen. Die Fehler stehen in der Unity-Konsole (Editor.log).");
            string text = "Der Code lässt sich nicht übersetzen (" + m.fehler.Count + " Fehler).";
            string eigener = SpielOrdner(a.slug) + "/";
            if (!string.IsNullOrEmpty(a.slug) && m.fehler.All(f => !f.datei.StartsWith(eigener, StringComparison.Ordinal)))
                text += " Der Fehler liegt nicht in diesem Spiel, sondern in " + m.fehler[0].datei + ".";
            return new HubFehler(text, m.fehler);
        }

        static void Fertig(Ergebnis e)
        {
            Lauf l = lauf;
            lauf = null;
            SessionState.EraseString(LaufSchluessel);
            e.id = l.auftrag.id;
            e.sekunden = Math.Round((Jetzt() - l.start) / 1000.0, 1);
            try { SchreibeErgebnis(e); }
            catch (Exception x) { Debug.LogError("Hub-Ergebnis nicht geschrieben: " + x.Message); }
            Loesche(LaufendDatei);
            if (e.ok) Debug.Log("Hub: " + e.meldung);
            else Debug.LogWarning("Hub: " + e.meldung);
            if (l.stapel) EditorApplication.Exit(e.ok ? 0 : 1);
            else naechstesZeichen = 0;
        }

        // ---------- Ohne Fenster ----------

        public static void Batch()
        {
            try
            {
                string datei = HubDatei.Argument("-hubAuftrag");
                if (string.IsNullOrEmpty(datei)) throw new HubFehler("Das Startargument -hubAuftrag <datei> fehlt.");
                Beginne(LiesAuftrag(datei), true);

                bool endetSofort = Environment.GetCommandLineArgs().Any(x => x == "-quit");
                bool fehlerUnbekannt = EditorUtility.scriptCompilationFailed && LiesMeldungen().fehler.Count == 0;
                if (!endetSofort && (fehlerUnbekannt || EditorApplication.isCompiling || EditorApplication.isUpdating || LiesLoseSkripteNeu()))
                {
                    // Neu übersetzen geht nur im normalen Takt; Unity läuft ohne -quit weiter, Fertig() beendet es.
                    EditorApplication.update -= Takt;
                    EditorApplication.update += Takt;
                    return;
                }
                if (lauf.auftrag.art == "bauen" && EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneLinux64)
                    WechsleZiel();
                Fertig(Erledige(lauf.auftrag));
            }
            catch (Exception e)
            {
                if (lauf != null) { Fertig(AusFehler(e)); return; }
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        // ---------- Szene ----------

        static string BaueSzene(string slug, string szene)
        {
            MethodInfo bauplan = Bauplan(slug);
            bool vorhanden = File.Exists(Path.Combine(Projekt, szene));
            if (bauplan == null)
            {
                if (vorhanden) return "Die Szene bleibt, wie sie ist (kein Bauplan mit [HubSzene(\"" + slug + "\")]).";
                throw new HubFehler("Es gibt weder die Szene " + szene + " noch einen Bauplan. Lege in " + SpielOrdner(slug)
                    + "/Editor eine statische Methode mit [HubSzene(\"" + slug + "\")] an.");
            }

            string grund = HubSzenenBau.PipelineFehler();
            if (grund != null) throw new HubFehler(grund);

            SceneSetup[] vorher = EditorSceneManager.GetSceneManagerSetup();
            var logFehler = new List<string>();
            Application.LogCallback horcher = (text, _, art) =>
            {
                if (art != LogType.Log && art != LogType.Warning && logFehler.Count < 5) logFehler.Add(text);
            };
            Application.logMessageReceived += horcher;
            bool gespeichert = false;
            try
            {
                Scene neu = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                HubSzenenBau.Beginne(slug);
                HubWerte.Lade(Path.Combine(Projekt, SpielOrdner(slug), "werte.json"));
                try { bauplan.Invoke(null, null); HubSzenenBau.Beende(); }
                catch (TargetInvocationException e) when (e.InnerException != null)
                {
                    Exception innen = e.InnerException;
                    throw new HubFehler("Der Bauplan der Szene ist abgebrochen: " + innen.Message, new List<Fehler> { Stelle(innen) });
                }

                AssetDatabase.SaveAssets();
                VerbindeSkripte(neu);
                Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(Projekt, szene)));
                if (vorhanden) Sicherungskopie(slug, szene);
                if (!EditorSceneManager.SaveScene(neu, szene)) throw new HubFehler("Unity konnte die Szene " + szene + " nicht speichern.");
                gespeichert = true;
            }
            finally
            {
                Application.logMessageReceived -= horcher;
                StelleWiederHer(vorher, gespeichert);
            }

            string meldung = "Die Szene " + szene + " ist gebaut.";
            List<string> hinweise = HubSzenenBau.Hinweise.Concat(logFehler.Select(x => x.Split('\n')[0])).Distinct().ToList();
            return hinweise.Count == 0 ? meldung : meldung + " Hinweise: " + string.Join(" · ", hinweise);
        }

        /// <summary>
        /// Kennt Unity zu einem Bauteil keine Skriptdatei, landet eine Kopie des Skripts in der Szene, und das gebaute Spiel stürzt beim Laden
        /// ab („level0 is corrupted“). Darum muss jedes Bauteil auf seine Datei zeigen, sonst bricht der Bau hier mit klarem Grund ab.
        /// </summary>
        static void VerbindeSkripte(Scene szene)
        {
            var skripte = new Dictionary<Type, MonoScript>();
            int neu = 0;
            foreach (MonoBehaviour teil in szene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<MonoBehaviour>(true)))
            {
                if (teil == null) continue;
                var daten = new SerializedObject(teil);
                SerializedProperty feld = daten.FindProperty("m_Script");
                if (feld.objectReferenceValue != null && EditorUtility.IsPersistent(feld.objectReferenceValue)) continue;
                Type art = teil.GetType();
                if (!skripte.TryGetValue(art, out MonoScript skript))
                {
                    skript = AssetDatabase.FindAssets(art.Name + " t:MonoScript").Select(AssetDatabase.GUIDToAssetPath)
                        .Select(AssetDatabase.LoadAssetAtPath<MonoScript>).FirstOrDefault(x => x != null && x.GetClass() == art);
                    skripte[art] = skript;
                }
                if (skript == null) throw new HubFehler("Das Bauteil " + art.Name + " ist mit keiner Skriptdatei verbunden, so stürzt das fertige Spiel ab. "
                    + "Es braucht eine eigene Datei " + art.Name + ".cs; gibt es sie schon, in Unity Rechtsklick darauf, dann „Reimport“.");
                feld.objectReferenceValue = skript;
                daten.ApplyModifiedPropertiesWithoutUndo();
                neu++;
            }
            if (neu > 0) Debug.Log("HUB Skripte neu verbunden: " + neu + " (" + string.Join(", ", skripte.Keys.Select(x => x.Name)) + ")");
        }

        static MethodInfo Bauplan(string slug)
        {
            foreach (MethodInfo m in TypeCache.GetMethodsWithAttribute<HubSzeneAttribute>())
            {
                if (m.GetCustomAttribute<HubSzeneAttribute>().Slug != slug) continue;
                if (!m.IsStatic || m.GetParameters().Length > 0 || m.ContainsGenericParameters)
                    throw new HubFehler("Der Bauplan " + m.DeclaringType + "." + m.Name + " muss eine statische Methode ohne Parameter sein.");
                return m;
            }
            return null;
        }

        /// <summary>Speichert offene Szenen mit Änderungen. Gibt einen Grund zurück, wenn das nicht geht.</summary>
        static string SichereOffene()
        {
            if (Application.isBatchMode) return null;
            PrefabStage prefab = PrefabStageUtility.GetCurrentPrefabStage();
            if (prefab != null && prefab.scene.isDirty)
                return "Im Unity-Editor ist ein Prefab mit ungespeicherten Änderungen offen. Bitte dort erst speichern.";

            var offen = new List<Scene>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene s = SceneManager.GetSceneAt(i);
                if (!s.isDirty) continue;
                if (string.IsNullOrEmpty(s.path))
                    return "Im Unity-Editor ist eine neue Szene offen, die noch nie gespeichert wurde. Bitte dort erst speichern oder schließen.";
                offen.Add(s);
            }
            foreach (Scene s in offen)
                if (!EditorSceneManager.SaveScene(s)) return "Die offene Szene " + s.path + " ließ sich nicht speichern.";
            return null;
        }

        static void StelleWiederHer(SceneSetup[] vorher, bool neueBehalten)
        {
            if (Application.isBatchMode) return;
            try
            {
                bool brauchbar = vorher.Length > 0 && vorher.Any(s => s.isActive && s.isLoaded)
                    && vorher.All(s => !string.IsNullOrEmpty(s.path) && File.Exists(Path.Combine(Projekt, s.path)));
                if (brauchbar) EditorSceneManager.RestoreSceneManagerSetup(vorher);
                // Vorher war nichts offen: die fertige Szene bleibt stehen, eine halbe nicht.
                else if (!neueBehalten) EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
            catch (ArgumentException e)
            {
                Debug.LogWarning("Hub: Die vorher offenen Szenen ließen sich nicht wieder öffnen: " + e.Message);
            }
        }

        /// <summary>Handgemachte Änderungen an der Szene gehen beim Neubau verloren, deshalb die letzten fünf Stände aufheben.</summary>
        static void Sicherungskopie(string slug, string szene)
        {
            try
            {
                string ziel = Path.Combine(Ordner, "sicherung", slug);
                Directory.CreateDirectory(ziel);
                File.Copy(Path.Combine(Projekt, szene), Path.Combine(ziel, DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unity"), true);
                foreach (string alt in Directory.GetFiles(ziel, "*.unity").OrderByDescending(x => x, StringComparer.Ordinal).Skip(5)) File.Delete(alt);
            }
            catch (IOException e)
            {
                Debug.LogWarning("Hub: keine Sicherungskopie der Szene: " + e.Message);
            }
        }

        // ---------- Spiel bauen ----------

        static void WechsleZiel()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneLinux64))
                throw new HubFehler("Unity fehlt das Modul \"Linux Build Support\". Im Unity Hub bei der Installation nachladen.");
            using (new Puls())
                if (!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneLinux64))
                    throw new HubFehler("Unity konnte das Bauziel nicht auf Linux stellen.");
        }

        static Ergebnis BaueSpiel(Auftrag a)
        {
            string vorweg = "";
            if (SzeneVeraltet(a.slug, a.szene)) vorweg = BaueSzene(a.slug, a.szene) + " ";
            if (!File.Exists(Path.Combine(Projekt, a.szene))) throw new HubFehler("Die Szene " + a.szene + " fehlt.");

            Directory.CreateDirectory(Path.GetDirectoryName(a.ausgabe));
            BuildReport bericht;
            StellePlayerEin(a.slug);
            try
            {
                bericht = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { a.szene },
                    locationPathName = a.ausgabe,
                    targetGroup = BuildTargetGroup.Standalone,
                    target = BuildTarget.StandaloneLinux64,
                    subtarget = (int)StandaloneBuildSubtarget.Player,
                    // Ohne CleanBuildCache baut Unity nur neu, was sich geändert hat.
                    options = BuildOptions.CompressWithLz4,
                });
            }
            finally
            {
                StellePlayerZurueck();
            }
            if (bericht == null) throw new HubFehler("Unity hat den Bau abgebrochen, ohne einen Grund zu nennen (siehe Editor.log).");

            BuildSummary s = bericht.summary;
            if (s.result != BuildResult.Succeeded)
            {
                List<Fehler> liste = BauFehler(bericht);
                throw new HubFehler(liste.Count > 0 ? "Der Bau ist gescheitert: " + liste[0].text : "Der Bau ist gescheitert (siehe Editor.log).", liste);
            }

            string werte = Path.Combine(Projekt, SpielOrdner(a.slug), "werte.json");
            string daneben = Path.Combine(Path.GetDirectoryName(a.ausgabe), "werte.json");
            if (File.Exists(werte)) File.Copy(werte, daneben, true);
            else Loesche(daneben);

            return new Ergebnis
            {
                ok = true,
                meldung = vorweg + "Das Spiel ist gebaut (" + Math.Round(s.totalSize / 1048576.0) + " MB).",
                warnungen = s.totalWarnings,
            };
        }

        static bool SzeneVeraltet(string slug, string szene)
        {
            if (lauf != null && lauf.eingelesen) return true; // aus losen Skripten gebaut, die alte Szene ist kaputt
            string datei = Path.Combine(Projekt, szene);
            if (!File.Exists(datei)) return true;
            if (Bauplan(slug) == null) return false;
            string bauplaene = Path.Combine(Projekt, SpielOrdner(slug), "Editor");
            if (!Directory.Exists(bauplaene)) return false;
            DateTime stand = File.GetLastWriteTimeUtc(datei);
            return Directory.GetFiles(bauplaene, "*", SearchOption.AllDirectories)
                .Any(f => !f.EndsWith(".meta", StringComparison.Ordinal) && File.GetLastWriteTimeUtc(f) > stand);
        }

        static List<Fehler> BauFehler(BuildReport bericht)
        {
            var liste = new List<Fehler>();
            var schon = new HashSet<string>();
            foreach (BuildStep schritt in bericht.steps)
                foreach (BuildStepMessage m in schritt.messages)
                {
                    if (m.type == LogType.Log || m.type == LogType.Warning || liste.Count >= 40) continue;
                    if (schon.Add(m.content)) liste.Add(Zerlege(m.content));
                }
            return liste;
        }

        /// <summary>Name und Fenster je Spiel. Der alte Stand liegt im SessionState, falls dazwischen neu geladen wird.</summary>
        static void StellePlayerEin(string slug)
        {
            StellePlayerZurueck();
            SessionState.SetString(PlayerSchluessel, JsonUtility.ToJson(new PlayerStand
            {
                produkt = PlayerSettings.productName,
                breite = PlayerSettings.defaultScreenWidth,
                hoehe = PlayerSettings.defaultScreenHeight,
                modus = (int)PlayerSettings.fullScreenMode,
                frei = PlayerSettings.resizableWindow,
                hintergrund = PlayerSettings.runInBackground,
                nativ = PlayerSettings.defaultIsNativeResolution,
                logo = PlayerSettings.SplashScreen.show,
            }));
            string titel = AusSpielJson(slug, "title");
            PlayerSettings.productName = string.IsNullOrEmpty(titel) ? slug : titel;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultIsNativeResolution = false;
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.SplashScreen.show = false;
        }

        static void StellePlayerZurueck()
        {
            string alt = SessionState.GetString(PlayerSchluessel, "");
            if (alt.Length == 0) return;
            SessionState.EraseString(PlayerSchluessel);
            var p = JsonUtility.FromJson<PlayerStand>(alt);
            PlayerSettings.productName = p.produkt;
            PlayerSettings.defaultScreenWidth = p.breite;
            PlayerSettings.defaultScreenHeight = p.hoehe;
            PlayerSettings.fullScreenMode = (FullScreenMode)p.modus;
            PlayerSettings.resizableWindow = p.frei;
            PlayerSettings.runInBackground = p.hintergrund;
            PlayerSettings.defaultIsNativeResolution = p.nativ;
            PlayerSettings.SplashScreen.show = p.logo;
            AssetDatabase.SaveAssets();
        }

        // ---------- Menü ----------

        [MenuItem("Hub/Szene neu bauen")]
        static void MenueSzene()
        {
            Menue("szene");
        }

        [MenuItem("Hub/Bauen")]
        static void MenueBauen()
        {
            Menue("bauen");
        }

        static void Menue(string art)
        {
            Ergebnis e;
            if (lauf != null) e = new Ergebnis { meldung = "Es läuft gerade ein Auftrag vom Hub." };
            else
            {
                try
                {
                    string slug = AktuellesSpiel();
                    if (slug == null) throw new HubFehler("Öffne zuerst die Szene eines Spiels oder wähle im Projekt-Fenster etwas in Assets/Spiele/<Name> aus.");
                    if (EditorApplication.isPlayingOrWillChangePlaymode) throw new HubFehler("Dort läuft gerade ein Spiel. Erst auf Stopp drücken.");
                    var a = new Auftrag
                    {
                        id = "menue",
                        art = art,
                        slug = slug,
                        ausgabe = Path.Combine(Projekt, "Builds", slug, slug + ".x86_64"),
                    };
                    PruefeAuftrag(a);
                    if (art == "bauen" && EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneLinux64) WechsleZiel();
                    e = Erledige(a);
                }
                catch (Exception x) { e = AusFehler(x); }
            }
            string text = string.Join("\n", new[] { e.meldung }.Concat(e.fehler.Take(6).Select(f => f.datei + (f.zeile > 0 ? ":" + f.zeile : "") + "  " + f.text)));
            EditorUtility.DisplayDialog(e.ok ? "Fertig" : "Hat nicht geklappt", text, "OK");
        }

        static string AktuellesSpiel()
        {
            string[] pfade = { SceneManager.GetActiveScene().path, AssetDatabase.GetAssetPath(Selection.activeObject) };
            foreach (string p in pfade)
            {
                string[] teile = (p ?? "").Split('/');
                if (teile.Length > 2 && teile[0] == "Assets" && teile[1] == "Spiele") return teile[2];
            }
            return null;
        }

        // ---------- Meldungen des Übersetzers ----------

        static void MerkeMeldungen(CompilerMessage[] neu)
        {
            if (neu == null || neu.Length == 0) return;
            Meldungen m = LiesMeldungen();
            foreach (CompilerMessage c in neu)
            {
                if (c.type != CompilerMessageType.Error) { m.warnungen++; continue; }
                if (m.fehler.Count >= 60) continue;
                Fehler f = Zerlege(c.message);
                if (!string.IsNullOrEmpty(c.file)) { f.datei = Relativ(c.file); f.zeile = c.line; }
                if (!m.fehler.Any(x => x.datei == f.datei && x.zeile == f.zeile && x.text == f.text)) m.fehler.Add(f);
            }
            SessionState.SetString(MeldungenSchluessel, JsonUtility.ToJson(m));
        }

        static Meldungen LiesMeldungen()
        {
            string s = SessionState.GetString(MeldungenSchluessel, "");
            return s.Length > 0 ? JsonUtility.FromJson<Meldungen>(s) : new Meldungen();
        }

        static readonly Regex UebersetzerZeile = new Regex(@"^\s*(?<datei>[^\r\n(]+\.cs)\((?<zeile>\d+),\d+\):\s*(?:error|warning)\s+(?<text>.*)$", RegexOptions.Singleline);

        /// <summary>"Assets/x.cs(12,5): error CS1002: ; expected" in Datei, Zeile und Text zerlegen.</summary>
        static Fehler Zerlege(string text)
        {
            text = (text ?? "").Trim();
            Match t = UebersetzerZeile.Match(text);
            if (!t.Success) return new Fehler { text = Kurz(text) };
            return new Fehler { datei = Relativ(t.Groups["datei"].Value), zeile = int.Parse(t.Groups["zeile"].Value), text = Kurz(t.Groups["text"].Value) };
        }

        static string Kurz(string s)
        {
            s = s.Trim();
            return s.Length > 600 ? s.Substring(0, 600) + " …" : s;
        }

        static string Relativ(string datei)
        {
            datei = datei.Replace('\\', '/');
            string wurzel = Projekt.Replace('\\', '/') + "/";
            return datei.StartsWith(wurzel, StringComparison.Ordinal) ? datei.Substring(wurzel.Length) : datei;
        }

        // ---------- Kleinkram ----------

        static Ergebnis AusFehler(Exception e)
        {
            if (e is HubFehler h) return new Ergebnis { meldung = h.Message, fehler = h.Liste };
            Debug.LogException(e);
            return new Ergebnis { meldung = "Unerwarteter Fehler: " + e.Message, fehler = new List<Fehler> { Stelle(e) } };
        }

        /// <summary>Oberste Stelle im Projekt-Code, an der der Fehler entstand; am liebsten im Ordner eines Spiels.</summary>
        static Fehler Stelle(Exception e)
        {
            var f = new Fehler { text = e.GetType().Name + ": " + Kurz(e.Message) };
            StackFrame[] rahmen = new StackTrace(e, true).GetFrames() ?? new StackFrame[0];
            foreach (string anfang in new[] { "Assets/Spiele/", "Assets/" })
                foreach (StackFrame r in rahmen)
                {
                    string datei = r.GetFileName();
                    if (string.IsNullOrEmpty(datei)) continue;
                    datei = Relativ(datei);
                    if (datei.StartsWith("./", StringComparison.Ordinal)) datei = datei.Substring(2);
                    if (!datei.StartsWith(anfang, StringComparison.Ordinal)) continue;
                    f.datei = datei;
                    f.zeile = r.GetFileLineNumber();
                    return f;
                }
            return f;
        }

        static string SpielOrdner(string slug)
        {
            return "Assets/Spiele/" + slug;
        }

        static string AusSpielJson(string slug, string feld)
        {
            string datei = Path.Combine(Projekt, SpielOrdner(slug), "spiel.json");
            if (!File.Exists(datei) || !HubJson.Lies(File.ReadAllText(datei), out object w)) return "";
            return HubJson.Feld(w, feld) as string ?? "";
        }

        static long Jetzt()
        {
            return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        }

        static void Merke()
        {
            SessionState.SetString(LaufSchluessel, JsonUtility.ToJson(lauf));
        }

        static string ErgebnisDatei(string id)
        {
            return Path.Combine(Ordner, "ergebnis-" + Regex.Replace(id ?? "", "[^A-Za-z0-9_-]", "_") + ".json");
        }

        static void SchreibeErgebnis(Ergebnis e)
        {
            HubDatei.SchreibeAtomar(ErgebnisDatei(e.id), JsonUtility.ToJson(e, true));
            foreach (string alt in Directory.GetFiles(Ordner, "ergebnis-*.json"))
                if (File.GetLastWriteTimeUtc(alt) < DateTime.UtcNow.AddDays(-2)) Loesche(alt);
        }

        static void SchreibeZeichen(string stand)
        {
            if (Application.isBatchMode) return;
            SchreibeZeichen(Process.GetCurrentProcess().Id, stand);
        }

        static void SchreibeZeichen(int pid, string stand)
        {
            try { HubDatei.SchreibeAtomar(EditorDatei, JsonUtility.ToJson(new Lebenszeichen { pid = pid, stand = stand, zeit = Jetzt() })); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
        }

        static void Loesche(string datei)
        {
            try { File.Delete(datei); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
        }

        /// <summary>Hält das Lebenszeichen frisch, während der Hauptfaden mit Bauen oder Importieren beschäftigt ist.</summary>
        sealed class Puls : IDisposable
        {
            static int tiefe;
            readonly System.Threading.Timer uhr;

            public Puls()
            {
                if (Application.isBatchMode || ++tiefe > 1) return;
                int pid = Process.GetCurrentProcess().Id;
                uhr = new System.Threading.Timer(_ => SchreibeZeichen(pid, "beschaeftigt"), null, 0, 2000);
            }

            public void Dispose()
            {
                if (Application.isBatchMode) return;
                tiefe--;
                if (uhr == null) return;
                // Warten, bis kein Schreiben mehr läuft: danach kann Unity den Code neu laden.
                using (var ende = new ManualResetEvent(false))
                    if (uhr.Dispose(ende)) ende.WaitOne(3000);
            }
        }
    }
}
