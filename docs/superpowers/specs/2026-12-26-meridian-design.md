# Meridian – Kampf um die Welt auf einem lebenden Globus

Wunsch von j (25.12.2026): „Gerne risiko über nacht bauen“, „eine eigene version von risiko, nicht 1:1“, „Für familie, zu viert, brettspielartig, aber auch gewisses etwas wo man versteht jaa deswegen hier am laptop“. Regeln, Namen, Karte und Grafik sind eigene.

## Was nur am Laptop geht
- **Die Welt ist rund.** Der Globus dreht sich, man greift auch über Nordpol und Antarktis an. Taste M rollt ihn in einer Bewegung zur flachen Karte aus.
- **Die Nacht wandert** mit jedem Zug weiter. Wo es dunkel ist, gewinnt bei Gleichstand der Angreifer. Städte leuchten auf, man sieht die Nacht kommen.
- **Die Welt lebt:** Stürme sperren Seewege, Vulkane brechen aus, die Sonne verfinstert sich. Alles steht eine Runde vorher in der Vorhersage.
- **Geheimauftrag:** Jeder sieht seinen einmal allein. Nur der Laptop kennt alle und deckt auf, sobald einer erfüllt ist.
- **Echte Chancen:** Vor jedem Angriff steht die ausgerechnete Siegchance. Lange Schlachten würfelt der Laptop in Sekunden durch.
- **Zeitraffer:** Am Ende läuft die ganze Partie als Film über den Globus.

## Regeln (Zahlen: `Regeln/Typen.cs`, Klasse `Zahlen`)
2 bis 6 Spieler (Mensch oder Computer), einzeln oder in zwei Teams. 51 Gebiete in 9 Regionen, auch Arktis und Antarktis.

**Start:** Jeder hat eine Hauptstadt und zwei Nachbargebiete, die übrige Welt ist frei und schwach besetzt.

**Ein Zug:** 1. Verstärken (Gebiete durch 3, mindestens 3, dazu volle Regionen und die eigene Hauptstadt). 2. Angreifen, so oft man will. 3. Einmal Truppen durch eigenes Gebiet verlegen. Wer etwas erobert hat, zieht eine Befehlskarte. Eine Karte je Zug darf gespielt werden. Beim Verstärken kann man für 3 Truppen einen Bunker bauen.

**Kampf:** Angreifer bis 3 Würfel, Verteidiger bis 2, die höchsten werden verglichen. Bei Gleichstand gewinnt der Verteidiger, nachts beim höchsten Würfelpaar der Angreifer. Bunker und Hauptstadt: +1 auf den höchsten Würfel der Verteidigung.

**Befehlskarten:** Nachschub (4 Truppen), Luftlandung (ein Angriff auf jedes Gebiet der Erde), Sabotage (Bunker weg oder zwei Truppen), Waffenruhe mit einem Gegner bis zum eigenen nächsten Zug, Eilmarsch (dreimal verlegen), Verdunkelung (ein Gebiet zählt in diesem Zug als Nacht).

**Weltlage** (jede Runde eine, die nächste ist bekannt): ruhig, Sturm (zwei Seewege zu), Vulkan (ein Gebiet verliert die Hälfte), Aufschwung (eine Region zählt doppelt), Sonnenfinsternis (überall Nacht).

**Sieg:** Sechs offene Ziele liegen aus, jedes zählt nur für den Ersten. Dazu hat jeder einen Geheimauftrag. Wer zuerst drei Sterne hat (Teams vier, einstellbar), gewinnt, oder wer allein übrig ist. Höchstens ein Stern je Zug, nach 20 Runden zählt der Stand. Wer alles verliert, kommt einmal als Aufstand in einem fremden Gebiet zurück.

Proben ohne Unity: siehe `unity/README.md`, Abschnitt Meridian.

## Look
Ein großer Globus schwebt nachts in einer Sternwarte in einem Meridianring aus Messing. Das Land ist wie ein politischer Atlas gefärbt: Relief unter der Farbe des Besitzers, freies Land in Elfenbein, dunkle Fugen zwischen den Gebieten, tiefes Petrol als Meer. Gebiete sind dicke Platten, die sich beim Zeigen heben. Armeen sind Zinnfiguren in der Farbe des Spielers. Anzeigen: helles Atlaspapier mit dunkler Tinte, Schrift Jost (Versalien gesperrt) und Libre Caslon kursiv für Gewässer und Ortsnamen. Absichtlich anders als Inselreiche (Nussholz, Messing, Mittelalter).

## Maße (`Skripte/Vertrag.cs`)
Globus-Radius 5 Einheiten, Mitte im Ursprung, Kamera schaut nach +Z. Soldat 0,26 hoch, Panzer 0,20, Läufer 0,42, Bunker 0,16, Hauptstadt 0,46.
