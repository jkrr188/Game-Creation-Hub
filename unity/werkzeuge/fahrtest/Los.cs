/// dotnet run -c Release --project unity/werkzeuge/fahrtest [alles|rad|feld] [heide|grube|wald]   Ohne Angabe: Fahrtest der Waldheide, danach Räder und Federung (rad) und das Fahrerfeld auf allen Strecken
static class Los
{
    static void Main(string[] a)
    {
        string was = a.Length > 0 ? a[0] : "alles";
        if (a.Length > 1) Strecken.Aktiv = a[1];
        if (was == "rad") { System.Environment.ExitCode = Radtest.Lauf(a); return; }
        if (was != "feld") System.Console.WriteLine(Fahrtest.Lauf(new MotorradWerte()));
        if (was != "feld") Radtest.Lauf(a);
        FeldTest.Lauf(a.Length > 1 ? a[1] : null);
    }
}
