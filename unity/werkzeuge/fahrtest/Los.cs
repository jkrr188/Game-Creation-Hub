/// dotnet run -c Release --project unity/werkzeuge/fahrtest [alles|rad|gefuehl|feld|werkstatt|spuerbar|bikes|echt|momente] [heide|grube|wald]   Ohne Angabe: Fahrtest der Waldheide, danach Räder und Federung (rad), Controller (gefuehl) und das Fahrerfeld auf allen Strecken
static class Los
{
    static void Main(string[] a)
    {
        string was = a.Length > 0 ? a[0] : "alles";
        if (a.Length > 1 && was is not ("werkstatt" or "bikes")) Strecken.Aktiv = a[1];
        if (was == "rad") { System.Environment.ExitCode = Radtest.Lauf(a); return; }
        if (was == "gefuehl") { System.Environment.ExitCode = Radtest.Gefuehl(); return; }
        if (was == "werkstatt") { System.Environment.ExitCode = Werkstatttest.Lauf(a) + (a.Length < 3 ? Radtest.Spuerbar() : 0); return; }
        if (was == "spuerbar") { System.Environment.ExitCode = Radtest.Spuerbar(); return; }
        if (was == "echt") { System.Environment.ExitCode = Radtest.Echt(); return; }
        if (was == "momente") { System.Environment.ExitCode = Radtest.Momente(a); return; }
        if (was == "bikes") { System.Environment.ExitCode = Radtest.BikeVergleich(a); return; }
        if (was != "feld") System.Console.WriteLine(Fahrtest.Lauf(new MotorradWerte()));
        if (was != "feld") { Radtest.Lauf(a); Radtest.Gefuehl(); }
        FeldTest.Lauf(a.Length > 1 ? a[1] : null);
    }
}
