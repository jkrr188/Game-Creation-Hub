# Meridian: Schnittstellen zwischen den Teilen

Namensraum `Spiele.Meridian`, Regeln in `Spiele.Meridian.Regeln`. Alle Klassen unten sind `MonoBehaviour` auf dem Objekt „Spiel“ (außer statischen) und haben `public static <Klasse> Da`.

```csharp
// Erde.cs (Globus, Karte, Gebiete)
Vector3 Ort(int gebiet, float hoehe = 0)                 // Welt-Ort der Gebietsmitte auf der Landoberfläche
void Lage(float laenge, float breite, float hoehe, out Vector3 ort, out Quaternion dreh)   // dreh: Y = weg von der Erde, Z = Norden
Vector3 Oben(int gebiet)                                 // Einheitsvektor weg von der Erde
bool Sichtbar(int gebiet)                                // zur Kamera gewandt
float Massstab                                           // Größe der Figuren: 1 auf dem Globus, kleiner auf der flachen Karte
float Flach                                              // 0 = Globus, 1 = Karte
Transform Wurzel                                         // dreht sich mit; Kinder bleiben am Globus
// Armeen.cs (Figuren auf den Gebieten)
void Stelle(Spielstand s)                                // alles sofort richtig hinstellen
void Setze(Spielstand s, int gebiet)                     // ein Gebiet neu aufstellen (mit kleinem Auftritt)
List<Transform> Figuren(int gebiet)                      // die sichtbaren Figuren, Soldaten zuerst
void Falle(int gebiet, int truppen, Vector3 weg)         // so viele Truppen fallen um und lösen sich auf
// Schlacht.cs
IEnumerator Spiele(Ereignis e, Spielstand s, float tempo)   // ganzer Film zu Was.Kampf: Würfel, Schüsse, Verluste. s ist schon der Stand DANACH
bool Laeuft; void Raeume()
bool Abkuerzen                                           // true = schnell zum Ende springen (Leertaste oder Klick)
// Effekt.cs (statisch)
Funken(Vector3 ort, Color farbe, int zahl, float tempo, float dauer)
Explosion(Vector3 ort, Vector3 oben, float groesse)
Schuss(Vector3 von, Vector3 nach, Vector3 oben, Color farbe, float dauer, bool schwer)
Rauch(Vector3 ort, Vector3 oben, float groesse, float dauer)
Vulkan(Vector3 ort, Vector3 oben, float dauer)
Feuerwerk(Vector3 ort, Vector3 oben, Color farbe)
Raeume()
// Klang.cs: Klang.Spiel(Ton t, float laut = 1, Vector3? ort = null), Klang.Musik(int stufe), Klang.LautMusik, Klang.LautTon

// Oberflaeche*.cs (UI Toolkit). Kennt den Spielstand nur zum Zeigen, meldet Wünsche als Ereignis.
event Action<Partie> NeuesSpiel; event Action Fortsetzen, ZumTitel, Beenden, Rueckgaengig, KarteUmschalten, ZeitrafferGewuenscht;
event Action<Aktion> Gewollt;                            // fertige Tat: Weiter, Angriff/Sturmangriff aus der Angriffskarte, Nachruecken, Verlegen, Karten ohne Ziel oder mit Spielerwahl
event Action<Karte?> KarteGewaehlt;                      // Karte, die noch ein Gebiet braucht (Nachschub, Sabotage, Verdunkelung); null = abgewählt
event Action<bool> BunkerModus;                          // beim Verstärken: nächster Klick baut einen Bunker
event Action<int> ZeigeGebiet;                           // Klick auf Ziel, Chronik, Weltlage: Globus dorthin drehen
bool MausDrauf, Gesperrt;                                // Gesperrt = Titel, Fenster, Übergabe offen
static bool Selbst                                       // Probepartien: alles bestätigt sich nach 0,3 s selbst
int Schritt                                              // Truppen je Klick beim Verstärken (1, 5 oder alle = 999), Knöpfe in der Leiste, Tasten 1 2 3
void Titel(bool kannFortsetzen, Partie vorgabe)
void Spielansicht(bool an)
void Aktualisiere(Spielstand s, bool kannZurueck, bool darfHandeln)
void Flach(bool karte)                                   // Beschriftung des Umschalters
void Gebietskarte(Spielstand s, int gebiet, Vector2 maus)        // Infokarte beim Zeigen, -1 = weg
void Angriffskarte(Spielstand s, int von, int nach)      // Siegchance, erwartete Verluste, Tag/Nacht/Bunker, Regler „abbrechen bei“, Knöpfe „Einmal würfeln“, „Bis zum Ende“. -1 = weg
void Mengenkarte(Spielstand s, int von, int nach, int min, int max, bool nachruecken)     // Regler; meldet Gewollt(Ruecke oder Verlege). -1 = weg
void Marken(Spielstand s, Func<int, Vector3> ort, Func<int, bool> sichtbar, Camera kamera)   // je Bild: Truppenzahl an jedem Gebiet; s null = weg
void Hervorheben(int gebiet)                             // Marke betonen (Auswahl), -1 = keine
void Hinweis(string text, bool fehler)
IEnumerator Banner(string titel, string text, Color farbe, float tempo)
IEnumerator Uebergabe(Spielstand s)                      // „Rubin ist dran“: Laptop weitergeben, wartet auf Klick
IEnumerator Geheimrunde(Spielstand s)                    // Spielbeginn: jeder Mensch sieht allein seinen Geheimauftrag, setzt geheimGesehen
void Kampfstand(Ereignis e, int wurf, int angreifer, int verteidiger)     // Zahlen über den Würfeln; e null = weg
void Ende(Spielstand s)                                  // Siegerseite mit Tabelle, Knöpfe Zeitraffer, Neues Spiel, Titel
void Zeitraffer(string text, float anteil)               // Leiste unten; text null = weg
void Schliesse()
```
